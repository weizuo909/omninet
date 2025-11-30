using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using OMNINET.Models;

namespace OMNINET.Services
{
    /// <summary>
    /// 对话记忆服务
    /// 管理对话摘要系统，提供与 MainViewModel 的简单集成接口
    /// 
    /// ⭐⭐⭐ 核心功能：
    /// 1. 逐条消息的异步摘要处理
    /// 2. 智能降级策略（摘要未完成时使用原文）
    /// 3. 失败重试机制
    /// 4. 线程安全的状态管理
    /// 
    /// 使用方法：
    /// 1. 在发送消息前调用 PrepareMessagesWithSummary() 获取带摘要的消息列表
    /// 2. 在收到回复后调用 OnMessageReceived() 触发后台摘要更新
    /// 3. 摘要会自动保存到 Conversation 对象中
    /// </summary>
    public class ConversationMemoryService
    {
        private readonly Dictionary<string, ConversationState> _stateCache;
        private readonly Dictionary<string, ConversationSummaryManager> _globalSummaryManagerCache;
        private readonly Dictionary<string, MessageSummaryManager> _messageSummaryManagerCache;
        private readonly ContextBuildOptions _options;
        
        private HttpClient _httpClient;
        private string _apiKey;
        private string _baseUrl;
        private string _modelName;

        /// <summary>
        /// 摘要更新完成时触发的事件（全局摘要）
        /// </summary>
        public event EventHandler<SummaryUpdatedEventArgs> SummaryUpdated;

        /// <summary>
        /// 单条消息摘要完成时触发的事件
        /// </summary>
        public event EventHandler<MessageSummaryEventArgs> MessageSummarized;

        /// <summary>
        /// 创建对话记忆服务实例
        /// </summary>
        public ConversationMemoryService(ContextBuildOptions options = null)
        {
            _options = options ?? ContextBuildOptions.Default;
            _stateCache = new Dictionary<string, ConversationState>();
            _globalSummaryManagerCache = new Dictionary<string, ConversationSummaryManager>();
            _messageSummaryManagerCache = new Dictionary<string, MessageSummaryManager>();
        }

        /// <summary>
        /// 配置摘要器的 API 连接
        /// </summary>
        /// <param name="apiKey">API 密钥</param>
        /// <param name="baseUrl">API 基础 URL（可选）</param>
        /// <param name="modelName">摘要模型名称（可选，默认 gpt-5-nano）</param>
        public void ConfigureSummarizer(string apiKey, string baseUrl = null, string modelName = null)
        {
            _apiKey = apiKey;
            _baseUrl = baseUrl;
            _modelName = modelName ?? _options.SummaryModelName;

            // 创建共享的 HttpClient
            if (_httpClient == null)
            {
                _httpClient = new HttpClient();
                _httpClient.Timeout = TimeSpan.FromMinutes(2);
            }

            System.Diagnostics.Debug.WriteLine($"✅ [MemoryService] 摘要器已配置: Model={_modelName}");
        }

        /// <summary>
        /// 检查摘要器是否已配置
        /// </summary>
        public bool IsSummarizerConfigured => !string.IsNullOrWhiteSpace(_apiKey) && _httpClient != null;

        /// <summary>
        /// 获取或创建对话状态
        /// </summary>
        private ConversationState GetOrCreateState(Conversation conversation)
        {
            if (conversation == null) return null;

            if (!_stateCache.TryGetValue(conversation.Id, out var state))
            {
                // 从 Conversation 创建状态
                state = ConversationState.FromConversation(conversation);
                _stateCache[conversation.Id] = state;

                System.Diagnostics.Debug.WriteLine($"📦 [MemoryService] 创建对话状态: {conversation.Id}, 消息数: {state.Messages.Count}");
            }

            return state;
        }

        /// <summary>
        /// 获取或创建全局摘要管理器
        /// </summary>
        private ConversationSummaryManager GetOrCreateGlobalSummaryManager(Conversation conversation)
        {
            if (conversation == null || !IsSummarizerConfigured) return null;

            if (!_globalSummaryManagerCache.TryGetValue(conversation.Id, out var manager))
            {
                var state = GetOrCreateState(conversation);
                var summarizer = new Gpt5NanoSummarizer(_httpClient, _apiKey, _baseUrl, _modelName);
                manager = new ConversationSummaryManager(state, summarizer, _options);

                // 转发摘要更新事件
                manager.SummaryUpdated += (s, e) =>
                {
                    // 同步摘要到 Conversation 对象
                    conversation.GlobalSummary = e.NewSummary;
                    conversation.GlobalSummaryUpToIndex = e.UpToIndex;
                    conversation.SummaryUpdatedAt = DateTime.Now;
                    
                    System.Diagnostics.Debug.WriteLine($"💾 [MemoryService] 全局摘要已保存到对话: {conversation.Title}");
                    System.Diagnostics.Debug.WriteLine($"   📊 摘要长度: {e.NewSummary?.Length ?? 0} 字符，覆盖到索引: {e.UpToIndex}");
                    System.Diagnostics.Debug.WriteLine($"   📝 摘要预览: {(e.NewSummary?.Length > 80 ? e.NewSummary.Substring(0, 80) + "..." : e.NewSummary)}");

                    SummaryUpdated?.Invoke(this, e);
                };

                _globalSummaryManagerCache[conversation.Id] = manager;

                System.Diagnostics.Debug.WriteLine($"🔧 [MemoryService] 创建全局摘要管理器: {conversation.Id}");
            }

            return manager;
        }

        /// <summary>
        /// 获取或创建逐条消息摘要管理器
        /// </summary>
        private MessageSummaryManager GetOrCreateMessageSummaryManager(Conversation conversation)
        {
            if (conversation == null || !IsSummarizerConfigured) return null;

            if (!_messageSummaryManagerCache.TryGetValue(conversation.Id, out var manager))
            {
                var state = GetOrCreateState(conversation);
                var summarizer = new Gpt5NanoSummarizer(_httpClient, _apiKey, _baseUrl, _modelName);
                manager = new MessageSummaryManager(state, summarizer, _options);

                // 转发消息摘要完成事件
                manager.MessageSummarized += (s, e) =>
                {
                    System.Diagnostics.Debug.WriteLine($"✅ [MemoryService] 消息 {e.MsgId?.Substring(0, 8)}... 摘要完成");
                    MessageSummarized?.Invoke(this, e);
                };

                // 转发摘要错误事件
                manager.SummaryError += (s, e) =>
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ [MemoryService] 消息 {e.MsgId?.Substring(0, 8)}... 摘要失败: {e.ErrorMessage}");
                };

                _messageSummaryManagerCache[conversation.Id] = manager;

                System.Diagnostics.Debug.WriteLine($"🔧 [MemoryService] 创建逐条消息摘要管理器: {conversation.Id}");

                // ⭐ 启动时重试失败的消息
                manager.EnqueuePendingAndFailedMessages();
            }

            return manager;
        }

        /// <summary>
        /// 准备带摘要的消息列表（供 API 调用使用）
        /// 
        /// 该方法会：
        /// 1. 读取当前对话的全局摘要
        /// 2. 获取尾部原文消息
        /// 3. 构建完整的上下文消息列表
        /// </summary>
        /// <param name="conversation">当前对话</param>
        /// <param name="mainSystemPrompt">主系统提示词</param>
        /// <param name="latestUserMessage">最新的用户消息（必须传入！）</param>
        /// <returns>构建好的消息列表</returns>
        public List<Message> PrepareMessagesWithSummary(
            Conversation conversation,
            string mainSystemPrompt,
            Message latestUserMessage = null)
        {
            if (conversation == null || !conversation.EnableSummary || !_options.EnableSummary)
            {
                // 摘要未启用，返回 null 表示使用传统方式
                return null;
            }

            var state = GetOrCreateState(conversation);
            if (state == null) return null;

            // ⭐ 重要：完全重建状态的消息列表，只包含非空消息
            // 这样可以避免缓存状态与对话消息不一致的问题
            RebuildStateMessages(conversation, state);

            var builder = new ConversationContextBuilder(state, _options);
            var messages = builder.BuildAsMessages(mainSystemPrompt);

            // 如果有最新用户消息需要附件，替换最后一条用户消息
            if (latestUserMessage != null && latestUserMessage.Attachments?.Count > 0)
            {
                // 找到最后一条用户消息并替换
                for (int i = messages.Count - 1; i >= 0; i--)
                {
                    if (messages[i].Role == MessageRole.User)
                    {
                        messages[i].Attachments = latestUserMessage.Attachments;
                        break;
                    }
                }
            }

            var status = builder.GetSummaryStatus();
            System.Diagnostics.Debug.WriteLine($"📝 [MemoryService] 构建上下文: {status}");

            return messages;
        }
        
        /// <summary>
        /// 完全重建状态的消息列表（从对话消息重建）
        /// 
        /// ⭐⭐⭐ 核心设计原则：
        /// 1. state.Messages 的索引必须与 conversation.Messages 保持一致
        /// 2. 只允许跳过「尾部空 Assistant 占位」，中间的消息不能跳过
        /// 3. 必须同步 GlobalSummary 和 GlobalSummaryUpToIndex
        /// 4. 如果摘要索引超界，钳制到合法范围
        /// </summary>
        private void RebuildStateMessages(Conversation conversation, ConversationState state)
        {
            if (conversation?.Messages == null) return;
            
            lock (state.SyncRoot)
            {
                // 1. 先同步摘要字段（在重建消息列表之前）
                state.GlobalSummary = conversation.GlobalSummary ?? string.Empty;
                state.GlobalSummaryUpToIndex = conversation.GlobalSummaryUpToIndex;
                
                // 清空现有消息
                state.Messages.Clear();
                
                System.Diagnostics.Debug.WriteLine($"🔄 [Rebuild] 从对话重建状态");
                System.Diagnostics.Debug.WriteLine($"   对话消息数: {conversation.Messages.Count}");
                System.Diagnostics.Debug.WriteLine($"   摘要长度: {conversation.GlobalSummary?.Length ?? 0}");
                System.Diagnostics.Debug.WriteLine($"   原始摘要索引: {conversation.GlobalSummaryUpToIndex}");
                
                int addedCount = 0;
                int skippedTailEmpty = 0;
                
                // 2. 构建消息列表：保证索引是"时间顺序的完整序列"
                //    只允许跳过"最后一个且内容为空"的 Assistant 占位
                for (int i = 0; i < conversation.Messages.Count; i++)
                {
                    var msg = conversation.Messages[i];
                    
                    // 只允许跳过尾部空 Assistant 占位（最后一条且内容为空）
                    bool isLastMessage = (i == conversation.Messages.Count - 1);
                    bool isEmptyAssistant = msg.Role == MessageRole.Assistant && 
                                            string.IsNullOrWhiteSpace(msg.Content);
                    
                    if (isLastMessage && isEmptyAssistant)
                    {
                        skippedTailEmpty++;
                        System.Diagnostics.Debug.WriteLine($"  ⏭️ [Rebuild] 跳过尾部空助手消息[{i}]");
                        continue;
                    }
                    
                    // 添加消息到 state（保持与 conversation 索引对应）
                    var record = ChatMessageRecord.FromMessage(msg);
                    if (record != null)
                    {
                        state.Messages.Add(record);
                        addedCount++;
                        
                        string preview = (msg.Content?.Length ?? 0) > 40 
                            ? msg.Content.Substring(0, 40).Replace("\n", "\\n") + "..." 
                            : (msg.Content ?? "").Replace("\n", "\\n");
                        int stateIndex = state.Messages.Count - 1;
                        string marker = stateIndex <= state.GlobalSummaryUpToIndex 
                            ? " 📚【已摘要】" 
                            : " 📋【原文】";
                        System.Diagnostics.Debug.WriteLine($"  ✅ [Rebuild] 消息[{stateIndex}]: {msg.Role} = \"{preview}\"{marker}");
                    }
                }
                
                int total = state.Messages.Count;
                
                // 3. 根据当前的消息数量，纠正 SummaryCoveredIndex
                if (string.IsNullOrWhiteSpace(state.GlobalSummary) || state.GlobalSummaryUpToIndex < 0)
                {
                    // 没有摘要，索引设为 -1
                    if (state.GlobalSummaryUpToIndex != -1)
                    {
                        System.Diagnostics.Debug.WriteLine($"  ⚠️ [Rebuild] 无摘要但索引不为-1，修正为 -1");
                        state.GlobalSummaryUpToIndex = -1;
                    }
                }
                else if (state.GlobalSummaryUpToIndex >= total)
                {
                    // 如果摘要索引超出了当前消息数量，说明历史上有过裁剪/删除
                    // 钳制到最后一条消息，避免后续抛异常
                    int oldIndex = state.GlobalSummaryUpToIndex;
                    state.GlobalSummaryUpToIndex = total > 0 ? total - 1 : -1;
                    System.Diagnostics.Debug.WriteLine($"  ⚠️ [Rebuild] SummaryCoveredIndex={oldIndex} 超界，修正为 {state.GlobalSummaryUpToIndex}");
                }
                
                System.Diagnostics.Debug.WriteLine($"✅ [Rebuild] 完成:");
                System.Diagnostics.Debug.WriteLine($"   消息数: {addedCount}, 跳过尾部空消息: {skippedTailEmpty}");
                System.Diagnostics.Debug.WriteLine($"   摘要覆盖索引: {state.GlobalSummaryUpToIndex}");
                System.Diagnostics.Debug.WriteLine($"   有效摘要: {!string.IsNullOrWhiteSpace(state.GlobalSummary)}");
            }
        }

        /// <summary>
        /// 在消息收到后调用，同步状态并触发后台摘要更新
        /// 
        /// ⭐⭐⭐ 核心逻辑：
        /// 1. 将新消息添加到状态（标记为 Pending）
        /// 2. 触发逐条消息的异步摘要任务
        /// 3. 触发全局摘要的异步更新任务
        /// </summary>
        /// <param name="conversation">当前对话</param>
        /// <param name="userMessage">用户消息</param>
        /// <param name="assistantMessage">助手回复</param>
        public void OnMessageReceived(Conversation conversation, Message userMessage, Message assistantMessage)
        {
            if (conversation == null || !conversation.EnableSummary || !_options.EnableSummary)
            {
                return;
            }

            var state = GetOrCreateState(conversation);
            if (state == null) return;

            string userMsgId = null;
            string assistantMsgId = null;

            // 添加用户消息到状态
            if (userMessage != null && !string.IsNullOrWhiteSpace(userMessage.Content))
            {
                lock (state.SyncRoot)
                {
                    // 检查是否已添加（避免重复）
                    if (!state.Messages.Any(m => m.OriginalContent == userMessage.Content && 
                        m.Timestamp == userMessage.Timestamp))
                    {
                        var record = new ChatMessageRecord
                        {
                            MsgId = Guid.NewGuid().ToString(),
                            Role = "user",
                            OriginalContent = userMessage.Content,
                            CompressionState = CompressionState.Raw,
                            Summary = new MessageSummary { Status = SummaryStatus.Pending },
                            Timestamp = userMessage.Timestamp
                        };
                        state.Messages.Add(record);
                        userMsgId = record.MsgId;
                        
                        System.Diagnostics.Debug.WriteLine($"📥 [MemoryService] 添加用户消息: {userMsgId.Substring(0, 8)}..., 状态: Pending");
                    }
                }
            }

            // 添加助手消息到状态
            if (assistantMessage != null && !string.IsNullOrWhiteSpace(assistantMessage.Content))
            {
                lock (state.SyncRoot)
                {
                    // 检查是否已添加（避免重复）
                    if (!state.Messages.Any(m => m.OriginalContent == assistantMessage.Content && 
                        m.Timestamp == assistantMessage.Timestamp))
                    {
                        var record = new ChatMessageRecord
                        {
                            MsgId = Guid.NewGuid().ToString(),
                            Role = "assistant",
                            OriginalContent = assistantMessage.Content,
                            CompressionState = CompressionState.Raw,
                            Summary = new MessageSummary { Status = SummaryStatus.Pending },
                            Timestamp = assistantMessage.Timestamp
                        };
                        state.Messages.Add(record);
                        assistantMsgId = record.MsgId;
                        
                        System.Diagnostics.Debug.WriteLine($"📥 [MemoryService] 添加助手消息: {assistantMsgId.Substring(0, 8)}..., 状态: Pending");
                    }
                }
            }

            // ⭐ 触发逐条消息的异步摘要任务
            var msgSummaryManager = GetOrCreateMessageSummaryManager(conversation);
            if (msgSummaryManager != null)
            {
                if (!string.IsNullOrWhiteSpace(userMsgId))
                {
                    msgSummaryManager.EnqueueMessage(userMsgId);
                }
                if (!string.IsNullOrWhiteSpace(assistantMsgId))
                {
                    msgSummaryManager.EnqueueMessage(assistantMsgId);
                }
            }

            // ⭐ 触发全局摘要的异步更新任务
            var globalSummaryManager = GetOrCreateGlobalSummaryManager(conversation);
            globalSummaryManager?.TriggerBackgroundUpdate();

            System.Diagnostics.Debug.WriteLine($"🔄 [MemoryService] 消息已同步，已触发摘要更新（逐条 + 全局）");
        }

        /// <summary>
        /// 同步 Conversation 的消息到 ConversationState
        /// </summary>
        private void SyncMessagesToState(Conversation conversation, ConversationState state)
        {
            if (conversation?.Messages == null) return;

            lock (state.SyncRoot)
            {
                int stateMsgCount = state.Messages.Count;
                int convMsgCount = conversation.Messages.Count;
                
                System.Diagnostics.Debug.WriteLine($"🔄 [Sync] 同步前: State消息={stateMsgCount}, Conversation消息={convMsgCount}");
                
                // 如果状态中的消息数量小于对话中的消息数量，说明有新消息需要同步
                if (stateMsgCount < convMsgCount)
                {
                    int syncCount = 0;
                    for (int i = stateMsgCount; i < convMsgCount; i++)
                    {
                        var msg = conversation.Messages[i];
                        var record = ChatMessageRecord.FromMessage(msg);
                        if (record != null)
                        {
                            state.Messages.Add(record);
                            syncCount++;
                            System.Diagnostics.Debug.WriteLine($"  📥 [Sync] 添加消息[{i}]: Role={record.Role}, 内容长度={record.OriginalContent?.Length ?? 0}");
                        }
                    }
                    System.Diagnostics.Debug.WriteLine($"✅ [Sync] 同步完成: 新增 {syncCount} 条消息，当前State共 {state.Messages.Count} 条");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine($"ℹ️ [Sync] 无需同步，State消息数已是最新");
                }
            }
        }

        /// <summary>
        /// 清除指定对话的缓存状态
        /// </summary>
        public void ClearCache(string conversationId)
        {
            if (string.IsNullOrWhiteSpace(conversationId)) return;

            _stateCache.Remove(conversationId);
            _globalSummaryManagerCache.Remove(conversationId);
            _messageSummaryManagerCache.Remove(conversationId);

            System.Diagnostics.Debug.WriteLine($"🧹 [MemoryService] 已清除对话缓存: {conversationId}");
        }

        /// <summary>
        /// 清除所有缓存
        /// </summary>
        public void ClearAllCache()
        {
            _stateCache.Clear();
            _globalSummaryManagerCache.Clear();
            _messageSummaryManagerCache.Clear();

            System.Diagnostics.Debug.WriteLine($"🧹 [MemoryService] 已清除所有缓存");
        }

        /// <summary>
        /// 获取对话的摘要状态信息
        /// </summary>
        public SummaryStatusInfo GetSummaryStatus(Conversation conversation)
        {
            if (conversation == null) return null;

            var state = GetOrCreateState(conversation);
            if (state == null) return null;

            var builder = new ConversationContextBuilder(state, _options);
            return builder.GetSummaryStatus();
        }

        /// <summary>
        /// 手动触发指定对话的摘要更新
        /// </summary>
        public void TriggerSummaryUpdate(Conversation conversation)
        {
            if (conversation == null || !conversation.EnableSummary) return;

            // 触发逐条消息摘要（重试失败的任务）
            var msgManager = GetOrCreateMessageSummaryManager(conversation);
            msgManager?.EnqueuePendingAndFailedMessages();

            // 触发全局摘要更新
            var globalManager = GetOrCreateGlobalSummaryManager(conversation);
            globalManager?.TriggerBackgroundUpdate();
        }

        /// <summary>
        /// 获取对话的摘要统计信息
        /// </summary>
        public SummaryStatistics GetMessageSummaryStatistics(Conversation conversation)
        {
            if (conversation == null) return null;

            var msgManager = GetOrCreateMessageSummaryManager(conversation);
            return msgManager?.GetStatistics();
        }

        /// <summary>
        /// 获取构建的摘要提示消息（用于调试）
        /// </summary>
        public string GetSummaryPrompt(Conversation conversation)
        {
            if (conversation == null || string.IsNullOrWhiteSpace(conversation.GlobalSummary))
            {
                return null;
            }

            var sb = new StringBuilder();
            sb.AppendLine("下面是一段对话历史摘要，用于帮助你理解之前发生的背景和已达成的共识：");
            sb.AppendLine();
            sb.AppendLine(conversation.GlobalSummary);
            sb.AppendLine();
            sb.AppendLine("在回答当前用户问题时，请参考以上摘要。");
            sb.AppendLine("如果摘要与最近对话存在冲突，请以最近对话内容为准，不要机械复述摘要。");

            return sb.ToString().Trim();
        }

        /// <summary>
        /// 优雅关闭所有后台摘要任务
        /// </summary>
        /// <param name="timeout">每个管理器的最大等待时间</param>
        public async System.Threading.Tasks.Task ShutdownAsync(TimeSpan timeout)
        {
            int totalManagers = _globalSummaryManagerCache.Count + _messageSummaryManagerCache.Count;
            System.Diagnostics.Debug.WriteLine($"🛑 [MemoryService] 开始关闭，共 {totalManagers} 个摘要管理器");

            var shutdownTasks = new List<System.Threading.Tasks.Task>();

            // 关闭全局摘要管理器
            foreach (var kvp in _globalSummaryManagerCache)
            {
                var manager = kvp.Value;
                shutdownTasks.Add(manager.ShutdownAsync(timeout));
            }

            // 关闭逐条消息摘要管理器
            foreach (var kvp in _messageSummaryManagerCache)
            {
                var manager = kvp.Value;
                shutdownTasks.Add(manager.ShutdownAsync(timeout));
            }

            if (shutdownTasks.Count > 0)
            {
                try
                {
                    await System.Threading.Tasks.Task.WhenAll(shutdownTasks);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ [MemoryService] 关闭时出现异常: {ex.Message}");
                }
            }

            // 清理缓存
            _globalSummaryManagerCache.Clear();
            _messageSummaryManagerCache.Clear();
            _stateCache.Clear();

            // 释放 HttpClient
            try
            {
                _httpClient?.Dispose();
                _httpClient = null;
            }
            catch (ObjectDisposedException)
            {
                // 已被释放，忽略
            }

            System.Diagnostics.Debug.WriteLine("✅ [MemoryService] 已关闭");
        }
    }
}



