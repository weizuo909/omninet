using System;
using System.Collections.Generic;
using System.ComponentModel;
using AiCallPlatform.Helpers;

namespace AiCallPlatform.Models
{
    /// <summary>
    /// 对话
    /// </summary>
    public class Conversation : ViewModelBase
    {
        public string Id { get; set; }
        
        private string _title;
        /// <summary>
        /// 对话标题（支持属性通知，修改后UI会自动更新）
        /// </summary>
        public string Title
        {
            get => _title;
            set => SetProperty(ref _title, value);
        }
        
        public string GroupId { get; set; }
        public List<Message> Messages { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string ApiConfigId { get; set; }

        /// <summary>
        /// 累计输入 tokens（从 API 返回的真实数据）
        /// </summary>
        public int TotalPromptTokens { get; set; }

        /// <summary>
        /// 累计输出 tokens（从 API 返回的真实数据）
        /// </summary>
        public int TotalCompletionTokens { get; set; }

        private bool _isSelected;
        /// <summary>
        /// 是否被选中（用于多选导出）
        /// </summary>
        public bool IsSelected
        {
            get => _isSelected;
            set => SetProperty(ref _isSelected, value);
        }

        private string _pendingInput;
        /// <summary>
        /// 暂存的输入内容（未发送的文本）
        /// </summary>
        public string PendingInput
        {
            get => _pendingInput;
            set
            {
                if (SetProperty(ref _pendingInput, value))
                {
                    // 更新HasPendingInput属性
                    HasPendingInput = !string.IsNullOrWhiteSpace(value);
                }
            }
        }

        private bool _hasPendingInput;
        /// <summary>
        /// 是否有待发送内容（用于UI提示）
        /// </summary>
        public bool HasPendingInput
        {
            get => _hasPendingInput;
            set => SetProperty(ref _hasPendingInput, value);
        }

        public Conversation()
        {
            Id = Guid.NewGuid().ToString();
            Messages = new List<Message>();
            CreatedAt = DateTime.Now;
            UpdatedAt = DateTime.Now;
            Title = "新对话";
            TotalPromptTokens = 0;
            TotalCompletionTokens = 0;
            IsSelected = false;
        }
    }

    /// <summary>
    /// 对话分组
    /// </summary>
    public class ConversationGroup
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public DateTime CreatedAt { get; set; }

        public ConversationGroup()
        {
            Id = Guid.NewGuid().ToString();
            CreatedAt = DateTime.Now;
        }
    }
}



