using System;

namespace OMNINET.Models
{
    /// <summary>
    /// 消息压缩状态
    /// </summary>
    public enum CompressionState
    {
        /// <summary>
        /// 未压缩，只使用 OriginalContent
        /// </summary>
        Raw = 0,

        /// <summary>
        /// 已被 nano 段落级摘要，CompressedContent 有值
        /// </summary>
        Summarized = 1
    }

    /// <summary>
    /// 内部使用的消息记录（原文 + 元信息）
    /// 用于对话记忆与摘要系统
    /// </summary>
    public class ChatMessageRecord
    {
        /// <summary>
        /// 消息角色："user" / "assistant" / "system"
        /// </summary>
        public string Role { get; set; }

        /// <summary>
        /// 完整原始内容，始终保留，不可覆盖
        /// </summary>
        public string OriginalContent { get; set; }

        /// <summary>
        /// 段落级小摘要，仅用于后台构造 GlobalSummary
        /// </summary>
        public string CompressedContent { get; set; }

        /// <summary>
        /// 当前压缩状态
        /// </summary>
        public CompressionState CompressionState { get; set; }

        /// <summary>
        /// 消息时间戳
        /// </summary>
        public DateTime Timestamp { get; set; }

        /// <summary>
        /// 从现有 Message 对象创建 ChatMessageRecord
        /// </summary>
        public static ChatMessageRecord FromMessage(Message message)
        {
            if (message == null) return null;

            return new ChatMessageRecord
            {
                Role = message.Role.ToString().ToLower(),
                OriginalContent = message.Content,
                CompressedContent = null,
                CompressionState = CompressionState.Raw,
                Timestamp = message.Timestamp
            };
        }
    }
}



