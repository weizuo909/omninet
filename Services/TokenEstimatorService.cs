using System;
using System.Collections.Generic;
using System.Linq;
using AiCallPlatform.Models;

namespace AiCallPlatform.Services
{
    /// <summary>
    /// Token计数和计费服务
    /// 支持多厂商模型的精确Token估算
    /// </summary>
    public static class TokenEstimatorService
    {
        /// <summary>
        /// 估算文本的Token数量
        /// 根据不同模型使用不同的估算规则
        /// </summary>
        public static int EstimateTextTokens(string text, string modelName)
        {
            if (string.IsNullOrEmpty(text)) return 0;

            // 根据模型选择不同的估算方法
            if (IsGPT4oModel(modelName))
            {
                // GPT-4o 系列使用 o200k_base 编码
                // 估算规则：中文约1.5字符/token，英文约4字符/token
                return EstimateO200kTokens(text);
            }
            else if (IsGPT4Model(modelName) || IsGPT35Model(modelName))
            {
                // GPT-4/3.5 使用 cl100k_base 编码
                return EstimateCl100kTokens(text);
            }
            else if (IsClaudeModel(modelName))
            {
                // Claude 系列
                return EstimateClaudeTokens(text);
            }
            else if (IsGeminiModel(modelName))
            {
                // Gemini 系列：约4字符/token
                return (int)Math.Ceiling(text.Length / 4.0);
            }
            else
            {
                // 默认估算
                return EstimateDefaultTokens(text);
            }
        }

        /// <summary>
        /// 估算聊天消息的输入Token（包含消息开销）
        /// </summary>
        public static int EstimateChatPromptTokens(List<Message> messages, string modelName)
        {
            if (messages == null || messages.Count == 0) return 0;

            int totalTokens = 0;

            // GPT系列的消息开销
            if (IsGPTModel(modelName))
            {
                const int tokensPerMessage = 3;  // 每条消息固定开销
                const int tokensPerReply = 3;    // 回复前置开销

                foreach (var msg in messages)
                {
                    totalTokens += tokensPerMessage;
                    totalTokens += EstimateTextTokens(msg.Content ?? string.Empty, modelName);
                }
                totalTokens += tokensPerReply;
            }
            else
            {
                // 其他模型：简单累加
                foreach (var msg in messages)
                {
                    totalTokens += EstimateTextTokens(msg.Content ?? string.Empty, modelName);
                }
            }

            return totalTokens;
        }

        /// <summary>
        /// 估算图像的Token数量
        /// OpenAI视觉模型：基数85 + 每个512×512切片170 token
        /// </summary>
        public static int EstimateImageTokens(int width, int height, string detail = "high")
        {
            if (detail.ToLower() == "low")
            {
                return 85; // 低细节固定85 token
            }

            // 高细节：85基础 + 170 × 切片数
            const int baseTokens = 85;
            const int perTileTokens = 170;
            const int tileSize = 512;

            int tilesX = (int)Math.Ceiling(width / (double)tileSize);
            int tilesY = (int)Math.Ceiling(height / (double)tileSize);

            return baseTokens + perTileTokens * tilesX * tilesY;
        }

        /// <summary>
        /// 计算对话费用
        /// </summary>
        public static decimal CalculateCost(
            int inputTokens, 
            int outputTokens, 
            decimal inputPricePerM, 
            decimal outputPricePerM,
            int cachedInputTokens = 0,
            decimal cachedInputPricePerM = 0m)
        {
            decimal inputCost = (inputTokens / 1000000m) * inputPricePerM;
            decimal outputCost = (outputTokens / 1000000m) * outputPricePerM;
            decimal cachedCost = (cachedInputTokens / 1000000m) * cachedInputPricePerM;

            return Math.Round(inputCost + outputCost + cachedCost, 7, MidpointRounding.AwayFromZero);
        }

        #region 私有辅助方法

        /// <summary>
        /// o200k_base 编码估算（GPT-4o系列）
        /// </summary>
        private static int EstimateO200kTokens(string text)
        {
            int chineseCount = 0;
            int englishCount = 0;
            int otherCount = 0;

            foreach (char c in text)
            {
                if (c >= 0x4E00 && c <= 0x9FFF) // 中文字符
                {
                    chineseCount++;
                }
                else if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z'))
                {
                    englishCount++;
                }
                else
                {
                    otherCount++;
                }
            }

            // o200k_base: 中文约1.5字符/token，英文约4字符/token
            int tokens = (int)Math.Ceiling(chineseCount / 1.5);
            tokens += (int)Math.Ceiling(englishCount / 4.0);
            tokens += (int)Math.Ceiling(otherCount / 2.0);

            return Math.Max(1, tokens);
        }

        /// <summary>
        /// cl100k_base 编码估算（GPT-4/3.5系列）
        /// </summary>
        private static int EstimateCl100kTokens(string text)
        {
            int chineseCount = 0;
            int englishCount = 0;
            int otherCount = 0;

            foreach (char c in text)
            {
                if (c >= 0x4E00 && c <= 0x9FFF)
                {
                    chineseCount++;
                }
                else if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z'))
                {
                    englishCount++;
                }
                else
                {
                    otherCount++;
                }
            }

            // cl100k_base: 中文约1.3字符/token，英文约4字符/token
            int tokens = (int)Math.Ceiling(chineseCount / 1.3);
            tokens += (int)Math.Ceiling(englishCount / 4.0);
            tokens += (int)Math.Ceiling(otherCount / 2.0);

            return Math.Max(1, tokens);
        }

        /// <summary>
        /// Claude 模型Token估算
        /// </summary>
        private static int EstimateClaudeTokens(string text)
        {
            // Claude 的估算规则：中文约1.5字符/token，英文约4字符/token
            int chineseCount = text.Count(c => c >= 0x4E00 && c <= 0x9FFF);
            int otherCount = text.Length - chineseCount;

            return (int)Math.Ceiling(chineseCount / 1.5 + otherCount / 4.0);
        }

        /// <summary>
        /// 默认Token估算
        /// </summary>
        private static int EstimateDefaultTokens(string text)
        {
            // 保守估算：中文1字符/token，英文4字符/token
            int chineseCount = text.Count(c => c >= 0x4E00 && c <= 0x9FFF);
            int otherCount = text.Length - chineseCount;

            return chineseCount + (int)Math.Ceiling(otherCount / 4.0);
        }

        /// <summary>
        /// 判断是否为GPT-4o系列模型
        /// </summary>
        private static bool IsGPT4oModel(string modelName)
        {
            if (string.IsNullOrEmpty(modelName)) return false;
            string lower = modelName.ToLower();
            return lower.Contains("gpt-4o") || lower.Contains("gpt-4.1");
        }

        /// <summary>
        /// 判断是否为GPT-4系列模型
        /// </summary>
        private static bool IsGPT4Model(string modelName)
        {
            if (string.IsNullOrEmpty(modelName)) return false;
            string lower = modelName.ToLower();
            return lower.Contains("gpt-4") && !lower.Contains("gpt-4o");
        }

        /// <summary>
        /// 判断是否为GPT-3.5系列模型
        /// </summary>
        private static bool IsGPT35Model(string modelName)
        {
            if (string.IsNullOrEmpty(modelName)) return false;
            return modelName.ToLower().Contains("gpt-3.5");
        }

        /// <summary>
        /// 判断是否为GPT系列模型
        /// </summary>
        private static bool IsGPTModel(string modelName)
        {
            return IsGPT4oModel(modelName) || IsGPT4Model(modelName) || IsGPT35Model(modelName);
        }

        /// <summary>
        /// 判断是否为Claude系列模型
        /// </summary>
        private static bool IsClaudeModel(string modelName)
        {
            if (string.IsNullOrEmpty(modelName)) return false;
            return modelName.ToLower().Contains("claude");
        }

        /// <summary>
        /// 判断是否为Gemini系列模型
        /// </summary>
        private static bool IsGeminiModel(string modelName)
        {
            if (string.IsNullOrEmpty(modelName)) return false;
            return modelName.ToLower().Contains("gemini");
        }

        #endregion
    }
}

