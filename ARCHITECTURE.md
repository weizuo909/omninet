# 多平台AI模型统一计费架构设计文档

## 📐 核心数学框架

### 统一公式

对任意模型 `m` 在第 `i` 次请求：

```
总费用 = 文本输入费用 + 文本输出费用 + 图片费用 + 其他费用

cost_total = cost_text_in + cost_text_out + cost_img + cost_other
```

其中各项计算公式为：

```
cost_text_in  = (T_in / 1,000,000) × p_in
cost_text_out = (T_out / 1,000,000) × p_out
cost_img      = (T_img / 1,000,000) × p_img
```

- `T_in`: 输入token数
- `T_out`: 输出token数
- `T_img`: 图片token数
- `p_in`: 输入单价（$/1M tokens）
- `p_out`: 输出单价（$/1M tokens）
- `p_img`: 图片单价（$/1M image tokens）

## 🏗️ 架构设计

### 1. 核心类结构

```
┌─────────────────────────────────────────────────────────────┐
│                    ModelConfig                              │
│  统一模型配置 - 包含价格、tokenizer类型、图片规则等         │
└─────────────────────────────────────────────────────────────┘
                            │
                            ├─────────────────────────┐
                            ↓                         ↓
┌──────────────────────────────────┐   ┌──────────────────────────────┐
│     ModelConfigRepository        │   │      ITokenizer              │
│  配置仓库 - 管理所有模型配置      │   │  Token计算接口               │
└──────────────────────────────────┘   └──────────────────────────────┘
                                                      │
                                        ┌─────────────┼─────────────┐
                                        ↓             ↓             ↓
                          ┌──────────────────┐ ┌──────────────┐ ┌─────────┐
                          │ OpenAITokenizer  │ │AnthropicTok..│ │Gemini...│
                          └──────────────────┘ └──────────────┘ └─────────┘
                                        ↓
┌─────────────────────────────────────────────────────────────┐
│                    CostCalculator                           │
│  统一计费引擎 - 根据配置和tokenizer计算费用                 │
└─────────────────────────────────────────────────────────────┘
```

### 2. 关键接口和类

#### ModelConfig
```csharp
public class ModelConfig
{
    string Provider;              // "OpenAI", "Anthropic", "Google"...
    string ModelName;             // "gpt-4o", "claude-sonnet-4-5"...
    string TokenizerType;         // "openai-gpt", "anthropic-cl"...
    
    decimal PriceTextIn;          // 输入价格 ($/1M tokens)
    decimal PriceTextOut;         // 输出价格 ($/1M tokens)
    decimal PriceImage;           // 图片价格 ($/1M image tokens)
    
    bool SupportsImage;           // 是否支持图片
    ImageProcessingMode ImageMode; // 图片处理模式
    ImageTokenRule ImageRule;     // 图片token规则
}
```

#### ITokenizer
```csharp
public interface ITokenizer
{
    // 计算文本token: T = |Tok_m(S)|
    int CountTokens(string text);
    
    // 计算聊天输入token: T_in = Σ(|Tok_m(msg_i)| + overhead)
    int CountChatPromptTokens(List<Message> messages);
    
    // 计算图片token: T_img = n_tiles × c_m + base
    int CountImageTokens(int width, int height, string detail);
}
```

#### CostCalculator
```csharp
public class CostCalculator
{
    // 计算单次请求费用
    RequestCostResult CalculateRequestCost(
        List<Message> messages, 
        string responseText,
        List<MessageAttachment> imageAttachments);
    
    // 计算累计费用
    CumulativeCostResult CalculateCumulativeCost(
        List<RequestCostResult> requestResults);
}
```

## 📊 数据流

### 计费流程

```
1. API请求
   ↓
2. 根据 model_name 查询 ModelConfig
   ↓
3. 根据 tokenizer_type 获取 ITokenizer
   ↓
4. 计算 tokens
   │
   ├─→ 输入消息 → CountChatPromptTokens() → T_in
   ├─→ 输出文本 → CountTokens() → T_out
   └─→ 图片附件 → CountImageTokens() → T_img
   ↓
5. 套用公式计算费用
   │
   ├─→ cost_in = (T_in / 1M) × p_in
   ├─→ cost_out = (T_out / 1M) × p_out
   └─→ cost_img = (T_img / 1M) × p_img
   ↓
6. 累加到全局费用
   ↓
7. 保存并显示
```

## 🔧 实现特点

### 1. 文本Token计算

根据模型类型使用不同的tokenizer：

- **OpenAI系列** (`openai-gpt`):
  - GPT-4o: o200k_base编码
  - GPT-4/3.5: cl100k_base编码
  - 中文约1.5字符/token，英文约4字符/token

- **Anthropic系列** (`anthropic-cl`):
  - Claude自定义tokenizer
  - 中文约1.5字符/token，英文约4字符/token

- **Gemini系列** (`gemini`):
  - 简化估算：约4字符/token

- **DeepSeek/Grok** (`deepseek`/`grok`):
  - 类似GPT的tokenizer

### 2. 图片Token计算

支持三种模式：

#### TileBased（切块模式）
```
T_img = base_tokens + n_tiles × tokens_per_tile

其中：
n_tiles = ⌈W'/tile_w⌉ × ⌈H'/tile_h⌉
(W', H') = ResizeRule(W, H)
```

**OpenAI规则示例**：
- 最大尺寸：2048×2048
- Tile大小：512×512
- 每tile：170 tokens
- 基础：85 tokens

#### Base64AsText（文本模式）
```
T_img = |Tok_m(base64_string)|
```

直接将base64字符串当作普通文本计算token。

#### FlatPerImage（固定模式）
```
T_img = fixed_tokens_per_image × image_count
```

每张图片固定token数（如Gemini的258 tokens/image）。

### 3. 多模型统一管理

所有模型配置集中在 `ModelConfigRepository`：

```csharp
// 使用示例
var config = ModelConfigRepository.GetConfig("gpt-4o");
var calculator = new CostCalculator(config);

var result = calculator.CalculateRequestCost(
    messages, 
    responseText, 
    imageAttachments
);

// 输出：
// InputTokens: 1,234
// OutputTokens: 5,678
// ImageTokens: 425
// TotalCost: $0.00008140
```

## 🎯 优势

### 1. 统一性
- **一套公式**适用所有平台
- **一份代码**处理所有模型
- **一个配置表**管理所有参数

### 2. 可扩展性
添加新模型只需：
```csharp
AddConfig(new ModelConfig
{
    Provider = "NewAI",
    ModelName = "new-model-1",
    TokenizerType = "openai-gpt",
    PriceTextIn = 1.00m,
    PriceTextOut = 5.00m,
    SupportsImage = true,
    ImageMode = ImageProcessingMode.TileBased
});
```

### 3. 准确性
- 真实API返回的token数 > 精确估算 > 粗略估算
- 支持实时对账和审计

### 4. 可维护性
- 配置与逻辑分离
- 清晰的职责划分
- 易于测试和验证

## 📝 使用示例

### 基础计费

```csharp
// 1. 获取模型配置
var config = ModelConfigRepository.GetConfig("gpt-4o");

// 2. 创建计费引擎
var calculator = new CostCalculator(config);

// 3. 计算费用
var messages = new List<Message> { /* ... */ };
var response = "AI的回复内容...";
var result = calculator.CalculateRequestCost(messages, response);

// 4. 显示结果
Console.WriteLine($"输入: {result.InputTokens}t");
Console.WriteLine($"输出: {result.OutputTokens}t");
Console.WriteLine($"费用: ${result.TotalCost:F8}");
```

### 累计统计

```csharp
// 收集多次请求的结果
var allResults = new List<RequestCostResult>();
// ... 每次请求后添加 ...

// 计算累计
var cumulative = calculator.CalculateCumulativeCost(allResults);
Console.WriteLine(cumulative.GetDetailString());
// 输出: 共15次请求 · 输入12,345t($0.030863) · 输出67,890t($0.678900) · 总计$0.709763
```

### 切换模型

```csharp
// 从 GPT-4o 切换到 Claude
var oldConfig = ModelConfigRepository.GetConfig("gpt-4o");
var newConfig = ModelConfigRepository.GetConfig("claude-sonnet-4-5");

var oldCalculator = new CostCalculator(oldConfig);
var newCalculator = new CostCalculator(newConfig);

// 同样的消息，不同的价格
var result1 = oldCalculator.CalculateRequestCost(messages, response);
var result2 = newCalculator.CalculateRequestCost(messages, response);

Console.WriteLine($"GPT-4o: ${result1.TotalCost:F6}");
Console.WriteLine($"Claude: ${result2.TotalCost:F6}");
```

## 🔄 迁移指南

从旧架构迁移到新架构：

### 旧代码
```csharp
// 旧方式
var allModels = ModelLibrary.GetAllModels();
var modelInfo = allModels.FirstOrDefault(m => m.Name == modelName);
decimal cost = (tokens / 1000000m) * modelInfo.InputPrice;
```

### 新代码
```csharp
// 新方式
var config = ModelConfigRepository.GetConfig(modelName);
var calculator = new CostCalculator(config);
var result = calculator.CalculateRequestCost(messages, response);
decimal cost = result.TotalCost;
```

## 📚 总结

这个架构实现了：

✅ **数学统一**：所有模型使用同一套公式
✅ **参数化配置**：模型差异仅体现在参数表中
✅ **多平台支持**：OpenAI、Anthropic、Google、DeepSeek、xAI等
✅ **精确计费**：优先使用API真实数据，备用智能估算
✅ **易于扩展**：添加新模型只需配置，无需改代码
✅ **类型安全**：强类型C#实现，编译期检查错误

**核心思想**：
> 不管多少厂商、多少模型，数学框架只要一套，差别只是每个模型的一组"参数表"。

现在你可以轻松管理所有模型的计费，并确保与各平台账单100%对齐！

