using System;
using System.Windows;

namespace AiCallPlatform.Helpers
{
    /// <summary>
    /// 屏幕自适应辅助类
    /// </summary>
    public static class ScreenHelper
    {
        /// <summary>
        /// 根据屏幕分辨率计算合适的窗口大小
        /// </summary>
        public static Size GetAdaptiveWindowSize(double designWidth, double designHeight)
        {
            // 获取主屏幕工作区大小
            var screenWidth = SystemParameters.PrimaryScreenWidth;
            var screenHeight = SystemParameters.PrimaryScreenHeight;
            
            // 设计基准分辨率（1920x1080）
            const double baseWidth = 1920;
            const double baseHeight = 1080;
            
            // 计算缩放比例
            double scaleX = screenWidth / baseWidth;
            double scaleY = screenHeight / baseHeight;
            
            // 使用较小的缩放比例，保持宽高比
            double scale = Math.Min(scaleX, scaleY);
            
            // 限制缩放范围：0.6 - 1.2
            scale = Math.Max(0.6, Math.Min(1.2, scale));
            
            // 计算自适应后的窗口大小
            double adaptiveWidth = designWidth * scale;
            double adaptiveHeight = designHeight * scale;
            
            // 确保窗口不超过屏幕80%
            double maxWidth = screenWidth * 0.8;
            double maxHeight = screenHeight * 0.8;
            
            if (adaptiveWidth > maxWidth)
            {
                double ratio = maxWidth / adaptiveWidth;
                adaptiveWidth = maxWidth;
                adaptiveHeight *= ratio;
            }
            
            if (adaptiveHeight > maxHeight)
            {
                double ratio = maxHeight / adaptiveHeight;
                adaptiveHeight = maxHeight;
                adaptiveWidth *= ratio;
            }
            
            return new Size(adaptiveWidth, adaptiveHeight);
        }
        
        /// <summary>
        /// 获取DPI缩放比例
        /// </summary>
        public static double GetDpiScale()
        {
            var source = PresentationSource.FromVisual(Application.Current.MainWindow);
            if (source?.CompositionTarget != null)
            {
                return source.CompositionTarget.TransformToDevice.M11;
            }
            return 1.0;
        }
        
        /// <summary>
        /// 应用自适应大小到窗口
        /// </summary>
        public static void ApplyAdaptiveSize(Window window, double designWidth, double designHeight)
        {
            var size = GetAdaptiveWindowSize(designWidth, designHeight);
            window.Width = size.Width;
            window.Height = size.Height;
        }
        
        /// <summary>
        /// 根据屏幕百分比设置窗口大小
        /// </summary>
        /// <param name="window">目标窗口</param>
        /// <param name="widthPercent">宽度百分比（0-1）</param>
        /// <param name="heightPercent">高度百分比（0-1）</param>
        public static void ApplyScreenPercentSize(Window window, double widthPercent, double heightPercent)
        {
            // 获取主屏幕工作区大小
            var screenWidth = SystemParameters.PrimaryScreenWidth;
            var screenHeight = SystemParameters.PrimaryScreenHeight;
            
            // 计算窗口大小
            double windowWidth = screenWidth * widthPercent;
            double windowHeight = screenHeight * heightPercent;
            
            // ⭐ 启动页需要更大的最小尺寸，确保所有内容显示
            windowWidth = Math.Max(windowWidth, 950);
            windowHeight = Math.Max(windowHeight, 720);
            
            // 设置最大值，避免超出屏幕
            windowWidth = Math.Min(windowWidth, screenWidth * 0.95);
            windowHeight = Math.Min(windowHeight, screenHeight * 0.95);
            
            // 应用大小
            window.Width = windowWidth;
            window.Height = windowHeight;
            
            // 窗口居中
            window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
    }
}

