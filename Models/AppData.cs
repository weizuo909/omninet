using System.Collections.Generic;
using Newtonsoft.Json;

namespace OMNINET.Models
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
        
        // ⭐ 导出设置（Word模板等）
        public ExportSettings ExportSettings { get; set; }
        
        // ⭐ 模型分类排序（分类名称列表，按显示顺序）
        public List<string> ModelCategorySortOrder { get; set; }
        
        #region 脏标记机制（不序列化）
        
        /// <summary>
        /// 数据是否被修改过（需要保存）
        /// </summary>
        [JsonIgnore]
        public bool IsDirty { get; private set; }
        
        /// <summary>
        /// 标记数据为已修改
        /// </summary>
        public void MarkDirty()
        {
            if (!IsDirty)
            {
                IsDirty = true;
                System.Diagnostics.Debug.WriteLine("📝 [AppData] 数据已标记为脏（需要保存）");
            }
        }
        
        /// <summary>
        /// 清除脏标记（保存后调用）
        /// </summary>
        public void ClearDirty()
        {
            IsDirty = false;
            System.Diagnostics.Debug.WriteLine("✅ [AppData] 脏标记已清除");
        }
        
        #endregion
        
        #region 分组费用缓存（不序列化）
        
        /// <summary>
        /// 当前分组总费用缓存（USD）
        /// </summary>
        [JsonIgnore]
        public decimal CurrentGroupTotalCostUSD { get; set; }
        
        /// <summary>
        /// 费用缓存是否已初始化
        /// </summary>
        [JsonIgnore]
        public bool IsCostCacheInitialized { get; set; }
        
        #endregion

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
            ExportSettings = new ExportSettings();
            ModelCategorySortOrder = new List<string>();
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
    
    /// <summary>
    /// 导出设置
    /// </summary>
    public class ExportSettings
    {
        /// <summary>
        /// Word 模板路径
        /// </summary>
        public string WordTemplatePath { get; set; }
        
        /// <summary>
        /// PowerPoint 模板路径
        /// </summary>
        public string PowerPointTemplatePath { get; set; }
        
        /// <summary>
        /// 是否包含图片
        /// </summary>
        public bool IncludeImages { get; set; }
        
        /// <summary>
        /// 是否包含用户消息
        /// </summary>
        public bool IncludeUserMessages { get; set; }
        
        /// <summary>
        /// 是否包含AI回复
        /// </summary>
        public bool IncludeAssistantMessages { get; set; }
        
        /// <summary>
        /// 是否渲染Markdown（适用于非Markdown格式）
        /// </summary>
        public bool RenderMarkdown { get; set; }
        
        /// <summary>
        /// 默认导出格式（Markdown=0, PDF=1, Word=2, PowerPoint=3, PlainText=4, HTML=5）
        /// </summary>
        public int DefaultExportFormat { get; set; }
        
        /// <summary>
        /// 默认导出路径
        /// </summary>
        public string DefaultExportPath { get; set; }
        
        /// <summary>
        /// 导出后自动打开文件
        /// </summary>
        public bool AutoOpenAfterExport { get; set; }
        
        /// <summary>
        /// 导出后自动打开文件所在文件夹
        /// </summary>
        public bool AutoOpenFolder { get; set; }
        
        /// <summary>
        /// 文件名模板（支持变量：{title}=对话标题, {date}=日期, {time}=时间）
        /// </summary>
        public string FileNameTemplate { get; set; }
        
        /// <summary>
        /// 【设置模块】是否在导出对话框中显示 PDF 格式
        /// </summary>
        public bool ShowPdfFormat { get; set; }
        
        /// <summary>
        /// 【设置模块】是否在导出对话框中显示 Word 格式
        /// </summary>
        public bool ShowWordFormat { get; set; }
        
        /// <summary>
        /// 【设置模块】是否在导出对话框中显示 PowerPoint 格式
        /// </summary>
        public bool ShowPowerPointFormat { get; set; }
        
        /// <summary>
        /// 【设置模块】是否在导出对话框中显示 HTML 格式
        /// </summary>
        public bool ShowHtmlFormat { get; set; }
        
        /// <summary>
        /// 【设置模块】是否在导出对话框中显示 Markdown 格式
        /// </summary>
        public bool ShowMarkdownFormat { get; set; }
        
        /// <summary>
        /// 【设置模块】是否在导出对话框中显示纯文本格式
        /// </summary>
        public bool ShowPlainTextFormat { get; set; }
        
        /// <summary>
        /// 【设置模块】是否在导出对话框中显示"仅导出图片"选项
        /// </summary>
        public bool ShowImagesOnlyOption { get; set; }
        
        /// <summary>
        /// 【设置模块】是否在导出对话框中显示"仅导出AI回复"选项
        /// </summary>
        public bool ShowExportAiOnlyOption { get; set; }
        
        /// <summary>
        /// 【设置模块】是否在导出对话框中显示"仅导出用户问题"选项
        /// </summary>
        public bool ShowExportUserOnlyOption { get; set; }
        
        /// <summary>
        /// 【设置模块】标点符号模式：0=保持原样, 1=转换为中文标点, 2=转换为英文标点
        /// </summary>
        public int PunctuationMode { get; set; }
        
        /// <summary>
        /// ⭐ 是否显示"单个导出"选项（每个对话单独导出一个文件）
        /// </summary>
        public bool ShowSeparateExportOption { get; set; }
        
        /// <summary>
        /// ⭐ 是否显示"合并导出"选项（所有对话合并到一个文件）
        /// </summary>
        public bool ShowMergedExportOption { get; set; }
        
        public ExportSettings()
        {
            WordTemplatePath = "";
            PowerPointTemplatePath = "";
            IncludeImages = true;
            IncludeUserMessages = true;
            IncludeAssistantMessages = true;
            RenderMarkdown = true;
            DefaultExportFormat = 0; // Markdown
            DefaultExportPath = "";
            AutoOpenAfterExport = false;
            AutoOpenFolder = true;
            FileNameTemplate = "{title}_{date}";
            
            // 【设置模块】默认显示所有导出格式
            ShowPdfFormat = true;
            ShowWordFormat = true;
            ShowPowerPointFormat = true;
            ShowHtmlFormat = true;
            ShowMarkdownFormat = true;
            ShowPlainTextFormat = true;
            ShowImagesOnlyOption = true;
            ShowExportAiOnlyOption = true;
            ShowExportUserOnlyOption = true;
            
            // ⭐ 默认显示两种导出方式
            ShowSeparateExportOption = true;
            ShowMergedExportOption = true;
            
            // 【设置模块】默认保持原样
            PunctuationMode = 0;
        }
    }
}



