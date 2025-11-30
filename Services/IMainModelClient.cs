using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OMNINET.Models;

namespace OMNINET.Services
{
    /// <summary>
    /// 主模型客户端接口
    /// 由现有代码实现，负责调用主模型（如 gpt-5-thinking）
    /// </summary>
    public interface IMainModelClient
    {
        /// <summary>
        /// 使用主模型生成一次完整回复（非流式）
        /// </summary>
        /// <param name="messages">消息列表</param>
        /// <returns>生成的回复文本</returns>
        Task<string> GetChatCompletionAsync(List<ChatMessage> messages);

        /// <summary>
        /// 使用主模型生成流式回复
        /// </summary>
        /// <param name="messages">消息列表</param>
        /// <param name="onChunkReceived">每收到一个文本块时的回调</param>
        /// <param name="cancellationToken">取消令牌</param>
        /// <returns>完整的回复文本和 Token 使用信息</returns>
        Task<MainModelResponse> GetChatCompletionStreamAsync(
            List<ChatMessage> messages,
            Action<string> onChunkReceived,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// 使用主模型生成流式回复（使用 Message 列表，兼容现有 API）
        /// </summary>
        Task<MainModelResponse> GetChatCompletionStreamAsync(
            List<Message> messages,
            Action<string> onChunkReceived,
            CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// 主模型响应结果
    /// </summary>
    public class MainModelResponse
    {
        /// <summary>
        /// 完整的回复文本
        /// </summary>
        public string Response { get; set; }

        /// <summary>
        /// Token 使用信息
        /// </summary>
        public TokenUsage TokenUsage { get; set; }

        /// <summary>
        /// 返回的附件列表（如 AI 生成的图片）
        /// </summary>
        public List<MessageAttachment> Attachments { get; set; }

        public MainModelResponse()
        {
            Response = "";
            Attachments = new List<MessageAttachment>();
        }
    }

    /// <summary>
    /// 主模型客户端的默认实现（包装现有的 ApiService）
    /// </summary>
    public class DefaultMainModelClient : IMainModelClient
    {
        private readonly ApiService _apiService;
        private readonly ApiConfig _apiConfig;

        public DefaultMainModelClient(ApiService apiService, ApiConfig apiConfig)
        {
            _apiService = apiService ?? throw new ArgumentNullException(nameof(apiService));
            _apiConfig = apiConfig ?? throw new ArgumentNullException(nameof(apiConfig));
        }

        public async Task<string> GetChatCompletionAsync(List<ChatMessage> messages)
        {
            // 转换 ChatMessage 为 Message
            var msgList = ConvertToMessages(messages);
            return await _apiService.SendMessageAsync(_apiConfig, msgList);
        }

        public async Task<MainModelResponse> GetChatCompletionStreamAsync(
            List<ChatMessage> messages,
            Action<string> onChunkReceived,
            CancellationToken cancellationToken = default)
        {
            var msgList = ConvertToMessages(messages);
            return await GetChatCompletionStreamAsync(msgList, onChunkReceived, cancellationToken);
        }

        public async Task<MainModelResponse> GetChatCompletionStreamAsync(
            List<Message> messages,
            Action<string> onChunkReceived,
            CancellationToken cancellationToken = default)
        {
            var result = await _apiService.SendMessageStreamAsync(
                _apiConfig,
                messages,
                onChunkReceived,
                cancellationToken);

            return new MainModelResponse
            {
                Response = result.response,
                TokenUsage = result.usage,
                Attachments = result.attachments ?? new List<MessageAttachment>()
            };
        }

        /// <summary>
        /// 将 ChatMessage 列表转换为 Message 列表
        /// </summary>
        private List<Message> ConvertToMessages(List<ChatMessage> chatMessages)
        {
            var result = new List<Message>();

            foreach (var cm in chatMessages)
            {
                var msg = new Message
                {
                    Content = cm.Content,
                    Timestamp = DateTime.Now
                };

                switch (cm.Role?.ToLower())
                {
                    case "user":
                        msg.Role = MessageRole.User;
                        break;
                    case "assistant":
                        msg.Role = MessageRole.Assistant;
                        break;
                    case "system":
                    default:
                        msg.Role = MessageRole.System;
                        break;
                }

                result.Add(msg);
            }

            return result;
        }
    }
}



