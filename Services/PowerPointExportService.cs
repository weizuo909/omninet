using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AiCallPlatform.Models;
using Markdig;

namespace AiCallPlatform.Services
{
    /// <summary>
    /// PowerPoint导出服务
    /// 生成专业优美的演示文稿
    /// </summary>
    public class PowerPointExportService
    {
        private readonly MarkdownPipeline _markdownPipeline;

        public PowerPointExportService()
        {
            _markdownPipeline = new MarkdownPipelineBuilder()
                .UseAdvancedExtensions()
                .Build();
        }

        /// <summary>
        /// 导出对话为PowerPoint演示文稿
        /// 优先使用Pandoc转换，如果未安装则生成HTML交互式演示
        /// </summary>
        public void ExportToPowerPoint(List<Conversation> conversations, ExportOptions options)
        {
            try
            {
                var pandocService = new PandocService();
                
                if (pandocService.IsPandocInstalled())
                {
                    // 方案1：使用Pandoc转换Markdown到PPTX
                    ExportViaPandoc(conversations, options, pandocService);
                }
                else
                {
                    // 方案2：生成HTML交互式演示
                    ExportViaHTML(conversations, options);
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"导出PowerPoint失败: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// 通过Pandoc导出PowerPoint
        /// </summary>
        private void ExportViaPandoc(List<Conversation> conversations, ExportOptions options, PandocService pandocService)
        {
            // 1. 先生成临时Markdown文件
            var tempMdPath = Path.GetTempFileName() + ".md";
            GenerateMarkdownForSlides(conversations, options, tempMdPath);

            // 2. 使用Pandoc转换为PPTX
            var result = pandocService.ConvertMarkdown(tempMdPath, options.FilePath, "pptx");

            // 3. 清理临时文件
            try
            {
                if (File.Exists(tempMdPath))
                    File.Delete(tempMdPath);
            }
            catch { }

            // 4. 检查结果
            if (!result.Success)
            {
                throw new Exception($"Pandoc转换失败: {result.ErrorMessage}\n\n回退到HTML方式...");
            }
        }

        /// <summary>
        /// 通过HTML导出（回退方案）
        /// </summary>
        private void ExportViaHTML(List<Conversation> conversations, ExportOptions options)
        {
            var html = GeneratePowerPointHTML(conversations, options);
            File.WriteAllText(options.FilePath, html, System.Text.Encoding.UTF8);
        }

        /// <summary>
        /// 生成PowerPoint风格的HTML演示文稿
        /// </summary>
        private string GeneratePowerPointHTML(List<Conversation> conversations, ExportOptions options)
        {
            var html = new System.Text.StringBuilder();

            // 使用reveal.js风格的HTML结构
            html.AppendLine("<!DOCTYPE html>");
            html.AppendLine("<html lang='zh-CN'>");
            html.AppendLine("<head>");
            html.AppendLine("    <meta charset='UTF-8'>");
            html.AppendLine("    <meta name='viewport' content='width=device-width, initial-scale=1.0'>");
            html.AppendLine("    <title>AI对话演示 - OMNINET</title>");
            html.AppendLine("    <style>");
            html.AppendLine(GetPowerPointStyles());
            html.AppendLine("    </style>");
            html.AppendLine("</head>");
            html.AppendLine("<body>");
            
            html.AppendLine("<div class='presentation'>");
            
            // 封面幻灯片
            html.AppendLine("    <div class='slide cover-slide'>");
            html.AppendLine("        <div class='slide-content'>");
            html.AppendLine("            <div class='logo-container'>");
            html.AppendLine("                <div class='logo-circle'>🤖</div>");
            html.AppendLine("            </div>");
            html.AppendLine("            <h1 class='main-title'>AI 对话记录</h1>");
            html.AppendLine($"            <p class='subtitle'>共 {conversations.Count} 个精彩对话</p>");
            html.AppendLine($"            <div class='cover-footer'>");
            html.AppendLine($"                <p>OMNINET · 万智天网</p>");
            html.AppendLine($"                <p>{DateTime.Now:yyyy年MM月dd日}</p>");
            html.AppendLine($"            </div>");
            html.AppendLine("        </div>");
            html.AppendLine("    </div>");

            // 目录幻灯片
            html.AppendLine("    <div class='slide toc-slide'>");
            html.AppendLine("        <div class='slide-content'>");
            html.AppendLine("            <h2 class='slide-title'>📋 目录</h2>");
            html.AppendLine("            <div class='toc-grid'>");
            
            for (int i = 0; i < conversations.Count; i++)
            {
                var conv = conversations[i];
                html.AppendLine($"                <div class='toc-item'>");
                html.AppendLine($"                    <div class='toc-number'>{i + 1}</div>");
                html.AppendLine($"                    <div class='toc-text'>{HtmlEncode(conv.Title)}</div>");
                html.AppendLine($"                </div>");
            }
            
            html.AppendLine("            </div>");
            html.AppendLine("        </div>");
            html.AppendLine("    </div>");

            // 每个对话一个或多个幻灯片
            for (int convIndex = 0; convIndex < conversations.Count; convIndex++)
            {
                var conversation = conversations[convIndex];
                
                // 对话标题幻灯片
                html.AppendLine("    <div class='slide title-slide'>");
                html.AppendLine("        <div class='slide-content'>");
                html.AppendLine($"            <div class='chapter-number'>{convIndex + 1}</div>");
                html.AppendLine($"            <h2 class='slide-title'>{HtmlEncode(conversation.Title)}</h2>");
                html.AppendLine("            <div class='slide-meta'>");
                html.AppendLine($"                <span>📅 {conversation.CreatedAt:yyyy-MM-dd HH:mm}</span>");
                html.AppendLine($"                <span>💬 {conversation.Messages.Count} 条消息</span>");
                html.AppendLine("            </div>");
                html.AppendLine("        </div>");
                html.AppendLine("    </div>");

                // 对话内容幻灯片（每2-3条消息一页）
                var messages = conversation.Messages.ToList();
                int messagesPerSlide = 3;
                
                for (int i = 0; i < messages.Count; i += messagesPerSlide)
                {
                    var slideMessages = messages.Skip(i).Take(messagesPerSlide).ToList();
                    
                    html.AppendLine("    <div class='slide content-slide'>");
                    html.AppendLine("        <div class='slide-content'>");
                    html.AppendLine($"            <h3 class='slide-subtitle'>{HtmlEncode(conversation.Title)}</h3>");
                    
                    foreach (var message in slideMessages)
                    {
                        var cssClass = message.Role == MessageRole.User ? "user-bubble" : "ai-bubble";
                        var icon = message.Role == MessageRole.User ? "👤" : "🤖";
                        var roleText = message.Role == MessageRole.User ? "用户" : "AI助手";
                        
                        html.AppendLine($"        <div class='message-bubble {cssClass}'>");
                        html.AppendLine($"            <div class='bubble-header'>");
                        html.AppendLine($"                <span class='bubble-icon'>{icon}</span>");
                        html.AppendLine($"                <span class='bubble-role'>{roleText}</span>");
                        html.AppendLine($"                <span class='bubble-time'>{message.Timestamp:HH:mm}</span>");
                        html.AppendLine($"            </div>");
                        
                        // 图片
                        if (options.IncludeImages && message.Attachments != null && message.Attachments.Count > 0)
                        {
                            foreach (var attachment in message.Attachments.Take(1)) // 每个幻灯片最多1张图
                            {
                                if (attachment.Type == ContentType.Image && File.Exists(attachment.FilePath))
                                {
                                    try
                                    {
                                        var imageBytes = File.ReadAllBytes(attachment.FilePath);
                                        var base64 = Convert.ToBase64String(imageBytes);
                                        var ext = Path.GetExtension(attachment.FilePath).ToLower();
                                        var mimeType = ext == ".png" ? "image/png" : "image/jpeg";
                                        html.AppendLine($"            <div class='bubble-image'>");
                                        html.AppendLine($"                <img src='data:{mimeType};base64,{base64}' alt='图片' />");
                                        html.AppendLine($"            </div>");
                                    }
                                    catch { }
                                }
                            }
                        }
                        
                        // 内容（精简显示）
                        string content = message.Content;
                        if (options.RenderMarkdown)
                        {
                            // 将Markdown转为简化的HTML
                            content = SimplifyMarkdownForSlide(content);
                        }
                        
                        // 限制内容长度以适应幻灯片
                        if (content.Length > 300)
                        {
                            content = content.Substring(0, 297) + "...";
                        }
                        
                        html.AppendLine($"            <div class='bubble-content'>");
                        html.AppendLine($"                {HtmlEncode(content).Replace("\n", "<br/>")}");
                        html.AppendLine($"            </div>");
                        html.AppendLine($"        </div>");
                    }
                    
                    // 页码
                    html.AppendLine($"        <div class='slide-footer'>");
                    html.AppendLine($"            <span>对话 {convIndex + 1}/{conversations.Count}</span>");
                    html.AppendLine($"            <span>OMNINET · 万智天网</span>");
                    html.AppendLine($"        </div>");
                    html.AppendLine("        </div>");
                    html.AppendLine("    </div>");
                }
            }

            // 结束幻灯片
            html.AppendLine("    <div class='slide end-slide'>");
            html.AppendLine("        <div class='slide-content'>");
            html.AppendLine("            <div class='end-icon'>✨</div>");
            html.AppendLine("            <h2 class='end-title'>感谢观看</h2>");
            html.AppendLine($"            <p class='end-subtitle'>共回顾了 {conversations.Count} 个精彩对话</p>");
            html.AppendLine("            <div class='end-footer'>");
            html.AppendLine("                <p><strong>OMNINET · 万智天网</strong></p>");
            html.AppendLine($"                <p>{DateTime.Now:yyyy年MM月dd日}</p>");
            html.AppendLine("            </div>");
            html.AppendLine("        </div>");
            html.AppendLine("    </div>");

            html.AppendLine("</div>"); // presentation

            // 导航控制
            html.AppendLine("<div class='navigation'>");
            html.AppendLine("    <button class='nav-btn' onclick='previousSlide()'>◀ 上一页</button>");
            html.AppendLine("    <span class='nav-indicator'><span id='currentSlide'>1</span> / <span id='totalSlides'></span></span>");
            html.AppendLine("    <button class='nav-btn' onclick='nextSlide()'>下一页 ▶</button>");
            html.AppendLine("</div>");

            html.AppendLine("<script>");
            html.AppendLine(GetPowerPointScript());
            html.AppendLine("</script>");

            html.AppendLine("</body>");
            html.AppendLine("</html>");

            return html.ToString();
        }

        /// <summary>
        /// 简化Markdown以适应幻灯片显示
        /// </summary>
        private string SimplifyMarkdownForSlide(string markdown)
        {
            if (string.IsNullOrEmpty(markdown))
                return markdown;

            // 移除代码块
            markdown = System.Text.RegularExpressions.Regex.Replace(markdown, @"```[\s\S]*?```", "[代码]");
            // 移除标题标记，只保留文字
            markdown = System.Text.RegularExpressions.Regex.Replace(markdown, @"^#{1,6}\s+", "", System.Text.RegularExpressions.RegexOptions.Multiline);
            // 移除加粗标记
            markdown = System.Text.RegularExpressions.Regex.Replace(markdown, @"\*\*(.+?)\*\*", "$1");
            // 移除斜体标记
            markdown = System.Text.RegularExpressions.Regex.Replace(markdown, @"\*(.+?)\*", "$1");
            
            return markdown;
        }

        /// <summary>
        /// PowerPoint样式
        /// </summary>
        private string GetPowerPointStyles()
        {
            return @"
* { margin: 0; padding: 0; box-sizing: border-box; }
body {
    font-family: 'Segoe UI', 'Microsoft YaHei', 'PingFang SC', sans-serif;
    background: #1a1a2e;
    color: #fff;
    overflow: hidden;
}
.presentation {
    width: 100%;
    height: 100vh;
    position: relative;
}
.slide {
    width: 100%;
    height: 100vh;
    display: none;
    align-items: center;
    justify-content: center;
    padding: 60px;
    background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);
    position: absolute;
    top: 0;
    left: 0;
}
.slide.active {
    display: flex;
}
.slide-content {
    width: 100%;
    max-width: 1200px;
    height: 100%;
    display: flex;
    flex-direction: column;
}
/* 封面幻灯片 */
.cover-slide {
    background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);
}
.cover-slide .slide-content {
    justify-content: center;
    align-items: center;
    text-align: center;
}
.logo-container {
    margin-bottom: 40px;
}
.logo-circle {
    width: 120px;
    height: 120px;
    background: rgba(255, 255, 255, 0.2);
    border-radius: 50%;
    display: flex;
    align-items: center;
    justify-content: center;
    font-size: 60px;
    margin: 0 auto;
    box-shadow: 0 8px 32px rgba(0, 0, 0, 0.3);
    backdrop-filter: blur(10px);
}
.main-title {
    font-size: 72px;
    font-weight: 700;
    margin-bottom: 20px;
    text-shadow: 2px 2px 4px rgba(0, 0, 0, 0.3);
}
.subtitle {
    font-size: 32px;
    opacity: 0.9;
    margin-bottom: 60px;
}
.cover-footer {
    position: absolute;
    bottom: 60px;
    font-size: 18px;
    opacity: 0.8;
}
.cover-footer p {
    margin: 8px 0;
}
/* 目录幻灯片 */
.toc-slide {
    background: linear-gradient(135deg, #f093fb 0%, #f5576c 100%);
}
.slide-title {
    font-size: 48px;
    font-weight: 700;
    margin-bottom: 40px;
    text-align: center;
}
.toc-grid {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(300px, 1fr));
    gap: 20px;
    flex: 1;
    overflow-y: auto;
}
.toc-item {
    background: rgba(255, 255, 255, 0.15);
    padding: 20px;
    border-radius: 12px;
    display: flex;
    align-items: center;
    gap: 15px;
    backdrop-filter: blur(10px);
    box-shadow: 0 4px 15px rgba(0, 0, 0, 0.2);
}
.toc-number {
    width: 50px;
    height: 50px;
    background: rgba(255, 255, 255, 0.3);
    border-radius: 50%;
    display: flex;
    align-items: center;
    justify-content: center;
    font-size: 24px;
    font-weight: bold;
    flex-shrink: 0;
}
.toc-text {
    font-size: 18px;
    line-height: 1.5;
}
/* 标题幻灯片 */
.title-slide {
    background: linear-gradient(135deg, #4facfe 0%, #00f2fe 100%);
}
.title-slide .slide-content {
    justify-content: center;
    align-items: center;
    text-align: center;
}
.chapter-number {
    font-size: 96px;
    font-weight: 700;
    opacity: 0.3;
    margin-bottom: 20px;
}
.slide-meta {
    margin-top: 30px;
    font-size: 20px;
    opacity: 0.9;
}
.slide-meta span {
    margin: 0 20px;
}
/* 内容幻灯片 */
.content-slide {
    background: linear-gradient(135deg, #a8edea 0%, #fed6e3 100%);
    color: #2c3e50;
}
.slide-subtitle {
    font-size: 28px;
    margin-bottom: 30px;
    color: #2c3e50;
    opacity: 0.7;
}
.message-bubble {
    background: white;
    border-radius: 16px;
    padding: 20px;
    margin-bottom: 20px;
    box-shadow: 0 4px 15px rgba(0, 0, 0, 0.1);
}
.user-bubble {
    border-left: 5px solid #667eea;
}
.ai-bubble {
    border-left: 5px solid #f5576c;
}
.bubble-header {
    display: flex;
    align-items: center;
    gap: 10px;
    margin-bottom: 12px;
    padding-bottom: 12px;
    border-bottom: 1px solid #ecf0f1;
}
.bubble-icon {
    font-size: 24px;
}
.bubble-role {
    font-weight: 600;
    font-size: 18px;
}
.bubble-time {
    margin-left: auto;
    color: #95a5a6;
    font-size: 14px;
}
.bubble-image {
    margin: 12px 0;
    text-align: center;
}
.bubble-image img {
    max-width: 100%;
    max-height: 200px;
    border-radius: 8px;
    box-shadow: 0 2px 10px rgba(0, 0, 0, 0.1);
}
.bubble-content {
    font-size: 18px;
    line-height: 1.6;
    color: #2c3e50;
}
.slide-footer {
    margin-top: auto;
    padding-top: 20px;
    display: flex;
    justify-content: space-between;
    font-size: 16px;
    color: #7f8c8d;
}
/* 结束幻灯片 */
.end-slide {
    background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);
}
.end-slide .slide-content {
    justify-content: center;
    align-items: center;
    text-align: center;
}
.end-icon {
    font-size: 96px;
    margin-bottom: 30px;
}
.end-title {
    font-size: 64px;
    font-weight: 700;
    margin-bottom: 20px;
}
.end-subtitle {
    font-size: 28px;
    opacity: 0.9;
    margin-bottom: 60px;
}
.end-footer {
    font-size: 20px;
    opacity: 0.8;
}
.end-footer p {
    margin: 10px 0;
}
/* 导航控制 */
.navigation {
    position: fixed;
    bottom: 30px;
    left: 50%;
    transform: translateX(-50%);
    display: flex;
    align-items: center;
    gap: 20px;
    background: rgba(0, 0, 0, 0.6);
    padding: 12px 24px;
    border-radius: 50px;
    backdrop-filter: blur(10px);
    z-index: 1000;
}
.nav-btn {
    background: rgba(255, 255, 255, 0.2);
    border: none;
    color: white;
    padding: 10px 20px;
    border-radius: 25px;
    cursor: pointer;
    font-size: 16px;
    transition: all 0.3s;
}
.nav-btn:hover {
    background: rgba(255, 255, 255, 0.3);
    transform: scale(1.05);
}
.nav-indicator {
    color: white;
    font-size: 16px;
    min-width: 80px;
    text-align: center;
}
@media print {
    .slide { page-break-after: always; }
    .navigation { display: none; }
}
";
        }

        /// <summary>
        /// PowerPoint交互脚本
        /// </summary>
        private string GetPowerPointScript()
        {
            return @"
let currentSlideIndex = 0;
const slides = document.querySelectorAll('.slide');
const totalSlides = slides.length;
document.getElementById('totalSlides').textContent = totalSlides;

function showSlide(index) {
    slides.forEach((slide, i) => {
        slide.classList.toggle('active', i === index);
    });
    currentSlideIndex = index;
    document.getElementById('currentSlide').textContent = index + 1;
}

function nextSlide() {
    if (currentSlideIndex < totalSlides - 1) {
        showSlide(currentSlideIndex + 1);
    }
}

function previousSlide() {
    if (currentSlideIndex > 0) {
        showSlide(currentSlideIndex - 1);
    }
}

// 键盘导航
document.addEventListener('keydown', (e) => {
    if (e.key === 'ArrowRight' || e.key === ' ' || e.key === 'PageDown') {
        nextSlide();
    } else if (e.key === 'ArrowLeft' || e.key === 'PageUp') {
        previousSlide();
    } else if (e.key === 'Home') {
        showSlide(0);
    } else if (e.key === 'End') {
        showSlide(totalSlides - 1);
    }
});

// 初始化
showSlide(0);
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
        /// 生成适合幻灯片的Markdown文件（用于Pandoc转换）
        /// </summary>
        private void GenerateMarkdownForSlides(List<Conversation> conversations, ExportOptions options, string outputPath)
        {
            var md = new System.Text.StringBuilder();
            
            // 封面幻灯片
            md.AppendLine("---");
            md.AppendLine("title: 'AI对话记录'");
            md.AppendLine($"subtitle: '共 {conversations.Count} 个对话'");
            md.AppendLine("author: 'OMNINET · 万智天网'");
            md.AppendLine($"date: '{DateTime.Now:yyyy-MM-dd}'");
            md.AppendLine("---");
            md.AppendLine();

            // 目录幻灯片
            md.AppendLine("# 目录");
            md.AppendLine();
            for (int i = 0; i < conversations.Count; i++)
            {
                md.AppendLine($"{i + 1}. {conversations[i].Title}");
            }
            md.AppendLine();

            // 对话幻灯片
            foreach (var conversation in conversations)
            {
                // 对话标题幻灯片
                md.AppendLine($"# {conversation.Title}");
                md.AppendLine();
                md.AppendLine($"📅 {conversation.CreatedAt:yyyy-MM-dd HH:mm}  ");
                md.AppendLine($"💬 {conversation.Messages.Count} 条消息");
                md.AppendLine();

                // 对话内容（每2-3条消息一页）
                var messages = conversation.Messages.ToList();
                int messagesPerSlide = 2;
                
                for (int i = 0; i < messages.Count; i += messagesPerSlide)
                {
                    md.AppendLine($"## {conversation.Title} (续)");
                    md.AppendLine();
                    
                    var slideMessages = messages.Skip(i).Take(messagesPerSlide).ToList();
                    
                    foreach (var message in slideMessages)
                    {
                        var roleText = message.Role == MessageRole.User ? "👤 用户" : "🤖 AI";
                        md.AppendLine($"**{roleText}** *({message.Timestamp:HH:mm})*");
                        md.AppendLine();

                        // 图片
                        if (options.IncludeImages && message.Attachments != null && message.Attachments.Count > 0)
                        {
                            foreach (var attachment in message.Attachments.Take(1))
                            {
                                if (attachment.Type == ContentType.Image && File.Exists(attachment.FilePath))
                                {
                                    md.AppendLine($"![]({attachment.FilePath})");
                                    md.AppendLine();
                                }
                            }
                        }

                        // 内容（精简）
                        string content = message.Content;
                        if (content.Length > 200)
                        {
                            content = content.Substring(0, 197) + "...";
                        }
                        md.AppendLine(content);
                        md.AppendLine();
                    }
                }
            }

            // 结束幻灯片
            md.AppendLine("# 感谢观看");
            md.AppendLine();
            md.AppendLine($"✨ 共回顾了 {conversations.Count} 个精彩对话");
            md.AppendLine();
            md.AppendLine("**OMNINET · 万智天网**");
            md.AppendLine();

            File.WriteAllText(outputPath, md.ToString(), System.Text.Encoding.UTF8);
        }
    }
}

