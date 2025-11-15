using System;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using AiCallPlatform.Models;
using AiCallPlatform.Services;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AiCallPlatform.Views
{
    /// <summary>
    /// 启动欢迎界面（带API密钥激活验证）
    /// </summary>
    public partial class WelcomeScreen : Window
    {
        private DispatcherTimer _timer;
        private DispatcherTimer _progressTimer;
        private double _progress = 0;
        private AppData _appData;
        private DataService _dataService;
        private bool _isActivated = false;

        public WelcomeScreen()
        {
            InitializeComponent();
            
            // ⭐ 应用屏幕自适应大小（占屏幕70%）
            Helpers.ScreenHelper.ApplyScreenPercentSize(this, 0.7, 0.7);
            
            // ⭐ 加载应用数据，检查激活状态
            _dataService = new DataService();
            _appData = _dataService.LoadData();
            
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
                }
            }
            System.Diagnostics.Debug.WriteLine("==============================");
            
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
            _timer?.Stop();
            _progressTimer?.Stop();
            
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
                
                MainBorder.BeginAnimation(OpacityProperty, fadeOut);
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
                    MainBorder.Opacity = 1;
                }
                
                // ⭐ 延迟一下再验证，让动画先播放
                await System.Threading.Tasks.Task.Delay(800);
                
                // ⭐ 使用已保存的密钥进行验证
                bool isValid = await ValidateApiKey(_appData.TraySettings.ActivationApiKey);
                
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
                    // ⭐ 验证失败：清除保存的密钥，显示激活面板
                    System.Diagnostics.Debug.WriteLine("✗ 密钥验证失败，清除自动登录设置");
                    LoadingPanel.Visibility = Visibility.Collapsed;
                    ActivationPanel.Visibility = Visibility.Visible;
                    
                    // 预填充原密钥
                    TxtApiKey.Text = _appData.TraySettings.ActivationApiKey;
                    TxtActivationStatus.Text = "⚠️ 密钥验证失败，请重新输入有效的API Key";
                    TxtActivationStatus.Foreground = new SolidColorBrush(Color.FromRgb(255, 171, 0));
                    
                    // 清除自动登录设置
                    _isActivated = false;
                    _appData.TraySettings.IsActivated = false;
                    _appData.TraySettings.ActivationApiKey = "";
                    _dataService.SaveData(_appData);
                    
                    // 默认不勾选自动登录（因为之前的密钥验证失败了）
                    ChkAutoLogin.IsChecked = false;
                    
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
                    MainBorder.Opacity = 1;
                }
                
                // 聚焦到输入框
                _ = Dispatcher.BeginInvoke(new Action(() =>
                {
                    TxtApiKey.Focus();
                }), DispatcherPriority.Loaded);
            }
        }

        /// <summary>
        /// ⭐ 正常启动流程（已激活）
        /// </summary>
        private void StartNormalBoot()
        {
            // 只启动进度条动画，不重复播放淡入动画
            // （淡入动画已在 WelcomeScreen_Loaded 中播放过了）
            StartProgressAnimation();

            // 3秒后自动关闭
            _timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(3)
            };
            _timer.Tick += (s, args) =>
            {
                System.Diagnostics.Debug.WriteLine("✓ 定时器触发，准备关闭欢迎界面");
                _timer.Stop();
                _progressTimer?.Stop();
                
                try
                {
                    System.Diagnostics.Debug.WriteLine("✓ 开始淡出动画");
                    // 淡出动画
                    var fadeOut = new DoubleAnimation
                    {
                        From = 1,
                        To = 0,
                        Duration = TimeSpan.FromSeconds(0.5)
                    };
                    fadeOut.Completed += (ss, ee) =>
                    {
                        System.Diagnostics.Debug.WriteLine("✓ 淡出动画完成，准备关闭窗口");
                        try
                        {
                            DialogResult = true;
                            System.Diagnostics.Debug.WriteLine("✓ DialogResult已设置为true");
                        }
                        catch
                        {
                            Close();
                        }
                    };
                    MainBorder.BeginAnimation(OpacityProperty, fadeOut);
                    System.Diagnostics.Debug.WriteLine("✓ 淡出动画已启动");
                }
                catch (Exception ex)
                {
                    // 如果动画失败，直接关闭
                    System.Diagnostics.Debug.WriteLine($"✗ 淡出动画失败: {ex.Message}");
                    try
                    {
                        DialogResult = true;
                    }
                    catch
                    {
                        Close();
                    }
                }
            };
            _timer.Start();
            System.Diagnostics.Debug.WriteLine("✓ 定时器已启动，将在3秒后触发");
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

            try
            {
                // ⭐ 调用API进行实际验证
                bool isValid = await ValidateApiKey(apiKey);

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
                    // 验证失败
                    System.Diagnostics.Debug.WriteLine("✗ API Key验证失败");
                    TxtActivationStatus.Text = "❌ 验证失败！请检查API Key是否正确，或购买有效的API Key后重试。";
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
                System.Diagnostics.Debug.WriteLine($"✗ 验证过程出错: {ex.Message}");
                TxtActivationStatus.Text = $"❌ 验证失败：{ex.Message}";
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

        private void StartProgressAnimation()
        {
            _progressTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(30)
            };
            
            _progressTimer.Tick += (s, e) =>
            {
                _progress += 1;
                
                if (_progress <= 100)
                {
                    // 更新进度条宽度
                    var animation = new DoubleAnimation
                    {
                        To = _progress * 3, // 300 * progress / 100
                        Duration = TimeSpan.FromMilliseconds(30)
                    };
                    ProgressBar.BeginAnimation(WidthProperty, animation);
                    
                    // 更新加载文字
                    if (_progress < 30)
                    {
                        LoadingText.Text = "正在初始化...";
                    }
                    else if (_progress < 60)
                    {
                        LoadingText.Text = "正在加载配置...";
                    }
                    else if (_progress < 90)
                    {
                        LoadingText.Text = "正在准备界面...";
                    }
                    else
                    {
                        LoadingText.Text = "启动完成！";
                    }
                }
                else
                {
                    _progressTimer.Stop();
                }
            };
            
            _progressTimer.Start();
        }

        protected override void OnClosed(EventArgs e)
        {
            _timer?.Stop();
            _progressTimer?.Stop();
            base.OnClosed(e);
        }
    }
}
