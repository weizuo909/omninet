using System;
using System.Collections.Generic;

namespace AiCallPlatform.Services
{
    /// <summary>
    /// Tokenizer工厂 - 根据模型类型创建对应的tokenizer
    /// </summary>
    public static class TokenizerFactory
    {
        private static readonly Dictionary<string, ITokenizer> _cachedTokenizers = new Dictionary<string, ITokenizer>();

        /// <summary>
        /// 获取指定类型的tokenizer
        /// </summary>
        public static ITokenizer GetTokenizer(string tokenizerType)
        {
            if (string.IsNullOrEmpty(tokenizerType))
                tokenizerType = "openai-gpt";

            // 使用缓存避免重复创建
            if (_cachedTokenizers.ContainsKey(tokenizerType))
                return _cachedTokenizers[tokenizerType];

            ITokenizer tokenizer = tokenizerType.ToLower() switch
            {
                "openai-gpt" => new OpenAITokenizer(),
                "anthropic-cl" or "anthropic-cl-4" => new AnthropicTokenizer(),
                "gemini" => new GeminiTokenizer(),
                "deepseek" => new DeepSeekTokenizer(),
                "grok" => new GrokTokenizer(),
                _ => new OpenAITokenizer() // 默认使用OpenAI tokenizer
            };

            _cachedTokenizers[tokenizerType] = tokenizer;
            return tokenizer;
        }
    }
}

