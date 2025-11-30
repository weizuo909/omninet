using System;
using System.Net.Http;
using System.Threading.Tasks;
using OMNINET.Models;

namespace OMNINET.Services
{
    /// <summary>
    /// 前台协调器
    /// 对外提供 SendUserMessageAsync 等方法，供 WPF / WebView2 UI 调用
    /// 实现完整的前台交互流程
    /// 
    /// 设计原则：
    /// - 所有摘要逻辑都在后台执行，不阻塞前台 UI 与主模型调用
    /// - 对话速度只受主模型调用耗时影响，不受 nano 摘要影响
    /// - 即使后台摘要失败，前台功能仍然正常
    /// </summary>
    public class ChatOrchestrator
    {
        private readonly ConversationState _conversation;
        private readonly ContextBuildOptions _ctxOptions;
        private readonly IMessageSummarizer _nanoSummarizer;
        private readonly ConversationSummaryManager _summaryManager;
        private readonly IMainModelClient _mainModelClient;

        /// <summary>
        /// 主系统提示词
        /// </summary>
        public string MainSystemPrompt { get; set; }

        /// <summary>
        /// 摘要更新完成时触发的事件
        /// </summary>
        public event EventHandler<SummaryUpdatedEventArgs> SummaryUpdated;

        /// <summary>
        /// 摘要更新失败时触发的事件
        /// </summary>
        public event EventHandler<SummaryErrorEventArgs> SummaryError;

        /// <summary>
        /// 创建 ChatOrchestrator 实例
        /// </summary>
        /// <param name="conversation">会话状态</param>
        /// <param name="mainModelClient">主模型客户端</param>
        /// <param name="httpClientForNano">用于 nano 摘要的 HttpClient</param>
        /// <param name="nanoApiKey">nano 模型的 API 密钥</param>
        /// <param name="nanoBaseUrl">nano 模型的 API 基础 URL（可选）</param>
        /// <param name="nanoModelName">nano 模型名称（可选）</param>
        /// <param name="ctxOptions">上下文构建选项</param>
        public ChatOrchestrator(
            ConversationState conversation,
            IMainModelClient mainModelClient,
            HttpClient httpClientForNano,
            string nanoApiKey,
            string nanoBaseUrl = null,
            string nanoModelName = null,
            ContextBuildOptions ctxOptions = null)
        {
            _conversation = conversation ?? new ConversationState();
            _ctxOptions = ctxOptions ?? ContextBuildOptions.Default;
            _mainModelClient = mainModelClient;

            // 创建 nano 摘要器
            _nanoSummarizer = new Gpt5NanoSummarizer(
                httpClientForNano,
                nanoApiKey,
                nanoBaseUrl,
                nanoModelName ?? _ctxOptions.SummaryModelName);

            // 创建摘要管理器
            _summaryManager = new ConversationSummaryManager(_conversation, _nanoSummarizer, _ctxOptions);

            // 转发摘要事件
            _summaryManager.SummaryUpdated += (s, e) => SummaryUpdated?.Invoke(this, e);
            _summaryManager.SummaryError += (s, e) => SummaryError?.Invoke(this, e);

            // 默认系统提示词
            MainSystemPrompt = "你是一个专业的AI助手，请结合历史摘要和最近对话，给出清晰、准确、有帮助的回答。";
        }

        /// <summary>
        /// 使用已有的摘要器创建 ChatOrchestrator 实例
        /// </summary>
        public ChatOrchestrator(
            ConversationState conversation,
            IMainModelClient mainModelClient,
            IMessageSummarizer summarizer,
            ContextBuildOptions ctxOptions = null)
        {
            _conversation = conversation ?? new ConversationState();
            _ctxOptions = ctxOptions ?? ContextBuildOptions.Default;
            _mainModelClient = mainModelClient;
            _nanoSummarizer = summarizer;

            // 创建摘要管理器
            _summaryManager = new ConversationSummaryManager(_conversation, _nanoSummarizer, _ctxOptions);

            // 转发摘要事件
            _summaryManager.SummaryUpdated += (s, e) => SummaryUpdated?.Invoke(this, e);
            _summaryManager.SummaryError += (s, e) => SummaryError?.Invoke(this, e);

            MainSystemPrompt = "你是一个专业的AI助手，请结合历史摘要和最近对话，给出清晰、准确、有帮助的回答。";
        }

        /// <summary>
        /// 前台调用的主入口：发送用户消息，获取主模型回复（非流式）
        /// 所有摘要逻辑均在后台执行，不阻塞该方法
        /// </summary>
        /// <param name="userInput">用户输入</param>
        /// <returns>主模型的回复</returns>
        public async Task<string> SendUserMessageAsync(string userInput)
        {
            if (string.IsNullOrWhiteSpace(userInput))
                return string.Empty;

            // 1. 写入用户消息（加锁）
            lock (_conversation.SyncRoot)
            {
                _conversation.Messages.Add(new ChatMessageRecord
                {
                    Role = "user",
                    OriginalContent = userInput,
                    CompressionState = CompressionState.Raw,
                    Timestamp = DateTime.UtcNow
                });
            }

            // 2. 构造主模型上下文（使用当前 GlobalSummary + 尾部原文）
            var builder = new ConversationContextBuilder(_conversation, _ctxOptions);
            var ctxMessages = builder.Build(MainSystemPrompt);

            System.Diagnostics.Debug.WriteLine($"🚀 [Orchestrator] 发送消息到主模型，上下文消息数: {ctxMessages.Count}");

            // 3. 调用主模型
            string assistantReply = await _mainModelClient.GetChatCompletionAsync(ctxMessages);

            // 4. 写入助手回复（加锁）
            lock (_conversation.SyncRoot)
            {
                _conversation.Messages.Add(new ChatMessageRecord
                {
                    Role = "assistant",
                    OriginalContent = assistantReply,
                    CompressionState = CompressionState.Raw,
                    Timestamp = DateTime.UtcNow
                });
            }

            // 5. 触发后台摘要更新（不阻塞当前请求）
            _summaryManager.TriggerBackgroundUpdate();

            System.Diagnostics.Debug.WriteLine($"✅ [Orchestrator] 收到回复，长度: {assistantReply?.Length ?? 0} 字符");

            // 6. 返回给前台 UI 显示
            return assistantReply;
        }

        /// <summary>
        /// 前台调用的主入口：发送用户消息，获取主模型流式回复
        /// 所有摘要逻辑均在后台执行，不阻塞该方法
        /// </summary>
        /// <param name="userInput">用户输入</param>
        /// <param name="onChunkReceived">每收到一个文本块时的回调</param>
        /// <param name="cancellationToken">取消令牌</param>
        /// <returns>主模型的完整回复和 Token 使用信息</returns>
        public async Task<MainModelResponse> SendUserMessageStreamAsync(
            string userInput,
            Action<string> onChunkReceived,
            System.Threading.CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(userInput))
                return new MainModelResponse();

            // 1. 写入用户消息（加锁）
            lock (_conversation.SyncRoot)
            {
                _conversation.Messages.Add(new ChatMessageRecord
                {
                    Role = "user",
                    OriginalContent = userInput,
                    CompressionState = CompressionState.Raw,
                    Timestamp = DateTime.UtcNow
                });
            }

            // 2. 构造主模型上下文
            var builder = new ConversationContextBuilder(_conversation, _ctxOptions);
            var ctxMessages = builder.Build(MainSystemPrompt);

            System.Diagnostics.Debug.WriteLine($"🚀 [Orchestrator] 发送流式消息到主模型，上下文消息数: {ctxMessages.Count}");

            // 3. 调用主模型（流式）
            var response = await _mainModelClient.GetChatCompletionStreamAsync(
                ctxMessages,
                onChunkReceived,
                cancellationToken);

            // 4. 写入助手回复（加锁）
            lock (_conversation.SyncRoot)
            {
                _conversation.Messages.Add(new ChatMessageRecord
                {
                    Role = "assistant",
                    OriginalContent = response.Response,
                    CompressionState = CompressionState.Raw,
                    Timestamp = DateTime.UtcNow
                });
            }

            // 5. 触发后台摘要更新（不阻塞当前请求）
            _summaryManager.TriggerBackgroundUpdate();

            System.Diagnostics.Debug.WriteLine($"✅ [Orchestrator] 流式回复完成，长度: {response.Response?.Length ?? 0} 字符");

            return response;
        }

        /// <summary>
        /// 仅添加消息到会话状态（不触发摘要更新）
        /// 用于批量导入历史消息等场景
        /// </summary>
        public void AddMessageWithoutSummary(string role, string content)
        {
            lock (_conversation.SyncRoot)
            {
                _conversation.Messages.Add(new ChatMessageRecord
                {
                    Role = role,
                    OriginalContent = content,
                    CompressionState = CompressionState.Raw,
                    Timestamp = DateTime.UtcNow
                });
            }
        }

        /// <summary>
        /// 手动触发摘要更新
        /// </summary>
        public void TriggerSummaryUpdate()
        {
            _summaryManager.TriggerBackgroundUpdate();
        }

        /// <summary>
        /// 获取当前上下文构建器
        /// </summary>
        public ConversationContextBuilder GetContextBuilder()
        {
            return new ConversationContextBuilder(_conversation, _ctxOptions);
        }

        /// <summary>
        /// 获取当前会话状态
        /// </summary>
        public ConversationState GetConversationState()
        {
            return _conversation;
        }

        /// <summary>
        /// 获取摘要状态信息
        /// </summary>
        public SummaryStatusInfo GetSummaryStatus()
        {
            return GetContextBuilder().GetSummaryStatus();
        }

        /// <summary>
        /// 清空会话状态
        /// </summary>
        public void ClearConversation()
        {
            _conversation.Clear();
        }
    }
}



