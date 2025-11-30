using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using OMNINET.Helpers;
using OMNINET.Models;
using OMNINET.Services;
using OMNINET.Views;

namespace OMNINET
{
    /// <summary>
    /// App.xaml 的交互逻辑
    /// </summary>
    public partial class App : Application
    {
        #region 全局单例（统一数据管理）
        
        /// <summary>
        /// 全局应用数据（只从磁盘加载一次）
        /// </summary>
        public static AppData CurrentData { get; private set; }
        
        /// <summary>
        /// 全局数据服务
        /// </summary>
        public static DataService DataService { get; private set; }
        
        /// <summary>
        /// 全局保存调度器（延迟保存机制）
        /// </summary>
        public static AppDataSaveScheduler SaveScheduler { get; private set; }
        
        #endregion
        
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            
            // ════════════════════════════════════════════════════════════
            // ⭐⭐⭐ 第一步：统一加载数据（整个应用只读取一次 data.json）
            // ════════════════════════════════════════════════════════════
            try
            {
                DataService = new DataService();
                CurrentData = DataService.LoadData();
                
                // 初始化保存调度器
                SaveScheduler = new AppDataSaveScheduler(CurrentData, DataService, 2000);
                
                System.Diagnostics.Debug.WriteLine("════════════════════════════════════════════════════════════");
                System.Diagnostics.Debug.WriteLine("✅ [App] 全局数据已加载（唯一一次从磁盘读取）");
                System.Diagnostics.Debug.WriteLine($"   API配置数: {CurrentData.ApiConfigs?.Count ?? 0}");
                System.Diagnostics.Debug.WriteLine($"   对话数: {CurrentData.Conversations?.Count ?? 0}");
                System.Diagnostics.Debug.WriteLine($"   分组数: {CurrentData.Groups?.Count ?? 0}");
                System.Diagnostics.Debug.WriteLine("════════════════════════════════════════════════════════════");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ [App] 加载数据失败: {ex.Message}");
                MessageBox.Show($"加载数据失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                this.Shutdown();
                return;
            }

            // ⭐ 创建主窗口（但先不显示）
            var mainWindow = new MainWindow();
            this.MainWindow = mainWindow; // ✅ 关键：先设置为应用程序主窗口
            System.Diagnostics.Debug.WriteLine("✓ 主窗口已创建并设置为应用程序主窗口");
            
            // ⭐ 显示启动欢迎界面（可配置是否启用）
            bool showWelcomeScreen = true; // ✅ 启用欢迎界面，充满仪式感！
            
            if (showWelcomeScreen)
            {
                try
                {
                    // ⭐⭐⭐ 传入全局数据，避免 WelcomeScreen 重复加载
                    var welcomeScreen = new WelcomeScreen(CurrentData);
                    System.Diagnostics.Debug.WriteLine("✓ 欢迎界面已创建（使用全局共享数据）");
                    
                    // ⭐ 显示欢迎界面（模态对话框，期间会异步加载数据）
                    var result = welcomeScreen.ShowDialog();
                    
                    System.Diagnostics.Debug.WriteLine($"✓ 欢迎界面已关闭，结果: {result}");
                    
                    // ⭐ 如果用户点击了关闭按钮（DialogResult为false或null），退出应用
                    if (result != true)
                    {
                        System.Diagnostics.Debug.WriteLine("⚠️ 用户取消启动，退出应用");
                        this.Shutdown();
                        return;
                    }
                    
                    // ⭐⭐⭐ 使用全局共享数据初始化主窗口（不再重复读取）
                    System.Diagnostics.Debug.WriteLine("🚀 使用全局共享数据初始化主窗口...");
                    mainWindow.SetPreloadedData(CurrentData);
                    System.Diagnostics.Debug.WriteLine("✅ 主窗口已使用全局共享数据初始化");
                    
                    System.Diagnostics.Debug.WriteLine("✓ 准备显示主窗口");
                }
                catch (Exception ex)
                {
                    // ⛔ 如果欢迎界面加载失败，记录错误并退出应用（不允许绕过启动验证）
                    System.Diagnostics.Debug.WriteLine($"✗ 欢迎界面加载失败: {ex.Message}\n{ex.StackTrace}");
                    MessageBox.Show($"启动页面加载失败，程序无法启动。\n\n错误详情：{ex.Message}\n\n请检查网络连接或联系技术支持。", 
                        "启动失败", MessageBoxButton.OK, MessageBoxImage.Error);
                    
                    // ⛔ 退出应用，不允许绕过启动验证
                    this.Shutdown();
                    return;
                }
            }
            
            // ⭐ 显示主窗口（只有通过验证才能到达这里）
            System.Diagnostics.Debug.WriteLine("✓ 准备显示主窗口");
            
            // ⭐ 检查主窗口是否已经在启动页退场时显示并播放了入场动画
            if (!mainWindow.IsVisible)
            {
                // 如果主窗口还没显示（备用方案），播放入场动画
                System.Diagnostics.Debug.WriteLine("⚠️ 主窗口尚未显示，使用备用入场动画");
                PlayMainWindowEntranceAnimation(mainWindow);
            }
            else
            {
                // 主窗口已经在启动页退场时显示并开始了入场动画
                System.Diagnostics.Debug.WriteLine("✓ 主窗口已在交叉过渡中显示并播放入场动画");
                mainWindow.Activate(); // 确保窗口获得焦点
            }
            
            System.Diagnostics.Debug.WriteLine("✓ 主窗口已显示");

            // 检查是否首次运行
            if (ShortcutHelper.IsFirstRun())
            {
                // 首次运行，创建快捷方式
                try
                {
                    bool success = ShortcutHelper.CreateAllShortcuts();
                    
                    // 添加到开机启动
                    bool startupSuccess = ShortcutHelper.AddToStartup();
                    
                    if (success)
                    {
                        // 显示欢迎提示
                        MessageBox.Show(
                            "欢迎使用 OMNINET · 万智天网！\n\n" +
                            "✅ 已为您创建桌面快捷方式\n" +
                            "✅ 已添加到开始菜单\n" +
                            "✅ 已在程序目录创建快捷方式\n" +
                            "✅ 已添加到开机启动项\n\n" +
                            "提示：您可以通过 Alt+Space 快捷键快速唤起程序窗口。",
                            "欢迎使用 OMNINET",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information
                        );
                    }

                    // 标记为已运行
                    ShortcutHelper.MarkAsRun();
                }
                catch (Exception ex)
                {
                    // 忽略错误，不影响程序启动
                    System.Diagnostics.Debug.WriteLine($"创建快捷方式失败: {ex.Message}");
                }
            }
        }
        
        /// <summary>
        /// ⭐ 主窗口入场动画（GPU加速版 - 自适应帧率，丝滑动效）
        /// </summary>
        private void PlayMainWindowEntranceAnimation(Window mainWindow)
        {
            try
            {
                // ⭐ 获取主窗口的根元素 MainBorder（Window不支持RenderTransform）
                var mainBorder = mainWindow.FindName("MainBorder") as System.Windows.Controls.Border;
                if (mainBorder == null)
                {
                    System.Diagnostics.Debug.WriteLine("⚠️ 未找到MainBorder，直接显示窗口");
                    mainWindow.Show();
                    mainWindow.Activate();
                    return;
                }
                
                // ═══════════════════════════════════════════════════════════
                // ⭐⭐ 启用硬件加速和高质量渲染
                // ═══════════════════════════════════════════════════════════
                mainBorder.CacheMode = new System.Windows.Media.BitmapCache 
                { 
                    EnableClearType = true,
                    RenderAtScale = 1.0,
                    SnapsToDevicePixels = false  // 关闭像素对齐，动画更平滑
                };
                System.Windows.Media.RenderOptions.SetBitmapScalingMode(mainBorder, BitmapScalingMode.HighQuality);
                System.Windows.Media.RenderOptions.SetEdgeMode(mainBorder, EdgeMode.Unspecified);
                
                // ═══════════════════════════════════════════════════════════
                // 1. 设置初始状态：透明 + 缩小 + 下方
                // ═══════════════════════════════════════════════════════════
                mainWindow.Opacity = 0;
                mainBorder.RenderTransformOrigin = new Point(0.5, 0.5);
                
                var transformGroup = new TransformGroup();
                var scaleTransform = new ScaleTransform(0.85, 0.85);
                var translateTransform = new TranslateTransform(0, 50);
                transformGroup.Children.Add(scaleTransform);
                transformGroup.Children.Add(translateTransform);
                mainBorder.RenderTransform = transformGroup;
                
                // ═══════════════════════════════════════════════════════════
                // 2. 显示窗口（此时透明不可见）
                // ═══════════════════════════════════════════════════════════
                mainWindow.Show();
                mainWindow.Activate();
                System.Diagnostics.Debug.WriteLine("✓ 主窗口已显示（透明状态），开始入场动画");
                
                // ═══════════════════════════════════════════════════════════
                // 3. 创建入场动画（500-700ms，自适应帧率，丝滑效果）
                // ═══════════════════════════════════════════════════════════
                var storyboard = new Storyboard();
                
                // 淡入动画 - 使用 PowerEase
                var fadeIn = new DoubleAnimation
                {
                    From = 0,
                    To = 1,
                    Duration = TimeSpan.FromMilliseconds(500),
                    BeginTime = TimeSpan.FromMilliseconds(50),
                    EasingFunction = new PowerEase { EasingMode = EasingMode.EaseOut, Power = 2 }
                };
                Storyboard.SetTarget(fadeIn, mainWindow);
                Storyboard.SetTargetProperty(fadeIn, new PropertyPath(Window.OpacityProperty));
                storyboard.Children.Add(fadeIn);
                
                // 缩放动画 - 使用 ExponentialEase 实现自然的弹性感
                var scaleXAnimation = new DoubleAnimation
                {
                    From = 0.85,
                    To = 1,
                    Duration = TimeSpan.FromMilliseconds(650),
                    BeginTime = TimeSpan.FromMilliseconds(0),
                    EasingFunction = new ExponentialEase { EasingMode = EasingMode.EaseOut, Exponent = 4 }
                };
                Storyboard.SetTarget(scaleXAnimation, mainBorder);
                Storyboard.SetTargetProperty(scaleXAnimation, new PropertyPath("RenderTransform.Children[0].ScaleX"));
                storyboard.Children.Add(scaleXAnimation);
                
                var scaleYAnimation = new DoubleAnimation
                {
                    From = 0.85,
                    To = 1,
                    Duration = TimeSpan.FromMilliseconds(650),
                    BeginTime = TimeSpan.FromMilliseconds(0),
                    EasingFunction = new ExponentialEase { EasingMode = EasingMode.EaseOut, Exponent = 4 }
                };
                Storyboard.SetTarget(scaleYAnimation, mainBorder);
                Storyboard.SetTargetProperty(scaleYAnimation, new PropertyPath("RenderTransform.Children[0].ScaleY"));
                storyboard.Children.Add(scaleYAnimation);
                
                // 上移动画 - 使用 CubicEase
                var translateYAnimation = new DoubleAnimation
                {
                    From = 50,
                    To = 0,
                    Duration = TimeSpan.FromMilliseconds(600),
                    BeginTime = TimeSpan.FromMilliseconds(0),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                Storyboard.SetTarget(translateYAnimation, mainBorder);
                Storyboard.SetTargetProperty(translateYAnimation, new PropertyPath("RenderTransform.Children[1].Y"));
                storyboard.Children.Add(translateYAnimation);
                
                // 动画完成后清理
                storyboard.Completed += (s, e) =>
                {
                    mainBorder.CacheMode = null;
                    System.Windows.Media.RenderOptions.SetBitmapScalingMode(mainBorder, BitmapScalingMode.Unspecified);
                    mainBorder.RenderTransform = null;
                    mainWindow.Opacity = 1;
                    System.Diagnostics.Debug.WriteLine("✓ 主窗口入场动画完成（备用方案）");
                };
                
                // 播放动画
                storyboard.Begin();
                
                System.Diagnostics.Debug.WriteLine("✓ 主窗口入场动画已启动（GPU加速，自适应帧率）");
            }
            catch (Exception ex)
            {
                // 如果动画失败，确保窗口可见
                mainWindow.Opacity = 1;
                mainWindow.Show();
                mainWindow.Activate();
                System.Diagnostics.Debug.WriteLine($"⚠️ 入场动画失败: {ex.Message}");
            }
        }
        
        #region 全局数据管理方法
        
        /// <summary>
        /// 请求保存数据（延迟执行，自动合并）
        /// 供全局调用，替代直接调用 DataService.SaveData()
        /// </summary>
        public static void RequestSave()
        {
            if (CurrentData != null)
            {
                CurrentData.MarkDirty();
            }
            SaveScheduler?.RequestSave();
        }
        
        /// <summary>
        /// 立即保存数据（用于关键操作后）
        /// </summary>
        public static void SaveImmediately()
        {
            if (CurrentData != null)
            {
                CurrentData.MarkDirty();
            }
            SaveScheduler?.SaveImmediately();
        }
        
        /// <summary>
        /// 检查是否有待保存的数据
        /// </summary>
        public static bool HasPendingSave()
        {
            return SaveScheduler?.HasPendingSave() ?? false;
        }
        
        #endregion
        
        /// <summary>
        /// 程序退出时的清理工作
        /// </summary>
        protected override void OnExit(ExitEventArgs e)
        {
            System.Diagnostics.Debug.WriteLine("════════════════════════════════════════════════════════════");
            System.Diagnostics.Debug.WriteLine("🛑 [App] 程序退出，开始清理...");
            
            try
            {
                // 保存所有未保存的数据
                if (SaveScheduler != null)
                {
                    System.Diagnostics.Debug.WriteLine("💾 [App] 执行最终保存...");
                    SaveScheduler.SaveImmediately();
                    SaveScheduler.Dispose();
                    SaveScheduler = null;
                }
                
                System.Diagnostics.Debug.WriteLine("✅ [App] 清理完成");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ [App] 退出时出错: {ex.Message}");
            }
            
            System.Diagnostics.Debug.WriteLine("════════════════════════════════════════════════════════════");
            
            base.OnExit(e);
        }
    }
}
