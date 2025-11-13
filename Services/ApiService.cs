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
using AiCallPlatform.Models;

namespace AiCallPlatform.Services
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
    /// API调用服务
    /// </summary>
    public class ApiService
    {
        private readonly HttpClient _httpClient;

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
            try
            {
                var requestBody = BuildRequestBody(config, messages, true); // 启用 stream_options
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

                var fullResponse = new StringBuilder();
                TokenUsage tokenUsage = null;
                var attachments = new List<MessageAttachment>();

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
                                
                                var delta = json["choices"]?[0]?["delta"];
                                
                                // 提取文本内容
                                var content = delta?["content"]?.ToString();
                                if (!string.IsNullOrEmpty(content))
                                {
                                    fullResponse.Append(content);
                                    onChunkReceived?.Invoke(content);
                                }
                                
                                // 提取多模态内容（如图片URL）
                                var contentArray = delta?["content"] as JArray;
                                if (contentArray != null)
                                {
                                    foreach (var item in contentArray)
                                    {
                                        var type = item["type"]?.ToString();
                                        if (type == "image_url")
                                        {
                                            var imageUrl = item["image_url"]?["url"]?.ToString();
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
                                            }
                                        }
                                    }
                                }

                                // 提取 token 使用信息（通常在最后一个响应中）
                                var usage = json["usage"];
                                if (usage != null)
                                {
                                    tokenUsage = new TokenUsage
                                    {
                                        PromptTokens = usage["prompt_tokens"]?.Value<int>() ?? 0,
                                        CompletionTokens = usage["completion_tokens"]?.Value<int>() ?? 0,
                                        TotalTokens = usage["total_tokens"]?.Value<int>() ?? 0
                                    };
                                    
                                    // 调试信息
                                    System.Diagnostics.Debug.WriteLine($"✅ API返回Token数据: 输入={tokenUsage.PromptTokens}t, 输出={tokenUsage.CompletionTokens}t");
                                }
                            }
                            catch { }
                        }
                    }
                }

                return (fullResponse.ToString(), tokenUsage, attachments);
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
        private string BuildRequestBody(ApiConfig config, List<Message> messages, bool includeStreamOptions = false)
        {
            var messagesArray = new List<object>();
            foreach (var msg in messages)
            {
                var role = msg.Role.ToString().ToLower();
                
                // 检查是否有图片附件
                bool hasImages = msg.Attachments != null && msg.Attachments.Any(a => a.Type == ContentType.Image);

                if (hasImages)
                {
                    // 使用多模态格式（包含图片）
                    var contentArray = new List<object>();
                    
                    // ⭐ 添加文本内容（即使为空也要添加默认提示，某些API需要）
                    var textContent = string.IsNullOrEmpty(msg.Content) ? "请分析这张图片" : msg.Content;
                    contentArray.Add(new { type = "text", text = textContent });

                    // 添加图片内容
                    foreach (var attachment in msg.Attachments)
                    {
                        if (attachment.Type == ContentType.Image)
                        {
                            var base64 = ConvertImageToBase64(attachment.FilePath);
                            if (!string.IsNullOrEmpty(base64))
                            {
                                contentArray.Add(new
                                {
                                    type = "image_url",
                                    image_url = new { url = $"data:image/jpeg;base64,{base64}" }
                                });
                            }
                        }
                    }
                    
                    messagesArray.Add(new { role, content = contentArray });
                }
                else
                {
                    // 使用简单文本格式（标准格式）
                    messagesArray.Add(new { role, content = msg.Content ?? "" });
                }
            }

            // 构建请求数据（使用动态对象以便条件添加字段）
            var requestDict = new Dictionary<string, object>
            {
                { "model", config.Model },
                { "messages", messagesArray },
                { "temperature", config.Temperature },
                { "max_tokens", config.MaxTokens },
                { "stream", true }
            };

            // 如果需要在流式响应中返回 token 使用信息
            if (includeStreamOptions)
            {
                requestDict["stream_options"] = new { include_usage = true };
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
                var bytes = File.ReadAllBytes(imagePath);
                return Convert.ToBase64String(bytes);
            }
            catch
            {
                return "";
            }
        }
    }
}



