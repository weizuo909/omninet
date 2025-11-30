using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using OMNINET.Models;

namespace OMNINET.Services
{
    /// <summary>
    /// 用于构造主模型调用上下文（保证语义永不丢失）
    /// 
    /// ⭐⭐⭐ 核心设计原则（Zero Data Loss + 智能降级）：
    /// 
    /// 1. 上下文构建公式：
    ///    API 请求 = [系统提示词] + [GlobalSummary] + [历史消息] + [尾部原文消息]
    ///    
    /// 2. 覆盖范围保证：
    ///    - GlobalSummary 覆盖 [0..SummaryCoveredIndex]
    ///    - 中间消息根据摘要状态选择：
    ///      * Completed: 使用摘要
    ///      * Pending/Processing/Failed: 降级使用原文
    ///    - 尾部原文覆盖最近 N 条消息
    ///    - 所有区域无缝衔接，没有 Data Gap
    ///    
    /// 3. 降级策略：
    ///    - 摘要未完成（Pending/Processing）：使用原文
    ///    - 摘要失败（Failed）：使用原文
    ///    - 确保对话永远不会因等待摘要而卡住
    ///    
    /// 4. 不修改原始数据：
    ///    - 只读取 ConversationState，不修改
    ///    - 本地快照用于构建，不影响持久化数据
    /// 
    /// 功能：
    /// - 读取固定的主 System Prompt（由调用方提供）
    /// - 读取当前的 GlobalSummary（如有）
    /// - 智能选择中间消息的摘要或原文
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
        /// 构造主模型调用上下文（无缝衔接版 + 智能降级）
        /// 
        /// ⭐⭐⭐ 核心设计原则（Zero Data Loss + 防止 Data Gap + 智能降级）：
        /// 
        /// 1. 所有索引都以 state.Messages 为准
        /// 2. 第一条消息规则：始终使用原文（保持初心）
        /// 3. 中间消息规则：
        ///    - 如果 Summary.Status == Completed：使用摘要
        ///    - 如果 Summary.Status == Pending/Processing/Failed：降级使用原文
        /// 4. 尾部消息规则：最近 N 条始终使用原文
        /// 5. GlobalSummary 作为历史背景补充
        /// 6. ⭐ 首条保留策略：如果启用 KeepFirstUserMessage，
        ///    即使有摘要，也会保留第一条用户消息作为"对话起点锚点"
        /// </summary>
        /// <param name="mainSystemPrompt">主系统提示词</param>
        /// <returns>构造好的消息列表</returns>
        public List<ChatMessage> Build(string mainSystemPrompt)
        {
            var result = new List<ChatMessage>();

            string globalSummarySnapshot;
            int summaryIndex;
            int total;
            bool hasSummary;
            int explicitStart;
            List<ChatMessageRecord> explicitMessages;
            
            // 中间消息（摘要/原文降级）
            List<ChatMessageRecord> middleMessages;
            int middleStart;
            int middleEnd;
            
            // ⭐ 首条保留策略：保存第一条用户消息
            ChatMessageRecord firstUserMessage = null;
            int firstUserMessageIndex = -1;

            // === 0. 锁内读取并验证状态 ===
            lock (_state.SyncRoot)
            {
                total = _state.Messages.Count;
                globalSummarySnapshot = _state.GlobalSummary;
                summaryIndex = _state.GlobalSummaryUpToIndex;
                
                // 判断是否有有效摘要
                hasSummary = !string.IsNullOrWhiteSpace(globalSummarySnapshot) && summaryIndex >= 0;
                
                System.Diagnostics.Debug.WriteLine($"📊 [ContextBuilder] 开始构建上下文:");
                System.Diagnostics.Debug.WriteLine($"   总消息数: {total}");
                System.Diagnostics.Debug.WriteLine($"   摘要长度: {globalSummarySnapshot?.Length ?? 0}");
                System.Diagnostics.Debug.WriteLine($"   摘要覆盖索引: {summaryIndex}");
                System.Diagnostics.Debug.WriteLine($"   有效摘要: {hasSummary}");
                System.Diagnostics.Debug.WriteLine($"   首条保留策略: {_options.KeepFirstUserMessage}");

                // ⭐ 首条保留策略：找到第一条用户消息
                if (_options.KeepFirstUserMessage && total > 0)
                {
                    for (int i = 0; i < total; i++)
                    {
                        var msg = _state.Messages[i];
                        if (msg.Role?.ToLower() == "user" && !string.IsNullOrWhiteSpace(msg.OriginalContent))
                        {
                            firstUserMessage = new ChatMessageRecord
                            {
                                Role = msg.Role,
                                OriginalContent = msg.OriginalContent
                            };
                            firstUserMessageIndex = i;
                            System.Diagnostics.Debug.WriteLine($"   🔖 首条用户消息: [{i}] \"{(msg.OriginalContent.Length > 30 ? msg.OriginalContent.Substring(0, 30) + "..." : msg.OriginalContent)}\"");
                            break;
                        }
                    }
                }

                if (total <= 0)
                {
                    explicitMessages = new List<ChatMessageRecord>();
                    middleMessages = new List<ChatMessageRecord>();
                    explicitStart = 0;
                    middleStart = 0;
                    middleEnd = -1;
                }
                else
                {
                    // === 1. 预处理摘要索引 ===
                    if (hasSummary && summaryIndex >= total)
                    {
                        // 摘要索引超界，禁用摘要，发送完整历史
                        System.Diagnostics.Debug.WriteLine($"⚠️ [ContextBuilder] SummaryCoveredIndex={summaryIndex} 超界 (total={total})，禁用摘要");
                        hasSummary = false;
                        summaryIndex = -1;
                    }

                    // === 2. 计算尾部保留区间 ===
                    // 尾部保留：至少保留 TailMessageCount 条消息
                    int tailStart = Math.Max(0, total - _options.TailMessageCount);
                    explicitStart = tailStart;

                    // === 3. 计算中间消息区间 ===
                    // 中间区间：[1..tailStart-1]（跳过第一条，到尾部保留区之前）
                    // 如果启用首条保留，中间区间从索引 1 开始
                    middleStart = _options.KeepFirstUserMessage && firstUserMessageIndex >= 0 ? 1 : 0;
                    middleEnd = tailStart - 1;
                    
                    System.Diagnostics.Debug.WriteLine($"   中间消息区间: [{middleStart}..{middleEnd}]");
                    System.Diagnostics.Debug.WriteLine($"   尾部消息起点: {explicitStart}");

                    // === 4. 提取中间消息（带智能降级） ===
                    middleMessages = new List<ChatMessageRecord>();
                    int completedCount = 0;
                    int fallbackCount = 0;
                    
                    for (int i = middleStart; i <= middleEnd && i < total; i++)
                    {
                        var msg = _state.Messages[i];
                        
                        // 智能选择：摘要完成用摘要，否则用原文
                        bool useSummary = msg.Summary?.Status == SummaryStatus.Completed 
                            && !string.IsNullOrWhiteSpace(msg.Summary.Content);
                        
                        string contentToUse = useSummary 
                            ? msg.Summary.Content 
                            : msg.OriginalContent;
                        
                        if (useSummary)
                        {
                            completedCount++;
                            System.Diagnostics.Debug.WriteLine($"  📚 [{i}] {msg.Role}: 使用摘要 (\"{(contentToUse.Length > 25 ? contentToUse.Substring(0, 25) + "..." : contentToUse)}\")");
                        }
                        else
                        {
                            fallbackCount++;
                            string statusStr = msg.Summary?.Status.ToString() ?? "无状态";
                            System.Diagnostics.Debug.WriteLine($"  📝 [{i}] {msg.Role}: 降级使用原文 (状态: {statusStr})");
                        }
                        
                        middleMessages.Add(new ChatMessageRecord
                        {
                            Role = msg.Role,
                            OriginalContent = contentToUse  // 注意：这里存储的是"有效内容"
                        });
                    }
                    
                    System.Diagnostics.Debug.WriteLine($"   中间消息统计: 使用摘要={completedCount}, 降级原文={fallbackCount}");

                    // === 5. 提取尾部原文消息 ===
                    explicitMessages = new List<ChatMessageRecord>();
                    for (int i = explicitStart; i < total; i++)
                    {
                        var msg = _state.Messages[i];
                        explicitMessages.Add(new ChatMessageRecord
                        {
                            Role = msg.Role,
                            OriginalContent = msg.OriginalContent
                        });
                    }
                    
                    System.Diagnostics.Debug.WriteLine($"   尾部消息数: {explicitMessages.Count}");
                }
            }
            
            // === 5. 对齐检查：如果第一条显式消息是 Assistant ===
            if (explicitMessages.Count > 0 && explicitMessages[0].Role?.ToLower() == "assistant")
            {
                if (hasSummary)
                {
                    // 有摘要时，保留 Assistant（用户问题在摘要中）
                    System.Diagnostics.Debug.WriteLine($"ℹ️ [ContextBuilder] 开头是 Assistant 消息，有摘要覆盖上下文，保留");
                }
                else
                {
                    // 无摘要时，移除孤立的 Assistant
                    int orphanCount = 0;
                    while (orphanCount < explicitMessages.Count && 
                           explicitMessages[orphanCount].Role?.ToLower() == "assistant")
                    {
                        orphanCount++;
                    }
                    
                    for (int i = 0; i < orphanCount; i++)
                    {
                        explicitMessages.RemoveAt(0);
                    }
                    System.Diagnostics.Debug.WriteLine($"⚠️ [ContextBuilder] 移除 {orphanCount} 条孤立的 Assistant 消息（无摘要）");
                }
            }

            // === 6. 组装 system 提示 ===
            var systemPromptBuilder = new StringBuilder();
            
            if (!string.IsNullOrWhiteSpace(mainSystemPrompt))
            {
                systemPromptBuilder.AppendLine(mainSystemPrompt);
            }

            // === 7. 添加历史摘要（如有） ===
            if (hasSummary)
            {
                System.Diagnostics.Debug.WriteLine($"📚 [ContextBuilder] 添加历史摘要，覆盖 [0..{summaryIndex}]");
                System.Diagnostics.Debug.WriteLine($"   摘要预览: {(globalSummarySnapshot.Length > 80 ? globalSummarySnapshot.Substring(0, 80) + "..." : globalSummarySnapshot)}");
                
                systemPromptBuilder.AppendLine();
                systemPromptBuilder.AppendLine($"─────────── 历史对话背景（覆盖消息 0 到 {summaryIndex}） ───────────");
                systemPromptBuilder.AppendLine(globalSummarySnapshot);
                systemPromptBuilder.AppendLine("───────────────────────────────────────────────");
                systemPromptBuilder.AppendLine();
                systemPromptBuilder.AppendLine("⚠️ 重要提示：以上是历史对话的压缩摘要，仅作为背景参考。");
                systemPromptBuilder.AppendLine("请专注回答用户的【最新问题】（即对话中最后一条 user 消息），不要复述或混淆历史内容。");
            }
            else
            {
                System.Diagnostics.Debug.WriteLine($"ℹ️ [ContextBuilder] 无历史摘要");
            }

            if (systemPromptBuilder.Length > 0)
            {
                result.Add(new ChatMessage
                {
                    Role = "system",
                    Content = systemPromptBuilder.ToString().Trim()
                });
            }

            // === 7.5 首条保留策略：添加第一条用户消息作为"对话起点锚点" ===
            if (_options.KeepFirstUserMessage && firstUserMessage != null)
            {
                // 检查第一条用户消息是否已在尾部显式消息范围内
                bool alreadyInExplicit = firstUserMessageIndex >= explicitStart;
                
                if (!alreadyInExplicit)
                {
                    // 第一条用户消息不在尾部区间，需要额外添加作为锚点
                    result.Add(new ChatMessage
                    {
                        Role = "user",
                        Content = $"【对话起点】{firstUserMessage.OriginalContent}"
                    });
                    
                    System.Diagnostics.Debug.WriteLine($"🔖 [ContextBuilder] 添加首条用户消息作为对话起点锚点");
                    System.Diagnostics.Debug.WriteLine($"   内容: \"{(firstUserMessage.OriginalContent.Length > 50 ? firstUserMessage.OriginalContent.Substring(0, 50) + "..." : firstUserMessage.OriginalContent)}\"");
                    
                    // 添加一个简短的助手确认，保持对话格式的连贯性
                    result.Add(new ChatMessage
                    {
                        Role = "assistant",
                        Content = "好的，我记住了您最初的问题。"
                    });
                }
            }

            // === 7.6 添加中间消息（摘要/原文智能选择） ===
            if (middleMessages != null && middleMessages.Count > 0)
            {
                System.Diagnostics.Debug.WriteLine($"📋 [ContextBuilder] 添加中间消息 ({middleMessages.Count} 条，已智能选择摘要或原文):");
                int midIdx = 0;
                foreach (var msg in middleMessages)
                {
                    if (string.IsNullOrWhiteSpace(msg.OriginalContent))
                    {
                        midIdx++;
                        continue;
                    }

                    int actualIndex = middleStart + midIdx;
                    string preview = msg.OriginalContent.Length > 30 
                        ? msg.OriginalContent.Substring(0, 30) + "..." 
                        : msg.OriginalContent;
                    System.Diagnostics.Debug.WriteLine($"  ✅ [{actualIndex}] {msg.Role}: \"{preview.Replace("\n", "\\n")}\"");

                    result.Add(new ChatMessage
                    {
                        Role = msg.Role,
                        Content = msg.OriginalContent
                    });
                    midIdx++;
                }
            }

            // === 8. 添加尾部显式消息（始终原文） ===
            System.Diagnostics.Debug.WriteLine($"📋 [ContextBuilder] 添加尾部消息 ({explicitMessages.Count} 条，始终原文):");
            int msgIndex = 0;
            int skippedCount = 0;
            foreach (var msg in explicitMessages)
            {
                if (string.IsNullOrWhiteSpace(msg.OriginalContent))
                {
                    System.Diagnostics.Debug.WriteLine($"  ⏭️ [{explicitStart + msgIndex}] 跳过空消息: Role={msg.Role}");
                    skippedCount++;
                    msgIndex++;
                    continue;
                }

                int actualIndex = explicitStart + msgIndex;
                string marker;
                if (msgIndex >= explicitMessages.Count - 2)
                {
                    marker = " 🔴【当前轮次】";
                }
                else
                {
                    marker = " 📋【尾部原文】";
                }
                
                string preview = msg.OriginalContent.Length > 30 
                    ? msg.OriginalContent.Substring(0, 30) + "..." 
                    : msg.OriginalContent;
                System.Diagnostics.Debug.WriteLine($"  ✅ [{actualIndex}] {msg.Role}: \"{preview.Replace("\n", "\\n")}\"{marker}");

                result.Add(new ChatMessage
                {
                    Role = msg.Role,
                    Content = msg.OriginalContent
                });
                msgIndex++;
            }

            // === 9. 最终日志 ===
            int middleCount = middleMessages?.Count ?? 0;
            int actualExplicitCount = result.Count - (systemPromptBuilder.Length > 0 ? 1 : 0); // 减去 system 消息
            int summaryCoveredCount = hasSummary ? summaryIndex + 1 : 0;
            
            System.Diagnostics.Debug.WriteLine($"📦 [ContextBuilder] 构建完成:");
            System.Diagnostics.Debug.WriteLine($"   total={total}, hasSummary={hasSummary}");
            System.Diagnostics.Debug.WriteLine($"   summaryIndex={summaryIndex}, explicitStart={explicitStart}");
            System.Diagnostics.Debug.WriteLine($"   摘要覆盖消息数: {summaryCoveredCount}");
            System.Diagnostics.Debug.WriteLine($"   显式发送消息数: {actualExplicitCount}");
            System.Diagnostics.Debug.WriteLine($"   apiMessages.Count={result.Count}");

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
        public SummaryStatusInfo GetSummaryStatus()
        {
            lock (_state.SyncRoot)
            {
                return new SummaryStatusInfo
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
    /// 摘要状态信息（用于调试和监控）
    /// </summary>
    public class SummaryStatusInfo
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


