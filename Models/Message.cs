using System;
using System.Collections.Generic;
using AiCallPlatform.Helpers;

namespace AiCallPlatform.Models
{
    /// <summary>
    /// 消息类型
    /// </summary>
    public enum MessageRole
    {
        User,
        Assistant,
        System
    }

    /// <summary>
    /// 消息内容类型
    /// </summary>
    public enum ContentType
    {
        Text,
        Image,
        ImageUrl,  // 新增：远程图片URL
        File
    }

    /// <summary>
    /// 消息附件
    /// </summary>
    public class MessageAttachment
    {
        public string FileName { get; set; }
        public string FilePath { get; set; }  // 本地文件路径或远程URL
        public ContentType Type { get; set; }
        public long FileSize { get; set; }
        public bool IsRemote => Type == ContentType.ImageUrl;  // 是否为远程资源
    }

    /// <summary>
    /// 引用信息
    /// </summary>
    public class QuoteInfo
    {
        /// <summary>
        /// 引用的文本内容
        /// </summary>
        public string Text { get; set; }
        
        /// <summary>
        /// 完整的原文本
        /// </summary>
        public string FullText { get; set; }
        
        /// <summary>
        /// 是否为部分引用
        /// </summary>
        public bool IsPartial { get; set; }
    }

    /// <summary>
    /// 对话消息
    /// </summary>
    public class Message : ViewModelBase
    {
        public string Id { get; set; }
        public MessageRole Role { get; set; }

        private string _content;
        public string Content
        {
            get => _content;
            set => SetProperty(ref _content, value);
        }

        public DateTime Timestamp { get; set; }
        public List<MessageAttachment> Attachments { get; set; }

        private bool _isStreaming;
        public bool IsStreaming
        {
            get => _isStreaming;
            set => SetProperty(ref _isStreaming, value);
        }

        /// <summary>
        /// 实际消耗的 token 数量（从 API 返回的真实数据）
        /// 如果为 null，则需要使用估算值
        /// </summary>
        public int? ActualTokenCount { get; set; }

        /// <summary>
        /// ⭐ 引用信息（引用了之前的哪条消息）
        /// </summary>
        public QuoteInfo Quote { get; set; }

        /// <summary>
        /// ⭐ 发送时使用的模型名称（用于目录显示）
        /// </summary>
        public string ModelName { get; set; }

        public Message()
        {
            Id = Guid.NewGuid().ToString();
            Timestamp = DateTime.Now;
            Attachments = new List<MessageAttachment>();
            ActualTokenCount = null;
            Quote = null;
            ModelName = null;
        }
    }
}



