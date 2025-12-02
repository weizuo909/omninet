using System;
using System.IO;
using System.Linq;
using System.Text;

namespace OMNINET.Helpers
{
    /// <summary>
    /// 文件名安全处理工具类
    /// 用于生成安全的文件名，避免特殊字符和长度问题导致的 native 崩溃
    /// </summary>
    public static class FileNameHelper
    {
        private const int MaxBaseLength = 80;

        /// <summary>
        /// 生成安全的文件名（包含扩展名）
        /// </summary>
        /// <param name="rawTitle">原始标题</param>
        /// <param name="extension">扩展名（如 ".docx"），需要包含点号</param>
        /// <returns>安全的文件名</returns>
        public static string MakeSafeFileName(string rawTitle, string extension)
        {
            if (string.IsNullOrWhiteSpace(rawTitle))
                rawTitle = "导出内容";

            // 获取所有非法文件名字符
            var invalid = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(rawTitle.Length);

            // 替换非法字符为下划线
            foreach (var ch in rawTitle)
            {
                if (invalid.Contains(ch))
                    sb.Append('_');
                else
                    sb.Append(ch);
            }

            var safe = sb.ToString();

            // 替换容易出问题的字符
            safe = safe.Replace("…", "...")
                      .Replace("，", ",")
                      .Replace("。", ".")
                      .Replace("？", "")
                      .Replace("！", "")
                      .Replace("：", "-")
                      .Replace("；", "-")
                      .Replace("\u201c", "")  // "
                      .Replace("\u201d", "")  // "
                      .Replace("\u2018", "")  // '
                      .Replace("\u2019", "")  // '
                      .Replace("【", "[")
                      .Replace("】", "]")
                      .Replace("（", "(")
                      .Replace("）", ")");

            // 移除多余的空格和下划线
            while (safe.Contains("  "))
                safe = safe.Replace("  ", " ");
            while (safe.Contains("__"))
                safe = safe.Replace("__", "_");

            safe = safe.Trim(' ', '_', '-');

            // 如果清理后为空，使用默认名称
            if (string.IsNullOrWhiteSpace(safe))
                safe = "导出内容";

            // 限制长度（为时间戳和扩展名预留空间）
            if (safe.Length > MaxBaseLength)
                safe = safe.Substring(0, MaxBaseLength).TrimEnd(' ', '_', '-');

            // 添加时间戳
            var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            
            // 确保扩展名格式正确（空字符串时不添加扩展名）
            if (!string.IsNullOrEmpty(extension) && !extension.StartsWith("."))
                extension = "." + extension;

            return $"{safe}_{timestamp}{extension}";
        }

        /// <summary>
        /// 生成安全的文件完整路径
        /// </summary>
        /// <param name="directory">目录路径</param>
        /// <param name="rawTitle">原始标题</param>
        /// <param name="extension">扩展名</param>
        /// <returns>安全的完整路径</returns>
        public static string MakeSafeFilePath(string directory, string rawTitle, string extension)
        {
            var safeFileName = MakeSafeFileName(rawTitle, extension);
            return Path.Combine(directory, safeFileName);
        }

        /// <summary>
        /// 从消息内容中提取安全的文件名
        /// </summary>
        /// <param name="content">消息内容</param>
        /// <param name="maxLength">提取的最大长度</param>
        /// <returns>清理后的标题</returns>
        public static string ExtractTitleFromContent(string content, int maxLength = 50)
        {
            if (string.IsNullOrWhiteSpace(content))
                return "文档";

            // 移除换行符
            var title = content.Replace("\n", " ").Replace("\r", " ").Trim();

            // 限制长度
            if (title.Length > maxLength)
                title = title.Substring(0, maxLength);

            // 移除末尾的省略号和空格
            title = title.TrimEnd('.', ' ', '…');

            if (string.IsNullOrWhiteSpace(title))
                return "文档";

            return title;
        }
    }
}

