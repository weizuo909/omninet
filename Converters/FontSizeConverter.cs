using System;
using System.Globalization;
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
}
