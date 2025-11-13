using System;

namespace AiCallPlatform.Models
{
    /// <summary>
    /// 联网搜索配置类型
    /// </summary>
    public enum WebSearchType
    {
        None,                   // 不支持联网
        OpenAI_WebSearch,       // OpenAI web_search_preview
        Gemini_GoogleSearch,    // Google Gemini google_search
        Claude_WebSearch,       // Anthropic Claude web_search_20250305
        DeepSeek_EnableSearch,  // DeepSeek enable_search
        Custom_FunctionCall     // 自定义函数调用（通用 fallback）
    }

    /// <summary>
    /// 联网搜索配置
    /// </summary>
    public class WebSearchConfig
    {
        /// <summary>
        /// 搜索类型
        /// </summary>
        public WebSearchType SearchType { get; set; }

        /// <summary>
        /// 是否支持联网
        /// </summary>
        public bool IsSupported => SearchType != WebSearchType.None;

        /// <summary>
        /// 搜索上下文大小（OpenAI）
        /// </summary>
        public string SearchContextSize { get; set; } = "low";

        /// <summary>
        /// 最大使用次数（Claude）
        /// </summary>
        public int MaxUses { get; set; } = 3;

        /// <summary>
        /// 允许的域名列表（Claude）
        /// </summary>
        public string[] AllowedDomains { get; set; }

        /// <summary>
        /// 屏蔽的域名列表（Claude）
        /// </summary>
        public string[] BlockedDomains { get; set; }

        /// <summary>
        /// 用户位置（用于本地化搜索）
        /// </summary>
        public string UserLocation { get; set; }

        /// <summary>
        /// 检索阈值（Gemini）
        /// </summary>
        public double? RetrievalThreshold { get; set; }

        public WebSearchConfig()
        {
            SearchType = WebSearchType.None;
        }

        /// <summary>
        /// 根据模型名称和 Base URL 检测搜索类型
        /// </summary>
        public static WebSearchConfig DetectSearchType(string modelName, string baseUrl)
        {
            if (string.IsNullOrEmpty(modelName))
                return new WebSearchConfig { SearchType = WebSearchType.None };

            var config = new WebSearchConfig();
            var model = modelName.ToLower();
            var url = baseUrl?.ToLower() ?? "";

            // OpenAI 官方 API
            if (url.Contains("api.openai.com") || url.Contains("openai.azure.com"))
            {
                if (model.Contains("gpt-4o") || model.Contains("gpt-4-turbo"))
                {
                    config.SearchType = WebSearchType.OpenAI_WebSearch;
                    return config;
                }
            }

            // Google Gemini
            if (url.Contains("generativelanguage.googleapis.com") || url.Contains("aiplatform.googleapis.com"))
            {
                if (model.Contains("gemini"))
                {
                    config.SearchType = WebSearchType.Gemini_GoogleSearch;
                    return config;
                }
            }

            // Anthropic Claude
            if (url.Contains("api.anthropic.com"))
            {
                if (model.Contains("claude"))
                {
                    config.SearchType = WebSearchType.Claude_WebSearch;
                    config.MaxUses = 3;
                    return config;
                }
            }

            // DeepSeek
            if (url.Contains("api.deepseek.com") || url.Contains("dashscope.aliyuncs.com"))
            {
                if (model.Contains("deepseek-r1"))
                {
                    config.SearchType = WebSearchType.DeepSeek_EnableSearch;
                    return config;
                }
            }

            // 其他情况：不支持或使用自定义方案
            config.SearchType = WebSearchType.None;
            return config;
        }

        /// <summary>
        /// 获取友好的提示信息
        /// </summary>
        public string GetStatusMessage()
        {
            switch (SearchType)
            {
                case WebSearchType.OpenAI_WebSearch:
                    return "✅ OpenAI 原生联网搜索";
                case WebSearchType.Gemini_GoogleSearch:
                    return "✅ Google Gemini 联网搜索";
                case WebSearchType.Claude_WebSearch:
                    return "✅ Claude 联网搜索";
                case WebSearchType.DeepSeek_EnableSearch:
                    return "✅ DeepSeek 联网搜索（夸克）";
                case WebSearchType.Custom_FunctionCall:
                    return "⚠️ 自定义联网搜索";
                case WebSearchType.None:
                default:
                    return "❌ 当前模型/API 不支持联网搜索";
            }
        }
    }
}

