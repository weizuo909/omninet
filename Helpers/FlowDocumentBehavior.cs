using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace AiCallPlatform.Helpers
{
    /// <summary>
    /// FlowDocument附加属性，用于绑定Markdown渲染后的文档
    /// </summary>
    public static class FlowDocumentBehavior
    {
        public static readonly DependencyProperty MarkdownTextProperty =
            DependencyProperty.RegisterAttached(
                "MarkdownText",
                typeof(string),
                typeof(FlowDocumentBehavior),
                new PropertyMetadata(null, OnMarkdownTextChanged));

        public static string GetMarkdownText(DependencyObject obj)
        {
            return (string)obj.GetValue(MarkdownTextProperty);
        }

        public static void SetMarkdownText(DependencyObject obj, string value)
        {
            obj.SetValue(MarkdownTextProperty, value);
        }

        private static void OnMarkdownTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is RichTextBox richTextBox)
            {
                var markdown = GetMarkdownText(richTextBox);
                
                // ⭐ 自动检测当前主题（从应用资源中获取文本颜色判断）
                bool isDarkMode = IsDarkTheme();

                if (!string.IsNullOrEmpty(markdown))
                {
                    // ⭐ 获取数据上下文（Message对象），用于代码块的右键菜单
                    var dataContext = richTextBox.DataContext;
                    var doc = MarkdownHelper.ToFlowDocument(markdown, isDarkMode, dataContext);
                    
                    // ⭐ 确保文档完全无内边距和边距
                    doc.PagePadding = new Thickness(0);
                    doc.PageWidth = double.NaN;  // 不限制页面宽度
                    doc.PageHeight = double.NaN; // 不限制页面高度，自适应内容
                    
                    richTextBox.Document = doc;
                }
                else
                {
                    var emptyDoc = new FlowDocument
                    {
                        PagePadding = new Thickness(0)
                    };
                    richTextBox.Document = emptyDoc;
                }
            }
        }
        
        /// <summary>
        /// 检测当前是否为暗夜主题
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
    }
}

