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
}
