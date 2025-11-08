using System;
using System.Collections.Generic;
using System.Linq;
using AiCallPlatform.Models;

namespace AiCallPlatform.Services
{
    /// <summary>
    /// Anthropic (Claude) Tokenizer实现
    /// </summary>
    public class AnthropicTokenizer : ITokenizer
    {
        public string TokenizerType => "anthropic-cl";

        public int CountTokens(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;

            // Claude的估算规则：中文约1.5字符/token，英文约4字符/token
            int chineseCount = 0;
            int otherCount = 0;

            foreach (char c in text)
            {
                if (c >= 0x4E00 && c <= 0x9FFF) // 中文字符
                {
                    chineseCount++;
                }
                else
                {
                    otherCount++;
                }
            }

            return (int)Math.Ceiling(chineseCount / 1.5 + otherCount / 4.0);
        }

        public int CountChatPromptTokens(List<Message> messages)
        {
            if (messages == null || messages.Count == 0) return 0;

            int totalTokens = 0;
            foreach (var msg in messages)
            {
                totalTokens += CountTokens(msg.Content ?? string.Empty);
                
                if (msg.Attachments != null)
                {
                    foreach (var attachment in msg.Attachments)
                    {
                        if (attachment.Type == ContentType.Image)
                        {
                            totalTokens += CountImageTokens(1024, 1024, "high");
                        }
                    }
                }
            }

            return totalTokens;
        }

        public int CountImageTokens(int width, int height, string detail = "high")
        {
            // Claude的图片token计算规则
            // 这里使用简化版本，实际可能需要根据Claude官方文档调整
            const int baseTokens = 100;
            const int tokensPerTile = 200;
            const int tileSize = 512;

            int tilesX = (int)Math.Ceiling(width / (double)tileSize);
            int tilesY = (int)Math.Ceiling(height / (double)tileSize);

            return baseTokens + tokensPerTile * tilesX * tilesY;
        }
    }
}

