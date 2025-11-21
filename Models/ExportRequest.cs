using System.Collections.Generic;
using AiCallPlatform.Models;

namespace AiCallPlatform.Models
{
    /// <summary>
    /// 导出请求数据传输对象
    /// 用于在 UI 线程收集所有导出所需的数据，然后传递给后台线程处理
    /// 避免跨线程访问 UI 对象导致的崩溃
    /// </summary>
    public class ExportRequest
    {
        /// <summary>
        /// 导出内容的标题（用于生成文件名）
        /// </summary>
        public string Title { get; set; }

        /// <summary>
        /// 要导出的对话列表
        /// </summary>
        public List<Conversation> Conversations { get; set; }

        /// <summary>
        /// 导出格式：Word, PowerPoint, PDF, Markdown, PlainText, Html, ImagesOnly
        /// </summary>
        public string ExportFormat { get; set; }

        /// <summary>
        /// 输出文件路径（完整路径）
        /// </summary>
        public string OutputFilePath { get; set; }

        /// <summary>
        /// 是否包含图片
        /// </summary>
        public bool IncludeImages { get; set; }

        /// <summary>
        /// 是否渲染 Markdown
        /// </summary>
        public bool RenderMarkdown { get; set; }

        /// <summary>
        /// 是否仅导出 AI 回复
        /// </summary>
        public bool IsAiOnly { get; set; }

        /// <summary>
        /// 是否仅导出用户问题
        /// </summary>
        public bool IsUserOnly { get; set; }

        /// <summary>
        /// Word 模板路径
        /// </summary>
        public string WordTemplatePath { get; set; }

        /// <summary>
        /// PowerPoint 模板路径
        /// </summary>
        public string PowerPointTemplatePath { get; set; }

        /// <summary>
        /// Pandoc 可执行文件路径
        /// </summary>
        public string PandocExecutablePath { get; set; }

        /// <summary>
        /// 主题设置（字体、颜色等）
        /// </summary>
        public ThemeSettings ThemeSettings { get; set; }

        /// <summary>
        /// 导出后是否打开文件
        /// </summary>
        public bool OpenAfterExport { get; set; }

        /// <summary>
        /// 创建默认的导出请求
        /// </summary>
        public ExportRequest()
        {
            Conversations = new List<Conversation>();
            IncludeImages = true;
            RenderMarkdown = true;
            IsAiOnly = false;
            IsUserOnly = false;
            OpenAfterExport = false;
        }
    }
}

