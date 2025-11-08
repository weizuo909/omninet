using System;
using System.Collections.Generic;
using System.Linq;
using AiCallPlatform.Models;

namespace AiCallPlatform.Services
{
    /// <summary>
    /// OpenAI Tokenizer实现
    /// 支持 GPT-4o (o200k_base) 和 GPT-4/3.5 (cl100k_base)
    /// </summary>
    public class OpenAITokenizer : ITokenizer
    {
        public string TokenizerType => "openai-gpt";

        public int CountTokens(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            
            // 使用现有的TokenEstimatorService
            return TokenEstimatorService.EstimateTextTokens(text, "gpt-4o");
        }

        public int CountChatPromptTokens(List<Message> messages)
        {
            if (messages == null || messages.Count == 0) return 0;

            const int tokensPerMessage = 3;  // 每条消息固定开销
            const int tokensPerReply = 3;    // 回复前置开销

            int totalTokens = 0;
            foreach (var msg in messages)
            {
                totalTokens += tokensPerMessage;
                totalTokens += CountTokens(msg.Content ?? string.Empty);
                
                // 如果有图片附件，也计算在内
                if (msg.Attachments != null)
                {
                    foreach (var attachment in msg.Attachments)
                    {
                        if (attachment.Type == ContentType.Image)
                        {
                            // 假设标准图片尺寸
                            totalTokens += CountImageTokens(1024, 1024, "high");
                        }
                    }
                }
            }
            totalTokens += tokensPerReply;

            return totalTokens;
        }

        public int CountImageTokens(int width, int height, string detail = "high")
        {
            if (detail?.ToLower() == "low")
            {
                return 85; // 低细节固定85 token
            }

            // 高细节：85基础 + 170 × 切片数
            const int baseTokens = 85;
            const int perTileTokens = 170;
            const int tileSize = 512;

            // 先缩放到2048x2048内
            if (width > 2048 || height > 2048)
            {
                double scale = Math.Min(2048.0 / width, 2048.0 / height);
                width = (int)(width * scale);
                height = (int)(height * scale);
            }

            // 短边缩放到768
            if (width > height && height > 768)
            {
                double scale = 768.0 / height;
                width = (int)(width * scale);
                height = 768;
            }
            else if (height > width && width > 768)
            {
                double scale = 768.0 / width;
                height = (int)(height * scale);
                width = 768;
            }

            int tilesX = (int)Math.Ceiling(width / (double)tileSize);
            int tilesY = (int)Math.Ceiling(height / (double)tileSize);

            return baseTokens + perTileTokens * tilesX * tilesY;
        }
    }
}

