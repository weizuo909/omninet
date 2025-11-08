using System;

namespace AiCallPlatform.Models
{
    /// <summary>
    /// 快捷短语（备用语）
    /// </summary>
    public class QuickPhrase
    {
        public string Id { get; set; }
        
        /// <summary>
        /// 短语标题
        /// </summary>
        public string Title { get; set; }
        
        /// <summary>
        /// 短语内容
        /// </summary>
        public string Content { get; set; }
        
        /// <summary>
        /// 分类标签
        /// </summary>
        public string Category { get; set; }
        
        /// <summary>
        /// 排序顺序
        /// </summary>
        public int Order { get; set; }
        
        /// <summary>
        /// 创建时间
        /// </summary>
        public DateTime CreatedAt { get; set; }
        
        /// <summary>
        /// 使用次数
        /// </summary>
        public int UseCount { get; set; }

        public QuickPhrase()
        {
            Id = Guid.NewGuid().ToString();
            Title = "";
            Content = "";
            Category = "默认";
            Order = 0;
            CreatedAt = DateTime.Now;
            UseCount = 0;
        }
    }
}

