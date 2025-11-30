using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using OMNINET.Models;

namespace OMNINET.Services
{
    /// <summary>
    /// AppData 延迟保存调度器
    /// 
    /// 功能：
    /// - 实现节流（Debounce）机制，避免频繁写盘
    /// - 合并短时间内的多次保存请求
    /// - 程序退出时强制保存
    /// 
    /// 使用方法：
    /// 1. 数据修改后调用 AppData.MarkDirty()
    /// 2. 调用 Scheduler.RequestSave() 请求保存
    /// 3. 调度器会在延迟时间后自动执行保存
    /// </summary>
    public class AppDataSaveScheduler : IDisposable
    {
        private readonly AppData _appData;
        private readonly DataService _dataService;
        private readonly TimeSpan _debounceDelay;
        private readonly object _lock = new object();
        
        private DispatcherTimer _timer;
        private DateTime _lastSaveTime;
        private bool _saveRequested;
        private bool _disposed;
        
        /// <summary>
        /// 保存完成事件
        /// </summary>
        public event EventHandler SaveCompleted;
        
        /// <summary>
        /// 创建保存调度器
        /// </summary>
        /// <param name="appData">应用数据对象</param>
        /// <param name="dataService">数据服务</param>
        /// <param name="debounceDelayMs">延迟毫秒数（默认2000ms）</param>
        public AppDataSaveScheduler(AppData appData, DataService dataService, int debounceDelayMs = 2000)
        {
            _appData = appData ?? throw new ArgumentNullException(nameof(appData));
            _dataService = dataService ?? throw new ArgumentNullException(nameof(dataService));
            _debounceDelay = TimeSpan.FromMilliseconds(debounceDelayMs);
            _lastSaveTime = DateTime.MinValue;
            
            // 创建定时器（在UI线程创建以确保正确的Dispatcher）
            if (System.Windows.Application.Current?.Dispatcher != null)
            {
                System.Windows.Application.Current.Dispatcher.Invoke(() =>
                {
                    _timer = new DispatcherTimer
                    {
                        Interval = _debounceDelay
                    };
                    _timer.Tick += Timer_Tick;
                });
            }
            
            System.Diagnostics.Debug.WriteLine($"✅ [SaveScheduler] 已创建，延迟时间: {debounceDelayMs}ms");
        }
        
        /// <summary>
        /// 请求保存（延迟执行）
        /// 短时间内多次调用会被合并
        /// </summary>
        public void RequestSave()
        {
            if (_disposed) return;
            
            lock (_lock)
            {
                if (_saveRequested)
                {
                    // 已有保存请求待处理，重置定时器
                    System.Diagnostics.Debug.WriteLine("📝 [SaveScheduler] 保存请求已合并");
                    RestartTimer();
                    return;
                }
                
                _saveRequested = true;
                RestartTimer();
                System.Diagnostics.Debug.WriteLine($"📝 [SaveScheduler] 保存已请求，将在 {_debounceDelay.TotalMilliseconds}ms 后执行");
            }
        }
        
        /// <summary>
        /// 立即保存（用于程序退出或强制保存场景）
        /// </summary>
        public void SaveImmediately()
        {
            lock (_lock)
            {
                // 停止定时器
                if (_timer != null && _timer.IsEnabled)
                {
                    _timer.Stop();
                }
                
                _saveRequested = false;
                
                // 执行保存
                ExecuteSave(isForced: true);
            }
        }
        
        /// <summary>
        /// 检查是否有未保存的数据
        /// </summary>
        public bool HasPendingSave()
        {
            lock (_lock)
            {
                return _saveRequested || _appData.IsDirty;
            }
        }
        
        private void RestartTimer()
        {
            if (_timer == null) return;
            
            System.Windows.Application.Current?.Dispatcher?.Invoke(() =>
            {
                if (_timer.IsEnabled)
                {
                    _timer.Stop();
                }
                _timer.Start();
            });
        }
        
        private void Timer_Tick(object sender, EventArgs e)
        {
            lock (_lock)
            {
                _timer?.Stop();
                _saveRequested = false;
                
                ExecuteSave(isForced: false);
            }
        }
        
        private void ExecuteSave(bool isForced)
        {
            try
            {
                if (!_appData.IsDirty && !isForced)
                {
                    System.Diagnostics.Debug.WriteLine("ℹ️ [SaveScheduler] 数据未修改，跳过保存");
                    return;
                }
                
                // 检查距离上次保存的时间间隔
                var timeSinceLastSave = DateTime.Now - _lastSaveTime;
                if (!isForced && timeSinceLastSave < TimeSpan.FromMilliseconds(500))
                {
                    // 保存过于频繁，跳过本次（除非是强制保存）
                    System.Diagnostics.Debug.WriteLine($"⚠️ [SaveScheduler] 距上次保存仅 {timeSinceLastSave.TotalMilliseconds:F0}ms，跳过");
                    return;
                }
                
                System.Diagnostics.Debug.WriteLine($"💾 [SaveScheduler] 开始保存... (强制: {isForced})");
                
                _dataService.SaveData(_appData);
                _appData.ClearDirty();
                _lastSaveTime = DateTime.Now;
                
                System.Diagnostics.Debug.WriteLine("✅ [SaveScheduler] 保存完成");
                
                SaveCompleted?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ [SaveScheduler] 保存失败: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 优雅关闭（保存所有待处理数据）
        /// </summary>
        public async Task ShutdownAsync()
        {
            System.Diagnostics.Debug.WriteLine("🛑 [SaveScheduler] 开始关闭...");
            
            lock (_lock)
            {
                // 停止定时器
                if (_timer != null)
                {
                    System.Windows.Application.Current?.Dispatcher?.Invoke(() =>
                    {
                        _timer.Stop();
                        _timer.Tick -= Timer_Tick;
                    });
                }
            }
            
            // 如果有脏数据，立即保存
            if (_appData.IsDirty || _saveRequested)
            {
                System.Diagnostics.Debug.WriteLine("💾 [SaveScheduler] 关闭前执行最终保存...");
                await Task.Run(() => SaveImmediately());
            }
            
            System.Diagnostics.Debug.WriteLine("✅ [SaveScheduler] 已关闭");
        }
        
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            
            lock (_lock)
            {
                if (_timer != null)
                {
                    System.Windows.Application.Current?.Dispatcher?.Invoke(() =>
                    {
                        _timer.Stop();
                        _timer.Tick -= Timer_Tick;
                        _timer = null;
                    });
                }
            }
            
            System.Diagnostics.Debug.WriteLine("✅ [SaveScheduler] 已释放");
        }
    }
}


