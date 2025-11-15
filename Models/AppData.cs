using System.Collections.Generic;

namespace AiCallPlatform.Models
{
    /// <summary>
    /// 应用数据（用于持久化）
    /// </summary>
    public class AppData
    {
        public List<ApiConfig> ApiConfigs { get; set; }
        public List<Conversation> Conversations { get; set; }
        public List<ConversationGroup> Groups { get; set; }
        
        // 托盘和快捷键设置
        public TraySettings TraySettings { get; set; }
        
        // 用户个人信息配置
        public UserProfile UserProfile { get; set; }
        
        // 快捷短语列表
        public List<QuickPhrase> QuickPhrases { get; set; }
        
        // 快捷短语分类列表
        public List<string> QuickPhraseCategories { get; set; }

        public AppData()
        {
            ApiConfigs = new List<ApiConfig>();
            Conversations = new List<Conversation>();
            Groups = new List<ConversationGroup>();
            TraySettings = new TraySettings();
            UserProfile = new UserProfile();
            QuickPhrases = new List<QuickPhrase>();
            QuickPhraseCategories = new List<string> { "默认", "问候", "请求", "感谢", "工作", "编程" };
        }
    }

    /// <summary>
    /// 托盘和快捷键设置
    /// </summary>
    public class TraySettings
    {
        /// <summary>
        /// 快捷键 - 修饰键（Ctrl, Alt, Shift, Win）
        /// </summary>
        public string HotKeyModifiers { get; set; }
        
        /// <summary>
        /// 快捷键 - 主键
        /// </summary>
        public string HotKey { get; set; }
        
        /// <summary>
        /// 是否显示托盘提示
        /// </summary>
        public bool ShowTrayTip { get; set; }
        
        /// <summary>
        /// 最小化到托盘
        /// </summary>
        public bool MinimizeToTray { get; set; }
        
        /// <summary>
        /// 主题模式：0=明亮模式(Light), 1=暗夜模式(Dark), 2=跟随系统(Auto)
        /// </summary>
        public int ThemeMode { get; set; }
        
        /// <summary>
        /// ⭐ 程序激活状态
        /// </summary>
        public bool IsActivated { get; set; }
        
        /// <summary>
        /// ⭐ 激活使用的API密钥（首次激活时保存）
        /// </summary>
        public string ActivationApiKey { get; set; }
        
        /// <summary>
        /// ⭐ 激活时间
        /// </summary>
        public System.DateTime? ActivationDate { get; set; }

        public TraySettings()
        {
            HotKeyModifiers = "Ctrl+Shift";
            HotKey = "A";
            ShowTrayTip = true;
            MinimizeToTray = true;
            ThemeMode = 2; // 默认跟随系统
            IsActivated = false;
            ActivationApiKey = "";
        }
    }
}



