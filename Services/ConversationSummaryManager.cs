using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using OMNINET.Models;

namespace OMNINET.Services
{
    /// <summary>
    /// 后台增量更新 ConversationState.GlobalSummary 的管理器
    /// 负责将历史对话压缩成固定长度的全局摘要
    /// 
    /// 设计目标：
    /// - 每轮对话结束后，调用 TriggerBackgroundUpdate() 异步增量更新 GlobalSummary
    /// - 不阻塞前台主对话流程
    /// - 使用"双锁 + 切片策略"避免长时间持有锁
    /// - 支持优雅关闭（CancellationToken）
    /// </summary>
    public class ConversationSummaryManager
    {
        private readonly ConversationState _state;
        private readonly IMessageSummarizer _summarizer;
        private readonly ContextBuildOptions _options;

        private Task _runningTask;
        private volatile bool _hasPending;
        private volatile bool _isShuttingDown;
        private readonly object _workerLock = new object();
        private CancellationTokenSource _shutdownCts;

        /// <summary>
        /// 摘要更新完成时触发的事件
        /// </summary>
        public event EventHandler<SummaryUpdatedEventArgs> SummaryUpdated;

        /// <summary>
        /// 摘要更新失败时触发的事件
        /// </summary>
        public event EventHandler<SummaryErrorEventArgs> SummaryError;

        /// <summary>
        /// 创建 ConversationSummaryManager 实例
        /// </summary>
        public ConversationSummaryManager(
            ConversationState state,
            IMessageSummarizer summarizer,
            ContextBuildOptions options = null)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _summarizer = summarizer ?? throw new ArgumentNullException(nameof(summarizer));
            _options = options ?? ContextBuildOptions.Default;
        }

        /// <summary>
        /// 在每轮对话结束（助手回复写入后）调用，触发后台摘要更新
        /// </summary>
        public void TriggerBackgroundUpdate()
        {
            if (_isShuttingDown)
            {
                System.Diagnostics.Debug.WriteLine("⏭️ [SummaryManager] 正在关闭，跳过更新");
                return;
            }
            
            if (!_options.EnableSummary)
            {
                System.Diagnostics.Debug.WriteLine("⏭️ [SummaryManager] 摘要功能已禁用，跳过更新");
                return;
            }

            if (!_summarizer.IsAvailable)
            {
                System.Diagnostics.Debug.WriteLine("⚠️ [SummaryManager] 摘要器不可用，跳过更新");
                return;
            }

            lock (_workerLock)
            {
                _hasPending = true;

                if (_runningTask == null || _runningTask.IsCompleted)
                {
                    // 创建新的 CancellationTokenSource
                    _shutdownCts?.Dispose();
                    _shutdownCts = new CancellationTokenSource();
                    
                    _runningTask = Task.Run(() => RunWorkerLoopAsync(_shutdownCts.Token));
                    System.Diagnostics.Debug.WriteLine("🚀 [SummaryManager] 启动后台摘要任务");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine("📋 [SummaryManager] 已有任务运行中，排队等待");
                }
            }
        }

        /// <summary>
        /// 优雅关闭摘要管理器，等待后台任务完成
        /// </summary>
        /// <param name="timeout">最大等待时间</param>
        /// <returns>是否成功完成关闭</returns>
        public async Task<bool> ShutdownAsync(TimeSpan timeout)
        {
            _isShuttingDown = true;
            _hasPending = false;
            
            System.Diagnostics.Debug.WriteLine("🛑 [SummaryManager] 开始关闭...");
            
            // 取消正在运行的任务
            try
            {
                _shutdownCts?.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // 已被释放，忽略
            }
            
            // 等待后台任务完成
            Task runningTask;
            lock (_workerLock)
            {
                runningTask = _runningTask;
            }
            
            if (runningTask != null && !runningTask.IsCompleted)
            {
                try
                {
                    var completedTask = await Task.WhenAny(runningTask, Task.Delay(timeout));
                    if (completedTask != runningTask)
                    {
                        System.Diagnostics.Debug.WriteLine("⚠️ [SummaryManager] 后台任务未能在超时时间内完成");
                        return false;
                    }
                }
                catch (OperationCanceledException)
                {
                    // 预期的取消
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ [SummaryManager] 等待任务完成时出错: {ex.Message}");
                }
            }
            
            // 清理资源
            try
            {
                _shutdownCts?.Dispose();
                _shutdownCts = null;
            }
            catch (ObjectDisposedException)
            {
                // 已被释放，忽略
            }
            
            System.Diagnostics.Debug.WriteLine("✅ [SummaryManager] 已关闭");
            return true;
        }

        /// <summary>
        /// 后台工作循环
        /// </summary>
        private async Task RunWorkerLoopAsync(CancellationToken cancellationToken)
        {
            while (!_isShuttingDown && !cancellationToken.IsCancellationRequested)
            {
                lock (_workerLock)
                {
                    if (!_hasPending)
                    {
                        System.Diagnostics.Debug.WriteLine("✅ [SummaryManager] 无待处理任务，退出循环");
                        return;
                    }

                    _hasPending = false;
                }

                try
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await UpdateSummaryOnceAsync().ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    System.Diagnostics.Debug.WriteLine("⏹️ [SummaryManager] 摘要更新被取消");
                    return;
                }
                catch (Exception ex)
                {
                    // 记录日志，但绝不能向外抛异常以免影响后台循环
                    System.Diagnostics.Debug.WriteLine($"❌ [SummaryManager] 摘要更新异常: {ex.Message}");
                    OnSummaryError(ex.Message);
                }
            }
            
            System.Diagnostics.Debug.WriteLine("✅ [SummaryManager] 工作循环已退出");
        }

        /// <summary>
        /// 执行一次摘要更新
        /// 
        /// ⭐⭐⭐ 核心设计原则：
        /// 1. 摘要区间：[0..SummaryCoveredIndex] 是连续的前缀
        /// 2. 本次处理区间：[SummaryCoveredIndex+1..endIndex]
        /// 3. endIndex = total - KeepTailCount - 1（尾部保留区不摘要）
        /// 4. 所有索引都以 state.Messages 为准
        /// </summary>
        private async Task UpdateSummaryOnceAsync()
        {
            List<ChatMessageRecord> slice;
            int startIndex;
            int endIndex;
            string oldSummary;

            // 1. 锁内确定要处理的区间，并复制需要的消息内容
            lock (_state.SyncRoot)
            {
                int total = _state.Messages.Count;
                if (total == 0)
                {
                    System.Diagnostics.Debug.WriteLine("📭 [SummaryManager] 无消息，跳过更新");
                    return;
                }

                // 使用 KeepTailCount 计算尾部保护区
                int keepTailCount = _options.KeepTailCount;
                if (keepTailCount < 0) keepTailCount = 0;
                if (keepTailCount > total) keepTailCount = total;

                // ⭐ 计算可摘要区间
                // 摘要区间 = [0..endIndex]，其中 endIndex = total - keepTailCount - 1
                // 本次处理区间 = [startIndex..endIndex]
                startIndex = Math.Max(0, _state.GlobalSummaryUpToIndex + 1);
                endIndex = total - keepTailCount - 1;
                
                System.Diagnostics.Debug.WriteLine($"📊 [SummaryManager] 计算摘要区间:");
                System.Diagnostics.Debug.WriteLine($"   总消息数: {total}, 尾部保留: {keepTailCount}");
                System.Diagnostics.Debug.WriteLine($"   当前摘要覆盖: {_state.GlobalSummaryUpToIndex}");
                System.Diagnostics.Debug.WriteLine($"   本次处理区间: [{startIndex}..{endIndex}]");
                
                if (endIndex < 0)
                {
                    System.Diagnostics.Debug.WriteLine($"📭 [SummaryManager] 消息数不足，无需摘要 (需要至少 {keepTailCount + 1} 条)");
                    return;
                }

                if (endIndex < startIndex)
                {
                    // 尾部几条都要原文发送，没有新的可摘要消息
                    System.Diagnostics.Debug.WriteLine($"⏭️ [SummaryManager] 无可摘要区间: start={startIndex}, end={endIndex}");
                    return;
                }

                // 复制需要处理的消息到本地列表
                slice = _state.Messages
                    .Skip(startIndex)
                    .Take(endIndex - startIndex + 1)
                    .Select(m => new ChatMessageRecord
                    {
                        Role = m.Role,
                        OriginalContent = m.OriginalContent
                    })
                    .ToList();

                // ⭐ 最小内容阈值检查
                int totalPendingChars = slice.Sum(m => m.OriginalContent?.Length ?? 0);
                if (totalPendingChars <= _options.MinContentLengthForSummary)
                {
                    System.Diagnostics.Debug.WriteLine($"📭 [SummaryManager] 待摘要内容太短 ({totalPendingChars} 字符 <= {_options.MinContentLengthForSummary})，跳过本次摘要");
                    return;
                }

                oldSummary = _state.GlobalSummary;

                System.Diagnostics.Debug.WriteLine($"📊 [SummaryManager] 准备处理 {slice.Count} 条消息 (索引 {startIndex} 到 {endIndex})，总内容长度: {totalPendingChars} 字符");
            }

            // 2. 锁外：对 slice 做段落级小摘要，生成 newChunk
            var sbNew = new StringBuilder();
            foreach (var msg in slice)
            {
                string prefix = msg.Role == "user"
                    ? "【用户】"
                    : msg.Role == "assistant"
                        ? "【助手】"
                        : "【系统】";

                string text = msg.OriginalContent ?? string.Empty;

                // 根据阈值判断是否需要段落级小摘要
                if (text.Length > _options.CompressThresholdChars)
                {
                    System.Diagnostics.Debug.WriteLine($"🔄 [SummaryManager] 压缩长消息: {text.Length} 字符 -> {_options.ParagraphSummaryMaxChars} 字符");
                    text = await _summarizer.SummarizeAsync(text, _options.ParagraphSummaryMaxChars)
                        .ConfigureAwait(false);
                }

                if (string.IsNullOrWhiteSpace(text))
                    continue;

                sbNew.AppendLine(prefix + text);
            }

            string newChunk = sbNew.ToString().Trim();
            if (string.IsNullOrWhiteSpace(newChunk))
            {
                // 即使没有有效文本，也要标记摘要覆盖到 endIndex
                lock (_state.SyncRoot)
                {
                    int oldIdx = _state.GlobalSummaryUpToIndex;
                    _state.GlobalSummaryUpToIndex = endIndex;
                    System.Diagnostics.Debug.WriteLine($"📭 [SummaryManager] 无有效内容，摘要索引更新: {oldIdx} → {endIndex}");
                }
                return;
            }

            // 3. 构造"旧摘要 + 新增内容"的文本
            var combined = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(oldSummary))
            {
                combined.AppendLine("【之前的摘要】");
                combined.AppendLine(oldSummary);
                combined.AppendLine();
                combined.AppendLine("【新增对话】");
            }
            else
            {
                combined.AppendLine("【对话内容】");
            }
            combined.AppendLine(newChunk);

            System.Diagnostics.Debug.WriteLine($"📝 [SummaryManager] 合并内容长度: {combined.Length} 字符");

            // 4. 使用 nano 生成新的 GlobalSummary（长度限制在 GlobalSummaryMaxChars 内）
            string updatedSummary = await _summarizer.SummarizeAsync(
                    combined.ToString(),
                    _options.GlobalSummaryMaxChars)
                .ConfigureAwait(false);
            
            if (string.IsNullOrWhiteSpace(updatedSummary))
            {
                System.Diagnostics.Debug.WriteLine("⚠️ [SummaryManager] nano 摘要返回为空，跳过更新");
                return;
            }

            // 5. 锁内写回摘要结果（带防御性断言）
            lock (_state.SyncRoot)
            {
                int oldCoveredIndex = _state.GlobalSummaryUpToIndex;
                int totalMessages = _state.Messages.Count;
                int tailKeep = _options.KeepTailCount;
                int maxCoverableIndex = totalMessages - tailKeep - 1;
                
                // ⭐⭐ Debug 断言：确保 SummaryCoveredIndex 不会回退
                System.Diagnostics.Debug.Assert(
                    endIndex >= oldCoveredIndex,
                    $"[SummaryManager] CRITICAL: SummaryCoveredIndex 回退! 旧值={oldCoveredIndex}, 新值={endIndex}");
                
                // ⭐⭐ Debug 断言：确保不会覆盖到尾部保留区域
                System.Diagnostics.Debug.Assert(
                    endIndex <= maxCoverableIndex,
                    $"[SummaryManager] CRITICAL: SummaryCoveredIndex 超过边界! 目标={endIndex}, 最大可覆盖={maxCoverableIndex}, 总消息数={totalMessages}, 尾部保留={tailKeep}");
                
                // 写入结果
                _state.GlobalSummary = updatedSummary;
                _state.GlobalSummaryUpToIndex = endIndex;
                
                System.Diagnostics.Debug.WriteLine($"📊 [SummaryManager] 摘要索引更新: {oldCoveredIndex} → {endIndex}");
                System.Diagnostics.Debug.WriteLine($"   摘要覆盖区间: [0..{endIndex}]");
                System.Diagnostics.Debug.WriteLine($"   原文消息区间: [{endIndex + 1}..{totalMessages - 1}]");
            }

            System.Diagnostics.Debug.WriteLine($"✅ [SummaryManager] 摘要更新完成，新摘要长度: {updatedSummary?.Length ?? 0} 字符");

            // 触发事件
            OnSummaryUpdated(updatedSummary, endIndex);
        }

        /// <summary>
        /// 触发摘要更新完成事件
        /// </summary>
        protected virtual void OnSummaryUpdated(string newSummary, int upToIndex)
        {
            SummaryUpdated?.Invoke(this, new SummaryUpdatedEventArgs
            {
                NewSummary = newSummary,
                UpToIndex = upToIndex,
                ConversationId = _state.ConversationId
            });
        }

        /// <summary>
        /// 触发摘要错误事件
        /// </summary>
        protected virtual void OnSummaryError(string errorMessage)
        {
            SummaryError?.Invoke(this, new SummaryErrorEventArgs
            {
                ErrorMessage = errorMessage,
                ConversationId = _state.ConversationId
            });
        }
    }

    /// <summary>
    /// 摘要更新完成事件参数
    /// </summary>
    public class SummaryUpdatedEventArgs : EventArgs
    {
        public string NewSummary { get; set; }
        public int UpToIndex { get; set; }
        public string ConversationId { get; set; }
    }

    /// <summary>
    /// 摘要错误事件参数
    /// </summary>
    public class SummaryErrorEventArgs : EventArgs
    {
        public string ErrorMessage { get; set; }
        public string ConversationId { get; set; }
    }
}



