using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using AiCallPlatform.Models;
using Markdig;
using PuppeteerSharp;
using PuppeteerSharp.Media;

// 注意：需要安装 PuppeteerSharp NuGet包
// Install-Package PuppeteerSharp
namespace AiCallPlatform.Services
{
    /// <summary>
    /// PDF导出服务
    /// 使用PuppeteerSharp（Chrome Headless）生成真正的高质量PDF文档
    /// </summary>
    public class PdfExportService
    {
        private readonly MarkdownPipeline _markdownPipeline;

        public PdfExportService()
        {
            _markdownPipeline = new MarkdownPipelineBuilder()
                .UseAdvancedExtensions()
                .Build();
        }

        /// <summary>
        /// 导出对话为真正的PDF文档
        /// 使用Chrome Headless直接生成高质量PDF
        /// </summary>
        public void ExportToPDF(List<Conversation> conversations, ExportOptions options)
        {
            try
            {
                // 异步方法需要同步调用
                ExportToPDFAsync(conversations, options).Wait();
            }
            catch (Exception ex)
            {
                throw new Exception($"导出PDF失败: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// 异步导出PDF
        /// </summary>
        private async Task ExportToPDFAsync(List<Conversation> conversations, ExportOptions options)
        {
            // 1. 生成优化的HTML内容
            var htmlContent = GeneratePrintablePDF_HTML(conversations, options);

            // 2. 创建临时HTML文件
            var tempHtmlPath = Path.GetTempFileName() + ".html";
            File.WriteAllText(tempHtmlPath, htmlContent, Encoding.UTF8);

            try
            {
                // 3. 下载Chromium（首次使用时）
                var browserFetcher = new BrowserFetcher();
                await browserFetcher.DownloadAsync();

                // 4. 启动浏览器
                var browser = await Puppeteer.LaunchAsync(new LaunchOptions
                {
                    Headless = true,
                    Args = new[] { "--no-sandbox", "--disable-setuid-sandbox" }
                });

                // 5. 打开页面
                var page = await browser.NewPageAsync();
                await page.GoToAsync($"file:///{tempHtmlPath.Replace("\\", "/")}");

                // 6. 生成PDF
                await page.PdfAsync(options.FilePath, new PdfOptions
                {
                    Format = PaperFormat.A4,
                    PrintBackground = true,
                    MarginOptions = new MarginOptions
                    {
                        Top = "20mm",
                        Right = "15mm",
                        Bottom = "20mm",
                        Left = "15mm"
                    },
                    DisplayHeaderFooter = true,
                    HeaderTemplate = "<div style='font-size: 9px; width: 100%; text-align: center; color: #999;'></div>",
                    FooterTemplate = @"
                        <div style='font-size: 9px; width: 100%; padding: 0 15mm; display: flex; justify-content: space-between; color: #95a5a6; border-top: 1px solid #ecf0f1; padding-top: 5mm;'>
                            <span>OMNINET · 万智天网</span>
                            <span class='pageNumber'></span>
                            <span class='date'></span>
                        </div>
                    ",
                    PreferCSSPageSize = false
                });

                // 7. 关闭浏览器
                await browser.CloseAsync();
            }
            finally
            {
                // 8. 清理临时文件
                try
                {
                    if (File.Exists(tempHtmlPath))
                        File.Delete(tempHtmlPath);
                }
                catch { }
            }
        }


        /// <summary>
        /// 生成适合打印为PDF的HTML文档
        /// </summary>
        private string GeneratePrintablePDF_HTML(List<Conversation> conversations, ExportOptions options)
        {
            var html = new StringBuilder();

            html.AppendLine("<!DOCTYPE html>");
            html.AppendLine("<html lang='zh-CN'>");
            html.AppendLine("<head>");
            html.AppendLine("    <meta charset='UTF-8'>");
            html.AppendLine("    <meta name='viewport' content='width=device-width, initial-scale=1.0'>");
            html.AppendLine("    <title>AI对话导出 - PDF格式</title>");
            html.AppendLine("    <style>");
            html.AppendLine(GetPDFStyles());
            html.AppendLine("    </style>");
            html.AppendLine("</head>");
            html.AppendLine("<body>");

            // 封面页
            html.AppendLine("<div class='page cover-page'>");
            html.AppendLine("    <div class='cover-content'>");
            html.AppendLine("        <div class='cover-logo'>🤖</div>");
            html.AppendLine("        <h1 class='cover-title'>AI 对话导出文档</h1>");
            html.AppendLine($"        <p class='cover-subtitle'>共 {conversations.Count} 个对话</p>");
            html.AppendLine($"        <p class='cover-subtitle'>共 {conversations.Sum(c => c.Messages.Count)} 条消息</p>");
            html.AppendLine($"        <div class='cover-meta'>");
            html.AppendLine($"            <p>导出时间：{DateTime.Now:yyyy年MM月dd日 HH:mm:ss}</p>");
            html.AppendLine($"            <p>OMNINET · 万智天网</p>");
            html.AppendLine($"        </div>");
            html.AppendLine("    </div>");
            html.AppendLine("</div>");

            // 目录页
            html.AppendLine("<div class='page toc-page'>");
            html.AppendLine("    <h2 class='toc-title'>📋 目录</h2>");
            html.AppendLine("    <div class='toc-content'>");
            html.AppendLine("        <table class='toc-table'>");
            
            for (int i = 0; i < conversations.Count; i++)
            {
                var conv = conversations[i];
                html.AppendLine("            <tr>");
                html.AppendLine($"                <td class='toc-number'>{i + 1}</td>");
                html.AppendLine($"                <td class='toc-title-text'>{HtmlEncode(conv.Title)}</td>");
                html.AppendLine($"                <td class='toc-dots'>...........................</td>");
                html.AppendLine($"                <td class='toc-page-num'>{i + 3}</td>");
                html.AppendLine("            </tr>");
            }
            
            html.AppendLine("        </table>");
            html.AppendLine("    </div>");
            html.AppendLine("</div>");

            // 对话内容页 - 改进版：支持跨页，每页显示对话标题
            for (int convIndex = 0; convIndex < conversations.Count; convIndex++)
            {
                var conversation = conversations[convIndex];
                
                // 每个对话开始一个新的section（不是page），允许自然分页
                html.AppendLine($"<div class='conversation-section' data-conversation-title='{HtmlEncode(conversation.Title)}'>");
                
                // 对话标题和元数据（作为第一页的标题）
                html.AppendLine("    <div class='conversation-header'>");
                html.AppendLine($"        <h2 class='conversation-title'>{HtmlEncode(conversation.Title)}</h2>");
                html.AppendLine("        <div class='conversation-meta'>");
                html.AppendLine($"            <span>📅 {conversation.CreatedAt:yyyy-MM-dd HH:mm}</span>");
                html.AppendLine($"            <span>🔄 {conversation.UpdatedAt:yyyy-MM-dd HH:mm}</span>");
                html.AppendLine($"            <span>💬 {conversation.Messages.Count} 条消息</span>");
                html.AppendLine("        </div>");
                html.AppendLine("    </div>");

                // 消息列表
                foreach (var message in conversation.Messages)
                {
                    var messageClass = message.Role == MessageRole.User ? "user-message" : "ai-message";
                    var roleIcon = message.Role == MessageRole.User ? "👤" : "🤖";
                    var roleText = message.Role == MessageRole.User ? "用户" : "AI助手";

                    html.AppendLine($"    <div class='message {messageClass}'>");
                    html.AppendLine($"        <div class='message-header'>");
                    html.AppendLine($"            <span class='message-role'>{roleIcon} {roleText}</span>");
                    html.AppendLine($"            <span class='message-time'>{message.Timestamp:yyyy-MM-dd HH:mm:ss}</span>");
                    html.AppendLine($"        </div>");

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
                                                   ext == ".gif" ? "image/gif" : "image/jpeg";
                                    html.AppendLine($"        <div class='message-image'>");
                                    html.AppendLine($"            <img src='data:{mimeType};base64,{base64}' alt='{HtmlEncode(attachment.FileName)}' />");
                                    html.AppendLine($"            <p class='image-caption'>📷 {HtmlEncode(attachment.FileName)}</p>");
                                    html.AppendLine($"        </div>");
                                }
                                catch { }
                            }
                        }
                    }

                    // 消息内容
                    html.AppendLine($"        <div class='message-content'>");
                    if (options.RenderMarkdown && !string.IsNullOrEmpty(message.Content))
                    {
                        var renderedHtml = Markdown.ToHtml(message.Content, _markdownPipeline);
                        html.AppendLine($"            {renderedHtml}");
                    }
                    else
                    {
                        html.AppendLine($"            <p>{HtmlEncode(message.Content).Replace("\n", "<br/>")}</p>");
                    }
                    html.AppendLine($"        </div>");
                    html.AppendLine($"    </div>");
                }

                html.AppendLine("</div>");
                
                // 每个对话后强制分页（下一个对话从新页开始）
                if (convIndex < conversations.Count - 1)
                {
                    html.AppendLine("<div style='page-break-after: always;'></div>");
                }
            }

            html.AppendLine("</body>");
            html.AppendLine("</html>");

            return html.ToString();
        }

        /// <summary>
        /// PDF打印样式
        /// </summary>
        private string GetPDFStyles()
        {
            return @"
* { margin: 0; padding: 0; box-sizing: border-box; }
@page {
    size: A4;
    margin: 20mm 15mm;
}
body {
    font-family: 'Microsoft YaHei', 'Segoe UI', 'PingFang SC', Arial, sans-serif;
    line-height: 1.7;
    color: #2c3e50;
    background: white;
    counter-reset: page;
}
@media print {
    body {
        margin: 0;
        padding: 0;
    }
    .print-instruction-page {
        display: none;
    }
}
/* 封面页 */
.cover-page {
    display: flex;
    align-items: center;
    justify-content: center;
    background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);
    color: white;
    min-height: 257mm; /* A4高度减去上下边距 (297mm - 40mm) */
    width: 100%;
    page-break-after: always;
    border-radius: 8px;
    margin: 0;
    padding: 40px;
}
.cover-content {
    text-align: center;
    max-width: 600px;
}
.cover-logo {
    font-size: 80px;
    margin-bottom: 30px;
}
.cover-title {
    font-size: 48px;
    font-weight: 700;
    margin-bottom: 20px;
    letter-spacing: 2px;
}
.cover-subtitle {
    font-size: 20px;
    margin-bottom: 15px;
    opacity: 0.9;
}
.cover-meta {
    font-size: 16px;
    opacity: 0.8;
    margin-top: 60px;
}
.cover-meta p {
    margin: 8px 0;
}
/* 目录页 */
.toc-page {
    width: 100%;
    min-height: 257mm; /* 内容区域高度 */
    page-break-after: always;
    background: white;
}
.toc-title {
    font-size: 32px;
    font-weight: 700;
    color: #2c3e50;
    margin-bottom: 30px;
    border-bottom: 3px solid #667eea;
    padding-bottom: 15px;
}
.toc-content {
    background: white;
}
.toc-table {
    width: 100%;
    border-collapse: collapse;
}
.toc-table tr {
    border-bottom: 1px solid #ecf0f1;
}
.toc-table td {
    padding: 12px 0;
    vertical-align: middle;
}
.toc-number {
    width: 40px;
    font-weight: 600;
    color: #667eea;
    font-size: 18px;
}
.toc-title-text {
    font-size: 14px;
    color: #2c3e50;
}
.toc-dots {
    color: #bdc3c7;
    overflow: hidden;
}
.toc-page-num {
    width: 40px;
    text-align: right;
    font-weight: 600;
    color: #7f8c8d;
}
/* 对话内容区域 - 新布局 */
.conversation-section {
    width: 100%;
    background: white;
    page-break-before: always;
}
.conversation-section:first-of-type {
    page-break-before: auto;
}
.conversation-header {
    padding: 0 0 20px 0;
    border-bottom: 3px solid #667eea;
    margin-bottom: 30px;
    background: white;
    page-break-after: avoid;
}
.conversation-title {
    font-size: 26px;
    font-weight: 700;
    color: #2c3e50;
    margin-bottom: 10px;
}
.conversation-meta {
    display: flex;
    gap: 20px;
    font-size: 12px;
    color: #7f8c8d;
    flex-wrap: wrap;
}
.message {
    margin-bottom: 25px;
    padding: 15px;
    border-radius: 8px;
    /* 移除page-break-inside: avoid，允许长消息跨页 */
    /* 但保持小消息不跨页的体验 */
}
.message.short-message {
    page-break-inside: avoid;
    break-inside: avoid;
}
.user-message {
    background: #e3f2fd;
    border-left: 4px solid #2196f3;
}
.ai-message {
    background: #f5f5f5;
    border-left: 4px solid #667eea;
}
.message-header {
    display: flex;
    justify-content: space-between;
    margin-bottom: 10px;
    padding-bottom: 8px;
    border-bottom: 1px solid rgba(0, 0, 0, 0.1);
}
.message-role {
    font-weight: 600;
    font-size: 13px;
    color: #2c3e50;
}
.message-time {
    font-size: 11px;
    color: #95a5a6;
}
.message-image {
    margin: 20px 0;
    padding: 15px;
    text-align: center;
    page-break-inside: avoid;
    break-inside: avoid;
    background: #fafafa;
    border: 1px solid #e0e0e0;
    border-radius: 8px;
    page-break-before: auto;
    page-break-after: auto;
}
.message-image img {
    max-width: 100%;
    max-height: 200px; /* 减小高度，避免跨页 */
    border-radius: 4px;
    box-shadow: 0 2px 8px rgba(0, 0, 0, 0.1);
    display: block;
    margin: 0 auto;
}
.image-caption {
    margin-top: 10px;
    font-size: 11px;
    color: #7f8c8d;
    font-style: italic;
}
.message-content {
    font-size: 12px;
    line-height: 1.8;
    color: #2c3e50;
}
.message-content h1,
.message-content h2,
.message-content h3,
.message-content h4,
.message-content h5,
.message-content h6 {
    margin: 20px 0 12px 0;
    font-weight: 600;
    page-break-after: avoid;
    break-after: avoid;
    page-break-inside: avoid;
    break-inside: avoid;
}
.message-content h1 { 
    font-size: 18px; 
    color: #2c3e50;
    border-bottom: 2px solid #667eea;
    padding-bottom: 8px;
    margin-top: 25px;
}
.message-content h2 { 
    font-size: 16px; 
    color: #34495e;
    margin-top: 22px;
}
.message-content h3 { 
    font-size: 14px; 
    color: #34495e;
    margin-top: 20px;
}
.message-content h4 { 
    font-size: 13px;
    margin-top: 18px;
}
.message-content h5 { 
    font-size: 12px;
    margin-top: 16px;
}
.message-content h6 { 
    font-size: 12px;
    margin-top: 16px;
}
.message-content p {
    margin: 12px 0;
    orphans: 3;
    widows: 3;
    line-height: 1.8;
}
.message-content code {
    background: #f8f9fa;
    padding: 2px 6px;
    border-radius: 3px;
    font-family: 'Consolas', 'Monaco', monospace;
    font-size: 11px;
    color: #e83e8c;
}
.message-content pre {
    background: #2c3e50;
    color: #ecf0f1;
    padding: 12px;
    border-radius: 4px;
    overflow-x: auto;
    margin: 15px 0;
    font-size: 10px;
    line-height: 1.5;
    max-height: 180mm; /* 限制最大高度，避免超出页面 */
    overflow-y: auto;
}
.message-content pre.short-code {
    page-break-inside: avoid;
    break-inside: avoid;
}
.message-content pre code {
    background: none;
    padding: 0;
    color: #ecf0f1;
    display: block;
}
.message-content ul,
.message-content ol {
    margin: 10px 0;
    padding-left: 24px;
}
.message-content li {
    margin: 5px 0;
}
.message-content table {
    width: 100%;
    border-collapse: collapse;
    margin: 15px 0;
    /* 允许表格跨页，但保持表头重复 */
}
.message-content table.small-table {
    page-break-inside: avoid;
    break-inside: avoid;
}
.message-content table th,
.message-content table td {
    border: 1px solid #ddd;
    padding: 8px;
    text-align: left;
}
.message-content table thead {
    display: table-header-group; /* 跨页时重复表头 */
}
.message-content table tbody {
    display: table-row-group;
}
.message-content table th {
    background-color: #667eea;
    color: white;
    font-weight: 600;
    page-break-inside: avoid;
    break-inside: avoid;
}
.message-content table tr {
    page-break-inside: avoid;
    break-inside: avoid;
}
.message-content table tr:nth-child(even) {
    background-color: #f8f9fa;
}
.message-content blockquote {
    border-left: 4px solid #667eea;
    padding-left: 16px;
    margin: 10px 0;
    color: #7f8c8d;
    font-style: italic;
}
/* 打印说明页 */
.print-instruction-page {
    display: flex;
    align-items: center;
    justify-content: center;
    background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);
}
.print-instruction {
    max-width: 800px;
    background: white;
    padding: 50px;
    border-radius: 16px;
    box-shadow: 0 10px 40px rgba(0, 0, 0, 0.2);
}
.instruction-header {
    text-align: center;
    margin-bottom: 40px;
}
.instruction-icon {
    font-size: 80px;
    margin-bottom: 20px;
}
.instruction-header h2 {
    font-size: 32px;
    color: #2c3e50;
    margin: 0;
    font-weight: 700;
}
.instruction-steps {
    margin: 30px 0;
}
.step {
    display: flex;
    gap: 20px;
    margin-bottom: 30px;
    padding: 20px;
    background: #f8f9fa;
    border-radius: 12px;
    border-left: 5px solid #667eea;
}
.step-number {
    width: 40px;
    height: 40px;
    background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);
    color: white;
    border-radius: 50%;
    display: flex;
    align-items: center;
    justify-content: center;
    font-size: 20px;
    font-weight: 700;
    flex-shrink: 0;
}
.step-content h3 {
    font-size: 18px;
    color: #2c3e50;
    margin: 0 0 10px 0;
    font-weight: 600;
}
.step-content p {
    margin: 5px 0;
    color: #555;
    font-size: 14px;
}
.step-content ul {
    margin: 10px 0;
    padding-left: 20px;
}
.step-content li {
    margin: 8px 0;
    color: #2c3e50;
    font-size: 14px;
}
.step-content kbd {
    background: #fff;
    padding: 4px 10px;
    border-radius: 6px;
    font-family: 'Consolas', monospace;
    border: 2px solid #667eea;
    color: #667eea;
    font-weight: 600;
    font-size: 13px;
}
.instruction-note {
    margin-top: 40px;
    padding: 20px;
    background: linear-gradient(135deg, #e3f2fd 0%, #f3e5f5 100%);
    border-radius: 12px;
    border-left: 5px solid #667eea;
}
.instruction-note p {
    margin: 8px 0;
    color: #2c3e50;
    font-size: 15px;
}
.instruction-note strong {
    color: #667eea;
}
/* 打印时隐藏说明页 */
@media print {
    .no-print {
        display: none !important;
    }
}
";
        }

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
        /// 生成Markdown文件（用于Pandoc转换）
        /// </summary>
        private void GenerateMarkdownFile(List<Conversation> conversations, ExportOptions options, string outputPath)
        {
            var md = new StringBuilder();
            
            // 文档标题
            md.AppendLine("% AI对话导出");
            md.AppendLine($"% OMNINET · 万智天网");
            md.AppendLine($"% {DateTime.Now:yyyy-MM-dd}");
            md.AppendLine();
            md.AppendLine("\\newpage");
            md.AppendLine();

            foreach (var conversation in conversations)
            {
                md.AppendLine($"# {conversation.Title}");
                md.AppendLine();
                md.AppendLine($"- **创建时间**：{conversation.CreatedAt:yyyy-MM-dd HH:mm:ss}");
                md.AppendLine($"- **更新时间**：{conversation.UpdatedAt:yyyy-MM-dd HH:mm:ss}");
                md.AppendLine($"- **消息数量**：{conversation.Messages.Count} 条");
                md.AppendLine();

                foreach (var message in conversation.Messages)
                {
                    var roleText = message.Role == MessageRole.User ? "👤 用户" : "🤖 AI助手";
                    md.AppendLine($"## {roleText}");
                    md.AppendLine();
                    md.AppendLine($"*{message.Timestamp:yyyy-MM-dd HH:mm:ss}*");
                    md.AppendLine();

                    // 图片附件
                    if (options.IncludeImages && message.Attachments != null && message.Attachments.Count > 0)
                    {
                        foreach (var attachment in message.Attachments)
                        {
                            if (attachment.Type == ContentType.Image && File.Exists(attachment.FilePath))
                            {
                                // Pandoc支持嵌入本地图片
                                md.AppendLine($"![]({attachment.FilePath})");
                                md.AppendLine();
                            }
                        }
                    }

                    // 内容
                    md.AppendLine(message.Content);
                    md.AppendLine();
                    md.AppendLine("---");
                    md.AppendLine();
                }

                md.AppendLine("\\newpage");
                md.AppendLine();
            }

            File.WriteAllText(outputPath, md.ToString(), Encoding.UTF8);
        }
    }
}

