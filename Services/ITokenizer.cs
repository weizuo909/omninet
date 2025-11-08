using System.Collections.Generic;
using AiCallPlatform.Models;

namespace AiCallPlatform.Services
{
    /// <summary>
    /// Tokenizer接口 - 统一不同平台的token计算
    /// </summary>
    public interface ITokenizer
    {
        /// <summary>
        /// 计算文本的token数
        /// T = |Tok_m(S)|
        /// </summary>
        int CountTokens(string text);

        /// <summary>
        /// 计算聊天消息的输入token数（包含消息开销）
        /// T_in = Σ(|Tok_m(message_i)| + overhead)
        /// </summary>
        int CountChatPromptTokens(List<Message> messages);

        /// <summary>
        /// 计算图片的token数
        /// T_img = n_tiles * c_m + base
        /// </summary>
        int CountImageTokens(int width, int height, string detail = "high");

        /// <summary>
        /// Tokenizer类型标识
        /// </summary>
        string TokenizerType { get; }
    }
}

