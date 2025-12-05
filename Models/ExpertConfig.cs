using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace OMNINET.Models
{
    /// <summary>
    /// 专家模式上传的文件信息
    /// </summary>
    public class ExpertFileInfo : System.ComponentModel.INotifyPropertyChanged
    {
        private int _progress;
        
        public string Id { get; set; }
        public string FileName { get; set; }
        public string ContentType { get; set; }
        public bool IsFolder { get; set; }
        public long Size { get; set; }
        public DateTime UploadTime { get; set; }
        public string ParentId { get; set; }
        
        public int Progress 
        { 
            get => _progress;
            set
            {
                if (_progress != value)
                {
                    _progress = value;
                    OnPropertyChanged(nameof(Progress));
                    OnPropertyChanged(nameof(ProgressText));
                    OnPropertyChanged(nameof(IsProcessing));
                    OnPropertyChanged(nameof(IsComplete));
                    OnPropertyChanged(nameof(StatusText));
                    OnPropertyChanged(nameof(StatusColor));
                }
            }
        }

        /// <summary>
        /// 根据文件类型显示图标
        /// </summary>
        public string FileIcon
        {
            get
            {
                if (IsFolder) return "📁";
                
                var ext = System.IO.Path.GetExtension(FileName)?.ToLower();
                switch (ext)
                {
                    case ".pdf": return "📕";
                    case ".doc":
                    case ".docx": return "📘";
                    case ".xls":
                    case ".xlsx": return "📗";
                    case ".ppt":
                    case ".pptx": return "📙";
                    case ".txt": return "📄";
                    case ".md": return "📝";
                    case ".jpg":
                    case ".jpeg":
                    case ".png":
                    case ".gif": return "🖼️";
                    case ".zip":
                    case ".rar":
                    case ".7z": return "📦";
                    default: return "📄";
                }
            }
        }

        /// <summary>
        /// 是否正在处理中
        /// </summary>
        public bool IsProcessing => Progress > 0 && Progress < 100;

        /// <summary>
        /// 是否已完成
        /// </summary>
        public bool IsComplete => Progress >= 100 || Progress == 0;

        /// <summary>
        /// 状态文本
        /// </summary>
        public string StatusText
        {
            get
            {
                if (Progress >= 100) return "✅";
                if (Progress == 0) return "⏳";
                return "";
            }
        }

        /// <summary>
        /// 状态颜色
        /// </summary>
        public System.Windows.Media.Brush StatusColor
        {
            get
            {
                if (Progress >= 100) return System.Windows.Media.Brushes.Green;
                return System.Windows.Media.Brushes.Orange;
            }
        }

        /// <summary>
        /// 进度显示文本
        /// </summary>
        public string ProgressText
        {
            get
            {
                if (Progress >= 100)
                    return "✅ 已完成";
                else if (Progress > 0)
                    return $"⏳ {Progress}%";
                else
                    return "🔄 处理中...";
            }
        }

        /// <summary>
        /// 文件大小显示
        /// </summary>
        public string SizeText
        {
            get
            {
                if (Size < 1024)
                    return $"{Size} B";
                else if (Size < 1024 * 1024)
                    return $"{Size / 1024.0:F1} KB";
                else
                    return $"{Size / (1024.0 * 1024):F1} MB";
            }
        }

        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
        
        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(propertyName));
        }
    }

    /// <summary>
    /// HTTP 请求方法（专家模式专用）
    /// </summary>
    public enum ExpertHttpMethod
    {
        GET,
        POST,
        PUT,
        DELETE,
        PATCH
    }

    /// <summary>
    /// 请求体类型
    /// </summary>
    public enum BodyType
    {
        /// <summary>
        /// JSON 格式
        /// </summary>
        Json,
        
        /// <summary>
        /// Form 表单
        /// </summary>
        FormData,
        
        /// <summary>
        /// 原始文本
        /// </summary>
        Raw
    }

    /// <summary>
    /// 专家配置 - HTTP 请求头
    /// </summary>
    public class ExpertHeader
    {
        public string Key { get; set; }
        public string Value { get; set; }
        
        public ExpertHeader()
        {
            Key = "";
            Value = "";
        }
        
        public ExpertHeader(string key, string value)
        {
            Key = key;
            Value = value;
        }
    }

    /// <summary>
    /// 专家配置 - 请求体参数
    /// </summary>
    public class ExpertBodyParam
    {
        /// <summary>
        /// 参数键名
        /// </summary>
        public string Key { get; set; }
        
        /// <summary>
        /// 参数值（支持占位符 {question}）
        /// </summary>
        public string Value { get; set; }
        
        /// <summary>
        /// 值类型（string, number, boolean, object）
        /// </summary>
        public string ValueType { get; set; }
        
        /// <summary>
        /// 是否必填
        /// </summary>
        public bool Required { get; set; }
        
        public ExpertBodyParam()
        {
            Key = "";
            Value = "";
            ValueType = "string";
            Required = false;
        }
    }

    /// <summary>
    /// 响应解析配置（基于 Metaso API 格式）
    /// </summary>
    public class ResponseParseConfig
    {
        /// <summary>
        /// 内容字段的 JSON 路径
        /// 非流式: "data.text"
        /// 流式: "text" (在 type=append-text 的消息中)
        /// </summary>
        public string ContentPath { get; set; }
        
        /// <summary>
        /// 错误码字段的 JSON 路径（如 "errCode"）
        /// </summary>
        public string ErrorCodePath { get; set; }
        
        /// <summary>
        /// 错误消息字段的 JSON 路径（如 "errMsg"）
        /// </summary>
        public string ErrorMessagePath { get; set; }
        
        /// <summary>
        /// 成功时错误码的值（如 "0"）
        /// </summary>
        public string SuccessCode { get; set; }
        
        /// <summary>
        /// 引用来源字段的 JSON 路径
        /// 非流式: "data.references"
        /// 流式: "list" (在 type=set-reference 的消息中)
        /// </summary>
        public string ReferencesPath { get; set; }
        
        /// <summary>
        /// 余额字段的 JSON 路径（"data" 在 type=balance 消息中）
        /// </summary>
        public string BalancePath { get; set; }
        
        /// <summary>
        /// 是否支持流式输出
        /// </summary>
        public bool SupportsStreaming { get; set; }
        
        public ResponseParseConfig()
        {
            // 默认配置适用于 Metaso API
            ContentPath = "data.text";           // 非流式响应的文本路径
            ErrorCodePath = "errCode";           // 错误码路径
            ErrorMessagePath = "errMsg";         // 错误消息路径
            SuccessCode = "0";                   // 成功码
            ReferencesPath = "data.references";  // 引用来源路径
            BalancePath = "data.balance";        // 余额路径
            SupportsStreaming = true;            // 支持流式输出
        }
    }

    /// <summary>
    /// 专家模式配置信息
    /// </summary>
    public class ExpertConfig
    {
        /// <summary>
        /// 唯一标识
        /// </summary>
        public string Id { get; set; }
        
        /// <summary>
        /// 配置名称（显示在界面）
        /// </summary>
        public string Name { get; set; }
        
        /// <summary>
        /// 配置描述
        /// </summary>
        public string Description { get; set; }
        
        /// <summary>
        /// 图标（emoji 或图标名称）
        /// </summary>
        public string Icon { get; set; }
        
        /// <summary>
        /// 判断图标是否是图片文件路径
        /// </summary>
        [JsonIgnore]
        public bool IsIconImagePath
        {
            get
            {
                if (string.IsNullOrEmpty(Icon)) return false;
                // 检查是否是文件路径
                return Icon.Contains("\\") || Icon.Contains("/") || 
                       Icon.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                       Icon.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                       Icon.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) ||
                       Icon.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) ||
                       Icon.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase);
            }
        }
        
        /// <summary>
        /// 用于显示的图标（如果是文件路径则显示默认emoji）
        /// </summary>
        [JsonIgnore]
        public string DisplayIcon
        {
            get
            {
                if (string.IsNullOrEmpty(Icon)) return "🧠";
                if (IsIconImagePath) return "🧠";
                return Icon.Length > 2 ? Icon.Substring(0, 2) : Icon;
            }
        }
        
        /// <summary>
        /// 是否启用
        /// </summary>
        public bool IsEnabled { get; set; }
        
        /// <summary>
        /// 是否为默认配置
        /// </summary>
        public bool IsDefault { get; set; }
        
        /// <summary>
        /// 排序顺序
        /// </summary>
        public int SortOrder { get; set; }
        
        // ===== API 配置 =====
        
        /// <summary>
        /// API 请求 URL
        /// </summary>
        public string Url { get; set; }
        
        /// <summary>
        /// HTTP 请求方法
        /// </summary>
        public ExpertHttpMethod Method { get; set; }
        
        /// <summary>
        /// 请求头列表
        /// </summary>
        public List<ExpertHeader> Headers { get; set; }
        
        /// <summary>
        /// 请求体类型
        /// </summary>
        public BodyType BodyType { get; set; }
        
        /// <summary>
        /// 请求体参数列表
        /// </summary>
        public List<ExpertBodyParam> BodyParams { get; set; }
        
        /// <summary>
        /// 原始请求体模板（支持 {question} 占位符）
        /// </summary>
        public string BodyTemplate { get; set; }
        
        // ===== 认证配置 =====
        
        /// <summary>
        /// API 密钥
        /// </summary>
        public string ApiKey { get; set; }
        
        /// <summary>
        /// 认证头名称（如 "Authorization"）
        /// </summary>
        public string AuthHeaderName { get; set; }
        
        /// <summary>
        /// 认证前缀（如 "Bearer "）
        /// </summary>
        public string AuthPrefix { get; set; }
        
        // ===== 响应解析 =====
        
        /// <summary>
        /// 响应解析配置
        /// </summary>
        public ResponseParseConfig ResponseConfig { get; set; }
        
        // ===== 流式输出配置 =====
        
        /// <summary>
        /// 是否启用流式输出
        /// </summary>
        public bool EnableStreaming { get; set; }
        
        /// <summary>
        /// 流式参数名称（如 "stream"）
        /// </summary>
        public string StreamParamName { get; set; }
        
        // ===== Metaso API 特定配置 =====
        
        /// <summary>
        /// 专题/主题 ID（用于 Metaso API 的 searchTopicId）
        /// </summary>
        public string TopicId { get; set; }
        
        /// <summary>
        /// 专题目录 ID（用于 Metaso API 的 dirRootId，文件上传用）
        /// </summary>
        public string DirRootId { get; set; }
        
        /// <summary>
        /// 专题名称（用于显示）
        /// </summary>
        public string TopicName { get; set; }
        
        // ===== 元数据 =====
        
        /// <summary>
        /// 创建时间
        /// </summary>
        public DateTime CreatedAt { get; set; }
        
        /// <summary>
        /// 修改时间
        /// </summary>
        public DateTime UpdatedAt { get; set; }
        
        /// <summary>
        /// 原始 curl 命令（用于导入/导出）
        /// </summary>
        public string OriginalCurl { get; set; }

        public ExpertConfig()
        {
            Id = Guid.NewGuid().ToString();
            Name = "新专家配置";
            Description = "";
            Icon = "🧠";
            IsEnabled = true;
            IsDefault = false;
            SortOrder = 0;
            
            Url = "";
            Method = ExpertHttpMethod.POST;
            Headers = new List<ExpertHeader>
            {
                new ExpertHeader("Content-Type", "application/json"),
                new ExpertHeader("Connection", "keep-alive")
            };
            BodyType = BodyType.Json;
            BodyParams = new List<ExpertBodyParam>();
            BodyTemplate = "";
            
            ApiKey = "";
            AuthHeaderName = "Authorization";
            AuthPrefix = "Bearer ";
            
            ResponseConfig = new ResponseParseConfig();
            
            EnableStreaming = false;
            StreamParamName = "stream";
            TopicId = "";  // Metaso API searchTopicId
            DirRootId = "";  // Metaso API dirRootId（文件上传用）
            TopicName = "";  // 专题名称
            
            CreatedAt = DateTime.Now;
            UpdatedAt = DateTime.Now;
            OriginalCurl = "";
        }
        
        /// <summary>
        /// 从 curl 命令解析创建配置
        /// </summary>
        public static ExpertConfig ParseFromCurl(string curlCommand)
        {
            var config = new ExpertConfig();
            config.OriginalCurl = curlCommand;
            
            if (string.IsNullOrWhiteSpace(curlCommand))
                return config;
            
            try
            {
                // 规范化 curl 命令（移除换行符和多余空格）
                string normalized = System.Text.RegularExpressions.Regex.Replace(
                    curlCommand.Replace("\\\n", " ").Replace("\\\r\n", " "),
                    @"\s+", " "
                ).Trim();
                
                // 解析 URL
                var urlMatch = System.Text.RegularExpressions.Regex.Match(
                    normalized, 
                    @"curl\s+(?:--location\s+)?(?:--request\s+\w+\s+)?['""]?(https?://[^'""\s]+)['""]?"
                );
                if (urlMatch.Success)
                {
                    config.Url = urlMatch.Groups[1].Value;
                    
                    // 从 URL 提取名称
                    try
                    {
                        var uri = new Uri(config.Url);
                        config.Name = uri.Host.Replace("www.", "").Split('.')[0];
                        config.Name = char.ToUpper(config.Name[0]) + config.Name.Substring(1) + " 专家";
                    }
                    catch { }
                }
                
                // 解析请求方法
                var methodMatch = System.Text.RegularExpressions.Regex.Match(
                    normalized, 
                    @"--request\s+(GET|POST|PUT|DELETE|PATCH)",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase
                );
                if (methodMatch.Success)
                {
                    if (Enum.TryParse<ExpertHttpMethod>(methodMatch.Groups[1].Value.ToUpper(), out var method))
                    {
                        config.Method = method;
                    }
                }
                else if (normalized.Contains("--data") || normalized.Contains("-d "))
                {
                    config.Method = ExpertHttpMethod.POST;
                }
                
                // 解析请求头
                config.Headers.Clear();
                var headerMatches = System.Text.RegularExpressions.Regex.Matches(
                    normalized, 
                    @"--header\s+['""]([^:]+):\s*([^'""]+)['""]"
                );
                foreach (System.Text.RegularExpressions.Match match in headerMatches)
                {
                    string key = match.Groups[1].Value.Trim();
                    string value = match.Groups[2].Value.Trim();
                    
                    // 提取 Authorization 中的 API Key
                    if (key.Equals("Authorization", StringComparison.OrdinalIgnoreCase))
                    {
                        config.AuthHeaderName = key;
                        if (value.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                        {
                            config.AuthPrefix = "Bearer ";
                            config.ApiKey = value.Substring(7).Trim();
                        }
                        else
                        {
                            config.AuthPrefix = "";
                            config.ApiKey = value;
                        }
                    }
                    else
                    {
                        config.Headers.Add(new ExpertHeader(key, value));
                    }
                }
                
                // 解析请求体 - 使用更好的正则表达式匹配 JSON
                // 先尝试匹配大括号包围的 JSON
                var dataMatch = System.Text.RegularExpressions.Regex.Match(
                    normalized, 
                    @"(?:--data-raw|--data|-d)\s+['""]?(\{.+?\})['""]?(?:\s+--|$)"
                );
                
                // 如果失败，尝试简单匹配
                if (!dataMatch.Success)
                {
                    dataMatch = System.Text.RegularExpressions.Regex.Match(
                        normalized, 
                        @"(?:--data-raw|--data|-d)\s+['""](.+?)['""](?:\s+|$)"
                    );
                }
                
                if (dataMatch.Success)
                {
                    string bodyJson = dataMatch.Groups[1].Value;
                    
                    // ⭐⭐⭐ 智能识别问题字段并替换为 {question} 占位符 ⭐⭐⭐
                    // 常见的问题字段名称
                    var questionFieldNames = new[] { "question", "query", "prompt", "content", "text", "message", "input", "q" };
                    // 常见的专题ID字段名称
                    var topicIdFieldNames = new[] { "searchtopicid", "topicid", "topic_id", "dirrootid", "dir_root_id" };
                    
                    try
                    {
                        var jsonObj = JsonConvert.DeserializeObject<Dictionary<string, object>>(bodyJson);
                        if (jsonObj != null)
                        {
                            bool foundQuestionField = false;
                            
                            foreach (var kvp in jsonObj)
                            {
                                var param = new ExpertBodyParam
                                {
                                    Key = kvp.Key,
                                    ValueType = GetValueType(kvp.Value),
                                    Required = true
                                };
                                
                                string keyLower = kvp.Key.ToLower();
                                string strVal = kvp.Value as string;
                                
                                // ⭐ 提取 searchTopicId / topicId 到 TopicId 字段
                                if (topicIdFieldNames.Any(tf => keyLower == tf) && strVal != null)
                                {
                                    config.TopicId = strVal;
                                    param.Value = "{topicId}";
                                    // 替换为占位符
                                    bodyJson = bodyJson.Replace($"\"{strVal}\"", "\"{topicId}\"");
                                    System.Diagnostics.Debug.WriteLine($"[ExpertConfig] 识别到专题ID字段: {kvp.Key} = {strVal} → TopicId");
                                }
                                // 检查是否是问题字段（智能匹配）
                                else if (questionFieldNames.Any(qf => keyLower.Contains(qf)) 
                                    && strVal != null 
                                    && strVal.Length > 0)
                                {
                                    // 将问题字段的值替换为 {question} 占位符
                                    param.Value = "{question}";
                                    foundQuestionField = true;
                                    
                                    // 同时更新 BodyTemplate 中的值
                                    bodyJson = bodyJson.Replace($"\"{strVal}\"", "\"{question}\"");
                                    
                                    System.Diagnostics.Debug.WriteLine($"[ExpertConfig] 识别到问题字段: {kvp.Key} = {strVal.Substring(0, Math.Min(30, strVal.Length))}... → {{question}}");
                                }
                                else
                                {
                                    param.Value = kvp.Value?.ToString() ?? "";
                                }
                                
                                config.BodyParams.Add(param);
                            }
                            
                            // 如果没有找到问题字段，尝试查找第一个字符串类型的字段
                            if (!foundQuestionField)
                            {
                                var firstStringParam = config.BodyParams.FirstOrDefault(p => p.ValueType == "string" && !string.IsNullOrEmpty(p.Value) && p.Value != "{topicId}");
                                if (firstStringParam != null)
                                {
                                    string oldVal = firstStringParam.Value;
                                    firstStringParam.Value = "{question}";
                                    bodyJson = bodyJson.Replace($"\"{oldVal}\"", "\"{question}\"");
                                    System.Diagnostics.Debug.WriteLine($"[ExpertConfig] 将第一个字符串字段设为问题: {firstStringParam.Key} → {{question}}");
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"[ExpertConfig] 解析请求体JSON失败: {ex.Message}");
                    }
                    
                    config.BodyTemplate = bodyJson;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ExpertConfig] 解析 curl 失败: {ex.Message}");
            }
            
            config.UpdatedAt = DateTime.Now;
            return config;
        }
        
        private static string GetValueType(object value)
        {
            if (value == null) return "string";
            if (value is bool) return "boolean";
            if (value is int || value is long || value is float || value is double) return "number";
            if (value is Dictionary<string, object> || value is Newtonsoft.Json.Linq.JObject) return "object";
            return "string";
        }
        
        /// <summary>
        /// 生成请求体 JSON
        /// </summary>
        public string BuildRequestBody(string question)
        {
            if (!string.IsNullOrEmpty(BodyTemplate))
            {
                string bodyFromTemplate = BodyTemplate.Replace("{question}", question);
                
                // ⭐ 如果设置了 TopicId 且 body 中有 searchTopicId 占位符，替换它
                if (!string.IsNullOrEmpty(TopicId))
                {
                    bodyFromTemplate = bodyFromTemplate.Replace("{topicId}", TopicId)
                                                       .Replace("{searchTopicId}", TopicId);
                }
                
                // ⭐⭐⭐ 自动添加 stream 和 lang 字段（如果启用了流式输出且body是JSON格式）
                if (EnableStreaming && bodyFromTemplate.Trim().StartsWith("{"))
                {
                    try
                    {
                        var jsonObj = JsonConvert.DeserializeObject<Dictionary<string, object>>(bodyFromTemplate);
                        if (jsonObj != null)
                        {
                            // 添加 stream: true（如果不存在）
                            if (!jsonObj.ContainsKey("stream"))
                            {
                                jsonObj["stream"] = true;
                            }
                            // 添加 lang: "zh"（如果不存在）
                            if (!jsonObj.ContainsKey("lang"))
                            {
                                jsonObj["lang"] = "zh";
                            }
                            bodyFromTemplate = JsonConvert.SerializeObject(jsonObj);
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"[ExpertConfig] 自动添加stream/lang失败: {ex.Message}");
                    }
                }
                
                return bodyFromTemplate;
            }
            
            var bodyDict = new Dictionary<string, object>();
            foreach (var param in BodyParams)
            {
                string value = param.Value.Replace("{question}", question);
                
                switch (param.ValueType)
                {
                    case "boolean":
                        bodyDict[param.Key] = bool.TryParse(value, out bool boolVal) && boolVal;
                        break;
                    case "number":
                        if (long.TryParse(value, out long longVal))
                            bodyDict[param.Key] = longVal;
                        else if (double.TryParse(value, out double doubleVal))
                            bodyDict[param.Key] = doubleVal;
                        else
                            bodyDict[param.Key] = value;
                        break;
                    default:
                        bodyDict[param.Key] = value;
                        break;
                }
            }
            
            // 添加流式参数
            if (EnableStreaming && !string.IsNullOrEmpty(StreamParamName))
            {
                bodyDict[StreamParamName] = true;
            }
            
            return JsonConvert.SerializeObject(bodyDict);
        }
        
        /// <summary>
        /// 生成 curl 命令
        /// </summary>
        public string ToCurlCommand()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append($"curl --location --request {Method} '{Url}'");
            
            // 添加请求头
            foreach (var header in Headers)
            {
                sb.Append($" \\\n--header '{header.Key}: {header.Value}'");
            }
            
            // 添加认证头
            if (!string.IsNullOrEmpty(ApiKey))
            {
                sb.Append($" \\\n--header '{AuthHeaderName}: {AuthPrefix}{ApiKey}'");
            }
            
            // 添加请求体
            if (Method == ExpertHttpMethod.POST || Method == ExpertHttpMethod.PUT || Method == ExpertHttpMethod.PATCH)
            {
                string body = BuildRequestBody("{question}");
                sb.Append($" \\\n--data-raw '{body}'");
            }
            
            return sb.ToString();
        }
    }
}


