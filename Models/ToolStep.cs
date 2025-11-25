using System;
using AiCallPlatform.Helpers;

namespace AiCallPlatform.Models
{
    /// <summary>
    /// 工具步骤类型
    /// </summary>
    public enum ToolStepType
    {
        UserRequest,       // 用户请求
        WebSearchCall,     // 联网搜索调用
        WebSearchResult,   // 联网搜索结果
        FileSearchCall,    // 文件搜索调用 (Responses API)
        FileSearchResult,  // 文件搜索结果
        FunctionCall,      // 函数调用 (Responses API)
        FunctionResult,    // 函数调用结果
        ToolCall,          // 其他工具调用
        ToolResult,        // 工具结果
        LLMResponse,       // LLM 响应
        Error              // 错误
    }

    /// <summary>
    /// 工具调用步骤（用于可视化 AI 联网、工具调用等过程）
    /// </summary>
    public class ToolStep : ViewModelBase
    {
        private string _id;
        public string Id
        {
            get => _id;
            set => SetProperty(ref _id, value);
        }

        private ToolStepType _stepType;
        public ToolStepType StepType
        {
            get => _stepType;
            set => SetProperty(ref _stepType, value);
        }

        private string _title;
        public string Title
        {
            get => _title;
            set => SetProperty(ref _title, value);
        }

        private string _detail;
        public string Detail
        {
            get => _detail;
            set => SetProperty(ref _detail, value);
        }

        private DateTime _timestamp;
        public DateTime Timestamp
        {
            get => _timestamp;
            set => SetProperty(ref _timestamp, value);
        }

        /// <summary>
        /// 搜索引用的 URL 列表（用于 WebSearchResult）
        /// </summary>
        public System.Collections.Generic.List<WebSearchCitation> Citations { get; set; }

        /// <summary>
        /// 是否展开详情（用于 UI）
        /// </summary>
        private bool _isExpanded;
        public bool IsExpanded
        {
            get => _isExpanded;
            set => SetProperty(ref _isExpanded, value);
        }

        public ToolStep()
        {
            Id = Guid.NewGuid().ToString();
            Timestamp = DateTime.Now;
            Citations = new System.Collections.Generic.List<WebSearchCitation>();
            IsExpanded = false;
        }
    }

    /// <summary>
    /// 网页搜索引用信息
    /// </summary>
    public class WebSearchCitation
    {
        public string Title { get; set; }
        public string Url { get; set; }
        public string Snippet { get; set; }  // 摘要片段

        public WebSearchCitation()
        {
            Title = "";
            Url = "";
            Snippet = "";
        }
    }
}

