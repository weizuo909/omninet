using System;

namespace OMNINET.Models
{
    /// <summary>
    /// 消息压缩状态（兼容旧版本）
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
    /// 消息摘要状态（新版本：逐条消息摘要）
    /// </summary>
    public enum SummaryStatus
    {
        /// <summary>
        /// 待处理：消息已写入，但摘要任务尚未开始或正在队列中
        /// </summary>
        Pending = 0,

        /// <summary>
        /// 处理中：摘要任务正在执行
        /// </summary>
        Processing = 1,

        /// <summary>
        /// 已完成：摘要生成成功
        /// </summary>
        Completed = 2,

        /// <summary>
        /// 失败：摘要生成失败（需要降级使用原文）
        /// </summary>
        Failed = 3
    }

    /// <summary>
    /// 消息摘要结果（包含状态、内容和错误信息）
    /// </summary>
    public class MessageSummary
    {
        /// <summary>
        /// 摘要状态
        /// </summary>
        public SummaryStatus Status { get; set; } = SummaryStatus.Pending;

        /// <summary>
        /// gpt-5-nano 生成的摘要内容
        /// </summary>
        public string Content { get; set; }

        /// <summary>
        /// 错误信息（仅当 Status == Failed 时有值）
        /// </summary>
        public string ErrorMessage { get; set; }

        /// <summary>
        /// 摘要生成时间
        /// </summary>
        public DateTime? CompletedAt { get; set; }

        /// <summary>
        /// 重试次数
        /// </summary>
        public int RetryCount { get; set; } = 0;

        /// <summary>
        /// 最大重试次数
        /// </summary>
        public const int MaxRetryCount = 3;

        /// <summary>
        /// 是否可以重试
        /// </summary>
        public bool CanRetry => Status == SummaryStatus.Failed && RetryCount < MaxRetryCount;

        /// <summary>
        /// 获取有效内容（摘要或原文降级）
        /// </summary>
        /// <param name="originalContent">原始内容（用于降级）</param>
        /// <returns>摘要内容（如已完成）或原文（如未完成/失败）</returns>
        public string GetEffectiveContent(string originalContent)
        {
            if (Status == SummaryStatus.Completed && !string.IsNullOrWhiteSpace(Content))
            {
                return Content;
            }
            // 降级：pending/processing/failed 都使用原文
            return originalContent;
        }
    }

    /// <summary>
    /// 内部使用的消息记录（原文 + 摘要 + 元信息）
    /// 用于对话记忆与摘要系统
    /// 
    /// ⭐⭐⭐ 核心设计原则：
    /// 1. OriginalContent 始终保留完整原文，绝不覆盖
    /// 2. Summary 包含摘要状态和内容
    /// 3. 构建上下文时：
    ///    - 如果 Summary.Status == Completed：使用摘要
    ///    - 否则：降级使用原文（Pending/Processing/Failed）
    /// </summary>
    public class ChatMessageRecord
    {
        /// <summary>
        /// 消息唯一标识（用于追踪摘要任务）
        /// </summary>
        public string MsgId { get; set; }

        /// <summary>
        /// 消息角色："user" / "assistant" / "system"
        /// </summary>
        public string Role { get; set; }

        /// <summary>
        /// 完整原始内容，始终保留，不可覆盖
        /// </summary>
        public string OriginalContent { get; set; }

        /// <summary>
        /// 段落级小摘要（兼容旧版本），仅用于后台构造 GlobalSummary
        /// </summary>
        public string CompressedContent { get; set; }

        /// <summary>
        /// 当前压缩状态（兼容旧版本）
        /// </summary>
        public CompressionState CompressionState { get; set; }

        /// <summary>
        /// 消息摘要（新版本：逐条消息摘要）
        /// </summary>
        public MessageSummary Summary { get; set; }

        /// <summary>
        /// 消息时间戳
        /// </summary>
        public DateTime Timestamp { get; set; }

        /// <summary>
        /// 构造函数
        /// </summary>
        public ChatMessageRecord()
        {
            MsgId = Guid.NewGuid().ToString();
            Summary = new MessageSummary();
        }

        /// <summary>
        /// 从现有 Message 对象创建 ChatMessageRecord
        /// </summary>
        public static ChatMessageRecord FromMessage(Message message)
        {
            if (message == null) return null;

            return new ChatMessageRecord
            {
                MsgId = Guid.NewGuid().ToString(),
                Role = message.Role.ToString().ToLower(),
                OriginalContent = message.Content,
                CompressedContent = null,
                CompressionState = CompressionState.Raw,
                Summary = new MessageSummary { Status = SummaryStatus.Pending },
                Timestamp = message.Timestamp
            };
        }

        /// <summary>
        /// 获取用于上下文构建的有效内容
        /// 
        /// 降级策略：
        /// - Completed：使用摘要
        /// - Pending/Processing/Failed：使用原文
        /// </summary>
        public string GetEffectiveContent()
        {
            return Summary?.GetEffectiveContent(OriginalContent) ?? OriginalContent;
        }

        /// <summary>
        /// 检查消息是否需要摘要
        /// </summary>
        /// <param name="minContentLength">最小内容长度阈值</param>
        public bool NeedsSummary(int minContentLength = 50)
        {
            // 空内容不需要摘要
            if (string.IsNullOrWhiteSpace(OriginalContent))
                return false;

            // 内容太短不需要摘要
            if (OriginalContent.Length < minContentLength)
                return false;

            // 已完成的不需要重新摘要
            if (Summary?.Status == SummaryStatus.Completed)
                return false;

            // 正在处理的不需要重复触发
            if (Summary?.Status == SummaryStatus.Processing)
                return false;

            // Pending 或 Failed（且可重试）需要摘要
            return Summary?.Status == SummaryStatus.Pending || Summary?.CanRetry == true;
        }
    }
}



