using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using OMNINET.Models;
using OMNINET.Services;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace OMNINET.Views
{
    /// <summary>
    /// 启动欢迎界面（带API密钥激活验证）
    /// </summary>
    public partial class WelcomeScreen : Window
    {
        private double _progress = 0;
        private AppData _appData;
        private DataService _dataService;
        private bool _isActivated = false;
        
        /// <summary>
        /// 预加载的应用数据（供主窗口使用）
        /// </summary>
        public AppData PreloadedData => _appData;

        public WelcomeScreen()
        {
            InitializeComponent();
            
            // ⭐ 应用屏幕自适应大小（占屏幕70%）
            Helpers.ScreenHelper.ApplyScreenPercentSize(this, 0.7, 0.7);
            
            // ⭐ 加载应用数据，检查激活状态（预加载）
            System.Diagnostics.Debug.WriteLine("🔄 WelcomeScreen 构造函数：开始预加载应用数据...");
            _dataService = new DataService();
            _appData = _dataService.LoadData();
            System.Diagnostics.Debug.WriteLine("✅ WelcomeScreen 构造函数：应用数据预加载完成");
            
            // ⭐ 详细调试信息
            System.Diagnostics.Debug.WriteLine("=== WelcomeScreen 构造函数 ===");
            System.Diagnostics.Debug.WriteLine($"_appData 是否为空: {_appData == null}");
            if (_appData != null)
            {
                System.Diagnostics.Debug.WriteLine($"TraySettings 是否为空: {_appData.TraySettings == null}");
                if (_appData.TraySettings != null)
                {
                    System.Diagnostics.Debug.WriteLine($"IsActivated: {_appData.TraySettings.IsActivated}");
                    System.Diagnostics.Debug.WriteLine($"ActivationApiKey: {(_appData.TraySettings.ActivationApiKey?.Length > 0 ? $"有({_appData.TraySettings.ActivationApiKey.Length}字符)" : "空或null")}");
                    System.Diagnostics.Debug.WriteLine($"ThemeMode: {_appData.TraySettings.ThemeMode}");
                }
            }
            System.Diagnostics.Debug.WriteLine("==============================");
            
            // ⭐ 应用主题（在加载之前就设置好主题）
            ApplyTheme();
            
            // ⭐ 添加ESC键关闭功能
            KeyDown += WelcomeScreen_KeyDown;
            
            Loaded += WelcomeScreen_Loaded;
        }

        /// <summary>
        /// ⭐ ESC键关闭窗口
        /// </summary>
        private void WelcomeScreen_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Escape)
            {
                CloseWindow();
            }
        }

        /// <summary>
        /// ⭐ 关闭按钮点击事件
        /// </summary>
        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            CloseWindow();
        }

        /// <summary>
        /// ⭐ 关闭窗口 - 优雅淡出并退出应用
        /// </summary>
        private void CloseWindow()
        {
            System.Diagnostics.Debug.WriteLine("⚠️ 用户点击关闭按钮，开始优雅退出");
            
            try
            {
                // 创建淡出动画
                var fadeOut = new DoubleAnimation
                {
                    From = 1,
                    To = 0,
                    Duration = TimeSpan.FromSeconds(0.4),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
                };
                
                fadeOut.Completed += (s, e) =>
                {
                    System.Diagnostics.Debug.WriteLine("✓ 淡出动画完成，设置DialogResult并关闭");
                    try
                    {
                        // 设置DialogResult为false表示用户取消
                        DialogResult = false;
                    }
                    catch
                    {
                        // 如果设置失败，直接关闭
                        Close();
                    }
                };
                
                RootGrid.BeginAnimation(OpacityProperty, fadeOut);
                System.Diagnostics.Debug.WriteLine("✓ 淡出动画已启动");
            }
            catch (Exception ex)
            {
                // 如果动画失败，直接设置DialogResult
                System.Diagnostics.Debug.WriteLine($"✗ 淡出动画失败: {ex.Message}，直接关闭");
                try
                {
                    DialogResult = false;
                }
                catch
                {
                    Close();
                }
            }
        }

        private async void WelcomeScreen_Loaded(object sender, RoutedEventArgs e)
        {
            System.Diagnostics.Debug.WriteLine("");
            System.Diagnostics.Debug.WriteLine("═══════════════════════════════════════════════════════════");
            System.Diagnostics.Debug.WriteLine("🚀 WelcomeScreen_Loaded 开始执行");
            System.Diagnostics.Debug.WriteLine("═══════════════════════════════════════════════════════════");
            
            // ⭐ 检查数据是否正确加载
            if (_appData == null)
            {
                System.Diagnostics.Debug.WriteLine("❌❌❌ 严重错误: _appData 为 null！");
                MessageBox.Show("数据加载失败！请联系技术支持。", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                DialogResult = false;
                return;
            }
            
            if (_appData.TraySettings == null)
            {
                System.Diagnostics.Debug.WriteLine("❌❌❌ 严重错误: _appData.TraySettings 为 null！");
                System.Diagnostics.Debug.WriteLine("尝试创建默认的 TraySettings...");
                _appData.TraySettings = new TraySettings();
            }
            
            // ⭐ 调试信息：查看加载的数据
            System.Diagnostics.Debug.WriteLine("");
            System.Diagnostics.Debug.WriteLine("📋 启动页数据检查:");
            System.Diagnostics.Debug.WriteLine("─────────────────────────────────────────────────────────");
            System.Diagnostics.Debug.WriteLine($"✓ _appData: {(_appData != null ? "已加载" : "null")}");
            System.Diagnostics.Debug.WriteLine($"✓ _appData.TraySettings: {(_appData.TraySettings != null ? "已加载" : "null")}");
            
            if (_appData.TraySettings != null)
            {
                System.Diagnostics.Debug.WriteLine($"✓ IsActivated: {_appData.TraySettings.IsActivated}");
                System.Diagnostics.Debug.WriteLine($"✓ ActivationApiKey: {(_appData.TraySettings.ActivationApiKey?.Length > 0 ? $"已保存({_appData.TraySettings.ActivationApiKey.Length}字符)" : "空或null")}");
                System.Diagnostics.Debug.WriteLine($"✓ ActivationDate: {_appData.TraySettings.ActivationDate?.ToString() ?? "null"}");
            }
            System.Diagnostics.Debug.WriteLine("─────────────────────────────────────────────────────────");
            System.Diagnostics.Debug.WriteLine("");
            
            // ⭐ 检查是否已保存过密钥（已激活且选择了自动登录）
            _isActivated = _appData.TraySettings?.IsActivated ?? false;
            
            System.Diagnostics.Debug.WriteLine($"🔍 判断结果: _isActivated = {_isActivated}");
            System.Diagnostics.Debug.WriteLine($"🔍 密钥存在: {!string.IsNullOrWhiteSpace(_appData.TraySettings?.ActivationApiKey)}");
            
            if (_isActivated && !string.IsNullOrWhiteSpace(_appData.TraySettings.ActivationApiKey))
            {
                // ⭐ 已保存密钥：自动验证登录
                System.Diagnostics.Debug.WriteLine("✓ 检测到已保存密钥，开始自动验证登录...");
                LoadingPanel.Visibility = Visibility.Visible;
                ActivationPanel.Visibility = Visibility.Collapsed;
                LoadingText.Text = "正在验证密钥...";
                
                // 显示淡入动画
                try
                {
                    var fadeInStoryboard = (Storyboard)FindResource("FadeInStoryboard");
                    fadeInStoryboard.Begin();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"动画加载失败: {ex.Message}");
                    RootGrid.Opacity = 1;
                }
                
                // ⭐ 延迟一下再验证，让动画先播放
                await System.Threading.Tasks.Task.Delay(800);
                
                // ⭐⭐ 使用已保存的密钥进行验证（捕获所有异常）
                bool isValid = false;
                string errorMessage = "";
                
                try
                {
                    isValid = await ValidateApiKey(_appData.TraySettings.ActivationApiKey);
                }
                catch (Exception ex)
                {
                    // ⛔ 验证过程中出现异常（网络错误等）
                    System.Diagnostics.Debug.WriteLine($"✗ 验证过程出现异常: {ex.Message}");
                    isValid = false;
                    errorMessage = ex.Message;
                }
                
                if (isValid)
                {
                    // 验证通过：正常启动
                    System.Diagnostics.Debug.WriteLine("✓ 密钥验证通过，正常启动");
                    LoadingText.Text = "验证通过，正在启动...";
                    await System.Threading.Tasks.Task.Delay(300);
                    StartNormalBoot();
                }
                else
                {
                    // ⛔ 验证失败：保持在启动页面，显示错误信息
                    System.Diagnostics.Debug.WriteLine("✗ 密钥验证失败，显示激活面板");
                    LoadingPanel.Visibility = Visibility.Collapsed;
                    ActivationPanel.Visibility = Visibility.Visible;
                    
                    // 预填充原密钥
                    TxtApiKey.Text = _appData.TraySettings.ActivationApiKey;
                    
                    // ⭐ 根据错误类型显示不同的提示信息
                    if (!string.IsNullOrWhiteSpace(errorMessage))
                    {
                        // 网络错误或其他异常
                        if (errorMessage.Contains("网络") || errorMessage.Contains("请求失败") || errorMessage.Contains("超时") || errorMessage.Contains("连接"))
                        {
                            TxtActivationStatus.Text = $"❌ 网络连接失败\n\n{errorMessage}\n\n请检查您的网络连接后重试。";
                        }
                        else
                        {
                            TxtActivationStatus.Text = $"❌ 验证失败\n\n{errorMessage}";
                        }
                    }
                    else
                    {
                        // API密钥无效
                        TxtActivationStatus.Text = "❌ 密钥验证失败\n\nAPI Key无效或已过期，请输入有效的API Key。";
                    }
                    TxtActivationStatus.Foreground = new SolidColorBrush(Color.FromRgb(244, 67, 54));
                    
                    // ⛔ 清除自动登录设置（但不立即保存，等用户重新输入后再决定）
                    _isActivated = false;
                    
                    // 聚焦到输入框
                    TxtApiKey.SelectAll();
                    TxtApiKey.Focus();
                }
            }
            else
            {
                // ⭐ 首次使用：显示激活面板，需要输入密钥
                System.Diagnostics.Debug.WriteLine("⚠️ 程序未激活，需要验证API Key");
                LoadingPanel.Visibility = Visibility.Collapsed;
                ActivationPanel.Visibility = Visibility.Visible;
                LoadingText.Text = "等待激活...";
                
                // 显示淡入动画
                try
                {
                    var fadeInStoryboard = (Storyboard)FindResource("FadeInStoryboard");
                    fadeInStoryboard.Begin();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"动画加载失败: {ex.Message}");
                    RootGrid.Opacity = 1;
                }
                
                // 聚焦到输入框
                _ = Dispatcher.BeginInvoke(new Action(() =>
                {
                    TxtApiKey.Focus();
                }), DispatcherPriority.Loaded);
            }
        }

        /// <summary>
        /// ⭐ 正常启动流程（已激活）- 进度条完成后自动过渡
        /// </summary>
        private async void StartNormalBoot()
        {
            // 启动进度条动画（等待完成）
            await RunAllProgressSteps();
            
            // 进度条完成后立即开始过渡动画
            await StartTransitionToMainWindow();
        }
        
        /// <summary>
        /// ⭐ 开始过渡到主窗口（交叉淡入淡出效果 - 启动页退场同时主窗口入场）
        /// </summary>
        private async Task StartTransitionToMainWindow()
        {
            System.Diagnostics.Debug.WriteLine("");
            System.Diagnostics.Debug.WriteLine("═══════════════════════════════════════════════════════════");
            System.Diagnostics.Debug.WriteLine("🎬 开始交叉过渡动画（启动页退场 + 主窗口入场）");
            System.Diagnostics.Debug.WriteLine("═══════════════════════════════════════════════════════════");
            
            try
            {
                // ═══════════════════════════════════════════════════════════
                // 阶段1：Logo 收缩闪光效果（准备退场）
                // ═══════════════════════════════════════════════════════════
                System.Diagnostics.Debug.WriteLine("📍 阶段1：Logo闪光效果");
                var phase1 = new Storyboard();
                
                // Logo 区域快速闪烁（表示即将过渡）
                var flashIn = new DoubleAnimation
                {
                    From = 1,
                    To = 1.3,
                    Duration = TimeSpan.FromMilliseconds(200),
                    AutoReverse = true
                };
                Storyboard.SetTarget(flashIn, ContentPanel);
                Storyboard.SetTargetProperty(flashIn, new PropertyPath(OpacityProperty));
                phase1.Children.Add(flashIn);
                
                var tcs1 = new TaskCompletionSource<bool>();
                phase1.Completed += (s, e) => tcs1.SetResult(true);
                phase1.Begin();
                await tcs1.Task;
                System.Diagnostics.Debug.WriteLine("✓ 阶段1完成");
                
                // ═══════════════════════════════════════════════════════════
                // 阶段2：⭐⭐ 交叉过渡 - 启动页退场 + 主窗口入场同时进行
                // ═══════════════════════════════════════════════════════════
                System.Diagnostics.Debug.WriteLine("📍 阶段2：交叉过渡开始");
                
                // 准备启动页退场动画
                RootGrid.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
                var transformGroup = new TransformGroup();
                transformGroup.Children.Add(new ScaleTransform(1, 1));
                transformGroup.Children.Add(new TranslateTransform(0, 0));
                RootGrid.RenderTransform = transformGroup;
                System.Diagnostics.Debug.WriteLine("✓ 启动页退场变换已设置");
                
                // ⭐ 先让主窗口显示（透明状态）并开始入场动画
                var mainWindow = Application.Current.MainWindow as MainWindow;
                if (mainWindow != null)
                {
                    System.Diagnostics.Debug.WriteLine("✓ 主窗口开始入场动画（交叉过渡）");
                    
                    // ⭐ 获取主窗口的根元素 MainBorder（Window不支持RenderTransform）
                    var mainBorder = mainWindow.FindName("MainBorder") as System.Windows.Controls.Border;
                    if (mainBorder == null)
                    {
                        System.Diagnostics.Debug.WriteLine("⚠️ 未找到MainBorder，跳过入场动画");
                        mainWindow.Show();
                        mainWindow.Activate();
                    }
                    else
                    {
                        // ═══════════════════════════════════════════════════════════
                        // ⭐⭐ 启用硬件加速和高质量渲染
                        // ═══════════════════════════════════════════════════════════
                        
                        // 启用位图缓存（GPU纹理缓存）- 自动利用独显
                        mainBorder.CacheMode = new BitmapCache 
                        { 
                            EnableClearType = true,        // 启用ClearType增强文字清晰度
                            RenderAtScale = 1.0,           // 1:1 渲染，保证清晰
                            SnapsToDevicePixels = false    // 关闭像素对齐，让动画更平滑
                        };
                        
                        // 设置高质量渲染选项
                        RenderOptions.SetBitmapScalingMode(mainBorder, BitmapScalingMode.HighQuality);
                        RenderOptions.SetEdgeMode(mainBorder, EdgeMode.Unspecified); // 抗锯齿
                        
                        // 设置初始状态（透明 + 缩小 + 下方）
                        mainWindow.Opacity = 0;
                        mainBorder.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
                        
                        var mainTransformGroup = new TransformGroup();
                        mainTransformGroup.Children.Add(new ScaleTransform(0.85, 0.85));  // 更明显的缩放效果
                        mainTransformGroup.Children.Add(new TranslateTransform(0, 50));   // 更明显的位移
                        mainBorder.RenderTransform = mainTransformGroup;
                        
                        // 显示主窗口（此时透明不可见）
                        mainWindow.Show();
                        System.Diagnostics.Debug.WriteLine("✓ 主窗口已显示（透明状态，硬件加速已启用）");
                        
                        // ═══════════════════════════════════════════════════════════
                        // ⭐ 创建主窗口入场动画（500-800ms，自适应帧率）
                        // ═══════════════════════════════════════════════════════════
                        var mainStoryboard = new Storyboard();
                        
                        // 淡入动画 - 使用 PowerEase 实现丝滑的加速曲线
                        var mainFadeIn = new DoubleAnimation
                        {
                            From = 0,
                            To = 1,
                            Duration = TimeSpan.FromMilliseconds(500),
                            BeginTime = TimeSpan.FromMilliseconds(80),
                            EasingFunction = new PowerEase { EasingMode = EasingMode.EaseOut, Power = 2 }
                        };
                        // 不设置 DesiredFrameRate，让系统自适应屏幕刷新率
                        Storyboard.SetTarget(mainFadeIn, mainWindow);
                        Storyboard.SetTargetProperty(mainFadeIn, new PropertyPath(Window.OpacityProperty));
                        mainStoryboard.Children.Add(mainFadeIn);
                        
                        // 放大动画 - 使用 ExponentialEase 实现自然的弹性感
                        var mainScaleX = new DoubleAnimation
                        {
                            From = 0.85,
                            To = 1,
                            Duration = TimeSpan.FromMilliseconds(650),
                            BeginTime = TimeSpan.FromMilliseconds(50),
                            EasingFunction = new ExponentialEase { EasingMode = EasingMode.EaseOut, Exponent = 4 }
                        };
                        Storyboard.SetTarget(mainScaleX, mainBorder);
                        Storyboard.SetTargetProperty(mainScaleX, new PropertyPath("RenderTransform.Children[0].ScaleX"));
                        mainStoryboard.Children.Add(mainScaleX);
                        
                        var mainScaleY = new DoubleAnimation
                        {
                            From = 0.85,
                            To = 1,
                            Duration = TimeSpan.FromMilliseconds(650),
                            BeginTime = TimeSpan.FromMilliseconds(50),
                            EasingFunction = new ExponentialEase { EasingMode = EasingMode.EaseOut, Exponent = 4 }
                        };
                        Storyboard.SetTarget(mainScaleY, mainBorder);
                        Storyboard.SetTargetProperty(mainScaleY, new PropertyPath("RenderTransform.Children[0].ScaleY"));
                        mainStoryboard.Children.Add(mainScaleY);
                        
                        // 上移动画 - 使用 CubicEase 实现平滑减速
                        var mainMoveUp = new DoubleAnimation
                        {
                            From = 50,
                            To = 0,
                            Duration = TimeSpan.FromMilliseconds(600),
                            BeginTime = TimeSpan.FromMilliseconds(0),
                            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                        };
                        Storyboard.SetTarget(mainMoveUp, mainBorder);
                        Storyboard.SetTargetProperty(mainMoveUp, new PropertyPath("RenderTransform.Children[1].Y"));
                        mainStoryboard.Children.Add(mainMoveUp);
                        
                        // 动画完成后清理
                        mainStoryboard.Completed += (s, e) =>
                        {
                            // 清理缓存和渲染设置
                            mainBorder.CacheMode = null;
                            RenderOptions.SetBitmapScalingMode(mainBorder, BitmapScalingMode.Unspecified);
                            mainBorder.RenderTransform = null;
                            mainWindow.Opacity = 1;
                            mainWindow.Activate();
                            System.Diagnostics.Debug.WriteLine("✓ 主窗口入场动画完成（交叉过渡）");
                        };
                        
                        // 开始主窗口入场动画
                        mainStoryboard.Begin();
                        System.Diagnostics.Debug.WriteLine("✓ 主窗口入场动画已启动（GPU加速，自适应帧率）");
                    }
                }
                
                // ═══════════════════════════════════════════════════════════
                // ⭐⭐ 启用启动页硬件加速
                // ═══════════════════════════════════════════════════════════
                RootGrid.CacheMode = new BitmapCache 
                { 
                    EnableClearType = true,
                    RenderAtScale = 1.0,
                    SnapsToDevicePixels = false  // 关闭像素对齐，动画更平滑
                };
                RenderOptions.SetBitmapScalingMode(RootGrid, BitmapScalingMode.HighQuality);
                
                // ═══════════════════════════════════════════════════════════
                // ⭐ 启动页退场动画（500-600ms，自适应帧率）
                // ═══════════════════════════════════════════════════════════
                var exitStoryboard = new Storyboard();
                
                // 淡出 - 使用 PowerEase 实现自然的加速曲线
                var fadeOut = new DoubleAnimation
                {
                    From = 1,
                    To = 0,
                    Duration = TimeSpan.FromMilliseconds(450),
                    EasingFunction = new PowerEase { EasingMode = EasingMode.EaseIn, Power = 2 }
                };
                // 不设置 DesiredFrameRate，自适应屏幕刷新率
                Storyboard.SetTarget(fadeOut, RootGrid);
                Storyboard.SetTargetProperty(fadeOut, new PropertyPath(OpacityProperty));
                exitStoryboard.Children.Add(fadeOut);
                
                // 缩小效果 - 使用 ExponentialEase 实现丝滑收缩
                var scaleDownX = new DoubleAnimation
                {
                    From = 1,
                    To = 0.9,
                    Duration = TimeSpan.FromMilliseconds(500),
                    EasingFunction = new ExponentialEase { EasingMode = EasingMode.EaseIn, Exponent = 3 }
                };
                Storyboard.SetTarget(scaleDownX, RootGrid);
                Storyboard.SetTargetProperty(scaleDownX, new PropertyPath("RenderTransform.Children[0].ScaleX"));
                exitStoryboard.Children.Add(scaleDownX);
                
                var scaleDownY = new DoubleAnimation
                {
                    From = 1,
                    To = 0.9,
                    Duration = TimeSpan.FromMilliseconds(500),
                    EasingFunction = new ExponentialEase { EasingMode = EasingMode.EaseIn, Exponent = 3 }
                };
                Storyboard.SetTarget(scaleDownY, RootGrid);
                Storyboard.SetTargetProperty(scaleDownY, new PropertyPath("RenderTransform.Children[0].ScaleY"));
                exitStoryboard.Children.Add(scaleDownY);
                
                // 向上飘走 - 使用 CubicEase 实现加速上升
                var moveUp = new DoubleAnimation
                {
                    From = 0,
                    To = -40,
                    Duration = TimeSpan.FromMilliseconds(450),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
                };
                Storyboard.SetTarget(moveUp, RootGrid);
                Storyboard.SetTargetProperty(moveUp, new PropertyPath("RenderTransform.Children[1].Y"));
                exitStoryboard.Children.Add(moveUp);
                
                var tcs2 = new TaskCompletionSource<bool>();
                exitStoryboard.Completed += (s, e) => 
                {
                    System.Diagnostics.Debug.WriteLine("✓ 启动页退场动画完成");
                    tcs2.SetResult(true);
                };
                exitStoryboard.Begin();
                System.Diagnostics.Debug.WriteLine("✓ 启动页退场动画已启动");
                
                await tcs2.Task;
                
                // ⭐ 等待主窗口动画有足够时间完成（主窗口动画约650ms）
                System.Diagnostics.Debug.WriteLine("⏳ 等待主窗口动画完成...");
                await Task.Delay(300);
                
                System.Diagnostics.Debug.WriteLine("═══════════════════════════════════════════════════════════");
                System.Diagnostics.Debug.WriteLine("🎬 交叉过渡动画完成，准备关闭启动页");
                System.Diagnostics.Debug.WriteLine("═══════════════════════════════════════════════════════════");
                System.Diagnostics.Debug.WriteLine("");
                
                // 关闭启动页
                DialogResult = true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"✗ 过渡动画失败: {ex.Message}");
                DialogResult = true;
            }
        }
        
        /// <summary>
        /// ⭐ API Key 输入框文本改变事件
        /// </summary>
        private void TxtApiKey_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            // 只有输入了内容才启用激活按钮
            BtnActivate.IsEnabled = !string.IsNullOrWhiteSpace(TxtApiKey.Text);
            
            // 清除之前的提示
            TxtActivationStatus.Text = "";
        }

        /// <summary>
        /// ⭐ 激活按钮点击事件
        /// </summary>
        private async void BtnActivate_Click(object sender, RoutedEventArgs e)
        {
            var apiKey = TxtApiKey.Text.Trim();
            
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                TxtActivationStatus.Text = "❌ 请输入API Key！";
                TxtActivationStatus.Foreground = new SolidColorBrush(Color.FromRgb(244, 67, 54));
                return;
            }

            // 禁用输入和按钮
            TxtApiKey.IsEnabled = false;
            BtnActivate.IsEnabled = false;
            BtnActivate.Content = "⏳ 正在验证...";
            TxtActivationStatus.Text = "正在验证API Key，请稍候...";
            TxtActivationStatus.Foreground = new SolidColorBrush(Color.FromRgb(255, 171, 0));

            // ⭐⭐ 验证API Key（捕获所有异常）
            bool isValid = false;
            string errorMessage = "";
            
            try
            {
                // ⭐ 调用API进行实际验证
                isValid = await ValidateApiKey(apiKey);
            }
            catch (Exception validateEx)
            {
                // ⛔ 验证过程中出现异常（网络错误等）
                System.Diagnostics.Debug.WriteLine($"✗ 验证过程出现异常: {validateEx.Message}");
                isValid = false;
                errorMessage = validateEx.Message;
            }
            
            try
            {
                if (isValid)
                {
                    // 验证成功
                    System.Diagnostics.Debug.WriteLine("✓ API Key验证成功");
                    TxtActivationStatus.Text = "✅ 验证成功！正在启动程序...";
                    TxtActivationStatus.Foreground = new SolidColorBrush(Color.FromRgb(76, 175, 80));
                    BtnActivate.Content = "✅ 激活成功";

                    // ⭐ 根据"记住密钥"选项决定是否保存
                    bool autoLogin = ChkAutoLogin.IsChecked == true;
                    
                    System.Diagnostics.Debug.WriteLine("=================================================================");
                    System.Diagnostics.Debug.WriteLine("=== 🔐 保存激活信息 ===");
                    System.Diagnostics.Debug.WriteLine($"📋 自动登录选项勾选状态: {autoLogin}");
                    System.Diagnostics.Debug.WriteLine($"📋 API Key: {apiKey.Substring(0, Math.Min(10, apiKey.Length))}... (共{apiKey.Length}字符)");
                    
                    if (autoLogin)
                    {
                        // ✅ 保存密钥，下次自动登录
                        System.Diagnostics.Debug.WriteLine("✅ 用户选择【记住密钥】，保存激活信息到配置文件");
                        _appData.TraySettings.IsActivated = true;
                        _appData.TraySettings.ActivationApiKey = apiKey;
                        _appData.TraySettings.ActivationDate = DateTime.Now;
                    }
                    else
                    {
                        // ⚠️ 不保存密钥，每次都要手动输入
                        System.Diagnostics.Debug.WriteLine("⚠️ 用户【未勾选】记住密钥，不保存激活信息（每次启动都需要输入）");
                        _appData.TraySettings.IsActivated = false;
                        _appData.TraySettings.ActivationApiKey = "";
                        _appData.TraySettings.ActivationDate = null;
                    }
                    
                    System.Diagnostics.Debug.WriteLine($"📝 设置后 IsActivated = {_appData.TraySettings.IsActivated}");
                    System.Diagnostics.Debug.WriteLine($"📝 设置后 ActivationApiKey = {(_appData.TraySettings.ActivationApiKey?.Length > 0 ? $"已保存({_appData.TraySettings.ActivationApiKey.Length}字符)" : "空字符串")}");
                    System.Diagnostics.Debug.WriteLine($"📝 设置后 ActivationDate = {_appData.TraySettings.ActivationDate}");
                    
                    // ⭐⭐ 更新所有使用官网默认配置的API密钥
                    int updatedCount = 0;
                    foreach (var config in _appData.ApiConfigs)
                    {
                        // 判断是否是官网默认配置（通过Provider或BaseUrl）
                        bool isOfficialConfig = config.Provider == "官网默认配置" || 
                                               config.BaseUrl == "https://api.gptsapi.net/v1" ||
                                               string.IsNullOrWhiteSpace(config.BaseUrl);
                        
                        if (isOfficialConfig)
                        {
                            config.ApiKey = apiKey;
                            updatedCount++;
                            System.Diagnostics.Debug.WriteLine($"✅ 更新配置【{config.Name}】的密钥");
                        }
                    }
                    
                    if (updatedCount > 0)
                    {
                        System.Diagnostics.Debug.WriteLine($"✅ 共更新了 {updatedCount} 个官网默认配置的密钥");
                    }
                    
                    // ⭐ 创建默认API配置（如果没有）
                    if (_appData.ApiConfigs.Count == 0)
                    {
                        System.Diagnostics.Debug.WriteLine("➕ 创建默认API配置");
                        var defaultConfig = new ApiConfig
                        {
                            Name = "默认配置",
                            Provider = "官网默认配置",
                            ApiKey = apiKey,
                            BaseUrl = "https://api.gptsapi.net/v1",
                            Model = "gpt-4o-mini",
                            Temperature = 0.7,
                            MaxTokens = 2000,
                            IsDefault = true
                        };
                        _appData.ApiConfigs.Add(defaultConfig);
                        System.Diagnostics.Debug.WriteLine($"✅ 默认API配置已添加: {defaultConfig.Name}");
                    }
                    
                    // ⭐⭐⭐ 关键：保存到文件
                    System.Diagnostics.Debug.WriteLine("💾 正在保存数据到文件...");
                    try
                    {
                        _dataService.SaveData(_appData);
                        System.Diagnostics.Debug.WriteLine("✅✅✅ 数据已成功保存到文件！");
                    }
                    catch (Exception saveEx)
                    {
                        System.Diagnostics.Debug.WriteLine($"❌ 保存失败：{saveEx.Message}");
                        System.Diagnostics.Debug.WriteLine($"❌ 异常堆栈：{saveEx.StackTrace}");
                        throw; // 重新抛出异常，让外层catch处理
                    }
                    
                    // ⭐⭐⭐ 立即验证：重新加载数据确认保存成功
                    System.Diagnostics.Debug.WriteLine("🔍 验证保存结果：重新加载数据文件...");
                    try
                    {
                        var verifyData = _dataService.LoadData();
                        System.Diagnostics.Debug.WriteLine("=== 📊 验证结果 ===");
                        System.Diagnostics.Debug.WriteLine($"✔️ 重新加载后 IsActivated = {verifyData.TraySettings?.IsActivated}");
                        System.Diagnostics.Debug.WriteLine($"✔️ 重新加载后 ActivationApiKey = {(verifyData.TraySettings?.ActivationApiKey?.Length > 0 ? $"已保存({verifyData.TraySettings.ActivationApiKey.Length}字符)" : "空字符串")}");
                        System.Diagnostics.Debug.WriteLine($"✔️ 重新加载后 ActivationDate = {verifyData.TraySettings?.ActivationDate}");
                        
                        // 🔥 关键验证：检查保存是否真的成功
                        if (autoLogin)
                        {
                            if (verifyData.TraySettings?.IsActivated == true && 
                                !string.IsNullOrWhiteSpace(verifyData.TraySettings?.ActivationApiKey))
                            {
                                System.Diagnostics.Debug.WriteLine("✅✅✅ 验证通过！自动登录信息已成功保存！");
                            }
                            else
                            {
                                System.Diagnostics.Debug.WriteLine("❌❌❌ 验证失败！数据未正确保存！");
                                System.Diagnostics.Debug.WriteLine($"❌ IsActivated期望=true, 实际={verifyData.TraySettings?.IsActivated}");
                                System.Diagnostics.Debug.WriteLine($"❌ ActivationApiKey期望=有内容, 实际={(verifyData.TraySettings?.ActivationApiKey?.Length > 0 ? "有内容" : "空")}");
                            }
                        }
                        else
                        {
                            System.Diagnostics.Debug.WriteLine("⚠️ 用户未勾选自动登录，下次启动仍需手动输入密钥");
                        }
                        System.Diagnostics.Debug.WriteLine("==================");
                    }
                    catch (Exception loadEx)
                    {
                        System.Diagnostics.Debug.WriteLine($"❌ 验证加载失败：{loadEx.Message}");
                    }
                    System.Diagnostics.Debug.WriteLine("=================================================================");

                    // 延迟1秒后切换到正常启动流程
                    await System.Threading.Tasks.Task.Delay(1000);
                    
                    // 隐藏激活面板，显示加载面板
                    ActivationPanel.Visibility = Visibility.Collapsed;
                    LoadingPanel.Visibility = Visibility.Visible;
                    _isActivated = autoLogin; // 只有勾选了才标记为已激活
                    
                    // 启动正常流程
                    StartNormalBoot();
                }
                else
                {
                    // ⛔ 验证失败：显示详细错误信息
                    System.Diagnostics.Debug.WriteLine("✗ API Key验证失败");
                    
                    // ⭐ 根据错误类型显示不同的提示信息
                    if (!string.IsNullOrWhiteSpace(errorMessage))
                    {
                        // 网络错误或其他异常
                        if (errorMessage.Contains("网络") || errorMessage.Contains("请求失败") || errorMessage.Contains("超时") || errorMessage.Contains("连接"))
                        {
                            TxtActivationStatus.Text = $"❌ 网络连接失败\n\n{errorMessage}\n\n请检查您的网络连接后重试。";
                        }
                        else
                        {
                            TxtActivationStatus.Text = $"❌ 验证失败\n\n{errorMessage}\n\n请联系技术支持或重试。";
                        }
                    }
                    else
                    {
                        // API密钥无效
                        TxtActivationStatus.Text = "❌ API Key验证失败\n\n密钥无效或已过期，请检查API Key是否正确，或购买有效的API Key后重试。";
                    }
                    
                    TxtActivationStatus.Foreground = new SolidColorBrush(Color.FromRgb(244, 67, 54));
                    BtnActivate.Content = "🔐 激活程序";
                    
                    // 重新启用输入
                    TxtApiKey.IsEnabled = true;
                    BtnActivate.IsEnabled = true;
                    TxtApiKey.SelectAll();
                    TxtApiKey.Focus();
                }
            }
            catch (Exception ex)
            {
                // ⛔ 保存数据过程中出错（不应该发生，但需要处理）
                System.Diagnostics.Debug.WriteLine($"✗ 保存激活信息时出错: {ex.Message}");
                TxtActivationStatus.Text = $"❌ 保存激活信息失败\n\n{ex.Message}\n\n请检查程序目录是否有写入权限。";
                TxtActivationStatus.Foreground = new SolidColorBrush(Color.FromRgb(244, 67, 54));
                BtnActivate.Content = "🔐 激活程序";
                
                // 重新启用输入
                TxtApiKey.IsEnabled = true;
                BtnActivate.IsEnabled = true;
            }
        }

        /// <summary>
        /// ⭐ 验证API Key是否有效（调用实际API）
        /// </summary>
        private async System.Threading.Tasks.Task<bool> ValidateApiKey(string apiKey)
        {
            try
            {
                using (var httpClient = new HttpClient())
                {
                    httpClient.Timeout = TimeSpan.FromSeconds(15);

                    // 使用默认模型发起测试请求
                    var requestData = new
                    {
                        model = "gpt-4o-mini",
                        messages = new[] 
                        { 
                            new { role = "user", content = "Hi" } 
                        },
                        temperature = 0.7,
                        max_tokens = 10,
                        stream = false
                    };

                    var request = new HttpRequestMessage(HttpMethod.Post, "https://api.gptsapi.net/v1/chat/completions");
                    request.Headers.Add("Authorization", $"Bearer {apiKey}");
                    request.Content = new StringContent(
                        JsonConvert.SerializeObject(requestData),
                        Encoding.UTF8,
                        "application/json"
                    );

                    var response = await httpClient.SendAsync(request);
                    var responseBody = await response.Content.ReadAsStringAsync();

                    if (response.IsSuccessStatusCode)
                    {
                        // 检查是否有正常的AI回复
                        var json = JObject.Parse(responseBody);
                        var content = json["choices"]?[0]?["message"]?["content"]?.ToString();
                        
                        // 只要有回复内容，就算验证成功
                        return !string.IsNullOrWhiteSpace(content);
                    }
                    else
                    {
                        System.Diagnostics.Debug.WriteLine($"API调用失败: {(int)response.StatusCode} - {responseBody}");
                        return false;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"API验证异常: {ex.Message}");
                throw new Exception($"网络请求失败: {ex.Message}");
            }
        }

        /// <summary>
        /// ⭐ 进度步骤的核心实现（可等待）
        /// </summary>
        private async Task RunAllProgressSteps()
        {
            _progress = 0;
            // ⭐ 步骤1：初始化引擎
            await RunLoadingStep("🔧 正在初始化引擎...", "启动应用程序核心组件", 8, async () => {
                await Task.Run(() => {
                    var _ = typeof(System.Windows.Controls.WebBrowser);
                    var __ = typeof(Newtonsoft.Json.JsonConvert);
                    var ___ = typeof(System.Windows.Controls.ComboBox);
                });
            });
            
            // ⭐ 步骤2：验证数据完整性
            await RunLoadingStep("📁 正在验证数据完整性...", $"已加载 {_appData?.ApiConfigs?.Count ?? 0} 个API配置", 16, async () => {
                await Task.Run(() => {
                    if (_appData?.Conversations != null)
                    {
                        foreach (var conv in _appData.Conversations) { var _ = conv.Messages?.Count; }
                    }
                });
            });
            
            // ⭐ 步骤3：索引对话记录
            await RunLoadingStep("💬 正在索引对话记录...", $"共 {_appData?.Conversations?.Count ?? 0} 条对话", 24, async () => {
                await Task.Run(() => {
                    if (_appData?.Conversations != null)
                    {
                        var grouped = _appData.Conversations.GroupBy(c => c.GroupId ?? "默认分组").ToList();
                    }
                });
            });
            
            // ⭐ 步骤4：加载模型库
            await RunLoadingStep("🤖 正在加载模型库...", "预加载AI模型配置", 32, async () => {
                await Task.Run(() => {
                    var models = Services.ModelConfigRepository.GetAllModels();
                    System.Diagnostics.Debug.WriteLine($"✓ 预加载模型库: {models?.Count ?? 0} 个模型");
                });
            });
            
            // ⭐ 步骤5：初始化快捷短语
            await RunLoadingStep("⚡ 正在初始化快捷短语...", $"共 {_appData?.QuickPhrases?.Count ?? 0} 条快捷短语", 40, async () => {
                await Task.Run(() => {
                    if (_appData?.QuickPhrases != null)
                    {
                        foreach (var phrase in _appData.QuickPhrases) { var _ = phrase.Content; }
                    }
                });
            });
            
            // ⭐ 步骤6：预加载设置页面组件
            await RunLoadingStep("⚙️ 正在预加载设置组件...", "准备设置页面控件", 50, async () => {
                await Dispatcher.InvokeAsync(() => {
                    // 预加载设置页面用到的控件类型
                    var _ = typeof(System.Windows.Controls.TabControl);
                    var __ = typeof(System.Windows.Controls.Slider);
                    var ___ = typeof(System.Windows.Controls.CheckBox);
                    var ____ = typeof(System.Windows.Controls.ListBox);
                    var _____ = typeof(System.Windows.Controls.RadioButton);
                });
            });
            
            // ⭐ 步骤7：预编译主题资源
            await RunLoadingStep("🎨 正在预编译主题资源...", "加载所有界面样式", 60, async () => {
                await Dispatcher.InvokeAsync(() => {
                    // 预加载所有主题资源
                    var resources = new[] {
                        "WindowBackgroundBrush", "TextBrush", "TextSecondaryBrush",
                        "BorderBrush", "AccentBrush", "SidebarBackgroundBrush",
                        "InputBackgroundBrush", "ButtonBackgroundBrush"
                    };
                    foreach (var res in resources)
                    {
                        var _ = Application.Current.TryFindResource(res);
                    }
                });
            });
            
            // ⭐ 步骤8：预热网络组件
            await RunLoadingStep("🌐 正在预热网络组件...", "初始化HTTP客户端", 70, async () => {
                await Task.Run(() => {
                    using (var client = new System.Net.Http.HttpClient()) { client.Timeout = TimeSpan.FromSeconds(1); }
                });
            });
            
            // ⭐ 步骤9：预加载WebView2
            await RunLoadingStep("🖼️ 正在准备聊天界面...", "预加载WebView2渲染引擎", 80, async () => {
                await Task.Run(() => { 
                    var _ = typeof(Microsoft.Web.WebView2.Wpf.WebView2);
                    var __ = typeof(Microsoft.Web.WebView2.Core.CoreWebView2);
                });
            });
            
            // ⭐ 步骤10：预加载字体和图标
            await RunLoadingStep("🔤 正在加载字体资源...", "准备界面字体", 90, async () => {
                await Dispatcher.InvokeAsync(() => {
                    var fonts = System.Windows.Media.Fonts.SystemFontFamilies;
                    System.Diagnostics.Debug.WriteLine($"✓ 系统字体数量: {fonts.Count}");
                });
            });
            
            // ⭐ 步骤11：最后准备
            await RunLoadingStep("✨ 即将完成...", "正在进行最后的准备工作", 100, async () => {
                await Task.Delay(150); // 稍微停留让用户看到100%
            });
            
            LoadingText.Text = "✅ 启动完成！";
            LoadingDetail.Text = "欢迎使用 OMNINET 万智天网";
            ProgressText.Foreground = new SolidColorBrush(Color.FromRgb(76, 175, 80));
            
            // 完成后稍微停留
            await Task.Delay(200);
        }
        
        /// <summary>
        /// 执行加载步骤
        /// </summary>
        private async Task RunLoadingStep(string text, string detail, int targetProgress, Func<Task> action)
        {
            LoadingText.Text = text;
            LoadingDetail.Text = detail;
            
            try { await action(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"⚠️ 加载异常: {ex.Message}"); }
            
            await AnimateProgressTo(targetProgress);
        }
        
        /// <summary>
        /// 动画过渡到目标进度（平滑过渡）
        /// </summary>
        private async Task AnimateProgressTo(int targetProgress)
        {
            while (_progress < targetProgress)
            {
                _progress += 1; // 每次增加1%，更平滑
                if (_progress > targetProgress) _progress = targetProgress;
                
                ProgressText.Text = $"{(int)_progress}%";
                
                var animation = new DoubleAnimation
                {
                    To = _progress * 3.2,
                    Duration = TimeSpan.FromMilliseconds(25),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };
                ProgressBar.BeginAnimation(WidthProperty, animation);
                
                await Task.Delay(25); // 增加延迟，让进度条更平滑
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
        }
        
        /// <summary>
        /// ⭐ 一键导入备份按钮点击事件
        /// </summary>
        private async void BtnImportBackup_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // 禁用所有输入
                TxtApiKey.IsEnabled = false;
                BtnActivate.IsEnabled = false;
                BtnImportBackup.IsEnabled = false;
                
                var dialog = new Microsoft.Win32.OpenFileDialog
                {
                    Filter = "AIPT 备份文件 (*.zip)|*.zip",
                    Title = "选择备份文件"
                };

                if (dialog.ShowDialog() != true)
                {
                    // 用户取消，恢复控件
                    TxtApiKey.IsEnabled = true;
                    BtnActivate.IsEnabled = !string.IsNullOrWhiteSpace(TxtApiKey.Text);
                    BtnImportBackup.IsEnabled = true;
                    return;
                }

                // 更新状态提示
                TxtActivationStatus.Text = "📦 正在解析备份文件...";
                TxtActivationStatus.Foreground = new SolidColorBrush(Color.FromRgb(255, 171, 0));
                
                await System.Threading.Tasks.Task.Delay(300); // 让用户看到提示
                
                string tempDir = null;
                
                try
                {
                    // 解压到临时目录
                    tempDir = Path.Combine(Path.GetTempPath(), $"AIPT_Import_{Guid.NewGuid()}");
                    Directory.CreateDirectory(tempDir);
                    
                    ZipFile.ExtractToDirectory(dialog.FileName, tempDir);
                    System.Diagnostics.Debug.WriteLine($"✓ 备份文件已解压到: {tempDir}");
                    
                    // 读取 API 配置
                    var apiConfigFile = Path.Combine(tempDir, "api_configs.json");
                    if (!File.Exists(apiConfigFile))
                    {
                        throw new Exception("备份文件中未找到 API 配置信息");
                    }
                    
                    var json = File.ReadAllText(apiConfigFile);
                    var apiConfigs = JsonConvert.DeserializeObject<List<ApiConfig>>(json);
                    
                    if (apiConfigs == null || apiConfigs.Count == 0)
                    {
                        throw new Exception("备份文件中没有有效的 API 配置");
                    }
                    
                    // 查找默认配置或第一个配置
                    var defaultConfig = apiConfigs.FirstOrDefault(c => c.IsDefault) ?? apiConfigs.First();
                    var apiKey = defaultConfig.ApiKey;
                    
                    if (string.IsNullOrWhiteSpace(apiKey))
                    {
                        throw new Exception("备份文件中的 API Key 为空");
                    }
                    
                    System.Diagnostics.Debug.WriteLine($"✓ 从备份中提取到 API Key (长度: {apiKey.Length})");
                    
                    // 更新状态
                    TxtActivationStatus.Text = "🔑 正在验证 API Key...";
                    await System.Threading.Tasks.Task.Delay(300);
                    
                    // ⭐⭐ 验证 API Key（捕获所有异常）
                    bool isValid = false;
                    string validateErrorMsg = "";
                    
                    try
                    {
                        isValid = await ValidateApiKey(apiKey);
                    }
                    catch (Exception validateEx)
                    {
                        // ⛔ 验证过程中出现异常（网络错误等）
                        System.Diagnostics.Debug.WriteLine($"✗ 验证过程出现异常: {validateEx.Message}");
                        isValid = false;
                        validateErrorMsg = validateEx.Message;
                    }
                    
                    if (!isValid)
                    {
                        // ⛔ API Key 验证失败，询问用户是否继续导入其他数据
                        System.Diagnostics.Debug.WriteLine("⚠️ API Key 验证失败，询问用户是否继续导入");
                        
                        // ⭐ 根据错误类型显示不同的提示信息
                        string errorDetail = "";
                        if (!string.IsNullOrWhiteSpace(validateErrorMsg))
                        {
                            if (validateErrorMsg.Contains("网络") || validateErrorMsg.Contains("请求失败") || validateErrorMsg.Contains("超时") || validateErrorMsg.Contains("连接"))
                            {
                                errorDetail = $"（网络连接失败：{validateErrorMsg}）";
                            }
                            else
                            {
                                errorDetail = $"（{validateErrorMsg}）";
                            }
                        }
                        else
                        {
                            errorDetail = "（密钥无效或已过期）";
                        }
                        
                        TxtActivationStatus.Text = $"⚠️ API Key 验证失败 {errorDetail}";
                        TxtActivationStatus.Foreground = new SolidColorBrush(Color.FromRgb(255, 171, 0));
                        
                        var result = MessageBox.Show(
                            $"备份文件中的 API Key 验证失败 {errorDetail}\n\n" +
                            "是否继续导入其他数据（聊天记录、配置、快捷短语等）？\n\n" +
                            "选择【是】：导入除 API Key 外的所有数据，稍后您需要重新输入有效的 API Key\n" +
                            "选择【否】：取消本次导入",
                            "API Key 验证失败",
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Warning
                        );
                        
                        if (result != MessageBoxResult.Yes)
                        {
                            // 用户选择取消导入
                            System.Diagnostics.Debug.WriteLine("✗ 用户取消导入");
                            TxtActivationStatus.Text = "❌ 已取消导入";
                            TxtActivationStatus.Foreground = new SolidColorBrush(Color.FromRgb(244, 67, 54));
                            
                            // 恢复控件
                            TxtApiKey.IsEnabled = true;
                            BtnActivate.IsEnabled = !string.IsNullOrWhiteSpace(TxtApiKey.Text);
                            BtnImportBackup.IsEnabled = true;
                            return;
                        }
                        
                        // 用户选择继续导入（不包含无效的API Key）
                        System.Diagnostics.Debug.WriteLine("✓ 用户选择继续导入其他数据（不含API Key）");
                        TxtActivationStatus.Text = "📦 正在导入其他数据...";
                        TxtActivationStatus.Foreground = new SolidColorBrush(Color.FromRgb(76, 175, 80));
                        await System.Threading.Tasks.Task.Delay(300);
                        
                        // 导入数据，但不保存API Key（传null表示不激活）
                        await ImportAllDataFromBackup(tempDir, null);
                        
                        // 显示消息并返回激活面板
                        TxtActivationStatus.Text = "✅ 数据导入完成！请输入有效的 API Key 激活程序";
                        TxtActivationStatus.Foreground = new SolidColorBrush(Color.FromRgb(76, 175, 80));
                        
                        // 恢复控件，让用户输入新的API Key
                        TxtApiKey.IsEnabled = true;
                        TxtApiKey.Text = ""; // 清空输入框
                        BtnActivate.IsEnabled = false;
                        BtnImportBackup.IsEnabled = true;
                        TxtApiKey.Focus();
                        
                        MessageBox.Show(
                            "备份数据（聊天记录、配置等）已成功导入！\n\n" +
                            "请输入有效的 API Key 并点击【激活并启动】按钮完成激活。",
                            "导入成功",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information
                        );
                        return;
                    }
                    
                    System.Diagnostics.Debug.WriteLine("✅ API Key 验证通过");
                    TxtActivationStatus.Text = "✅ 验证通过！正在导入数据...";
                    TxtActivationStatus.Foreground = new SolidColorBrush(Color.FromRgb(76, 175, 80));
                    await System.Threading.Tasks.Task.Delay(300);
                    
                    // 导入所有数据（包含有效的API Key）
                    await ImportAllDataFromBackup(tempDir, apiKey);
                    
                    // 显示成功消息
                    TxtActivationStatus.Text = "🎉 导入成功！正在启动程序...";
                    await System.Threading.Tasks.Task.Delay(1000);
                    
                    // 切换到加载面板，启动正常流程
                    ActivationPanel.Visibility = Visibility.Collapsed;
                    LoadingPanel.Visibility = Visibility.Visible;
                    _isActivated = true;
                    
                    StartNormalBoot();
                }
                finally
                {
                    // 清理临时文件
                    if (tempDir != null && Directory.Exists(tempDir))
                    {
                        try
                        {
                            Directory.Delete(tempDir, true);
                        }
                        catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"✗ 导入失败: {ex.Message}");
                
                TxtActivationStatus.Text = $"❌ 导入失败：{ex.Message}";
                TxtActivationStatus.Foreground = new SolidColorBrush(Color.FromRgb(244, 67, 54));
                
                // 恢复控件
                TxtApiKey.IsEnabled = true;
                BtnActivate.IsEnabled = !string.IsNullOrWhiteSpace(TxtApiKey.Text);
                BtnImportBackup.IsEnabled = true;
                
                MessageBox.Show(
                    $"导入备份失败！\n\n{ex.Message}\n\n请检查备份文件是否完整，或手动输入 API Key。",
                    "导入失败",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }
        
        /// <summary>
        /// 从备份文件导入所有数据
        /// </summary>
        private async System.Threading.Tasks.Task ImportAllDataFromBackup(string tempDir, string apiKey)
        {
            try
            {
                // 1. 导入 API 配置
                var apiConfigFile = Path.Combine(tempDir, "api_configs.json");
                if (File.Exists(apiConfigFile))
                {
                    var json = File.ReadAllText(apiConfigFile);
                    var apiConfigs = JsonConvert.DeserializeObject<List<ApiConfig>>(json);
                    if (apiConfigs != null)
                    {
                        _appData.ApiConfigs.Clear();
                        int updatedCount = 0;
                        
                        foreach (var config in apiConfigs)
                        {
                            // ⭐ 如果API Key无效（为null），清除所有配置中的API Key
                            if (string.IsNullOrWhiteSpace(apiKey))
                            {
                                config.ApiKey = "";
                                System.Diagnostics.Debug.WriteLine($"⚠️ 清除配置【{config.Name}】中的 API Key（原Key已失效）");
                            }
                            else
                            {
                                // ⭐⭐ API Key有效，更新所有使用官网默认配置的密钥
                                bool isOfficialConfig = config.Provider == "官网默认配置" || 
                                                       config.BaseUrl == "https://api.gptsapi.net/v1" ||
                                                       string.IsNullOrWhiteSpace(config.BaseUrl);
                                
                                if (isOfficialConfig)
                                {
                                    config.ApiKey = apiKey;
                                    updatedCount++;
                                    System.Diagnostics.Debug.WriteLine($"✅ 更新配置【{config.Name}】的密钥为新验证的密钥");
                                }
                            }
                            _appData.ApiConfigs.Add(config);
                        }
                        
                        if (updatedCount > 0)
                        {
                            System.Diagnostics.Debug.WriteLine($"✅ 共更新了 {updatedCount} 个官网默认配置的密钥");
                        }
                        System.Diagnostics.Debug.WriteLine($"✓ 导入 {apiConfigs.Count} 个 API 配置");
                    }
                }
                
                // 2. 导入用户信息
                var userProfileFile = Path.Combine(tempDir, "user_profile.json");
                if (File.Exists(userProfileFile))
                {
                    var json = File.ReadAllText(userProfileFile);
                    var userProfile = JsonConvert.DeserializeObject<UserProfile>(json);
                    if (userProfile != null)
                    {
                        _appData.UserProfile = userProfile;
                        System.Diagnostics.Debug.WriteLine("✓ 导入用户信息");
                    }
                }
                
                // 3. 导入快捷短语
                var quickPhrasesFile = Path.Combine(tempDir, "quick_phrases.json");
                if (File.Exists(quickPhrasesFile))
                {
                    var json = File.ReadAllText(quickPhrasesFile);
                    var phrasesData = JsonConvert.DeserializeObject<dynamic>(json);
                    if (phrasesData != null)
                    {
                        var phrases = JsonConvert.DeserializeObject<List<QuickPhrase>>(phrasesData.Phrases.ToString());
                        var categories = JsonConvert.DeserializeObject<List<string>>(phrasesData.Categories.ToString());
                        
                        if (phrases != null)
                        {
                            _appData.QuickPhrases.Clear();
                            foreach (var phrase in phrases)
                                _appData.QuickPhrases.Add(phrase);
                        }
                        
                        if (categories != null)
                        {
                            _appData.QuickPhraseCategories.Clear();
                            foreach (var category in categories)
                                _appData.QuickPhraseCategories.Add(category);
                        }
                        
                        System.Diagnostics.Debug.WriteLine($"✓ 导入 {phrases?.Count ?? 0} 个快捷短语");
                    }
                }
                
                // 4. 导入聊天记录
                var conversationsFile = Path.Combine(tempDir, "conversations.json");
                if (File.Exists(conversationsFile))
                {
                    var json = File.ReadAllText(conversationsFile);
                    var conversationsData = JsonConvert.DeserializeObject<dynamic>(json);
                    if (conversationsData != null)
                    {
                        var conversations = JsonConvert.DeserializeObject<List<Conversation>>(conversationsData.Conversations.ToString());
                        var groups = JsonConvert.DeserializeObject<List<ConversationGroup>>(conversationsData.Groups.ToString());
                        
                        if (conversations != null)
                        {
                            _appData.Conversations.Clear();
                            foreach (var conv in conversations)
                                _appData.Conversations.Add(conv);
                            
                            if (groups != null)
                            {
                                _appData.Groups.Clear();
                                foreach (var group in groups)
                                    _appData.Groups.Add(group);
                            }
                            
                            System.Diagnostics.Debug.WriteLine($"✓ 导入 {conversations.Count} 个对话");
                        }
                    }
                }
                
                // 5. 导入托盘设置
                var trayFile = Path.Combine(tempDir, "tray_settings.json");
                if (File.Exists(trayFile))
                {
                    var json = File.ReadAllText(trayFile);
                    var traySettings = JsonConvert.DeserializeObject<TraySettings>(json);
                    if (traySettings != null)
                    {
                        // ⭐ 根据apiKey是否为null决定是否激活
                        if (!string.IsNullOrWhiteSpace(apiKey))
                        {
                            // API Key有效，设置为已激活状态
                            traySettings.IsActivated = true;
                            traySettings.ActivationApiKey = apiKey;
                            traySettings.ActivationDate = DateTime.Now;
                            System.Diagnostics.Debug.WriteLine("✓ 导入托盘设置（已激活）");
                        }
                        else
                        {
                            // API Key无效，清除激活状态
                            traySettings.IsActivated = false;
                            traySettings.ActivationApiKey = "";
                            traySettings.ActivationDate = null;
                            System.Diagnostics.Debug.WriteLine("✓ 导入托盘设置（未激活，需要重新输入API Key）");
                        }
                        _appData.TraySettings = traySettings;
                    }
                }
                else
                {
                    // 如果没有托盘设置，根据apiKey决定激活状态
                    if (!string.IsNullOrWhiteSpace(apiKey))
                    {
                        _appData.TraySettings.IsActivated = true;
                        _appData.TraySettings.ActivationApiKey = apiKey;
                        _appData.TraySettings.ActivationDate = DateTime.Now;
                    }
                    else
                    {
                        _appData.TraySettings.IsActivated = false;
                        _appData.TraySettings.ActivationApiKey = "";
                        _appData.TraySettings.ActivationDate = null;
                    }
                }
                
                // 6. 导入界面布局
                var layoutFile = Path.Combine(tempDir, "ui_layout.json");
                if (File.Exists(layoutFile))
                {
                    var json = File.ReadAllText(layoutFile);
                    var uiLayout = JsonConvert.DeserializeObject<Models.UiLayoutSettings>(json);
                    if (uiLayout != null)
                    {
                        _appData.UiLayout = uiLayout;
                        
                        // 同步主题模式
                        if (_appData.TraySettings != null)
                        {
                            _appData.TraySettings.ThemeMode = uiLayout.ThemeMode;
                        }
                        
                        System.Diagnostics.Debug.WriteLine("✓ 导入界面布局");
                    }
                }
                
                // 7. 导入图片附件
                var attachmentSourceDir = Path.Combine(tempDir, "Attachments");
                if (Directory.Exists(attachmentSourceDir))
                {
                    var attachmentFiles = Directory.GetFiles(attachmentSourceDir, "*.*", SearchOption.AllDirectories);
                    if (attachmentFiles.Length > 0)
                    {
                        var attachmentTargetDir = _dataService.GetAttachmentFolder();
                        
                        foreach (var file in attachmentFiles)
                        {
                            var relativePath = file.Substring(attachmentSourceDir.Length + 1);
                            var destFile = Path.Combine(attachmentTargetDir, relativePath);
                            var destDir = Path.GetDirectoryName(destFile);
                            if (!Directory.Exists(destDir))
                                Directory.CreateDirectory(destDir);
                            File.Copy(file, destFile, true);
                        }
                        
                        System.Diagnostics.Debug.WriteLine($"✓ 导入 {attachmentFiles.Length} 个附件");
                    }
                }
                
                // ⭐⭐ 保存所有数据
                _dataService.SaveData(_appData);
                System.Diagnostics.Debug.WriteLine("✅ 所有数据已保存到配置文件");
                
                await System.Threading.Tasks.Task.Delay(100); // 确保保存完成
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 导入数据时出错: {ex.Message}");
                throw new Exception($"导入数据失败：{ex.Message}");
            }
        }
        
        /// <summary>
        /// ⭐ 应用主题（明亮/暗夜模式）
        /// </summary>
        private void ApplyTheme()
        {
            try
            {
                // 获取主题模式 (0=明亮, 1=暗夜, 2=跟随系统)
                int themeMode = _appData?.TraySettings?.ThemeMode ?? 2;
                
                // 如果是跟随系统，检测系统主题
                if (themeMode == 2)
                {
                    themeMode = Helpers.ThemeManager.IsSystemDarkMode() ? 1 : 0;
                }
                
                bool isDarkMode = themeMode == 1;
                System.Diagnostics.Debug.WriteLine($"🎨 启动页面应用主题: {(isDarkMode ? "暗夜模式" : "明亮模式")}");
                
                if (isDarkMode)
                {
                    ApplyDarkTheme();
                }
                else
                {
                    ApplyLightTheme();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 应用主题失败: {ex.Message}，使用默认暗夜主题");
                ApplyDarkTheme();
            }
        }
        
        /// <summary>
        /// ⭐ 应用暗夜主题
        /// </summary>
        private void ApplyDarkTheme()
        {
            // 背景渐变（深色）
            var bgBorder = RootGrid.Children[0] as System.Windows.Controls.Border;
            if (bgBorder != null)
            {
                var gradient = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(1, 1)
                };
                gradient.GradientStops.Add(new GradientStop(Color.FromRgb(10, 13, 28), 0));
                gradient.GradientStops.Add(new GradientStop(Color.FromRgb(20, 24, 36), 0.5));
                gradient.GradientStops.Add(new GradientStop(Color.FromRgb(26, 31, 46), 1));
                bgBorder.Background = gradient;
            }
            
            System.Diagnostics.Debug.WriteLine("✅ 暗夜主题已应用");
        }
        
        /// <summary>
        /// ⭐ 应用明亮主题
        /// </summary>
        private void ApplyLightTheme()
        {
            // 背景渐变（明亮）
            var bgBorder = RootGrid.Children[0] as System.Windows.Controls.Border;
            if (bgBorder != null)
            {
                var gradient = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0),
                    EndPoint = new Point(1, 1)
                };
                gradient.GradientStops.Add(new GradientStop(Color.FromRgb(240, 242, 245), 0));
                gradient.GradientStops.Add(new GradientStop(Color.FromRgb(250, 251, 252), 0.5));
                gradient.GradientStops.Add(new GradientStop(Color.FromRgb(245, 247, 250), 1));
                bgBorder.Background = gradient;
            }
            
            // 网格装饰（浅色）
            if (RootGrid.Children.Count > 1 && RootGrid.Children[1] is System.Windows.Controls.Canvas gridCanvas)
            {
                gridCanvas.Opacity = 0.08;
                var gridPath = gridCanvas.Children[0] as System.Windows.Shapes.Path;
                if (gridPath != null)
                {
                    gridPath.Stroke = new SolidColorBrush(Color.FromRgb(33, 33, 33));
                }
            }
            
            // 主品牌文字（深色）
            UpdateTextBlockColor("OMNINET", Colors.Black, 0.95);
            UpdateTextBlockColor("万智天网", Color.FromRgb(50, 100, 180), 0.8);
            UpdateTextBlockColor("只为你能走的更远", Color.FromRgb(33, 33, 33), 0.85);
            UpdateTextBlockColor("v3.9.5", Color.FromRgb(90, 140, 200), 0.7);
            
            // Slogan 边框（明亮模式）
            var sloganBorder = FindSloganBorder();
            if (sloganBorder != null)
            {
                sloganBorder.Background = new SolidColorBrush(Color.FromArgb(20, 66, 165, 245));
                sloganBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(40, 66, 165, 245));
            }
            
            // 右侧面板背景（浅色半透明）
            var rightPanel = ContentPanel.Children.OfType<System.Windows.Controls.Border>().FirstOrDefault();
            if (rightPanel != null)
            {
                rightPanel.Background = new SolidColorBrush(Color.FromArgb(25, 255, 255, 255));
                rightPanel.BorderBrush = new SolidColorBrush(Color.FromArgb(30, 66, 165, 246));
            }
            
            // 更新加载面板和激活面板的文字颜色
            UpdateLoadingPanelColors();
            UpdateActivationPanelColors();
            
            System.Diagnostics.Debug.WriteLine("✅ 明亮主题已应用");
        }
        
        /// <summary>
        /// 更新 TextBlock 颜色
        /// </summary>
        private void UpdateTextBlockColor(string text, Color color, double opacity)
        {
            var textBlock = FindTextBlock(text);
            if (textBlock != null)
            {
                textBlock.Foreground = new SolidColorBrush(color);
                textBlock.Opacity = opacity;
            }
        }
        
        /// <summary>
        /// 查找指定文本的 TextBlock
        /// </summary>
        private System.Windows.Controls.TextBlock FindTextBlock(string text)
        {
            return FindVisualChildren<System.Windows.Controls.TextBlock>(RootGrid)
                .FirstOrDefault(tb => tb.Text == text);
        }
        
        /// <summary>
        /// 查找 Slogan 边框
        /// </summary>
        private System.Windows.Controls.Border FindSloganBorder()
        {
            return FindVisualChildren<System.Windows.Controls.Border>(RootGrid)
                .FirstOrDefault(b => b.CornerRadius.TopLeft == 20 && b.Padding.Left == 24);
        }
        
        /// <summary>
        /// 更新加载面板颜色（明亮模式）
        /// </summary>
        private void UpdateLoadingPanelColors()
        {
            // "正在启动" 标题
            var loadingTitle = FindVisualChildren<System.Windows.Controls.TextBlock>(LoadingPanel)
                .FirstOrDefault(tb => tb.FontSize == 24);
            if (loadingTitle != null)
            {
                loadingTitle.Foreground = new SolidColorBrush(Color.FromRgb(33, 33, 33));
            }
            
            // 加载文字
            if (LoadingText != null)
            {
                LoadingText.Foreground = new SolidColorBrush(Color.FromRgb(90, 140, 200));
            }
            
            // "快速访问" 标题
            var quickAccessTitle = FindVisualChildren<System.Windows.Controls.TextBlock>(LoadingPanel)
                .FirstOrDefault(tb => tb.Text == "快速访问");
            if (quickAccessTitle != null)
            {
                quickAccessTitle.Foreground = new SolidColorBrush(Color.FromRgb(33, 33, 33));
            }
            
            // 功能卡片
            var featureCards = FindVisualChildren<System.Windows.Controls.Border>(LoadingPanel)
                .Where(b => b.CornerRadius.TopLeft == 8 && b.Padding.Left == 16);
            foreach (var card in featureCards)
            {
                card.Background = new SolidColorBrush(Color.FromArgb(15, 66, 165, 245));
                card.BorderBrush = new SolidColorBrush(Color.FromArgb(25, 66, 165, 246));
                
                // 更新卡片内的文字
                var cardTexts = FindVisualChildren<System.Windows.Controls.TextBlock>(card);
                foreach (var txt in cardTexts)
                {
                    if (txt.FontWeight == System.Windows.FontWeights.SemiBold)
                    {
                        txt.Foreground = new SolidColorBrush(Color.FromRgb(33, 33, 33));
                    }
                    else
                    {
                        txt.Foreground = new SolidColorBrush(Color.FromRgb(100, 100, 100));
                    }
                }
            }
        }
        
        /// <summary>
        /// 更新激活面板颜色（明亮模式）
        /// </summary>
        private void UpdateActivationPanelColors()
        {
            // "激活程序" 标题
            var activationTitle = FindVisualChildren<System.Windows.Controls.TextBlock>(ActivationPanel)
                .FirstOrDefault(tb => tb.FontSize == 24);
            if (activationTitle != null)
            {
                activationTitle.Foreground = new SolidColorBrush(Color.FromRgb(33, 33, 33));
            }
            
            // 副标题
            var subtitle = FindVisualChildren<System.Windows.Controls.TextBlock>(ActivationPanel)
                .FirstOrDefault(tb => tb.Text == "请输入您的 API Key");
            if (subtitle != null)
            {
                subtitle.Foreground = new SolidColorBrush(Color.FromRgb(90, 140, 200));
            }
            
            // 输入框边框
            var inputBorder = FindVisualChildren<System.Windows.Controls.Border>(ActivationPanel)
                .FirstOrDefault(b => b.Padding.Left == 16 && b.Padding.Top == 12);
            if (inputBorder != null)
            {
                inputBorder.Background = new SolidColorBrush(Color.FromArgb(20, 66, 165, 245));
                inputBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(50, 66, 165, 246));
            }
            
            // 输入框文字
            if (TxtApiKey != null)
            {
                TxtApiKey.Foreground = new SolidColorBrush(Color.FromRgb(33, 33, 33));
                TxtApiKey.CaretBrush = new SolidColorBrush(Color.FromRgb(66, 165, 245));
            }
            
            // CheckBox 文字
            if (ChkAutoLogin != null)
            {
                ChkAutoLogin.Foreground = new SolidColorBrush(Color.FromRgb(50, 50, 50));
            }
            
            // 帮助文字
            var helpText = FindVisualChildren<System.Windows.Controls.TextBlock>(ActivationPanel)
                .FirstOrDefault(tb => tb.Text != null && tb.Text.Contains("微信"));
            if (helpText != null)
            {
                helpText.Foreground = new SolidColorBrush(Color.FromRgb(100, 150, 200));
            }
        }
        
        /// <summary>
        /// 递归查找所有指定类型的子元素
        /// </summary>
        private IEnumerable<T> FindVisualChildren<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null) yield break;
            
            int childCount = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < childCount; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T typedChild)
                {
                    yield return typedChild;
                }
                
                foreach (var grandChild in FindVisualChildren<T>(child))
                {
                    yield return grandChild;
                }
            }
        }
    }
}
