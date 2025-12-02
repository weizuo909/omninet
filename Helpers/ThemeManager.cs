using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace OMNINET.Helpers
{
    /// <summary>
    /// 主题类型
    /// </summary>
    public enum ThemeMode
    {
        Light,
        Dark,
        Auto
    }

    /// <summary>
    /// 主题管理器 - 支持明亮/暗夜模式切换
    /// </summary>
    public class ThemeManager
    {
        private const string RegistryKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        private const string RegistryValueName = "AppsUseLightTheme";
        
        // 系统主题变化事件
        public static event Action SystemThemeChanged;
        private static bool _isMonitoring = false;
        
        // Windows API - 检测暗黑模式
        [DllImport("uxtheme.dll", EntryPoint = "#132", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool ShouldAppsUseDarkMode();

        /// <summary>
        /// 检测系统是否使用暗色主题
        /// </summary>
        public static bool IsSystemDarkMode()
        {
            try
            {
                // 优先使用 Windows API（Windows 10 1809+）
                try
                {
                    return ShouldAppsUseDarkMode();
                }
                catch
                {
                    // 如果API调用失败，回退到注册表方式
                }
                
                // 回退方案：读取注册表
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RegistryKeyPath))
                {
                    object value = key?.GetValue(RegistryValueName);
                    if (value is int intValue)
                    {
                        return intValue == 0; // 0 = Dark, 1 = Light
                    }
                }
            }
            catch
            {
                // 如果读取失败，默认为浅色模式
            }
            return false;
        }

        /// <summary>
        /// 应用主题到所有窗口
        /// </summary>
        public static void ApplyTheme(Window triggerWindow, ThemeMode mode)
        {
            bool isDark = mode == ThemeMode.Dark || (mode == ThemeMode.Auto && IsSystemDarkMode());
            
            var resources = Application.Current.Resources;

            if (isDark)
            {
                // 🌙 暗夜模式 - 专业深色配色（增强对比度）
                resources["WindowBackgroundBrush"] = new SolidColorBrush(Color.FromRgb(18, 18, 18));        // 主背景：极深灰
                resources["SidebarBackgroundBrush"] = new SolidColorBrush(Color.FromRgb(30, 30, 30));       // 侧边栏：深灰
                resources["ContentBackgroundBrush"] = new SolidColorBrush(Color.FromRgb(24, 24, 24));       // 内容区：深灰
                resources["BorderBrush"] = new SolidColorBrush(Color.FromRgb(70, 70, 70));                  // 边框：中灰（增强）
                resources["ComboBoxBorderBrush"] = new SolidColorBrush(Color.FromRgb(100, 100, 100));       // 下拉框边框：灰色
                resources["TextBrush"] = new SolidColorBrush(Color.FromRgb(255, 255, 255));                 // 主文本：纯白（增强）
                resources["TextSecondaryBrush"] = new SolidColorBrush(Color.FromRgb(200, 200, 200));        // 次要文本：浅灰（增强）
                resources["UserMessageBrush"] = new SolidColorBrush(Color.FromRgb(25, 118, 210));           // 用户消息：深蓝色背景
                resources["AssistantMessageBrush"] = new SolidColorBrush(Color.FromRgb(50, 50, 50));        // AI消息：中深灰（增强）
                resources["InputBackgroundBrush"] = new SolidColorBrush(Color.FromRgb(40, 40, 40));         // 输入框：中深灰（增强）
                resources["ListItemHoverBrush"] = new SolidColorBrush(Color.FromRgb(50, 50, 50));           // 悬停：中深灰
                resources["ListItemSelectedBrush"] = new SolidColorBrush(Color.FromRgb(25, 118, 210));      // 选中：蓝色
                resources["MessageTextBrush"] = new SolidColorBrush(Color.FromRgb(255, 255, 255));          // 消息文本：纯白
                resources["AccentTextBrush"] = new SolidColorBrush(Color.FromRgb(255, 193, 7));             // 强调文本：金黄色
                resources["AccentBrush"] = new SolidColorBrush(Color.FromRgb(138, 180, 248));                  // 强调色：亮蓝
                
                // 滚动条颜色 - 暗夜模式
                resources["ScrollBarBackgroundBrush"] = new SolidColorBrush(Color.FromRgb(30, 30, 30));     // 滚动条背景：深灰
                resources["ScrollBarThumbBrush"] = new SolidColorBrush(Color.FromRgb(80, 80, 80));          // 滚动条滑块：中灰
                resources["ScrollBarThumbHoverBrush"] = new SolidColorBrush(Color.FromRgb(100, 100, 100));  // 滚动条滑块悬停：浅灰
                
                // 按钮颜色 - 暗夜模式
                resources["PrimaryButtonBackgroundBrush"] = new LinearGradientBrush(
                    Color.FromRgb(102, 126, 234),  // #667eea
                    Color.FromRgb(118, 75, 162),   // #764ba2
                    new Point(0, 0), new Point(1, 1));
                resources["SecondaryButtonBackgroundBrush"] = new SolidColorBrush(Color.FromArgb(48, 255, 255, 255));  // 半透明白
                resources["SecondaryButtonBorderBrush"] = new SolidColorBrush(Color.FromArgb(64, 255, 255, 255));
                resources["HoverBackgroundBrush"] = new SolidColorBrush(Color.FromRgb(60, 60, 60));
                
                // ⭐ 下拉框背景 - 半透明深色
                resources["DropdownBackgroundBrush"] = new SolidColorBrush(Color.FromArgb(240, 35, 35, 40));
                
                // 图标按钮颜色 - 暗夜模式（深色调）
                resources["NewConversationIconBrush"] = new SolidColorBrush(Color.FromRgb(129, 140, 248));     // 深紫蓝 #818CF8
                resources["NewConversationBackgroundBrush"] = new SolidColorBrush(Color.FromArgb(40, 129, 140, 248));
                resources["ExportIconBrush"] = new SolidColorBrush(Color.FromRgb(96, 165, 250));               // 深蓝 #60A5FA
                resources["ExportBackgroundBrush"] = new SolidColorBrush(Color.FromArgb(35, 96, 165, 250));
                resources["SettingsIconBrush"] = new SolidColorBrush(Color.FromRgb(156, 163, 175));            // 深灰 #9CA3AF
                resources["SettingsBackgroundBrush"] = new SolidColorBrush(Color.FromArgb(35, 156, 163, 175));
                
                // ⭐ 默认分组特殊背景 - 暗夜模式（淡紫色调，表示固定项）
                resources["DefaultGroupBackgroundBrush"] = new SolidColorBrush(Color.FromArgb(25, 139, 92, 246));     // 淡紫色 #8B5CF6
                resources["DefaultGroupBorderBrush"] = new SolidColorBrush(Color.FromArgb(40, 139, 92, 246));         // 淡紫色边框
            }
            else
            {
                // ☀️ 明亮模式 - 专业浅色配色
                resources["WindowBackgroundBrush"] = new SolidColorBrush(Color.FromRgb(250, 250, 250));     // 主背景：极浅灰
                resources["SidebarBackgroundBrush"] = new SolidColorBrush(Color.FromRgb(255, 255, 255));    // 侧边栏：纯白
                resources["ContentBackgroundBrush"] = new SolidColorBrush(Color.FromRgb(255, 255, 255));    // 内容区：纯白
                resources["BorderBrush"] = new SolidColorBrush(Color.FromRgb(220, 220, 220));               // 边框：浅灰
                resources["ComboBoxBorderBrush"] = new SolidColorBrush(Color.FromRgb(180, 180, 180));       // 下拉框边框：深灰（更明显）
                resources["TextBrush"] = new SolidColorBrush(Color.FromRgb(33, 33, 33));                    // 主文本：深黑
                resources["TextSecondaryBrush"] = new SolidColorBrush(Color.FromRgb(117, 117, 117));        // 次要文本：中灰
                resources["UserMessageBrush"] = new SolidColorBrush(Color.FromRgb(227, 242, 253));          // 用户消息：浅蓝
                resources["AssistantMessageBrush"] = new SolidColorBrush(Color.FromRgb(245, 245, 245));     // AI消息：浅灰
                resources["InputBackgroundBrush"] = new SolidColorBrush(Color.FromRgb(255, 255, 255));      // 输入框：纯白
                resources["ListItemHoverBrush"] = new SolidColorBrush(Color.FromRgb(245, 245, 245));        // 悬停：浅灰
                resources["ListItemSelectedBrush"] = new SolidColorBrush(Color.FromRgb(227, 242, 253));     // 选中：浅蓝
                resources["MessageTextBrush"] = new SolidColorBrush(Color.FromRgb(51, 51, 51));             // 消息文本：深灰黑
                resources["AccentTextBrush"] = new SolidColorBrush(Color.FromRgb(102, 102, 102));           // 强调文本：中灰
                resources["AccentBrush"] = new SolidColorBrush(Color.FromRgb(26, 115, 232));                   // 强调色：蓝色
                
                // 滚动条颜色 - 明亮模式
                resources["ScrollBarBackgroundBrush"] = new SolidColorBrush(Color.FromRgb(250, 250, 250));  // 滚动条背景：极浅灰
                resources["ScrollBarThumbBrush"] = new SolidColorBrush(Color.FromRgb(200, 200, 200));       // 滚动条滑块：浅灰
                resources["ScrollBarThumbHoverBrush"] = new SolidColorBrush(Color.FromRgb(170, 170, 170));  // 滚动条滑块悬停：中灰
                
                // 按钮颜色 - 明亮模式
                resources["PrimaryButtonBackgroundBrush"] = new LinearGradientBrush(
                    Color.FromRgb(102, 126, 234),  // #667eea
                    Color.FromRgb(118, 75, 162),   // #764ba2
                    new Point(0, 0), new Point(1, 1));
                resources["SecondaryButtonBackgroundBrush"] = new SolidColorBrush(Color.FromArgb(80, 0, 0, 0));      // 半透明黑（更明显）
                resources["SecondaryButtonBorderBrush"] = new SolidColorBrush(Color.FromArgb(120, 0, 0, 0));         // 深灰边框
                resources["HoverBackgroundBrush"] = new SolidColorBrush(Color.FromRgb(240, 240, 240));
                
                // ⭐ 下拉框背景 - 半透明亮色
                resources["DropdownBackgroundBrush"] = new SolidColorBrush(Color.FromArgb(245, 255, 255, 255));
                
                // 图标按钮颜色 - 明亮模式（柔和亮色调）
                resources["NewConversationIconBrush"] = new SolidColorBrush(Color.FromRgb(99, 102, 241));           // 亮紫蓝 #6366F1
                resources["NewConversationBackgroundBrush"] = new SolidColorBrush(Color.FromArgb(50, 99, 102, 241));
                resources["ExportIconBrush"] = new SolidColorBrush(Color.FromRgb(59, 130, 246));                    // 亮蓝 #3B82F6
                resources["ExportBackgroundBrush"] = new SolidColorBrush(Color.FromArgb(45, 59, 130, 246));
                resources["SettingsIconBrush"] = new SolidColorBrush(Color.FromRgb(107, 114, 128));                 // 中灰 #6B7280
                resources["SettingsBackgroundBrush"] = new SolidColorBrush(Color.FromArgb(45, 107, 114, 128));
                
                // ⭐ 默认分组特殊背景 - 明亮模式（淡蓝紫色调，表示固定项）
                resources["DefaultGroupBackgroundBrush"] = new SolidColorBrush(Color.FromArgb(20, 99, 102, 241));     // 淡紫蓝 #6366F1
                resources["DefaultGroupBorderBrush"] = new SolidColorBrush(Color.FromArgb(35, 99, 102, 241));         // 淡紫蓝边框
            }

            // 强制刷新所有打开的窗口
            Application.Current.Dispatcher.Invoke(() =>
            {
                foreach (Window win in Application.Current.Windows)
                {
                    // 更新窗口背景（对于透明窗口无效，但保留兼容性）
                    win.Background = resources["WindowBackgroundBrush"] as SolidColorBrush;
                    
                    // ⭐⭐⭐ 强制刷新窗口资源，确保 DynamicResource 绑定更新
                    // 通过重新合并资源字典来触发资源更新
                    var mergedDicts = win.Resources.MergedDictionaries;
                    if (mergedDicts.Count > 0)
                    {
                        var tempDict = mergedDicts[0];
                        mergedDicts.RemoveAt(0);
                        mergedDicts.Insert(0, tempDict);
                    }
                    
                    // ⭐⭐⭐ 对于设置窗口，需要特别处理透明窗口内部的 Border 背景
                    if (win.AllowsTransparency)
                    {
                        // 透明窗口的实际背景在内部Border，需要遍历找到并更新
                        var mainBorder = FindVisualChild<System.Windows.Controls.Border>(win);
                        if (mainBorder != null)
                        {
                            // 重新设置动态资源绑定以强制刷新
                            mainBorder.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, "WindowBackgroundBrush");
                        }
                    }
                    
                    // 强制刷新整个窗口的可视树
                    win.InvalidateVisual();
                    win.UpdateLayout();
                    
                    // 刷新所有子元素
                    RefreshVisualTree(win);
                }
            });
        }
        
        /// <summary>
        /// 查找可视树中第一个指定类型的子元素
        /// </summary>
        private static T FindVisualChild<T>(System.Windows.DependencyObject parent) where T : System.Windows.DependencyObject
        {
            if (parent == null) return null;
            
            int childCount = System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < childCount; i++)
            {
                var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
                
                if (child is T typedChild)
                {
                    return typedChild;
                }
                
                var result = FindVisualChild<T>(child);
                if (result != null)
                {
                    return result;
                }
            }
            
            return null;
        }

        /// <summary>
        /// 递归刷新可视树中的所有元素
        /// </summary>
        private static void RefreshVisualTree(System.Windows.DependencyObject parent)
        {
            if (parent == null) return;

            int childCount = System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < childCount; i++)
            {
                var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
                
                // ⭐ 特别处理 Border 元素，强制刷新背景
                if (child is System.Windows.Controls.Border border)
                {
                    // 获取当前资源中的背景色并重新设置，确保刷新
                    var resources = Application.Current.Resources;
                    
                    // 检查 Border 是否使用了动态资源绑定的背景
                    var bgExpr = System.Windows.Data.BindingOperations.GetBindingExpression(border, System.Windows.Controls.Border.BackgroundProperty);
                    if (bgExpr == null)
                    {
                        // 尝试获取动态资源扩展
                        var localValue = border.ReadLocalValue(System.Windows.Controls.Border.BackgroundProperty);
                        // 强制触发重新评估
                        border.InvalidateProperty(System.Windows.Controls.Border.BackgroundProperty);
                    }
                }
                
                // 如果是 UIElement，强制刷新
                if (child is System.Windows.UIElement uiElement)
                {
                    uiElement.InvalidateVisual();
                    uiElement.UpdateLayout();
                }
                
                // 递归处理子元素
                RefreshVisualTree(child);
            }
        }

        /// <summary>
        /// 获取当前主题图标
        /// </summary>
        public static string GetThemeIcon(ThemeMode mode)
        {
            bool isDark = mode == ThemeMode.Dark || (mode == ThemeMode.Auto && IsSystemDarkMode());
            return isDark ? "🌙" : "☀️";
        }

        /// <summary>
        /// 获取当前主题名称
        /// </summary>
        public static string GetThemeName(ThemeMode mode)
        {
            switch (mode)
            {
                case ThemeMode.Light:
                    return "明亮模式";
                case ThemeMode.Dark:
                    return "暗夜模式";
                case ThemeMode.Auto:
                    bool isDark = IsSystemDarkMode();
                    return $"跟随系统 ({(isDark ? "暗夜" : "明亮")})";
                default:
                    return "未知";
            }
        }

        /// <summary>
        /// 开始监听系统主题变化
        /// </summary>
        public static void StartMonitoringSystemTheme()
        {
            if (_isMonitoring) return;
            
            _isMonitoring = true;
            
            // 使用 SystemEvents.UserPreferenceChanged 监听系统主题变化
            // 这是最可靠的方法，能够检测到Windows 10/11的主题切换
            SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        }

        /// <summary>
        /// 停止监听系统主题变化
        /// </summary>
        public static void StopMonitoringSystemTheme()
        {
            if (!_isMonitoring) return;
            
            _isMonitoring = false;
            SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        }

        /// <summary>
        /// 系统用户偏好变化事件处理（包括主题变化）
        /// </summary>
        private static void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            // 当系统主题相关的用户偏好变化时，触发主题变化事件
            // UserPreferenceCategory.General 包含了主题、颜色等设置
            if (e.Category == UserPreferenceCategory.General || 
                e.Category == UserPreferenceCategory.Color ||
                e.Category == UserPreferenceCategory.VisualStyle)
            {
                // 延迟一点触发，确保注册表已经更新
                System.Threading.Tasks.Task.Delay(100).ContinueWith(_ =>
                {
                    SystemThemeChanged?.Invoke();
                });
            }
        }
    }
}

