using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using OMNINET.Models;

namespace OMNINET.Services
{
    /// <summary>
    /// Token 使用信息
    /// </summary>
    public class TokenUsage
    {
        public int PromptTokens { get; set; }
        public int CompletionTokens { get; set; }
        public int TotalTokens { get; set; }
    }

    /// <summary>
    /// 流式响应结果（包含步骤信息）
    /// </summary>
    public class StreamResponseResult
    {
        public string Response { get; set; }
        public TokenUsage Usage { get; set; }
        public List<MessageAttachment> Attachments { get; set; }
        public List<Models.ToolStep> ToolSteps { get; set; }

        public StreamResponseResult()
        {
            Response = "";
            Attachments = new List<MessageAttachment>();
            ToolSteps = new List<Models.ToolStep>();
        }
    }

    /// <summary>
    /// API调用服务
    /// </summary>
    public class ApiService
    {
        private readonly HttpClient _httpClient;
        private static bool _hasLoggedSseError = false; // ⭐ 日志节流：只记录一次解析异常

        public ApiService()
        {
            _httpClient = new HttpClient();
            _httpClient.Timeout = TimeSpan.FromMinutes(5);
        }

        /// <summary>
        /// 发送消息并获取流式响应（返回响应文本和 token 使用信息）
        /// </summary>
        public async Task<(string response, TokenUsage usage, List<MessageAttachment> attachments)> SendMessageStreamAsync(
            ApiConfig config,
            List<Message> messages,
            Action<string> onChunkReceived,
            CancellationToken cancellationToken = default)
        {
            var result = await SendMessageStreamWithToolsAsync(config, messages, false, onChunkReceived, null, cancellationToken);
            return (result.Response, result.Usage, result.Attachments);
        }

        /// <summary>
        /// 发送消息并获取流式响应（支持联网搜索和工具调用，返回完整结果包括步骤）
        /// </summary>
        public async Task<StreamResponseResult> SendMessageStreamWithToolsAsync(
            ApiConfig config,
            List<Message> messages,
            bool enableWebSearch,
            Action<string> onChunkReceived,
            Action<Models.ToolStep> onToolStepReceived,
            CancellationToken cancellationToken = default)
        {
            try
            {
                var requestBody = BuildRequestBody(config, messages, true, enableWebSearch); // 启用 stream_options 和可选的 web_search
                var request = new HttpRequestMessage(HttpMethod.Post, $"{config.BaseUrl}/chat/completions")
                {
                    Content = new StringContent(requestBody, Encoding.UTF8, "application/json")
                };
                request.Headers.Add("Authorization", $"Bearer {config.ApiKey}");

                var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                
                // 检查响应状态
                if (!response.IsSuccessStatusCode)
                {
                    var errorBody = await response.Content.ReadAsStringAsync();
                    throw new Exception($"API请求失败 (HTTP {(int)response.StatusCode}): {errorBody}");
                }

                var result = new StreamResponseResult();
                var fullResponse = new StringBuilder();
                TokenUsage tokenUsage = null;
                var attachments = new List<MessageAttachment>();
                var toolSteps = new List<Models.ToolStep>();

                using (var stream = await response.Content.ReadAsStreamAsync())
                using (var reader = new StreamReader(stream))
                {
                    string line;
                    while ((line = await reader.ReadLineAsync()) != null)
                    {
                        // ⭐ 检查是否已被取消
                        cancellationToken.ThrowIfCancellationRequested();
                        
                        if (line.StartsWith("data: "))
                        {
                            var data = line.Substring(6);
                            if (data == "[DONE]") break;

                            try
                            {
                                var json = JObject.Parse(data);
                                
                                // ⭐ 使用显式类型转换，层层安全解析（避免 JValue 异常）
                                var choices = json["choices"] as JArray;
                                var firstChoice = choices?.FirstOrDefault() as JObject;
                                var delta = firstChoice?["delta"] as JObject;
                                
                                if (delta == null)
                                {
                                    // delta 为空，跳过此块
                                    continue;
                                }
                                
                                // ⭐ 检测工具调用（联网搜索）
                                var toolCalls = delta["tool_calls"] as JArray;
                                if (toolCalls != null && toolCalls.Count > 0)
                                {
                                    foreach (var toolCallToken in toolCalls)
                                    {
                                        var toolCallObj = toolCallToken as JObject;
                                        if (toolCallObj == null) continue;
                                        
                                        var functionObj = toolCallObj["function"] as JObject;
                                        var functionName = functionObj?["name"]?.ToString();
                                        
                                        if (functionName == "web_search" || functionName == "search")
                                        {
                                            var step = new Models.ToolStep
                                            {
                                                StepType = Models.ToolStepType.WebSearchCall,
                                                Title = "🌐 联网搜索",
                                                Detail = "正在搜索相关网页信息...",
                                                Timestamp = DateTime.Now
                                            };
                                            toolSteps.Add(step);
                                            onToolStepReceived?.Invoke(step);
                                        }
                                    }
                                }
                                
                                // ⭐ 正确处理 content 字段（可能是字符串或数组）
                                var contentToken = delta["content"];
                                
                                if (contentToken != null)
                                {
                                    // 检查是否是数组（多模态内容）
                                    if (contentToken is JArray contentArray)
                                    {
                                        foreach (var itemToken in contentArray)
                                        {
                                            var item = itemToken as JObject;
                                            if (item == null) continue;
                                            
                                            var type = item["type"]?.ToString();
                                            if (type == "image_url")
                                            {
                                                var imageUrlObj = item["image_url"] as JObject;
                                                var imageUrl = imageUrlObj?["url"]?.ToString();
                                                
                                                if (!string.IsNullOrEmpty(imageUrl))
                                                {
                                                    attachments.Add(new MessageAttachment
                                                    {
                                                        FileName = "AI生成的图片",
                                                        FilePath = imageUrl,
                                                        Type = ContentType.ImageUrl,
                                                        FileSize = 0
                                                    });
                                                }
                                            }
                                            else if (type == "text")
                                            {
                                                var text = item["text"]?.ToString();
                                                if (!string.IsNullOrEmpty(text))
                                                {
                                                    fullResponse.Append(text);
                                                    onChunkReceived?.Invoke(text);
                                                    System.Diagnostics.Debug.WriteLine($"📥 [API接收] Chunk长度: {text.Length}, 累计: {fullResponse.Length}");
                                                }
                                            }
                                        }
                                    }
                                    // 如果是字符串（普通文本内容）
                                    else
                                    {
                                        var content = contentToken.ToString();
                                        if (!string.IsNullOrEmpty(content))
                                        {
                                            fullResponse.Append(content);
                                            onChunkReceived?.Invoke(content);
                                            System.Diagnostics.Debug.WriteLine($"📥 [API接收] Chunk长度: {content.Length}, 累计总长度: {fullResponse.Length}");
                                        }
                                    }
                                }

                                // 提取 token 使用信息（通常在最后一个响应中）
                                var usageObj = json["usage"] as JObject;
                                if (usageObj != null)
                                {
                                    tokenUsage = new TokenUsage
                                    {
                                        PromptTokens = usageObj["prompt_tokens"]?.Value<int>() ?? 0,
                                        CompletionTokens = usageObj["completion_tokens"]?.Value<int>() ?? 0,
                                        TotalTokens = usageObj["total_tokens"]?.Value<int>() ?? 0
                                    };
                                    
                                    // 调试信息
                                    System.Diagnostics.Debug.WriteLine($"✅ API返回Token数据: 输入={tokenUsage.PromptTokens}t, 输出={tokenUsage.CompletionTokens}t");
                                }
                            }
                            catch (Exception parseEx)
                            {
                                // ⚠️ 只记录一次解析错误，避免日志刷屏
                                if (!_hasLoggedSseError)
                                {
                                    _hasLoggedSseError = true;
                                    System.Diagnostics.Debug.WriteLine($"⚠️ SSE解析异常（首次）: {parseEx.GetType().Name}: {parseEx.Message}");
                                    System.Diagnostics.Debug.WriteLine($"⚠️ 原始数据(前200字): {data?.Substring(0, Math.Min(200, data?.Length ?? 0))}");
                                    System.Diagnostics.Debug.WriteLine($"⚠️ 后续相同异常将不再记录，流式输出将继续...");
                                }
                                // 不中断流式输出，继续处理下一个数据块
                            }
                        }
                    }
                }

                result.Response = fullResponse.ToString();
                result.Usage = tokenUsage;
                result.Attachments = attachments;
                result.ToolSteps = toolSteps;
                
                System.Diagnostics.Debug.WriteLine($"✅ [API接收完成] 最终内容长度: {result.Response.Length} 字符");
                System.Diagnostics.Debug.WriteLine($"📊 [API接收完成] 前100字符: {result.Response.Substring(0, Math.Min(100, result.Response.Length))}");
                System.Diagnostics.Debug.WriteLine($"📊 [API接收完成] 后100字符: {(result.Response.Length > 100 ? result.Response.Substring(result.Response.Length - 100) : "内容不足100字")}");
                
                return result;
            }
            catch (OperationCanceledException)
            {
                // ⭐ 用户取消操作，直接向上传递，不包装
                throw;
            }
            catch (Exception ex)
            {
                throw new Exception($"API调用失败: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// 发送消息（非流式）
        /// </summary>
        public async Task<string> SendMessageAsync(ApiConfig config, List<Message> messages)
        {
            try
            {
                var requestBody = BuildRequestBody(config, messages);
                var request = new HttpRequestMessage(HttpMethod.Post, $"{config.BaseUrl}/chat/completions")
                {
                    Content = new StringContent(requestBody, Encoding.UTF8, "application/json")
                };
                request.Headers.Add("Authorization", $"Bearer {config.ApiKey}");

                var response = await _httpClient.SendAsync(request);
                response.EnsureSuccessStatusCode();

                var responseBody = await response.Content.ReadAsStringAsync();
                var json = JObject.Parse(responseBody);
                var content = json["choices"]?[0]?["message"]?["content"]?.ToString();
                
                return content ?? "";
            }
            catch (Exception ex)
            {
                throw new Exception($"API调用失败: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// 构建请求体
        /// </summary>
        /// <param name="includeStreamOptions">是否在流式响应中包含 token 使用信息</param>
        /// <param name="enableWebSearch">是否启用联网搜索工具</param>
        private string BuildRequestBody(ApiConfig config, List<Message> messages, bool includeStreamOptions = false, bool enableWebSearch = false)
        {
            var messagesArray = new List<object>();
            
            System.Diagnostics.Debug.WriteLine($"════════════════════════════════════════════════════════════");
            System.Diagnostics.Debug.WriteLine($"🔨 BuildRequestBody - 发送给API的消息列表：");
            System.Diagnostics.Debug.WriteLine($"   消息总数: {messages.Count}");
            System.Diagnostics.Debug.WriteLine($"────────────────────────────────────────────────────────────");
            
            int msgIndex = 0;
            foreach (var msg in messages)
            {
                var role = msg.Role.ToString().ToLower();
                
                // 检查是否有图片附件
                bool hasImages = msg.Attachments != null && msg.Attachments.Any(a => a.Type == ContentType.Image);
                
                // 判断消息类型
                string marker = "";
                if (role == "system")
                {
                    bool hasSummary = msg.Content?.Contains("历史对话背景") == true;
                    marker = hasSummary ? " 📚【含历史摘要】" : " 📋【系统提示】";
                }
                else if (role == "user")
                {
                    marker = msgIndex == messages.Count - 1 || msgIndex == messages.Count - 2 
                        ? " 🔴【当前消息】" 
                        : " 📜【历史消息】";
                }
                else if (role == "assistant")
                {
                    marker = " 📜【历史回复】";
                }
                
                string preview = msg.Content?.Length > 50 
                    ? msg.Content.Substring(0, 50).Replace("\n", "\\n") + "..." 
                    : msg.Content?.Replace("\n", "\\n") ?? "(空)";
                
                System.Diagnostics.Debug.WriteLine($"   [{msgIndex}] {role}{marker}: \"{preview}\"");
                if (hasImages)
                {
                    System.Diagnostics.Debug.WriteLine($"       附件: {msg.Attachments.Count} 个图片");
                }
                msgIndex++;

                if (hasImages)
                {
                    // 使用多模态格式（包含图片）
                    var contentArray = new List<object>();
                    
                    // ⭐ 添加文本内容（即使为空也要添加默认提示，某些API需要）
                    var textContent = string.IsNullOrEmpty(msg.Content) ? "请分析这张图片" : msg.Content;
                    contentArray.Add(new { type = "text", text = textContent });

                    // 添加图片内容
                    int imageCount = 0;
                    foreach (var attachment in msg.Attachments)
                    {
                        if (attachment.Type == ContentType.Image)
                        {
                            System.Diagnostics.Debug.WriteLine($"     🖼️ 处理图片: {attachment.FileName}");
                            System.Diagnostics.Debug.WriteLine($"       路径: {attachment.FilePath}");
                            System.Diagnostics.Debug.WriteLine($"       文件存在: {File.Exists(attachment.FilePath)}");
                            
                            var base64 = ConvertImageToBase64(attachment.FilePath);
                            if (!string.IsNullOrEmpty(base64))
                            {
                                contentArray.Add(new
                                {
                                    type = "image_url",
                                    image_url = new { url = $"data:image/jpeg;base64,{base64}" }
                                });
                                imageCount++;
                                System.Diagnostics.Debug.WriteLine($"       ✅ Base64长度: {base64.Length}");
                            }
                            else
                            {
                                System.Diagnostics.Debug.WriteLine($"       ❌ Base64转换失败");
                            }
                        }
                    }
                    
                    System.Diagnostics.Debug.WriteLine($"     📦 添加到消息数组：文本 + {imageCount}张图片");
                    messagesArray.Add(new { role, content = contentArray });
                }
                else
                {
                    // 使用简单文本格式（标准格式）
                    messagesArray.Add(new { role, content = msg.Content ?? "" });
                }
            }
            
            System.Diagnostics.Debug.WriteLine($"════════════════════════════════════════════════════════════");

            // 构建请求数据（使用动态对象以便条件添加字段）
            var requestDict = new Dictionary<string, object>
            {
                { "model", config.Model },
                { "messages", messagesArray },
                { "stream", true }
            };

            // ⭐ 只有在启用时才发送 Temperature 参数（某些模型如 GPT-5.1 不支持自定义 temperature）
            if (config.SendTemperature)
            {
                requestDict["temperature"] = config.Temperature;
            }

            // ⭐ MaxTokens 处理：0 表示不限制（不发送参数，由API使用默认最大值）
            if (config.MaxTokens > 0)
            {
                requestDict["max_tokens"] = config.MaxTokens;
            }
            // MaxTokens = 0 时不添加该参数，让API使用其默认最大值

            // ⭐ 高级参数支持
            var advParams = config.AdvancedParams;
            if (advParams != null)
            {
                // top_p
                if (advParams.SendTopP)
                {
                    requestDict["top_p"] = advParams.TopP;
                }
                
                // frequency_penalty
                if (advParams.SendFrequencyPenalty)
                {
                    requestDict["frequency_penalty"] = advParams.FrequencyPenalty;
                }
                
                // presence_penalty
                if (advParams.SendPresencePenalty)
                {
                    requestDict["presence_penalty"] = advParams.PresencePenalty;
                }
                
                // stop
                if (advParams.SendStop && !string.IsNullOrWhiteSpace(advParams.Stop))
                {
                    var stopSequences = advParams.Stop.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                    if (stopSequences.Length > 0)
                    {
                        requestDict["stop"] = stopSequences.Select(s => s.Trim()).ToArray();
                    }
                }
            }

            // 如果需要在流式响应中返回 token 使用信息
            if (includeStreamOptions)
            {
                requestDict["stream_options"] = new { include_usage = true };
            }

            // 如果启用联网搜索工具
            if (enableWebSearch)
            {
                // 检测当前模型支持的搜索类型
                var searchConfig = Models.WebSearchConfig.DetectSearchType(config.Model, config.BaseUrl);
                
                switch (searchConfig.SearchType)
                {
                    case Models.WebSearchType.OpenAI_WebSearch:
                        // OpenAI 原生 web_search_preview
                        requestDict["tools"] = new[]
                        {
                            new 
                            { 
                                type = "web_search_preview",
                                search_context_size = searchConfig.SearchContextSize
                            }
                        };
                        break;
                        
                    case Models.WebSearchType.Gemini_GoogleSearch:
                        // Google Gemini google_search
                        requestDict["tools"] = new[]
                        {
                            new { google_search = new { } }
                        };
                        break;
                        
                    case Models.WebSearchType.Claude_WebSearch:
                        // Anthropic Claude web_search_20250305
                        requestDict["tools"] = new[]
                        {
                            new 
                            { 
                                type = "web_search_20250305",
                                name = "web_search",
                                max_uses = searchConfig.MaxUses
                            }
                        };
                        break;
                        
                    case Models.WebSearchType.DeepSeek_EnableSearch:
                        // DeepSeek enable_search
                        requestDict["enable_search"] = true;
                        break;
                        
                    case Models.WebSearchType.None:
                    default:
                        // 不支持联网搜索，不添加工具参数
                        System.Diagnostics.Debug.WriteLine("⚠️ 当前 API 不支持联网搜索");
                        break;
                }
            }

            return JsonConvert.SerializeObject(requestDict);
        }

        /// <summary>
        /// 将图片转换为Base64
        /// </summary>
        private string ConvertImageToBase64(string imagePath)
        {
            try
            {
                if (string.IsNullOrEmpty(imagePath))
                {
                    System.Diagnostics.Debug.WriteLine($"         ❌ ConvertImageToBase64失败：路径为空");
                    return "";
                }
                
                if (!File.Exists(imagePath))
                {
                    System.Diagnostics.Debug.WriteLine($"         ❌ ConvertImageToBase64失败：文件不存在 - {imagePath}");
                    return "";
                }
                
                var bytes = File.ReadAllBytes(imagePath);
                var base64 = Convert.ToBase64String(bytes);
                
                System.Diagnostics.Debug.WriteLine($"         ✅ 图片转Base64成功：{bytes.Length} bytes → {base64.Length} 字符");
                
                return base64;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"         ❌ ConvertImageToBase64异常：{ex.Message}");
                return "";
            }
        }
    }
}



