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
using OMNINET.Views;

namespace OMNINET
{
    /// <summary>
    /// App.xaml 的交互逻辑
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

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
                    var welcomeScreen = new WelcomeScreen();
                    System.Diagnostics.Debug.WriteLine("✓ 欢迎界面已创建，准备显示（异步预加载数据中...）");
                    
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
                    
                    // ⭐⭐⭐ 使用预加载的数据初始化主窗口（提升启动速度）
                    if (welcomeScreen.PreloadedData != null)
                    {
                        System.Diagnostics.Debug.WriteLine("🚀 使用欢迎界面预加载的数据初始化主窗口...");
                        mainWindow.SetPreloadedData(welcomeScreen.PreloadedData);
                        System.Diagnostics.Debug.WriteLine("✅ 主窗口已使用预加载数据初始化（节省启动时间）");
                    }
                    else
                    {
                        // 如果预加载失败，使用传统方式加载数据
                        System.Diagnostics.Debug.WriteLine("⚠️ 预加载数据为空，使用传统方式重新加载数据...");
                        mainWindow.ReloadData();
                        System.Diagnostics.Debug.WriteLine("✅ 主窗口数据已重新加载");
                    }
                    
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
            
            // ⭐ 主窗口入场动画（高级感过渡效果）
            PlayMainWindowEntranceAnimation(mainWindow);
            
            System.Diagnostics.Debug.WriteLine("✓ 主窗口已显示并播放入场动画");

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
        /// ⭐ 主窗口入场动画（科技感过渡效果 - 拉满版）
        /// </summary>
        private void PlayMainWindowEntranceAnimation(Window mainWindow)
        {
            try
            {
                // ═══════════════════════════════════════════════════════════
                // 1. 设置初始状态：完全透明 + 更小 + 更大位移
                // ═══════════════════════════════════════════════════════════
                mainWindow.Opacity = 0;
                mainWindow.RenderTransformOrigin = new Point(0.5, 0.5);
                
                var transformGroup = new TransformGroup();
                var scaleTransform = new ScaleTransform(0.8, 0.8);  // 更小的初始缩放
                var translateTransform = new TranslateTransform(0, 80);  // 更大的初始位移
                transformGroup.Children.Add(scaleTransform);
                transformGroup.Children.Add(translateTransform);
                mainWindow.RenderTransform = transformGroup;
                
                // ═══════════════════════════════════════════════════════════
                // 2. 显示窗口（此时透明不可见）
                // ═══════════════════════════════════════════════════════════
                mainWindow.Show();
                mainWindow.Activate();
                
                // ═══════════════════════════════════════════════════════════
                // 3. 创建科技感入场动画（更慢、更有冲击力）
                // ═══════════════════════════════════════════════════════════
                var storyboard = new Storyboard();
                
                // 淡入动画（透明度 0 → 1）- 1秒钟
                var fadeIn = new DoubleAnimation
                {
                    From = 0,
                    To = 1,
                    Duration = TimeSpan.FromMilliseconds(1000),
                    BeginTime = TimeSpan.FromMilliseconds(100),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                Storyboard.SetTarget(fadeIn, mainWindow);
                Storyboard.SetTargetProperty(fadeIn, new PropertyPath(Window.OpacityProperty));
                storyboard.Children.Add(fadeIn);
                
                // 缩放X动画（0.8 → 1）- 弹性效果，更明显
                var scaleXAnimation = new DoubleAnimation
                {
                    From = 0.8,
                    To = 1,
                    Duration = TimeSpan.FromMilliseconds(1200),
                    BeginTime = TimeSpan.FromMilliseconds(50),
                    EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.4 }
                };
                Storyboard.SetTarget(scaleXAnimation, mainWindow);
                Storyboard.SetTargetProperty(scaleXAnimation, new PropertyPath("RenderTransform.Children[0].ScaleX"));
                storyboard.Children.Add(scaleXAnimation);
                
                // 缩放Y动画（0.8 → 1）- 弹性效果，更明显
                var scaleYAnimation = new DoubleAnimation
                {
                    From = 0.8,
                    To = 1,
                    Duration = TimeSpan.FromMilliseconds(1200),
                    BeginTime = TimeSpan.FromMilliseconds(50),
                    EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.4 }
                };
                Storyboard.SetTarget(scaleYAnimation, mainWindow);
                Storyboard.SetTargetProperty(scaleYAnimation, new PropertyPath("RenderTransform.Children[0].ScaleY"));
                storyboard.Children.Add(scaleYAnimation);
                
                // 上移动画（80 → 0）- 从下方滑入，更慢更流畅
                var translateYAnimation = new DoubleAnimation
                {
                    From = 80,
                    To = 0,
                    Duration = TimeSpan.FromMilliseconds(1100),
                    BeginTime = TimeSpan.FromMilliseconds(0),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                Storyboard.SetTarget(translateYAnimation, mainWindow);
                Storyboard.SetTargetProperty(translateYAnimation, new PropertyPath("RenderTransform.Children[1].Y"));
                storyboard.Children.Add(translateYAnimation);
                
                // 动画完成后清理变换
                storyboard.Completed += (s, e) =>
                {
                    mainWindow.RenderTransform = null;
                    mainWindow.Opacity = 1;
                    System.Diagnostics.Debug.WriteLine("✓ 主窗口入场动画完成");
                };
                
                // 播放动画
                storyboard.Begin();
                
                System.Diagnostics.Debug.WriteLine("✓ 主窗口入场动画开始播放（科技感拉满版）");
            }
            catch (Exception ex)
            {
                // 如果动画失败，确保窗口可见
                mainWindow.Opacity = 1;
                mainWindow.RenderTransform = null;
                mainWindow.Show();
                mainWindow.Activate();
                System.Diagnostics.Debug.WriteLine($"⚠️ 入场动画失败: {ex.Message}");
            }
        }
    }
}
