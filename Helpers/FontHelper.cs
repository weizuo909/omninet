using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Markup;
using System.Windows.Media;

namespace AiCallPlatform.Helpers
{
    /// <summary>
    /// 字体助手 - 提供字体名称本地化和管理功能
    /// </summary>
    public static class FontHelper
    {
        /// <summary>
        /// 字体英文名到中文名的映射
        /// </summary>
        private static readonly Dictionary<string, string> FontNameMap = new Dictionary<string, string>
        {
            // 微软字体系列
            { "Microsoft YaHei UI", "微软雅黑 UI" },
            { "Microsoft YaHei", "微软雅黑" },
            { "Microsoft JhengHei", "微软正黑体" },
            { "Microsoft JhengHei UI", "微软正黑体 UI" },
            
            // 中文字体
            { "SimSun", "宋体" },
            { "SimHei", "黑体" },
            { "KaiTi", "楷体" },
            { "FangSong", "仿宋" },
            { "NSimSun", "新宋体" },
            { "SimSun-ExtB", "宋体-ExtB" },
            { "YouYuan", "幼圆" },
            { "LiSu", "隶书" },
            { "STXihei", "华文细黑" },
            { "STKaiti", "华文楷体" },
            { "STSong", "华文宋体" },
            { "STZhongsong", "华文中宋" },
            { "STFangsong", "华文仿宋" },
            { "FZShuTi", "方正舒体" },
            { "FZYaoti", "方正姚体" },
            
            // 英文字体（保持原样，但添加说明）
            { "Arial", "Arial" },
            { "Segoe UI", "Segoe UI" },
            { "Calibri", "Calibri" },
            { "Consolas", "Consolas (等宽)" },
            { "Times New Roman", "Times New Roman" },
            { "Courier New", "Courier New (等宽)" },
            { "Verdana", "Verdana" },
            { "Georgia", "Georgia" },
            { "Tahoma", "Tahoma" },
            { "Trebuchet MS", "Trebuchet MS" },
            { "Comic Sans MS", "Comic Sans MS" },
            { "Impact", "Impact" },
            { "Lucida Console", "Lucida Console (等宽)" }
        };

        /// <summary>
        /// 获取字体的本地化显示名称（支持系统所有字体）
        /// </summary>
        /// <param name="fontName">字体英文名</param>
        /// <returns>本地化显示名称</returns>
        public static string GetDisplayName(string fontName)
        {
            if (string.IsNullOrEmpty(fontName))
                return "微软雅黑";

            // 优先从预定义映射中查找（速度快）
            if (FontNameMap.ContainsKey(fontName))
                return FontNameMap[fontName];

            // 尝试从 FontFamily 获取本地化名称
            try
            {
                var fontFamily = new FontFamily(fontName);
                
                // 尝试获取简体中文名称
                var zhCN = XmlLanguage.GetLanguage("zh-CN");
                if (fontFamily.FamilyNames.ContainsKey(zhCN))
                {
                    return fontFamily.FamilyNames[zhCN];
                }
                
                // 尝试获取中文（通用）名称
                var zhHans = XmlLanguage.GetLanguage("zh-Hans");
                if (fontFamily.FamilyNames.ContainsKey(zhHans))
                {
                    return fontFamily.FamilyNames[zhHans];
                }
                
                // 尝试获取繁体中文名称
                var zhTW = XmlLanguage.GetLanguage("zh-TW");
                if (fontFamily.FamilyNames.ContainsKey(zhTW))
                {
                    return fontFamily.FamilyNames[zhTW];
                }
                
                // 尝试获取中文（香港）名称
                var zhHK = XmlLanguage.GetLanguage("zh-HK");
                if (fontFamily.FamilyNames.ContainsKey(zhHK))
                {
                    return fontFamily.FamilyNames[zhHK];
                }
                
                // 如果没有中文名称，使用英文名称
                var enUS = XmlLanguage.GetLanguage("en-US");
                if (fontFamily.FamilyNames.ContainsKey(enUS))
                {
                    return fontFamily.FamilyNames[enUS];
                }
                
                // 如果都没有，使用 FontFamily.Source
                return fontFamily.Source;
            }
            catch
            {
                // 如果字体无法加载，直接返回原名
                return fontName;
            }
        }

        /// <summary>
        /// 从显示名称获取实际字体名称
        /// </summary>
        /// <param name="displayName">显示名称</param>
        /// <returns>实际字体名称</returns>
        public static string GetActualName(string displayName)
        {
            if (string.IsNullOrEmpty(displayName))
                return "Microsoft YaHei UI";

            // 反向查找映射
            foreach (var pair in FontNameMap)
            {
                if (pair.Value == displayName)
                    return pair.Key;
            }

            // 如果找不到，可能是直接传入的英文名
            if (FontNameMap.ContainsKey(displayName))
                return displayName;

            // 如果还是找不到，返回原名
            return displayName;
        }

        /// <summary>
        /// 检查是否是中文字体
        /// </summary>
        public static bool IsChineseFont(string fontName)
        {
            var chineseFonts = new HashSet<string>
            {
                "Microsoft YaHei UI", "Microsoft YaHei", "Microsoft JhengHei",
                "SimSun", "SimHei", "KaiTi", "FangSong", "NSimSun",
                "YouYuan", "LiSu", "STXihei", "STKaiti", "STSong",
                "STZhongsong", "STFangsong", "FZShuTi", "FZYaoti"
            };

            return chineseFonts.Contains(fontName);
        }

        /// <summary>
        /// 获取默认字体名称
        /// </summary>
        public static string GetDefaultFont()
        {
            return "Microsoft YaHei UI";
        }

        /// <summary>
        /// 获取默认字体显示名称
        /// </summary>
        public static string GetDefaultDisplayName()
        {
            return "微软雅黑 UI";
        }
    }
}

