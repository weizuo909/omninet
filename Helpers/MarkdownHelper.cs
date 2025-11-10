using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace AiCallPlatform.Helpers
{
    /// <summary>
    /// Markdown渲染助手类
    /// </summary>
    public static class MarkdownHelper
    {
        private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
            .UseAdvancedExtensions()
            .Build();

        /// <summary>
        /// 将Markdown文本转换为FlowDocument
        /// </summary>
        public static FlowDocument ToFlowDocument(string markdown, bool isDarkMode = false)
        {
            if (string.IsNullOrEmpty(markdown))
                return new FlowDocument();

            var doc = new FlowDocument
            {
                FontFamily = new FontFamily("Segoe UI Emoji, Microsoft YaHei, Microsoft YaHei UI"),
                FontSize = 14,
                LineHeight = 20,  // ⭐ 减少行高，避免额外空白
                PagePadding = new Thickness(0),
                Foreground = isDarkMode ? Brushes.White : Brushes.Black  // ⭐ 设置文档整体颜色
            };

            try
            {
                var markdownDoc = Markdown.Parse(markdown, Pipeline);
                ProcessMarkdownDocument(doc, markdownDoc, isDarkMode);
                
                // ⭐ 如果只有一个段落，移除底部margin以减少空白
                if (doc.Blocks.Count == 1 && doc.Blocks.FirstBlock is Paragraph lastPara)
                {
                    lastPara.Margin = new Thickness(0);
                }
                // 如果有多个块，移除最后一个块的底部margin
                else if (doc.Blocks.Count > 0 && doc.Blocks.LastBlock is Paragraph lastBlock)
                {
                    lastBlock.Margin = new Thickness(lastBlock.Margin.Left, lastBlock.Margin.Top, lastBlock.Margin.Right, 0);
                }
            }
            catch
            {
                // 如果解析失败，显示原始文本
                var para = new Paragraph(new Run(markdown))
                {
                    Margin = new Thickness(0),
                    Foreground = isDarkMode ? Brushes.White : Brushes.Black  // ⭐ 自适应主题颜色
                };
                doc.Blocks.Add(para);
            }

            return doc;
        }

        private static void ProcessMarkdownDocument(FlowDocument doc, MarkdownDocument markdownDoc, bool isDarkMode)
        {
            foreach (var block in markdownDoc)
            {
                ProcessBlock(doc, block, isDarkMode);
            }
        }

        private static void ProcessBlock(FlowDocument doc, Markdig.Syntax.Block block, bool isDarkMode)
        {
            // C# 7.3 兼容的类型检查
            if (block is HeadingBlock)
            {
                AddHeading(doc, (HeadingBlock)block, isDarkMode);
            }
            else if (block is ParagraphBlock)
            {
                AddParagraph(doc, (ParagraphBlock)block, isDarkMode);
            }
            else if (block is CodeBlock)
            {
                AddCodeBlock(doc, (CodeBlock)block, isDarkMode);
            }
            else if (block is ListBlock)
            {
                AddList(doc, (ListBlock)block, isDarkMode);
            }
            else if (block is ThematicBreakBlock)
            {
                AddHorizontalRule(doc, isDarkMode);
            }
            else if (block is QuoteBlock)
            {
                AddQuote(doc, (QuoteBlock)block, isDarkMode);
            }
            else if (block is LeafBlock)
            {
                // 其他类型的块，尝试作为段落处理
                var leafBlock = (LeafBlock)block;
                var para = new Paragraph();
                if (leafBlock.Inline != null)
                {
                    ProcessInlines(para, leafBlock.Inline, isDarkMode);
                }
                doc.Blocks.Add(para);
            }
        }

        private static void AddHeading(FlowDocument doc, HeadingBlock heading, bool isDarkMode)
        {
            var para = new Paragraph
            {
                Margin = new Thickness(0, heading.Level == 1 ? 16 : 12, 0, 8)
            };

            // 根据标题级别设置字体大小（C# 7.3 兼容语法）
            double fontSize;
            switch (heading.Level)
            {
                case 1:
                    fontSize = 24.0;
                    break;
                case 2:
                    fontSize = 20.0;
                    break;
                case 3:
                    fontSize = 18.0;
                    break;
                case 4:
                    fontSize = 16.0;
                    break;
                default:
                    fontSize = 14.0;
                    break;
            }

            para.FontSize = fontSize;
            para.FontWeight = FontWeights.Bold;
            para.Foreground = isDarkMode ? Brushes.White : Brushes.Black;

            if (heading.Inline != null)
            {
                ProcessInlines(para, heading.Inline, isDarkMode);
            }

            doc.Blocks.Add(para);
        }

        private static void AddParagraph(FlowDocument doc, ParagraphBlock paragraph, bool isDarkMode)
        {
            var para = new Paragraph
            {
                Margin = new Thickness(0, 0, 0, 6),  // ⭐ 进一步减少底部间距
                TextAlignment = TextAlignment.Left,
                Foreground = isDarkMode ? Brushes.White : Brushes.Black,  // ⭐ 自适应主题颜色
                LineHeight = 20  // ⭐ 段落内行高
            };

            if (paragraph.Inline != null)
            {
                ProcessInlines(para, paragraph.Inline, isDarkMode);
            }

            doc.Blocks.Add(para);
        }

        private static void AddCodeBlock(FlowDocument doc, CodeBlock codeBlock, bool isDarkMode)
        {
            var code = codeBlock is FencedCodeBlock fenced
                ? string.Join("\n", fenced.Lines)
                : codeBlock.Lines.ToString();

            var run = new Run(code)
            {
                Foreground = isDarkMode 
                    ? new SolidColorBrush(Color.FromRgb(230, 230, 230))  // ⭐ 暗夜：浅灰色文本
                    : new SolidColorBrush(Color.FromRgb(51, 51, 51))     // ⭐ 明亮：深色文本
            };

            var para = new Paragraph
            {
                Margin = new Thickness(0, 0, 0, 12),
                Padding = new Thickness(12),
                Background = isDarkMode 
                    ? new SolidColorBrush(Color.FromRgb(45, 45, 48))     // ⭐ 暗夜：深灰背景
                    : new SolidColorBrush(Color.FromRgb(246, 248, 250)),  // ⭐ 明亮：浅灰背景
                BorderBrush = isDarkMode 
                    ? new SolidColorBrush(Color.FromRgb(70, 70, 70))      // ⭐ 暗夜：中灰边框
                    : new SolidColorBrush(Color.FromRgb(200, 200, 200)),  // ⭐ 明亮：浅灰边框
                BorderThickness = new Thickness(1),
                FontFamily = new FontFamily("Consolas, Courier New")
            };

            para.Inlines.Add(run);
            doc.Blocks.Add(para);
        }

        private static void AddList(FlowDocument doc, ListBlock list, bool isDarkMode)
        {
            var wpfList = new List
            {
                Margin = new Thickness(0, 0, 0, 12),
                MarkerStyle = list.IsOrdered ? TextMarkerStyle.Decimal : TextMarkerStyle.Disc,
                Foreground = isDarkMode ? Brushes.White : Brushes.Black  // ⭐ 自适应主题颜色
            };

            foreach (var item in list)
            {
                if (item is ListItemBlock listItem)
                {
                    var listItemElement = new ListItem();

                    foreach (var block in listItem)
                    {
                        if (block is ParagraphBlock para && para.Inline != null)
                        {
                            var paragraph = new Paragraph
                            {
                                Foreground = isDarkMode ? Brushes.White : Brushes.Black  // ⭐ 自适应主题颜色
                            };
                            ProcessInlines(paragraph, para.Inline, isDarkMode);
                            listItemElement.Blocks.Add(paragraph);
                        }
                    }

                    wpfList.ListItems.Add(listItemElement);
                }
            }

            doc.Blocks.Add(wpfList);
        }

        private static void AddHorizontalRule(FlowDocument doc, bool isDarkMode)
        {
            var para = new Paragraph
            {
                Margin = new Thickness(0, 12, 0, 12),
                BorderBrush = isDarkMode ? new SolidColorBrush(Color.FromRgb(60, 60, 60)) : new SolidColorBrush(Color.FromRgb(200, 200, 200)),
                BorderThickness = new Thickness(0, 1, 0, 0)
            };

            doc.Blocks.Add(para);
        }

        private static void AddQuote(FlowDocument doc, QuoteBlock quote, bool isDarkMode)
        {
            var section = new Section
            {
                Margin = new Thickness(0, 0, 0, 12),
                Padding = new Thickness(12, 8, 12, 8),
                BorderBrush = isDarkMode 
                    ? new SolidColorBrush(Color.FromRgb(100, 100, 100))  // ⭐ 暗夜：中灰边框
                    : new SolidColorBrush(Color.FromRgb(200, 200, 200)), // ⭐ 明亮：浅灰边框
                BorderThickness = new Thickness(4, 0, 0, 0),
                Background = isDarkMode 
                    ? new SolidColorBrush(Color.FromRgb(40, 40, 45))     // ⭐ 暗夜：深灰背景
                    : new SolidColorBrush(Color.FromRgb(250, 250, 250)), // ⭐ 明亮：浅灰背景
                Foreground = isDarkMode 
                    ? new SolidColorBrush(Color.FromRgb(220, 220, 220))  // ⭐ 暗夜：浅灰文本
                    : new SolidColorBrush(Color.FromRgb(51, 51, 51))     // ⭐ 明亮：深色文本
            };

            foreach (var block in quote)
            {
                if (block is ParagraphBlock para)
                {
                    var paragraph = new Paragraph
                    {
                        Foreground = isDarkMode 
                            ? new SolidColorBrush(Color.FromRgb(220, 220, 220))  // ⭐ 暗夜：浅灰文本
                            : new SolidColorBrush(Color.FromRgb(51, 51, 51)),    // ⭐ 明亮：深色文本
                        Margin = new Thickness(0)
                    };
                    if (para.Inline != null)
                    {
                        ProcessInlines(paragraph, para.Inline, isDarkMode);
                    }
                    section.Blocks.Add(paragraph);
                }
            }

            doc.Blocks.Add(section);
        }

        private static void ProcessInlines(Paragraph para, Markdig.Syntax.Inlines.ContainerInline inline, bool isDarkMode)
        {
            foreach (var child in inline)
            {
                ProcessInline(para, child, isDarkMode);
            }
        }

        private static void ProcessInline(Paragraph para, Markdig.Syntax.Inlines.Inline inline, bool isDarkMode)
        {
            // C# 7.3 兼容的类型检查
            if (inline is LiteralInline)
            {
                var literal = (LiteralInline)inline;
                para.Inlines.Add(new Run(literal.Content.ToString()));
            }
            else if (inline is EmphasisInline)
            {
                var emphasis = (EmphasisInline)inline;
                var emphasisRun = new Span();
                if (emphasis.DelimiterCount == 2) // **粗体**
                {
                    emphasisRun.FontWeight = FontWeights.Bold;
                }
                else if (emphasis.DelimiterCount == 1) // *斜体*
                {
                    emphasisRun.FontStyle = FontStyles.Italic;
                }
                foreach (var child in emphasis)
                {
                    ProcessInline(para, child, isDarkMode, emphasisRun);
                }
                para.Inlines.Add(emphasisRun);
            }
            else if (inline is CodeInline)
            {
                var code = (CodeInline)inline;
                var codeRun = new Run(code.Content)
                {
                    FontFamily = new FontFamily("Consolas, Courier New"),
                    Background = isDarkMode 
                        ? new SolidColorBrush(Color.FromRgb(45, 45, 48))     // ⭐ 暗夜：深灰背景
                        : new SolidColorBrush(Color.FromRgb(240, 240, 240)), // ⭐ 明亮：浅灰背景
                    Foreground = isDarkMode 
                        ? new SolidColorBrush(Color.FromRgb(230, 100, 100))  // ⭐ 暗夜：浅红色
                        : new SolidColorBrush(Color.FromRgb(200, 0, 0))      // ⭐ 明亮：深红色
                };
                para.Inlines.Add(codeRun);
            }
            else if (inline is LineBreakInline)
            {
                para.Inlines.Add(new LineBreak());
            }
            else if (inline is Markdig.Syntax.Inlines.ContainerInline)
            {
                var container = (Markdig.Syntax.Inlines.ContainerInline)inline;
                foreach (var child in container)
                {
                    ProcessInline(para, child, isDarkMode);
                }
            }
        }

        private static void ProcessInline(Paragraph para, Markdig.Syntax.Inlines.Inline inline, bool isDarkMode, Span parentSpan)
        {
            // C# 7.3 兼容的类型检查
            if (inline is LiteralInline)
            {
                var literal = (LiteralInline)inline;
                parentSpan.Inlines.Add(new Run(literal.Content.ToString()));
            }
            else if (inline is LineBreakInline)
            {
                parentSpan.Inlines.Add(new LineBreak());
            }
            else if (inline is Markdig.Syntax.Inlines.ContainerInline)
            {
                var container = (Markdig.Syntax.Inlines.ContainerInline)inline;
                foreach (var child in container)
                {
                    ProcessInline(para, child, isDarkMode, parentSpan);
                }
            }
        }
    }
}

