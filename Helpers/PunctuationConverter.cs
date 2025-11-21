using System;
using System.Text;
using System.Collections.Generic;
using System.Text.RegularExpressions;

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
                // 【调试】输出转换前的文本（前100字符）
                System.Diagnostics.Debug.WriteLine($"【标点转换-开始】模式={mode}, 文本长度={text.Length}");
                System.Diagnostics.Debug.WriteLine($"【标点转换-内容预览】{text.Substring(0, Math.Min(100, text.Length)).Replace("\n", "\\n").Replace("\r", "\\r")}");
                
                // 【关键优化】使用正则表达式预先标记所有需要保护的位置
                HashSet<int> protectedPositions = new HashSet<int>();

                // 1. 标记列表/目录编号中的点号位置
                //    匹配模式1：行首或换行后 + 可选空白 + 数字 + 点号 + (空白或非数字)
                //    示例：\n1. 文本、\n1.文本、\n  10. 文本
                Regex listNumberPattern1 = new Regex(@"(?:^|\n)(\s*)(\d+)(\.)(?=\s|\D)", RegexOptions.Multiline);
                var matches1 = listNumberPattern1.Matches(text);
                System.Diagnostics.Debug.WriteLine($"【列表编号匹配1】找到 {matches1.Count} 个匹配");
                foreach (Match match in matches1)
                {
                    // 保护点号的位置（第3个捕获组）
                    int dotPosition = match.Groups[3].Index;
                    protectedPositions.Add(dotPosition);
                    
                    System.Diagnostics.Debug.WriteLine($"【列表编号保护1】位置 {dotPosition}: '{ExtractContext(text, dotPosition, 5, 10)}' | 完整匹配: '{match.Value.Replace("\n", "\\n")}'");
                }
                
                // 匹配模式2：专门处理目录格式（如果有中文标点在前面）
                //    示例：二、研发活动实质性判断\n1. 创新目标分析
                Regex listNumberPattern2 = new Regex(@"([、，。；！？])\s*\n+\s*(\d+)(\.)(?=\s|\D)", RegexOptions.Multiline);
                foreach (Match match in listNumberPattern2.Matches(text))
                {
                    int dotPosition = match.Groups[3].Index;
                    protectedPositions.Add(dotPosition);
                    
                    System.Diagnostics.Debug.WriteLine($"【列表编号保护2】位置 {dotPosition}: {ExtractContext(text, dotPosition, 5, 10)}");
                }
                
                // 匹配模式3：单独一行的数字+点号（常见于 Word 生成的格式）
                //    示例：\n1.\n、\n10.\n
                Regex listNumberPattern3 = new Regex(@"(?:^|\n)(\s*)(\d+)(\.)(\s*)(?=\n|$)", RegexOptions.Multiline);
                foreach (Match match in listNumberPattern3.Matches(text))
                {
                    int dotPosition = match.Groups[3].Index;
                    protectedPositions.Add(dotPosition);
                    
                    System.Diagnostics.Debug.WriteLine($"【列表编号保护3】位置 {dotPosition}: {ExtractContext(text, dotPosition, 5, 10)}");
                }
                
                // 【新增】匹配模式4：最宽松的列表编号模式
                //    只要是数字+点号，都保护（避免漏掉任何情况）
                Regex listNumberPattern4 = new Regex(@"(\d+)(\.)", RegexOptions.Multiline);
                var matches4 = listNumberPattern4.Matches(text);
                System.Diagnostics.Debug.WriteLine($"【列表编号匹配4-最宽松】找到 {matches4.Count} 个匹配");
                foreach (Match match in matches4)
                {
                    int dotPosition = match.Groups[2].Index;
                    // 检查是否真的是列表（后面不是数字）
                    if (dotPosition + 1 < text.Length)
                    {
                        char nextChar = text[dotPosition + 1];
                        if (!char.IsDigit(nextChar))
                        {
                            protectedPositions.Add(dotPosition);
                            System.Diagnostics.Debug.WriteLine($"【列表编号保护4】位置 {dotPosition}: '{ExtractContext(text, dotPosition, 5, 10)}' | 后一字符: '{nextChar}'");
                        }
                    }
                }

                // 2. 标记数字之间的标点位置（如 1.5、3,000、2:30）
                Regex numberPunctuationPattern = new Regex(@"(\d)([.,:]|，|。|：)(\d)");
                foreach (Match match in numberPunctuationPattern.Matches(text))
                {
                    // 保护标点的位置（第2个捕获组）
                    int punctuationPosition = match.Groups[2].Index;
                    protectedPositions.Add(punctuationPosition);
                }

                // 【性能优化】使用 StringBuilder 避免频繁字符串拼接
                var sb = new StringBuilder(text.Length);
                bool inCodeBlock = false;  // 是否在代码块中（不转换代码块内容）
                bool inInlineCode = false; // 是否在行内代码中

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

                    // 【关键保护】如果当前位置在保护列表中，不转换
                    if (protectedPositions.Contains(i))
                    {
                        sb.Append(c);
                        System.Diagnostics.Debug.WriteLine($"【保护】位置 {i} 的字符 '{c}' 被保护，不转换");
                        continue;
                    }

                    // 根据模式转换标点符号
                    if (mode == PunctuationMode.ToChinese)
                    {
                        // 【额外保护】如果是点号，检查前面是否是数字（最后的保护措施）
                        if (c == '.' && i > 0 && char.IsDigit(text[i - 1]))
                        {
                            // 检查后面是否不是数字
                            bool isListNumber = true;
                            if (i + 1 < text.Length && char.IsDigit(text[i + 1]))
                            {
                                isListNumber = false; // 是小数，不是列表
                            }
                            
                            if (isListNumber)
                            {
                                sb.Append(c); // 保持原样
                                System.Diagnostics.Debug.WriteLine($"【额外保护】位置 {i} 的列表编号点号 '.' 被保护 | 前:{text[i-1]} 后:{(i+1<text.Length ? text[i+1].ToString() : "EOF")}");
                                continue;
                            }
                        }
                        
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
                                // 【调试】检查点号转换
                                if (c == '.' && chineseChar == '。')
                                {
                                    System.Diagnostics.Debug.WriteLine($"【转换】位置 {i} 的点号 '.' → '。' | 上下文: '{ExtractContext(text, i, 10, 10)}'");
                                }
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

                var result = sb.ToString();
                
                // 【调试】输出转换结果（前100字符）
                System.Diagnostics.Debug.WriteLine($"【标点转换-完成】保护了 {protectedPositions.Count} 个位置");
                System.Diagnostics.Debug.WriteLine($"【标点转换-结果预览】{result.Substring(0, Math.Min(100, result.Length)).Replace("\n", "\\n").Replace("\r", "\\r")}");
                
                return result;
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
        /// 【辅助方法】提取指定位置的上下文（用于调试日志）
        /// </summary>
        private static string ExtractContext(string text, int position, int beforeChars, int afterChars)
        {
            try
            {
                int start = Math.Max(0, position - beforeChars);
                int end = Math.Min(text.Length, position + afterChars + 1);
                string context = text.Substring(start, end - start);
                // 替换换行符为可见字符
                context = context.Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t");
                return context;
            }
            catch
            {
                return "[无法提取上下文]";
            }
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

