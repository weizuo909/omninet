using System;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace OMNINET.Services
{
    /// <summary>
    /// 使用 gpt-5-nano 实现的摘要器（后端专用）
    /// 
    /// ⭐⭐⭐ 核心功能：
    /// 1. 对单条消息进行摘要
    /// 2. 增量整合历史摘要
    /// 3. 超时控制（防止阻塞主线程）
    /// 4. 错误处理和状态追踪
    /// 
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
        /// 单次摘要请求的超时时间（秒）
        /// </summary>
        private const int RequestTimeoutSeconds = 30;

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
            return await SummarizeAsync(content, maxChars, CancellationToken.None).ConfigureAwait(false);
        }

        /// <summary>
        /// 使用 gpt-5-nano 对内容进行摘要（带取消令牌）
        /// 
        /// ⭐⭐⭐ 核心功能：
        /// 1. 支持超时控制（RequestTimeoutSeconds）
        /// 2. 支持外部取消令牌
        /// 3. 详细的错误追踪
        /// </summary>
        /// <param name="content">要摘要的内容</param>
        /// <param name="maxChars">摘要的最大字符数</param>
        /// <param name="cancellationToken">取消令牌</param>
        /// <returns>生成的摘要（如果失败返回空字符串）</returns>
        public async Task<string> SummarizeAsync(string content, int maxChars, CancellationToken cancellationToken)
        {
            _lastError = null;

            if (string.IsNullOrWhiteSpace(content))
                return string.Empty;

            if (!IsAvailable)
            {
                _lastError = "API 密钥未配置";
                return string.Empty;
            }

            // 创建超时控制的取消令牌
            using (var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(RequestTimeoutSeconds)))
            using (var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token))
            {
                try
                {
                    // 检测是否是增量摘要（包含旧摘要 + 新对话的格式）
                    bool isIncrementalSummary = content.Contains("【之前的摘要】") && content.Contains("【新增对话】");
                    
                    // 构造系统提示词（根据场景选择不同的策略）
                    string systemPrompt;
                    string userPrompt;
                    
                    if (isIncrementalSummary)
                    {
                        // ⭐ 增量摘要场景：强调整合历史，保留对话起点
                        systemPrompt = $@"你是一个高效的「对话历史整合器」。

⚠️ 核心任务：将新对话整合进现有摘要，生成一个完整的历史概述。

⭐ 重要规则：
1. 【保留起点】必须保留原摘要中的「对话起点」——用户最早提出的问题或话题。这是对话的锚点，绝不能丢失！
2. 【整合而非替换】将新对话的要点融入原摘要，而不是只描述新对话。
3. 【时序清晰】按时间顺序组织信息：先是对话起点，然后是中间的讨论要点，最后是最新的进展。
4. 【长度控制】总字数不超过 {maxChars} 个汉字。

输出格式：直接输出整合后的摘要，不要有任何解释或前缀。";
                        
                        userPrompt = $@"请将以下内容整合为一份完整的对话历史摘要。

注意：「之前的摘要」中记录了对话的历史，包括用户最初的问题；「新增对话」是最近发生的对话。请将两者整合，确保用户最初的问题不会被遗忘。

{content}";
                    }
                    else
                    {
                        // 普通摘要场景：首次摘要或单段落压缩
                        systemPrompt = $@"你是一个高效的「对话/文本摘要器」。

要求：
- 用简洁中文输出摘要。
- 不要超过 {maxChars} 个汉字。
- 保留核心名词、关键数字和重要结论。
- 特别注意：如果内容是对话记录，务必保留「用户最初提出的问题」。
- 不要输出项目符号列表，不要解释你的行为，不要照抄原文全文。";
                        
                        userPrompt = "请根据上述要求，对下面的内容进行摘要：\n\n" + content;
                    }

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

                        // 使用带取消令牌的发送方法
                        var response = await _httpClient.SendAsync(request, linkedCts.Token).ConfigureAwait(false);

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
                catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested)
                {
                    _lastError = $"摘要请求超时（{RequestTimeoutSeconds}秒）";
                    System.Diagnostics.Debug.WriteLine($"⏱️ [NanoSummarizer] {_lastError}");
                    return string.Empty;
                }
                catch (OperationCanceledException)
                {
                    _lastError = "摘要任务被取消";
                    System.Diagnostics.Debug.WriteLine($"⏹️ [NanoSummarizer] {_lastError}");
                    throw; // 重新抛出，让调用方知道是被取消的
                }
                catch (HttpRequestException ex)
                {
                    _lastError = $"网络请求异常: {ex.Message}";
                    System.Diagnostics.Debug.WriteLine($"🌐 [NanoSummarizer] {_lastError}");
                    return string.Empty;
                }
                catch (Exception ex)
                {
                    _lastError = $"摘要生成异常: {ex.Message}";
                    System.Diagnostics.Debug.WriteLine($"❌ [NanoSummarizer] {_lastError}");
                    return string.Empty;
                }
            }
        }

        /// <summary>
        /// 使用 gpt-5-nano 对单条消息进行摘要
        /// 
        /// 专门为逐条消息摘要设计的提示词
        /// </summary>
        /// <param name="role">消息角色（user/assistant）</param>
        /// <param name="content">消息内容</param>
        /// <param name="maxChars">摘要的最大字符数</param>
        /// <param name="cancellationToken">取消令牌</param>
        /// <returns>生成的摘要</returns>
        public async Task<string> SummarizeSingleMessageAsync(
            string role, 
            string content, 
            int maxChars, 
            CancellationToken cancellationToken = default)
        {
            _lastError = null;

            if (string.IsNullOrWhiteSpace(content))
                return string.Empty;

            if (!IsAvailable)
            {
                _lastError = "API 密钥未配置";
                return string.Empty;
            }

            string roleLabel = role?.ToLower() == "user" ? "用户" : "助手";

            string systemPrompt = $@"你是一个高效的消息摘要器。请简要概括{roleLabel}这条消息的核心信息。

要求：
- 不超过 {maxChars} 个汉字
- 保留关键实体、数字和意图
- 用简洁的中文表述
- 直接输出摘要，无需前缀";

            string userPrompt = $"请摘要这条{roleLabel}消息：\n\n{content}";

            // 复用现有的摘要方法
            var combinedContent = $"【消息类型】{roleLabel}\n【消息内容】{content}";
            return await SummarizeAsync(combinedContent, maxChars, cancellationToken).ConfigureAwait(false);
        }
    }
}

