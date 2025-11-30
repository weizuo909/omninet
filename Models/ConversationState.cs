using System.Collections.Generic;

namespace OMNINET.Models
{
    /// <summary>
    /// 会话级状态（消息列表 + 全局摘要 + 同步锁）
    /// 用于对话记忆与摘要系统
    /// </summary>
    public class ConversationState
    {
        /// <summary>
        /// 当前会话的所有消息记录（按时间顺序）
        /// </summary>
        public List<ChatMessageRecord> Messages { get; private set; }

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
        /// 同步锁对象，所有对 Messages / GlobalSummary / GlobalSummaryUpToIndex 的读写必须加锁
        /// </summary>
        public object SyncRoot { get; } = new object();

        /// <summary>
        /// 关联的对话 ID（与 Conversation.Id 对应）
        /// </summary>
        public string ConversationId { get; set; }

        public ConversationState()
        {
            Messages = new List<ChatMessageRecord>();
            GlobalSummaryUpToIndex = -1;
        }

        /// <summary>
        /// 从现有 Conversation 对象初始化状态
        /// </summary>
        public static ConversationState FromConversation(Conversation conversation)
        {
            if (conversation == null) return new ConversationState();

            var state = new ConversationState
            {
                ConversationId = conversation.Id,
                GlobalSummary = conversation.GlobalSummary,
                GlobalSummaryUpToIndex = conversation.GlobalSummaryUpToIndex
            };

            // 转换所有消息
            if (conversation.Messages != null)
            {
                foreach (var msg in conversation.Messages)
                {
                    var record = ChatMessageRecord.FromMessage(msg);
                    if (record != null)
                    {
                        state.Messages.Add(record);
                    }
                }
            }

            return state;
        }

        /// <summary>
        /// 添加用户消息（线程安全）
        /// </summary>
        public void AddUserMessage(string content)
        {
            lock (SyncRoot)
            {
                Messages.Add(new ChatMessageRecord
                {
                    Role = "user",
                    OriginalContent = content,
                    CompressionState = CompressionState.Raw,
                    Timestamp = System.DateTime.UtcNow
                });
            }
        }

        /// <summary>
        /// 添加助手消息（线程安全）
        /// </summary>
        public void AddAssistantMessage(string content)
        {
            lock (SyncRoot)
            {
                Messages.Add(new ChatMessageRecord
                {
                    Role = "assistant",
                    OriginalContent = content,
                    CompressionState = CompressionState.Raw,
                    Timestamp = System.DateTime.UtcNow
                });
            }
        }

        /// <summary>
        /// 清空所有消息和摘要（线程安全）
        /// </summary>
        public void Clear()
        {
            lock (SyncRoot)
            {
                Messages.Clear();
                GlobalSummary = null;
                GlobalSummaryUpToIndex = -1;
            }
        }
    }
}



