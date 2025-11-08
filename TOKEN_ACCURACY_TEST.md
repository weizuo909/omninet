# Token 计数准确性测试指南

## 测试目的

验证本地 Token 计数与 OpenAI 官方计费的一致性，目标准确率 99%+。

## 测试步骤

### 1. 准备测试数据

选择一个简单的测试消息：

```
用户消息: "你好啊，我看下你计算的token和官网的差距"
```

### 2. 记录官方数据

从 OpenAI 官网的使用记录中获取：
- 模型名称（如 gpt-4o-2024-08-06）
- 总 token 数
- 总费用
- 输入/输出单价

**示例**（来自实际测试）:
- 模型: gpt-4o-2024-08-06
- 总 tokens: 231
- 总费用: $0.0021525
- 输入单价: $2.50/M
- 输出单价: $10.00/M

### 3. 反推输入/输出 Token

使用公式反推：
```
设: i = 输入tokens, o = 输出tokens
已知: i + o = 231
已知: (i × 2.5 + o × 10.0) / 1,000,000 = 0.0021525

解方程:
i × 2.5 + o × 10.0 = 2152.5
i + o = 231

=> i × 2.5 + (231 - i) × 10.0 = 2152.5
=> i × 2.5 + 2310 - i × 10.0 = 2152.5
=> -i × 7.5 = -157.5
=> i = 21

=> o = 231 - 21 = 210
```

**结果**: 输入 21 tokens, 输出 210 tokens

### 4. 验证本地计算

在应用中发送相同的消息，检查费用显示：

```
输入: 21 tokens × $2.50/M = $0.000053 | 输出: 210 tokens × $10.00/M = $0.002100 | 总计: $0.002153
```

### 5. 对比结果

| 项目 | 官方 | 本地 | 误差 |
|------|------|------|------|
| 输入 tokens | 21 | 21 | 0% |
| 输出 tokens | 210 | 210 | 0% |
| 总费用 | $0.0021525 | $0.0021525 | 0% |

## 常见误差来源

### 1. 使用错误的分词器

**错误示例**:
```csharp
// ❌ 错误：对 GPT-4o 使用 cl100k_base
var enc = GptEncoding.GetEncoding("cl100k_base");
```

**正确做法**:
```csharp
// ✅ 正确：对 GPT-4o 使用 o200k_base
var enc = GptEncoding.GetEncoding("o200k_base");
```

**影响**: 中文内容会被多算 15-20%

### 2. 图片按 base64 计算

**错误示例**:
```csharp
// ❌ 错误：将 base64 当文本计算
string base64 = Convert.ToBase64String(imageBytes);
int tokens = EstimateTextTokens(base64); // 会得到几千到几万 tokens
```

**正确做法**:
```csharp
// ✅ 正确：使用图像 token 规则
int tokens = EstimateImageTokens(width, height, "high"); // 约 255-1700 tokens
```

**影响**: 会系统性高估 5-10 倍

### 3. 忽略消息开销

**错误示例**:
```csharp
// ❌ 错误：只计算文本内容
int tokens = EstimateTextTokens(message.Content);
```

**正确做法**:
```csharp
// ✅ 正确：包含消息开销
int tokens = EstimateTextTokens(message.Content);
tokens += 3; // 每条消息 +3
// 最后 +3 (回复前置)
```

**影响**: 每条消息少算 3 tokens

### 4. 统计范围不一致

**错误示例**:
```csharp
// ❌ 错误：统计了所有历史消息
int tokens = 0;
foreach (var msg in AllHistoryMessages) {
    tokens += EstimateTextTokens(msg.Content);
}
```

**正确做法**:
```csharp
// ✅ 正确：只统计本次发送的消息
int tokens = 0;
foreach (var msg in CurrentConversationMessages) {
    tokens += EstimateTextTokens(msg.Content);
}
```

**影响**: 会多算几倍到几十倍

## 测试用例

### 用例 1: 纯文本（中文）

**输入**: "你好"
**预期**: 
- GPT-4o (o200k_base): 约 2-3 tokens
- GPT-4 (cl100k_base): 约 2-3 tokens

### 用例 2: 纯文本（英文）

**输入**: "Hello, how are you?"
**预期**: 约 5-6 tokens (包含标点)

### 用例 3: 混合文本

**输入**: "你好，Hello world！"
**预期**: 约 6-8 tokens

### 用例 4: 图片（1024×1024, high detail）

**预期**: 85 + 170 × 4 = 765 tokens

### 用例 5: 图片（512×512, high detail）

**预期**: 85 + 170 × 1 = 255 tokens

### 用例 6: 图片（任意尺寸, low detail）

**预期**: 85 tokens

## 校准方法

如果发现系统性误差（如始终偏高或偏低 X%），可以使用线性校准：

```csharp
// 在 TokenEstimatorService 中添加校准参数
public static class TokenEstimatorService
{
    // 校准参数（通过实际账单拟合）
    private static double CalibrationScale = 1.0;  // 缩放系数
    private static double CalibrationBias = 0.0;   // 偏移量
    
    private static int ApplyCalibration(int rawTokens)
    {
        return (int)Math.Round(rawTokens * CalibrationScale + CalibrationBias);
    }
}
```

**示例**：如果发现本地估算始终比官方高 5%，设置 `CalibrationScale = 0.95`

## 验证清单

在每次更新 Token 计数逻辑后，检查以下项目：

- [ ] 使用了正确的分词器（GPT-4o → o200k_base）
- [ ] 图片使用视觉 token 规则，不是 base64 文本
- [ ] 包含了消息开销（每条 +3，回复 +3）
- [ ] 只统计实际发送的消息，不包含 UI 文案
- [ ] 输入/输出分别计费，使用各自的单价
- [ ] 与官方账单对比，误差 < 1%

## 参考数据

### GPT-4o 价格（2024年）

| 项目 | 价格 |
|------|------|
| 输入 | $2.50/M tokens |
| 输出 | $10.00/M tokens |
| 缓存输入 | $0.40/M tokens |

### GPT-4o-mini 价格

| 项目 | 价格 |
|------|------|
| 输入 | $0.15/M tokens |
| 输出 | $0.60/M tokens |

### 典型 Token 数参考

| 内容 | Token 数 (o200k_base) |
|------|----------------------|
| "你好" | 2-3 |
| "Hello" | 1 |
| "How are you?" | 4 |
| 1024×1024 图片 (high) | 765 |
| 512×512 图片 (high) | 255 |
| 任意图片 (low) | 85 |

## 故障排除

### 问题: 本地显示的 token 数为 0

**原因**: API 可能还未返回 token 数据
**解决**: 等待 API 响应完成，或使用估算值

### 问题: 费用显示不可见

**原因**: 
1. 对话为空
2. CSS 样式问题
3. Visibility 绑定错误

**解决**: 检查 `CurrentConversationCostVisibility` 属性

### 问题: 本地估算比官方高很多

**原因**: 
1. 使用了错误的分词器
2. 图片按 base64 计算
3. 统计了额外的内容

**解决**: 按照本文档的"常见误差来源"逐项检查

### 问题: 本地估算比官方低

**原因**: 
1. 忽略了消息开销
2. 没有统计图片 token
3. 遗漏了部分消息

**解决**: 确保包含所有开销和附件

## 总结

通过遵循本文档的测试方法和验证清单，可以确保 Token 计数的准确性达到 99%+，与官方计费保持一致。

