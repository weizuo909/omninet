using System;

namespace AiCallPlatform.Models
{
    /// <summary>
    /// 主题设置（字体、背景、透明度等）
    /// </summary>
    public class ThemeSettings
    {
        /// <summary>
        /// 主题模式：0=明亮模式, 1=暗夜模式, 2=跟随系统
        /// </summary>
        public int ThemeMode { get; set; }

        /// <summary>
        /// 全局字体系列
        /// </summary>
        public string FontFamily { get; set; }

        /// <summary>
        /// 全局字体大小（像素）
        /// </summary>
        public double FontSize { get; set; }

        /// <summary>
        /// 主窗口背景类型：0=纯色, 1=渐变, 2=壁纸
        /// </summary>
        public int BackgroundType { get; set; }

        /// <summary>
        /// 纯色背景颜色（ARGB格式，如 "#FF1E1E1E"）
        /// </summary>
        public string SolidColorBackground { get; set; }

        /// <summary>
        /// 渐变背景起始颜色
        /// </summary>
        public string GradientStartColor { get; set; }

        /// <summary>
        /// 渐变背景结束颜色
        /// </summary>
        public string GradientEndColor { get; set; }

        /// <summary>
        /// 渐变方向角度（0-360度）
        /// </summary>
        public double GradientAngle { get; set; }

        /// <summary>
        /// 壁纸图片路径（可以是本地路径或URL）
        /// </summary>
        public string WallpaperPath { get; set; }

        /// <summary>
        /// 壁纸拉伸模式：0=填充, 1=适应, 2=拉伸, 3=平铺, 4=居中
        /// </summary>
        public int WallpaperStretch { get; set; }

        /// <summary>
        /// 壁纸不透明度（0.0-1.0）
        /// </summary>
        public double WallpaperOpacity { get; set; }

        /// <summary>
        /// 主窗口透明度（0.3-1.0，低于0.3会影响可用性）
        /// </summary>
        public double WindowOpacity { get; set; }

        /// <summary>
        /// 启用窗口背景模糊效果（亚克力效果）
        /// </summary>
        public bool EnableBackgroundBlur { get; set; }

        /// <summary>
        /// 背景模糊程度（0-100）
        /// </summary>
        public int BlurAmount { get; set; }

        // ⭐ 主题色调功能已移除（不常用）
        // /// <summary>
        // /// 主题色调（主色调，用于按钮、链接等）
        // /// </summary>
        // public string AccentColor { get; set; }

        /// <summary>
        /// 聊天气泡圆角大小（像素）
        /// </summary>
        public double ChatBubbleCornerRadius { get; set; }

        /// <summary>
        /// 聊天间距（像素）
        /// </summary>
        public double ChatMessageSpacing { get; set; }

        /// <summary>
        /// 代码块主题：0=Auto(跟随主题), 1=GitHub, 2=Monokai, 3=VS, 4=Atom
        /// </summary>
        public int CodeBlockTheme { get; set; }

        public ThemeSettings()
        {
            // 默认值
            ThemeMode = 2; // 跟随系统
            FontFamily = "Microsoft YaHei UI"; // ⭐ 默认字体（单一字体，便于匹配）
            FontSize = 14; // 默认字体大小
            
            BackgroundType = 0; // 纯色
            SolidColorBackground = "#FFFFFFFF"; // 白色
            GradientStartColor = "#FFE0E0E0";
            GradientEndColor = "#FFF5F5F5";
            GradientAngle = 135;
            
            WallpaperPath = "";
            WallpaperStretch = 0; // 填充
            WallpaperOpacity = 0.8;
            
            WindowOpacity = 1.0; // 完全不透明
            EnableBackgroundBlur = false;
            BlurAmount = 20;
            
            // AccentColor = "#FF007ACC"; // 蓝色主题色（功能已移除）
            
            ChatBubbleCornerRadius = 12;
            ChatMessageSpacing = 16;
            
            CodeBlockTheme = 0; // 跟随主题
        }
    }
}


