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

        public Message()
        {
            Id = Guid.NewGuid().ToString();
            Timestamp = DateTime.Now;
            Attachments = new List<MessageAttachment>();
            ActualTokenCount = null;
        }
    }
}



