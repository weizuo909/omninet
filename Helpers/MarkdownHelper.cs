using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Markdig.Extensions.Mathematics;

namespace OMNINET.Helpers
{
    /// <summary>
    /// 代码块信息类，用于保存代码块的完整信息
    /// </summary>
    public class CodeBlockInfo
    {
        public string Code { get; set; }
        public string Language { get; set; }
        public OMNINET.Models.Message Message { get; set; }
    }

    /// <summary>
    /// Markdown渲染助手类
    /// </summary>
    public static class MarkdownHelper
    {
        private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
            .UseAdvancedExtensions()
            .UseMathematics()  // ⭐ 显式启用数学扩展
            .Build();

        /// <summary>
        /// 将Markdown文本转换为FlowDocument
        /// </summary>
        public static FlowDocument ToFlowDocument(string markdown, bool isDarkMode = false, object dataContext = null)
        {
            if (string.IsNullOrEmpty(markdown))
                return new FlowDocument();

            var doc = new FlowDocument
            {
                FontFamily = new FontFamily("Segoe UI Emoji, Microsoft YaHei, Microsoft YaHei UI"),
                FontSize = 14,
                LineHeight = 20,  // ⭐ 减少行高，避免额外空白
                PagePadding = new Thickness(0),
                Foreground = isDarkMode ? Brushes.White : Brushes.Black,  // ⭐ 设置文档整体颜色
                Tag = dataContext  // ⭐ 保存数据上下文（Message对象）
            };

            try
            {
                var markdownDoc = Markdown.Parse(markdown, Pipeline);
                ProcessMarkdownDocument(doc, markdownDoc, isDarkMode, dataContext);
                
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

        private static void ProcessMarkdownDocument(FlowDocument doc, MarkdownDocument markdownDoc, bool isDarkMode, object dataContext)
        {
            foreach (var block in markdownDoc)
            {
                ProcessBlock(doc, block, isDarkMode, dataContext);
            }
        }

        private static void ProcessBlock(FlowDocument doc, Markdig.Syntax.Block block, bool isDarkMode, object dataContext)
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
                AddCodeBlock(doc, (CodeBlock)block, isDarkMode, dataContext);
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
            else if (block is MathBlock)
            {
                AddMathBlock(doc, (MathBlock)block, isDarkMode);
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

        private static void AddCodeBlock(FlowDocument doc, CodeBlock codeBlock, bool isDarkMode, object dataContext)
        {
            var code = codeBlock is FencedCodeBlock fenced
                ? string.Join("\n", fenced.Lines)
                : codeBlock.Lines.ToString();

            // 获取语言标识（如果有）
            var language = codeBlock is FencedCodeBlock fencedBlock ? fencedBlock.Info : string.Empty;

            // 创建包含代码块和复制按钮的容器
            var containerBorder = new Border
            {
                Margin = new Thickness(0, 0, 0, 12),
                Background = isDarkMode 
                    ? new SolidColorBrush(Color.FromRgb(45, 45, 48))     // 暗夜：深灰背景
                    : new SolidColorBrush(Color.FromRgb(246, 248, 250)),  // 明亮：浅灰背景
                BorderBrush = isDarkMode 
                    ? new SolidColorBrush(Color.FromRgb(70, 70, 70))      // 暗夜：中灰边框
                    : new SolidColorBrush(Color.FromRgb(200, 200, 200)),  // 明亮：浅灰边框
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                IsHitTestVisible = true  // 允许接收鼠标事件
            };

            var mainGrid = new Grid();
            mainGrid.IsHitTestVisible = true;  // 允许接收鼠标事件
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // 顶部工具栏（包含语言标识和复制按钮）
            var toolbarBorder = new Border
            {
                Background = isDarkMode
                    ? new SolidColorBrush(Color.FromRgb(35, 35, 38))
                    : new SolidColorBrush(Color.FromRgb(240, 242, 245)),
                BorderBrush = isDarkMode
                    ? new SolidColorBrush(Color.FromRgb(70, 70, 70))
                    : new SolidColorBrush(Color.FromRgb(200, 200, 200)),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(12, 6, 8, 6),
                IsHitTestVisible = true  // 允许接收鼠标事件
            };

            var toolbarGrid = new Grid();
            toolbarGrid.IsHitTestVisible = true;  // 允许接收鼠标事件
            toolbarGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            toolbarGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // 语言标识
            if (!string.IsNullOrEmpty(language))
            {
                var languageText = new TextBlock
                {
                    Text = language,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = isDarkMode
                        ? new SolidColorBrush(Color.FromRgb(160, 160, 160))
                        : new SolidColorBrush(Color.FromRgb(100, 100, 100)),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 8, 0)
                };
                Grid.SetColumn(languageText, 0);
                toolbarGrid.Children.Add(languageText);
            }

            // 复制按钮
            var copyButton = new Button
            {
                Content = "📋 复制代码",
                FontSize = 11,
                Padding = new Thickness(8, 4, 8, 4),
                Background = Brushes.Transparent,
                Foreground = isDarkMode
                    ? new SolidColorBrush(Color.FromRgb(180, 180, 180))
                    : new SolidColorBrush(Color.FromRgb(80, 80, 80)),
                BorderBrush = isDarkMode
                    ? new SolidColorBrush(Color.FromRgb(90, 90, 90))
                    : new SolidColorBrush(Color.FromRgb(180, 180, 180)),
                BorderThickness = new Thickness(1),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = "复制代码块内容",
                Tag = code,  // 将代码内容存储在 Tag 中
                IsHitTestVisible = true,  // 允许接收鼠标事件
                Focusable = true  // 允许获得焦点
            };

            // 设置按钮样式
            var buttonStyle = new Style(typeof(Border));
            var template = new ControlTemplate(typeof(Button));
            var templateBorder = new FrameworkElementFactory(typeof(Border));
            templateBorder.Name = "border";
            templateBorder.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            templateBorder.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            templateBorder.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            templateBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            templateBorder.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));
            
            var contentPresenter = new FrameworkElementFactory(typeof(ContentPresenter));
            contentPresenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            contentPresenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            templateBorder.AppendChild(contentPresenter);
            
            template.VisualTree = templateBorder;

            // 添加鼠标悬停效果
            var hoverTrigger = new System.Windows.Trigger { Property = Button.IsMouseOverProperty, Value = true };
            hoverTrigger.Setters.Add(new Setter(Button.BackgroundProperty, 
                isDarkMode 
                    ? new SolidColorBrush(Color.FromRgb(60, 60, 65))
                    : new SolidColorBrush(Color.FromRgb(230, 232, 235))));
            template.Triggers.Add(hoverTrigger);

            copyButton.Template = template;

            // 复制按钮点击事件（异步、丝滑、防重复点击）
            copyButton.Click += async (sender, e) =>
            {
                var btn = sender as Button;
                if (btn == null || !btn.IsEnabled) return;
                
                if (btn.Tag is string codeContent)
                {
                    // 立即禁用按钮，防止重复点击
                    btn.IsEnabled = false;
                    
                    var originalContent = btn.Content;
                    var originalForeground = btn.Foreground;
                    
                    // 异步复制到剪贴板（在独立STA线程执行，不阻塞UI）
                    bool success = await CopyToClipboardAsync(codeContent);
                    
                    // 丝滑反馈
                    if (success)
                    {
                        btn.Content = "✓ 已复制";
                        btn.Foreground = new SolidColorBrush(Color.FromRgb(76, 175, 80));  // 绿色
                    }
                    else
                    {
                        btn.Content = "✗ 重试";
                        btn.Foreground = new SolidColorBrush(Color.FromRgb(231, 76, 60));  // 红色
                    }
                    
                    // 1秒后恢复原始状态（缩短等待时间）
                    await System.Threading.Tasks.Task.Delay(1000);
                    btn.Content = originalContent;
                    btn.Foreground = originalForeground;
                    btn.IsEnabled = true;
                }
            };

            Grid.SetColumn(copyButton, 1);
            toolbarGrid.Children.Add(copyButton);
            toolbarBorder.Child = toolbarGrid;
            Grid.SetRow(toolbarBorder, 0);
            mainGrid.Children.Add(toolbarBorder);

            // 代码内容区域
            var codeTextBox = new TextBox
            {
                Text = code,
                IsReadOnly = true,
                FontFamily = new FontFamily("Microsoft YaHei"),
                FontSize = 14,
                Foreground = isDarkMode 
                    ? new SolidColorBrush(Color.FromRgb(230, 230, 230))
                    : new SolidColorBrush(Color.FromRgb(51, 51, 51)),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(12),
                TextWrapping = TextWrapping.NoWrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                IsTabStop = false,
                Cursor = System.Windows.Input.Cursors.IBeam,
                Tag = new CodeBlockInfo  // ⭐ 保存代码块完整信息，用于引用和复制
                {
                    Code = code,
                    Language = language,
                    Message = dataContext as OMNINET.Models.Message
                }
            };

            // ⭐ 为代码块添加右键菜单
            var contextMenu = new ContextMenu();
            
            // ⭐ 创建CodeBlockInfo对象，用于菜单项
            var codeBlockInfo = new CodeBlockInfo
            {
                Code = code,
                Language = language,
                Message = dataContext as OMNINET.Models.Message
            };
            
            var copyMenuItem = new MenuItem { Header = "📋 复制消息", Tag = codeBlockInfo };
            copyMenuItem.Click += (s, e) =>
            {
                if (Application.Current.MainWindow is Window mainWindow)
                {
                    var method = mainWindow.GetType().GetMethod("CopyMessage_Click",
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    method?.Invoke(mainWindow, new object[] { s, e });
                }
            };
            contextMenu.Items.Add(copyMenuItem);

            var quoteMenuItem = new MenuItem { Header = "📑 复制为引用", Tag = codeBlockInfo };
            quoteMenuItem.Click += (s, e) =>
            {
                if (Application.Current.MainWindow is Window mainWindow)
                {
                    var method = mainWindow.GetType().GetMethod("CopyAsQuote_Click",
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    method?.Invoke(mainWindow, new object[] { s, e });
                }
            };
            contextMenu.Items.Add(quoteMenuItem);

            contextMenu.Items.Add(new Separator());

            var phraseMenuItem = new MenuItem { Header = "💬 添加为快捷短语", Tag = codeBlockInfo };
            phraseMenuItem.Click += (s, e) =>
            {
                if (Application.Current.MainWindow is Window mainWindow)
                {
                    var method = mainWindow.GetType().GetMethod("AddToQuickPhrase_Click",
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    method?.Invoke(mainWindow, new object[] { s, e });
                }
            };
            contextMenu.Items.Add(phraseMenuItem);

            codeTextBox.ContextMenu = contextMenu;

            Grid.SetRow(codeTextBox, 1);
            mainGrid.Children.Add(codeTextBox);

            containerBorder.Child = mainGrid;

            // 使用 BlockUIContainer 将整个容器添加到 FlowDocument
            var blockContainer = new BlockUIContainer(containerBorder)
            {
                Margin = new Thickness(0),
                IsEnabled = true  // 确保容器已启用
            };

            doc.Blocks.Add(blockContainer);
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
                                Foreground = isDarkMode ? Brushes.White : Brushes.Black,  // ⭐ 自适应主题颜色
                                Margin = new Thickness(0)  // 移除段落额外边距
                            };
                            ProcessInlines(paragraph, para.Inline, isDarkMode);
                            listItemElement.Blocks.Add(paragraph);
                        }
                        else if (block is ListBlock nestedList)
                        {
                            // ⭐ 处理嵌套列表
                            var nestedDoc = new FlowDocument();
                            AddList(nestedDoc, nestedList, isDarkMode);
                            foreach (var nestedBlock in nestedDoc.Blocks)
                            {
                                listItemElement.Blocks.Add(nestedBlock);
                            }
                        }
                        else
                        {
                            // ⭐ 处理其他类型的block（如代码块等）
                            System.Diagnostics.Debug.WriteLine($"⚠️ 列表项中未处理的Block类型: {block.GetType().Name}");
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

        private static void AddMathBlock(FlowDocument doc, MathBlock mathBlock, bool isDarkMode)
        {
            // 获取数学公式内容
            var mathContent = mathBlock.Lines.ToString();
            
            var para = new Paragraph
            {
                Margin = new Thickness(0, 8, 0, 8),
                TextAlignment = TextAlignment.Center,  // 块级公式居中显示
                Foreground = isDarkMode 
                    ? new SolidColorBrush(Color.FromRgb(100, 200, 255))  // ⭐ 暗夜：浅蓝色
                    : new SolidColorBrush(Color.FromRgb(0, 100, 200))    // ⭐ 明亮：深蓝色
            };

            var mathRun = new Run(mathContent)
            {
                FontFamily = new FontFamily("Cambria Math, Microsoft YaHei"),
                FontSize = 16,  // 块级公式稍大一些
                FontStyle = FontStyles.Italic
            };

            para.Inlines.Add(mathRun);
            doc.Blocks.Add(para);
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
            else if (inline is LinkInline)
            {
                var link = (LinkInline)inline;
                var hyperlink = new Hyperlink
                {
                    NavigateUri = new Uri(link.Url, UriKind.RelativeOrAbsolute),
                    Foreground = isDarkMode 
                        ? new SolidColorBrush(Color.FromRgb(100, 181, 246))  // ⭐ 暗夜：浅蓝色
                        : new SolidColorBrush(Color.FromRgb(33, 150, 243))   // ⭐ 明亮：蓝色
                };
                
                // 处理链接中的子元素
                foreach (var child in link)
                {
                    ProcessInline(para, child, isDarkMode, hyperlink);
                }
                
                // 如果链接为空（只有URL），显示URL
                if (hyperlink.Inlines.Count == 0)
                {
                    hyperlink.Inlines.Add(new Run(link.Url));
                }
                
                para.Inlines.Add(hyperlink);
            }
            else if (inline is CodeInline)
            {
                var code = (CodeInline)inline;
                var codeRun = new Run(code.Content)
                {
                    FontFamily = new FontFamily("Microsoft YaHei"),
                    Background = isDarkMode 
                        ? new SolidColorBrush(Color.FromRgb(45, 45, 48))     // ⭐ 暗夜：深灰背景
                        : new SolidColorBrush(Color.FromRgb(240, 240, 240)), // ⭐ 明亮：浅灰背景
                    Foreground = isDarkMode 
                        ? new SolidColorBrush(Color.FromRgb(230, 100, 100))  // ⭐ 暗夜：浅红色
                        : new SolidColorBrush(Color.FromRgb(200, 0, 0))      // ⭐ 明亮：深红色
                };
                para.Inlines.Add(codeRun);
            }
            else if (inline is MathInline)
            {
                var math = (MathInline)inline;
                // 渲染数学公式为纯文本（保留原始内容但不显示$符号）
                var mathRun = new Run(math.Content.ToString())
                {
                    FontFamily = new FontFamily("Cambria Math, Microsoft YaHei"),
                    FontStyle = FontStyles.Italic,
                    Foreground = isDarkMode 
                        ? new SolidColorBrush(Color.FromRgb(100, 200, 255))  // ⭐ 暗夜：浅蓝色
                        : new SolidColorBrush(Color.FromRgb(0, 100, 200))    // ⭐ 明亮：深蓝色
                };
                para.Inlines.Add(mathRun);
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
            else
            {
                // ⭐ 对于未处理的类型，尝试提取文本内容
                System.Diagnostics.Debug.WriteLine($"⚠️ 未处理的Inline类型: {inline.GetType().Name}");
                
                // 尝试通过反射获取文本内容
                try
                {
                    // 尝试 Content 属性（LiteralInline 等）
                    var contentProperty = inline.GetType().GetProperty("Content");
                    if (contentProperty != null)
                    {
                        var content = contentProperty.GetValue(inline);
                        if (content != null && content.ToString().Length > 0)
                        {
                            para.Inlines.Add(new Run(content.ToString()));
                            return;
                        }
                    }
                    
                    // 尝试 Text 属性
                    var textProperty = inline.GetType().GetProperty("Text");
                    if (textProperty != null)
                    {
                        var text = textProperty.GetValue(inline);
                        if (text != null && !string.IsNullOrEmpty(text.ToString()))
                        {
                            para.Inlines.Add(new Run(text.ToString()));
                            return;
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"✗ 提取Inline内容失败: {ex.Message}");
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
            else if (inline is LinkInline)
            {
                var link = (LinkInline)inline;
                var hyperlink = new Hyperlink
                {
                    NavigateUri = new Uri(link.Url, UriKind.RelativeOrAbsolute),
                    Foreground = isDarkMode 
                        ? new SolidColorBrush(Color.FromRgb(100, 181, 246))
                        : new SolidColorBrush(Color.FromRgb(33, 150, 243))
                };
                
                foreach (var child in link)
                {
                    ProcessInline(para, child, isDarkMode, hyperlink);
                }
                
                if (hyperlink.Inlines.Count == 0)
                {
                    hyperlink.Inlines.Add(new Run(link.Url));
                }
                
                parentSpan.Inlines.Add(hyperlink);
            }
            else if (inline is CodeInline)
            {
                var code = (CodeInline)inline;
                var codeRun = new Run(code.Content)
                {
                    FontFamily = new FontFamily("Microsoft YaHei"),
                    Background = isDarkMode 
                        ? new SolidColorBrush(Color.FromRgb(45, 45, 48))
                        : new SolidColorBrush(Color.FromRgb(240, 240, 240)),
                    Foreground = isDarkMode 
                        ? new SolidColorBrush(Color.FromRgb(230, 100, 100))
                        : new SolidColorBrush(Color.FromRgb(200, 0, 0))
                };
                parentSpan.Inlines.Add(codeRun);
            }
            else if (inline is MathInline)
            {
                var math = (MathInline)inline;
                // 渲染数学公式为纯文本（保留原始内容但不显示$符号）
                var mathRun = new Run(math.Content.ToString())
                {
                    FontFamily = new FontFamily("Cambria Math, Microsoft YaHei"),
                    FontStyle = FontStyles.Italic,
                    Foreground = isDarkMode 
                        ? new SolidColorBrush(Color.FromRgb(100, 200, 255))  // ⭐ 暗夜：浅蓝色
                        : new SolidColorBrush(Color.FromRgb(0, 100, 200))    // ⭐ 明亮：深蓝色
                };
                parentSpan.Inlines.Add(mathRun);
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
            else
            {
                // ⭐ 对于未处理的类型，尝试提取文本内容
                System.Diagnostics.Debug.WriteLine($"⚠️ 未处理的Inline类型(Span): {inline.GetType().Name}");
                
                // 尝试通过反射获取文本内容
                try
                {
                    // 尝试 Content 属性
                    var contentProperty = inline.GetType().GetProperty("Content");
                    if (contentProperty != null)
                    {
                        var content = contentProperty.GetValue(inline);
                        if (content != null && content.ToString().Length > 0)
                        {
                            parentSpan.Inlines.Add(new Run(content.ToString()));
                            return;
                        }
                    }
                    
                    // 尝试 Text 属性
                    var textProperty = inline.GetType().GetProperty("Text");
                    if (textProperty != null)
                    {
                        var text = textProperty.GetValue(inline);
                        if (text != null && !string.IsNullOrEmpty(text.ToString()))
                        {
                            parentSpan.Inlines.Add(new Run(text.ToString()));
                            return;
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"✗ 提取Inline内容失败: {ex.Message}");
                }
            }
        }
        
        /// <summary>
        /// 异步复制到剪贴板（使用独立STA线程，完全不阻塞UI）
        /// </summary>
        private static System.Threading.Tasks.Task<bool> CopyToClipboardAsync(string text, int maxRetries = 3)
        {
            var tcs = new System.Threading.Tasks.TaskCompletionSource<bool>();
            
            // 在独立的STA线程中执行剪贴板操作，完全不阻塞UI
            var thread = new System.Threading.Thread(() =>
            {
                for (int i = 0; i < maxRetries; i++)
                {
                    try
                    {
                        // 使用 SetText 比 SetDataObject 更快更轻量
                        Clipboard.SetText(text);
                        tcs.TrySetResult(true);
                        return;
                    }
                    catch (System.Runtime.InteropServices.COMException)
                    {
                        System.Threading.Thread.Sleep(30);
                    }
                    catch (System.Runtime.InteropServices.ExternalException)
                    {
                        System.Threading.Thread.Sleep(30);
                    }
                    catch (Exception)
                    {
                        System.Threading.Thread.Sleep(30);
                    }
                }
                tcs.TrySetResult(false);
            });
            
            thread.SetApartmentState(System.Threading.ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
            
            return tcs.Task;
        }
    }
}

