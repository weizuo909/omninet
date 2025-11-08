using System;
using System.Collections.Generic;
using AiCallPlatform.Models;

namespace AiCallPlatform.Services
{
    /// <summary>
    /// Google Gemini Tokenizer实现
    /// </summary>
    public class GeminiTokenizer : ITokenizer
    {
        public string TokenizerType => "gemini";

        public int CountTokens(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;

            // Gemini约4字符/token
            return (int)Math.Ceiling(text.Length / 4.0);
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
            // Gemini的图片token计算
            // 实际规则需要根据Google官方文档调整
            return 258; // Gemini默认每张图约258 tokens
        }
    }
}

