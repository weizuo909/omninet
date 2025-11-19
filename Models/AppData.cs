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
        
        // ⭐ UI 布局设置
        public UiLayoutSettings UiLayout { get; set; }
        
        // ⭐ 主题设置（字体、背景、透明度等）
        public ThemeSettings ThemeSettings { get; set; }

        public AppData()
        {
            ApiConfigs = new List<ApiConfig>();
            Conversations = new List<Conversation>();
            Groups = new List<ConversationGroup>();
            TraySettings = new TraySettings();
            UserProfile = new UserProfile();
            QuickPhrases = new List<QuickPhrase>();
            QuickPhraseCategories = new List<string> { "默认", "问候", "请求", "感谢", "工作", "编程" };
            UiLayout = new UiLayoutSettings();
            ThemeSettings = new ThemeSettings();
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
    
    /// <summary>
    /// UI 布局设置
    /// </summary>
    public class UiLayoutSettings
    {
        /// <summary>
        /// 窗口宽度
        /// </summary>
        public double WindowWidth { get; set; }
        
        /// <summary>
        /// 窗口高度
        /// </summary>
        public double WindowHeight { get; set; }
        
        /// <summary>
        /// 窗口左边距（屏幕位置X）
        /// </summary>
        public double WindowLeft { get; set; }
        
        /// <summary>
        /// 窗口上边距（屏幕位置Y）
        /// </summary>
        public double WindowTop { get; set; }
        
        /// <summary>
        /// 窗口状态（Normal, Maximized, Minimized）
        /// </summary>
        public string WindowState { get; set; }
        
        /// <summary>
        /// 侧边栏（对话列表）宽度
        /// </summary>
        public double SidebarWidth { get; set; }
        
        /// <summary>
        /// 显示器设备名称（用于多显示器支持）
        /// </summary>
        public string ScreenDeviceName { get; set; }
        
        /// <summary>
        /// 布局模板名称（可选："宽屏模式"、"窄屏模式"、"平衡模式"、"自定义"）
        /// </summary>
        public string LayoutTemplate { get; set; }
        
        /// <summary>
        /// 主题模式：0=明亮模式(Light), 1=暗夜模式(Dark), 2=跟随系统(Auto)
        /// </summary>
        public int ThemeMode { get; set; }
        
        /// <summary>
        /// API配置窗口 - 左侧列表宽度
        /// </summary>
        public double ApiConfigListWidth { get; set; }
        
        /// <summary>
        /// 模型管理窗口 - 分类列表宽度
        /// </summary>
        public double ModelManagementCategoryListWidth { get; set; }
        
        public UiLayoutSettings()
        {
            // 默认值（首次启动时使用）
            WindowWidth = 0;  // 0 表示使用默认的屏幕80%
            WindowHeight = 0;
            WindowLeft = 0;
            WindowTop = 0;
            WindowState = "Normal";
            SidebarWidth = 280;  // 默认侧边栏宽度
            ScreenDeviceName = "";  // 空表示使用主显示器
            LayoutTemplate = "自定义";  // 默认为自定义
            ThemeMode = 2;  // 默认跟随系统
            ApiConfigListWidth = 200;  // 默认API配置列表宽度
            ModelManagementCategoryListWidth = 200;  // 默认模型管理分类列表宽度
        }
    }
}



