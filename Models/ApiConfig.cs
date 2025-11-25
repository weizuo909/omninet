using System;
using System.Collections.Generic;

namespace AiCallPlatform.Models
{
    /// <summary>
    /// API 调用模式
    /// </summary>
    public enum ApiMode
    {
        /// <summary>
        /// 传统 Chat Completions API (/v1/chat/completions)
        /// </summary>
        ChatCompletions,
        
        /// <summary>
        /// 新版 Responses API (/v1/responses)
        /// </summary>
        Responses
    }

    /// <summary>
    /// 推理强度（用于 o1/o3 等推理模型）
    /// </summary>
    public enum ReasoningEffort
    {
        Low,
        Medium,
        High
    }

    /// <summary>
    /// 高级 API 参数配置
    /// </summary>
    public class AdvancedApiParams
    {
        // ===== 通用参数 =====
        
        /// <summary>
        /// 是否发送 top_p 参数
        /// </summary>
        public bool SendTopP { get; set; }
        
        /// <summary>
        /// top_p 值 (0.0 - 1.0)
        /// </summary>
        public double TopP { get; set; }
        
        /// <summary>
        /// 是否发送 frequency_penalty 参数
        /// </summary>
        public bool SendFrequencyPenalty { get; set; }
        
        /// <summary>
        /// frequency_penalty 值 (-2.0 - 2.0)
        /// </summary>
        public double FrequencyPenalty { get; set; }
        
        /// <summary>
        /// 是否发送 presence_penalty 参数
        /// </summary>
        public bool SendPresencePenalty { get; set; }
        
        /// <summary>
        /// presence_penalty 值 (-2.0 - 2.0)
        /// </summary>
        public double PresencePenalty { get; set; }
        
        /// <summary>
        /// 是否发送 stop 参数
        /// </summary>
        public bool SendStop { get; set; }
        
        /// <summary>
        /// stop 序列（逗号分隔）
        /// </summary>
        public string Stop { get; set; }
        
        // ===== Responses API 专属参数 =====
        
        /// <summary>
        /// 是否发送 instructions 参数（系统指令）
        /// </summary>
        public bool SendInstructions { get; set; }
        
        /// <summary>
        /// instructions 系统指令内容
        /// </summary>
        public string Instructions { get; set; }
        
        /// <summary>
        /// 是否发送 reasoning 参数（推理模型专用）
        /// </summary>
        public bool SendReasoning { get; set; }
        
        /// <summary>
        /// 推理强度
        /// </summary>
        public ReasoningEffort ReasoningEffort { get; set; }
        
        /// <summary>
        /// 是否发送 store 参数
        /// </summary>
        public bool SendStore { get; set; }
        
        /// <summary>
        /// 是否存储对话
        /// </summary>
        public bool Store { get; set; }
        
        /// <summary>
        /// 是否发送 truncation 参数
        /// </summary>
        public bool SendTruncation { get; set; }
        
        /// <summary>
        /// truncation 模式 (disabled, auto)
        /// </summary>
        public string Truncation { get; set; }
        
        // ===== 工具配置 =====
        
        /// <summary>
        /// 是否启用 web_search_preview 工具
        /// </summary>
        public bool EnableWebSearch { get; set; }
        
        /// <summary>
        /// web_search 搜索上下文大小 (low, medium, high)
        /// </summary>
        public string WebSearchContextSize { get; set; }
        
        /// <summary>
        /// 是否启用 file_search 工具
        /// </summary>
        public bool EnableFileSearch { get; set; }
        
        /// <summary>
        /// file_search 的 vector_store_ids
        /// </summary>
        public string FileSearchVectorStoreIds { get; set; }
        
        /// <summary>
        /// file_search 最大结果数
        /// </summary>
        public int FileSearchMaxResults { get; set; }
        
        /// <summary>
        /// 自定义函数定义（JSON 格式）
        /// </summary>
        public string CustomFunctions { get; set; }

        public AdvancedApiParams()
        {
            // 默认值
            TopP = 1.0;
            FrequencyPenalty = 0.0;
            PresencePenalty = 0.0;
            Stop = "";
            Instructions = "";
            ReasoningEffort = ReasoningEffort.Medium;
            Store = true;
            Truncation = "disabled";
            WebSearchContextSize = "medium";
            FileSearchVectorStoreIds = "";
            FileSearchMaxResults = 20;
            CustomFunctions = "";
        }
    }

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
        public bool SendTemperature { get; set; } // ⭐ 是否发送 Temperature 参数
        public int MaxTokens { get; set; }
        public bool IsDefault { get; set; }
        public DateTime CreatedAt { get; set; }
        public int SortOrder { get; set; } // ⭐ 自定义排序顺序
        
        // ===== 新增：API 模式和高级参数 =====
        
        /// <summary>
        /// API 调用模式
        /// </summary>
        public ApiMode ApiMode { get; set; }
        
        /// <summary>
        /// 高级参数配置
        /// </summary>
        public AdvancedApiParams AdvancedParams { get; set; }

        public ApiConfig()
        {
            Id = Guid.NewGuid().ToString();
            Temperature = 0.7;
            SendTemperature = true;
            MaxTokens = 0;
            CreatedAt = DateTime.Now;
            ApiMode = ApiMode.ChatCompletions; // 默认使用传统模式
            AdvancedParams = new AdvancedApiParams();
        }
    }
}
