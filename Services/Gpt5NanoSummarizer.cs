using System;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace OMNINET.Services
{
    /// <summary>
    /// 使用 gpt-5-nano 实现的摘要器（后端专用）
    /// 注意：不传入 temperature / top_p 等采样参数
    /// </summary>
    public class Gpt5NanoSummarizer : IMessageSummarizer
    {
        private readonly HttpClient _httpClient;
        private readonly string _apiKey;
        private readonly string _baseUrl;
        private readonly string _modelName;

        private string _lastError;

        /// <summary>
        /// 默认的 API 端点
        /// </summary>
        private const string DefaultEndpoint = "https://api.openai.com/v1";

        /// <summary>
        /// 默认的摘要模型名称（使用 gpt-4o-mini，低成本快速）
        /// </summary>
        private const string DefaultModelName = "gpt-4o-mini";

        /// <summary>
        /// 创建 Gpt5NanoSummarizer 实例
        /// </summary>
        /// <param name="httpClient">共享的 HttpClient 实例</param>
        /// <param name="apiKey">API 密钥</param>
        /// <param name="baseUrl">API 基础 URL（可选，默认使用 OpenAI）</param>
        /// <param name="modelName">模型名称（可选，默认使用 gpt-5-nano）</param>
        public Gpt5NanoSummarizer(HttpClient httpClient, string apiKey, string baseUrl = null, string modelName = null)
        {
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
            _apiKey = apiKey ?? throw new ArgumentNullException(nameof(apiKey));
            _baseUrl = string.IsNullOrWhiteSpace(baseUrl) ? DefaultEndpoint : baseUrl.TrimEnd('/');
            _modelName = string.IsNullOrWhiteSpace(modelName) ? DefaultModelName : modelName;
        }

        /// <summary>
        /// 检查摘要器是否可用
        /// </summary>
        public bool IsAvailable => !string.IsNullOrWhiteSpace(_apiKey);

        /// <summary>
        /// 获取最后一次错误信息
        /// </summary>
        public string LastError => _lastError;

        /// <summary>
        /// 使用 gpt-5-nano 对内容进行摘要
        /// </summary>
        public async Task<string> SummarizeAsync(string content, int maxChars)
        {
            _lastError = null;

            if (string.IsNullOrWhiteSpace(content))
                return string.Empty;

            if (!IsAvailable)
            {
                _lastError = "API 密钥未配置";
                return string.Empty;
            }

            try
            {
                // 构造系统提示词
                string systemPrompt = $@"你是一个高效的""对话/文本摘要器""。

要求：
- 用简洁中文输出摘要。
- 不要超过 {maxChars} 个汉字。
- 保留核心名词、关键数字和重要结论。
- 不要输出项目符号列表，不要解释你的行为，不要照抄原文全文。";

                string userPrompt = "请根据上述要求，对下面的内容进行摘要：\n\n" + content;

                // 构造请求体
                // 注意：不要提供 temperature / top_p 等参数
                var payload = new
                {
                    model = _modelName,
                    messages = new[]
                    {
                        new { role = "system", content = systemPrompt },
                        new { role = "user", content = userPrompt }
                    },
                    max_tokens = 256
                };

                string json = JsonConvert.SerializeObject(payload);
                string endpoint = $"{_baseUrl}/chat/completions";

                using (var request = new HttpRequestMessage(HttpMethod.Post, endpoint))
                {
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
                    request.Content = new StringContent(json, Encoding.UTF8, "application/json");

                    var response = await _httpClient.SendAsync(request).ConfigureAwait(false);

                    if (!response.IsSuccessStatusCode)
                    {
                        var errorBody = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                        _lastError = $"API 请求失败 (HTTP {(int)response.StatusCode}): {errorBody}";
                        System.Diagnostics.Debug.WriteLine($"⚠️ [NanoSummarizer] {_lastError}");
                        return string.Empty;
                    }

                    string respText = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

                    var obj = JObject.Parse(respText);
                    var choices = obj["choices"] as JArray;
                    var firstChoice = choices?.FirstOrDefault() as JObject;
                    var message = firstChoice?["message"] as JObject;
                    string summary = message?["content"]?.ToString();

                    System.Diagnostics.Debug.WriteLine($"✅ [NanoSummarizer] 摘要生成成功，长度: {summary?.Length ?? 0} 字符");

                    return (summary ?? string.Empty).Trim();
                }
            }
            catch (Exception ex)
            {
                _lastError = $"摘要生成异常: {ex.Message}";
                System.Diagnostics.Debug.WriteLine($"❌ [NanoSummarizer] {_lastError}");
                return string.Empty;
            }
        }
    }
}

