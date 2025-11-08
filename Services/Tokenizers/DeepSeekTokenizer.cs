using System;
using System.Collections.Generic;
using AiCallPlatform.Models;

namespace AiCallPlatform.Services
{
    /// <summary>
    /// DeepSeek Tokenizer实现
    /// </summary>
    public class DeepSeekTokenizer : ITokenizer
    {
        public string TokenizerType => "deepseek";

        public int CountTokens(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;

            // DeepSeek使用类似GPT的tokenizer
            return TokenEstimatorService.EstimateTextTokens(text, "gpt-4o");
        }

        public int CountChatPromptTokens(List<Message> messages)
        {
            if (messages == null || messages.Count == 0) return 0;

            int totalTokens = 0;
            foreach (var msg in messages)
            {
                totalTokens += CountTokens(msg.Content ?? string.Empty);
            }

            return totalTokens;
        }

        public int CountImageTokens(int width, int height, string detail = "high")
        {
            // DeepSeek暂不支持图片，返回0
            return 0;
        }
    }
}

