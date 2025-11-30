using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OMNINET.Models;

namespace OMNINET.Services
{
    /// <summary>
    /// 逐条消息的异步摘要管理器
    /// 
    /// ⭐⭐⭐ 核心设计原则：
    /// 1. 每条消息都有独立的摘要状态 (Pending/Processing/Completed/Failed)
    /// 2. 异步非阻塞：不影响主对话流程
    /// 3. 降级策略：摘要未完成或失败时使用原文
    /// 4. 自动重试：失败的摘要任务在下次加载时重试
    /// 5. 线程安全：使用锁保护并发访问
    /// </summary>
    public class MessageSummaryManager
    {
        private readonly ConversationState _state;
        private readonly IMessageSummarizer _summarizer;
        private readonly ContextBuildOptions _options;

        // 待处理消息队列（线程安全）
        private readonly ConcurrentQueue<string> _pendingQueue = new ConcurrentQueue<string>();
        
        // 后台任务控制
        private Task _workerTask;
        private volatile bool _isShuttingDown;
        private volatile bool _isRunning;
        private CancellationTokenSource _cts;
        private readonly object _workerLock = new object();

        // 摘要请求超时时间（秒）
        private const int SummaryTimeoutSeconds = 30;

        /// <summary>
        /// 单条消息摘要完成事件
        /// </summary>
        public event EventHandler<MessageSummaryEventArgs> MessageSummarized;

        /// <summary>
        /// 摘要错误事件
        /// </summary>
        public event EventHandler<MessageSummaryErrorEventArgs> SummaryError;

        /// <summary>
        /// 创建 MessageSummaryManager 实例
        /// </summary>
        public MessageSummaryManager(
            ConversationState state,
            IMessageSummarizer summarizer,
            ContextBuildOptions options = null)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _summarizer = summarizer ?? throw new ArgumentNullException(nameof(summarizer));
            _options = options ?? ContextBuildOptions.Default;
        }

        /// <summary>
        /// 将消息加入摘要队列
        /// 
        /// 调用时机：
        /// 1. 发送用户消息后
        /// 2. 收到助手回复后
        /// </summary>
        /// <param name="msgId">消息 ID</param>
        public void EnqueueMessage(string msgId)
        {
            if (string.IsNullOrWhiteSpace(msgId)) return;
            if (_isShuttingDown) return;
            if (!_options.EnableSummary) return;
            if (!_summarizer.IsAvailable) return;

            // 检查消息是否需要摘要
            ChatMessageRecord record = null;
            lock (_state.SyncRoot)
            {
                record = _state.Messages.FirstOrDefault(m => m.MsgId == msgId);
            }

            if (record == null) return;
            if (!record.NeedsSummary(_options.MinContentLengthForSummary)) return;

            // 标记为待处理
            lock (_state.SyncRoot)
            {
                if (record.Summary == null)
                    record.Summary = new MessageSummary();
                record.Summary.Status = SummaryStatus.Pending;
            }

            // 加入队列
            _pendingQueue.Enqueue(msgId);
            
            System.Diagnostics.Debug.WriteLine($"📥 [MsgSummary] 消息 {msgId.Substring(0, 8)}... 加入摘要队列");

            // 启动后台处理器
            EnsureWorkerRunning();
        }

        /// <summary>
        /// 批量加入摘要队列（用于重试失败的消息）
        /// </summary>
        public void EnqueuePendingAndFailedMessages()
        {
            if (_isShuttingDown) return;
            if (!_options.EnableSummary) return;
            if (!_summarizer.IsAvailable) return;

            List<string> toEnqueue = new List<string>();

            lock (_state.SyncRoot)
            {
                foreach (var msg in _state.Messages)
                {
                    if (msg.NeedsSummary(_options.MinContentLengthForSummary))
                    {
                        toEnqueue.Add(msg.MsgId);
                    }
                }
            }

            foreach (var msgId in toEnqueue)
            {
                _pendingQueue.Enqueue(msgId);
            }

            if (toEnqueue.Count > 0)
            {
                System.Diagnostics.Debug.WriteLine($"📥 [MsgSummary] 批量加入 {toEnqueue.Count} 条消息到摘要队列");
                EnsureWorkerRunning();
            }
        }

        /// <summary>
        /// 确保后台工作器在运行
        /// </summary>
        private void EnsureWorkerRunning()
        {
            lock (_workerLock)
            {
                if (_isRunning && _workerTask != null && !_workerTask.IsCompleted)
                {
                    return;
                }

                _cts?.Cancel();
                _cts?.Dispose();
                _cts = new CancellationTokenSource();
                
                _isRunning = true;
                _workerTask = Task.Run(() => WorkerLoopAsync(_cts.Token));
                
                System.Diagnostics.Debug.WriteLine("🚀 [MsgSummary] 启动后台摘要任务");
            }
        }

        /// <summary>
        /// 后台工作循环
        /// </summary>
        private async Task WorkerLoopAsync(CancellationToken cancellationToken)
        {
            try
            {
                while (!_isShuttingDown && !cancellationToken.IsCancellationRequested)
                {
                    if (!_pendingQueue.TryDequeue(out var msgId))
                    {
                        // 队列空了，退出循环
                        break;
                    }

                    try
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        await ProcessMessageAsync(msgId, cancellationToken).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        // 被取消，重新入队
                        _pendingQueue.Enqueue(msgId);
                        throw;
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"❌ [MsgSummary] 处理消息 {msgId} 失败: {ex.Message}");
                    }

                    // 短暂延迟，避免 API 请求过于频繁
                    await Task.Delay(100, cancellationToken).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                System.Diagnostics.Debug.WriteLine("⏹️ [MsgSummary] 后台任务被取消");
            }
            finally
            {
                lock (_workerLock)
                {
                    _isRunning = false;
                }
                System.Diagnostics.Debug.WriteLine("✅ [MsgSummary] 后台任务结束");
            }
        }

        /// <summary>
        /// 处理单条消息的摘要
        /// </summary>
        private async Task ProcessMessageAsync(string msgId, CancellationToken cancellationToken)
        {
            ChatMessageRecord record = null;
            string originalContent = null;

            // 1. 获取消息内容（加锁读取）
            lock (_state.SyncRoot)
            {
                record = _state.Messages.FirstOrDefault(m => m.MsgId == msgId);
                if (record == null)
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ [MsgSummary] 消息 {msgId} 不存在");
                    return;
                }

                // 再次检查是否需要摘要
                if (!record.NeedsSummary(_options.MinContentLengthForSummary))
                {
                    System.Diagnostics.Debug.WriteLine($"⏭️ [MsgSummary] 消息 {msgId.Substring(0, 8)}... 不需要摘要");
                    return;
                }

                // 标记为处理中
                if (record.Summary == null)
                    record.Summary = new MessageSummary();
                record.Summary.Status = SummaryStatus.Processing;
                
                originalContent = record.OriginalContent;
            }

            System.Diagnostics.Debug.WriteLine($"🔄 [MsgSummary] 开始处理消息 {msgId.Substring(0, 8)}..., 内容长度: {originalContent?.Length ?? 0}");

            // 2. 调用 gpt-5-nano 生成摘要（带超时控制）
            string summaryContent = null;
            string errorMessage = null;
            bool success = false;

            try
            {
                using (var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(SummaryTimeoutSeconds)))
                using (var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token))
                {
                    // 构造摘要提示词
                    string prompt = $"请简要概括以下消息的核心信息，保留关键实体和意图，不超过 {_options.ParagraphSummaryMaxChars} 个汉字：\n\n{originalContent}";

                    var summaryTask = _summarizer.SummarizeAsync(originalContent, _options.ParagraphSummaryMaxChars);
                    
                    // 等待任务完成或超时
                    if (await Task.WhenAny(summaryTask, Task.Delay(TimeSpan.FromSeconds(SummaryTimeoutSeconds), linkedCts.Token)) == summaryTask)
                    {
                        summaryContent = await summaryTask;
                        success = !string.IsNullOrWhiteSpace(summaryContent);
                        
                        if (!success)
                        {
                            errorMessage = _summarizer.LastError ?? "摘要返回为空";
                        }
                    }
                    else
                    {
                        errorMessage = $"摘要请求超时（{SummaryTimeoutSeconds}秒）";
                    }
                }
            }
            catch (OperationCanceledException)
            {
                errorMessage = "摘要任务被取消";
                throw;
            }
            catch (Exception ex)
            {
                errorMessage = $"摘要生成异常: {ex.Message}";
            }

            // 3. 更新消息状态（加锁写入）
            lock (_state.SyncRoot)
            {
                // 重新获取记录（防止并发修改）
                record = _state.Messages.FirstOrDefault(m => m.MsgId == msgId);
                if (record == null) return;

                if (record.Summary == null)
                    record.Summary = new MessageSummary();

                if (success)
                {
                    record.Summary.Status = SummaryStatus.Completed;
                    record.Summary.Content = summaryContent;
                    record.Summary.ErrorMessage = null;
                    record.Summary.CompletedAt = DateTime.Now;
                    
                    // 同时更新兼容字段
                    record.CompressedContent = summaryContent;
                    record.CompressionState = CompressionState.Summarized;
                    
                    System.Diagnostics.Debug.WriteLine($"✅ [MsgSummary] 消息 {msgId.Substring(0, 8)}... 摘要完成: \"{(summaryContent.Length > 30 ? summaryContent.Substring(0, 30) + "..." : summaryContent)}\"");
                }
                else
                {
                    record.Summary.Status = SummaryStatus.Failed;
                    record.Summary.ErrorMessage = errorMessage;
                    record.Summary.RetryCount++;
                    
                    System.Diagnostics.Debug.WriteLine($"❌ [MsgSummary] 消息 {msgId.Substring(0, 8)}... 摘要失败 (第 {record.Summary.RetryCount} 次): {errorMessage}");
                }
            }

            // 4. 触发事件
            if (success)
            {
                OnMessageSummarized(msgId, summaryContent);
            }
            else
            {
                OnSummaryError(msgId, errorMessage);
            }
        }

        /// <summary>
        /// 触发摘要完成事件
        /// </summary>
        protected virtual void OnMessageSummarized(string msgId, string summary)
        {
            MessageSummarized?.Invoke(this, new MessageSummaryEventArgs
            {
                MsgId = msgId,
                Summary = summary,
                ConversationId = _state.ConversationId
            });
        }

        /// <summary>
        /// 触发摘要错误事件
        /// </summary>
        protected virtual void OnSummaryError(string msgId, string errorMessage)
        {
            SummaryError?.Invoke(this, new MessageSummaryErrorEventArgs
            {
                MsgId = msgId,
                ErrorMessage = errorMessage,
                ConversationId = _state.ConversationId
            });
        }

        /// <summary>
        /// 获取摘要统计信息
        /// </summary>
        public SummaryStatistics GetStatistics()
        {
            var stats = new SummaryStatistics();

            lock (_state.SyncRoot)
            {
                foreach (var msg in _state.Messages)
                {
                    stats.TotalMessages++;
                    
                    switch (msg.Summary?.Status)
                    {
                        case SummaryStatus.Completed:
                            stats.CompletedCount++;
                            break;
                        case SummaryStatus.Processing:
                            stats.ProcessingCount++;
                            break;
                        case SummaryStatus.Failed:
                            stats.FailedCount++;
                            break;
                        case SummaryStatus.Pending:
                        default:
                            stats.PendingCount++;
                            break;
                    }
                }

                stats.QueueLength = _pendingQueue.Count;
            }

            return stats;
        }

        /// <summary>
        /// 优雅关闭
        /// </summary>
        public async Task ShutdownAsync(TimeSpan timeout)
        {
            _isShuttingDown = true;
            
            System.Diagnostics.Debug.WriteLine("🛑 [MsgSummary] 开始关闭...");

            try
            {
                _cts?.Cancel();
            }
            catch (ObjectDisposedException) { }

            Task runningTask;
            lock (_workerLock)
            {
                runningTask = _workerTask;
            }

            if (runningTask != null && !runningTask.IsCompleted)
            {
                try
                {
                    var completedTask = await Task.WhenAny(runningTask, Task.Delay(timeout));
                    if (completedTask != runningTask)
                    {
                        System.Diagnostics.Debug.WriteLine("⚠️ [MsgSummary] 后台任务未能在超时时间内完成");
                    }
                }
                catch { }
            }

            try
            {
                _cts?.Dispose();
                _cts = null;
            }
            catch (ObjectDisposedException) { }

            System.Diagnostics.Debug.WriteLine("✅ [MsgSummary] 已关闭");
        }
    }

    /// <summary>
    /// 摘要统计信息
    /// </summary>
    public class SummaryStatistics
    {
        public int TotalMessages { get; set; }
        public int PendingCount { get; set; }
        public int ProcessingCount { get; set; }
        public int CompletedCount { get; set; }
        public int FailedCount { get; set; }
        public int QueueLength { get; set; }

        public override string ToString()
        {
            return $"总消息: {TotalMessages}, 待处理: {PendingCount}, 处理中: {ProcessingCount}, " +
                   $"已完成: {CompletedCount}, 失败: {FailedCount}, 队列长度: {QueueLength}";
        }
    }

    /// <summary>
    /// 消息摘要完成事件参数
    /// </summary>
    public class MessageSummaryEventArgs : EventArgs
    {
        public string MsgId { get; set; }
        public string Summary { get; set; }
        public string ConversationId { get; set; }
    }

    /// <summary>
    /// 消息摘要错误事件参数
    /// </summary>
    public class MessageSummaryErrorEventArgs : EventArgs
    {
        public string MsgId { get; set; }
        public string ErrorMessage { get; set; }
        public string ConversationId { get; set; }
    }
}

