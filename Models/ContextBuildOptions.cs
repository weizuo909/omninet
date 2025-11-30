namespace OMNINET.Models
{
    /// <summary>
    /// 上下文构建与摘要策略配置
    /// </summary>
    public class ContextBuildOptions
    {
        /// <summary>
        /// 历史消息超过多少字符时，在后台摘要阶段需要先做段落级小摘要
        /// 默认值：200 字符（避免短消息被不必要地压缩）
        /// </summary>
        public int CompressThresholdChars { get; set; } = 200;

        /// <summary>
        /// 每次构造主模型上下文时保留的尾部原文条数（短期记忆窗口）
        /// 默认值：6 条消息（3轮对话），确保最新问题不被截断
        /// </summary>
        public int TailMessageCount { get; set; } = 6;

        /// <summary>
        /// 全局摘要 GlobalSummary 的最大字符数
        /// gpt-5-nano 生成摘要时需要控制在此长度以内
        /// 默认值：400 字符
        /// </summary>
        public int GlobalSummaryMaxChars { get; set; } = 400;

        /// <summary>
        /// 段落级小摘要的最大字符数
        /// 默认值：50 字符
        /// </summary>
        public int ParagraphSummaryMaxChars { get; set; } = 50;

        /// <summary>
        /// 是否启用对话摘要功能
        /// 默认值：true
        /// </summary>
        public bool EnableSummary { get; set; } = true;

        /// <summary>
        /// 触发摘要的最小内容长度阈值（字符数）
        /// 如果待摘要内容总长度小于此值，则跳过本次摘要
        /// 默认值：20 字符
        /// </summary>
        public int MinContentLengthForSummary { get; set; } = 20;

        /// <summary>
        /// 保留最近几条消息不参与摘要（尾部保护）
        /// 这些消息会作为原文发送给主模型
        /// 默认值：2（最后一轮对话，即一条用户消息 + 一条助手回复）
        /// </summary>
        public int KeepTailCount { get; set; } = 2;

        /// <summary>
        /// 摘要模型名称（默认使用 gpt-4o-mini，低成本快速）
        /// </summary>
        public string SummaryModelName { get; set; } = "gpt-4o-mini";

        /// <summary>
        /// 摘要请求的最大 tokens
        /// 默认值：256
        /// </summary>
        public int SummaryMaxTokens { get; set; } = 256;

        /// <summary>
        /// 是否在上下文中始终保留第一条用户消息（首尾保留策略）
        /// 启用后，即使有摘要，第一条用户消息也会作为原文发送，作为"对话起点锚点"
        /// 这可以确保 AI 永远知道对话是如何开始的
        /// 默认值：true
        /// </summary>
        public bool KeepFirstUserMessage { get; set; } = true;

        /// <summary>
        /// 创建默认配置
        /// </summary>
        public static ContextBuildOptions Default => new ContextBuildOptions();

        /// <summary>
        /// 创建高压缩配置（适用于长对话）
        /// </summary>
        public static ContextBuildOptions HighCompression => new ContextBuildOptions
        {
            CompressThresholdChars = 10,
            TailMessageCount = 2,
            GlobalSummaryMaxChars = 300,
            ParagraphSummaryMaxChars = 30,
            MinContentLengthForSummary = 10,
            KeepTailCount = 2
        };

        /// <summary>
        /// 创建低压缩配置（适用于短对话，保留更多原文）
        /// </summary>
        public static ContextBuildOptions LowCompression => new ContextBuildOptions
        {
            CompressThresholdChars = 50,
            TailMessageCount = 8,
            GlobalSummaryMaxChars = 600,
            ParagraphSummaryMaxChars = 80,
            MinContentLengthForSummary = 30,
            KeepTailCount = 4
        };
    }
}


