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
        /// 
        /// ⭐⭐⭐ 核心设计原则：
        /// 1. state.Messages 的索引必须与 conversation.Messages 保持一致
        /// 2. 只允许跳过「尾部空 Assistant 占位」，中间消息不能跳过
        /// 3. 如果 GlobalSummaryUpToIndex 超界，钳制到合法范围
        /// </summary>
        public static ConversationState FromConversation(Conversation conversation)
        {
            if (conversation == null) return new ConversationState();

            var state = new ConversationState
            {
                ConversationId = conversation.Id,
                GlobalSummary = conversation.GlobalSummary ?? string.Empty,
                GlobalSummaryUpToIndex = conversation.GlobalSummaryUpToIndex
            };

            // 转换消息：只跳过尾部空 Assistant 占位
            if (conversation.Messages != null)
            {
                for (int i = 0; i < conversation.Messages.Count; i++)
                {
                    var msg = conversation.Messages[i];
                    
                    // 只允许跳过尾部空 Assistant 占位
                    bool isLastMessage = (i == conversation.Messages.Count - 1);
                    bool isEmptyAssistant = msg.Role == MessageRole.Assistant && 
                                            string.IsNullOrWhiteSpace(msg.Content);
                    
                    if (isLastMessage && isEmptyAssistant)
                    {
                        System.Diagnostics.Debug.WriteLine($"[FromConversation] 跳过尾部空助手消息[{i}]");
                        continue;
                    }
                    
                    var record = ChatMessageRecord.FromMessage(msg);
                    if (record != null)
                    {
                        state.Messages.Add(record);
                    }
                }
            }

            int total = state.Messages.Count;
            
            // 纠正 SummaryCoveredIndex
            if (string.IsNullOrWhiteSpace(state.GlobalSummary) || state.GlobalSummaryUpToIndex < 0)
            {
                state.GlobalSummaryUpToIndex = -1;
            }
            else if (state.GlobalSummaryUpToIndex >= total)
            {
                // 钳制到最后一条消息
                int oldIndex = state.GlobalSummaryUpToIndex;
                state.GlobalSummaryUpToIndex = total > 0 ? total - 1 : -1;
                System.Diagnostics.Debug.WriteLine($"[FromConversation] SummaryCoveredIndex={oldIndex} 超界，修正为 {state.GlobalSummaryUpToIndex}");
            }
            
            System.Diagnostics.Debug.WriteLine($"[FromConversation] 初始化状态: 消息数={total}, 摘要覆盖索引={state.GlobalSummaryUpToIndex}");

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



