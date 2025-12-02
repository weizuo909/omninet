using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using OMNINET.Models;

namespace OMNINET.Views
{
    /// <summary>
    /// 现代化导出对话框 - 支持明暗主题
    /// </summary>
    public partial class ExportDialog : Window
    {
        #region 公开属性 - 导出结果
        
        /// <summary>导出格式: pdf, word, html, markdown, text</summary>
        public string SelectedFormat { get; private set; } = "pdf";
        
        /// <summary>是否单独导出（每个对话一个文件）</summary>
        public bool IsSeparateExport { get; private set; } = true;
        
        /// <summary>仅导出图片</summary>
        public bool IsImagesOnly { get; private set; } = false;
        
        /// <summary>仅导出AI回复</summary>
        public bool IsAiOnly { get; private set; } = false;
        
        /// <summary>仅导出用户问题</summary>
        public bool IsUserOnly { get; private set; } = false;
        
        #endregion

        #region 私有字段
        
        private int _conversationCount;
        private ExportSettings _exportSettings;
        private bool _isDarkMode;
        
        // 格式选项
        private RadioButton _pdfRadio;
        private RadioButton _wordRadio;
        private RadioButton _htmlRadio;
        private RadioButton _markdownRadio;
        private RadioButton _textRadio;
        
        // 导出方式
        private RadioButton _separateRadio;
        private RadioButton _mergedRadio;
        
        // 高级选项
        private CheckBox _imagesOnlyCheck;
        private CheckBox _aiOnlyCheck;
        private CheckBox _userOnlyCheck;
        
        #endregion

        public ExportDialog(int conversationCount, ExportSettings exportSettings, bool isDarkMode)
        {
            InitializeComponent();
            
            _conversationCount = conversationCount;
            _exportSettings = exportSettings ?? new ExportSettings();
            _isDarkMode = isDarkMode;
            
            // 应用主题
            ApplyTheme();
            
            // 初始化界面
            InitializeUI();
        }

        #region 主题相关
        
        private void ApplyTheme()
        {
            if (_isDarkMode)
            {
                ApplyDarkTheme();
            }
            else
            {
                ApplyLightTheme();
            }
        }
        
        private void ApplyLightTheme()
        {
            Resources["BgBrush"] = new SolidColorBrush(Color.FromRgb(255, 255, 255));
            Resources["CardBgBrush"] = new SolidColorBrush(Color.FromRgb(248, 249, 252));
            Resources["CardHoverBrush"] = new SolidColorBrush(Color.FromRgb(240, 243, 248));
            Resources["CardSelectedBrush"] = new SolidColorBrush(Color.FromRgb(232, 244, 253));
            Resources["BorderBrush"] = new SolidColorBrush(Color.FromRgb(218, 220, 224));
            Resources["TextBrush"] = new SolidColorBrush(Color.FromRgb(32, 33, 36));
            Resources["TextSecondaryBrush"] = new SolidColorBrush(Color.FromRgb(95, 99, 104));
            Resources["AccentBrush"] = new SolidColorBrush(Color.FromRgb(26, 115, 232));
            Resources["IconBgBrush"] = new SolidColorBrush(Color.FromArgb(15, 26, 115, 232));
        }
        
        private void ApplyDarkTheme()
        {
            Resources["BgBrush"] = new SolidColorBrush(Color.FromRgb(32, 33, 36));
            Resources["CardBgBrush"] = new SolidColorBrush(Color.FromRgb(41, 42, 45));
            Resources["CardHoverBrush"] = new SolidColorBrush(Color.FromRgb(53, 54, 58));
            Resources["CardSelectedBrush"] = new SolidColorBrush(Color.FromRgb(55, 90, 127));
            Resources["BorderBrush"] = new SolidColorBrush(Color.FromRgb(60, 64, 67));
            Resources["TextBrush"] = new SolidColorBrush(Color.FromRgb(232, 234, 237));
            Resources["TextSecondaryBrush"] = new SolidColorBrush(Color.FromRgb(154, 160, 166));
            Resources["AccentBrush"] = new SolidColorBrush(Color.FromRgb(138, 180, 248));
            Resources["IconBgBrush"] = new SolidColorBrush(Color.FromArgb(25, 138, 180, 248));
        }
        
        #endregion

        #region 界面初始化
        
        private void InitializeUI()
        {
            // 设置标题
            TitleText.Text = "导出对话";
            SubtitleText.Text = "选择格式和选项";
            CountText.Text = $"📦 {_conversationCount} 个对话";
            
            // 创建格式选项
            CreateFormatOptions();
            
            // 创建导出方式选项（多对话时）
            if (_conversationCount > 1)
            {
                CreateExportModeOptions();
            }
            
            // 创建高级选项
            CreateAdvancedOptions();
        }
        
        private void CreateFormatOptions()
        {
            FormatPanel.Children.Clear();
            bool isFirstOption = true;
            
            // PDF
            if (_exportSettings.ShowPdfFormat)
            {
                _pdfRadio = CreateFormatCard("PDF", "📄", isFirstOption);
                FormatPanel.Children.Add(_pdfRadio);
                isFirstOption = false;
            }
            
            // Word
            if (_exportSettings.ShowWordFormat)
            {
                _wordRadio = CreateFormatCard("Word", "📝", isFirstOption);
                FormatPanel.Children.Add(_wordRadio);
                isFirstOption = false;
            }
            
            // HTML
            if (_exportSettings.ShowHtmlFormat)
            {
                _htmlRadio = CreateFormatCard("HTML", "🌐", isFirstOption);
                FormatPanel.Children.Add(_htmlRadio);
                isFirstOption = false;
            }
            
            // Markdown
            if (_exportSettings.ShowMarkdownFormat)
            {
                _markdownRadio = CreateFormatCard("Markdown", "📑", isFirstOption);
                FormatPanel.Children.Add(_markdownRadio);
                isFirstOption = false;
            }
            
            // 纯文本
            if (_exportSettings.ShowPlainTextFormat)
            {
                _textRadio = CreateFormatCard("纯文本", "📃", isFirstOption);
                FormatPanel.Children.Add(_textRadio);
            }
        }
        
        private RadioButton CreateFormatCard(string title, string icon, bool isChecked)
        {
            return new RadioButton
            {
                Content = title,
                Tag = icon,
                GroupName = "FormatGroup",
                IsChecked = isChecked,
                Style = (Style)FindResource("CompactFormatCardStyle")
            };
        }
        
        private void CreateExportModeOptions()
        {
            ExportModePanel.Visibility = Visibility.Visible;
            ExportModeOptions.Children.Clear();
            
            bool showSeparate = _exportSettings.ShowSeparateExportOption;
            bool showMerged = _exportSettings.ShowMergedExportOption;
            
            if (!showSeparate && !showMerged)
            {
                ExportModePanel.Visibility = Visibility.Collapsed;
                return;
            }
            
            bool isFirst = true;
            
            if (showSeparate)
            {
                _separateRadio = CreateExportModeCard($"单个导出 ({_conversationCount}个)", "📁", isFirst);
                ExportModeOptions.Children.Add(_separateRadio);
                isFirst = false;
            }
            
            if (showMerged)
            {
                _mergedRadio = CreateExportModeCard("合并导出 (1个)", "📄", isFirst);
                ExportModeOptions.Children.Add(_mergedRadio);
            }
        }
        
        private RadioButton CreateExportModeCard(string title, string icon, bool isChecked)
        {
            return new RadioButton
            {
                Content = title,
                Tag = icon,
                GroupName = "ExportModeGroup",
                IsChecked = isChecked,
                Style = (Style)FindResource("ExportModeCardStyle")
            };
        }
        
        private void CreateAdvancedOptions()
        {
            OptionsPanel.Children.Clear();
            bool hasOptions = false;
            
            // 仅导出图片
            if (_exportSettings.ShowImagesOnlyOption)
            {
                _imagesOnlyCheck = CreateOptionCheckBox("📷 仅图片", Color.FromRgb(245, 124, 0));
                OptionsPanel.Children.Add(_imagesOnlyCheck);
                hasOptions = true;
            }
            
            // 仅导出AI回复
            if (_exportSettings.ShowExportAiOnlyOption)
            {
                _aiOnlyCheck = CreateOptionCheckBox("🤖 仅AI回复", Color.FromRgb(94, 129, 244));
                OptionsPanel.Children.Add(_aiOnlyCheck);
                hasOptions = true;
            }
            
            // 仅导出用户问题
            if (_exportSettings.ShowExportUserOnlyOption)
            {
                _userOnlyCheck = CreateOptionCheckBox("👤 仅用户", Color.FromRgb(52, 168, 83));
                OptionsPanel.Children.Add(_userOnlyCheck);
                hasOptions = true;
            }
            
            AdvancedOptionsPanel.Visibility = hasOptions ? Visibility.Visible : Visibility.Collapsed;
        }
        
        private CheckBox CreateOptionCheckBox(string content, Color foregroundColor)
        {
            return new CheckBox
            {
                Content = content,
                Foreground = new SolidColorBrush(foregroundColor),
                Style = (Style)FindResource("CompactCheckBoxStyle")
            };
        }
        
        #endregion

        #region 事件处理
        
        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                // 双击最大化/还原
                WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            }
            else
            {
                DragMove();
            }
        }
        
        private void CloseBtn_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
        
        private void CancelBtn_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
        
        private void ExportBtn_Click(object sender, RoutedEventArgs e)
        {
            // 收集选择结果
            CollectResults();
            
            // 使用自定义确认对话框
            var confirmResult = ConfirmDialog.Show(
                this,
                "确认导出",
                $"即将导出 {_conversationCount} 个对话，是否继续？",
                _isDarkMode,
                ConfirmDialog.DialogType.Question,
                "确定导出",
                "取消");
            
            if (confirmResult == true)
            {
                DialogResult = true;
                Close();
            }
        }
        
        private void CollectResults()
        {
            // 获取选择的格式
            if (_pdfRadio?.IsChecked == true) SelectedFormat = "pdf";
            else if (_wordRadio?.IsChecked == true) SelectedFormat = "word";
            else if (_htmlRadio?.IsChecked == true) SelectedFormat = "html";
            else if (_markdownRadio?.IsChecked == true) SelectedFormat = "markdown";
            else if (_textRadio?.IsChecked == true) SelectedFormat = "text";
            
            // 获取导出方式
            IsSeparateExport = _separateRadio?.IsChecked == true;
            
            // 获取高级选项
            IsImagesOnly = _imagesOnlyCheck?.IsChecked == true;
            IsAiOnly = _aiOnlyCheck?.IsChecked == true;
            IsUserOnly = _userOnlyCheck?.IsChecked == true;
        }
        
        #endregion
    }
}
