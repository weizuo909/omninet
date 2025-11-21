// =========================================
// 主页导出功能如何使用导出设置
// 在 MainViewModel.cs 或导出相关的代码中
// =========================================

using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using AiCallPlatform.Models;
using AiCallPlatform.Services;

namespace AiCallPlatform.ViewModels
{
    public class MainViewModel
    {
        private DataService _dataService;
        private ExportService _exportService;
        private PandocService _pandocService;
        
        public MainViewModel()
        {
            _dataService = new DataService();
            _exportService = new ExportService();
            _pandocService = new PandocService();
        }
        
        /// <summary>
        /// 导出对话（主方法）
        /// </summary>
        public void ExportConversation(Conversation conversation)
        {
            try
            {
                // 1. 读取导出设置
                var appData = _dataService.LoadData();
                var settings = appData.ExportSettings;
                
                // 2. 应用模板设置到 PandocService
                ApplyTemplateSettings(settings);
                
                // 3. 构建导出选项
                var exportOptions = BuildExportOptions(settings, conversation);
                
                // 4. 确定保存路径和文件名
                var savePath = DetermineExportPath(settings, conversation, exportOptions.Format);
                
                if (string.IsNullOrEmpty(savePath))
                    return; // 用户取消
                
                exportOptions.FilePath = savePath;
                
                // 5. 执行导出
                _exportService.Export(new List<Conversation> { conversation }, exportOptions);
                
                // 6. 导出后操作
                HandlePostExport(savePath, settings);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"导出失败：{ex.Message}", "错误", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        
        /// <summary>
        /// 批量导出多个对话
        /// </summary>
        public void ExportConversations(List<Conversation> conversations)
        {
            try
            {
                // 读取设置
                var appData = _dataService.LoadData();
                var settings = appData.ExportSettings;
                
                // 应用模板设置
                ApplyTemplateSettings(settings);
                
                // 构建导出选项
                var exportOptions = BuildExportOptions(settings, null);
                
                // 确定保存路径
                var savePath = DetermineExportPath(settings, null, exportOptions.Format);
                
                if (string.IsNullOrEmpty(savePath))
                    return;
                
                exportOptions.FilePath = savePath;
                
                // 执行导出
                _exportService.Export(conversations, exportOptions);
                
                // 导出后操作
                HandlePostExport(savePath, settings);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"导出失败：{ex.Message}", "错误", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        
        /// <summary>
        /// 应用模板设置到 PandocService
        /// </summary>
        private void ApplyTemplateSettings(ExportSettings settings)
        {
            // 设置 Word 模板
            if (!string.IsNullOrWhiteSpace(settings.WordTemplatePath) && 
                File.Exists(settings.WordTemplatePath))
            {
                _pandocService.WordTemplatePath = settings.WordTemplatePath;
            }
            else
            {
                _pandocService.WordTemplatePath = null;
            }
            
            // 设置 PowerPoint 模板
            if (!string.IsNullOrWhiteSpace(settings.PowerPointTemplatePath) && 
                File.Exists(settings.PowerPointTemplatePath))
            {
                _pandocService.PowerPointTemplatePath = settings.PowerPointTemplatePath;
            }
            else
            {
                _pandocService.PowerPointTemplatePath = null;
            }
        }
        
        /// <summary>
        /// 根据设置构建导出选项
        /// </summary>
        private ExportOptions BuildExportOptions(ExportSettings settings, Conversation conversation)
        {
            // 确定导出格式
            var format = (ExportFormat)settings.DefaultExportFormat;
            
            return new ExportOptions
            {
                Format = format,
                IncludeImages = settings.IncludeImages,
                IncludeUserMessages = settings.IncludeUserMessages,
                IncludeAssistantMessages = settings.IncludeAssistantMessages,
                RenderMarkdown = settings.RenderMarkdown
            };
        }
        
        /// <summary>
        /// 确定导出路径和文件名
        /// </summary>
        private string DetermineExportPath(ExportSettings settings, Conversation conversation, ExportFormat format)
        {
            // 生成文件名
            var fileName = GenerateFileName(settings, conversation, format);
            
            // 如果设置了默认路径，使用默认路径
            if (!string.IsNullOrWhiteSpace(settings.DefaultExportPath) && 
                Directory.Exists(settings.DefaultExportPath))
            {
                return Path.Combine(settings.DefaultExportPath, fileName);
            }
            
            // 否则弹出保存对话框
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                FileName = fileName,
                Filter = GetFilterByFormat(format),
                Title = "导出对话"
            };
            
            return dialog.ShowDialog() == true ? dialog.FileName : null;
        }
        
        /// <summary>
        /// 根据模板生成文件名
        /// </summary>
        private string GenerateFileName(ExportSettings settings, Conversation conversation, ExportFormat format)
        {
            var template = settings.FileNameTemplate ?? "{title}_{date}";
            
            // 获取对话标题
            var title = conversation?.Title ?? "对话导出";
            
            // 清理标题中的非法字符
            foreach (var c in Path.GetInvalidFileNameChars())
            {
                title = title.Replace(c, '_');
            }
            
            // 替换变量
            var fileName = template
                .Replace("{title}", title)
                .Replace("{date}", DateTime.Now.ToString("yyyy-MM-dd"))
                .Replace("{time}", DateTime.Now.ToString("HH-mm-ss"))
                .Replace("{datetime}", DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"))
                .Replace("{index}", GetNextFileIndex(settings.DefaultExportPath, title).ToString("D3"));
            
            // 添加扩展名
            var extension = format switch
            {
                ExportFormat.Markdown => ".md",
                ExportFormat.PDF => ".pdf",
                ExportFormat.Word => ".docx",
                ExportFormat.PowerPoint => ".pptx",
                ExportFormat.PlainText => ".txt",
                ExportFormat.HTML => ".html",
                _ => ".md"
            };
            
            return fileName + extension;
        }
        
        /// <summary>
        /// 获取下一个可用的文件序号（避免覆盖）
        /// </summary>
        private int GetNextFileIndex(string directory, string baseName)
        {
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
                return 1;
            
            int index = 1;
            while (File.Exists(Path.Combine(directory, $"{baseName}_{index:D3}.docx")) ||
                   File.Exists(Path.Combine(directory, $"{baseName}_{index:D3}.pdf")) ||
                   File.Exists(Path.Combine(directory, $"{baseName}_{index:D3}.md")))
            {
                index++;
            }
            
            return index;
        }
        
        /// <summary>
        /// 根据格式获取文件过滤器
        /// </summary>
        private string GetFilterByFormat(ExportFormat format)
        {
            return format switch
            {
                ExportFormat.Markdown => "Markdown 文件 (*.md)|*.md|所有文件 (*.*)|*.*",
                ExportFormat.PDF => "PDF 文档 (*.pdf)|*.pdf|所有文件 (*.*)|*.*",
                ExportFormat.Word => "Word 文档 (*.docx)|*.docx|所有文件 (*.*)|*.*",
                ExportFormat.PowerPoint => "PowerPoint 演示文稿 (*.pptx)|*.pptx|所有文件 (*.*)|*.*",
                ExportFormat.PlainText => "文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*",
                ExportFormat.HTML => "HTML 文件 (*.html)|*.html|所有文件 (*.*)|*.*",
                _ => "所有文件 (*.*)|*.*"
            };
        }
        
        /// <summary>
        /// 导出后的处理（打开文件/文件夹）
        /// </summary>
        private void HandlePostExport(string filePath, ExportSettings settings)
        {
            // 检查文件是否存在
            if (!File.Exists(filePath))
                return;
            
            // 显示成功消息
            MessageBox.Show($"导出成功！\n\n文件位置：{filePath}", "成功", 
                MessageBoxButton.OK, MessageBoxImage.Information);
            
            // 自动打开文件
            if (settings.AutoOpenAfterExport)
            {
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = filePath,
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"无法打开文件：{ex.Message}", "提示", 
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            
            // 自动打开文件夹
            if (settings.AutoOpenFolder && !settings.AutoOpenAfterExport)
            {
                try
                {
                    Process.Start("explorer.exe", $"/select,\"{filePath}\"");
                }
                catch { }
            }
        }
        
        #region 快捷导出方法（供 UI 按钮调用）
        
        /// <summary>
        /// 导出为 Word
        /// </summary>
        public void ExportAsWord(Conversation conversation)
        {
            var appData = _dataService.LoadData();
            var settings = appData.ExportSettings;
            
            // 临时修改格式为 Word
            var originalFormat = settings.DefaultExportFormat;
            settings.DefaultExportFormat = (int)ExportFormat.Word;
            
            ExportConversation(conversation);
            
            // 恢复原格式
            settings.DefaultExportFormat = originalFormat;
        }
        
        /// <summary>
        /// 导出为 PDF
        /// </summary>
        public void ExportAsPDF(Conversation conversation)
        {
            var appData = _dataService.LoadData();
            var settings = appData.ExportSettings;
            
            var originalFormat = settings.DefaultExportFormat;
            settings.DefaultExportFormat = (int)ExportFormat.PDF;
            
            ExportConversation(conversation);
            
            settings.DefaultExportFormat = originalFormat;
        }
        
        /// <summary>
        /// 导出为 Markdown
        /// </summary>
        public void ExportAsMarkdown(Conversation conversation)
        {
            var appData = _dataService.LoadData();
            var settings = appData.ExportSettings;
            
            var originalFormat = settings.DefaultExportFormat;
            settings.DefaultExportFormat = (int)ExportFormat.Markdown;
            
            ExportConversation(conversation);
            
            settings.DefaultExportFormat = originalFormat;
        }
        
        #endregion
    }
}


// =========================================
// 使用示例（在 XAML 按钮事件中）
// =========================================

// 方式 1：使用默认设置导出
private void BtnExport_Click(object sender, RoutedEventArgs e)
{
    var currentConversation = GetCurrentConversation();
    viewModel.ExportConversation(currentConversation);
}

// 方式 2：直接导出为 Word
private void BtnExportWord_Click(object sender, RoutedEventArgs e)
{
    var currentConversation = GetCurrentConversation();
    viewModel.ExportAsWord(currentConversation);
}

// 方式 3：批量导出选中的对话
private void BtnBatchExport_Click(object sender, RoutedEventArgs e)
{
    var selectedConversations = GetSelectedConversations();
    viewModel.ExportConversations(selectedConversations);
}

