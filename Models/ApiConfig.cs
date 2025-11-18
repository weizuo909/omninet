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
        public bool SendTemperature { get; set; } // ⭐ 是否发送 Temperature 参数（某些模型如 GPT-5.1 不支持）
        public int MaxTokens { get; set; }
        public bool IsDefault { get; set; }
        public DateTime CreatedAt { get; set; }
        public int SortOrder { get; set; } // ⭐ 自定义排序顺序

        public ApiConfig()
        {
            Id = Guid.NewGuid().ToString();
            Temperature = 0.7;
            SendTemperature = true; // ⭐ 默认发送 Temperature（向后兼容）
            MaxTokens = 0;  // ⭐ 默认不限制（0 表示无限制，由 API 自动决定）
            CreatedAt = DateTime.Now;
        }
    }
}



