using System;
using System.Collections.Generic;
using AiCallPlatform.Models;

namespace AiCallPlatform.Services
{
    /// <summary>
    /// xAI Grok Tokenizer实现
    /// </summary>
    public class GrokTokenizer : ITokenizer
    {
        public string TokenizerType => "grok";

        public int CountTokens(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;

            // Grok使用类似GPT的tokenizer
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
            // Grok的图片处理规则
            const int baseTokens = 85;
            const int tokensPerTile = 170;
            const int tileSize = 512;

            int tilesX = (int)Math.Ceiling(width / (double)tileSize);
            int tilesY = (int)Math.Ceiling(height / (double)tileSize);

            return baseTokens + tokensPerTile * tilesX * tilesY;
        }
    }
}

