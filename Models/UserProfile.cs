using System;

namespace OMNINET.Models
{
    /// <summary>
    /// 用户个人信息配置
    /// </summary>
    public class UserProfile
    {
        /// <summary>
        /// 称呼/姓名
        /// </summary>
        public string Name { get; set; }
        
        /// <summary>
        /// ⭐ 用户头像路径
        /// </summary>
        public string AvatarPath { get; set; }

        /// <summary>
        /// 年龄
        /// </summary>
        public int? Age { get; set; }

        /// <summary>
        /// 职业
        /// </summary>
        public string Occupation { get; set; }

        /// <summary>
        /// 兴趣爱好
        /// </summary>
        public string Hobbies { get; set; }

        /// <summary>
        /// 首选语言
        /// </summary>
        public string PreferredLanguage { get; set; }

        /// <summary>
        /// 回答风格
        /// </summary>
        public string ResponseStyle { get; set; }

        /// <summary>
        /// 回答详细度
        /// </summary>
        public string DetailLevel { get; set; }

        /// <summary>
        /// 专业领域
        /// </summary>
        public string ExpertiseField { get; set; }

        /// <summary>
        /// 响应格式偏好
        /// </summary>
        public string ResponseFormat { get; set; }

        /// <summary>
        /// 是否启用全局配置
        /// </summary>
        public bool IsEnabled { get; set; }

        public UserProfile()
        {
            Name = "";
            AvatarPath = "";  // ⭐ 默认空，使用默认图标
            Age = null;
            Occupation = "";
            Hobbies = "";
            PreferredLanguage = "中文";
            ResponseStyle = "专业严谨";
            DetailLevel = "适中";
            ExpertiseField = "通用";
            ResponseFormat = "Markdown";
            IsEnabled = false;
        }

        /// <summary>
        /// 生成系统提示词
        /// </summary>
        public string GenerateSystemPrompt()
        {
            if (!IsEnabled) return "";

            var prompt = "## 用户背景信息\n";
            
            if (!string.IsNullOrWhiteSpace(Name))
                prompt += $"- 称呼：{Name}\n";
            
            if (Age.HasValue)
                prompt += $"- 年龄：{Age}岁\n";
            
            if (!string.IsNullOrWhiteSpace(Occupation))
                prompt += $"- 职业：{Occupation}\n";
            
            if (!string.IsNullOrWhiteSpace(Hobbies))
                prompt += $"- 兴趣爱好：{Hobbies}\n";
            
            if (!string.IsNullOrWhiteSpace(PreferredLanguage))
                prompt += $"- 首选语言：{PreferredLanguage}\n";

            // AI精准设置
            prompt += "\n## 响应要求\n";
            
            if (!string.IsNullOrWhiteSpace(ResponseStyle))
            {
                string styleDesc = "以专业的方式回答";
                if (ResponseStyle == "专业严谨")
                    styleDesc = "使用专业术语，逻辑清晰，表述严谨";
                else if (ResponseStyle == "通俗易懂")
                    styleDesc = "用简单的语言解释，举例说明，避免过多专业术语";
                else if (ResponseStyle == "友好随意")
                    styleDesc = "语气轻松友好，像朋友聊天一样";
                else if (ResponseStyle == "教学式")
                    styleDesc = "循序渐进地讲解，多举例子，适合学习";
                else if (ResponseStyle == "简洁直接")
                    styleDesc = "直接给出答案，简明扼要";
                
                prompt += $"- 回答风格：{styleDesc}\n";
            }
            
            if (!string.IsNullOrWhiteSpace(DetailLevel))
            {
                string detailDesc = "适度详细";
                if (DetailLevel == "简洁")
                    detailDesc = "给出核心要点即可，避免冗长";
                else if (DetailLevel == "适中")
                    detailDesc = "适度详细，包含关键信息和必要解释";
                else if (DetailLevel == "详细")
                    detailDesc = "提供完整信息，包括背景、原理和示例";
                else if (DetailLevel == "非常详细")
                    detailDesc = "深入阐述，包括各种细节、边界情况和最佳实践";
                
                prompt += $"- 详细程度：{detailDesc}\n";
            }
            
            if (!string.IsNullOrWhiteSpace(ExpertiseField) && ExpertiseField != "通用")
            {
                prompt += $"- 专业领域：优先从{ExpertiseField}角度回答\n";
            }
            
            if (!string.IsNullOrWhiteSpace(ResponseFormat))
            {
                string formatDesc = "使用Markdown格式";
                if (ResponseFormat == "纯文本")
                    formatDesc = "使用纯文本，不使用特殊格式";
                else if (ResponseFormat == "Markdown")
                    formatDesc = "使用Markdown格式，合理使用标题、列表、代码块等";
                else if (ResponseFormat == "带代码示例")
                    formatDesc = "在解释时优先提供可运行的代码示例";
                else if (ResponseFormat == "列表形式")
                    formatDesc = "尽量用列表、表格等结构化形式组织信息";
                
                prompt += $"- 格式要求：{formatDesc}\n";
            }

            prompt += "\n请严格按照以上要求回答用户的问题。";
            
            return prompt;
        }
    }
}

