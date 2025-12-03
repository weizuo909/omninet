using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace OMNINET.Views
{
    /// <summary>
    /// 内嵌网页浏览器窗口
    /// </summary>
    public partial class WebBrowserWindow : Window
    {
        private string _currentUrl = "";
        private bool _isInitialized = false;
        private Storyboard _loadingAnimation;
        
        public WebBrowserWindow()
        {
            InitializeComponent();
            InitializeWebView();
            SetupLoadingAnimation();
            
            // 快捷键支持
            this.KeyDown += WebBrowserWindow_KeyDown;
        }
        
        public WebBrowserWindow(string url) : this()
        {
            _currentUrl = url;
        }
        
        private void SetupLoadingAnimation()
        {
            // 创建旋转动画
            _loadingAnimation = new Storyboard();
            var animation = new DoubleAnimation
            {
                From = 0,
                To = 360,
                Duration = TimeSpan.FromSeconds(1),
                RepeatBehavior = RepeatBehavior.Forever
            };
            Storyboard.SetTarget(animation, LoadingSpinner);
            Storyboard.SetTargetProperty(animation, new PropertyPath("(UIElement.RenderTransform).(RotateTransform.Angle)"));
            _loadingAnimation.Children.Add(animation);
        }
        
        private async void InitializeWebView()
        {
            try
            {
                // 初始化 WebView2
                await WebBrowser.EnsureCoreWebView2Async();
                
                // 设置 WebView2 事件
                WebBrowser.CoreWebView2.NavigationStarting += CoreWebView2_NavigationStarting;
                WebBrowser.CoreWebView2.NavigationCompleted += CoreWebView2_NavigationCompleted;
                WebBrowser.CoreWebView2.SourceChanged += CoreWebView2_SourceChanged;
                WebBrowser.CoreWebView2.NewWindowRequested += CoreWebView2_NewWindowRequested;
                WebBrowser.CoreWebView2.DocumentTitleChanged += CoreWebView2_DocumentTitleChanged;
                
                // 启用开发者工具（可选）
                WebBrowser.CoreWebView2.Settings.AreDevToolsEnabled = true;
                WebBrowser.CoreWebView2.Settings.IsStatusBarEnabled = true;
                WebBrowser.CoreWebView2.Settings.IsZoomControlEnabled = true;
                
                _isInitialized = true;
                
                // 如果有初始URL，导航到该URL
                if (!string.IsNullOrEmpty(_currentUrl))
                {
                    NavigateTo(_currentUrl);
                }
                
                Debug.WriteLine("✅ 内嵌浏览器 WebView2 初始化成功");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"❌ 内嵌浏览器 WebView2 初始化失败: {ex.Message}");
                MessageBox.Show($"浏览器初始化失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        
        /// <summary>
        /// 导航到指定URL
        /// </summary>
        public void NavigateTo(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return;
            
            // 自动补全URL协议
            if (!url.StartsWith("http://") && !url.StartsWith("https://") && !url.StartsWith("file://"))
            {
                // 如果是www开头，添加https
                if (url.StartsWith("www."))
                {
                    url = "https://" + url;
                }
                // 检查是否是域名格式（包含常见顶级域名）
                else if (IsDomainLike(url))
                {
                    url = "https://" + url;
                }
                // 否则作为搜索关键词
                else
                {
                    url = "https://www.bing.com/search?q=" + Uri.EscapeDataString(url);
                }
            }
            
            _currentUrl = url;
            AddressBar.Text = url;
            
            if (_isInitialized && WebBrowser.CoreWebView2 != null)
            {
                try
                {
                    WebBrowser.CoreWebView2.Navigate(url);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"❌ 导航失败: {ex.Message}");
                    StatusText.Text = $"导航失败: {ex.Message}";
                }
            }
        }
        
        /// <summary>
        /// 检查字符串是否像域名
        /// </summary>
        private bool IsDomainLike(string input)
        {
            if (string.IsNullOrEmpty(input) || input.Contains(" ")) return false;
            
            // 常见顶级域名
            string[] tlds = { ".com", ".cn", ".net", ".org", ".edu", ".gov", ".io", ".co", 
                              ".me", ".tv", ".cc", ".info", ".biz", ".xyz", ".top", ".vip", 
                              ".club", ".shop", ".app", ".dev", ".tech", ".online", ".site",
                              ".store", ".blog", ".news", ".live", ".pro", ".world", ".cloud",
                              ".ai", ".com.cn", ".net.cn", ".org.cn", ".gov.cn", ".edu.cn" };
            
            string lowerInput = input.ToLower();
            foreach (var tld in tlds)
            {
                if (lowerInput.EndsWith(tld) || lowerInput.Contains(tld + "/") || lowerInput.Contains(tld + "?"))
                {
                    return true;
                }
            }
            
            return false;
        }
        
        #region WebView2 事件处理
        
        private void CoreWebView2_NavigationStarting(object sender, CoreWebView2NavigationStartingEventArgs e)
        {
            // 显示加载指示器
            LoadingOverlay.Visibility = Visibility.Visible;
            _loadingAnimation.Begin();
            LoadingText.Text = "正在加载...";
            StatusText.Text = "正在连接...";
            
            // 更新地址栏
            AddressBar.Text = e.Uri;
        }
        
        private void CoreWebView2_NavigationCompleted(object sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            // 隐藏加载指示器
            _loadingAnimation.Stop();
            LoadingOverlay.Visibility = Visibility.Collapsed;
            
            // 更新导航按钮状态
            UpdateNavigationButtons();
            
            // 更新状态栏
            if (e.IsSuccess)
            {
                StatusText.Text = "加载完成";
                
                // 检查是否为安全连接
                var uri = new Uri(WebBrowser.Source.ToString());
                if (uri.Scheme == "https")
                {
                    SecureText.Text = "🔒 安全连接";
                    SecureIcon.Visibility = Visibility.Visible;
                }
                else
                {
                    SecureText.Text = "";
                    SecureIcon.Visibility = Visibility.Collapsed;
                }
            }
            else
            {
                StatusText.Text = $"加载失败: {e.WebErrorStatus}";
                SecureText.Text = "";
            }
        }
        
        private void CoreWebView2_SourceChanged(object sender, CoreWebView2SourceChangedEventArgs e)
        {
            _currentUrl = WebBrowser.Source?.ToString() ?? "";
            AddressBar.Text = _currentUrl;
            UpdateNavigationButtons();
        }
        
        private void CoreWebView2_NewWindowRequested(object sender, CoreWebView2NewWindowRequestedEventArgs e)
        {
            // 在当前窗口打开新链接，而不是打开新窗口
            e.Handled = true;
            NavigateTo(e.Uri);
        }
        
        private void CoreWebView2_DocumentTitleChanged(object sender, object e)
        {
            // 更新窗口标题
            var title = WebBrowser.CoreWebView2?.DocumentTitle;
            if (!string.IsNullOrEmpty(title))
            {
                this.Title = $"{title} - 网页浏览";
            }
            else
            {
                this.Title = "网页浏览";
            }
        }
        
        #endregion
        
        #region 导航按钮
        
        private void UpdateNavigationButtons()
        {
            if (WebBrowser.CoreWebView2 != null)
            {
                BackButton.IsEnabled = WebBrowser.CoreWebView2.CanGoBack;
                ForwardButton.IsEnabled = WebBrowser.CoreWebView2.CanGoForward;
            }
        }
        
        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            if (WebBrowser.CoreWebView2?.CanGoBack == true)
            {
                WebBrowser.CoreWebView2.GoBack();
            }
        }
        
        private void ForwardButton_Click(object sender, RoutedEventArgs e)
        {
            if (WebBrowser.CoreWebView2?.CanGoForward == true)
            {
                WebBrowser.CoreWebView2.GoForward();
            }
        }
        
        private void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            WebBrowser.CoreWebView2?.Reload();
        }
        
        private void HomeButton_Click(object sender, RoutedEventArgs e)
        {
            NavigateTo("https://www.bing.com");
        }
        
        private void OpenInExternalBrowser_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(_currentUrl))
            {
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = _currentUrl,
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"❌ 打开外部浏览器失败: {ex.Message}");
                }
            }
        }
        
        #endregion
        
        #region 地址栏
        
        private void AddressBar_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                NavigateTo(AddressBar.Text);
                e.Handled = true;
            }
        }
        
        private void AddressBar_GotFocus(object sender, RoutedEventArgs e)
        {
            // 选中全部文本，方便输入新地址
            AddressBar.SelectAll();
        }
        
        #endregion
        
        #region 窗口控制
        
        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                // 双击最大化/还原
                ToggleMaximize();
            }
            else
            {
                // 拖动窗口
                this.DragMove();
            }
        }
        
        private void MinimizeButton_Click(object sender, RoutedEventArgs e)
        {
            this.WindowState = WindowState.Minimized;
        }
        
        private void MaximizeButton_Click(object sender, RoutedEventArgs e)
        {
            ToggleMaximize();
        }
        
        private void ToggleMaximize()
        {
            if (this.WindowState == WindowState.Maximized)
            {
                this.WindowState = WindowState.Normal;
                MaximizeIcon.Data = Geometry.Parse("M4,4 H20 V20 H4 Z");
            }
            else
            {
                this.WindowState = WindowState.Maximized;
                MaximizeIcon.Data = Geometry.Parse("M4,8 H16 V20 H4 Z M8,8 V4 H20 V16 H16");
            }
        }
        
        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
        
        #endregion
        
        #region 快捷键
        
        private void WebBrowserWindow_KeyDown(object sender, KeyEventArgs e)
        {
            // F5 刷新
            if (e.Key == Key.F5)
            {
                RefreshButton_Click(null, null);
                e.Handled = true;
            }
            // Alt+← 后退
            else if (e.Key == Key.Left && Keyboard.Modifiers == ModifierKeys.Alt)
            {
                BackButton_Click(null, null);
                e.Handled = true;
            }
            // Alt+→ 前进
            else if (e.Key == Key.Right && Keyboard.Modifiers == ModifierKeys.Alt)
            {
                ForwardButton_Click(null, null);
                e.Handled = true;
            }
            // Ctrl+L 聚焦地址栏
            else if (e.Key == Key.L && Keyboard.Modifiers == ModifierKeys.Control)
            {
                AddressBar.Focus();
                AddressBar.SelectAll();
                e.Handled = true;
            }
            // Escape 关闭窗口
            else if (e.Key == Key.Escape)
            {
                this.Close();
                e.Handled = true;
            }
        }
        
        #endregion
        
        protected override void OnClosed(EventArgs e)
        {
            // 清理资源
            WebBrowser?.Dispose();
            base.OnClosed(e);
        }
    }
}

