using System;

namespace AiCallPlatform.Models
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
        /// 是否启用全局配置
        /// </summary>
        public bool IsEnabled { get; set; }

        public UserProfile()
        {
            Name = "";
            Age = null;
            Occupation = "";
            Hobbies = "";
            PreferredLanguage = "中文";
            IsEnabled = false;
        }

        /// <summary>
        /// 生成系统提示词
        /// </summary>
        public string GenerateSystemPrompt()
        {
            if (!IsEnabled) return "";

            var prompt = "关于用户的背景信息：\n";
            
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

            prompt += "\n请根据以上背景信息，以合适的方式与用户交流。";
            
            return prompt;
        }
    }
}

