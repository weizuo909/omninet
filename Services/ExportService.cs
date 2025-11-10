using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using AiCallPlatform.Models;
using Markdig;
using System.Windows;

namespace AiCallPlatform.Services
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

        public ExportService()
        {
            // 配置Markdown管道，支持高级特性
            _markdownPipeline = new MarkdownPipelineBuilder()
                .UseAdvancedExtensions()
                .Build();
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
            md.AppendLine($"# 对话导出 ({conversations.Count} 个对话)");
            md.AppendLine();
            md.AppendLine($"**导出时间**：{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            md.AppendLine();
            md.AppendLine("---");
            md.AppendLine();

            for (int convIndex = 0; convIndex < conversations.Count; convIndex++)
            {
                var conversation = conversations[convIndex];

                if (convIndex > 0)
                {
                    md.AppendLine();
                    md.AppendLine();
                    md.AppendLine("==========================================");
                    md.AppendLine();
                }

                md.AppendLine($"## {conversation.Title}");
                md.AppendLine();
                md.AppendLine($"- **创建时间**：{conversation.CreatedAt:yyyy-MM-dd HH:mm:ss}");
                md.AppendLine($"- **更新时间**：{conversation.UpdatedAt:yyyy-MM-dd HH:mm:ss}");
                md.AppendLine($"- **消息数量**：{conversation.Messages.Count} 条");
                md.AppendLine();
                md.AppendLine("---");
                md.AppendLine();

                foreach (var message in conversation.Messages)
                {
                    var roleText = message.Role == MessageRole.User ? "👤 用户" : "🤖 AI助手";
                    md.AppendLine($"### {roleText} · {message.Timestamp:yyyy-MM-dd HH:mm:ss}");
                    md.AppendLine();

                    // 图片附件
                    if (message.Attachments != null && message.Attachments.Count > 0)
                    {
                        foreach (var attachment in message.Attachments)
                        {
                            if (attachment.Type == ContentType.Image)
                            {
                                md.AppendLine($"📷 *图片附件：{attachment.FileName}*");
                                md.AppendLine();
                            }
                        }
                    }

                    // 内容（保持原始Markdown格式）
                    md.AppendLine(message.Content);
                    md.AppendLine();
                    md.AppendLine("---");
                    md.AppendLine();
                }
            }

            md.AppendLine();
            md.AppendLine($"*导出时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}*  ");
            md.AppendLine($"*总计：{conversations.Count} 个对话*  ");
            md.AppendLine("*由 OMNINET（万智天网） 导出*");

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
            txt.AppendLine("========================================");
            txt.AppendLine($"  对话导出 ({conversations.Count} 个对话)");
            txt.AppendLine("========================================");
            txt.AppendLine();
            txt.AppendLine($"导出时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            txt.AppendLine();

            for (int convIndex = 0; convIndex < conversations.Count; convIndex++)
            {
                var conversation = conversations[convIndex];

                if (convIndex > 0)
                {
                    txt.AppendLine();
                    txt.AppendLine("########################################");
                    txt.AppendLine();
                }

                txt.AppendLine("========================================");
                txt.AppendLine($"  {conversation.Title}");
                txt.AppendLine("========================================");
                txt.AppendLine();
                txt.AppendLine($"创建时间：{conversation.CreatedAt:yyyy-MM-dd HH:mm:ss}");
                txt.AppendLine($"更新时间：{conversation.UpdatedAt:yyyy-MM-dd HH:mm:ss}");
                txt.AppendLine($"消息数量：{conversation.Messages.Count} 条");
                txt.AppendLine();
                txt.AppendLine("----------------------------------------");
                txt.AppendLine();

                foreach (var message in conversation.Messages)
                {
                    var roleText = message.Role == MessageRole.User ? "【用户】" : "【AI助手】";
                    txt.AppendLine($"{roleText} {message.Timestamp:yyyy-MM-dd HH:mm:ss}");
                    txt.AppendLine();

                    // 图片附件
                    if (message.Attachments != null && message.Attachments.Count > 0)
                    {
                        foreach (var attachment in message.Attachments)
                        {
                            if (attachment.Type == ContentType.Image)
                            {
                                txt.AppendLine($"[图片附件：{attachment.FileName}]");
                                txt.AppendLine();
                            }
                        }
                    }

                    // 内容（如果需要渲染Markdown，则转为纯文本）
                    string content = message.Content;
                    if (options.RenderMarkdown)
                    {
                        // 简单地移除Markdown格式符号
                        content = StripMarkdown(content);
                    }
                    txt.AppendLine(content);
                    txt.AppendLine();
                    txt.AppendLine("----------------------------------------");
                    txt.AppendLine();
                }
            }

            txt.AppendLine();
            txt.AppendLine($"导出时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            txt.AppendLine($"总计：{conversations.Count} 个对话");
            txt.AppendLine("由 OMNINET（万智天网） 导出");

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
            html.AppendLine($"        <h1 class='main-title'>对话导出 ({conversations.Count} 个对话)</h1>");
            html.AppendLine($"        <p class='export-info'>导出时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}</p>");

            foreach (var conversation in conversations)
            {
                html.AppendLine("        <div class='conversation'>");
                html.AppendLine($"            <h2 class='conv-title'>{HtmlEncode(conversation.Title)}</h2>");
                html.AppendLine("            <div class='conv-meta'>");
                html.AppendLine($"                <span>📅 创建：{conversation.CreatedAt:yyyy-MM-dd HH:mm:ss}</span>");
                html.AppendLine($"                <span>🔄 更新：{conversation.UpdatedAt:yyyy-MM-dd HH:mm:ss}</span>");
                html.AppendLine($"                <span>💬 消息：{conversation.Messages.Count} 条</span>");
                html.AppendLine("            </div>");

                foreach (var message in conversation.Messages)
                {
                    var cssClass = message.Role == MessageRole.User ? "user" : "assistant";
                    var roleIcon = message.Role == MessageRole.User ? "👤" : "🤖";
                    var roleText = message.Role == MessageRole.User ? "用户" : "AI助手";

                    html.AppendLine($"            <div class='message {cssClass}'>");
                    html.AppendLine($"                <div class='message-header'>");
                    html.AppendLine($"                    <span class='role'>{roleIcon} {roleText}</span>");
                    html.AppendLine($"                    <span class='time'>{message.Timestamp:HH:mm:ss}</span>");
                    html.AppendLine($"                </div>");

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
                                    html.AppendLine($"                    <img src='data:{mimeType};base64,{base64}' alt='{HtmlEncode(attachment.FileName)}' />");
                                    html.AppendLine($"                    <p class='image-caption'>📷 {HtmlEncode(attachment.FileName)}</p>");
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
                        contentHtml = Markdown.ToHtml(message.Content, _markdownPipeline);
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

            html.AppendLine("        <div class='footer'>");
            html.AppendLine($"            <p>导出时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}</p>");
            html.AppendLine($"            <p>总计：{conversations.Count} 个对话</p>");
            html.AppendLine("            <p>由 <strong>OMNINET（万智天网）</strong> 导出</p>");
            html.AppendLine("        </div>");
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
        .message.user {
            background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);
            color: white;
            margin-left: 60px;
            box-shadow: 0 4px 15px rgba(102, 126, 234, 0.4);
        }
        .message.assistant {
            background: #f8f9fa;
            margin-right: 60px;
            border-left: 4px solid #667eea;
            box-shadow: 0 2px 10px rgba(0, 0, 0, 0.05);
        }
        .message-header {
            display: flex;
            justify-content: space-between;
            align-items: center;
            margin-bottom: 12px;
            padding-bottom: 8px;
            border-bottom: 1px solid rgba(255, 255, 255, 0.2);
        }
        .message.assistant .message-header {
            border-bottom-color: #e0e0e0;
        }
        .role {
            font-weight: 600;
            font-size: 14px;
        }
        .time {
            font-size: 12px;
            opacity: 0.8;
        }
        .message-content {
            line-height: 1.8;
        }
        .message.user .message-content {
            color: white;
        }
        .message.assistant .message-content {
            color: #2c3e50;
        }
        .message-content h1, .message-content h2, .message-content h3,
        .message-content h4, .message-content h5, .message-content h6 {
            margin: 16px 0 8px 0;
            font-weight: 600;
        }
        .message.user .message-content h1,
        .message.user .message-content h2,
        .message.user .message-content h3 {
            color: white;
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
        .message.user .message-content code {
            background: rgba(255, 255, 255, 0.2);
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
        .message.user .message-content blockquote {
            border-left-color: rgba(255, 255, 255, 0.6);
            color: rgba(255, 255, 255, 0.9);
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
            var pdfService = new PdfExportService();
            pdfService.ExportToPDF(conversations, options);
        }

        #endregion

        #region Word导出

        /// <summary>
        /// 导出为Word格式
        /// </summary>
        private void ExportToWord(List<Conversation> conversations, ExportOptions options)
        {
            var wordService = new WordExportService();
            wordService.ExportToWord(conversations, options);
        }

        #endregion

        #region PowerPoint导出

        /// <summary>
        /// 导出为PowerPoint格式
        /// </summary>
        private void ExportToPowerPoint(List<Conversation> conversations, ExportOptions options)
        {
            var pptService = new PowerPointExportService();
            pptService.ExportToPowerPoint(conversations, options);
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

