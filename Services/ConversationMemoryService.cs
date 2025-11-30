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
    /// 使用方法：
    /// 1. 在发送消息前调用 PrepareMessagesWithSummary() 获取带摘要的消息列表
    /// 2. 在收到回复后调用 OnMessageReceived() 触发后台摘要更新
    /// 3. 摘要会自动保存到 Conversation 对象中
    /// </summary>
    public class ConversationMemoryService
    {
        private readonly Dictionary<string, ConversationState> _stateCache;
        private readonly Dictionary<string, ConversationSummaryManager> _managerCache;
        private readonly ContextBuildOptions _options;
        
        private HttpClient _httpClient;
        private string _apiKey;
        private string _baseUrl;
        private string _modelName;

        /// <summary>
        /// 摘要更新完成时触发的事件
        /// </summary>
        public event EventHandler<SummaryUpdatedEventArgs> SummaryUpdated;

        /// <summary>
        /// 创建对话记忆服务实例
        /// </summary>
        public ConversationMemoryService(ContextBuildOptions options = null)
        {
            _options = options ?? ContextBuildOptions.Default;
            _stateCache = new Dictionary<string, ConversationState>();
            _managerCache = new Dictionary<string, ConversationSummaryManager>();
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
        /// 获取或创建摘要管理器
        /// </summary>
        private ConversationSummaryManager GetOrCreateManager(Conversation conversation)
        {
            if (conversation == null || !IsSummarizerConfigured) return null;

            if (!_managerCache.TryGetValue(conversation.Id, out var manager))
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
                    
                    System.Diagnostics.Debug.WriteLine($"💾 [MemoryService] 摘要已保存到对话: {conversation.Title}");
                    System.Diagnostics.Debug.WriteLine($"   📊 摘要长度: {e.NewSummary?.Length ?? 0} 字符，覆盖到索引: {e.UpToIndex}");
                    System.Diagnostics.Debug.WriteLine($"   📝 摘要预览: {(e.NewSummary?.Length > 80 ? e.NewSummary.Substring(0, 80) + "..." : e.NewSummary)}");

                    SummaryUpdated?.Invoke(this, e);
                };

                _managerCache[conversation.Id] = manager;

                System.Diagnostics.Debug.WriteLine($"🔧 [MemoryService] 创建摘要管理器: {conversation.Id}");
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
        /// 完全重建状态的消息列表（从对话消息重建，只包含非空消息）
        /// 避免缓存状态与对话消息不一致的问题
        /// </summary>
        private void RebuildStateMessages(Conversation conversation, ConversationState state)
        {
            if (conversation?.Messages == null) return;
            
            lock (state.SyncRoot)
            {
                // 清空现有消息
                state.Messages.Clear();
                
                System.Diagnostics.Debug.WriteLine($"🔄 [Rebuild] 从对话重建状态，对话消息数: {conversation.Messages.Count}");
                
                int addedCount = 0;
                int skippedCount = 0;
                
                // 重新添加所有非空消息（排除最后一条如果是空的助手消息）
                for (int i = 0; i < conversation.Messages.Count; i++)
                {
                    var msg = conversation.Messages[i];
                    
                    // 跳过空内容的消息（通常是刚创建的助手消息占位符）
                    if (string.IsNullOrWhiteSpace(msg.Content))
                    {
                        skippedCount++;
                        System.Diagnostics.Debug.WriteLine($"  ⏭️ [Rebuild] 跳过空消息[{i}]: Role={msg.Role}");
                        continue;
                    }
                    
                    var record = ChatMessageRecord.FromMessage(msg);
                    if (record != null)
                    {
                        state.Messages.Add(record);
                        addedCount++;
                        
                        string preview = msg.Content.Length > 40 
                            ? msg.Content.Substring(0, 40).Replace("\n", "\\n") + "..." 
                            : msg.Content.Replace("\n", "\\n");
                        string marker = (i == conversation.Messages.Count - 1 || i == conversation.Messages.Count - 2) 
                            ? " 🔴【当前轮次】" 
                            : " 📜【历史】";
                        System.Diagnostics.Debug.WriteLine($"  ✅ [Rebuild] 添加消息[{i}]: {msg.Role} = \"{preview}\"{marker}");
                    }
                }
                
                System.Diagnostics.Debug.WriteLine($"✅ [Rebuild] 完成: 添加 {addedCount} 条，跳过 {skippedCount} 条空消息");
            }
        }

        /// <summary>
        /// 在消息收到后调用，同步状态并触发后台摘要更新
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

            // 添加用户消息到状态
            if (userMessage != null && !string.IsNullOrWhiteSpace(userMessage.Content))
            {
                lock (state.SyncRoot)
                {
                    // 检查是否已添加（避免重复）
                    if (!state.Messages.Any(m => m.OriginalContent == userMessage.Content && 
                        m.Timestamp == userMessage.Timestamp))
                    {
                        state.Messages.Add(new ChatMessageRecord
                        {
                            Role = "user",
                            OriginalContent = userMessage.Content,
                            CompressionState = CompressionState.Raw,
                            Timestamp = userMessage.Timestamp
                        });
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
                        state.Messages.Add(new ChatMessageRecord
                        {
                            Role = "assistant",
                            OriginalContent = assistantMessage.Content,
                            CompressionState = CompressionState.Raw,
                            Timestamp = assistantMessage.Timestamp
                        });
                    }
                }
            }

            // 触发后台摘要更新
            var manager = GetOrCreateManager(conversation);
            manager?.TriggerBackgroundUpdate();

            System.Diagnostics.Debug.WriteLine($"🔄 [MemoryService] 消息已同步，已触发摘要更新");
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
            _managerCache.Remove(conversationId);

            System.Diagnostics.Debug.WriteLine($"🧹 [MemoryService] 已清除对话缓存: {conversationId}");
        }

        /// <summary>
        /// 清除所有缓存
        /// </summary>
        public void ClearAllCache()
        {
            _stateCache.Clear();
            _managerCache.Clear();

            System.Diagnostics.Debug.WriteLine($"🧹 [MemoryService] 已清除所有缓存");
        }

        /// <summary>
        /// 获取对话的摘要状态信息
        /// </summary>
        public SummaryStatus GetSummaryStatus(Conversation conversation)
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

            var manager = GetOrCreateManager(conversation);
            manager?.TriggerBackgroundUpdate();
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
            System.Diagnostics.Debug.WriteLine($"🛑 [MemoryService] 开始关闭，共 {_managerCache.Count} 个摘要管理器");

            var shutdownTasks = new List<System.Threading.Tasks.Task>();

            foreach (var kvp in _managerCache)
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
            _managerCache.Clear();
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



