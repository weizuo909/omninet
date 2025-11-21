using System;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace AiCallPlatform.Services
{
    /// <summary>
    /// Pandoc文档转换服务
    /// 使用Pandoc将Markdown转换为PDF、Word、PowerPoint等格式
    /// </summary>
    public class PandocService
    {
        private const string PANDOC_EXE = "pandoc.exe";
        private const string BUNDLED_PANDOC_PATH = @"Tools\pandoc\pandoc.exe";
        private const string TEMPLATES_FOLDER = "Templates";
        
        /// <summary>
        /// Word 模板路径（从外部设置）
        /// </summary>
        public string WordTemplatePath { get; set; }
        
        /// <summary>
        /// PowerPoint 模板路径（从外部设置）
        /// </summary>
        public string PowerPointTemplatePath { get; set; }
        
        /// <summary>
        /// 获取 Pandoc 可执行文件路径（优先使用内置版本）
        /// </summary>
        private string GetPandocPath()
        {
            // 1. 优先使用内置版本
            var bundledPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, BUNDLED_PANDOC_PATH);
            if (File.Exists(bundledPath))
            {
                return bundledPath;
            }
            
            // 2. 回退到系统 PATH 中的 pandoc
            return PANDOC_EXE;
        }
        
        /// <summary>
        /// 检查Pandoc是否已安装（内置版本或系统版本）
        /// </summary>
        public bool IsPandocInstalled()
        {
            try
            {
                var pandocPath = GetPandocPath();
                
                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = pandocPath,
                        Arguments = "--version",
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardErrorEncoding = Encoding.UTF8
                    }
                };
                
                process.Start();
                process.WaitForExit(5000);
                
                return process.ExitCode == 0;
            }
            catch
            {
                return false;
            }
        }
        
        /// <summary>
        /// 检查是否使用内置版本
        /// </summary>
        public bool IsUsingBundledPandoc()
        {
            var bundledPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, BUNDLED_PANDOC_PATH);
            return File.Exists(bundledPath);
        }

        /// <summary>
        /// 获取Pandoc版本信息
        /// </summary>
        public string GetPandocVersion()
        {
            try
            {
                var pandocPath = GetPandocPath();
                
                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = pandocPath,
                        Arguments = "--version",
                        RedirectStandardOutput = true,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        StandardOutputEncoding = Encoding.UTF8
                    }
                };
                
                process.Start();
                var output = process.StandardOutput.ReadLine(); // 只读第一行
                process.WaitForExit();
                
                var versionInfo = output ?? "未知版本";
                if (IsUsingBundledPandoc())
                {
                    versionInfo += " (内置版本)";
                }
                
                return versionInfo;
            }
            catch (Exception ex)
            {
                return $"无法获取版本: {ex.Message}";
            }
        }

        /// <summary>
        /// 使用Pandoc将Markdown转换为指定格式
        /// </summary>
        /// <param name="markdownPath">Markdown源文件路径</param>
        /// <param name="outputPath">输出文件路径</param>
        /// <param name="outputFormat">输出格式 (docx, pptx, pdf, html等)</param>
        /// <param name="additionalArgs">额外的Pandoc参数</param>
        /// <returns>转换是否成功</returns>
        public ConversionResult ConvertMarkdown(string markdownPath, string outputPath, string outputFormat, string additionalArgs = "")
        {
            if (!IsPandocInstalled())
            {
                return new ConversionResult
                {
                    Success = false,
                    ErrorMessage = "Pandoc未安装。请访问 https://pandoc.org/installing.html 下载安装。"
                };
            }

            if (!File.Exists(markdownPath))
            {
                return new ConversionResult
                {
                    Success = false,
                    ErrorMessage = $"源文件不存在: {markdownPath}"
                };
            }

            try
            {
                // 构建Pandoc命令参数
                var args = BuildPandocArguments(markdownPath, outputPath, outputFormat, additionalArgs);
                var pandocPath = GetPandocPath();

                // 【设置模块】记录Pandoc调用信息
                System.Diagnostics.Debug.WriteLine($"【Pandoc】开始转换");
                System.Diagnostics.Debug.WriteLine($"【Pandoc】可执行文件: {pandocPath}");
                System.Diagnostics.Debug.WriteLine($"【Pandoc】输入文件: {markdownPath}");
                System.Diagnostics.Debug.WriteLine($"【Pandoc】输出文件: {outputPath}");
                System.Diagnostics.Debug.WriteLine($"【Pandoc】输出格式: {outputFormat}");
                System.Diagnostics.Debug.WriteLine($"【Pandoc】命令参数: {args}");

                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = pandocPath,
                        Arguments = args,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardErrorEncoding = Encoding.UTF8
                    }
                };

                var output = new StringBuilder();
                var error = new StringBuilder();

                process.OutputDataReceived += (sender, e) => {
                    if (e.Data != null) output.AppendLine(e.Data);
                };
                process.ErrorDataReceived += (sender, e) => {
                    if (e.Data != null) error.AppendLine(e.Data);
                };

                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                
                // 等待最多30秒
                bool finished = process.WaitForExit(30000);

                if (!finished)
                {
                    process.Kill();
                    System.Diagnostics.Debug.WriteLine($"【Pandoc】❌ 转换超时");
                    
                    // 【设置模块】记录超时错误到文件
                    LogPandocError("超时", markdownPath, outputPath, outputFormat, args, "转换超时（超过30秒）", "");
                    
                    return new ConversionResult
                    {
                        Success = false,
                        ErrorMessage = "转换超时（超过30秒）"
                    };
                }

                if (process.ExitCode == 0 && File.Exists(outputPath))
                {
                    System.Diagnostics.Debug.WriteLine($"【Pandoc】✅ 转换成功: {outputPath}");
                    return new ConversionResult
                    {
                        Success = true,
                        OutputPath = outputPath,
                        Message = "转换成功"
                    };
                }
                else
                {
                    var errorMsg = $"Pandoc转换失败 (退出码: {process.ExitCode})\n{error}";
                    System.Diagnostics.Debug.WriteLine($"【Pandoc】❌ {errorMsg}");
                    
                    // 【设置模块】记录失败信息到文件
                    LogPandocError("转换失败", markdownPath, outputPath, outputFormat, args, errorMsg, output.ToString());
                    
                    return new ConversionResult
                    {
                        Success = false,
                        ErrorMessage = errorMsg
                    };
                }
            }
            catch (Exception ex)
            {
                var errorMsg = $"转换过程中发生错误: {ex.Message}\n{ex.StackTrace}";
                System.Diagnostics.Debug.WriteLine($"【Pandoc】❌ 异常: {errorMsg}");
                
                // 【设置模块】记录异常到文件
                LogPandocError("异常", markdownPath, outputPath, outputFormat, "", ex.ToString(), "");
                
                return new ConversionResult
                {
                    Success = false,
                    ErrorMessage = $"转换过程中发生错误: {ex.Message}"
                };
            }
        }

        /// <summary>
        /// 构建Pandoc命令行参数
        /// </summary>
        private string BuildPandocArguments(string inputPath, string outputPath, string format, string additionalArgs)
        {
            var args = new StringBuilder();
            
            // 输入文件
            args.Append($"\"{inputPath}\"");
            
            // 输出文件
            args.Append($" -o \"{outputPath}\"");
            
            // 输出格式
            args.Append($" -t {format}");
            
             // 根据不同格式添加特定参数
            switch (format.ToLower())
            {
                case "docx":
                    // Word文档参数
                    args.Append(" --standalone");
                    
                    // 【设置模块】使用模板（如果设置了）
                    if (!string.IsNullOrWhiteSpace(WordTemplatePath) && File.Exists(WordTemplatePath))
                    {
                        args.Append($" --reference-doc=\"{WordTemplatePath}\"");
                        System.Diagnostics.Debug.WriteLine($"✅ [Pandoc] Word 模板参数已添加: --reference-doc=\"{WordTemplatePath}\"");
                    }
                    else if (!string.IsNullOrWhiteSpace(WordTemplatePath))
                    {
                        System.Diagnostics.Debug.WriteLine($"⚠️ [Pandoc] Word 模板文件不存在: {WordTemplatePath}");
                    }
                    else
                    {
                        System.Diagnostics.Debug.WriteLine($"ℹ️ [Pandoc] Word 未设置模板，使用默认样式");
                    }
                    break;
                    
                case "pptx":
                    // PowerPoint参数
                    args.Append(" --standalone");
                    args.Append(" --slide-level=2"); // 二级标题作为幻灯片
                    
                    // 【设置模块】使用模板（如果设置了）
                    if (!string.IsNullOrWhiteSpace(PowerPointTemplatePath) && File.Exists(PowerPointTemplatePath))
                    {
                        args.Append($" --reference-doc=\"{PowerPointTemplatePath}\"");
                        System.Diagnostics.Debug.WriteLine($"✅ [Pandoc] PowerPoint 模板参数已添加: --reference-doc=\"{PowerPointTemplatePath}\"");
                    }
                    else if (!string.IsNullOrWhiteSpace(PowerPointTemplatePath))
                    {
                        System.Diagnostics.Debug.WriteLine($"⚠️ [Pandoc] PowerPoint 模板文件不存在: {PowerPointTemplatePath}");
                    }
                    else
                    {
                        System.Diagnostics.Debug.WriteLine($"ℹ️ [Pandoc] PowerPoint 未设置模板，使用默认样式");
                    }
                    break;
                    
                case "pdf":
                    // PDF参数（需要LaTeX或wkhtmltopdf）
                    args.Append(" --standalone");
                    args.Append(" --pdf-engine=xelatex"); // 支持中文
                    args.Append(" -V CJKmainfont=\"Microsoft YaHei\""); // 中文字体
                    args.Append(" -V geometry:margin=1in");
                    break;
                    
                case "html":
                case "html5":
                    // HTML参数
                    args.Append(" --standalone");
                    args.Append(" --self-contained"); // 嵌入所有资源
                    args.Append(" --metadata title=\"AI对话导出\"");
                    break;
            }
            
            // 通用参数（使用 gfm 格式直接支持 GitHub Flavored Markdown）
            args.Append(" --from gfm"); // GitHub Flavored Markdown（包含表格、删除线等扩展）
            
            // 添加额外参数
            if (!string.IsNullOrWhiteSpace(additionalArgs))
            {
                args.Append($" {additionalArgs}");
            }
            
            // 【设置模块】输出完整的 Pandoc 命令（用于调试）
            var fullCommand = $"{GetPandocPath()} {args}";
            System.Diagnostics.Debug.WriteLine($"📋 [Pandoc] 完整命令: {fullCommand}");
            
            return args.ToString();
        }

        /// <summary>
        /// 获取Pandoc下载URL
        /// </summary>
        public string GetPandocDownloadUrl()
        {
            return "https://pandoc.org/installing.html";
        }

        /// <summary>
        /// 【设置模块】记录Pandoc错误到日志文件
        /// </summary>
        private void LogPandocError(string errorType, string inputFile, string outputFile, string format, 
                                     string args, string errorMessage, string output)
        {
            try
            {
                var errorLog = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] Pandoc {errorType}\n" +
                              $"输入文件: {inputFile}\n" +
                              $"输出文件: {outputFile}\n" +
                              $"输出格式: {format}\n" +
                              $"命令参数: {args}\n" +
                              $"错误信息:\n{errorMessage}\n";
                
                if (!string.IsNullOrWhiteSpace(output))
                {
                    errorLog += $"输出信息:\n{output}\n";
                }
                
                errorLog += $"{new string('=', 80)}\n\n";
                
                var logDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Logs");
                if (!Directory.Exists(logDir))
                    Directory.CreateDirectory(logDir);
                
                var logFile = Path.Combine(logDir, "pandoc_errors.log");
                File.AppendAllText(logFile, errorLog);
            }
            catch
            {
                // 记录日志失败也不要崩溃
            }
        }
    }

    /// <summary>
    /// 转换结果
    /// </summary>
    public class ConversionResult
    {
        /// <summary>
        /// 是否成功
        /// </summary>
        public bool Success { get; set; }

        /// <summary>
        /// 输出文件路径
        /// </summary>
        public string OutputPath { get; set; }

        /// <summary>
        /// 成功消息
        /// </summary>
        public string Message { get; set; }

        /// <summary>
        /// 错误消息
        /// </summary>
        public string ErrorMessage { get; set; }
    }
}

