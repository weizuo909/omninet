using System;
using System.Text;
using System.Collections.Generic;

namespace AiCallPlatform.Helpers
{
    /// <summary>
    /// 【设置模块】高性能标点符号转换工具
    /// 用于在导出时转换标点符号（中文 ↔ 英文）
    /// </summary>
    public static class PunctuationConverter
    {
        /// <summary>
        /// 标点符号模式
        /// </summary>
        public enum PunctuationMode
        {
            /// <summary>
            /// 保持原样，不转换
            /// </summary>
            KeepOriginal = 0,
            
            /// <summary>
            /// 转换为中文标点
            /// </summary>
            ToChinese = 1,
            
            /// <summary>
            /// 转换为英文标点
            /// </summary>
            ToEnglish = 2
        }

        // 【性能优化】使用静态字典，避免重复创建
        private static readonly Dictionary<char, char> EnglishToChineseMap = new Dictionary<char, char>
        {
            { ',', '，' },  // 逗号
            { '.', '。' },  // 句号
            { '?', '？' },  // 问号
            { '!', '！' },  // 感叹号
            { ';', '；' },  // 分号
            { ':', '：' },  // 冒号
            { '(', '（' },  // 左括号
            { ')', '）' },  // 右括号
            { '[', '【' },  // 左方括号
            { ']', '】' },  // 右方括号
            { '"', '\u201c' },   // 引号（转为左引号，配对处理在下面）
            { '\'', '\u2018' },  // 单引号（转为左单引号）
        };

        private static readonly Dictionary<char, char> ChineseToEnglishMap = new Dictionary<char, char>
        {
            { '，', ',' },  // 逗号
            { '。', '.' },  // 句号
            { '？', '?' },  // 问号
            { '！', '!' },  // 感叹号
            { '；', ';' },  // 分号
            { '：', ':' },  // 冒号
            { '（', '(' },  // 左括号
            { '）', ')' },  // 右括号
            { '【', '[' },  // 左方括号
            { '】', ']' },  // 右方括号
            { '\u201c', '"' },   // 左双引号 "
            { '\u201d', '"' },   // 右双引号 "
            { '\u2018', '\'' },  // 左单引号 '
            { '\u2019', '\'' },  // 右单引号 '
            { '、', ',' },  // 顿号 → 逗号
        };

        /// <summary>
        /// 转换文本中的标点符号
        /// </summary>
        /// <param name="text">原始文本</param>
        /// <param name="mode">转换模式</param>
        /// <returns>转换后的文本</returns>
        public static string Convert(string text, PunctuationMode mode)
        {
            // 【性能保护】空文本直接返回
            if (string.IsNullOrEmpty(text))
                return text;

            // 【性能保护】保持原样模式，直接返回
            if (mode == PunctuationMode.KeepOriginal)
                return text;

            try
            {
                // 【性能优化】使用 StringBuilder 避免频繁字符串拼接
                var sb = new StringBuilder(text.Length);
                bool inCodeBlock = false;  // 是否在代码块中（不转换代码块内容）
                bool inInlineCode = false; // 是否在行内代码中
                int lastBacktickCount = 0; // 上一次连续反引号的数量

                for (int i = 0; i < text.Length; i++)
                {
                    char c = text[i];

                    // 【特殊处理】检测代码块标记（```）
                    if (c == '`')
                    {
                        int backtickCount = 1;
                        while (i + backtickCount < text.Length && text[i + backtickCount] == '`')
                        {
                            backtickCount++;
                        }

                        // 三个或更多反引号表示代码块
                        if (backtickCount >= 3)
                        {
                            inCodeBlock = !inCodeBlock;
                            for (int j = 0; j < backtickCount; j++)
                            {
                                sb.Append('`');
                            }
                            i += backtickCount - 1;
                            continue;
                        }
                        // 单个反引号表示行内代码
                        else if (backtickCount == 1)
                        {
                            inInlineCode = !inInlineCode;
                            sb.Append(c);
                            continue;
                        }
                    }

                    // 【性能保护】代码块和行内代码中的标点不转换
                    if (inCodeBlock || inInlineCode)
                    {
                        sb.Append(c);
                        continue;
                    }

                    // 根据模式转换标点符号
                    if (mode == PunctuationMode.ToChinese)
                    {
                        if (EnglishToChineseMap.TryGetValue(c, out char chineseChar))
                        {
                            // 【特殊处理】英文引号配对转换
                            if (c == '"')
                            {
                                // 简单规则：奇数次出现用左引号，偶数次用右引号
                                int quoteCount = CountCharBefore(text, i, '"');
                                sb.Append(quoteCount % 2 == 0 ? '\u201c' : '\u201d');
                            }
                            else if (c == '\'')
                            {
                                int quoteCount = CountCharBefore(text, i, '\'');
                                sb.Append(quoteCount % 2 == 0 ? '\u2018' : '\u2019');
                            }
                            else
                            {
                                sb.Append(chineseChar);
                            }
                        }
                        else
                        {
                            sb.Append(c);
                        }
                    }
                    else if (mode == PunctuationMode.ToEnglish)
                    {
                        // 【特殊处理】省略号（多字符映射）
                        if (c == '…')
                        {
                            sb.Append("...");
                        }
                        else if (ChineseToEnglishMap.TryGetValue(c, out char englishChar))
                        {
                            sb.Append(englishChar);
                        }
                        else
                        {
                            sb.Append(c);
                        }
                    }
                    else
                    {
                        sb.Append(c);
                    }
                }

                return sb.ToString();
            }
            catch (Exception ex)
            {
                // 【错误保护】转换失败时返回原文本，不崩溃
                System.Diagnostics.Debug.WriteLine($"【标点转换】转换失败: {ex.Message}");
                return text;
            }
        }

        /// <summary>
        /// 【辅助方法】计算指定位置之前某字符出现的次数
        /// </summary>
        private static int CountCharBefore(string text, int position, char target)
        {
            int count = 0;
            for (int i = 0; i < position; i++)
            {
                if (text[i] == target)
                    count++;
            }
            return count;
        }

        /// <summary>
        /// 【快速检测】判断文本中是否包含需要转换的标点符号
        /// </summary>
        /// <param name="text">文本</param>
        /// <param name="mode">转换模式</param>
        /// <returns>是否需要转换</returns>
        public static bool NeedsConversion(string text, PunctuationMode mode)
        {
            if (string.IsNullOrEmpty(text) || mode == PunctuationMode.KeepOriginal)
                return false;

            try
            {
                if (mode == PunctuationMode.ToChinese)
                {
                    // 检查是否包含英文标点
                    foreach (var kvp in EnglishToChineseMap)
                    {
                        if (text.IndexOf(kvp.Key) >= 0)
                            return true;
                    }
                }
                else if (mode == PunctuationMode.ToEnglish)
                {
                    // 检查是否包含中文标点
                    foreach (var kvp in ChineseToEnglishMap)
                    {
                        if (text.IndexOf(kvp.Key) >= 0)
                            return true;
                    }
                }

                return false;
            }
            catch
            {
                // 【错误保护】检测失败时保守返回 true
                return true;
            }
        }

        /// <summary>
        /// 【批量转换】转换消息列表中的所有文本
        /// </summary>
        /// <param name="messages">消息列表</param>
        /// <param name="mode">转换模式</param>
        public static void ConvertMessages(List<Models.Message> messages, PunctuationMode mode)
        {
            if (messages == null || messages.Count == 0 || mode == PunctuationMode.KeepOriginal)
                return;

            try
            {
                foreach (var message in messages)
                {
                    if (!string.IsNullOrEmpty(message.Content))
                    {
                        message.Content = Convert(message.Content, mode);
                    }
                }
            }
            catch (Exception ex)
            {
                // 【错误保护】批量转换失败不崩溃
                System.Diagnostics.Debug.WriteLine($"【标点转换】批量转换失败: {ex.Message}");
            }
        }
    }
}

