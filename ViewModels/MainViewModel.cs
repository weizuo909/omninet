using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using System.IO;
using System.Threading;
using OMNINET.Helpers;
using OMNINET.Models;
using OMNINET.Services;
using OMNINET.Views;

namespace OMNINET.ViewModels
{
    /// <summary>
    /// 主窗口ViewModel
    /// </summary>
    public class MainViewModel : ViewModelBase
    {
        // 🔔 流式输出完成事件（通知MainWindow同步最后一条消息到WebView）
        public event EventHandler<Message> StreamingCompleted;
        
        // 🔔 流式输出被暂停事件（通知MainWindow添加暂停标记）
        public event EventHandler<Message> StreamingPaused;

        // ⭐ 对话切换事件（用于通知UI更新WebView2输入框）
        public event EventHandler<Conversation> ConversationSwitched;
        
        private readonly DataService _dataService;
        private readonly ApiService _apiService;
        private readonly ConversationMemoryService _memoryService;
        private AppData _appData;
        private CancellationTokenSource _cancellationTokenSource;

        #region 流式输出缓冲区机制
        
        /// <summary>
        /// 流式输出缓冲区（线程安全）
        /// </summary>
        private readonly StringBuilder _streamingBuffer = new StringBuilder();
        
        /// <summary>
        /// 缓冲区同步锁
        /// </summary>
        private readonly object _streamingBufferLock = new object();
        
        /// <summary>
        /// UI 刷新定时器（用于 Debounce）
        /// </summary>
        private DispatcherTimer _streamingUITimer;
        
        /// <summary>
        /// 当前正在流式输出的消息
        /// </summary>
        private Message _currentStreamingMessage;
        
        /// <summary>
        /// UI 刷新间隔（毫秒）- 平衡流畅度和性能
        /// </summary>
        private const int STREAMING_UI_REFRESH_INTERVAL_MS = 33; // ~30fps
        
        #endregion
        
        /// <summary>
        /// 应用数据（公开访问，用于托盘设置等）
        /// </summary>
        public AppData AppData => _appData;

        private ObservableCollection<ApiConfig> _apiConfigs;
        public ObservableCollection<ApiConfig> ApiConfigs
        {
            get => _apiConfigs;
            set => SetProperty(ref _apiConfigs, value);
        }

        #region 属性

        private ObservableCollection<ConversationGroup> _groups;
        public ObservableCollection<ConversationGroup> Groups
        {
            get => _groups;
            set => SetProperty(ref _groups, value);
        }

        private ObservableCollection<Conversation> _conversations;
        public ObservableCollection<Conversation> Conversations
        {
            get => _conversations;
            set => SetProperty(ref _conversations, value);
        }

        private Conversation _currentConversation;
        public Conversation CurrentConversation
        {
            get => _currentConversation;
            set
            {
                if (SetProperty(ref _currentConversation, value))
                {
                    LoadMessages();

                    if (value?.ApiConfigId != null && ApiConfigs != null)
                    {
                        var matchedConfig = ApiConfigs.FirstOrDefault(cfg => cfg.Id == value.ApiConfigId);
                        if (matchedConfig != null && matchedConfig != CurrentApiConfig)
                        {
                            CurrentApiConfig = matchedConfig;
                        }
                    }
                    
                    // ⭐ 触发对话切换事件，通知UI更新WebView2输入框
                    // WebView2 会根据 value.PendingInput 自动恢复或清空
                    ConversationSwitched?.Invoke(this, value);
                    
                    System.Diagnostics.Debug.WriteLine($"🔄 切换到对话: {value?.Title}");

                    // 重新计算当前对话的费用
                    CalculateCurrentConversationCost();
                }
            }
        }

        private ObservableCollection<Message> _messages;
        public ObservableCollection<Message> Messages
        {
            get => _messages;
            set => SetProperty(ref _messages, value);
        }

        private ObservableCollection<TocItem> _tocItems;
        public ObservableCollection<TocItem> TocItems
        {
            get => _tocItems;
            set => SetProperty(ref _tocItems, value);
        }

        private string _inputText;
        public string InputText
        {
            get => _inputText;
            set
            {
                if (SetProperty(ref _inputText, value))
                {
                    // 通知发送命令重新评估CanExecute
                    ((RelayCommand)SendMessageCommand)?.RaiseCanExecuteChanged();
                }
            }
        }

        private bool _isSending;
        public bool IsSending
        {
            get => _isSending;
            set => SetProperty(ref _isSending, value);
        }

        private string _currentModelPriceDisplay;
        public string CurrentModelPriceDisplay
        {
            get => _currentModelPriceDisplay;
            set => SetProperty(ref _currentModelPriceDisplay, value);
        }

        private System.Windows.Visibility _currentModelPriceVisibility = System.Windows.Visibility.Collapsed;
        public System.Windows.Visibility CurrentModelPriceVisibility
        {
            get => _currentModelPriceVisibility;
            set => SetProperty(ref _currentModelPriceVisibility, value);
        }

        private decimal _currentConversationCost = 0;
        public decimal CurrentConversationCost
        {
            get => _currentConversationCost;
            set => SetProperty(ref _currentConversationCost, value);
        }

        private string _currentConversationCostDisplay;
        public string CurrentConversationCostDisplay
        {
            get => _currentConversationCostDisplay;
            set => SetProperty(ref _currentConversationCostDisplay, value);
        }

        private System.Windows.Visibility _currentConversationCostVisibility = System.Windows.Visibility.Collapsed;
        public System.Windows.Visibility CurrentConversationCostVisibility
        {
            get => _currentConversationCostVisibility;
            set => SetProperty(ref _currentConversationCostVisibility, value);
        }

        // 当前分组总费用（人民币）
        private decimal _currentGroupTotalCostUSD = 0m;
        public decimal CurrentGroupTotalCostUSD
        {
            get => _currentGroupTotalCostUSD;
            set
            {
                System.Diagnostics.Debug.WriteLine($"🔄 CurrentGroupTotalCostUSD 更新: {_currentGroupTotalCostUSD:F8} → {value:F8}");
                if (SetProperty(ref _currentGroupTotalCostUSD, value))
                {
                    System.Diagnostics.Debug.WriteLine($"✅ 属性已更新，触发 CurrentGroupCostDisplayCNY 通知");
                    OnPropertyChanged(nameof(CurrentGroupCostDisplayCNY));
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ 值未变化，未触发通知");
                }
            }
        }

        public string CurrentGroupCostDisplayCNY
        {
            get
            {
                var displayValue = ExchangeRateService.FormatAsCNYSync(CurrentGroupTotalCostUSD);
                System.Diagnostics.Debug.WriteLine($"🎨 CurrentGroupCostDisplayCNY 被读取: {displayValue} (基于 ${CurrentGroupTotalCostUSD:F8})");
                return displayValue;
            }
        }

        // 临时附件列表（发送前暂存）
        private List<MessageAttachment> _pendingAttachments = new List<MessageAttachment>();

        private ObservableCollection<string> _previewImages;
        public ObservableCollection<string> PreviewImages
        {
            get => _previewImages;
            set => SetProperty(ref _previewImages, value);
        }

        private ConversationGroup _selectedGroup;
        public ConversationGroup SelectedGroup
        {
            get => _selectedGroup;
            set
            {
                if (SetProperty(ref _selectedGroup, value))
                {
                    LoadConversations();
                    // 切换分组时重新计算总费用
                    CalculateCurrentGroupTotalCost();
                }
            }
        }

        // ⭐ 联网搜索开关
        private bool _enableWebSearch;
        public bool EnableWebSearch
        {
            get => _enableWebSearch;
            set
            {
                if (SetProperty(ref _enableWebSearch, value))
                {
                    UpdateWebSearchStatus();
                }
            }
        }

        // ⭐ 联网搜索状态提示
        private string _webSearchStatusMessage;
        public string WebSearchStatusMessage
        {
            get => _webSearchStatusMessage;
            set => SetProperty(ref _webSearchStatusMessage, value);
        }

        // ⭐ 联网搜索是否真正可用
        private bool _isWebSearchActuallySupported;
        public bool IsWebSearchActuallySupported
        {
            get => _isWebSearchActuallySupported;
            set => SetProperty(ref _isWebSearchActuallySupported, value);
        }

        // ⭐ 工具步骤列表（用于可视化联网过程）
        private ObservableCollection<Models.ToolStep> _toolSteps;
        public ObservableCollection<Models.ToolStep> ToolSteps
        {
            get => _toolSteps;
            set => SetProperty(ref _toolSteps, value);
        }

        // ⭐ 是否显示工具步骤面板
        private bool _isToolStepsPanelVisible;
        public bool IsToolStepsPanelVisible
        {
            get => _isToolStepsPanelVisible;
            set => SetProperty(ref _isToolStepsPanelVisible, value);
        }

        private ApiConfig _currentApiConfig;
        public ApiConfig CurrentApiConfig
        {
            get => _currentApiConfig;
            set
            {
                if (SetProperty(ref _currentApiConfig, value))
                {
                    UpdateCurrentModelPrice();
                    // 🔥 修复：切换模型时重新计算费用（使用新模型的价格）
                    CalculateCurrentConversationCost();
                    // ⭐ 更新联网搜索状态
                    UpdateWebSearchStatus();
                    if (CurrentConversation != null)
                    {
                        CurrentConversation.ApiConfigId = value?.Id;
                        CurrentConversation.UpdatedAt = DateTime.Now;
                        SaveData();
                    }
                }
            }
        }

        private bool _isSelectMode;
        public bool IsSelectMode
        {
            get => _isSelectMode;
            set => SetProperty(ref _isSelectMode, value);
        }
        
        // ⭐ 引用消息属性（用于类似ChatGPT的引用功能）
        private Message _quotedMessage;
        public Message QuotedMessage
        {
            get => _quotedMessage;
            set => SetProperty(ref _quotedMessage, value);
        }

        // ⭐ 当前引用信息（来自WebView2的引用）
        public Models.QuoteInfo CurrentQuote { get; set; }

        #endregion

        #region 命令

        public ICommand SendMessageCommand { get; }
        public ICommand StopGenerationCommand { get; }
        public ICommand NewConversationCommand { get; }
        public ICommand DeleteConversationCommand { get; }
        public ICommand NewGroupCommand { get; }
        public ICommand DeleteGroupCommand { get; }
        public ICommand UploadImageCommand { get; }
        public ICommand OpenSettingsCommand { get; }
        public ICommand RemoveImageCommand { get; }

        #endregion

        public MainViewModel()
        {
            // ⭐ 使用全局数据服务（避免重复创建）
            _dataService = App.DataService ?? new DataService();
            _apiService = new ApiService();
            _memoryService = new ConversationMemoryService();

            ApiConfigs = new ObservableCollection<ApiConfig>();
            Groups = new ObservableCollection<ConversationGroup>();
            Conversations = new ObservableCollection<Conversation>();
            Messages = new ObservableCollection<Message>();
            TocItems = new ObservableCollection<TocItem>();
            PreviewImages = new ObservableCollection<string>();
            ToolSteps = new ObservableCollection<Models.ToolStep>();

            // 初始化联网搜索开关（默认关闭）
            EnableWebSearch = false;
            IsToolStepsPanelVisible = false;
            UpdateWebSearchStatus();

            // 初始化命令
            // ⭐ 修改发送按钮启用条件：有文字或有图片时都能发送
            SendMessageCommand = new RelayCommand(async _ => await SendMessage(), _ => !IsSending && (!string.IsNullOrWhiteSpace(InputText) || _pendingAttachments.Count > 0));
            StopGenerationCommand = new RelayCommand(_ => StopGeneration(), _ => IsSending);
            NewConversationCommand = new RelayCommand(_ => CreateNewConversation());
            DeleteConversationCommand = new RelayCommand(DeleteConversation);
            NewGroupCommand = new RelayCommand(_ => CreateNewGroup());
            DeleteGroupCommand = new RelayCommand(DeleteGroup);
            UploadImageCommand = new RelayCommand(_ => UploadImage());
            OpenSettingsCommand = new RelayCommand(_ => OpenSettings());
            RemoveImageCommand = new RelayCommand(param => RemoveImage(param as string));

            // ⭐ 尝试使用全局共享数据（避免重复加载）
            if (App.CurrentData != null)
            {
                System.Diagnostics.Debug.WriteLine("✅ [ViewModel] 使用全局共享数据");
                LoadDataFromPreloaded(App.CurrentData);
            }
            else
            {
                System.Diagnostics.Debug.WriteLine("⚠️ [ViewModel] 全局数据未初始化，从磁盘加载");
                LoadData();
            }
        }

        /// <summary>
        /// 加载数据
        /// </summary>
        private void LoadData()
        {
            try
            {
                _appData = _dataService.LoadData();

                InitializeFromAppData();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"加载数据失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        
        /// <summary>
        /// 使用预加载的数据初始化
        /// </summary>
        public void LoadDataFromPreloaded(AppData preloadedData)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("🚀 使用预加载数据初始化 ViewModel...");
                
                if (preloadedData != null)
                {
                    _appData = preloadedData;
                    InitializeFromAppData();
                    System.Diagnostics.Debug.WriteLine("✅ ViewModel 初始化完成（使用预加载数据）");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine("⚠️ 预加载数据为空，使用默认加载方式");
                    LoadData();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 使用预加载数据初始化失败: {ex.Message}");
                MessageBox.Show($"初始化失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        
        /// <summary>
        /// 从 AppData 初始化 ViewModel（提取公共逻辑）
        /// </summary>
        private void InitializeFromAppData()
        {
            RefreshApiConfigs();

            Groups.Clear();
            foreach (var group in _appData.Groups)
            {
                Groups.Add(group);
            }

            // ⭐ 确保默认分组存在（不可删除）
            var defaultGroup = Groups.FirstOrDefault(g => g.Name == "默认分组");
            if (defaultGroup == null)
            {
                defaultGroup = new ConversationGroup { Name = "默认分组", SortOrder = -1 }; // SortOrder = -1 确保始终在最前
                Groups.Insert(0, defaultGroup);
                _appData.Groups.Insert(0, defaultGroup);
                System.Diagnostics.Debug.WriteLine("✅ 已恢复默认分组");
            }
            else
            {
                // 确保默认分组在第一位
                int currentIndex = Groups.IndexOf(defaultGroup);
                if (currentIndex > 0)
                {
                    Groups.Move(currentIndex, 0);
                    _appData.Groups.Remove(defaultGroup);
                    _appData.Groups.Insert(0, defaultGroup);
                }
                defaultGroup.SortOrder = -1; // 确保始终排在最前
            }

            SelectedGroup = Groups.FirstOrDefault();

            // 加载默认API配置
            CurrentApiConfig = _appData.ApiConfigs.FirstOrDefault(c => c.IsDefault) 
                ?? _appData.ApiConfigs.FirstOrDefault();
            
            // 初始化汇率服务
            InitializeExchangeRate();
            
            // ⭐⭐⭐ 优化：仅在费用缓存未初始化时才计算（避免重复计算）
            if (!_appData.IsCostCacheInitialized)
            {
                System.Diagnostics.Debug.WriteLine("🔄 [ViewModel] 首次计算分组费用...");
                CalculateCurrentGroupTotalCostInternal(isInitialLoad: true);
                _appData.IsCostCacheInitialized = true;
            }
            else
            {
                // 使用缓存的费用
                CurrentGroupTotalCostUSD = _appData.CurrentGroupTotalCostUSD;
                System.Diagnostics.Debug.WriteLine($"✅ [ViewModel] 使用缓存的分组费用: ${CurrentGroupTotalCostUSD:F8}");
            }
            
            // ⭐ 初始化对话记忆/摘要服务
            InitializeMemoryService();
        }

        /// <summary>
        /// 加载对话列表
        /// </summary>
        private void LoadConversations()
        {
            // ⭐ 保存当前对话的ID，避免重新加载后丢失
            var currentConvId = CurrentConversation?.Id;
            
            Conversations.Clear();
            if (SelectedGroup != null)
            {
                // ⭐ 优先按 SortOrder 排序（支持自定义拖拽排序），如果 SortOrder 都是 0 则按时间排序
                var groupConversations = _appData.Conversations
                    .Where(c => c.GroupId == SelectedGroup.Id)
                    .ToList();
                
                // 检查是否有自定义排序（SortOrder 不全为 0）
                bool hasCustomSort = groupConversations.Any(c => c.SortOrder > 0);
                
                var sortedConversations = hasCustomSort
                    ? groupConversations.OrderBy(c => c.SortOrder).ToList()
                    : groupConversations.OrderByDescending(c => c.UpdatedAt).ToList();

                foreach (var conv in sortedConversations)
                {
                    Conversations.Add(conv);
                }
                
                // ⭐ 修复：根据ID恢复当前对话，而不是用对象引用比较
                if (currentConvId != null)
                {
                    var restoredConv = Conversations.FirstOrDefault(c => c.Id == currentConvId);
                    if (restoredConv != null)
                    {
                        // 恢复当前对话（不触发属性变更事件，避免界面闪烁）
                        _currentConversation = restoredConv;
                    }
                    else
                    {
                        // 当前对话不在新列表中，才清空
                        CurrentConversation = null;
                    }
                }
            }
            else
            {
                // 没有选中分组时，清空当前对话
                CurrentConversation = null;
            }
        }

        /// <summary>
        /// 加载消息
        /// </summary>
        private void LoadMessages()
        {
            Messages.Clear();
            if (CurrentConversation != null)
            {
                foreach (var msg in CurrentConversation.Messages)
                {
                    Messages.Add(msg);
                }
            }
        }

        /// <summary>
        /// 发送消息
        /// </summary>
        private async System.Threading.Tasks.Task SendMessage()
        {
            // ⭐ 修改验证逻辑：允许纯图片消息（有附件时即使没有文字也能发送）
            if (CurrentApiConfig == null)
                return;
            
            // 如果既没有文字也没有图片，则不发送
            if (string.IsNullOrWhiteSpace(InputText) && _pendingAttachments.Count == 0)
                return;

            // ⚠️ 强制验证全局配置（必填项）
            if (string.IsNullOrWhiteSpace(_appData.UserProfile.Name) || 
                string.IsNullOrWhiteSpace(_appData.UserProfile.Occupation))
            {
                var result = MessageBox.Show(
                    "⚠️ 全局配置为必填项！\n\n" +
                    "必须填写以下信息才能发送消息：\n" +
                    "• 称呼/姓名\n" +
                    "• 职业\n\n" +
                    "这些信息将帮助AI更好地理解您的背景，提供更精准的回答。\n\n" +
                    "是否立即前往设置页面填写？",
                    "全局配置未完成",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                
                if (result == MessageBoxResult.Yes)
                {
                    // 打开设置窗口
                    OpenSettingsCommand?.Execute(null);
                }
                return;
            }

            // 如果没有当前对话，创建新对话
            if (CurrentConversation == null)
            {
                CreateNewConversation();
            }

            // ⭐ 如果有引用消息，添加引用前缀
            string messageContent = string.IsNullOrEmpty(InputText) ? "" : InputText.Trim();
            Models.QuoteInfo quoteToSave = null;
            
            // 优先处理来自WebView2的引用
            if (CurrentQuote != null && !string.IsNullOrWhiteSpace(CurrentQuote.Text))
            {
                quoteToSave = CurrentQuote;
                
                // 格式化引用内容发送给AI
                var quotePrefix = CurrentQuote.IsPartial ? "【部分引用】" : "【完整引用】";
                var formattedQuote = $"{quotePrefix}\n> {CurrentQuote.Text.Replace("\n", "\n> ")}";
                
                messageContent = string.IsNullOrWhiteSpace(messageContent) 
                    ? formattedQuote 
                    : $"{formattedQuote}\n\n{messageContent}";
                
                System.Diagnostics.Debug.WriteLine($"📝 处理引用: {quotePrefix}, 长度: {CurrentQuote.Text.Length}");
            }
            else if (CurrentQuote != null && string.IsNullOrWhiteSpace(CurrentQuote.Text))
            {
                // ⚠️ 引用文本为空，记录警告并忽略引用
                System.Diagnostics.Debug.WriteLine($"⚠️ 引用文本为空，忽略引用");
                CurrentQuote = null;
            }
            else if (QuotedMessage != null)
            {
                var roleText = QuotedMessage.Role == MessageRole.User ? "用户" : "AI助手";
                
                // ⭐ 智能格式化引用内容：如果包含代码块，保持其完整性
                string formattedQuote;
                if (QuotedMessage.Content.Contains("```"))
                {
                    // 包含代码块：使用分隔线格式，保持代码块完整
                    formattedQuote = $"【引用 - {roleText} {QuotedMessage.Timestamp:MM-dd HH:mm}】\n---\n{QuotedMessage.Content}\n---";
                }
                else
                {
                    // 普通文本：使用引用块格式（> 前缀）
                    formattedQuote = $"【引用 - {roleText} {QuotedMessage.Timestamp:MM-dd HH:mm}】\n> {QuotedMessage.Content.Replace("\n", "\n> ")}";
                }
                
                messageContent = string.IsNullOrWhiteSpace(messageContent) 
                    ? formattedQuote 
                    : $"{formattedQuote}\n\n{messageContent}";
            }
            
            // ⭐ 如果是纯图片消息（没有文字），添加用户界面显示的提示文本
            if (string.IsNullOrWhiteSpace(messageContent) && _pendingAttachments.Count > 0)
            {
                messageContent = _pendingAttachments.Count == 1 
                    ? "[图片]" 
                    : $"[{_pendingAttachments.Count}张图片]";
            }
            
            // ⚠️ 最终验证：确保消息内容不为空
            if (string.IsNullOrWhiteSpace(messageContent))
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 消息内容为空，无法发送");
                MessageBox.Show("消息内容不能为空，请输入文字或添加图片。", "提示", 
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var userMessage = new Message
            {
                Role = MessageRole.User,
                Content = messageContent,
                Attachments = new List<MessageAttachment>(_pendingAttachments), // 添加附件
                Quote = quoteToSave // ⭐ 保存引用信息
            };
            
            // ⚠️ 调试：记录用户消息的附件信息
            System.Diagnostics.Debug.WriteLine($"📨 创建用户消息：");
            System.Diagnostics.Debug.WriteLine($"   内容: {(messageContent.Length > 50 ? messageContent.Substring(0, 50) + "..." : messageContent)}");
            System.Diagnostics.Debug.WriteLine($"   附件数量: {userMessage.Attachments?.Count ?? 0}");
            if (userMessage.Attachments != null && userMessage.Attachments.Count > 0)
            {
                foreach (var att in userMessage.Attachments)
                {
                    System.Diagnostics.Debug.WriteLine($"   - {att.FileName}: {att.FilePath}");
                    System.Diagnostics.Debug.WriteLine($"     文件存在: {File.Exists(att.FilePath)}");
                }
            }

            CurrentConversation.Messages.Add(userMessage);
            Messages.Add(userMessage);
            
            var userInput = InputText;
            InputText = string.Empty;
            
            // ⭐ 清空当前对话的待输入内容（已发送）
            if (CurrentConversation != null)
            {
                CurrentConversation.PendingInput = string.Empty;
            }
            
            System.Diagnostics.Debug.WriteLine($"🧹 清空待发送附件：{_pendingAttachments.Count} 个");
            
            _pendingAttachments.Clear(); // 清空临时附件
            PreviewImages.Clear(); // 清空预览图
            QuotedMessage = null; // ⭐ 清空引用消息
            CurrentQuote = null; // ⭐ 清空当前引用
            
            // ⭐ 创建新的取消令牌
            _cancellationTokenSource?.Dispose();
            _cancellationTokenSource = new CancellationTokenSource();
            var cancellationToken = _cancellationTokenSource.Token;
            
            IsSending = true;

            // 创建助手消息
            var assistantMessage = new Message
            {
                Role = MessageRole.Assistant,
                Content = "",
                IsStreaming = true,
                ModelName = CurrentApiConfig?.Name ?? "AI"  // ⭐ 记录使用的模型
            };
            CurrentConversation.Messages.Add(assistantMessage);
            Messages.Add(assistantMessage);

            try
            {
                // ⚠️ 重要：只发送最近的对话历史，避免 token 消耗过大
                // 只保留最近 20 条消息（10轮对话），并移除图片附件以节省 token
                var messagesToSend = PrepareMessagesForApi(CurrentConversation.Messages.Take(CurrentConversation.Messages.Count - 1).ToList());
                
                // ⭐ 如果启用了联网搜索，清空并显示步骤面板
                if (EnableWebSearch && IsWebSearchActuallySupported)
                {
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        ToolSteps.Clear();
                        IsToolStepsPanelVisible = true;
                        
                        // 添加用户请求步骤
                        var userRequestStep = new Models.ToolStep
                        {
                            StepType = Models.ToolStepType.UserRequest,
                            Title = "👤 用户提问",
                            Detail = messageContent.Length > 100 ? messageContent.Substring(0, 100) + "..." : messageContent,
                            Timestamp = DateTime.Now
                        };
                        ToolSteps.Add(userRequestStep);
                    });
                }
                else if (EnableWebSearch && !IsWebSearchActuallySupported)
                {
                    // 用户开启了联网但 API 不支持，显示警告
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        MessageBox.Show(
                            $"⚠️ 当前模型/API 不支持联网搜索功能\n\n" +
                            $"当前配置：{CurrentApiConfig?.Name}\n" +
                            $"模型：{CurrentApiConfig?.Model}\n\n" +
                            $"支持联网的模型：\n" +
                            $"• OpenAI: gpt-4o, gpt-4o-mini, gpt-4-turbo\n" +
                            $"• Google: gemini-2.0, gemini-1.5\n" +
                            $"• Anthropic: claude-3.5, claude-3.7, claude-4\n" +
                            $"• DeepSeek: deepseek-r1（需阿里云 API）\n\n" +
                            $"将以普通模式继续对话。",
                            "联网搜索不可用",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning);
                    });
                }
                
                // ⭐ 初始化流式输出缓冲区
                InitStreamingBuffer(assistantMessage);
                
                // 调用API获取流式响应（使用支持工具的新方法）
                var result = await _apiService.SendMessageStreamWithToolsAsync(
                    CurrentApiConfig,
                    messagesToSend,
                    EnableWebSearch && IsWebSearchActuallySupported,
                    chunk =>
                    {
                        // 🚀 使用缓冲区机制：线程安全地追加数据，由定时器刷新 UI
                        AppendToStreamingBuffer(chunk);
                    },
                    step =>
                    {
                        // 工具步骤回调（在UI线程更新）
                        Application.Current.Dispatcher.InvokeAsync(() =>
                        {
                            ToolSteps.Add(step);
                        }, System.Windows.Threading.DispatcherPriority.Normal);
                    },
                    cancellationToken);
                
                var tokenUsage = result.Usage;
                var receivedAttachments = result.Attachments;
                var fullResponse = result.Response; // ⭐ 获取完整的 API 响应

                // 在UI线程更新状态
                Application.Current.Dispatcher.Invoke(() =>
                {
                    // ⭐ 停止流式输出定时器并强制最终刷新
                    FinalizeStreamingBuffer();
                    
                    // ⭐⭐ 关键修复：使用 API 返回的完整响应确保数据完整
                    // 比较缓冲区内容和 API 完整响应，使用更长的那个
                    if (!string.IsNullOrEmpty(fullResponse) && fullResponse.Length > assistantMessage.Content.Length)
                    {
                        System.Diagnostics.Debug.WriteLine($"⚠️ [ViewModel] 检测到内容不完整: 缓冲区={assistantMessage.Content.Length}字符, API完整响应={fullResponse.Length}字符");
                        assistantMessage.Content = fullResponse;
                    }
                    
                    assistantMessage.IsStreaming = false;
                    
                    System.Diagnostics.Debug.WriteLine($"✅ [ViewModel完成] 最终消息长度: {assistantMessage.Content.Length} 字符");
                    System.Diagnostics.Debug.WriteLine($"📊 [ViewModel完成] 前100字符: {assistantMessage.Content.Substring(0, Math.Min(100, assistantMessage.Content.Length))}");
                    System.Diagnostics.Debug.WriteLine($"📊 [ViewModel完成] 后100字符: {(assistantMessage.Content.Length > 100 ? assistantMessage.Content.Substring(assistantMessage.Content.Length - 100) : "内容不足100字")}");
                    
                    // 🔔 触发流式输出完成事件，通知MainWindow同步消息到WebView
                    try
                    {
                        StreamingCompleted?.Invoke(this, assistantMessage);
                        System.Diagnostics.Debug.WriteLine($"🔔 [ViewModel] 已触发 StreamingCompleted 事件");
                    }
                    catch (Exception evtEx)
                    {
                        System.Diagnostics.Debug.WriteLine($"⚠️ [ViewModel] StreamingCompleted 事件处理失败: {evtEx.Message}");
                    }
                    
                    // ⭐ 如果启用了联网搜索，添加AI回复完成步骤
                    if (EnableWebSearch && !string.IsNullOrEmpty(assistantMessage.Content))
                    {
                        var responseStep = new Models.ToolStep
                        {
                            StepType = Models.ToolStepType.LLMResponse,
                            Title = "✅ AI 回复完成",
                            Detail = $"已生成 {assistantMessage.Content.Length} 字符的回复",
                            Timestamp = DateTime.Now
                        };
                        ToolSteps.Add(responseStep);
                    }
                    
                    // ✨ 如果API返回了图片等附件，添加到消息中
                    if (receivedAttachments != null && receivedAttachments.Count > 0)
                    {
                        if (assistantMessage.Attachments == null)
                        {
                            assistantMessage.Attachments = new List<MessageAttachment>();
                        }
                        assistantMessage.Attachments.AddRange(receivedAttachments);
                    }
                    
                    // ✨ 累加真实的 token 使用数据到对话中
                    int promptTokens = 0;
                    int completionTokens = 0;
                    
                    if (tokenUsage != null && (tokenUsage.PromptTokens > 0 || tokenUsage.CompletionTokens > 0))
                    {
                        // 使用 API 返回的真实数据
                        promptTokens = tokenUsage.PromptTokens;
                        completionTokens = tokenUsage.CompletionTokens;
                        System.Diagnostics.Debug.WriteLine($"✅ 使用真实Token数据: 输入={promptTokens}t, 输出={completionTokens}t");
                    }
                    else
                    {
                        // 🔧 备用方案：API 没有返回 token 数据时使用估算
                        // 估算用户输入的 tokens
                        promptTokens = TokenEstimatorService.EstimateChatPromptTokens(
                            CurrentConversation.Messages.Take(CurrentConversation.Messages.Count - 1).ToList(),
                            CurrentApiConfig?.Model ?? "gpt-4o");
                        
                        // 估算 AI 回复的 tokens
                        completionTokens = TokenEstimatorService.EstimateTextTokens(
                            assistantMessage.Content,
                            CurrentApiConfig?.Model ?? "gpt-4o");
                        
                        System.Diagnostics.Debug.WriteLine($"⚠️ API未返回Token，使用估算: 输入={promptTokens}t, 输出={completionTokens}t");
                    }
                    
                    // 累加到对话的总 token 数
                    CurrentConversation.TotalPromptTokens += promptTokens;
                    CurrentConversation.TotalCompletionTokens += completionTokens;
                    
                    // 同时保存到消息对象（用于单条消息的 token 参考）
                    assistantMessage.ActualTokenCount = completionTokens;
                    
                    // 🌟 计算本次对话的费用并累加到全局
                    var allModels = ModelLibrary.GetAllModels();
                    var modelInfo = allModels.FirstOrDefault(m => m.Name == CurrentApiConfig.Model);
                    if (modelInfo != null)
                    {
                        decimal thisTurnCost = 
                            (promptTokens / 1000000m) * modelInfo.InputPrice +
                            (completionTokens / 1000000m) * modelInfo.OutputPrice;
                        
                        System.Diagnostics.Debug.WriteLine($"💰 本次对话费用: {FormatCost(thisTurnCost)}");
                    }
                    
                    // 重新计算对话费用（使用累计的真实 token 数据）
                    CalculateCurrentConversationCost();
                    
                    // 🔥 更新当前分组总费用
                    CalculateCurrentGroupTotalCost();
                });

                // 更新对话标题（使用第一条用户消息）
                if (CurrentConversation.Title == "新对话" && CurrentConversation.Messages.Count > 0)
                {
                    var firstUserMsg = CurrentConversation.Messages.FirstOrDefault(m => m.Role == MessageRole.User);
                    if (firstUserMsg != null)
                    {
                        // ⭐ 如果是纯图片消息（内容为[图片]或[N张图片]），使用图片标题
                        if (firstUserMsg.Content.StartsWith("[") && firstUserMsg.Content.EndsWith("图片]"))
                        {
                            CurrentConversation.Title = $"📷 图片对话";
                        }
                        else if (!string.IsNullOrWhiteSpace(firstUserMsg.Content))
                        {
                            CurrentConversation.Title = firstUserMsg.Content.Length > 30 
                                ? firstUserMsg.Content.Substring(0, 30) + "..." 
                                : firstUserMsg.Content;
                        }
                        else
                        {
                            CurrentConversation.Title = "新对话";
                        }
                    }
                }

                CurrentConversation.UpdatedAt = DateTime.Now;
                SaveData();

                // ⭐ 触发后台摘要更新（不阻塞前台）
                try
                {
                    _memoryService?.OnMessageReceived(CurrentConversation, userMessage, assistantMessage);
                }
                catch (Exception memEx)
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ 触发摘要更新失败: {memEx.Message}");
                }
            }
            catch (OperationCanceledException)
            {
                // ⭐ 用户主动停止生成
                Application.Current.Dispatcher.Invoke(() =>
                {
                    // ⭐ 停止流式输出定时器并最终刷新
                    FinalizeStreamingBuffer();
                    
                    assistantMessage.IsStreaming = false;
                    
                    // 🔔 触发暂停事件，通知 MainWindow 添加暂停标记
                    try
                    {
                        StreamingPaused?.Invoke(this, assistantMessage);
                        System.Diagnostics.Debug.WriteLine($"🔔 [ViewModel] 已触发 StreamingPaused 事件");
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"❌ 触发暂停事件失败: {ex.Message}");
                    }
                    
                    // ⭐ 保留消息（无论是否有内容，都显示暂停标记）
                    // 如果没有内容，只显示暂停标记；如果有内容，显示内容+暂停标记
                    
                    // ⭐ 更新对话标题（如果是新对话）
                    if (CurrentConversation.Title == "新对话" && CurrentConversation.Messages.Count > 0)
                    {
                        var firstUserMsg = CurrentConversation.Messages.FirstOrDefault(m => m.Role == MessageRole.User);
                        if (firstUserMsg != null && !string.IsNullOrWhiteSpace(firstUserMsg.Content))
                        {
                            CurrentConversation.Title = firstUserMsg.Content.Length > 30 
                                ? firstUserMsg.Content.Substring(0, 30) + "..." 
                                : firstUserMsg.Content;
                        }
                    }
                    
                    // 保存消息（包括空消息，因为前端会显示暂停标记）
                    CurrentConversation.UpdatedAt = DateTime.Now;
                    SaveData();
                    
                    System.Diagnostics.Debug.WriteLine($"✓ 停止生成：已保留消息并添加暂停标记（内容长度: {assistantMessage.Content?.Length ?? 0} 字符）");
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"发送消息失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                CurrentConversation.Messages.Remove(assistantMessage);
                Messages.Remove(assistantMessage);
            }
            finally
            {
                IsSending = false;
            }
        }
        
        /// <summary>
        /// 停止生成AI回复
        /// </summary>
        private void StopGeneration()
        {
            try
            {
                _cancellationTokenSource?.Cancel();
                System.Diagnostics.Debug.WriteLine("✓ 已发送停止生成请求");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"✗ 停止生成失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 创建新对话
        /// </summary>
        private void CreateNewConversation()
        {
            if (SelectedGroup == null)
                return;

            // ⭐ 计算新对话的 SortOrder（比当前分组最小值更小，确保排在最前）
            var groupConversations = _appData.Conversations
                .Where(c => c.GroupId == SelectedGroup.Id)
                .ToList();
            
            int minSortOrder = groupConversations.Any() 
                ? groupConversations.Min(c => c.SortOrder) 
                : 0;
            
            var conversation = new Conversation
            {
                GroupId = SelectedGroup.Id,
                ApiConfigId = CurrentApiConfig?.Id,
                SortOrder = minSortOrder - 1  // 新对话排在最前面
            };

            _appData.Conversations.Add(conversation);
            Conversations.Insert(0, conversation);
            
            CurrentConversation = conversation;
            
            SaveData();
            
            System.Diagnostics.Debug.WriteLine($"✨ 创建新对话: {conversation.Title}, SortOrder: {conversation.SortOrder}");
        }

        /// <summary>
        /// 删除对话
        /// </summary>
        private void DeleteConversation(object parameter)
        {
            if (parameter is Conversation conversation)
            {
                var result = MessageBox.Show($"确定要删除对话 '{conversation.Title}' 吗？", 
                    "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Question);
                
                if (result == MessageBoxResult.Yes)
                {
                    _appData.Conversations.Remove(conversation);
                    Conversations.Remove(conversation);
                    if (CurrentConversation == conversation)
                    {
                        CurrentConversation = null;
                    }
                    SaveData();
                }
            }
        }

        /// <summary>
        /// 创建新分组
        /// </summary>
        private void CreateNewGroup()
        {
            var dialog = new InputDialog("新建分组", "请输入分组名称：");
            if (dialog.ShowDialog() == true)
            {
                var group = new ConversationGroup
                {
                    Name = dialog.InputText
                };

                _appData.Groups.Add(group);
                Groups.Add(group);
                SelectedGroup = group;
                SaveData();
            }
        }

        /// <summary>
        /// 删除分组
        /// </summary>
        private void DeleteGroup(object parameter)
        {
            if (parameter is ConversationGroup group && Groups.Count > 1)
            {
                var result = MessageBox.Show($"确定要删除分组 '{group.Name}' 及其所有对话吗？", 
                    "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                
                if (result == MessageBoxResult.Yes)
                {
                    // 删除该分组下的所有对话
                    var conversationsToRemove = _appData.Conversations
                        .Where(c => c.GroupId == group.Id)
                        .ToList();

                    foreach (var conv in conversationsToRemove)
                    {
                        _appData.Conversations.Remove(conv);
                    }

                    _appData.Groups.Remove(group);
                    Groups.Remove(group);
                    SelectedGroup = Groups.FirstOrDefault();
                    SaveData();
                }
            }
        }

        /// <summary>
        /// 上传图片（支持多选）
        /// </summary>
        private void UploadImage()
        {
            var dialog = new OpenFileDialog
            {
                Filter = "图片文件|*.jpg;*.jpeg;*.png;*.gif;*.bmp",
                Title = "选择图片（支持多选）",
                Multiselect = true  // ✨ 启用多选
            };

            if (dialog.ShowDialog() == true)
            {
                int successCount = 0;
                int failCount = 0;

                foreach (var filePath in dialog.FileNames)
                {
                    try
                    {
                        // 复制文件到应用目录
                        var fileName = Path.GetFileName(filePath);
                        var destPath = Path.Combine(_dataService.GetAttachmentFolder(), 
                            $"{Guid.NewGuid()}_{fileName}");
                        File.Copy(filePath, destPath);

                        // 添加到临时附件列表
                        var attachment = new MessageAttachment
                        {
                            FileName = fileName,
                            FilePath = destPath,
                            Type = ContentType.Image,
                            FileSize = new FileInfo(filePath).Length
                        };
                        _pendingAttachments.Add(attachment);

                        // 添加到预览列表
                        PreviewImages.Add(destPath);
                        successCount++;
                    }
                    catch (Exception ex)
                    {
                        failCount++;
                        System.Diagnostics.Debug.WriteLine($"上传图片失败: {ex.Message}");
                    }
                }

                // 显示结果提示
                if (successCount > 0 && failCount == 0)
                {
                    // 全部成功，不显示提示（预览区已显示）
                }
                else if (failCount > 0)
                {
                    MessageBox.Show($"已添加 {successCount} 张图片，{failCount} 张失败", 
                        "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                
                // ⭐ 通知发送按钮重新评估状态
                if (successCount > 0)
                {
                    ((RelayCommand)SendMessageCommand)?.RaiseCanExecuteChanged();
                }
            }
        }

        /// <summary>
        /// 添加附件（供外部调用，如拖放和粘贴）
        /// </summary>
        public void AddAttachment(string filePath)
        {
            if (string.IsNullOrEmpty(filePath))
            {
                System.Diagnostics.Debug.WriteLine($"❌ AddAttachment失败：文件路径为空");
                return;
            }
            
            if (!File.Exists(filePath))
            {
                System.Diagnostics.Debug.WriteLine($"❌ AddAttachment失败：文件不存在 - {filePath}");
                return;
            }

            try
            {
                System.Diagnostics.Debug.WriteLine($"📎 AddAttachment开始：{filePath}");
                
                // 检查是否是临时文件，如果是则直接使用，否则复制到应用目录
                var destPath = filePath;
                var fileName = Path.GetFileName(filePath);
                
                // 如果不在应用目录，则复制
                var attachmentFolder = _dataService.GetAttachmentFolder();
                if (!filePath.StartsWith(attachmentFolder) && !filePath.StartsWith(Path.GetTempPath()))
                {
                    destPath = Path.Combine(attachmentFolder, $"{Guid.NewGuid()}_{fileName}");
                    File.Copy(filePath, destPath);
                    System.Diagnostics.Debug.WriteLine($"   📋 文件已复制到：{destPath}");
                }

                // 添加到临时附件列表
                var attachment = new MessageAttachment
                {
                    FileName = fileName,
                    FilePath = destPath,
                    Type = ContentType.Image,
                    FileSize = new FileInfo(destPath).Length
                };
                _pendingAttachments.Add(attachment);
                
                System.Diagnostics.Debug.WriteLine($"✅ 附件已添加：{fileName}, 大小: {attachment.FileSize} bytes");
                System.Diagnostics.Debug.WriteLine($"   📊 当前待发送附件数: {_pendingAttachments.Count}");

                // 添加到预览列表
                PreviewImages.Add(destPath);
                
                // ⭐ 通知发送按钮重新评估状态
                ((RelayCommand)SendMessageCommand)?.RaiseCanExecuteChanged();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"添加附件失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 移除预览图片
        /// </summary>
        private void RemoveImage(string imagePath)
        {
            if (string.IsNullOrEmpty(imagePath))
                return;

            // 从预览列表移除
            if (PreviewImages != null && PreviewImages.Contains(imagePath))
            {
                PreviewImages.Remove(imagePath);
            }

            // 从附件列表移除
            if (_pendingAttachments != null)
            {
                var attachment = _pendingAttachments.FirstOrDefault(a => a.FilePath == imagePath);
                if (attachment != null)
                {
                    _pendingAttachments.Remove(attachment);
                    
                    // ⭐ 通知发送按钮重新评估状态
                    ((RelayCommand)SendMessageCommand)?.RaiseCanExecuteChanged();
                }
            }
        }

        /// <summary>
        /// 打开设置
        /// </summary>
        private void OpenSettings()
        {
            bool? result = null;
            
            // ⭐⭐⭐ 使用主窗口的预加载设置窗口（提升打开速度）
            if (Application.Current.MainWindow is MainWindow mainWindow)
            {
                result = mainWindow.ShowPreloadedSettings();
            }
            else
            {
                // 降级方案：如果获取主窗口失败，使用传统方式创建
                var settingsWindow = new SettingsWindow(_appData);
                settingsWindow.Owner = Application.Current.MainWindow;
                result = settingsWindow.ShowDialog();
            }
            
            // ⭐ 无论如何都保存数据和刷新API配置
            SaveData();
            RefreshApiConfigs();
            // 重新加载当前API配置
            CurrentApiConfig = _appData.ApiConfigs.FirstOrDefault(c => c.IsDefault) 
                ?? _appData.ApiConfigs.FirstOrDefault();
            
            // ⭐ 只有在 DialogResult == true 时才刷新对话列表（表示进行了导入等需要刷新的操作）
            if (result == true)
            {
                // 刷新对话列表（导入聊天记录后需要刷新界面）
                LoadConversations();
                
                // 重新计算当前分组总费用
                CalculateCurrentGroupTotalCost();
            }
        }

        /// <summary>
        /// 保存数据（使用全局保存调度器，延迟合并保存）
        /// </summary>
        public void SaveData()
        {
            try
            {
                // ⭐ 使用全局保存调度器，自动延迟合并保存
                // 不再直接调用 _dataService.SaveData()
                App.RequestSave();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 请求保存失败: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 立即保存数据（用于关键操作）
        /// </summary>
        public void SaveDataImmediately()
        {
            try
            {
                App.SaveImmediately();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"保存数据失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 初始化汇率服务
        /// </summary>
        private async void InitializeExchangeRate()
        {
            try
            {
                // 异步获取最新汇率
                await ExchangeRateService.GetUSDToCNYRate();
                
                // 刷新显示
                OnPropertyChanged(nameof(CurrentGroupCostDisplayCNY));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 初始化汇率失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 初始化对话记忆/摘要服务
        /// </summary>
        private void InitializeMemoryService()
        {
            try
            {
                // 使用默认的 API 配置来配置摘要器
                // 摘要器使用 gpt-5-nano 模型，该模型应该配置在 API 配置列表中
                var defaultConfig = _appData?.ApiConfigs?.FirstOrDefault(c => c.IsDefault)
                    ?? _appData?.ApiConfigs?.FirstOrDefault();

                if (defaultConfig != null && !string.IsNullOrWhiteSpace(defaultConfig.ApiKey))
                {
                    // ⭐ 使用 gpt-4o-mini 作为摘要模型（低成本、快速、大多数 API 提供商都支持）
                    _memoryService.ConfigureSummarizer(
                        defaultConfig.ApiKey,
                        defaultConfig.BaseUrl,
                        "gpt-4o-mini"
                    );

                    // 订阅摘要更新事件
                    _memoryService.SummaryUpdated += OnSummaryUpdated;

                    System.Diagnostics.Debug.WriteLine("✅ 对话记忆服务已初始化");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine("⚠️ 无法初始化对话记忆服务：没有可用的 API 配置");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 初始化对话记忆服务失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 摘要更新完成的事件处理
        /// </summary>
        private void OnSummaryUpdated(object sender, SummaryUpdatedEventArgs e)
        {
            try
            {
                // 找到对应的对话并更新
                var conversation = _appData?.Conversations?.FirstOrDefault(c => c.Id == e.ConversationId);
                if (conversation != null)
                {
                    conversation.GlobalSummary = e.NewSummary;
                    conversation.GlobalSummaryUpToIndex = e.UpToIndex;
                    conversation.SummaryUpdatedAt = DateTime.Now;

                    // 保存数据
                    SaveData();

                    System.Diagnostics.Debug.WriteLine($"✅ 对话摘要已更新并保存: {conversation.Title}");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 摘要更新事件处理失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 计算当前分组所有对话的总费用（公开方法）
        /// </summary>
        private void CalculateCurrentGroupTotalCost()
        {
            CalculateCurrentGroupTotalCostInternal(isInitialLoad: false);
        }
        
        /// <summary>
        /// 计算当前分组所有对话的总费用（内部方法）
        /// </summary>
        /// <param name="isInitialLoad">是否是初始加载（首次计算）</param>
        private void CalculateCurrentGroupTotalCostInternal(bool isInitialLoad)
        {
            if (SelectedGroup == null)
            {
                CurrentGroupTotalCostUSD = 0m;
                return;
            }

            decimal totalCost = 0m;
            
            // 只在非初始加载时输出详细日志（避免启动时日志过多）
            bool verboseLog = !isInitialLoad;

            if (verboseLog)
            {
                System.Diagnostics.Debug.WriteLine($"🔍 开始计算分组 '{SelectedGroup.Name}' 的总费用，共 {Conversations.Count} 个对话");
            }

            // 遍历当前分组的所有对话
            foreach (var conversation in Conversations)
            {
                // 获取该对话使用的模型
                var apiConfig = _appData.ApiConfigs.FirstOrDefault(c => c.Id == conversation.ApiConfigId);
                if (apiConfig == null)
                {
                    if (verboseLog)
                    {
                        System.Diagnostics.Debug.WriteLine($"  ⚠️ 对话 '{conversation.Title}' 没有找到对应的API配置");
                    }
                    continue;
                }

                var modelInfo = ModelLibrary.GetModelInfo(apiConfig.Model);
                if (modelInfo == null)
                {
                    if (verboseLog)
                    {
                        System.Diagnostics.Debug.WriteLine($"  ⚠️ 模型 '{apiConfig.Model}' 没有价格信息");
                    }
                    continue;
                }

                // 计算该对话的费用
                decimal conversationCost = 
                    (conversation.TotalPromptTokens / 1000000m) * modelInfo.InputPrice +
                    (conversation.TotalCompletionTokens / 1000000m) * modelInfo.OutputPrice;

                if (verboseLog)
                {
                    System.Diagnostics.Debug.WriteLine($"  📊 对话 '{conversation.Title}': 输入{conversation.TotalPromptTokens}t, 输出{conversation.TotalCompletionTokens}t, 费用${conversationCost:F8}");
                }
                
                totalCost += conversationCost;
            }

            CurrentGroupTotalCostUSD = totalCost;
            
            // ⭐ 缓存到 AppData（避免重复计算）
            _appData.CurrentGroupTotalCostUSD = totalCost;
            
            if (isInitialLoad)
            {
                System.Diagnostics.Debug.WriteLine($"💴 [初始化] 分组 '{SelectedGroup.Name}' 总费用: ${totalCost:F8}");
            }
            else
            {
                System.Diagnostics.Debug.WriteLine($"💴 当前分组总费用: ${totalCost:F8} (约 {ExchangeRateService.FormatAsCNYSync(totalCost)})");
            }
        }
        
        /// <summary>
        /// 增量更新对话费用（避免全量重算）
        /// </summary>
        /// <param name="conversation">变化的对话</param>
        /// <param name="deltaCostUSD">费用变化量（可正可负）</param>
        public void UpdateConversationCostIncremental(Conversation conversation, decimal deltaCostUSD)
        {
            if (conversation == null) return;
            
            // 更新分组总费用
            CurrentGroupTotalCostUSD += deltaCostUSD;
            _appData.CurrentGroupTotalCostUSD = CurrentGroupTotalCostUSD;
            
            System.Diagnostics.Debug.WriteLine($"📊 [增量更新] 对话 '{conversation.Title}' 费用变化: ${deltaCostUSD:+0.00000000;-0.00000000}, 分组总费用: ${CurrentGroupTotalCostUSD:F8}");
        }

        /// <summary>
        /// 刷新对话列表和分组列表（用于导入/清理后的实时更新）
        /// </summary>
        public void RefreshConversations()
        {
            // ⭐ 1. 先刷新分组列表
            Groups.Clear();
            foreach (var group in _appData.Groups)
            {
                Groups.Add(group);
            }
            
            // ⭐ 确保默认分组存在（不可删除）
            var defaultGroup = Groups.FirstOrDefault(g => g.Name == "默认分组");
            if (defaultGroup == null)
            {
                defaultGroup = new ConversationGroup { Name = "默认分组", SortOrder = -1 };
                Groups.Insert(0, defaultGroup);
                _appData.Groups.Insert(0, defaultGroup);
                System.Diagnostics.Debug.WriteLine("✅ 已恢复默认分组");
            }
            else
            {
                // 确保默认分组在第一位
                int currentIndex = Groups.IndexOf(defaultGroup);
                if (currentIndex > 0)
                {
                    Groups.Move(currentIndex, 0);
                    _appData.Groups.Remove(defaultGroup);
                    _appData.Groups.Insert(0, defaultGroup);
                }
                defaultGroup.SortOrder = -1;
            }
            
            // ⭐ 2. 如果当前选中的分组不存在了，选择第一个分组
            if (SelectedGroup == null || !Groups.Any(g => g.Id == SelectedGroup.Id))
            {
                SelectedGroup = Groups.FirstOrDefault();
            }
            
            // ⭐ 3. 刷新对话列表
            if (SelectedGroup == null) return;

            // ⭐ 使用统一的排序逻辑（尊重自定义拖拽排序）
            var groupConversations = _appData.Conversations
                .Where(c => c.GroupId == SelectedGroup.Id)
                .ToList();
            
            bool hasCustomSort = groupConversations.Any(c => c.SortOrder > 0);
            var conversations = hasCustomSort
                ? groupConversations.OrderBy(c => c.SortOrder).ToList()
                : groupConversations.OrderByDescending(c => c.UpdatedAt).ToList();

            Conversations.Clear();
            foreach (var conv in conversations)
            {
                Conversations.Add(conv);
            }
        }

        /// <summary>
        /// 只刷新当前分组的对话列表（不刷新分组列表，避免分组切换）
        /// 用于对话重命名、排序等场景
        /// </summary>
        public void RefreshCurrentGroupConversations()
        {
            if (SelectedGroup == null) return;

            // ⭐ 使用统一的排序逻辑（尊重自定义拖拽排序）
            var groupConversations = _appData.Conversations
                .Where(c => c.GroupId == SelectedGroup.Id)
                .ToList();
            
            bool hasCustomSort = groupConversations.Any(c => c.SortOrder > 0);
            var conversations = hasCustomSort
                ? groupConversations.OrderBy(c => c.SortOrder).ToList()
                : groupConversations.OrderByDescending(c => c.UpdatedAt).ToList();

            // 保存当前选中的对话
            var currentConvId = CurrentConversation?.Id;

            // 清空并重新加载对话列表
            Conversations.Clear();
            foreach (var conv in conversations)
            {
                Conversations.Add(conv);
            }

            // 恢复当前选中的对话（如果还存在）
            if (currentConvId != null)
            {
                CurrentConversation = Conversations.FirstOrDefault(c => c.Id == currentConvId);
            }
        }

        /// <summary>
        /// 删除对话（供UI调用）
        /// </summary>
        public void DeleteConversation(Conversation conversation)
        {
            if (conversation == null) return;

            var result = MessageBox.Show(
                $"确定要删除对话 '{conversation.Title}' 吗？",
                "确认删除",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                // 检查是否有图片附件
                bool hasImages = false;
                var imagePaths = new List<string>();
                foreach (var message in conversation.Messages)
                {
                    if (message.Attachments != null)
                    {
                        var images = message.Attachments.Where(a => a.Type == ContentType.Image).ToList();
                        if (images.Count > 0)
                        {
                            hasImages = true;
                            imagePaths.AddRange(images.Select(a => a.FilePath));
                        }
                    }
                }
                
                // 如果有图片，询问是否删除
                if (hasImages)
                {
                    var imageResult = MessageBox.Show(
                        $"此对话包含 {imagePaths.Count} 张图片。\n\n是否同时删除这些图片？\n\n" +
                        "• 点击【是】：删除对话和图片\n" +
                        "• 点击【否】：只删除对话，保留图片",
                        "删除图片确认",
                        MessageBoxButton.YesNoCancel,
                        MessageBoxImage.Question);
                    
                    if (imageResult == MessageBoxResult.Cancel)
                    {
                        return; // 取消删除
                    }
                    
                    if (imageResult == MessageBoxResult.Yes)
                    {
                        // 删除图片文件
                        foreach (var imagePath in imagePaths.Distinct())
                        {
                            try
                            {
                                if (System.IO.File.Exists(imagePath))
                                {
                                    System.IO.File.Delete(imagePath);
                                }
                            }
                            catch
                            {
                                // 忽略删除失败的图片
                            }
                        }
                    }
                }
                
                _appData.Conversations.Remove(conversation);
                Conversations.Remove(conversation);
                
                // 🔥 重要：删除对话后重新计算总费用
                CalculateCurrentGroupTotalCost();
                
                SaveData();
            }
        }

        /// <summary>
        /// 删除对话（不弹窗确认，用于批量删除）
        /// </summary>
        public void DeleteConversationWithoutConfirm(Conversation conversation)
        {
            if (conversation == null) return;
            
            _appData.Conversations.Remove(conversation);
            Conversations.Remove(conversation);
        }

        /// <summary>
        /// 刷新API配置列表（用于导入后的实时更新）
        /// </summary>
        public void RefreshApiConfigs()
        {
            ApiConfigs.Clear();
            if (_appData?.ApiConfigs == null)
            {
                return;
            }

            // ⭐ 按SortOrder排序后加载
            var sortedConfigs = _appData.ApiConfigs.OrderBy(c => c.SortOrder).ToList();
            foreach (var config in sortedConfigs)
            {
                ApiConfigs.Add(config);
            }
            
            System.Diagnostics.Debug.WriteLine($"✅ 刷新API配置列表（按SortOrder排序），共 {ApiConfigs.Count} 个配置");
            
            // 如果当前选中的API配置不存在了，选择第一个或默认配置
            if (CurrentApiConfig == null || !ApiConfigs.Any(c => c.Id == CurrentApiConfig.Id))
            {
                CurrentApiConfig = ApiConfigs.FirstOrDefault(c => c.IsDefault) ?? ApiConfigs.FirstOrDefault();
            }
        }

        /// <summary>
        /// 更新当前模型价格显示
        /// </summary>
        private void UpdateCurrentModelPrice()
        {
            if (CurrentApiConfig == null || string.IsNullOrEmpty(CurrentApiConfig.Model))
            {
                CurrentModelPriceDisplay = "";
                CurrentModelPriceVisibility = System.Windows.Visibility.Collapsed;
                return;
            }

            // 查找模型信息
            var allModels = ModelLibrary.GetAllModels();
            var modelInfo = allModels.FirstOrDefault(m => m.Name == CurrentApiConfig.Model);

            if (modelInfo != null)
            {
                // 💎 精致简洁的价格显示（一体化小提示）
                CurrentModelPriceDisplay = $"💰 ${modelInfo.InputPrice:F2} / ${modelInfo.OutputPrice:F2} 每百万tokens";
                CurrentModelPriceVisibility = System.Windows.Visibility.Visible;
            }
            else
            {
                CurrentModelPriceDisplay = "";
                CurrentModelPriceVisibility = System.Windows.Visibility.Collapsed;
            }
        }

        /// <summary>
        /// 准备发送给 API 的消息列表
        /// 限制历史消息数量，移除历史消息中的图片附件以节省 token
        /// ⭐ 支持对话记忆摘要系统：如果启用，会使用历史摘要 + 尾部原文消息
        /// </summary>
        private List<Message> PrepareMessagesForApi(List<Message> allMessages)
        {
            // 创建副本，避免修改原始数据
            var messagesToSend = new List<Message>();
            
            // 🔥 生成全局用户配置系统提示词（因为是必填项）
            string userProfileSystemPrompt = null;
            if (_appData?.UserProfile != null)
            {
                // 临时启用以生成系统提示词
                bool wasEnabled = _appData.UserProfile.IsEnabled;
                _appData.UserProfile.IsEnabled = true;
                userProfileSystemPrompt = _appData.UserProfile.GenerateSystemPrompt();
                _appData.UserProfile.IsEnabled = wasEnabled;
            }

            // ⭐ 尝试使用对话记忆摘要系统
            if (CurrentConversation != null && 
                CurrentConversation.EnableSummary && 
                _memoryService != null && 
                _memoryService.IsSummarizerConfigured)
            {
                try
                {
                    // 获取最新的用户消息（可能有附件）
                    var latestUserMsg = allMessages.LastOrDefault(m => m.Role == MessageRole.User);

                    // 使用摘要系统构建消息
                    var summaryMessages = _memoryService.PrepareMessagesWithSummary(
                        CurrentConversation,
                        userProfileSystemPrompt,
                        latestUserMsg);

                    if (summaryMessages != null && summaryMessages.Count > 0)
                    {
                        System.Diagnostics.Debug.WriteLine($"✅ 使用对话摘要系统构建消息，共 {summaryMessages.Count} 条");
                        return summaryMessages;
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ 摘要系统构建失败，使用传统方式: {ex.Message}");
                }
            }

            // 📝 传统方式：只保留最近 20 条消息（10轮对话）
            const int MAX_MESSAGES = 20;
            var recentMessages = allMessages.Count > MAX_MESSAGES 
                ? allMessages.Skip(allMessages.Count - MAX_MESSAGES).ToList() 
                : allMessages.ToList();
            
            // 添加用户配置系统提示词
            if (!string.IsNullOrWhiteSpace(userProfileSystemPrompt))
            {
                messagesToSend.Add(new Message
                {
                    Role = MessageRole.System,
                    Content = userProfileSystemPrompt,
                    Timestamp = DateTime.Now
                });
                System.Diagnostics.Debug.WriteLine($"✅ 已添加全局用户配置到消息中");
            }

            // ⭐ 如果对话有历史摘要（但摘要服务不可用），仍然使用摘要
            if (CurrentConversation != null && !string.IsNullOrWhiteSpace(CurrentConversation.GlobalSummary))
            {
                var summaryPrompt = _memoryService?.GetSummaryPrompt(CurrentConversation);
                if (!string.IsNullOrWhiteSpace(summaryPrompt))
                {
                    messagesToSend.Add(new Message
                    {
                        Role = MessageRole.System,
                        Content = summaryPrompt,
                        Timestamp = DateTime.Now
                    });
                    System.Diagnostics.Debug.WriteLine($"✅ 已添加历史摘要到消息中");
                }
            }
            
            for (int i = 0; i < recentMessages.Count; i++)
            {
                var msg = recentMessages[i];
                
                // ⚠️ 跳过空消息内容（Claude API 要求所有消息必须有非空内容）
                if (string.IsNullOrWhiteSpace(msg.Content))
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ 跳过空消息: Role={msg.Role}, Index={i}");
                    continue;
                }
                
                var messageCopy = new Message
                {
                    Role = msg.Role,
                    Content = msg.Content,
                    Timestamp = msg.Timestamp
                };

                // 只在最新的用户消息中保留图片附件
                // 历史消息中的图片不再重复发送（已经在之前的对话中发送过了）
                if (msg.Role == MessageRole.User && i == recentMessages.Count - 1 && msg.Attachments != null)
                {
                    messageCopy.Attachments = msg.Attachments;
                    System.Diagnostics.Debug.WriteLine($"   ✅ 保留最新用户消息的附件: {msg.Attachments.Count} 个");
                }
                else
                {
                    messageCopy.Attachments = new List<MessageAttachment>(); // 空附件列表
                    if (msg.Attachments != null && msg.Attachments.Count > 0)
                    {
                        System.Diagnostics.Debug.WriteLine($"   ⚠️ 移除历史消息的附件: {msg.Attachments.Count} 个 (Role={msg.Role}, Index={i})");
                    }
                }

                messagesToSend.Add(messageCopy);
            }
            
            // ⚠️ 调试：统计最终发送的消息
            System.Diagnostics.Debug.WriteLine($"📤 PrepareMessagesForApi完成（传统方式）：");
            System.Diagnostics.Debug.WriteLine($"   输入消息数: {allMessages.Count}");
            System.Diagnostics.Debug.WriteLine($"   输出消息数: {messagesToSend.Count}");
            var messagesWithAttachments = messagesToSend.Count(m => m.Attachments != null && m.Attachments.Count > 0);
            System.Diagnostics.Debug.WriteLine($"   包含附件的消息数: {messagesWithAttachments}");

            return messagesToSend;
        }

        /// <summary>
        /// 计算当前对话的总费用（优先使用累计的真实 token 数据）
        /// </summary>
        private void CalculateCurrentConversationCost()
        {
            if (CurrentConversation == null)
            {
                CurrentConversationCost = 0;
                CurrentConversationCostDisplay = "";
                CurrentConversationCostVisibility = System.Windows.Visibility.Collapsed;
                return;
            }
            
            if (CurrentApiConfig == null || string.IsNullOrEmpty(CurrentApiConfig.Model))
            {
                CurrentConversationCost = 0;
                CurrentConversationCostDisplay = "";
                CurrentConversationCostVisibility = System.Windows.Visibility.Collapsed;
                return;
            }

            // 查找模型信息
            var allModels = ModelLibrary.GetAllModels();
            var modelInfo = allModels.FirstOrDefault(m => m.Name == CurrentApiConfig.Model);

            if (modelInfo == null)
            {
                CurrentConversationCostVisibility = System.Windows.Visibility.Collapsed;
                return;
            }

            decimal totalCost = 0;

            // ✨ 优先使用对话累计的真实 token 数据
            if (CurrentConversation.TotalPromptTokens > 0 || CurrentConversation.TotalCompletionTokens > 0)
            {
                // 使用 API 返回的真实累计 token 数据
                decimal promptTokensInMillions = CurrentConversation.TotalPromptTokens / 1000000m;
                decimal completionTokensInMillions = CurrentConversation.TotalCompletionTokens / 1000000m;
                
                totalCost = (promptTokensInMillions * modelInfo.InputPrice) + 
                           (completionTokensInMillions * modelInfo.OutputPrice);
            }
            else
            {
                // 如果没有真实数据，使用估算（兼容旧对话）
                foreach (var message in CurrentConversation.Messages)
                {
                    int tokenCount;
                    
                    // 优先使用消息的真实 token 数据
                    if (message.ActualTokenCount.HasValue)
                    {
                        tokenCount = message.ActualTokenCount.Value;
                    }
                    else
                    {
                        // 使用估算
                        tokenCount = EstimateTokenCount(message.Content);
                        
                        // 如果消息包含图片附件，需要加上图片的token
                        if (message.Attachments != null && message.Attachments.Count > 0)
                        {
                            foreach (var attachment in message.Attachments)
                            {
                                if (attachment.Type == ContentType.Image)
                                {
                                    // 使用OpenAI视觉规则估算图片token
                                    // 假设标准图片尺寸为1024x1024，detail为high
                                    tokenCount += TokenEstimatorService.EstimateImageTokens(1024, 1024, "high");
                                }
                            }
                        }
                    }
                    
                    decimal tokensInMillions = tokenCount / 1000000m;

                    if (message.Role == MessageRole.User)
                    {
                        // 用户消息使用输入价格
                        totalCost += tokensInMillions * modelInfo.InputPrice;
                    }
                    else if (message.Role == MessageRole.Assistant)
                    {
                        // AI回复使用输出价格
                        totalCost += tokensInMillions * modelInfo.OutputPrice;
                    }
                }
            }

            CurrentConversationCost = totalCost;
            
            // 统一显示格式：横排展示token和计算过程
            if (CurrentConversation.Messages.Count == 0)
            {
                // 空对话，不显示
                CurrentConversationCostVisibility = System.Windows.Visibility.Collapsed;
                return;
            }
            
            // 🎨 精致卡片显示：输入/输出分开，使用简写
            CurrentConversationCostDisplay = 
                $"📤 {CurrentConversation.TotalPromptTokens:N0}t  ·  " +
                $"📥 {CurrentConversation.TotalCompletionTokens:N0}t  ·  " +
                $"🚀 {FormatCost(totalCost)}";
            
            CurrentConversationCostVisibility = System.Windows.Visibility.Visible;
        }

        /// <summary>
        /// 估算文本的token数量
        /// 使用TokenEstimatorService进行精确估算
        /// </summary>
        private int EstimateTokenCount(string text)
        {
            if (string.IsNullOrEmpty(text))
                return 0;

            // 使用当前模型名称进行精确估算
            string modelName = CurrentApiConfig?.Model ?? "gpt-4o";
            return TokenEstimatorService.EstimateTextTokens(text, modelName);
        }

        /// <summary>
        /// 格式化费用显示（智能选择小数位数，避免科学计数法）
        /// </summary>
        private string FormatCost(decimal cost)
        {
            if (cost >= 1)
            {
                // 大于1美元，显示2位小数
                return $"${cost:F2}";
            }
            else if (cost >= 0.01m)
            {
                // 1分到1美元之间，显示4位小数
                return $"${cost:F4}";
            }
            else if (cost >= 0.000001m)
            {
                // 0.000001 到 0.01 之间，显示8位小数
                return $"${cost:F8}";
            }
            else if (cost > 0)
            {
                // 极小值，显示10位小数
                return $"${cost:F10}";
            }
            else
            {
                // 0费用
                return "$0.00";
            }
        }

        /// <summary>
        /// 更新联网搜索状态（检测当前模型是否支持）
        /// </summary>
        private void UpdateWebSearchStatus()
        {
            if (CurrentApiConfig == null)
            {
                IsWebSearchActuallySupported = false;
                WebSearchStatusMessage = "请先选择模型";
                return;
            }

            var searchConfig = Models.WebSearchConfig.DetectSearchType(
                CurrentApiConfig.Model, 
                CurrentApiConfig.BaseUrl);
            
            IsWebSearchActuallySupported = searchConfig.IsSupported;
            WebSearchStatusMessage = searchConfig.GetStatusMessage();

            System.Diagnostics.Debug.WriteLine($"🔍 联网搜索状态更新: {WebSearchStatusMessage}");
        }

        #region 优雅关闭

        /// <summary>
        /// 优雅关闭 ViewModel，停止所有后台任务
        /// </summary>
        /// <param name="timeout">最大等待时间</param>
        public async System.Threading.Tasks.Task ShutdownAsync(TimeSpan timeout)
        {
            System.Diagnostics.Debug.WriteLine("🛑 [ViewModel] 开始关闭...");

            // 1. 停止流式输出
            _streamingUITimer?.Stop();
            _cancellationTokenSource?.Cancel();

            // 2. 关闭记忆服务（包括后台摘要任务）
            if (_memoryService != null)
            {
                try
                {
                    await _memoryService.ShutdownAsync(timeout);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ [ViewModel] 关闭记忆服务时出错: {ex.Message}");
                }
            }

            // 3. 释放 CancellationTokenSource
            try
            {
                _cancellationTokenSource?.Dispose();
                _cancellationTokenSource = null;
            }
            catch (ObjectDisposedException)
            {
                // 已被释放，忽略
            }

            System.Diagnostics.Debug.WriteLine("✅ [ViewModel] 已关闭");
        }

        #endregion

        #region 流式输出缓冲区方法

        /// <summary>
        /// 初始化流式输出缓冲区
        /// </summary>
        private void InitStreamingBuffer(Message targetMessage)
        {
            lock (_streamingBufferLock)
            {
                _streamingBuffer.Clear();
                _currentStreamingMessage = targetMessage;
            }

            // 在 UI 线程创建和启动定时器
            Application.Current.Dispatcher.Invoke(() =>
            {
                if (_streamingUITimer == null)
                {
                    _streamingUITimer = new DispatcherTimer
                    {
                        Interval = TimeSpan.FromMilliseconds(STREAMING_UI_REFRESH_INTERVAL_MS)
                    };
                    _streamingUITimer.Tick += StreamingUITimer_Tick;
                }
                _streamingUITimer.Start();
                System.Diagnostics.Debug.WriteLine($"🚀 [StreamingBuffer] 定时器已启动，刷新间隔: {STREAMING_UI_REFRESH_INTERVAL_MS}ms");
            });
        }

        /// <summary>
        /// 向流式输出缓冲区追加数据（线程安全）
        /// </summary>
        private void AppendToStreamingBuffer(string chunk)
        {
            if (string.IsNullOrEmpty(chunk)) return;

            lock (_streamingBufferLock)
            {
                _streamingBuffer.Append(chunk);
            }
        }

        /// <summary>
        /// 定时器刷新 UI（Debounce 机制）
        /// </summary>
        private void StreamingUITimer_Tick(object sender, EventArgs e)
        {
            string currentContent;
            Message targetMessage;

            lock (_streamingBufferLock)
            {
                if (_currentStreamingMessage == null) return;
                
                currentContent = _streamingBuffer.ToString();
                targetMessage = _currentStreamingMessage;
            }

            // 仅当内容变化时更新 UI
            if (targetMessage.Content != currentContent)
            {
                targetMessage.Content = currentContent;
            }
        }

        /// <summary>
        /// 结束流式输出，停止定时器并强制最终刷新
        /// </summary>
        private void FinalizeStreamingBuffer()
        {
            // 停止定时器
            _streamingUITimer?.Stop();

            string finalContent;
            Message targetMessage;

            lock (_streamingBufferLock)
            {
                finalContent = _streamingBuffer.ToString();
                targetMessage = _currentStreamingMessage;
                _currentStreamingMessage = null;
            }

            // 强制最终刷新，确保所有数据都已同步
            if (targetMessage != null && targetMessage.Content != finalContent)
            {
                targetMessage.Content = finalContent;
                System.Diagnostics.Debug.WriteLine($"✅ [StreamingBuffer] 最终刷新完成，长度: {finalContent.Length} 字符");
            }

            System.Diagnostics.Debug.WriteLine($"✅ [StreamingBuffer] 缓冲区已清理，定时器已停止");
        }

        #endregion
    }

    /// <summary>
    /// 目录导航项
    /// </summary>
    public class TocItem : ViewModelBase
    {
        /// <summary>
        /// 目录标题
        /// </summary>
        public string Title { get; set; }

        /// <summary>
        /// 时间信息
        /// </summary>
        public string TimeInfo { get; set; }

        /// <summary>
        /// 模型信息
        /// </summary>
        public string ModelInfo { get; set; }

        /// <summary>
        /// 消息ID（用于定位）
        /// </summary>
        public string MessageId { get; set; }

        /// <summary>
        /// 标题级别（Markdown标题等级，用于缩进）
        /// </summary>
        public int Level { get; set; }

        /// <summary>
        /// 消息索引（用于备用定位）
        /// </summary>
        public int MessageIndex { get; set; }

        /// <summary>
        /// 是否是消息的第一个标题（用于折叠分组）
        /// </summary>
        public bool IsGroupHeader { get; set; }

        /// <summary>
        /// 子标题列表（同一消息内的其他标题）
        /// </summary>
        public ObservableCollection<TocItem> Children { get; set; } = new ObservableCollection<TocItem>();

        private bool _isExpanded = true;
        /// <summary>
        /// 是否展开子项
        /// </summary>
        public bool IsExpanded
        {
            get => _isExpanded;
            set => SetProperty(ref _isExpanded, value);
        }

        /// <summary>
        /// 是否有子项
        /// </summary>
        public bool HasChildren => Children != null && Children.Count > 0;
    }
}



