using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AiCallPlatform.Models;

namespace AiCallPlatform.Helpers
{
    /// <summary>
    /// 主题应用器 - 负责应用主题设置到窗口
    /// </summary>
    public static class ThemeApplier
    {
        /// <summary>
        /// 应用所有主题设置到主窗口
        /// </summary>
        public static void ApplyThemeSettings(Window mainWindow, ThemeSettings settings)
        {
            if (mainWindow == null || settings == null) return;

            try
            {
                System.Diagnostics.Debug.WriteLine("🎨 开始应用主题设置...");
                
                // 1. 应用字体设置到全局和窗口
                ApplyFontSettings(mainWindow, settings);

                // 2. 应用背景设置
                ApplyBackgroundSettings(mainWindow, settings);

                // 3. 应用透明度
                ApplyOpacitySettings(mainWindow, settings);
                
                // 4. 强制刷新界面
                ForceRefreshUI(mainWindow);

                System.Diagnostics.Debug.WriteLine("✅ 主题设置已全部应用");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 应用主题设置失败: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 应用字体设置（全局 + 窗口）
        /// </summary>
        private static void ApplyFontSettings(Window window, ThemeSettings settings)
        {
            try
            {
                if (string.IsNullOrEmpty(settings.FontFamily) || settings.FontSize <= 0)
                {
                    System.Diagnostics.Debug.WriteLine("⚠️ 字体设置为空，跳过");
                    return;
                }

                var fontFamily = new FontFamily(settings.FontFamily);
                var fontSize = settings.FontSize;

                // ⭐⭐ 应用到应用程序全局资源（这样所有控件都会继承）
                Application.Current.Resources["GlobalFontFamily"] = fontFamily;
                Application.Current.Resources["GlobalFontSize"] = fontSize;
                
                // ⭐⭐ 应用到主窗口
                window.FontFamily = fontFamily;
                window.FontSize = fontSize;
                
                // ⭐⭐ 应用到所有打开的窗口
                foreach (Window win in Application.Current.Windows)
                {
                    win.FontFamily = fontFamily;
                    win.FontSize = fontSize;
                }

                System.Diagnostics.Debug.WriteLine($"✅ 全局字体已应用: {settings.FontFamily}, {settings.FontSize}px");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 应用字体失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 应用背景设置
        /// </summary>
        private static void ApplyBackgroundSettings(Window window, ThemeSettings settings)
        {
            try
            {
                Brush backgroundBrush = null;
                
                switch (settings.BackgroundType)
                {
                    case 0: // 纯色
                        System.Diagnostics.Debug.WriteLine($"🎨 应用纯色背景: {settings.SolidColorBackground}");
                        if (!string.IsNullOrEmpty(settings.SolidColorBackground))
                        {
                            try
                            {
                                var color = (Color)ColorConverter.ConvertFromString(settings.SolidColorBackground);
                                backgroundBrush = new SolidColorBrush(color);
                                System.Diagnostics.Debug.WriteLine($"✅ 纯色背景创建成功: {color}");
                            }
                            catch (Exception ex)
                            {
                                System.Diagnostics.Debug.WriteLine($"❌ 纯色转换失败: {ex.Message}");
                            }
                        }
                        break;

                    case 1: // 渐变
                        System.Diagnostics.Debug.WriteLine($"🎨 应用渐变背景: {settings.GradientStartColor} -> {settings.GradientEndColor}");
                        if (!string.IsNullOrEmpty(settings.GradientStartColor) && 
                            !string.IsNullOrEmpty(settings.GradientEndColor))
                        {
                            try
                            {
                                var startColor = (Color)ColorConverter.ConvertFromString(settings.GradientStartColor);
                                var endColor = (Color)ColorConverter.ConvertFromString(settings.GradientEndColor);
                                
                                // 计算渐变角度对应的起始点和结束点
                                double angleRad = settings.GradientAngle * Math.PI / 180;
                                var startPoint = new Point(0.5 - Math.Cos(angleRad) / 2, 0.5 - Math.Sin(angleRad) / 2);
                                var endPoint = new Point(0.5 + Math.Cos(angleRad) / 2, 0.5 + Math.Sin(angleRad) / 2);
                                
                                backgroundBrush = new LinearGradientBrush(startColor, endColor, startPoint, endPoint);
                                System.Diagnostics.Debug.WriteLine($"✅ 渐变背景创建成功");
                            }
                            catch (Exception ex)
                            {
                                System.Diagnostics.Debug.WriteLine($"❌ 渐变转换失败: {ex.Message}");
                            }
                        }
                        break;

                    case 2: // 壁纸
                        System.Diagnostics.Debug.WriteLine($"🎨 应用壁纸: {settings.WallpaperPath}");
                        if (!string.IsNullOrEmpty(settings.WallpaperPath))
                        {
                            try
                            {
                                if (System.IO.File.Exists(settings.WallpaperPath))
                                {
                                    var imageBrush = new ImageBrush
                                    {
                                        ImageSource = new BitmapImage(new Uri(settings.WallpaperPath, UriKind.Absolute)),
                                        Stretch = GetStretchMode(settings.WallpaperStretch),
                                        Opacity = settings.WallpaperOpacity
                                    };
                                    backgroundBrush = imageBrush;
                                    System.Diagnostics.Debug.WriteLine($"✅ 壁纸加载成功，透明度: {settings.WallpaperOpacity:P0}");
                                }
                                else
                                {
                                    System.Diagnostics.Debug.WriteLine($"❌ 壁纸文件不存在: {settings.WallpaperPath}");
                                }
                            }
                            catch (Exception ex)
                            {
                                System.Diagnostics.Debug.WriteLine($"❌ 壁纸加载失败: {ex.Message}");
                            }
                        }
                        break;
                }

                // ⭐⭐ 应用背景到窗口
                if (backgroundBrush != null)
                {
                    window.Background = backgroundBrush;
                    
                    // ⭐⭐ 同时更新全局资源
                    Application.Current.Resources["WindowBackgroundBrush"] = backgroundBrush;
                    
                    // ⭐⭐ 如果是壁纸，让其他区域透明，统一显示底层壁纸
                    if (settings.BackgroundType == 2) // 壁纸
                    {
                        // 创建纯透明的Brush，让壁纸从底层透过来
                        var transparentBrush = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0));
                        Application.Current.Resources["SidebarBackgroundBrush"] = transparentBrush;
                        Application.Current.Resources["ContentBackgroundBrush"] = transparentBrush;
                        System.Diagnostics.Debug.WriteLine($"✅ 壁纸模式：其他区域透明，统一显示底层壁纸");
                    }
                    else
                    {
                        // ⭐⭐ 非壁纸模式：恢复主题颜色
                        bool isDark = IsDarkTheme();
                        if (isDark)
                        {
                            Application.Current.Resources["SidebarBackgroundBrush"] = new SolidColorBrush(Color.FromRgb(30, 30, 30));
                            Application.Current.Resources["ContentBackgroundBrush"] = new SolidColorBrush(Color.FromRgb(24, 24, 24));
                        }
                        else
                        {
                            Application.Current.Resources["SidebarBackgroundBrush"] = new SolidColorBrush(Color.FromRgb(255, 255, 255));
                            Application.Current.Resources["ContentBackgroundBrush"] = new SolidColorBrush(Color.FromRgb(255, 255, 255));
                        }
                        System.Diagnostics.Debug.WriteLine($"✅ 非壁纸模式：恢复主题颜色 (暗色={isDark})");
                    }
                    
                    System.Diagnostics.Debug.WriteLine($"✅ 背景已应用: 类型 {settings.BackgroundType}");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ 背景画刷为空，未应用");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 应用背景失败: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// 应用透明度设置
        /// </summary>
        private static void ApplyOpacitySettings(Window window, ThemeSettings settings)
        {
            try
            {
                // 限制透明度范围
                double opacity = Math.Max(0.3, Math.Min(1.0, settings.WindowOpacity));
                window.Opacity = opacity;

                System.Diagnostics.Debug.WriteLine($"✅ 透明度已应用: {opacity:P0}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 应用透明度失败: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 强制刷新UI
        /// </summary>
        private static void ForceRefreshUI(Window window)
        {
            try
            {
                window.InvalidateVisual();
                window.UpdateLayout();
                
                // 递归刷新所有子元素
                RefreshVisualTree(window);
                
                System.Diagnostics.Debug.WriteLine("✅ UI已强制刷新");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 刷新UI失败: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 递归刷新可视树
        /// </summary>
        private static void RefreshVisualTree(DependencyObject parent)
        {
            if (parent == null) return;

            int childCount = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < childCount; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                
                if (child is UIElement uiElement)
                {
                    uiElement.InvalidateVisual();
                    uiElement.UpdateLayout();
                }
                
                RefreshVisualTree(child);
            }
        }

        /// <summary>
        /// 获取拉伸模式
        /// </summary>
        private static Stretch GetStretchMode(int mode)
        {
            return mode switch
            {
                0 => Stretch.Fill,
                1 => Stretch.Uniform,
                2 => Stretch.UniformToFill,
                3 => Stretch.None, // 平铺需要特殊处理
                4 => Stretch.None, // 居中
                _ => Stretch.Uniform
            };
        }

        /// <summary>
        /// 检测当前是否为暗色主题
        /// </summary>
        private static bool IsDarkTheme()
        {
            try
            {
                // 从应用资源中获取主文本颜色
                var app = Application.Current;
                if (app?.Resources["TextBrush"] is SolidColorBrush brush)
                {
                    var color = brush.Color;
                    // 如果文本颜色的R、G、B平均值大于127，说明是浅色文本（暗夜模式）
                    return (color.R + color.G + color.B) / 3.0 > 127;
                }
            }
            catch
            {
                // 如果检测失败，默认为明亮模式
            }
            return false;
        }

        /// <summary>
        /// 获取字体实际名称（去除标记）
        /// </summary>
        public static string GetFontFamilyName(string displayName)
        {
            if (string.IsNullOrEmpty(displayName)) return "Microsoft YaHei UI";

            // 移除 " (默认)" 等标记
            return displayName.Replace(" (默认)", "").Trim();
        }
    }
}


