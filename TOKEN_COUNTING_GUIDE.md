# Token 计数和计费指南

## 概述

本应用实现了精确的 Token 计数和计费系统，支持多家 AI 模型提供商，目标准确率 99%+。

## 支持的模型

### OpenAI 系列

#### GPT-4o / GPT-4o-mini
- **分词器**: `o200k_base`
- **估算规则**: 
  - 中文: 约 1.5 字符/token
  - 英文: 约 4 字符/token
- **消息开销**: 每条消息 +3 tokens，回复前置 +3 tokens

#### GPT-4 / GPT-3.5
- **分词器**: `cl100k_base`
- **估算规则**:
  - 中文: 约 1.3 字符/token
  - 英文: 约 4 字符/token
- **消息开销**: 每条消息 +3 tokens，回复前置 +3 tokens

### 图像处理 (OpenAI Vision)

OpenAI 的视觉模型使用特殊的图像 token 计算规则，**不是按 base64 文本长度计算**：

- **低细节模式 (detail: "low")**: 固定 85 tokens/图
- **高细节模式 (detail: "high")**:
  - 基础: 85 tokens
  - 每个 512×512 切片: +170 tokens
  - 计算公式: `85 + 170 × (⌈width/512⌉ × ⌈height/512⌉)`

**示例**:
- 1024×1024 图片 (high): 85 + 170 × (2 × 2) = 765 tokens
- 512×512 图片 (high): 85 + 170 × (1 × 1) = 255 tokens
- 任意尺寸 (low): 85 tokens

### Claude 系列 (Anthropic)

- **估算规则**:
  - 中文: 约 1.5 字符/token
  - 英文: 约 4 字符/token
- **建议**: 对于极致精度，可使用 Anthropic 的 CountTokens API

### Gemini 系列 (Google)

- **估算规则**: 约 4 字符/token (通用)
- **建议**: 对于极致精度，可使用 Google 的 CountTokens API

## 计费规则

### 基本原则

1. **输入/输出分别计费**: 所有模型都按输入 token 和输出 token 分别计价
2. **价格单位**: 美元/百万 tokens ($/M)
3. **计算公式**:
   ```
   总费用 = (输入tokens / 1,000,000) × 输入单价 + (输出tokens / 1,000,000) × 输出单价
   ```

### 示例计算

假设使用 GPT-4o (输入 $2.50/M, 输出 $10.00/M):

```
输入: 21 tokens × $2.50/M = $0.0000525
输出: 210 tokens × $10.00/M = $0.0021000
总计: $0.0021525
```

## 费用显示格式

应用中的费用显示采用横排格式，清晰展示计算过程：

```
输入: 21 tokens × $2.50/M = $0.000053 | 输出: 210 tokens × $10.00/M = $0.002100 | 总计: $0.002153
```

## 提高准确性的建议

### 1. 使用正确的分词器
- GPT-4o/4o-mini → `o200k_base`
- GPT-4/3.5 → `cl100k_base`
- 不要混用分词器

### 2. 图片处理
- **不要**将图片的 base64 编码当作文本来计算 token
- 使用官方的图像 token 计算规则
- 根据实际图片尺寸计算切片数

### 3. 消息开销
- GPT 系列模型每条消息有固定的 token 开销
- 系统已自动计入这些开销

### 4. 实际 API 返回值
- 优先使用 API 返回的实际 token 数据
- 估算仅用于预览和历史对话

## 常见问题

### Q: 为什么我的本地估算和官网不一致？

**A**: 可能的原因：
1. 使用了错误的分词器（如用 cl100k_base 计算 GPT-4o）
2. 将图片的 base64 当作文本计算
3. 统计了不应该计入的内容（UI 文案、历史消息等）
4. 没有计入消息开销

### Q: 图片为什么不按 base64 长度计算？

**A**: OpenAI 的视觉模型将图片转换为"图像 token"，这是一种特殊的 token 类型，按图片的实际尺寸和切片数计算，与 base64 编码的文本长度无关。

### Q: 如何达到 99%+ 的准确率？

**A**: 
1. 使用正确的模型对应的分词器
2. 遵循官方的图像 token 计算规则
3. 优先使用 API 返回的实际 token 数据
4. 对于 Anthropic/Gemini，可以调用它们的 CountTokens API

## 参考资料

- [OpenAI Tokenizer](https://platform.openai.com/tokenizer)
- [OpenAI Pricing](https://openai.com/api/pricing/)
- [OpenAI Vision Guide](https://platform.openai.com/docs/guides/images-vision)
- [Anthropic Token Counting](https://docs.anthropic.com/claude/docs/messages-count-tokens)
- [Google Gemini Tokens](https://ai.google.dev/gemini-api/docs/tokens)

## 技术实现

本应用使用 `TokenEstimatorService` 类来实现精确的 token 计数：

```csharp
// 文本 token 估算
int tokens = TokenEstimatorService.EstimateTextTokens(text, modelName);

// 图像 token 估算
int imageTokens = TokenEstimatorService.EstimateImageTokens(width, height, "high");

// 费用计算
decimal cost = TokenEstimatorService.CalculateCost(
    inputTokens, outputTokens, 
    inputPricePerM, outputPricePerM
);
```

## 更新日志

- **v3.5.1**: 实现精确的多模型 token 计数系统
  - 支持 GPT-4o 的 o200k_base 编码
  - 实现 OpenAI 视觉 token 计算规则
  - 优化费用显示格式
  - 添加消息开销计算

