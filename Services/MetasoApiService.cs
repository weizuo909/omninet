using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace OMNINET.Services
{
    /// <summary>
    /// Metaso API 服务 - 处理专题和文件管理
    /// 基于官方文档: https://metaso.cn
    /// </summary>
    public class MetasoApiService
    {
        private readonly HttpClient _httpClient;
        private const string BASE_URL = "https://metaso.cn/api/open";

        public MetasoApiService()
        {
            _httpClient = new HttpClient();
            _httpClient.Timeout = TimeSpan.FromMinutes(10); // 文件上传可能需要较长时间
        }

        /// <summary>
        /// 设置 API Key
        /// </summary>
        public void SetApiKey(string apiKey)
        {
            _httpClient.DefaultRequestHeaders.Authorization = 
                new AuthenticationHeaderValue("Bearer", apiKey);
        }

        #region 专题管理

        /// <summary>
        /// 创建专题
        /// PUT https://metaso.cn/api/open/topic
        /// </summary>
        public async Task<MetasoTopicResult> CreateTopicAsync(string name, string description = null)
        {
            var url = $"{BASE_URL}/topic";
            
            var data = new Dictionary<string, string>
            {
                { "name", name }
            };
            
            if (!string.IsNullOrEmpty(description))
            {
                data["description"] = description;
            }

            var content = new StringContent(
                JsonConvert.SerializeObject(data),
                Encoding.UTF8,
                "application/json"
            );

            var request = new HttpRequestMessage(HttpMethod.Put, url)
            {
                Content = content
            };

            var response = await _httpClient.SendAsync(request);
            var responseText = await response.Content.ReadAsStringAsync();
            
            System.Diagnostics.Debug.WriteLine($"[MetasoAPI] CreateTopic 响应: {responseText}");
            
            return JsonConvert.DeserializeObject<MetasoTopicResult>(responseText);
        }

        /// <summary>
        /// 删除专题
        /// POST https://metaso.cn/api/open/topic/trash
        /// </summary>
        public async Task<MetasoBaseResult> DeleteTopicAsync(params string[] topicIds)
        {
            var url = $"{BASE_URL}/topic/trash";
            
            var data = new { ids = topicIds };
            var content = new StringContent(
                JsonConvert.SerializeObject(data),
                Encoding.UTF8,
                "application/json"
            );

            var response = await _httpClient.PostAsync(url, content);
            var responseText = await response.Content.ReadAsStringAsync();
            
            return JsonConvert.DeserializeObject<MetasoBaseResult>(responseText);
        }

        /// <summary>
        /// 验证 dirRootId 是否有效（通过尝试获取文件列表）
        /// </summary>
        public async Task<MetasoValidateDirResult> ValidateDirRootIdAsync(string dirId)
        {
            var url = $"{BASE_URL}/file/{dirId}/list";
            
            try
            {
                var response = await _httpClient.GetAsync(url);
                var responseText = await response.Content.ReadAsStringAsync();
                
                System.Diagnostics.Debug.WriteLine($"[MetasoAPI] ValidateDirRootId 响应: {responseText}");
                
                var json = JObject.Parse(responseText);
                var errCode = json["errCode"]?.Value<int>() ?? -1;
                
                if (errCode == 0)
                {
                    var files = json["data"]?.ToObject<List<MetasoFileData>>() ?? new List<MetasoFileData>();
                    return new MetasoValidateDirResult
                    {
                        ErrCode = 0,
                        ErrMsg = "success",
                        IsValid = true,
                        FileCount = files.Count,
                        Files = files
                    };
                }
                else
                {
                    return new MetasoValidateDirResult
                    {
                        ErrCode = errCode,
                        ErrMsg = json["errMsg"]?.Value<string>() ?? "验证失败",
                        IsValid = false
                    };
                }
            }
            catch (Exception ex)
            {
                return new MetasoValidateDirResult
                {
                    ErrCode = -1,
                    ErrMsg = ex.Message,
                    IsValid = false
                };
            }
        }

        /// <summary>
        /// 获取专题详情（包含 dirRootId）
        /// 通过专题详情 API 获取完整信息
        /// </summary>
        public async Task<MetasoTopicInfoResult> GetTopicInfoAsync(string topicId)
        {
            // 尝试调用专题详情 API
            // 可能的 URL 格式：/topic/{id} 或 /topic/detail?id={id}
            var urls = new[]
            {
                $"https://metaso.cn/api/topic/{topicId}",
                $"https://metaso.cn/api/topic/detail?id={topicId}",
                $"https://metaso.cn/api/open/topic/{topicId}",
            };

            foreach (var url in urls)
            {
                try
                {
                    System.Diagnostics.Debug.WriteLine($"[MetasoAPI] 尝试获取专题详情: {url}");
                    
                    var response = await _httpClient.GetAsync(url);
                    var responseText = await response.Content.ReadAsStringAsync();
                    
                    System.Diagnostics.Debug.WriteLine($"[MetasoAPI] 响应: {responseText.Substring(0, Math.Min(500, responseText.Length))}");
                    
                    if (!response.IsSuccessStatusCode)
                        continue;
                    
                    var json = JObject.Parse(responseText);
                    var errCode = json["errCode"]?.Value<int>() ?? -1;
                    
                    if (errCode == 0)
                    {
                        var data = json["data"];
                        if (data != null)
                        {
                            var dirRootId = data["dirRootId"]?.Value<string>();
                            var name = data["name"]?.Value<string>() ?? "专题";
                            var id = data["id"]?.Value<string>() ?? topicId;
                            var knowledgeNum = data["knowledgeNum"]?.Value<int>() ?? 0;
                            
                            System.Diagnostics.Debug.WriteLine($"[MetasoAPI] ✅ 获取专题详情成功: id={id}, dirRootId={dirRootId}, name={name}");
                            
                            return new MetasoTopicInfoResult
                            {
                                ErrCode = 0,
                                ErrMsg = "success",
                                Data = new MetasoTopicData
                                {
                                    Id = id,
                                    DirRootId = dirRootId,
                                    Name = name,
                                    FileCount = knowledgeNum
                                }
                            };
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[MetasoAPI] 尝试 {url} 失败: {ex.Message}");
                }
            }

            // 如果专题详情 API 都失败，尝试通过搜索 API 验证专题是否存在
            System.Diagnostics.Debug.WriteLine($"[MetasoAPI] 专题详情 API 失败，尝试搜索 API 验证...");
            
            var searchUrl = $"{BASE_URL}/search/v2";
            var searchData = new Dictionary<string, object>
            {
                { "question", "测试" },
                { "searchTopicId", topicId },
                { "stream", false }
            };

            var content = new StringContent(
                JsonConvert.SerializeObject(searchData),
                Encoding.UTF8,
                "application/json"
            );

            try
            {
                var response = await _httpClient.PostAsync(searchUrl, content);
                var responseText = await response.Content.ReadAsStringAsync();
                
                var json = JObject.Parse(responseText);
                var errCode = json["errCode"]?.Value<int>() ?? -1;
                
                if (errCode == 0)
                {
                    return new MetasoTopicInfoResult
                    {
                        ErrCode = 0,
                        ErrMsg = "专题存在，但无法获取 dirRootId",
                        Data = new MetasoTopicData
                        {
                            Id = topicId,
                            DirRootId = null, // 无法获取
                            Name = "专题",
                        }
                    };
                }
                else
                {
                    return new MetasoTopicInfoResult
                    {
                        ErrCode = errCode,
                        ErrMsg = json["errMsg"]?.Value<string>() ?? "查询失败"
                    };
                }
            }
            catch (Exception ex)
            {
                return new MetasoTopicInfoResult
                {
                    ErrCode = -1,
                    ErrMsg = ex.Message
                };
            }
        }

        /// <summary>
        /// 获取专题下的文件列表
        /// GET https://metaso.cn/api/open/file/{dirId}/list
        /// </summary>
        public async Task<MetasoFileListResult> GetTopicFilesAsync(string dirId)
        {
            var url = $"{BASE_URL}/file/{dirId}/list";
            
            try
            {
                var response = await _httpClient.GetAsync(url);
                var responseText = await response.Content.ReadAsStringAsync();
                
                System.Diagnostics.Debug.WriteLine($"[MetasoAPI] GetTopicFiles 响应: {responseText}");
                
                return JsonConvert.DeserializeObject<MetasoFileListResult>(responseText) 
                    ?? new MetasoFileListResult { ErrCode = -1, ErrMsg = "解析失败" };
            }
            catch (Exception ex)
            {
                return new MetasoFileListResult { ErrCode = -1, ErrMsg = ex.Message };
            }
        }

        #endregion

        #region 文件管理

        /// <summary>
        /// 上传文件到专题
        /// PUT https://metaso.cn/api/open/file/{dirId}
        /// </summary>
        public async Task<MetasoFileUploadResult> UploadFileAsync(
            string dirId, 
            string filePath,
            Action<long, long> progressCallback = null)
        {
            var url = $"{BASE_URL}/file/{dirId}";
            
            System.Diagnostics.Debug.WriteLine($"[MetasoAPI] 开始上传文件: {filePath}");
            System.Diagnostics.Debug.WriteLine($"[MetasoAPI] 上传URL: {url}");
            System.Diagnostics.Debug.WriteLine($"[MetasoAPI] Authorization: {_httpClient.DefaultRequestHeaders.Authorization}");
            
            try
            {
                using (var form = new MultipartFormDataContent())
                using (var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read))
                {
                    var fileName = Path.GetFileName(filePath);
                    var fileSize = fileStream.Length;
                    
                    System.Diagnostics.Debug.WriteLine($"[MetasoAPI] 文件名: {fileName}, 大小: {fileSize} bytes");
                    
                    var fileContent = new ProgressStreamContent(fileStream, progressCallback);
                    fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse(GetMimeType(filePath));
                    
                    // 重要：文件字段名必须是 "file"
                    form.Add(fileContent, "file", fileName);

                    var request = new HttpRequestMessage(HttpMethod.Put, url)
                    {
                        Content = form
                    };

                    var response = await _httpClient.SendAsync(request);
                    var responseText = await response.Content.ReadAsStringAsync();
                    
                    System.Diagnostics.Debug.WriteLine($"[MetasoAPI] UploadFile 状态码: {(int)response.StatusCode} {response.StatusCode}");
                    System.Diagnostics.Debug.WriteLine($"[MetasoAPI] UploadFile 响应: {responseText}");
                    
                    if (!response.IsSuccessStatusCode)
                    {
                        System.Diagnostics.Debug.WriteLine($"[MetasoAPI] ❌ 上传失败: HTTP {(int)response.StatusCode}");
                        return new MetasoFileUploadResult 
                        { 
                            ErrCode = (int)response.StatusCode, 
                            ErrMsg = $"HTTP {(int)response.StatusCode}: {responseText}" 
                        };
                    }
                    
                    var result = JsonConvert.DeserializeObject<MetasoFileUploadResult>(responseText);
                    if (result == null)
                    {
                        result = new MetasoFileUploadResult { ErrCode = -1, ErrMsg = "响应解析失败" };
                    }
                    return result;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[MetasoAPI] ❌ 上传异常: {ex.Message}");
                return new MetasoFileUploadResult { ErrCode = -1, ErrMsg = ex.Message };
            }
        }

        /// <summary>
        /// 获取文件处理进度
        /// GET https://metaso.cn/api/open/file/{fileId}/progress
        /// </summary>
        public async Task<MetasoProgressResult> GetFileProgressAsync(string fileId)
        {
            var url = $"{BASE_URL}/file/{fileId}/progress";
            
            var response = await _httpClient.GetAsync(url);
            var responseText = await response.Content.ReadAsStringAsync();
            
            return JsonConvert.DeserializeObject<MetasoProgressResult>(responseText);
        }

        /// <summary>
        /// 删除文件
        /// POST https://metaso.cn/api/open/file/trash
        /// </summary>
        public async Task<MetasoBaseResult> DeleteFilesAsync(params string[] fileIds)
        {
            var url = $"{BASE_URL}/file/trash";
            
            var data = new { ids = fileIds };
            var content = new StringContent(
                JsonConvert.SerializeObject(data),
                Encoding.UTF8,
                "application/json"
            );

            var response = await _httpClient.PostAsync(url, content);
            var responseText = await response.Content.ReadAsStringAsync();
            
            return JsonConvert.DeserializeObject<MetasoBaseResult>(responseText);
        }

        #endregion

        #region 辅助方法

        private string GetMimeType(string filePath)
        {
            var ext = Path.GetExtension(filePath).ToLower();
            switch (ext)
            {
                case ".pdf": return "application/pdf";
                case ".doc": return "application/msword";
                case ".docx": return "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
                case ".xls": return "application/vnd.ms-excel";
                case ".xlsx": return "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
                case ".ppt": return "application/vnd.ms-powerpoint";
                case ".pptx": return "application/vnd.openxmlformats-officedocument.presentationml.presentation";
                case ".txt": return "text/plain";
                case ".md": return "text/markdown";
                case ".jpg":
                case ".jpeg": return "image/jpeg";
                case ".png": return "image/png";
                default: return "application/octet-stream";
            }
        }

        #endregion
    }

    #region 带进度的 Stream Content

    /// <summary>
    /// 支持进度回调的 StreamContent
    /// </summary>
    public class ProgressStreamContent : HttpContent
    {
        private readonly Stream _stream;
        private readonly Action<long, long> _progressCallback;
        private readonly int _bufferSize;

        public ProgressStreamContent(Stream stream, Action<long, long> progressCallback, int bufferSize = 81920)
        {
            _stream = stream;
            _progressCallback = progressCallback;
            _bufferSize = bufferSize;
        }

        protected override async Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext context)
        {
            var buffer = new byte[_bufferSize];
            var totalBytes = _stream.Length;
            var bytesRead = 0L;
            int read;

            while ((read = await _stream.ReadAsync(buffer, 0, buffer.Length)) > 0)
            {
                await stream.WriteAsync(buffer, 0, read);
                bytesRead += read;
                _progressCallback?.Invoke(bytesRead, totalBytes);
            }
        }

        protected override bool TryComputeLength(out long length)
        {
            length = _stream.Length;
            return true;
        }
    }

    #endregion

    #region API 响应模型

    /// <summary>
    /// 基础响应
    /// </summary>
    public class MetasoBaseResult
    {
        [JsonProperty("errCode")]
        public int ErrCode { get; set; }

        [JsonProperty("errMsg")]
        public string ErrMsg { get; set; }

        public bool IsSuccess => ErrCode == 0;

        public string GetErrorMessage()
        {
            switch (ErrCode)
            {
                case 0: return "成功";
                case 1: return "文件已存在";
                case 400: return "参数错误";
                case 401: return "认证失败，请检查 API Key";
                case 403: return "用户已被封禁";
                case 500:
                case -500: return "服务器异常";
                case 4002: return "搜索次数已耗尽";
                case 4009: return "涉及敏感领域";
                default: return ErrMsg ?? $"未知错误 ({ErrCode})";
            }
        }
    }

    /// <summary>
    /// 专题创建响应
    /// </summary>
    public class MetasoTopicResult : MetasoBaseResult
    {
        [JsonProperty("data")]
        public MetasoTopicData Data { get; set; }
    }

    /// <summary>
    /// 专题数据
    /// </summary>
    public class MetasoTopicData
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("dirRootId")]
        public string DirRootId { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("description")]
        public string Description { get; set; }

        [JsonProperty("createTime")]
        public DateTime? CreateTime { get; set; }

        [JsonProperty("questionNum")]
        public int QuestionNum { get; set; }

        [JsonProperty("knowledgeNum")]
        public int KnowledgeNum { get; set; }
        
        /// <summary>
        /// 文件数量
        /// </summary>
        public int FileCount { get; set; }
    }

    /// <summary>
    /// 专题信息查询响应
    /// </summary>
    public class MetasoTopicInfoResult : MetasoBaseResult
    {
        [JsonProperty("data")]
        public MetasoTopicData Data { get; set; }
    }

    /// <summary>
    /// 文件列表响应
    /// </summary>
    public class MetasoFileListResult : MetasoBaseResult
    {
        [JsonProperty("data")]
        public List<MetasoFileData> Data { get; set; }
    }

    /// <summary>
    /// dirRootId 验证响应
    /// </summary>
    public class MetasoValidateDirResult : MetasoBaseResult
    {
        public bool IsValid { get; set; }
        public int FileCount { get; set; }
        public List<MetasoFileData> Files { get; set; }
    }

    /// <summary>
    /// 文件上传响应
    /// </summary>
    public class MetasoFileUploadResult : MetasoBaseResult
    {
        /// <summary>
        /// 上传成功时返回文件列表，文件已存在时返回文件ID字符串
        /// </summary>
        [JsonIgnore]
        public List<MetasoFileData> Data { get; set; }
        
        /// <summary>
        /// 文件已存在时返回的文件ID
        /// </summary>
        [JsonIgnore]
        public string ExistingFileId { get; set; }
        
        /// <summary>
        /// 上传是否成功（errCode=0 表示新上传成功，errCode=1 表示文件已存在也算成功）
        /// </summary>
        public new bool IsSuccess => ErrCode == 0 || ErrCode == 1;
        
        /// <summary>
        /// 文件是否已存在
        /// </summary>
        public bool FileAlreadyExists => ErrCode == 1;
        
        /// <summary>
        /// 原始 data 字段（用于处理不同类型的响应）
        /// </summary>
        [JsonProperty("data")]
        public object RawData
        {
            set
            {
                if (value == null) return;
                
                // 如果是字符串（文件已存在的情况）
                if (value is string strValue)
                {
                    ExistingFileId = strValue;
                    Data = new List<MetasoFileData> 
                    { 
                        new MetasoFileData { Id = strValue } 
                    };
                }
                // 如果是列表（正常上传的情况）
                else if (value is Newtonsoft.Json.Linq.JArray jArray)
                {
                    Data = jArray.ToObject<List<MetasoFileData>>();
                }
            }
        }
    }

    /// <summary>
    /// 文件数据
    /// </summary>
    public class MetasoFileData
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("fileName")]
        public string FileName { get; set; }

        [JsonProperty("contentType")]
        public string ContentType { get; set; }

        [JsonProperty("size")]
        public long Size { get; set; }

        [JsonProperty("progress")]
        public int Progress { get; set; }

        [JsonProperty("topicId")]
        public string TopicId { get; set; }

        [JsonProperty("parentId")]
        public string ParentId { get; set; }

        [JsonProperty("folder")]
        public bool Folder { get; set; }

        [JsonProperty("createTime")]
        public DateTime? CreateTime { get; set; }

        [JsonProperty("updateTime")]
        public DateTime? UpdateTime { get; set; }
    }

    /// <summary>
    /// 文件处理进度响应
    /// </summary>
    public class MetasoProgressResult : MetasoBaseResult
    {
        [JsonProperty("data")]
        public int Data { get; set; }

        /// <summary>
        /// 处理进度 0-100
        /// </summary>
        public int Progress => Data;

        /// <summary>
        /// 是否处理完成
        /// </summary>
        public bool IsComplete => Data >= 100;
    }

    #endregion
}

