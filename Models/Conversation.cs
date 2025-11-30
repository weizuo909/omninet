using System;
using System.Collections.Generic;
using System.ComponentModel;
using OMNINET.Helpers;

namespace OMNINET.Models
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

        /// <summary>
        /// 排序顺序（用于自定义拖拽排序）
        /// </summary>
        public int SortOrder { get; set; }

        private bool _isSelected;
        /// <summary>
        /// 是否被选中（用于多选导出）
        /// </summary>
        public bool IsSelected
        {
            get => _isSelected;
            set => SetProperty(ref _isSelected, value);
        }

        /// <summary>
        /// 待发送的输入内容（切换对话时保存，不持久化到文件）
        /// </summary>
        [Newtonsoft.Json.JsonIgnore]
        public string PendingInput { get; set; }

        #region 对话记忆与摘要系统字段

        /// <summary>
        /// 对话全局摘要，使用 gpt-5-nano 维护
        /// 表示：从开头到 GlobalSummaryUpToIndex 的所有内容的压缩摘要
        /// </summary>
        public string GlobalSummary { get; set; }

        /// <summary>
        /// GlobalSummary 已覆盖的最后一条消息索引（Messages 的下标），-1 表示尚未有摘要
        /// </summary>
        public int GlobalSummaryUpToIndex { get; set; }

        /// <summary>
        /// 是否启用对话摘要功能（可单独为每个对话设置）
        /// </summary>
        public bool EnableSummary { get; set; }

        /// <summary>
        /// 摘要最后更新时间
        /// </summary>
        public DateTime? SummaryUpdatedAt { get; set; }

        #endregion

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
            PendingInput = string.Empty;
            
            // 摘要系统初始化
            GlobalSummary = null;
            GlobalSummaryUpToIndex = -1;
            EnableSummary = true;
            SummaryUpdatedAt = null;
        }
    }

    /// <summary>
    /// 对话分组（支持属性通知和拖动排序）
    /// </summary>
    public class ConversationGroup : ViewModelBase
    {
        public string Id { get; set; }
        
        private string _name;
        /// <summary>
        /// 分组名称（支持属性通知，修改后UI会自动更新）
        /// </summary>
        public string Name
        {
            get => _name;
            set => SetProperty(ref _name, value);
        }
        
        public string Description { get; set; }
        public DateTime CreatedAt { get; set; }
        
        /// <summary>
        /// 排序顺序（用于拖拽排序）
        /// </summary>
        public int SortOrder { get; set; }

        public ConversationGroup()
        {
            Id = Guid.NewGuid().ToString();
            CreatedAt = DateTime.Now;
            SortOrder = 0;
        }
    }
}



