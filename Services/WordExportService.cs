using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AiCallPlatform.Models;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

// 注意：需要安装 DocumentFormat.OpenXml NuGet包
// Install-Package DocumentFormat.OpenXml
namespace AiCallPlatform.Services
{
    /// <summary>
    /// Word文档导出服务
    /// </summary>
    public class WordExportService
    {
        private readonly MarkdownPipeline _markdownPipeline;

        public WordExportService()
        {
            _markdownPipeline = new MarkdownPipelineBuilder()
                .UseAdvancedExtensions()
                .Build();
        }

        /// <summary>
        /// 导出对话为Word文档
        /// 优先使用Pandoc转换，如果未安装则生成HTML
        /// </summary>
        public void ExportToWord(List<Conversation> conversations, ExportOptions options)
        {
            try
            {
                var pandocService = new PandocService();
                
                if (pandocService.IsPandocInstalled())
                {
                    // 方案1：使用Pandoc转换Markdown到DOCX
                    ExportViaPandoc(conversations, options, pandocService);
                }
                else
                {
                    // 方案2：生成HTML，用户可以在Word中打开
                    ExportViaHTML(conversations, options);
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"导出Word文档失败: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// 通过Pandoc导出Word
        /// </summary>
        private void ExportViaPandoc(List<Conversation> conversations, ExportOptions options, PandocService pandocService)
        {
            // 1. 先生成临时Markdown文件
            var tempMdPath = Path.GetTempFileName() + ".md";
            GenerateMarkdownFile(conversations, options, tempMdPath);

            // 2. 使用Pandoc转换为DOCX
            var result = pandocService.ConvertMarkdown(tempMdPath, options.FilePath, "docx");

            // 3. 清理临时文件
            try
            {
                if (File.Exists(tempMdPath))
                    File.Delete(tempMdPath);
            }
            catch { }

            // 4. 检查结果 - Word转换失败时抛出异常（不应该失败）
            if (!result.Success)
            {
                throw new Exception($"Word文档生成失败: {result.ErrorMessage}");
            }
        }

        /// <summary>
        /// 通过HTML导出（回退方案）
        /// </summary>
        private void ExportViaHTML(List<Conversation> conversations, ExportOptions options)
        {
            var html = GenerateWordCompatibleHTML(conversations, options);
            File.WriteAllText(options.FilePath, html, System.Text.Encoding.UTF8);
        }

        /// <summary>
        /// 生成兼容Word的HTML文档
        /// </summary>
        private string GenerateWordCompatibleHTML(List<Conversation> conversations, ExportOptions options)
        {
            var html = new System.Text.StringBuilder();
            
            // Word兼容的HTML头部
            html.AppendLine("<!DOCTYPE html>");
            html.AppendLine("<html xmlns:o='urn:schemas-microsoft-com:office:office'");
            html.AppendLine("      xmlns:w='urn:schemas-microsoft-com:office:word'");
            html.AppendLine("      xmlns='http://www.w3.org/TR/REC-html40'>");
            html.AppendLine("<head>");
            html.AppendLine("    <meta http-equiv='Content-Type' content='text/html; charset=utf-8'>");
            html.AppendLine("    <title>对话导出</title>");
            html.AppendLine("    <style>");
            html.AppendLine(GetWordStyles());
            html.AppendLine("    </style>");
            html.AppendLine("    <!--[if gte mso 9]>");
            html.AppendLine("    <xml>");
            html.AppendLine("        <w:WordDocument>");
            html.AppendLine("            <w:View>Print</w:View>");
            html.AppendLine("            <w:Zoom>100</w:Zoom>");
            html.AppendLine("            <w:DoNotOptimizeForBrowser/>");
            html.AppendLine("        </w:WordDocument>");
            html.AppendLine("    </xml>");
            html.AppendLine("    <![endif]-->");
            html.AppendLine("</head>");
            html.AppendLine("<body>");

            // 封面
            html.AppendLine("<div class='cover-page'>");
            html.AppendLine("    <h1 class='main-title'>对话导出文档</h1>");
            html.AppendLine($"    <p class='subtitle'>共 {conversations.Count} 个对话</p>");
            html.AppendLine($"    <p class='date'>导出时间：{DateTime.Now:yyyy年MM月dd日 HH:mm:ss}</p>");
            html.AppendLine("    <div class='logo'>");
            html.AppendLine("        <p class='app-name'>OMNINET</p>");
            html.AppendLine("        <p class='app-subtitle'>万智天网 · AI对话平台</p>");
            html.AppendLine("    </div>");
            html.AppendLine("</div>");

            // 目录
            html.AppendLine("<div class='toc-page'>");
            html.AppendLine("    <h2 class='toc-title'>目录</h2>");
            html.AppendLine("    <ol class='toc-list'>");
            for (int i = 0; i < conversations.Count; i++)
            {
                html.AppendLine($"        <li><a href='#conv_{i}'>{HtmlEncode(conversations[i].Title)}</a></li>");
            }
            html.AppendLine("    </ol>");
            html.AppendLine("</div>");

            // 对话内容
            for (int convIndex = 0; convIndex < conversations.Count; convIndex++)
            {
                var conversation = conversations[convIndex];
                
                html.AppendLine("<div class='conversation-page'>");
                html.AppendLine($"    <div id='conv_{convIndex}'></div>");
                html.AppendLine($"    <h2 class='conv-title'>{HtmlEncode(conversation.Title)}</h2>");
                html.AppendLine("    <div class='conv-info'>");
                html.AppendLine($"        <p><strong>创建时间：</strong>{conversation.CreatedAt:yyyy-MM-dd HH:mm:ss}</p>");
                html.AppendLine($"        <p><strong>更新时间：</strong>{conversation.UpdatedAt:yyyy-MM-dd HH:mm:ss}</p>");
                html.AppendLine($"        <p><strong>消息数量：</strong>{conversation.Messages.Count} 条</p>");
                html.AppendLine("    </div>");

                foreach (var message in conversation.Messages)
                {
                    var cssClass = message.Role == MessageRole.User ? "user-message" : "assistant-message";
                    var roleText = message.Role == MessageRole.User ? "用户" : "AI助手";
                    var roleIcon = message.Role == MessageRole.User ? "👤" : "🤖";

                    html.AppendLine($"    <div class='message {cssClass}'>");
                    html.AppendLine($"        <div class='message-header'>");
                    html.AppendLine($"            <span class='role-badge'>{roleIcon} {roleText}</span>");
                    html.AppendLine($"            <span class='timestamp'>{message.Timestamp:yyyy-MM-dd HH:mm:ss}</span>");
                    html.AppendLine($"        </div>");

                    // 图片附件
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
                                    html.AppendLine($"        <div class='image-container'>");
                                    html.AppendLine($"            <img src='data:{mimeType};base64,{base64}' alt='{HtmlEncode(attachment.FileName)}' style='max-width: 600px; height: auto;' />");
                                    html.AppendLine($"            <p class='image-caption'>图片：{HtmlEncode(attachment.FileName)}</p>");
                                    html.AppendLine($"        </div>");
                                }
                                catch { }
                            }
                        }
                    }

                    // 消息内容（渲染Markdown）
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
                
                // 添加分页符（除了最后一个对话）
                if (convIndex < conversations.Count - 1)
                {
                    html.AppendLine("<div style='page-break-after: always;'></div>");
                }
            }

            // 页脚
            html.AppendLine("<div class='footer'>");
            html.AppendLine($"    <p>导出时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss} | 总计 {conversations.Count} 个对话 | 由 OMNINET（万智天网） 生成</p>");
            html.AppendLine("</div>");

            html.AppendLine("</body>");
            html.AppendLine("</html>");

            return html.ToString();
        }

        /// <summary>
        /// Word兼容的样式
        /// </summary>
        private string GetWordStyles()
        {
            return @"
@page {
    size: A4;
    margin: 2.54cm 3.17cm 2.54cm 3.17cm;
}
body {
    font-family: '微软雅黑', 'Microsoft YaHei', 'Segoe UI', Arial, sans-serif;
    font-size: 12pt;
    line-height: 1.8;
    color: #333;
}
.cover-page {
    page-break-after: always;
    text-align: center;
    padding-top: 200px;
}
.main-title {
    font-size: 36pt;
    font-weight: bold;
    color: #2c3e50;
    margin-bottom: 20px;
}
.subtitle {
    font-size: 16pt;
    color: #7f8c8d;
    margin-bottom: 30px;
}
.date {
    font-size: 14pt;
    color: #95a5a6;
    margin-bottom: 80px;
}
.logo {
    margin-top: 100px;
}
.app-name {
    font-size: 28pt;
    font-weight: bold;
    color: #667eea;
    margin-bottom: 10px;
}
.app-subtitle {
    font-size: 14pt;
    color: #7f8c8d;
}
.toc-page {
    page-break-after: always;
    padding: 40px 0;
}
.toc-title {
    font-size: 24pt;
    font-weight: bold;
    color: #2c3e50;
    margin-bottom: 30px;
    border-bottom: 3px solid #667eea;
    padding-bottom: 15px;
}
.toc-list {
    font-size: 13pt;
    line-height: 2.2;
}
.toc-list li {
    margin: 10px 0;
}
.toc-list a {
    color: #2980b9;
    text-decoration: none;
}
.conversation-page {
    margin-bottom: 40px;
}
.conv-title {
    font-size: 20pt;
    font-weight: bold;
    color: #2c3e50;
    margin: 30px 0 20px 0;
    padding-bottom: 10px;
    border-bottom: 2px solid #667eea;
}
.conv-info {
    background-color: #f8f9fa;
    padding: 15px;
    border-radius: 4px;
    margin-bottom: 25px;
    font-size: 11pt;
    color: #7f8c8d;
}
.conv-info p {
    margin: 5px 0;
}
.message {
    margin: 20px 0;
    padding: 15px;
    border-radius: 8px;
    page-break-inside: avoid;
}
.user-message {
    background-color: #e3f2fd;
    border-left: 4px solid #2196f3;
    margin-left: 40px;
}
.assistant-message {
    background-color: #f5f5f5;
    border-left: 4px solid #667eea;
    margin-right: 40px;
}
.message-header {
    display: flex;
    justify-content: space-between;
    margin-bottom: 12px;
    padding-bottom: 8px;
    border-bottom: 1px solid #ddd;
}
.role-badge {
    font-weight: bold;
    font-size: 11pt;
    color: #2c3e50;
}
.timestamp {
    font-size: 10pt;
    color: #95a5a6;
}
.message-content {
    font-size: 11pt;
    line-height: 1.8;
    color: #2c3e50;
}
.message-content h1,
.message-content h2,
.message-content h3 {
    margin-top: 16px;
    margin-bottom: 8px;
    font-weight: 600;
}
.message-content h1 { font-size: 16pt; }
.message-content h2 { font-size: 14pt; }
.message-content h3 { font-size: 12pt; }
.message-content p {
    margin: 8px 0;
}
.message-content code {
    background-color: #f0f0f0;
    padding: 2px 6px;
    border-radius: 3px;
    font-family: 'Consolas', 'Monaco', monospace;
    font-size: 10pt;
}
.message-content pre {
    background-color: #2c3e50;
    color: #ecf0f1;
    padding: 12px;
    border-radius: 4px;
    overflow-x: auto;
    margin: 12px 0;
    page-break-inside: avoid;
}
.message-content pre code {
    background-color: transparent;
    padding: 0;
    color: #ecf0f1;
}
.message-content ul,
.message-content ol {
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
    page-break-inside: avoid;
}
.image-caption {
    margin-top: 8px;
    font-size: 10pt;
    color: #7f8c8d;
}
.footer {
    margin-top: 40px;
    padding-top: 20px;
    border-top: 2px solid #ecf0f1;
    text-align: center;
    font-size: 10pt;
    color: #95a5a6;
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
            var md = new System.Text.StringBuilder();
            
            // 文档标题
            md.AppendLine("# AI对话导出");
            md.AppendLine();
            md.AppendLine($"**导出时间**：{DateTime.Now:yyyy-MM-dd HH:mm:ss}  ");
            md.AppendLine($"**导出自**：OMNINET · 万智天网");
            md.AppendLine();
            md.AppendLine("---");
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

                md.AppendLine();
            }

            File.WriteAllText(outputPath, md.ToString(), System.Text.Encoding.UTF8);
        }
    }
}

