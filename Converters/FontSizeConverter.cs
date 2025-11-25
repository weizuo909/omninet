using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace AiCallPlatform.Converters
{
    /// <summary>
    /// 字体大小转换器，根据参数按比例调整字体大小
    /// </summary>
    public class FontSizeConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is double fontSize && parameter != null)
            {
                if (double.TryParse(parameter.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double multiplier))
                {
                    return fontSize * multiplier;
                }
            }
            return value;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    /// <summary>
    /// 目录项缩进转换器，根据标题层级计算 Margin
    /// </summary>
    public class TocIndentConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is int level)
            {
                // 每级缩进 12 像素
                var leftMargin = level * 12;
                return new Thickness(leftMargin, 2, 0, 2);
            }
            return new Thickness(0, 2, 0, 2);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

    /// <summary>
    /// 长文本省略转换器：前N个字...后M个字
    /// 参数格式："前字数,后字数,最大长度" 如 "6,4,12"
    /// </summary>
    public class TextEllipsisConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value == null) return "";
            
            string text = value.ToString();
            
            // 默认值：前6个字，后4个字，超过12个字才省略
            int prefixLen = 6;
            int suffixLen = 4;
            int maxLen = 12;
            
            // 解析参数
            if (parameter != null)
            {
                var parts = parameter.ToString().Split(',');
                if (parts.Length >= 3)
                {
                    int.TryParse(parts[0], out prefixLen);
                    int.TryParse(parts[1], out suffixLen);
                    int.TryParse(parts[2], out maxLen);
                }
            }
            
            // 如果文本长度不超过最大长度，直接返回
            if (text.Length <= maxLen)
            {
                return text;
            }
            
            // 截取前后部分，中间用省略号
            string prefix = text.Substring(0, prefixLen);
            string suffix = text.Substring(text.Length - suffixLen);
            
            return $"{prefix}...{suffix}";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
