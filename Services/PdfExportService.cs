using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using AiCallPlatform.Models;
using Markdig;

// 注意：需要安装 itext7 NuGet包
// Install-Package itext7
namespace AiCallPlatform.Services
{
    /// <summary>
    /// PDF导出服务
    /// 使用itext7生成专业的PDF文档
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
        /// 导出对话为PDF文档
        /// 直接生成优化的HTML用于打印为PDF（最稳定的方案）
        /// </summary>
        public void ExportToPDF(List<Conversation> conversations, ExportOptions options)
        {
            try
            {
                // 直接使用HTML方案 - 最稳定、最兼容、效果最好
                // 不依赖LaTeX，用户可以通过浏览器轻松打印为PDF
                ExportViaHTML(conversations, options);
            }
            catch (Exception ex)
            {
                throw new Exception($"导出PDF失败: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// 通过HTML导出（主要方案）
        /// 生成优化的HTML，完美适配打印为PDF
        /// </summary>
        private void ExportViaHTML(List<Conversation> conversations, ExportOptions options)
        {
            var html = GeneratePrintablePDF_HTML(conversations, options);
            File.WriteAllText(options.FilePath, html, Encoding.UTF8);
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

            // 对话内容页
            for (int convIndex = 0; convIndex < conversations.Count; convIndex++)
            {
                var conversation = conversations[convIndex];

                html.AppendLine("<div class='page content-page'>");
                html.AppendLine("    <div class='page-header'>");
                html.AppendLine($"        <h2 class='conversation-title'>{HtmlEncode(conversation.Title)}</h2>");
                html.AppendLine("        <div class='conversation-meta'>");
                html.AppendLine($"            <span>📅 {conversation.CreatedAt:yyyy-MM-dd HH:mm}</span>");
                html.AppendLine($"            <span>🔄 {conversation.UpdatedAt:yyyy-MM-dd HH:mm}</span>");
                html.AppendLine($"            <span>💬 {conversation.Messages.Count} 条</span>");
                html.AppendLine("        </div>");
                html.AppendLine("    </div>");

                html.AppendLine("    <div class='messages-container'>");

                foreach (var message in conversation.Messages)
                {
                    var messageClass = message.Role == MessageRole.User ? "user-message" : "ai-message";
                    var roleIcon = message.Role == MessageRole.User ? "👤" : "🤖";
                    var roleText = message.Role == MessageRole.User ? "用户" : "AI助手";

                    html.AppendLine($"        <div class='message {messageClass}'>");
                    html.AppendLine($"            <div class='message-header'>");
                    html.AppendLine($"                <span class='message-role'>{roleIcon} {roleText}</span>");
                    html.AppendLine($"                <span class='message-time'>{message.Timestamp:yyyy-MM-dd HH:mm:ss}</span>");
                    html.AppendLine($"            </div>");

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
                                    html.AppendLine($"            <div class='message-image'>");
                                    html.AppendLine($"                <img src='data:{mimeType};base64,{base64}' alt='{HtmlEncode(attachment.FileName)}' />");
                                    html.AppendLine($"                <p class='image-caption'>📷 {HtmlEncode(attachment.FileName)}</p>");
                                    html.AppendLine($"            </div>");
                                }
                                catch { }
                            }
                        }
                    }

                    // 消息内容
                    html.AppendLine($"            <div class='message-content'>");
                    if (options.RenderMarkdown && !string.IsNullOrEmpty(message.Content))
                    {
                        var renderedHtml = Markdown.ToHtml(message.Content, _markdownPipeline);
                        html.AppendLine($"                {renderedHtml}");
                    }
                    else
                    {
                        html.AppendLine($"                <p>{HtmlEncode(message.Content).Replace("\n", "<br/>")}</p>");
                    }
                    html.AppendLine($"            </div>");
                    html.AppendLine($"        </div>");
                }

                html.AppendLine("    </div>");

                // 页脚
                html.AppendLine("    <div class='page-footer'>");
                html.AppendLine($"        <span>第 {convIndex + 3} 页</span>");
                html.AppendLine($"        <span>OMNINET · 万智天网</span>");
                html.AppendLine($"        <span>{DateTime.Now:yyyy-MM-dd}</span>");
                html.AppendLine("    </div>");

                html.AppendLine("</div>");
            }

            // 提示页（仅在浏览器中显示，打印时隐藏）
            html.AppendLine("<div class='page print-instruction-page no-print'>");
            html.AppendLine("    <div class='print-instruction'>");
            html.AppendLine("        <div class='instruction-header'>");
            html.AppendLine("            <div class='instruction-icon'>📄</div>");
            html.AppendLine("            <h2>如何将此文档保存为PDF</h2>");
            html.AppendLine("        </div>");
            html.AppendLine("        <div class='instruction-steps'>");
            html.AppendLine("            <div class='step'>");
            html.AppendLine("                <div class='step-number'>1</div>");
            html.AppendLine("                <div class='step-content'>");
            html.AppendLine("                    <h3>打开打印对话框</h3>");
            html.AppendLine("                    <p>按键盘快捷键：</p>");
            html.AppendLine("                    <ul>");
            html.AppendLine("                        <li><kbd>Ctrl</kbd> + <kbd>P</kbd> (Windows)</li>");
            html.AppendLine("                        <li><kbd>Cmd</kbd> + <kbd>P</kbd> (Mac)</li>");
            html.AppendLine("                    </ul>");
            html.AppendLine("                </div>");
            html.AppendLine("            </div>");
            html.AppendLine("            <div class='step'>");
            html.AppendLine("                <div class='step-number'>2</div>");
            html.AppendLine("                <div class='step-content'>");
            html.AppendLine("                    <h3>选择「另存为PDF」</h3>");
            html.AppendLine("                    <p>在目标打印机下拉菜单中选择：</p>");
            html.AppendLine("                    <ul>");
            html.AppendLine("                        <li>Windows: <strong>Microsoft Print to PDF</strong></li>");
            html.AppendLine("                        <li>Chrome: <strong>另存为 PDF</strong></li>");
            html.AppendLine("                        <li>Edge: <strong>Microsoft Print to PDF</strong></li>");
            html.AppendLine("                    </ul>");
            html.AppendLine("                </div>");
            html.AppendLine("            </div>");
            html.AppendLine("            <div class='step'>");
            html.AppendLine("                <div class='step-number'>3</div>");
            html.AppendLine("                <div class='step-content'>");
            html.AppendLine("                    <h3>调整打印设置（可选）</h3>");
            html.AppendLine("                    <ul>");
            html.AppendLine("                        <li>页面大小：A4</li>");
            html.AppendLine("                        <li>页边距：默认</li>");
            html.AppendLine("                        <li>背景图形：建议打开（保留渐变背景）</li>");
            html.AppendLine("                    </ul>");
            html.AppendLine("                </div>");
            html.AppendLine("            </div>");
            html.AppendLine("            <div class='step'>");
            html.AppendLine("                <div class='step-number'>4</div>");
            html.AppendLine("                <div class='step-content'>");
            html.AppendLine("                    <h3>保存PDF文件</h3>");
            html.AppendLine("                    <p>点击「保存」或「打印」按钮，选择保存位置。</p>");
            html.AppendLine("                </div>");
            html.AppendLine("            </div>");
            html.AppendLine("        </div>");
            html.AppendLine("        <div class='instruction-note'>");
            html.AppendLine("            <p>💡 <strong>提示</strong>：此说明页面在打印时会自动隐藏，不会出现在PDF中。</p>");
            html.AppendLine("            <p>✨ 生成的PDF将包含精美的封面、目录和完整的对话内容。</p>");
            html.AppendLine("        </div>");
            html.AppendLine("    </div>");
            html.AppendLine("</div>");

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
    margin: 0;
}
body {
    font-family: 'Microsoft YaHei', 'Segoe UI', 'PingFang SC', Arial, sans-serif;
    line-height: 1.7;
    color: #2c3e50;
    background: white;
}
.page {
    width: 210mm;
    min-height: 297mm;
    padding: 20mm;
    margin: 0 auto;
    background: white;
    box-shadow: 0 0 10px rgba(0, 0, 0, 0.1);
    position: relative;
    page-break-after: always;
}
@media print {
    .page {
        box-shadow: none;
        margin: 0;
        page-break-after: always;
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
}
.cover-content {
    text-align: center;
}
.cover-logo {
    font-size: 80px;
    margin-bottom: 30px;
}
.cover-title {
    font-size: 48px;
    font-weight: 700;
    margin-bottom: 20px;
}
.cover-subtitle {
    font-size: 24px;
    margin-bottom: 60px;
    opacity: 0.9;
}
.cover-meta {
    font-size: 16px;
    opacity: 0.8;
}
.cover-meta p {
    margin: 8px 0;
}
/* 目录页 */
.toc-page {
    padding-top: 30mm;
}
.toc-title {
    font-size: 32px;
    font-weight: 700;
    color: #2c3e50;
    margin-bottom: 30px;
    border-bottom: 3px solid #667eea;
    padding-bottom: 15px;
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
/* 内容页 */
.content-page {
    display: flex;
    flex-direction: column;
}
.page-header {
    margin-bottom: 20px;
    padding-bottom: 15px;
    border-bottom: 2px solid #667eea;
}
.conversation-title {
    font-size: 24px;
    font-weight: 700;
    color: #2c3e50;
    margin-bottom: 10px;
}
.conversation-meta {
    display: flex;
    gap: 20px;
    font-size: 12px;
    color: #7f8c8d;
}
.messages-container {
    flex: 1;
}
.message {
    margin-bottom: 20px;
    padding: 15px;
    border-radius: 8px;
    page-break-inside: avoid;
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
    margin: 12px 0;
    text-align: center;
    page-break-inside: avoid;
}
.message-image img {
    max-width: 100%;
    max-height: 300px;
    border-radius: 4px;
    box-shadow: 0 2px 8px rgba(0, 0, 0, 0.1);
}
.image-caption {
    margin-top: 6px;
    font-size: 11px;
    color: #7f8c8d;
}
.message-content {
    font-size: 12px;
    line-height: 1.8;
    color: #2c3e50;
}
.message-content h1,
.message-content h2,
.message-content h3 {
    margin: 12px 0 8px 0;
    font-weight: 600;
}
.message-content h1 { font-size: 18px; }
.message-content h2 { font-size: 16px; }
.message-content h3 { font-size: 14px; }
.message-content p {
    margin: 8px 0;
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
    margin: 10px 0;
    page-break-inside: avoid;
}
.message-content pre code {
    background: none;
    padding: 0;
    color: #ecf0f1;
}
.message-content ul,
.message-content ol {
    margin: 10px 0;
    padding-left: 24px;
}
.message-content li {
    margin: 5px 0;
}
.message-content blockquote {
    border-left: 4px solid #667eea;
    padding-left: 16px;
    margin: 10px 0;
    color: #7f8c8d;
    font-style: italic;
}
.page-footer {
    display: flex;
    justify-content: space-between;
    margin-top: auto;
    padding-top: 15px;
    border-top: 1px solid #ecf0f1;
    font-size: 11px;
    color: #95a5a6;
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

