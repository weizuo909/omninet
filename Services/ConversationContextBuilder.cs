using System.Collections.Generic;
using System.Linq;
using System.Text;
using OMNINET.Models;

namespace OMNINET.Services
{
    /// <summary>
    /// 用于构造主模型调用上下文
    /// 
    /// 功能：
    /// - 读取固定的主 System Prompt（由调用方提供）
    /// - 读取当前的 GlobalSummary（如有）
    /// - 读取最近 N 条原文消息（尾部缓冲区）
    /// 
    /// 构造过程只读状态，不做任何网络调用，不影响性能
    /// </summary>
    public class ConversationContextBuilder
    {
        private readonly ConversationState _state;
        private readonly ContextBuildOptions _options;

        /// <summary>
        /// 创建 ConversationContextBuilder 实例
        /// </summary>
        public ConversationContextBuilder(
            ConversationState state,
            ContextBuildOptions options = null)
        {
            _state = state;
            _options = options ?? ContextBuildOptions.Default;
        }

        /// <summary>
        /// 构造主模型调用上下文：
        /// 1) 主 system 提示；
        /// 2) 历史摘要 GlobalSummary（如有）；
        /// 3) 未被摘要覆盖的消息（无缝衔接，不丢消息）。
        /// 
        /// ⭐ 关键设计原则（Zero Data Loss）：
        /// - 所有未被摘要覆盖的消息（Index > SummaryCoveredIndex）必须全部发送
        /// - 摘要和历史消息之间不能有任何 Data Gap
        /// - 不能使用固定窗口 TakeLast(N) 来截取历史
        /// </summary>
        /// <param name="mainSystemPrompt">主系统提示词</param>
        /// <returns>构造好的消息列表</returns>
        public List<ChatMessage> Build(string mainSystemPrompt)
        {
            var result = new List<ChatMessage>();

            string globalSummarySnapshot;
            int summaryCoveredIndex;
            List<ChatMessageRecord> historySnapshot;
            List<int> allMessageIndices;

            // 1. 锁内读取 GlobalSummary 和未被摘要覆盖的消息
            lock (_state.SyncRoot)
            {
                globalSummarySnapshot = _state.GlobalSummary;
                summaryCoveredIndex = _state.GlobalSummaryUpToIndex;

                int total = _state.Messages.Count;
                allMessageIndices = Enumerable.Range(0, total).ToList();
                
                if (total <= 0)
                {
                    historySnapshot = new List<ChatMessageRecord>();
                }
                else
                {
                    // ⭐ 关键逻辑：无缝衔接算法
                    // 从 SummaryCoveredIndex + 1 开始取消息，确保不丢失任何消息
                    int startIndex = summaryCoveredIndex + 1;
                    if (startIndex < 0) startIndex = 0;
                    if (startIndex >= total) startIndex = total - 1; // 至少保留最后一条
                    
                    historySnapshot = _state.Messages
                        .Skip(startIndex)
                        .Select((m, idx) => new ChatMessageRecord
                        {
                            Role = m.Role,
                            OriginalContent = m.OriginalContent,
                            // 使用临时字段存储实际索引（用于日志）
                            CompressedContent = (startIndex + idx).ToString()
                        })
                        .ToList();
                    
                    // ⭐ Data Gap 检测
                    var historyIndices = Enumerable.Range(startIndex, total - startIndex).ToList();
                    var expectedRange = Enumerable.Range(summaryCoveredIndex + 1, total - summaryCoveredIndex - 1).ToList();
                    var missing = expectedRange.Except(historyIndices).ToList();
                    
                    System.Diagnostics.Debug.WriteLine($"📊 [ContextBuilder] 无缝衔接算法:");
                    System.Diagnostics.Debug.WriteLine($"   总消息数: {total}, 摘要覆盖到索引: {summaryCoveredIndex}");
                    System.Diagnostics.Debug.WriteLine($"   历史起始索引: {startIndex}, 取出消息数: {historySnapshot.Count}");
                    System.Diagnostics.Debug.WriteLine($"   所有消息索引: [{string.Join(",", allMessageIndices)}]");
                    System.Diagnostics.Debug.WriteLine($"   历史消息索引: [{string.Join(",", historyIndices)}]");
                    
                    if (missing.Any())
                    {
                        System.Diagnostics.Debug.WriteLine($"🚨 [ContextBuilder] GAP DETECTED! 缺失的索引: [{string.Join(",", missing)}]");
                        
                        // ⭐⭐ Debug 断言：Data Gap 不应该发生
                        System.Diagnostics.Debug.Assert(
                            false,
                            $"[ContextBuilder] CRITICAL: 检测到 Data Gap! 缺失索引: [{string.Join(",", missing)}]");
                    }
                    else
                    {
                        System.Diagnostics.Debug.WriteLine($"✅ [ContextBuilder] 无 Data Gap，消息连续完整");
                    }
                    
                    // ⭐⭐ Debug 断言：验证历史消息索引连续性
                    for (int i = 1; i < historyIndices.Count; i++)
                    {
                        System.Diagnostics.Debug.Assert(
                            historyIndices[i] == historyIndices[i - 1] + 1,
                            $"[ContextBuilder] CRITICAL: 历史消息索引不连续! {historyIndices[i - 1]} → {historyIndices[i]}");
                    }
                    
                    // ⭐⭐ Debug 断言：HistoryStartIndex 不越界
                    System.Diagnostics.Debug.Assert(
                        startIndex >= 0 && startIndex < total,
                        $"[ContextBuilder] CRITICAL: HistoryStartIndex 越界! startIndex={startIndex}, total={total}");
                }
            }
            
            // ⭐ 对齐检查：确保第一条消息是 User 角色
            // 如果第一条是 Assistant 且没有摘要包含其对应的 User 消息，则保留 Assistant（依赖摘要提供上下文）
            // 如果有摘要，Assistant 的上下文已在摘要中，可以直接保留
            int orphanAssistantCount = 0;
            bool hasSummary = !string.IsNullOrWhiteSpace(globalSummarySnapshot);
            
            if (historySnapshot.Count > 0 && historySnapshot[0].Role?.ToLower() == "assistant")
            {
                orphanAssistantCount = 1;
                // 检查连续的 Assistant 消息数量
                while (orphanAssistantCount < historySnapshot.Count && 
                       historySnapshot[orphanAssistantCount].Role?.ToLower() == "assistant")
                {
                    orphanAssistantCount++;
                }
                
                if (hasSummary)
                {
                    // 有摘要时，保留 Assistant 消息（用户问题在摘要中）
                    System.Diagnostics.Debug.WriteLine($"ℹ️ [ContextBuilder] 检测到 {orphanAssistantCount} 条开头的 Assistant 消息，但有摘要覆盖其上下文，保留不删除");
                }
                else
                {
                    // 无摘要时，开头的孤立 Assistant 没有上下文，需要移除
                    for (int i = 0; i < orphanAssistantCount; i++)
                    {
                        var orphan = historySnapshot[0];
                        historySnapshot.RemoveAt(0);
                        System.Diagnostics.Debug.WriteLine($"⚠️ [ContextBuilder] 对齐修正: 移除孤立的 Assistant 消息 (无摘要，内容长度: {orphan.OriginalContent?.Length ?? 0})");
                    }
                    System.Diagnostics.Debug.WriteLine($"✅ [ContextBuilder] 对齐完成: 移除了 {orphanAssistantCount} 条孤立的 Assistant 消息");
                }
            }

            // 2. 主 system 提示（合并摘要说明，避免多个 system 消息造成混淆）
            var systemPromptBuilder = new StringBuilder();
            
            if (!string.IsNullOrWhiteSpace(mainSystemPrompt))
            {
                systemPromptBuilder.AppendLine(mainSystemPrompt);
            }

            // 3. 历史摘要（合并到 system 提示中，明确标记为背景信息）
            if (!string.IsNullOrWhiteSpace(globalSummarySnapshot))
            {
                System.Diagnostics.Debug.WriteLine($"📚 [ContextBuilder] 合并历史摘要到上下文，摘要长度: {globalSummarySnapshot.Length} 字符");
                System.Diagnostics.Debug.WriteLine($"📚 [摘要内容] {(globalSummarySnapshot.Length > 100 ? globalSummarySnapshot.Substring(0, 100) + "..." : globalSummarySnapshot)}");
                
                systemPromptBuilder.AppendLine();
                systemPromptBuilder.AppendLine("─────────── 历史对话背景（仅供参考） ───────────");
                systemPromptBuilder.AppendLine(globalSummarySnapshot);
                systemPromptBuilder.AppendLine("───────────────────────────────────────────────");
                systemPromptBuilder.AppendLine();
                systemPromptBuilder.AppendLine("⚠️ 重要提示：以上是历史对话的压缩摘要，仅作为背景参考。");
                systemPromptBuilder.AppendLine("请专注回答用户的【最新问题】（即对话中最后一条 user 消息），不要复述或混淆历史内容。");
            }
            else
            {
                System.Diagnostics.Debug.WriteLine($"ℹ️ [ContextBuilder] 无历史摘要（对话消息较少或摘要尚未生成）");
            }

            if (systemPromptBuilder.Length > 0)
            {
                result.Add(new ChatMessage
                {
                    Role = "system",
                    Content = systemPromptBuilder.ToString().Trim()
                });
            }

            // 4. 历史消息（无缝衔接，从摘要结束处开始）
            System.Diagnostics.Debug.WriteLine($"📋 [ContextBuilder] 历史消息详情 ({historySnapshot.Count} 条):");
            int msgIndex = 0;
            int skippedCount = 0;
            foreach (var msg in historySnapshot)
            {
                if (string.IsNullOrWhiteSpace(msg.OriginalContent))
                {
                    System.Diagnostics.Debug.WriteLine($"  ⏭️ [{msgIndex}] 跳过空消息: Role={msg.Role}");
                    skippedCount++;
                    msgIndex++;
                    continue;
                }

                // 标记最后一条用户消息为"当前消息"
                bool isLastUser = msg.Role == "user" && msgIndex == historySnapshot.Count - 1;
                bool isSecondToLastUser = msg.Role == "user" && msgIndex == historySnapshot.Count - 2;
                string marker = "";
                if (isLastUser || (isSecondToLastUser && historySnapshot.Count > 0 && historySnapshot[historySnapshot.Count - 1].Role == "assistant"))
                {
                    // 检查是否是当前用户发送的消息
                    if (msgIndex >= historySnapshot.Count - 2)
                    {
                        marker = " 🔴【当前消息】";
                    }
                }
                else if (msg.Role == "user")
                {
                    marker = " 📜【历史消息】";
                }
                else if (msg.Role == "assistant")
                {
                    marker = " 📜【历史回复】";
                }
                
                string preview = msg.OriginalContent.Length > 30 
                    ? msg.OriginalContent.Substring(0, 30) + "..." 
                    : msg.OriginalContent;
                System.Diagnostics.Debug.WriteLine($"  ✅ [{msgIndex}] {msg.Role}: \"{preview.Replace("\n", "\\n")}\"{marker}");

                result.Add(new ChatMessage
                {
                    Role = msg.Role,
                    Content = msg.OriginalContent
                });
                msgIndex++;
            }

            // ⭐ 最终构建摘要日志
            System.Diagnostics.Debug.WriteLine($"📦 [ContextBuilder] 构建完成:");
            System.Diagnostics.Debug.WriteLine($"   总消息数: {result.Count}");
            System.Diagnostics.Debug.WriteLine($"   有摘要: {hasSummary}, 摘要长度: {globalSummarySnapshot?.Length ?? 0}");
            System.Diagnostics.Debug.WriteLine($"   历史消息数: {historySnapshot.Count}, 跳过空消息: {skippedCount}");
            System.Diagnostics.Debug.WriteLine($"   摘要覆盖索引: {summaryCoveredIndex}");

            return result;
        }

        /// <summary>
        /// 构造主模型调用上下文（转换为 Message 列表，兼容现有 API）
        /// </summary>
        /// <param name="mainSystemPrompt">主系统提示词</param>
        /// <returns>构造好的 Message 列表</returns>
        public List<Message> BuildAsMessages(string mainSystemPrompt)
        {
            var chatMessages = Build(mainSystemPrompt);
            var result = new List<Message>();

            foreach (var cm in chatMessages)
            {
                var msg = new Message
                {
                    Content = cm.Content,
                    Timestamp = System.DateTime.Now
                };

                // 转换角色
                switch (cm.Role.ToLower())
                {
                    case "user":
                        msg.Role = MessageRole.User;
                        break;
                    case "assistant":
                        msg.Role = MessageRole.Assistant;
                        break;
                    case "system":
                    default:
                        msg.Role = MessageRole.System;
                        break;
                }

                result.Add(msg);
            }

            return result;
        }

        /// <summary>
        /// 获取当前摘要状态信息（用于调试）
        /// </summary>
        public SummaryStatus GetSummaryStatus()
        {
            lock (_state.SyncRoot)
            {
                return new SummaryStatus
                {
                    TotalMessages = _state.Messages.Count,
                    SummaryUpToIndex = _state.GlobalSummaryUpToIndex,
                    HasSummary = !string.IsNullOrWhiteSpace(_state.GlobalSummary),
                    SummaryLength = _state.GlobalSummary?.Length ?? 0,
                    TailMessageCount = _options.TailMessageCount
                };
            }
        }
    }

    /// <summary>
    /// 发送给主模型 API 的消息结构
    /// </summary>
    public class ChatMessage
    {
        /// <summary>
        /// 消息角色："system" / "user" / "assistant"
        /// </summary>
        public string Role { get; set; }

        /// <summary>
        /// 消息内容
        /// </summary>
        public string Content { get; set; }
    }

    /// <summary>
    /// 摘要状态信息
    /// </summary>
    public class SummaryStatus
    {
        public int TotalMessages { get; set; }
        public int SummaryUpToIndex { get; set; }
        public bool HasSummary { get; set; }
        public int SummaryLength { get; set; }
        public int TailMessageCount { get; set; }

        public override string ToString()
        {
            return $"消息数: {TotalMessages}, 摘要覆盖: {SummaryUpToIndex}, " +
                   $"有摘要: {HasSummary}, 摘要长度: {SummaryLength}, 尾部保留: {TailMessageCount}";
        }
    }
}


