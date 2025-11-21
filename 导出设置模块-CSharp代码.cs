// 在 SettingsWindow.xaml.cs 中添加以下代码

using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using AiCallPlatform.Services;
using AiCallPlatform.Models;

namespace AiCallPlatform.Views
{
    public partial class SettingsWindow : Window
    {
        private DataService _dataService;
        private AppData _appData;
        private ExportSettings _exportSettings;
        
        // 添加导出设置相关的属性
        public ExportSettings ExportSettings 
        { 
            get => _exportSettings; 
            set 
            { 
                _exportSettings = value;
                LoadExportSettings();
            }
        }
        
        // 在构造函数中初始化
        public SettingsWindow()
        {
            InitializeComponent();
            
            _dataService = new DataService();
            _appData = _dataService.LoadData();
            _exportSettings = _appData.ExportSettings;
            
            // 加载导出设置
            LoadExportSettings();
            
            // 设置数据上下文
            TabExportSettings.DataContext = _exportSettings;
            
            // 监听文件名模板变化以更新预览
            CmbFileNameTemplate.SelectionChanged += (s, e) => UpdateFileNamePreview();
            TxtFileNamePreview.TextChanged += (s, e) => UpdateFileNamePreview();
        }
        
        #region 导出设置 - 加载和保存
        
        /// <summary>
        /// 加载导出设置到界面
        /// </summary>
        private void LoadExportSettings()
        {
            // Word 模板
            TxtWordTemplatePath.Text = _exportSettings.WordTemplatePath ?? "";
            UpdateWordTemplateStatus();
            
            // PowerPoint 模板
            TxtPptTemplatePath.Text = _exportSettings.PowerPointTemplatePath ?? "";
            UpdatePptTemplateStatus();
            
            // 内容选项
            ChkIncludeImages.IsChecked = _exportSettings.IncludeImages;
            ChkIncludeUserMessages.IsChecked = _exportSettings.IncludeUserMessages;
            ChkIncludeAssistantMessages.IsChecked = _exportSettings.IncludeAssistantMessages;
            ChkRenderMarkdown.IsChecked = _exportSettings.RenderMarkdown;
            
            // 导出选项
            CmbDefaultFormat.SelectedIndex = _exportSettings.DefaultExportFormat;
            TxtDefaultPath.Text = _exportSettings.DefaultExportPath ?? "";
            CmbFileNameTemplate.Text = _exportSettings.FileNameTemplate ?? "{title}_{date}";
            ChkAutoOpen.IsChecked = _exportSettings.AutoOpenAfterExport;
            ChkAutoOpenFolder.IsChecked = _exportSettings.AutoOpenFolder;
            
            // 更新文件名预览
            UpdateFileNamePreview();
        }
        
        /// <summary>
        /// 保存导出设置
        /// </summary>
        private void SaveExportSettings()
        {
            // 保存到 AppData
            _exportSettings.WordTemplatePath = TxtWordTemplatePath.Text;
            _exportSettings.PowerPointTemplatePath = TxtPptTemplatePath.Text;
            _exportSettings.IncludeImages = ChkIncludeImages.IsChecked ?? true;
            _exportSettings.IncludeUserMessages = ChkIncludeUserMessages.IsChecked ?? true;
            _exportSettings.IncludeAssistantMessages = ChkIncludeAssistantMessages.IsChecked ?? true;
            _exportSettings.RenderMarkdown = ChkRenderMarkdown.IsChecked ?? true;
            _exportSettings.DefaultExportFormat = CmbDefaultFormat.SelectedIndex;
            _exportSettings.DefaultExportPath = TxtDefaultPath.Text;
            _exportSettings.FileNameTemplate = CmbFileNameTemplate.Text;
            _exportSettings.AutoOpenAfterExport = ChkAutoOpen.IsChecked ?? false;
            _exportSettings.AutoOpenFolder = ChkAutoOpenFolder.IsChecked ?? true;
            
            // 保存到文件
            _dataService.SaveData(_appData);
        }
        
        #endregion
        
        #region 导出设置 - Word 模板
        
        /// <summary>
        /// 浏览 Word 模板
        /// </summary>
        private void BtnBrowseWordTemplate_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Title = "选择 Word 模板文件",
                Filter = "Word 文档 (*.docx)|*.docx|所有文件 (*.*)|*.*",
                CheckFileExists = true
            };
            
            if (dialog.ShowDialog() == true)
            {
                TxtWordTemplatePath.Text = dialog.FileName;
                _exportSettings.WordTemplatePath = dialog.FileName;
                UpdateWordTemplateStatus();
                SaveExportSettings();
                
                MessageBox.Show("Word 模板已设置！", "成功", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        
        /// <summary>
        /// 使用默认 Word 模板
        /// </summary>
        private void BtnDefaultWordTemplate_Click(object sender, RoutedEventArgs e)
        {
            var templatesFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Templates");
            var defaultTemplate = Path.Combine(templatesFolder, "Word模板.docx");
            
            if (File.Exists(defaultTemplate))
            {
                TxtWordTemplatePath.Text = defaultTemplate;
                _exportSettings.WordTemplatePath = defaultTemplate;
                UpdateWordTemplateStatus();
                SaveExportSettings();
                
                MessageBox.Show("已设置为默认 Word 模板！", "成功", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show($"默认模板文件不存在：\n{defaultTemplate}\n\n请在 Templates 文件夹中创建 Word模板.docx", 
                    "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        
        /// <summary>
        /// 清除 Word 模板
        /// </summary>
        private void BtnClearWordTemplate_Click(object sender, RoutedEventArgs e)
        {
            TxtWordTemplatePath.Text = "";
            _exportSettings.WordTemplatePath = "";
            UpdateWordTemplateStatus();
            SaveExportSettings();
            
            MessageBox.Show("已清除 Word 模板设置，将使用 Pandoc 默认样式。", "提示", 
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        
        /// <summary>
        /// 更新 Word 模板状态显示
        /// </summary>
        private void UpdateWordTemplateStatus()
        {
            var path = TxtWordTemplatePath.Text;
            
            if (string.IsNullOrWhiteSpace(path))
            {
                TxtWordTemplateStatus.Text = "当前：未设置（使用 Pandoc 默认样式）";
                TxtWordTemplateStatus.Foreground = System.Windows.Media.Brushes.Gray;
            }
            else if (File.Exists(path))
            {
                TxtWordTemplateStatus.Text = $"当前：✓ {Path.GetFileName(path)}";
                TxtWordTemplateStatus.Foreground = System.Windows.Media.Brushes.Green;
            }
            else
            {
                TxtWordTemplateStatus.Text = $"当前：⚠ 文件不存在";
                TxtWordTemplateStatus.Foreground = System.Windows.Media.Brushes.Red;
            }
        }
        
        #endregion
        
        #region 导出设置 - PowerPoint 模板
        
        /// <summary>
        /// 浏览 PowerPoint 模板
        /// </summary>
        private void BtnBrowsePptTemplate_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Title = "选择 PowerPoint 模板文件",
                Filter = "PowerPoint 文档 (*.pptx)|*.pptx|所有文件 (*.*)|*.*",
                CheckFileExists = true
            };
            
            if (dialog.ShowDialog() == true)
            {
                TxtPptTemplatePath.Text = dialog.FileName;
                _exportSettings.PowerPointTemplatePath = dialog.FileName;
                UpdatePptTemplateStatus();
                SaveExportSettings();
                
                MessageBox.Show("PowerPoint 模板已设置！", "成功", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        
        /// <summary>
        /// 使用默认 PowerPoint 模板
        /// </summary>
        private void BtnDefaultPptTemplate_Click(object sender, RoutedEventArgs e)
        {
            var templatesFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Templates");
            var defaultTemplate = Path.Combine(templatesFolder, "PowerPoint模板.pptx");
            
            if (File.Exists(defaultTemplate))
            {
                TxtPptTemplatePath.Text = defaultTemplate;
                _exportSettings.PowerPointTemplatePath = defaultTemplate;
                UpdatePptTemplateStatus();
                SaveExportSettings();
                
                MessageBox.Show("已设置为默认 PowerPoint 模板！", "成功", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show($"默认模板文件不存在：\n{defaultTemplate}\n\n请在 Templates 文件夹中创建 PowerPoint模板.pptx", 
                    "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        
        /// <summary>
        /// 清除 PowerPoint 模板
        /// </summary>
        private void BtnClearPptTemplate_Click(object sender, RoutedEventArgs e)
        {
            TxtPptTemplatePath.Text = "";
            _exportSettings.PowerPointTemplatePath = "";
            UpdatePptTemplateStatus();
            SaveExportSettings();
            
            MessageBox.Show("已清除 PowerPoint 模板设置，将使用 Pandoc 默认样式。", "提示", 
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        
        /// <summary>
        /// 更新 PowerPoint 模板状态显示
        /// </summary>
        private void UpdatePptTemplateStatus()
        {
            var path = TxtPptTemplatePath.Text;
            
            if (string.IsNullOrWhiteSpace(path))
            {
                TxtPptTemplateStatus.Text = "当前：未设置（使用 Pandoc 默认样式）";
                TxtPptTemplateStatus.Foreground = System.Windows.Media.Brushes.Gray;
            }
            else if (File.Exists(path))
            {
                TxtPptTemplateStatus.Text = $"当前：✓ {Path.GetFileName(path)}";
                TxtPptTemplateStatus.Foreground = System.Windows.Media.Brushes.Green;
            }
            else
            {
                TxtPptTemplateStatus.Text = $"当前：⚠ 文件不存在";
                TxtPptTemplateStatus.Foreground = System.Windows.Media.Brushes.Red;
            }
        }
        
        #endregion
        
        #region 导出设置 - 其他功能
        
        /// <summary>
        /// 打开 Templates 文件夹
        /// </summary>
        private void BtnOpenTemplatesFolder_Click(object sender, RoutedEventArgs e)
        {
            var templatesFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Templates");
            
            // 确保文件夹存在
            if (!Directory.Exists(templatesFolder))
            {
                Directory.CreateDirectory(templatesFolder);
            }
            
            // 打开文件夹
            System.Diagnostics.Process.Start("explorer.exe", templatesFolder);
        }
        
        /// <summary>
        /// 浏览默认保存路径
        /// </summary>
        private void BtnBrowseDefaultPath_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "选择默认导出文件夹",
                ShowNewFolderButton = true
            };
            
            if (!string.IsNullOrWhiteSpace(TxtDefaultPath.Text) && Directory.Exists(TxtDefaultPath.Text))
            {
                dialog.SelectedPath = TxtDefaultPath.Text;
            }
            
            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                TxtDefaultPath.Text = dialog.SelectedPath;
                _exportSettings.DefaultExportPath = dialog.SelectedPath;
                SaveExportSettings();
            }
        }
        
        /// <summary>
        /// 更新文件名预览
        /// </summary>
        private void UpdateFileNamePreview()
        {
            var template = CmbFileNameTemplate.Text;
            
            if (string.IsNullOrWhiteSpace(template))
            {
                TxtFileNamePreview.Text = "示例：我的对话_2025-11-21.docx";
                return;
            }
            
            // 替换变量生成示例
            var example = template
                .Replace("{title}", "我的对话")
                .Replace("{date}", DateTime.Now.ToString("yyyy-MM-dd"))
                .Replace("{time}", DateTime.Now.ToString("HH-mm-ss"))
                .Replace("{datetime}", DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"))
                .Replace("{index}", "001");
            
            // 添加扩展名
            var format = CmbDefaultFormat.SelectedIndex;
            var extension = format switch
            {
                0 => ".md",
                1 => ".pdf",
                2 => ".docx",
                3 => ".pptx",
                4 => ".txt",
                5 => ".html",
                _ => ".docx"
            };
            
            TxtFileNamePreview.Text = $"示例：{example}{extension}";
        }
        
        /// <summary>
        /// 保存导出设置按钮
        /// </summary>
        private void BtnSaveExportSettings_Click(object sender, RoutedEventArgs e)
        {
            SaveExportSettings();
            MessageBox.Show("导出设置已保存！\n\n主页导出功能将使用这些设置。", "成功", 
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        
        /// <summary>
        /// 恢复默认导出设置
        /// </summary>
        private void BtnResetExportSettings_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show(
                "确定要恢复所有导出设置为默认值吗？", 
                "确认", 
                MessageBoxButton.YesNo, 
                MessageBoxImage.Question);
            
            if (result == MessageBoxResult.Yes)
            {
                // 重置为默认值
                _exportSettings = new ExportSettings();
                _appData.ExportSettings = _exportSettings;
                
                // 重新加载到界面
                LoadExportSettings();
                TabExportSettings.DataContext = _exportSettings;
                
                // 保存
                SaveExportSettings();
                
                MessageBox.Show("已恢复默认设置！", "成功", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        
        #endregion
    }
}

