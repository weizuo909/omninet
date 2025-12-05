using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using OMNINET.Models;
using Markdig;
using System.Windows;

namespace OMNINET.Services
{
    /// <summary>
    /// 导出格式类型
    /// </summary>
    public enum ExportFormat
    {
        PDF,
        Word,
        PowerPoint,
        Markdown,
        PlainText,
        HTML,
        ImagesOnly
    }
    
    /// <summary>
    /// 原始数据导出格式（不经过模型处理）
    /// </summary>
    public enum RawExportFormat
    {
        /// <summary>
        /// Markdown格式（保留原始格式）
        /// </summary>
        Markdown,
        
        /// <summary>
        /// 纯文本格式
        /// </summary>
        PlainText,
        
        /// <summary>
        /// JSON格式（结构化数据）
        /// </summary>
        JSON
    }

    /// <summary>
    /// 导出选项
    /// </summary>
    public class ExportOptions
    {
        /// <summary>
        /// 导出格式
        /// </summary>
        public ExportFormat Format { get; set; }

        /// <summary>
        /// 是否包含图片
        /// </summary>
        public bool IncludeImages { get; set; } = true;

        /// <summary>
        /// 是否包含AI回答
        /// </summary>
        public bool IncludeAssistantMessages { get; set; } = true;

        /// <summary>
        /// 是否包含用户问题
        /// </summary>
        public bool IncludeUserMessages { get; set; } = true;

        /// <summary>
        /// 是否渲染Markdown（适用于非Markdown格式）
        /// </summary>
        public bool RenderMarkdown { get; set; } = true;

        /// <summary>
        /// 导出文件路径（完整路径）
        /// </summary>
        public string FilePath { get; set; }

        /// <summary>
        /// 图片保存文件夹（仅图片导出时使用）
        /// </summary>
        public string ImageFolder { get; set; }
    }

    /// <summary>
    /// 专业导出服务
    /// </summary>
    public class ExportService
    {
        private readonly MarkdownPipeline _markdownPipeline;
        private readonly WordExportService _wordExportService;
        private readonly PowerPointExportService _powerPointExportService;
        private readonly PdfExportService _pdfExportService;
        
        /// <summary>
        /// 【设置模块】应用数据（用于读取导出设置）
        /// </summary>
        private AppData _appData;

        public ExportService()
        {
            // 配置Markdown管道，支持高级特性
            _markdownPipeline = new MarkdownPipelineBuilder()
                .UseAdvancedExtensions()
                .Build();
                
            // 初始化导出服务（只创建一次）
            _wordExportService = new WordExportService();
            _powerPointExportService = new PowerPointExportService();
            _pdfExportService = new PdfExportService();
        }
        
        /// <summary>
        /// 【设置模块】构造函数（使用已有的 AppData）
        /// </summary>
        public ExportService(AppData appData)
        {
            // 配置Markdown管道，支持高级特性
            _markdownPipeline = new MarkdownPipelineBuilder()
                .UseAdvancedExtensions()
                .Build();
                
            // 初始化导出服务（只创建一次）
            _wordExportService = new WordExportService();
            _powerPointExportService = new PowerPointExportService();
            _pdfExportService = new PdfExportService();
            
            _appData = appData;
            System.Diagnostics.Debug.WriteLine($"✅ [ExportService] 使用传入的 AppData 实例");
        }

        /// <summary>
        /// 预处理内容：将折叠+表格格式的参考来源转换为简单列表格式（避免Markdig解析失败）
        /// </summary>
        private string PreprocessContentForExport(string content)
        {
            if (string.IsNullOrEmpty(content)) return content;
            
            // 查找并替换参考来源的折叠+表格格式
            // 格式：<!--REF_START-->...<details>...表格...</details>...<!--REF_END-->
            var refStartTag = "<!--REF_START-->";
            var refEndTag = "<!--REF_END-->";
            
            int startIdx = content.IndexOf(refStartTag);
            if (startIdx == -1) return content;
            
            int endIdx = content.IndexOf(refEndTag, startIdx);
            if (endIdx == -1) return content;
            
            // 提取参考来源部分
            string refSection = content.Substring(startIdx, endIdx - startIdx + refEndTag.Length);
            
            // 解析表格内容并转换为简单列表
            var sb = new StringBuilder();
            sb.AppendLine("\n**📚 参考来源**\n");
            
            // 提取表格行（跳过表头）
            var lines = refSection.Split('\n');
            int rowNum = 0;
            foreach (var line in lines)
            {
                var trimmedLine = line.Trim();
                // 跳过非表格行
                if (!trimmedLine.StartsWith("|") || trimmedLine.StartsWith("|:") || trimmedLine.StartsWith("| 序号"))
                    continue;
                
                // 解析表格行: | 序号 | 文档名称 | 引用页码 | 类型 |
                var cells = trimmedLine.Split('|')
                    .Where(c => !string.IsNullOrWhiteSpace(c))
                    .Select(c => c.Trim())
                    .ToArray();
                
                if (cells.Length >= 4)
                {
                    rowNum++;
                    var docName = cells[1];
                    var pages = cells[2];
                    var docType = cells[3] != "-" ? $" `{cells[3]}`" : "";
                    sb.AppendLine($"{rowNum}. **{docName}** | {pages}{docType}");
                }
            }
            
            // 替换原内容
            return content.Substring(0, startIdx) + sb.ToString() + content.Substring(endIdx + refEndTag.Length);
        }
        
        /// <summary>
        /// 导出对话到指定格式
        /// </summary>
        public void Export(List<Conversation> conversations, ExportOptions options)
        {
            if (conversations == null || conversations.Count == 0)
            {
                throw new ArgumentException("没有对话可导出");
            }

            // 过滤对话消息
            var filteredConversations = FilterConversations(conversations, options);
            
            // 预处理：将折叠+表格格式转换为简单格式（避免Markdig解析失败）
            foreach (var conv in filteredConversations)
            {
                foreach (var msg in conv.Messages)
                {
                    msg.Content = PreprocessContentForExport(msg.Content);
                }
            }
            
            // 【设置模块】根据用户设置转换标点符号
            if (_appData?.ExportSettings != null)
            {
                var punctuationMode = (Helpers.PunctuationConverter.PunctuationMode)_appData.ExportSettings.PunctuationMode;
                if (punctuationMode != Helpers.PunctuationConverter.PunctuationMode.KeepOriginal)
                {
                    foreach (var conv in filteredConversations)
                    {
                        Helpers.PunctuationConverter.ConvertMessages(conv.Messages, punctuationMode);
                    }
                }
            }

            switch (options.Format)
            {
                case ExportFormat.PDF:
                    ExportToPDF(filteredConversations, options);
                    break;
                case ExportFormat.Word:
                    ExportToWord(filteredConversations, options);
                    break;
                case ExportFormat.PowerPoint:
                    ExportToPowerPoint(filteredConversations, options);
                    break;
                case ExportFormat.Markdown:
                    ExportToMarkdown(filteredConversations, options);
                    break;
                case ExportFormat.PlainText:
                    ExportToPlainText(filteredConversations, options);
                    break;
                case ExportFormat.HTML:
                    ExportToHTML(filteredConversations, options);
                    break;
                case ExportFormat.ImagesOnly:
                    ExportImagesOnly(filteredConversations, options);
                    break;
                default:
                    throw new NotSupportedException($"不支持的导出格式: {options.Format}");
            }
        }

        /// <summary>
        /// 根据选项过滤对话
        /// </summary>
        private List<Conversation> FilterConversations(List<Conversation> conversations, ExportOptions options)
        {
            var filtered = new List<Conversation>();

            foreach (var conv in conversations)
            {
                var filteredConv = new Conversation
                {
                    Id = conv.Id,
                    Title = conv.Title,
                    GroupId = conv.GroupId,
                    CreatedAt = conv.CreatedAt,
                    UpdatedAt = conv.UpdatedAt,
                    ApiConfigId = conv.ApiConfigId,
                    Messages = new List<Message>()
                };

                foreach (var msg in conv.Messages)
                {
                    // 根据选项过滤消息
                    if (msg.Role == MessageRole.User && !options.IncludeUserMessages)
                        continue;
                    if (msg.Role == MessageRole.Assistant && !options.IncludeAssistantMessages)
                        continue;

                    var filteredMsg = new Message
                    {
                        Id = msg.Id,
                        Role = msg.Role,
                        Content = msg.Content,
                        Timestamp = msg.Timestamp,
                        Attachments = new List<MessageAttachment>()
                    };

                    // 过滤图片附件
                    if (options.IncludeImages && msg.Attachments != null)
                    {
                        filteredMsg.Attachments = msg.Attachments
                            .Where(a => a.Type == ContentType.Image)
                            .ToList();
                    }

                    filteredConv.Messages.Add(filteredMsg);
                }

                if (filteredConv.Messages.Count > 0)
                {
                    filtered.Add(filteredConv);
                }
            }

            return filtered;
        }

        #region Markdown导出

        /// <summary>
        /// 导出为Markdown格式
        /// </summary>
        private void ExportToMarkdown(List<Conversation> conversations, ExportOptions options)
        {
            var md = new StringBuilder();

            for (int convIndex = 0; convIndex < conversations.Count; convIndex++)
            {
                var conversation = conversations[convIndex];

                if (convIndex > 0)
                {
                    md.AppendLine();
                    md.AppendLine();
                    md.AppendLine("---");
                    md.AppendLine();
                }

                // 不添加标题，直接显示内容

                foreach (var message in conversation.Messages)
                {
                    // 不显示角色标记，直接显示内容

                    // 图片在内容中自然显示，不额外标记

                    // 内容（保持原始Markdown格式）
                    md.AppendLine(message.Content);
                    md.AppendLine();
                }
            }

            File.WriteAllText(options.FilePath, md.ToString(), Encoding.UTF8);
        }

        #endregion

        #region 纯文本导出

        /// <summary>
        /// 导出为纯文本格式
        /// </summary>
        private void ExportToPlainText(List<Conversation> conversations, ExportOptions options)
        {
            var txt = new StringBuilder();

            for (int convIndex = 0; convIndex < conversations.Count; convIndex++)
            {
                var conversation = conversations[convIndex];

                if (convIndex > 0)
                {
                    txt.AppendLine();
                    txt.AppendLine("========================================");
                    txt.AppendLine();
                }

                // 不添加标题，直接显示内容

                foreach (var message in conversation.Messages)
                {
                    // 不显示角色标记，直接显示内容

                    // 图片在内容中自然显示，不额外标记

                    // 内容（如果需要渲染Markdown，则转为纯文本）
                    string content = message.Content;
                    if (options.RenderMarkdown)
                    {
                        // 简单地移除Markdown格式符号
                        content = StripMarkdown(content);
                    }
                    txt.AppendLine(content);
                    txt.AppendLine();
                }
            }

            File.WriteAllText(options.FilePath, txt.ToString(), Encoding.UTF8);
        }

        /// <summary>
        /// 简单移除Markdown格式符号
        /// </summary>
        private string StripMarkdown(string markdown)
        {
            if (string.IsNullOrEmpty(markdown))
                return markdown;

            // 简单的Markdown移除逻辑
            var text = markdown;
            // 移除标题符号
            text = System.Text.RegularExpressions.Regex.Replace(text, @"^#{1,6}\s+", "", System.Text.RegularExpressions.RegexOptions.Multiline);
            // 移除加粗
            text = System.Text.RegularExpressions.Regex.Replace(text, @"\*\*(.+?)\*\*", "$1");
            // 移除斜体
            text = System.Text.RegularExpressions.Regex.Replace(text, @"\*(.+?)\*", "$1");
            // 移除代码块
            text = System.Text.RegularExpressions.Regex.Replace(text, @"```[\s\S]*?```", "[代码块]");
            // 移除行内代码
            text = System.Text.RegularExpressions.Regex.Replace(text, @"`(.+?)`", "$1");
            // 移除链接
            text = System.Text.RegularExpressions.Regex.Replace(text, @"\[(.+?)\]\(.+?\)", "$1");
            
            return text;
        }

        #endregion

        #region HTML导出

        /// <summary>
        /// 导出为HTML格式
        /// </summary>
        private void ExportToHTML(List<Conversation> conversations, ExportOptions options)
        {
            var html = new StringBuilder();
            html.AppendLine("<!DOCTYPE html>");
            html.AppendLine("<html lang='zh-CN'>");
            html.AppendLine("<head>");
            html.AppendLine("    <meta charset='UTF-8'>");
            html.AppendLine("    <meta name='viewport' content='width=device-width, initial-scale=1.0'>");
            html.AppendLine($"    <title>对话导出 - {DateTime.Now:yyyy-MM-dd}</title>");
            html.AppendLine("    <style>");
            html.AppendLine(GetHTMLStyles());
            html.AppendLine("    </style>");
            html.AppendLine("</head>");
            html.AppendLine("<body>");
            html.AppendLine("    <div class='container'>");

            foreach (var conversation in conversations)
            {
                html.AppendLine("        <div class='conversation'>");
                // 不添加标题

                foreach (var message in conversation.Messages)
                {
                    html.AppendLine($"            <div class='message'>");

                    // 图片
                    if (options.IncludeImages && message.Attachments != null && message.Attachments.Count > 0)
                    {
                        foreach (var attachment in message.Attachments)
                        {
                            if (attachment.Type == ContentType.Image && File.Exists(attachment.FilePath))
                            {
                                try
                                {
                                    var imageBytes = File.ReadAllBytes(attachment.FilePath);
                                    var base64 = Convert.ToBase64String(imageBytes);
                                    var ext = Path.GetExtension(attachment.FilePath).ToLower();
                                    var mimeType = ext == ".png" ? "image/png" : 
                                                   ext == ".gif" ? "image/gif" : 
                                                   ext == ".webp" ? "image/webp" : "image/jpeg";
                                    html.AppendLine($"                <div class='image-container'>");
                                    html.AppendLine($"                    <img src='data:{mimeType};base64,{base64}' alt='' />");
                                    html.AppendLine($"                </div>");
                                }
                                catch { }
                            }
                        }
                    }

                    // 消息内容（渲染Markdown为HTML）
                    string contentHtml;
                    if (options.RenderMarkdown && !string.IsNullOrEmpty(message.Content))
                    {
                        try
                        {
                            contentHtml = Markdown.ToHtml(message.Content, _markdownPipeline);
                        }
                        catch (ArgumentException)
                        {
                            // Markdig 解析失败（如嵌套过深），回退到纯文本
                            contentHtml = $"<p>{HtmlEncode(message.Content)}</p>";
                        }
                    }
                    else
                    {
                        contentHtml = $"<p>{HtmlEncode(message.Content)}</p>";
                    }

                    html.AppendLine($"                <div class='message-content'>");
                    html.AppendLine($"                    {contentHtml}");
                    html.AppendLine($"                </div>");
                    html.AppendLine($"            </div>");
                }

                html.AppendLine("        </div>");
            }

            html.AppendLine("    </div>");
            html.AppendLine("</body>");
            html.AppendLine("</html>");

            File.WriteAllText(options.FilePath, html.ToString(), Encoding.UTF8);
        }

        /// <summary>
        /// 获取HTML样式
        /// </summary>
        private string GetHTMLStyles()
        {
            return @"
        * { margin: 0; padding: 0; box-sizing: border-box; }
        body {
            font-family: 'Segoe UI', 'Microsoft YaHei', 'PingFang SC', 'Helvetica Neue', Arial, sans-serif;
            line-height: 1.8;
            color: #333;
            background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);
            padding: 20px;
        }
        .container {
            max-width: 900px;
            margin: 0 auto;
            background: white;
            border-radius: 16px;
            box-shadow: 0 20px 60px rgba(0, 0, 0, 0.3);
            padding: 40px;
        }
        .main-title {
            font-size: 32px;
            color: #2c3e50;
            text-align: center;
            margin-bottom: 15px;
            font-weight: 700;
            background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);
            -webkit-background-clip: text;
            -webkit-text-fill-color: transparent;
            background-clip: text;
        }
        .export-info {
            text-align: center;
            color: #7f8c8d;
            font-size: 14px;
            margin-bottom: 40px;
        }
        .conversation {
            margin-bottom: 50px;
            padding-bottom: 40px;
            border-bottom: 3px solid #ecf0f1;
        }
        .conversation:last-child {
            border-bottom: none;
        }
        .conv-title {
            font-size: 26px;
            color: #34495e;
            margin-bottom: 12px;
            font-weight: 600;
        }
        .conv-meta {
            display: flex;
            gap: 20px;
            flex-wrap: wrap;
            font-size: 13px;
            color: #95a5a6;
            margin-bottom: 25px;
            padding: 12px;
            background: #f8f9fa;
            border-radius: 8px;
        }
        .message {
            margin: 20px 0;
            padding: 20px;
            border-radius: 12px;
            animation: fadeIn 0.3s ease-in;
        }
        @keyframes fadeIn {
            from { opacity: 0; transform: translateY(10px); }
            to { opacity: 1; transform: translateY(0); }
        }
        .message {
            background: #ffffff;
            margin: 0;
            box-shadow: none;
            border: none;
        }
        .message-content {
            line-height: 1.8;
            color: #2c3e50;
        }
        .message-content h1, .message-content h2, .message-content h3,
        .message-content h4, .message-content h5, .message-content h6 {
            margin: 16px 0 8px 0;
            font-weight: 600;
            color: #2c3e50;
        }
        .message-content p {
            margin: 8px 0;
        }
        .message-content code {
            background: rgba(0, 0, 0, 0.05);
            padding: 2px 6px;
            border-radius: 4px;
            font-family: 'Consolas', 'Monaco', monospace;
            font-size: 0.9em;
        }
        .message-content pre {
            background: #2c3e50;
            color: #ecf0f1;
            padding: 16px;
            border-radius: 8px;
            overflow-x: auto;
            margin: 12px 0;
        }
        .message-content pre code {
            background: none;
            padding: 0;
            color: #ecf0f1;
        }
        .message-content ul, .message-content ol {
            margin: 12px 0;
            padding-left: 24px;
        }
        .message-content li {
            margin: 6px 0;
        }
        .message-content blockquote {
            border-left: 4px solid #667eea;
            padding-left: 16px;
            margin: 12px 0;
            color: #7f8c8d;
            font-style: italic;
        }
        .image-container {
            margin: 15px 0;
            text-align: center;
        }
        .image-container img {
            max-width: 100%;
            border-radius: 8px;
            box-shadow: 0 4px 12px rgba(0, 0, 0, 0.15);
        }
        .image-caption {
            margin-top: 8px;
            font-size: 12px;
            opacity: 0.7;
        }
        .footer {
            margin-top: 50px;
            padding-top: 30px;
            border-top: 2px solid #ecf0f1;
            text-align: center;
            color: #7f8c8d;
            font-size: 13px;
        }
        .footer p {
            margin: 6px 0;
        }
        .footer strong {
            background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);
            -webkit-background-clip: text;
            -webkit-text-fill-color: transparent;
            background-clip: text;
        }
        @media print {
            body { background: white; padding: 0; }
            .container { box-shadow: none; }
        }
";
        }

        #endregion

        #region 仅导出图片

        /// <summary>
        /// 仅导出图片
        /// </summary>
        private void ExportImagesOnly(List<Conversation> conversations, ExportOptions options)
        {
            if (string.IsNullOrEmpty(options.ImageFolder))
            {
                throw new ArgumentException("图片保存文件夹不能为空");
            }

            Directory.CreateDirectory(options.ImageFolder);
            int imageCount = 0;

            foreach (var conversation in conversations)
            {
                foreach (var message in conversation.Messages)
                {
                    if (message.Attachments != null)
                    {
                        foreach (var attachment in message.Attachments)
                        {
                            if (attachment.Type == ContentType.Image && File.Exists(attachment.FilePath))
                            {
                                try
                                {
                                    var destFileName = $"{SanitizeFileName(conversation.Title)}_{message.Timestamp:yyyyMMdd_HHmmss}_{attachment.FileName}";
                                    var destPath = Path.Combine(options.ImageFolder, destFileName);
                                    File.Copy(attachment.FilePath, destPath, true);
                                    imageCount++;
                                }
                                catch { }
                            }
                        }
                    }
                }
            }
        }

        #endregion

        #region PDF导出

        /// <summary>
        /// 导出为PDF格式
        /// </summary>
        private void ExportToPDF(List<Conversation> conversations, ExportOptions options)
        {
            _pdfExportService.ExportToPDF(conversations, options);
        }

        #endregion

        #region Word导出

        /// <summary>
        /// 导出为Word格式
        /// </summary>
        private void ExportToWord(List<Conversation> conversations, ExportOptions options)
        {
            // 【设置模块】从 AppData 读取并设置 Word 模板路径
            if (_appData?.ExportSettings != null && !string.IsNullOrWhiteSpace(_appData.ExportSettings.WordTemplatePath))
            {
                _wordExportService.WordTemplatePath = _appData.ExportSettings.WordTemplatePath;
                System.Diagnostics.Debug.WriteLine($"✅ [ExportService] 应用 Word 模板: {_appData.ExportSettings.WordTemplatePath}");
            }
            else
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ [ExportService] Word 模板未设置，将使用 Pandoc 默认样式");
            }
            
            _wordExportService.ExportToWord(conversations, options);
        }

        #endregion

        #region PowerPoint导出

        /// <summary>
        /// 导出为PowerPoint格式
        /// </summary>
        private void ExportToPowerPoint(List<Conversation> conversations, ExportOptions options)
        {
            // 【设置模块】从 AppData 读取并设置 PowerPoint 模板路径
            if (_appData?.ExportSettings != null && !string.IsNullOrWhiteSpace(_appData.ExportSettings.PowerPointTemplatePath))
            {
                _powerPointExportService.PowerPointTemplatePath = _appData.ExportSettings.PowerPointTemplatePath;
                System.Diagnostics.Debug.WriteLine($"✅ [ExportService] 应用 PowerPoint 模板: {_appData.ExportSettings.PowerPointTemplatePath}");
            }
            else
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ [ExportService] PowerPoint 模板未设置，将使用 Pandoc 默认样式");
            }
            
            _powerPointExportService.ExportToPowerPoint(conversations, options);
        }

        #endregion

        #region 原始数据导出（不经过模型处理）

        /// <summary>
        /// 导出对话的完整原始数据（100% 原文，不经过任何模型处理）
        /// 
        /// 该方法用于：
        /// - 用户需要备份完整对话历史
        /// - 用户请求"把我发给你的所有数据完整给我"时调用
        /// - 需要精确还原每一条消息的场景
        /// </summary>
        /// <param name="conversation">要导出的对话</param>
        /// <param name="format">导出格式</param>
        /// <returns>导出的内容字符串</returns>
        public string ExportConversationRaw(Conversation conversation, RawExportFormat format = RawExportFormat.Markdown)
        {
            if (conversation == null || conversation.Messages == null || conversation.Messages.Count == 0)
            {
                return "（无消息记录）";
            }

            var sb = new StringBuilder();

            switch (format)
            {
                case RawExportFormat.Markdown:
                    ExportRawAsMarkdown(conversation, sb);
                    break;
                case RawExportFormat.PlainText:
                    ExportRawAsPlainText(conversation, sb);
                    break;
                case RawExportFormat.JSON:
                    return ExportRawAsJSON(conversation);
                default:
                    ExportRawAsMarkdown(conversation, sb);
                    break;
            }

            return sb.ToString();
        }

        /// <summary>
        /// 批量导出多个对话的原始数据
        /// </summary>
        public string ExportConversationsRaw(List<Conversation> conversations, RawExportFormat format = RawExportFormat.Markdown)
        {
            if (conversations == null || conversations.Count == 0)
            {
                return "（无对话记录）";
            }

            var sb = new StringBuilder();

            for (int i = 0; i < conversations.Count; i++)
            {
                var conv = conversations[i];
                
                if (i > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("════════════════════════════════════════════════════════════");
                    sb.AppendLine();
                }

                sb.AppendLine($"# 对话: {conv.Title}");
                sb.AppendLine($"创建时间: {conv.CreatedAt:yyyy-MM-dd HH:mm:ss}");
                sb.AppendLine($"更新时间: {conv.UpdatedAt:yyyy-MM-dd HH:mm:ss}");
                sb.AppendLine($"消息数量: {conv.Messages?.Count ?? 0}");
                sb.AppendLine();
                sb.AppendLine("---");
                sb.AppendLine();

                sb.Append(ExportConversationRaw(conv, format));
            }

            return sb.ToString();
        }

        private void ExportRawAsMarkdown(Conversation conversation, StringBuilder sb)
        {
            int msgIndex = 0;
            foreach (var msg in conversation.Messages)
            {
                if (string.IsNullOrWhiteSpace(msg.Content))
                {
                    msgIndex++;
                    continue;
                }

                // 角色标记
                string roleEmoji = msg.Role == MessageRole.User ? "👤" : "🤖";
                string roleName = msg.Role == MessageRole.User ? "用户" : "AI助手";

                sb.AppendLine($"### {roleEmoji} {roleName} ({msg.Timestamp:MM-dd HH:mm:ss})");
                sb.AppendLine();

                // 如果有图片附件，标记出来
                if (msg.Attachments != null && msg.Attachments.Count > 0)
                {
                    var images = msg.Attachments.Where(a => a.Type == ContentType.Image).ToList();
                    if (images.Count > 0)
                    {
                        sb.AppendLine($"*[包含 {images.Count} 张图片]*");
                        sb.AppendLine();
                    }
                }

                // 原始消息内容（完全不处理，保持原样）
                sb.AppendLine(msg.Content);
                sb.AppendLine();

                msgIndex++;
            }
        }

        private void ExportRawAsPlainText(Conversation conversation, StringBuilder sb)
        {
            int msgIndex = 0;
            foreach (var msg in conversation.Messages)
            {
                if (string.IsNullOrWhiteSpace(msg.Content))
                {
                    msgIndex++;
                    continue;
                }

                string roleName = msg.Role == MessageRole.User ? "[用户]" : "[AI助手]";

                sb.AppendLine($"{roleName} {msg.Timestamp:yyyy-MM-dd HH:mm:ss}");
                sb.AppendLine("----------------------------------------");

                // 如果有图片附件
                if (msg.Attachments != null && msg.Attachments.Count > 0)
                {
                    var images = msg.Attachments.Where(a => a.Type == ContentType.Image).ToList();
                    if (images.Count > 0)
                    {
                        sb.AppendLine($"[包含 {images.Count} 张图片]");
                    }
                }

                // 原始消息内容
                sb.AppendLine(msg.Content);
                sb.AppendLine();

                msgIndex++;
            }
        }

        private string ExportRawAsJSON(Conversation conversation)
        {
            try
            {
                var exportData = new
                {
                    conversation.Id,
                    conversation.Title,
                    conversation.CreatedAt,
                    conversation.UpdatedAt,
                    MessageCount = conversation.Messages?.Count ?? 0,
                    Messages = conversation.Messages?.Select(m => new
                    {
                        m.Id,
                        Role = m.Role.ToString(),
                        m.Content,
                        m.Timestamp,
                        AttachmentCount = m.Attachments?.Count ?? 0,
                        Attachments = m.Attachments?.Select(a => new
                        {
                            a.FileName,
                            Type = a.Type.ToString(),
                            a.FileSize
                        })
                    })
                };

                return Newtonsoft.Json.JsonConvert.SerializeObject(exportData, Newtonsoft.Json.Formatting.Indented);
            }
            catch (Exception ex)
            {
                return $"{{\"error\": \"{ex.Message}\"}}";
            }
        }

        #endregion

        #region 辅助方法

        /// <summary>
        /// HTML编码
        /// </summary>
        private string HtmlEncode(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            return text.Replace("&", "&amp;")
                      .Replace("<", "&lt;")
                      .Replace(">", "&gt;")
                      .Replace("\"", "&quot;")
                      .Replace("'", "&#39;");
        }

        /// <summary>
        /// 清理文件名中的非法字符
        /// </summary>
        private string SanitizeFileName(string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
                return "unnamed";

            foreach (var c in Path.GetInvalidFileNameChars())
            {
                fileName = fileName.Replace(c, '_');
            }
            return fileName;
        }

        #endregion
    }
}

