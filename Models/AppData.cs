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
        
        /// <summary>
        /// 全局累计费用（美元）- 所有对话的总花费
        /// </summary>
        public decimal TotalCumulativeCost { get; set; }

        public AppData()
        {
            ApiConfigs = new List<ApiConfig>();
            Conversations = new List<Conversation>();
            Groups = new List<ConversationGroup>();
            TraySettings = new TraySettings();
            TotalCumulativeCost = 0m;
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

        public TraySettings()
        {
            HotKeyModifiers = "Ctrl+Alt";
            HotKey = "Q";
            ShowTrayTip = true;
            MinimizeToTray = true;
        }
    }
}



