using System;

namespace AiCallPlatform.Models
{
    /// <summary>
    /// API配置信息
    /// </summary>
    public class ApiConfig
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Provider { get; set; } // OpenAI, Claude, 自定义等
        public string ApiKey { get; set; }
        public string BaseUrl { get; set; }
        public string Model { get; set; }
        public double Temperature { get; set; }
        public int MaxTokens { get; set; }
        public bool IsDefault { get; set; }
        public DateTime CreatedAt { get; set; }

        public ApiConfig()
        {
            Id = Guid.NewGuid().ToString();
            Temperature = 0.7;
            MaxTokens = 0;  // ⭐ 默认不限制（0 表示无限制，由 API 自动决定）
            CreatedAt = DateTime.Now;
        }
    }
}



