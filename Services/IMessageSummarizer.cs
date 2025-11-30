using System.Threading.Tasks;

namespace OMNINET.Services
{
    /// <summary>
    /// 抽象的消息摘要器接口
    /// 用于对话记忆系统的后台摘要生成
    /// </summary>
    public interface IMessageSummarizer
    {
        /// <summary>
        /// 使用摘要模型对 content 做摘要，摘要长度不超过 maxChars 字符
        /// </summary>
        /// <param name="content">要摘要的原始内容</param>
        /// <param name="maxChars">摘要的最大字符数</param>
        /// <returns>生成的摘要文本</returns>
        Task<string> SummarizeAsync(string content, int maxChars);

        /// <summary>
        /// 检查摘要器是否可用（API 配置是否有效）
        /// </summary>
        bool IsAvailable { get; }

        /// <summary>
        /// 获取最后一次错误信息（如果有）
        /// </summary>
        string LastError { get; }
    }
}



