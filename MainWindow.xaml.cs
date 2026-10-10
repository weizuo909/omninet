using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Collections.Specialized;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Threading.Tasks;
using OMNINET.ViewModels;
using OMNINET.Models;
using OMNINET.Views;
using OMNINET.Helpers;
using DrawingImage = System.Drawing.Image;
using DrawingImaging = System.Drawing.Imaging;

namespace OMNINET
{
    /// <summary>
    /// MainWindow.xaml 的交互逻辑
    /// </summary>
    public partial class MainWindow : Window
    {
        private bool _isSidebarCollapsed = false;
        private MainViewModel _viewModel;
        private System.Windows.Forms.NotifyIcon _notifyIcon;
        private HotKeyHelper _hotKeyHelper; // 用户自定义热键
        private HotKeyHelper _altSpaceHotKey; // Alt+Space 全局切换热键
        private bool _isReallyClosing = false;
        private bool _isHiding = false; // 防抖标志
        private bool _hasShownTrayTip = false; // 是否已显示过托盘提示
        private bool _isMinimizeButtonClicked = false; // 标记是否是点击最小化按钮触发的
        private bool _isFromCloseDialog = false; // 标记是否来自关闭确认对话框
        private Window _shortcutsWindow = null; // 快捷键列表窗口实例
        private SettingsWindow _preloadedSettingsWindow = null; // ⭐ 预加载的设置窗口实例
        private DateTime _lastEscPressTime = DateTime.MinValue; // ⭐ 上次按 ESC 的时间（用于双击检测）
        private System.Windows.Threading.DispatcherTimer _escTimer = null; // ⭐ ESC 双击检测定时器
        // private System.Windows.Threading.DispatcherTimer _focusTrackingTimer; // 智能焦点跟随定时器 - 已禁用
        private bool _isLayoutInitialized = false; // ⭐ 布局是否已初始化（防止重复设置位置导致跳动）
        
        
        // ⭐ 对话列表拖拽排序相关
        private Point _conversationDragStartPoint;
        private Conversation _draggedConversation;
        private List<string> _conversationCustomSortOrder; // 保存用户的自定义拖动排序（保存对话ID列表）
        
        // ⭐ 用于保存切换前对话的输入内容
        private Conversation _previousConversation;

        public MainWindow()
        {
            InitializeComponent();
            
            _viewModel = new MainViewModel();
            DataContext = _viewModel;
            
            // ⭐ 加载 UI 布局设置（窗口大小、位置、侧边栏宽度）
            LoadUiLayout();

            
            // ⭐ 初始化 WebView2 聊天界面
            _ = InitializeWebViewAsync();
            
            // ⭐ 监听QuotedMessage变化，自动隐藏引用预览
            _viewModel.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(_viewModel.QuotedMessage))
                {
                    // 当QuotedMessage被清空时，隐藏引用预览框
                    if (_viewModel.QuotedMessage == null)
                    {
                        QuotePreviewBorder.Visibility = Visibility.Collapsed;
                    }
                }
                
                // ⭐ 监听模型切换，同步到WebView
                if (e.PropertyName == nameof(_viewModel.CurrentApiConfig))
                {
                    _ = SyncModelListToWebView();
                }
            };
            
            // 监听窗口状态变化以更新最大化按钮图标
            this.StateChanged += (s, e) => UpdateMaximizeButton();

            // ⭐ 监听消息集合变化（用于 WebView2 同步）
            _viewModel.Messages.CollectionChanged += Messages_CollectionChanged;
            
            // 🔔 监听流式输出完成事件
            _viewModel.StreamingCompleted += OnStreamingCompleted;
            
            // 🔔 监听流式输出暂停事件
            _viewModel.StreamingPaused += OnStreamingPaused;

            // ⭐ 监听对话切换事件
            _viewModel.ConversationSwitched += OnConversationSwitched;
            
            // ⭐ 先初始化托盘图标（在窗口显示前）
            InitializeTrayIcon();
            
            // 窗口源初始化后再注册热键（需要窗口句柄）
            SourceInitialized += (s, e) => InitializeHotKey();
            
            // ⭐ 窗口加载完成后验证托盘图标
            Loaded += MainWindow_Loaded;
            
            // 监听窗口状态变化
            StateChanged += MainWindow_StateChanged;
            Closing += MainWindow_Closing;
            
            // ✅ 添加窗口快捷键支持
            KeyDown += MainWindow_KeyDown;
            
            // ⭐ Popup的鼠标捕获逻辑在Popup_Opened/Closed事件中处理
            
            // 初始化主题
            InitializeTheme();
            
            // ⭐ 启动智能焦点跟随定时器
            InitializeFocusTracking();
            
            System.Diagnostics.Debug.WriteLine("✓ MainWindow 构造函数执行完成");
        }
        
        /// <summary>
        /// 设置预加载的数据（从启动页面传递）
        /// </summary>
        public void SetPreloadedData(AppData preloadedData)
        {
            System.Diagnostics.Debug.WriteLine("🚀 MainWindow 接收预加载数据...");
            
            if (_viewModel != null && preloadedData != null)
            {
                // 使用反射调用 ViewModel 的 LoadDataFromPreloaded 方法
                var method = _viewModel.GetType().GetMethod("LoadDataFromPreloaded",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                
                if (method != null)
                {
                    System.Diagnostics.Debug.WriteLine("✓ 找到 LoadDataFromPreloaded 方法，开始使用预加载数据...");
                    method.Invoke(_viewModel, new object[] { preloadedData });
                    System.Diagnostics.Debug.WriteLine("✅ 预加载数据已应用到 ViewModel");
                    
                    // ⭐⭐⭐ 数据加载完成后，重新应用界面布局和主题
                    LoadUiLayout();
                    InitializeTheme();
                    System.Diagnostics.Debug.WriteLine("✅ 界面布局和主题已重新应用（使用预加载数据）");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine("❌ 未找到 LoadDataFromPreloaded 方法");
                }
            }
            else
            {
                System.Diagnostics.Debug.WriteLine("⚠️ ViewModel 或预加载数据为 null");
            }
        }
        
        /// <summary>
        /// 初始化智能焦点跟随定时器（每30ms检查一次鼠标位置，更快响应）
        /// ⚠️ 已禁用 - 该功能会干扰下拉框等控件的交互
        /// </summary>
        private void InitializeFocusTracking()
        {
            // ⚠️ 智能焦点跟随功能已禁用，因为会干扰ComboBox等控件的正常使用
            // 用户需要手动点击来切换焦点
            
            /*
            _focusTrackingTimer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(30)  // ⭐ 从50ms优化为30ms，提升响应速度
            };
            _focusTrackingTimer.Tick += FocusTrackingTimer_Tick;
            _focusTrackingTimer.Start();
            System.Diagnostics.Debug.WriteLine("✅ 智能焦点跟随已启动（30ms间隔）");
            */
            
            System.Diagnostics.Debug.WriteLine("⚠️ 智能焦点跟随已禁用（避免干扰下拉框等控件）");
        }

        /// <summary>
        /// 焦点跟随定时器 - 根据鼠标位置自动设置焦点（模拟鼠标点击效果）
        /// </summary>
        private void FocusTrackingTimer_Tick(object sender, EventArgs e)
        {
            try
            {
                // 获取鼠标相对于窗口的位置
                var mousePos = Mouse.GetPosition(this);
                
                // ⭐ 优先使用边界检测（对WebView2更准确）
                bool isOverChatView = false;
                bool isOverConversationList = false;
                
                // 检查鼠标是否在 ChatView 区域
                if (ChatView != null && ChatView.IsVisible)
                {
                    var chatViewPos = ChatView.TranslatePoint(new Point(0, 0), this);
                    var chatViewBounds = new Rect(chatViewPos, new Size(ChatView.ActualWidth, ChatView.ActualHeight));
                    isOverChatView = chatViewBounds.Contains(mousePos);
                }
                
                // 检查鼠标是否在 ConversationListBox 区域
                if (!isOverChatView && ConversationListBox != null && ConversationListBox.IsVisible)
                {
                    var listBoxPos = ConversationListBox.TranslatePoint(new Point(0, 0), this);
                    var listBoxBounds = new Rect(listBoxPos, new Size(ConversationListBox.ActualWidth, ConversationListBox.ActualHeight));
                    isOverConversationList = listBoxBounds.Contains(mousePos);
                }
                
                // ⭐ 根据边界检测结果设置焦点
                if (isOverChatView && !ChatView.IsFocused)
                {
                    // WebView2 需要先设置键盘焦点，再调用Focus
                    Keyboard.Focus(ChatView);
                    ChatView.Focus();
                    System.Diagnostics.Debug.WriteLine("🎯 WebView2 自动获得焦点（智能跟随）");
                }
                else if (isOverConversationList && !ConversationListBox.IsFocused)
                {
                    Keyboard.Focus(ConversationListBox);
                    ConversationListBox.Focus();
                    System.Diagnostics.Debug.WriteLine("🎯 对话列表自动获得焦点（智能跟随）");
                }
            }
            catch
            {
                // 忽略定时器中的异常，避免影响主流程
            }
        }

        /// <summary>
        /// 向上查找可获得焦点的父元素
        /// </summary>
        private DependencyObject FindFocusableParent(DependencyObject element)
        {
            while (element != null)
            {
                if (element is ListBox listBox && listBox.Name == "ConversationListBox")
                    return listBox;
                
                if (element is Microsoft.Web.WebView2.Wpf.WebView2 webView && webView.Name == "ChatView")
                    return webView;
                
                element = VisualTreeHelper.GetParent(element);
            }
            return null;
        }

        /// <summary>
        /// 对话列表鼠标进入事件 - 自动获得焦点
        /// </summary>
        private void ConversationListBox_MouseEnter(object sender, MouseEventArgs e)
        {
            if (sender is ListBox listBox && !listBox.IsFocused)
            {
                listBox.Focus();
            }
        }

        #region 对话列表拖拽排序

        /// <summary>
        /// ⭐ 记录拖放起始点
        /// </summary>
        private void ConversationListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _conversationDragStartPoint = e.GetPosition(null);
            
            // 隐藏指示线
            if (ConversationDropIndicator != null)
                ConversationDropIndicator.Visibility = Visibility.Collapsed;
        }

        /// <summary>
        /// ⭐ 开始拖放操作
        /// </summary>
        private void ConversationListBox_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                Point currentPosition = e.GetPosition(null);
                Vector diff = _conversationDragStartPoint - currentPosition;

                // 检查是否移动足够远以启动拖放
                if (Math.Abs(diff.X) > SystemParameters.MinimumHorizontalDragDistance ||
                    Math.Abs(diff.Y) > SystemParameters.MinimumVerticalDragDistance)
                {
                    // 获取拖动的项
                    var listBoxItem = FindAncestor<ListBoxItem>((DependencyObject)e.OriginalSource);
                    if (listBoxItem != null)
                    {
                        _draggedConversation = (Conversation)ConversationListBox.ItemContainerGenerator.ItemFromContainer(listBoxItem);
                        if (_draggedConversation != null)
                        {
                            DragDrop.DoDragDrop(listBoxItem, _draggedConversation, DragDropEffects.Move);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// ⭐ 拖放悬停效果 - 显示插入位置指示线
        /// </summary>
        private void ConversationListBox_DragOver(object sender, DragEventArgs e)
        {
            e.Effects = DragDropEffects.Move;
            e.Handled = true;
            
            // 获取鼠标悬停的ListBoxItem
            var targetListBoxItem = FindAncestor<ListBoxItem>((DependencyObject)e.OriginalSource);
            if (targetListBoxItem != null && ConversationDropIndicator != null)
            {
                try
                {
                    // 获取 ListBox 的父容器 Grid
                    var parentGrid = ConversationListBox.Parent as Grid;
                    if (parentGrid == null) return;
                    
                    // 获取ListBoxItem相对于父Grid的位置
                    var position = targetListBoxItem.TransformToAncestor(parentGrid).Transform(new Point(0, 0));
                    var mousePos = e.GetPosition(targetListBoxItem);
                    
                    // 判断鼠标在项的上半部分还是下半部分
                    double itemHeight = targetListBoxItem.ActualHeight;
                    bool isUpperHalf = mousePos.Y < itemHeight / 2;
                    
                    // 设置指示线位置（相对于 Grid）
                    double indicatorY = isUpperHalf ? position.Y : position.Y + itemHeight;
                    
                    // 显示指示线并设置位置
                    ConversationDropIndicator.Visibility = Visibility.Visible;
                    ConversationDropIndicator.Margin = new Thickness(8, indicatorY - 1.5, 8, 0);
                }
                catch
                {
                    ConversationDropIndicator.Visibility = Visibility.Collapsed;
                }
            }
            else
            {
                if (ConversationDropIndicator != null)
                    ConversationDropIndicator.Visibility = Visibility.Collapsed;
            }
        }

        /// <summary>
        /// ⭐ 拖放离开 - 隐藏指示线
        /// </summary>
        private void ConversationListBox_DragLeave(object sender, DragEventArgs e)
        {
            if (ConversationDropIndicator != null)
                ConversationDropIndicator.Visibility = Visibility.Collapsed;
        }

        /// <summary>
        /// ⭐ 完成拖放操作，重新排序
        /// </summary>
        private void ConversationListBox_Drop(object sender, DragEventArgs e)
        {
            // 隐藏指示线
            if (ConversationDropIndicator != null)
                ConversationDropIndicator.Visibility = Visibility.Collapsed;
            
            if (_draggedConversation == null) return;

            // 获取目标位置的项
            var targetListBoxItem = FindAncestor<ListBoxItem>((DependencyObject)e.OriginalSource);
            if (targetListBoxItem != null)
            {
                var targetItem = (Conversation)ConversationListBox.ItemContainerGenerator.ItemFromContainer(targetListBoxItem);
                if (targetItem != null && targetItem != _draggedConversation)
                {
                    int draggedIndex = _viewModel.Conversations.IndexOf(_draggedConversation);
                    int targetIndex = _viewModel.Conversations.IndexOf(targetItem);

                    // 移动项
                    _viewModel.Conversations.RemoveAt(draggedIndex);
                    _viewModel.Conversations.Insert(targetIndex, _draggedConversation);

                    // 更新所有项的SortOrder
                    UpdateConversationSortOrder();
                    
                    // ⭐ 保存自定义排序
                    SaveConversationCustomSortOrder();
                    
                    // ⭐ 保存到JSON文件
                    _viewModel.SaveData();

                    // 保持选中状态
                    ConversationListBox.SelectedItem = _draggedConversation;

                    System.Diagnostics.Debug.WriteLine($"✅ 对话拖放排序：{_draggedConversation.Title} 从位置 {draggedIndex} 移至 {targetIndex}");
                }
            }

            _draggedConversation = null;
        }

        /// <summary>
        /// ⭐ 更新所有对话的排序顺序
        /// </summary>
        private void UpdateConversationSortOrder()
        {
            for (int i = 0; i < _viewModel.Conversations.Count; i++)
            {
                _viewModel.Conversations[i].SortOrder = i;
            }
        }

        /// <summary>
        /// ⭐ 保存当前的自定义排序（保存对话ID列表）
        /// </summary>
        private void SaveConversationCustomSortOrder()
        {
            _conversationCustomSortOrder = _viewModel.Conversations.Select(c => c.Id).ToList();
        }

        /// <summary>
        /// ⭐ 按时间排序（右键菜单）
        /// </summary>
        private void SortConversationsByTime_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // 在排序之前，保存当前的拖动排序（以便稍后恢复）
                if (_conversationCustomSortOrder == null || _conversationCustomSortOrder.Count == 0)
                {
                    SaveConversationCustomSortOrder();
                }
                
                var sortedConversations = _viewModel.Conversations
                    .OrderByDescending(c => c.UpdatedAt)
                    .ToList();

                _viewModel.Conversations.Clear();
                foreach (var conv in sortedConversations)
                {
                    _viewModel.Conversations.Add(conv);
                }

                UpdateConversationSortOrder();
                _viewModel.SaveData();

                System.Diagnostics.Debug.WriteLine("✅ 对话已按时间排序");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"✗ 排序失败: {ex.Message}");
            }
        }

        /// <summary>
        /// ⭐ 恢复自定义排序（右键菜单）
        /// </summary>
        private void RestoreConversationCustomSort_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_conversationCustomSortOrder == null || _conversationCustomSortOrder.Count == 0)
                {
                    System.Diagnostics.Debug.WriteLine("ℹ️ 没有保存的自定义排序");
                    return;
                }
                
                // 根据保存的ID列表恢复顺序
                var sortedConversations = new List<Conversation>();
                foreach (var convId in _conversationCustomSortOrder)
                {
                    var conv = _viewModel.Conversations.FirstOrDefault(c => c.Id == convId);
                    if (conv != null)
                    {
                        sortedConversations.Add(conv);
                    }
                }
                
                // 处理可能新增的对话（不在保存的排序中）
                foreach (var conv in _viewModel.Conversations)
                {
                    if (!sortedConversations.Contains(conv))
                    {
                        sortedConversations.Add(conv);
                    }
                }
                
                // 清空并重新添加
                _viewModel.Conversations.Clear();
                foreach (var conv in sortedConversations)
                {
                    _viewModel.Conversations.Add(conv);
                }
                
                UpdateConversationSortOrder();
                _viewModel.SaveData();

                System.Diagnostics.Debug.WriteLine("✅ 已恢复自定义排序");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"✗ 恢复排序失败: {ex.Message}");
            }
        }

        /// <summary>
        /// ⭐ 辅助方法：查找父级元素
        /// </summary>
        private static T FindAncestor<T>(DependencyObject current) where T : DependencyObject
        {
            do
            {
                if (current is T)
                {
                    return (T)current;
                }
                current = VisualTreeHelper.GetParent(current);
            }
            while (current != null);
            return null;
        }

        #endregion

        /// <summary>
        /// WebView2 鼠标进入事件 - 自动获得焦点
        /// </summary>
        private void ChatView_MouseEnter(object sender, MouseEventArgs e)
        {
            if (sender is Microsoft.Web.WebView2.Wpf.WebView2 webView && !webView.IsFocused)
            {
                webView.Focus();
                System.Diagnostics.Debug.WriteLine("✅ WebView2 已获得焦点");
            }
        }

        /// <summary>
        /// 初始化主题（从保存的设置中加载）
        /// </summary>
        private void InitializeTheme()
        {
            // ⭐ 从保存的设置中加载主题模式
            Helpers.ThemeMode savedTheme = Helpers.ThemeMode.Auto; // 默认跟随系统
            
            if (_viewModel?.AppData?.TraySettings != null)
            {
                int themeValue = _viewModel.AppData.TraySettings.ThemeMode;
                savedTheme = (Helpers.ThemeMode)themeValue;
            }
            
            // 应用保存的主题
            ApplyTheme(savedTheme);
            
            // ⭐ 应用主题设置（字体、背景、透明度等）
            if (_viewModel?.AppData?.ThemeSettings != null)
            {
                try
                {
                    // ⭐⭐⭐ 根据主题模式自动调整背景色（避免白色背景覆盖暗夜主题）
                    if (_viewModel.AppData.ThemeSettings.BackgroundType == 0) // 纯色背景
                    {
                        var themeMode = (Helpers.ThemeMode)_viewModel.AppData.ThemeSettings.ThemeMode;
                        bool isDarkMode = themeMode == Helpers.ThemeMode.Dark || 
                                        (themeMode == Helpers.ThemeMode.Auto && Helpers.ThemeManager.IsSystemDarkMode());
                        
                        if (isDarkMode && _viewModel.AppData.ThemeSettings.SolidColorBackground == "#FFFFFFFF")
                        {
                            // 如果是暗夜模式但背景色还是白色，自动调整为深色
                            _viewModel.AppData.ThemeSettings.SolidColorBackground = "#FF121212";
                            System.Diagnostics.Debug.WriteLine($"🔄 自动调整主窗口背景色为暗夜模式: #FF121212");
                        }
                        else if (!isDarkMode && (_viewModel.AppData.ThemeSettings.SolidColorBackground == "#FF121212" || 
                                                 _viewModel.AppData.ThemeSettings.SolidColorBackground == "#FF1E1E1E"))
                        {
                            // 如果是明亮模式但背景色是深色，自动调整为浅色
                            _viewModel.AppData.ThemeSettings.SolidColorBackground = "#FFFAFAFA";
                            System.Diagnostics.Debug.WriteLine($"🔄 自动调整主窗口背景色为明亮模式: #FFFAFAFA");
                        }
                    }
                    
                    Helpers.ThemeApplier.ApplyThemeSettings(this, _viewModel.AppData.ThemeSettings);
                    System.Diagnostics.Debug.WriteLine("✅ 主题设置已应用到主窗口");
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"❌ 应用主题设置失败: {ex.Message}");
                }
            }
            
            // 开始监听系统主题变化
            Helpers.ThemeManager.StartMonitoringSystemTheme();
            Helpers.ThemeManager.SystemThemeChanged += OnSystemThemeChanged;
        }
        
        /// <summary>
        /// 系统主题变化处理
        /// </summary>
        private void OnSystemThemeChanged()
        {
            // 只有在Auto模式下才自动切换
            if (_currentTheme == Helpers.ThemeMode.Auto)
            {
                Dispatcher.InvokeAsync(() =>
                {
                    ApplyTheme(Helpers.ThemeMode.Auto);
                }, System.Windows.Threading.DispatcherPriority.Normal);
            }
        }
        
        /// <summary>
        /// 加载 UI 布局设置
        /// ⭐ 窗口位置和大小只在第一次调用时设置，避免动画后跳动
        /// </summary>
        private void LoadUiLayout()
        {
            try
            {
                var uiLayout = _viewModel?.AppData?.UiLayout;
                if (uiLayout == null)
                {
                    // 如果没有保存的布局，使用默认的屏幕80%
                    if (!_isLayoutInitialized)
                    {
                        ScreenHelper.ApplyScreenPercentSize(this, 0.8, 0.8);
                        _isLayoutInitialized = true;
                    }
                    return;
                }
                
                // ⭐⭐ 窗口大小和位置只在第一次调用时设置（防止动画后跳动）
                if (!_isLayoutInitialized)
                {
                    // 恢复窗口大小（如果有保存值且大于0）
                    if (uiLayout.WindowWidth > 0 && uiLayout.WindowHeight > 0)
                    {
                        Width = uiLayout.WindowWidth;
                        Height = uiLayout.WindowHeight;
                    }
                    else
                    {
                        // 首次启动，使用默认的屏幕80%
                        ScreenHelper.ApplyScreenPercentSize(this, 0.8, 0.8);
                    }
                    
                    // ⭐ 恢复窗口位置（支持多显示器）
                    if (uiLayout.WindowLeft > 0 && uiLayout.WindowTop > 0)
                    {
                        bool positionRestored = false;
                        
                        // 尝试在指定的显示器上恢复窗口
                        if (!string.IsNullOrEmpty(uiLayout.ScreenDeviceName))
                        {
                            try
                            {
                                var targetScreen = System.Windows.Forms.Screen.AllScreens
                                    .FirstOrDefault(s => s.DeviceName == uiLayout.ScreenDeviceName);
                                
                                if (targetScreen != null)
                                {
                                    var bounds = targetScreen.WorkingArea;
                                    // 检查窗口是否在目标显示器范围内
                                    if (uiLayout.WindowLeft >= bounds.Left &&
                                        uiLayout.WindowTop >= bounds.Top &&
                                        uiLayout.WindowLeft + Width <= bounds.Right &&
                                        uiLayout.WindowTop + Height <= bounds.Bottom)
                                    {
                                        Left = uiLayout.WindowLeft;
                                        Top = uiLayout.WindowTop;
                                        positionRestored = true;
                                        System.Diagnostics.Debug.WriteLine($"✅ 窗口恢复到显示器: {targetScreen.DeviceName}");
                                    }
                                }
                            }
                            catch (Exception ex)
                            {
                                System.Diagnostics.Debug.WriteLine($"⚠️ 多显示器恢复失败: {ex.Message}");
                            }
                        }
                        
                        // 如果指定显示器不可用，尝试在主显示器上恢复
                        if (!positionRestored)
                        {
                            var screenWidth = SystemParameters.PrimaryScreenWidth;
                            var screenHeight = SystemParameters.PrimaryScreenHeight;
                            
                            if (uiLayout.WindowLeft + Width <= screenWidth && 
                                uiLayout.WindowTop + Height <= screenHeight)
                            {
                                Left = uiLayout.WindowLeft;
                                Top = uiLayout.WindowTop;
                            }
                            else
                            {
                                WindowStartupLocation = WindowStartupLocation.CenterScreen;
                            }
                        }
                    }
                    else
                    {
                        WindowStartupLocation = WindowStartupLocation.CenterScreen;
                    }
                    
                    // 恢复窗口状态
                    if (!string.IsNullOrEmpty(uiLayout.WindowState))
                    {
                        if (Enum.TryParse<WindowState>(uiLayout.WindowState, out var state))
                        {
                            WindowState = state;
                        }
                    }
                    
                    _isLayoutInitialized = true;
                    System.Diagnostics.Debug.WriteLine($"✅ UI布局已加载: 窗口 {Width}x{Height}, 侧边栏 {uiLayout.SidebarWidth}");
                }
                
                // ⭐ 侧边栏宽度每次都可以更新（不会导致跳动）
                if (uiLayout.SidebarWidth > 0 && SidebarColumn != null)
                {
                    SidebarColumn.Width = new GridLength(uiLayout.SidebarWidth);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 加载UI布局失败: {ex.Message}");
                // 失败时使用默认布局
                if (!_isLayoutInitialized)
                {
                    ScreenHelper.ApplyScreenPercentSize(this, 0.8, 0.8);
                    _isLayoutInitialized = true;
                }
            }
        }
        
        /// <summary>
        /// 保存 UI 布局设置
        /// </summary>
        private void SaveUiLayout()
        {
            try
            {
                if (_viewModel?.AppData?.UiLayout == null)
                    return;
                
                var uiLayout = _viewModel.AppData.UiLayout;
                
                // 只保存Normal状态下的位置和大小
                if (WindowState == WindowState.Normal)
                {
                    uiLayout.WindowWidth = ActualWidth;
                    uiLayout.WindowHeight = ActualHeight;
                    uiLayout.WindowLeft = Left;
                    uiLayout.WindowTop = Top;
                }
                
                uiLayout.WindowState = WindowState.ToString();
                
                // 保存侧边栏宽度
                if (SidebarColumn != null)
                {
                    uiLayout.SidebarWidth = SidebarColumn.ActualWidth;
                }
                
                // ⭐ 保存当前显示器信息（多显示器支持）
                try
                {
                    var screen = System.Windows.Forms.Screen.FromHandle(
                        new System.Windows.Interop.WindowInteropHelper(this).Handle);
                    uiLayout.ScreenDeviceName = screen.DeviceName;
                }
                catch
                {
                    uiLayout.ScreenDeviceName = "";
                }
                
                // ⭐ 保存当前主题模式
                uiLayout.ThemeMode = (int)_currentTheme;
                
                System.Diagnostics.Debug.WriteLine($"✅ UI布局已保存: 窗口 {uiLayout.WindowWidth}x{uiLayout.WindowHeight}, 侧边栏 {uiLayout.SidebarWidth}, 显示器 {uiLayout.ScreenDeviceName}, 主题 {_currentTheme}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 保存UI布局失败: {ex.Message}");
            }
        }
        
        private Helpers.ThemeMode _currentTheme = Helpers.ThemeMode.Light;
        
        /// <summary>
        /// 应用主题（并自动保存设置）- 异步版本，确保WPF和WebView2同步刷新
        /// </summary>
        private async System.Threading.Tasks.Task ApplyThemeAsync(Helpers.ThemeMode mode)
        {
            _currentTheme = mode;
            
            // ⭐ 先同步WebView2主题（如果已初始化）
            if (_isWebViewInitialized)
            {
                await SyncThemeToWebView();
            }
            
            // ⭐ 然后立即应用WPF主题（此时WebView2已经开始切换）
            Helpers.ThemeManager.ApplyTheme(this, mode);
            UpdateThemeButton(mode);
            
            // ⭐ 保存主题设置到配置文件（同时更新 TraySettings 和 ThemeSettings）
            if (_viewModel?.AppData?.TraySettings != null)
            {
                _viewModel.AppData.TraySettings.ThemeMode = (int)mode;
                
                // ⭐ 同时更新 ThemeSettings 中的主题模式，保证与设置窗口同步
                if (_viewModel.AppData.ThemeSettings != null)
                {
                    _viewModel.AppData.ThemeSettings.ThemeMode = (int)mode;
                    
                    // ⭐⭐⭐ 根据主题模式强制设置正确的背景色（与设置页面保存逻辑一致）
                    if (_viewModel.AppData.ThemeSettings.BackgroundType == 0) // 纯色背景
                    {
                        bool isDarkMode = mode == Helpers.ThemeMode.Dark || 
                                        (mode == Helpers.ThemeMode.Auto && Helpers.ThemeManager.IsSystemDarkMode());
                        
                        string expectedBg = isDarkMode ? "#FF121212" : "#FFFAFAFA";
                        
                        if (_viewModel.AppData.ThemeSettings.SolidColorBackground != expectedBg)
                        {
                            System.Diagnostics.Debug.WriteLine($"🔄 [主页切换] 背景色自动调整: {_viewModel.AppData.ThemeSettings.SolidColorBackground} → {expectedBg}");
                            _viewModel.AppData.ThemeSettings.SolidColorBackground = expectedBg;
                        }
                    }
                }
                
                // 异步保存，不阻塞UI
                _ = System.Threading.Tasks.Task.Run(() =>
                {
                    try
                    {
                        _viewModel.SaveData();
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"保存主题设置失败：{ex.Message}");
                    }
                });
            }
            
            // ⭐⭐⭐ 关键：应用主题设置到所有打开的窗口（与设置页面保存逻辑完全一致）
            if (_viewModel?.AppData?.ThemeSettings != null)
            {
                // 遍历所有打开的窗口，应用主题设置
                foreach (Window win in Application.Current.Windows)
                {
                    Helpers.ThemeApplier.ApplyThemeSettings(win, _viewModel.AppData.ThemeSettings);
                    
                    // ⭐ 对于设置窗口，还需要应用透明度
                    if (win.AllowsTransparency)
                    {
                        win.Opacity = _viewModel.AppData.ThemeSettings.WindowOpacity;
                    }
                }
                System.Diagnostics.Debug.WriteLine($"✅ 主题切换后已应用到所有 {Application.Current.Windows.Count} 个窗口");
            }
            
            // ⭐ 最后重新同步消息（使用新主题渲染）
            await RefreshMessageListAsync();
        }
        
        /// <summary>
        /// 应用主题（并自动保存设置）- 同步版本（向后兼容）
        /// </summary>
        private void ApplyTheme(Helpers.ThemeMode mode)
        {
            // 调用异步版本，但不等待（向后兼容旧代码）
            _ = ApplyThemeAsync(mode);
        }
        
        /// <summary>
        /// ⭐ 公共方法：应用主题（供 SettingsWindow 等外部调用）
        /// </summary>
        public void ApplyThemeMode(Helpers.ThemeMode mode)
        {
            Dispatcher.Invoke(() =>
            {
                ApplyTheme(mode);
                System.Diagnostics.Debug.WriteLine($"✅ 已通过公共方法应用主题: {mode}");
            });
        }
        
        /// <summary>
        /// ⭐ 公共方法：同步字体设置到 WebView2（供 SettingsWindow 等外部调用）
        /// 按照用户要求，字体设置在最后执行，不影响中间处理过程
        /// </summary>
        public async System.Threading.Tasks.Task SyncFontSettingsToWebView()
        {
            if (!_isWebViewInitialized) return;
            
            try
            {
                await Dispatcher.InvokeAsync(async () =>
                {
                    if (_viewModel?.AppData?.ThemeSettings != null)
                    {
                        // ⭐ 字体大小
                        var fontSize = _viewModel.AppData.ThemeSettings.FontSize;
                        if (fontSize > 0)
                        {
                            await ChatView.CoreWebView2.ExecuteScriptAsync($@"
                                if (window.chatApi && window.chatApi.setFontSize) {{
                                    window.chatApi.setFontSize({fontSize});
                                }}
                            ");
                            System.Diagnostics.Debug.WriteLine($"✅ [字体同步] 字体大小: {fontSize}px");
                        }
                        
                        // ⭐⭐ 字体系列（在最后设置）
                        var fontFamily = _viewModel.AppData.ThemeSettings.FontFamily;
                        if (!string.IsNullOrEmpty(fontFamily))
                        {
                            // 转义单引号和特殊字符，防止JS注入
                            var escapedFontFamily = fontFamily.Replace("'", "\\'").Replace("\"", "\\\"");
                            
                            await ChatView.CoreWebView2.ExecuteScriptAsync($@"
                                if (window.chatApi && window.chatApi.setFontFamily) {{
                                    window.chatApi.setFontFamily('{escapedFontFamily}');
                                }}
                            ");
                            System.Diagnostics.Debug.WriteLine($"✅ [字体同步] 字体系列: {fontFamily}");
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 同步字体设置到 WebView2 失败：{ex.Message}");
            }
        }
        
        /// <summary>
        /// 强制刷新对话消息列表 - 异步版本
        /// </summary>
        private async System.Threading.Tasks.Task RefreshMessageListAsync()
        {
            if (_isWebViewInitialized && _viewModel?.Messages != null)
            {
                // 重新同步消息（主题已经在前面同步过了）
                await SyncMessagesToWebView();
            }
        }
        
        /// <summary>
        /// 强制刷新对话消息列表 - 同步版本（向后兼容）
        /// </summary>
        private void RefreshMessageList()
        {
            // ⭐ 主题切换时重新同步消息到 WebView2（WebView2 会自动应用新主题）
            _ = Dispatcher.InvokeAsync(async () =>
            {
                if (_isWebViewInitialized && _viewModel?.Messages != null)
                {
                    // 同步主题到 WebView2
                    await SyncThemeToWebView();
                    
                    // 重新同步消息
                    await SyncMessagesToWebView();
                }
            }, System.Windows.Threading.DispatcherPriority.Render);
        }
        
        /// <summary>
        /// 同步主题到 WebView2
        /// </summary>
        private async System.Threading.Tasks.Task SyncThemeToWebView()
        {
            if (!_isWebViewInitialized) return;
            
            try
            {
                // 判断当前是否为暗色主题
                bool isDark = _currentTheme == Helpers.ThemeMode.Dark || 
                             (_currentTheme == Helpers.ThemeMode.Auto && Helpers.ThemeManager.IsSystemDarkMode());
                
                var theme = isDark ? "dark" : "light";
                
                await ChatView.CoreWebView2.ExecuteScriptAsync($"window.chatApi.setTheme('{theme}')");
                
                // ⭐ 同步主题设置（字体大小、透明度等 - 字体系列除外）
                if (_viewModel?.AppData?.ThemeSettings != null)
                {
                    var fontSize = _viewModel.AppData.ThemeSettings.FontSize;
                    if (fontSize > 0)
                    {
                        // 应用字体大小到WebView2
                        await ChatView.CoreWebView2.ExecuteScriptAsync($@"
                            if (window.chatApi && window.chatApi.setFontSize) {{
                                window.chatApi.setFontSize({fontSize});
                            }} else {{
                                // 直接设置CSS变量作为后备方案
                                document.documentElement.style.setProperty('--base-font-size', '{fontSize}px');
                                document.documentElement.style.setProperty('--input-font-size', '{Math.Max(12, fontSize - 2)}px');
                                document.documentElement.style.setProperty('--msg-font-size', '{fontSize}px');
                            }}
                        ");
                        System.Diagnostics.Debug.WriteLine($"✅ WebView2 字体大小已设置为: {fontSize}px");
                    }
                    
                    // ⭐⭐ 同步窗口透明度到WebView2
                    var windowOpacity = _viewModel.AppData.ThemeSettings.WindowOpacity;
                    var opacityValue = windowOpacity.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
                    
                    // ⭐⭐ 同步背景类型（0=纯色, 1=渐变, 2=壁纸）
                    var backgroundType = _viewModel.AppData.ThemeSettings.BackgroundType;
                    var useWallpaper = backgroundType == 2; // 如果是壁纸，HTML背景设为透明
                    
                    await ChatView.CoreWebView2.ExecuteScriptAsync($@"
                        if (window.chatApi && window.chatApi.setWindowOpacity) {{
                            window.chatApi.setWindowOpacity({opacityValue}, {useWallpaper.ToString().ToLower()});
                        }}
                    ");
                    System.Diagnostics.Debug.WriteLine($"✅ 透明度已同步: {windowOpacity:P0}, 壁纸模式: {useWallpaper}");
                    
                    // ⭐⭐⭐ 最后设置字体系列（用户要求：WebView2字体设置在最后，不影响中间处理过程）
                    var fontFamily = _viewModel.AppData.ThemeSettings.FontFamily;
                    if (!string.IsNullOrEmpty(fontFamily))
                    {
                        // 转义单引号和特殊字符，防止JS注入
                        var escapedFontFamily = fontFamily.Replace("'", "\\'").Replace("\"", "\\\"");
                        
                        await ChatView.CoreWebView2.ExecuteScriptAsync($@"
                            if (window.chatApi && window.chatApi.setFontFamily) {{
                                window.chatApi.setFontFamily('{escapedFontFamily}');
                            }}
                        ");
                        System.Diagnostics.Debug.WriteLine($"✅ WebView2 字体系列已设置为: {fontFamily}");
                    }
                }
                
                System.Diagnostics.Debug.WriteLine($"✅ WebView2 主题已切换到: {theme}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 同步主题到 WebView2 失败：{ex.Message}");
            }
        }
        
        /// <summary>
        /// 更新主题按钮显示
        /// </summary>
        private void UpdateThemeButton(Helpers.ThemeMode mode)
        {
            // 尝试从按钮模板中获取元素
            Dispatcher.InvokeAsync(() =>
            {
                ThemeToggleButton.ApplyTemplate();
                var template = ThemeToggleButton.Template;
                if (template != null)
                {
                    var icon = template.FindName("ThemeIcon", ThemeToggleButton) as TextBlock;
                    
                    if (icon != null)
                    {
                        switch (mode)
                        {
                            case Helpers.ThemeMode.Light:
                                icon.Text = "☀️";
                                ThemeToggleButton.ToolTip = "明亮模式";
                                ThemeToggleButton.Background = new SolidColorBrush(Color.FromRgb(255, 193, 7)); // 金黄色
                                break;
                            case Helpers.ThemeMode.Dark:
                                icon.Text = "🌙";
                                ThemeToggleButton.ToolTip = "暗夜模式";
                                ThemeToggleButton.Background = new SolidColorBrush(Color.FromRgb(63, 81, 181)); // 深蓝色
                                break;
                            case Helpers.ThemeMode.Auto:
                                icon.Text = "🔄";
                                ThemeToggleButton.ToolTip = "跟随系统";
                                ThemeToggleButton.Background = new SolidColorBrush(Color.FromRgb(76, 175, 80)); // 绿色
                                break;
                        }
                    }
                }
            }, System.Windows.Threading.DispatcherPriority.Loaded);
        }
        
        /// <summary>
        /// 主题切换按钮点击
        /// </summary>
        private async void ThemeToggle_Click(object sender, RoutedEventArgs e)
        {
            // 循环切换：明亮 -> 暗夜 -> 跟随系统 -> 明亮
            Helpers.ThemeMode nextMode;
            
            switch (_currentTheme)
            {
                case Helpers.ThemeMode.Light:
                    nextMode = Helpers.ThemeMode.Dark;
                    break;
                case Helpers.ThemeMode.Dark:
                    nextMode = Helpers.ThemeMode.Auto;
                    break;
                case Helpers.ThemeMode.Auto:
                default:
                    nextMode = Helpers.ThemeMode.Light;
                    break;
            }
            
            // ⭐ 异步应用主题，确保WPF和WebView2同步刷新
            await ApplyThemeAsync(nextMode);
        }

        /// <summary>
        /// 窗口加载完成（激活托盘图标）
        /// </summary>
        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            // ⭐ 主窗口已显示，现在激活托盘图标
            Task.Run(async () =>
            {
                await Task.Delay(500); // 等待主窗口完全显示
                
                Dispatcher.Invoke(() =>
                {
                    try
                    {
                        if (_notifyIcon != null)
                        {
                            // 激活托盘图标
                            _notifyIcon.Visible = true;
                            
                            // 显示气泡提示
                            _notifyIcon.ShowBalloonTip(
                                3000,
                                "OMNINET（万智天网）已就绪",
                                "托盘图标已激活。双击图标可显示/隐藏窗口。",
                                System.Windows.Forms.ToolTipIcon.Info);
                            
                            System.Diagnostics.Debug.WriteLine("✓ 托盘图标已激活");
                        }
                        else
                        {
                            // 托盘图标未初始化，尝试重新创建
                            System.Diagnostics.Debug.WriteLine("⚠️ 托盘图标未初始化，尝试重新创建...");
                            InitializeTrayIcon();
                            
                            if (_notifyIcon != null)
                            {
                                _notifyIcon.Visible = true;
                                System.Diagnostics.Debug.WriteLine("✓ 托盘图标重新创建成功");
                            }
                            else
                            {
                                System.Diagnostics.Debug.WriteLine("✗ 托盘图标创建失败");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"✗ 托盘图标激活异常：{ex.Message}");
                    }
                });
            });
            
            // ⭐⭐⭐ 预加载设置窗口（在后台创建，提升打开速度）
            Task.Run(async () =>
            {
                await Task.Delay(1000); // 等待主窗口完全初始化
                
                Dispatcher.Invoke(() =>
                {
                    try
                    {
                        PreloadSettingsWindow();
                        System.Diagnostics.Debug.WriteLine("✓ 设置窗口预加载完成");
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"✗ 设置窗口预加载失败：{ex.Message}");
                    }
                });
            });
        }

        /// <summary>
        /// 窗口快捷键处理
        /// </summary>
        private void MainWindow_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            // Ctrl + Shift + O：打开新聊天
            if (e.Key == Key.O && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
            {
                _viewModel.NewConversationCommand?.Execute(null);
                e.Handled = true;
                return;
            }
            
            // Ctrl + Shift + S：切换边栏
            if (e.Key == Key.S && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
            {
                ToggleSidebar_Click(null, null);
                e.Handled = true;
                return;
            }
            
            // Ctrl + Shift + Backspace：删除当前聊天
            if (e.Key == Key.Back && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
            {
                if (_viewModel.CurrentConversation != null)
                {
                    // 直接调用删除方法，内部会弹出确认对话框，避免重复弹窗
                    _viewModel.DeleteConversation(_viewModel.CurrentConversation);
                }
                e.Handled = true;
                return;
            }
            
            // ✅ Ctrl + Shift + I：打开设置（全局配置）
            if (e.Key == Key.I && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
            {
                _viewModel.OpenSettingsCommand?.Execute(null);
                e.Handled = true;
                return;
            }
            
            // ✅ Shift + Esc：聚焦 WebView2 内部的聊天输入框
            if (e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.Shift)
            {
                System.Diagnostics.Debug.WriteLine("🔍 Shift+ESC 触发，尝试聚焦 WebView2 输入框");
                
                // 通过 JavaScript 聚焦 WebView2 内部的输入框
                _ = FocusWebViewInputAsync();
                
                e.Handled = true;
                return;
            }
            
            // ✅ Ctrl + /：切换快捷键列表显示/隐藏
            if (e.Key == Key.OemQuestion && Keyboard.Modifiers == ModifierKeys.Control) // OemQuestion = /
            {
                ToggleKeyboardShortcuts();
                e.Handled = true;
                return;
            }
            
            // ✅ ESC（无修饰键）：双击直接退出，单击弹出退出弹窗
            if (e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None)
            {
                // 检查是否有弹窗或特殊状态需要处理（不干预这些情况）
                // 如快捷键列表窗口已打开，则关闭它
                if (_shortcutsWindow != null)
                {
                    _shortcutsWindow.Close();
                    _shortcutsWindow = null;
                    e.Handled = true;
                    return;
                }
                
                var now = DateTime.Now;
                var timeSinceLastEsc = (now - _lastEscPressTime).TotalMilliseconds;
                _lastEscPressTime = now;
                
                // 如果定时器正在运行，说明这是第二次按 ESC（双击）
                if (_escTimer != null && _escTimer.IsEnabled)
                {
                    // 停止定时器
                    _escTimer.Stop();
                    _escTimer = null;
                    
                    // 双击 ESC：直接退出程序
                    System.Diagnostics.Debug.WriteLine("✓ 双击 ESC 检测到，直接退出程序");
                    PerformGracefulExitAndShutdown();
                }
                else
                {
                    // 第一次按 ESC：启动定时器，等待可能的第二次按键
                    _escTimer = new System.Windows.Threading.DispatcherTimer
                    {
                        Interval = TimeSpan.FromMilliseconds(400) // 400ms 等待双击
                    };
                    
                    _escTimer.Tick += (s, args) =>
                    {
                        // 定时器触发：说明没有双击，弹出退出确认窗口
                        _escTimer.Stop();
                        _escTimer = null;
                        
                        System.Diagnostics.Debug.WriteLine("✓ 单击 ESC，弹出退出确认窗口");
                        
                        var result = ShowCloseConfirmDialog();
                        
                        switch (result)
                        {
                            case CloseAction.MinimizeToTray:
                                _isFromCloseDialog = true;
                                if (_notifyIcon != null && _notifyIcon.Visible)
                                {
                                    HideWindow();
                                }
                                else
                                {
                                    WindowState = WindowState.Minimized;
                                }
                                Task.Run(async () =>
                                {
                                    await Task.Delay(200);
                                    _isFromCloseDialog = false;
                                });
                                break;
                                
                            case CloseAction.MinimizeToTaskbar:
                                _isFromCloseDialog = true;
                                WindowState = WindowState.Minimized;
                                Task.Run(async () =>
                                {
                                    await Task.Delay(200);
                                    _isFromCloseDialog = false;
                                });
                                break;
                                
                            case CloseAction.Exit:
                                PerformGracefulExitAndShutdown();
                                break;
                        }
                    };
                    
                    _escTimer.Start();
                }
                
                e.Handled = true;
                return;
            }
        }
        
        // ⚠️ 旧的滚动方法已移除，现在使用 WebView2 自动滚动

        /// <summary>
        /// 切换侧边栏显示/隐藏
        /// </summary>
        private void ToggleSidebar_Click(object sender, RoutedEventArgs e)
        {
            if (_isSidebarCollapsed)
            {
                // 展开侧边栏
                SidebarColumn.Width = new GridLength(280);
                SidebarColumn.MinWidth = 200;
                SidebarBorder.Visibility = Visibility.Visible;
                _isSidebarCollapsed = false;
            }
            else
            {
                // 折叠侧边栏 - 完全隐藏列
                SidebarColumn.Width = new GridLength(0);
                SidebarColumn.MinWidth = 0;
                SidebarBorder.Visibility = Visibility.Collapsed;
                _isSidebarCollapsed = true;
            }
            
            // ⭐ 同步状态到WebView
            _ = SyncSidebarStateToWebView();
        }
        
        /// <summary>
        /// 同步侧边栏状态到WebView
        /// </summary>
        private async Task SyncSidebarStateToWebView()
        {
            if (!_isWebViewInitialized) return;
            try
            {
                var isHidden = _isSidebarCollapsed ? "true" : "false";
                await ChatView.CoreWebView2.ExecuteScriptAsync(
                    $"if(window.chatAPI && window.chatAPI.updateSidebarButton) window.chatAPI.updateSidebarButton({isHidden});");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 同步侧边栏状态失败: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 同步工具栏状态到WebView（包括模型列表、边栏状态、目录状态）
        /// </summary>
        private async Task SyncToolbarStateToWebView()
        {
            if (!_isWebViewInitialized || _viewModel == null) return;
            
            try
            {
                // 1. 同步边栏状态
                await SyncSidebarStateToWebView();
                
                // 2. 同步目录状态
                await SyncTocStateToWebView();
                
                // 3. 同步模型列表
                await SyncModelListToWebView();
                
                System.Diagnostics.Debug.WriteLine("✅ 工具栏状态已同步到WebView");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 同步工具栏状态失败: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 同步目录面板状态到WebView
        /// ⭐ 目录功能已迁移到WebView内部浮动面板，此函数保留但不再执行任何操作
        /// </summary>
        private async Task SyncTocStateToWebView()
        {
            // ⭐ 目录功能现在完全在WebView内部实现，不再需要同步WPF状态
            await Task.CompletedTask;
        }
        
        /// <summary>
        /// 同步模型列表到WebView
        /// </summary>
        private async Task SyncModelListToWebView()
        {
            if (!_isWebViewInitialized || _viewModel == null) return;
            
            try
            {
                // 构建模型配置列表
                var modelConfigsList = new List<object>();
                if (_viewModel.ApiConfigs != null)
                {
                    foreach (var c in _viewModel.ApiConfigs)
                    {
                        modelConfigsList.Add(new
                        {
                            id = c.Id,
                            name = c.Name,
                            priceDisplay = GetModelPriceDisplay(c.Model)
                        });
                    }
                }
                
                var currentId = _viewModel.CurrentApiConfig?.Id ?? "";
                
                var configsJson = System.Text.Json.JsonSerializer.Serialize(modelConfigsList);
                var currentIdJson = System.Text.Json.JsonSerializer.Serialize(currentId);
                
                await ChatView.CoreWebView2.ExecuteScriptAsync(
                    $"if(window.chatAPI && window.chatAPI.updateModelList) window.chatAPI.updateModelList({configsJson}, {currentIdJson});");
                
                System.Diagnostics.Debug.WriteLine($"✅ 模型列表已同步: {modelConfigsList.Count} 个模型");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 同步模型列表失败: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 获取模型价格显示文本
        /// </summary>
        private string GetModelPriceDisplay(string modelName)
        {
            if (string.IsNullOrEmpty(modelName)) return "";
            
            var modelInfo = Models.ModelLibrary.GetModelInfo(modelName);
            if (modelInfo == null) return "";
            
            return $"💰 ${modelInfo.InputPrice:F2} / ${modelInfo.OutputPrice:F2} 每百万tokens";
        }

        /// <summary>
        /// 重命名对话
        /// </summary>
        private void RenameConversation_Click(object sender, RoutedEventArgs e)
        {
            var menuItem = sender as MenuItem;
            var conversation = menuItem?.Tag as Conversation;
            
            if (conversation == null)
                return;

            var dialog = new InputDialog("重命名对话", "请输入新的对话标题：", conversation.Title)
            {
                Owner = this
            };
            if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.InputText))
            {
                conversation.Title = dialog.InputText;
                conversation.UpdatedAt = System.DateTime.Now;
                _viewModel.SaveData();
                
                // ✅ 修复：Title属性已支持属性通知，UI会自动更新，无需刷新列表，避免任何可能的分组跳转
                // 不再调用 RefreshCurrentGroupConversations()，确保当前分组不会改变
            }
        }

        /// <summary>
        /// 右键菜单打开时，动态生成分组子菜单
        /// </summary>
        private void ConversationContextMenu_Opened(object sender, RoutedEventArgs e)
        {
            var contextMenu = sender as ContextMenu;
            if (contextMenu == null) return;

            // 找到"移动到分组"菜单项
            var moveToGroupMenuItem = contextMenu.Items.OfType<MenuItem>()
                .FirstOrDefault(item => item.Header?.ToString() == "📁 移动到分组");
            
            if (moveToGroupMenuItem == null) return;

            // 清空现有子菜单
            moveToGroupMenuItem.Items.Clear();

            // 获取当前对话
            var conversation = (contextMenu.PlacementTarget as FrameworkElement)?.DataContext as Conversation;
            if (conversation == null) return;

            // 动态生成分组列表
            foreach (var group in _viewModel.Groups)
            {
                var groupMenuItem = new MenuItem
                {
                    Header = group.Name,
                    Tag = new Tuple<Conversation, ConversationGroup>(conversation, group),
                    IsEnabled = group.Id != conversation.GroupId // 当前分组禁用
                };

                // 如果是当前分组，添加"✓"标记
                if (group.Id == conversation.GroupId)
                {
                    groupMenuItem.Header = $"✓ {group.Name}";
                }

                groupMenuItem.Click += MoveConversationToGroup_Click;
                moveToGroupMenuItem.Items.Add(groupMenuItem);
            }
        }

        /// <summary>
        /// 移动对话到其他分组
        /// </summary>
        private void MoveConversationToGroup_Click(object sender, RoutedEventArgs e)
        {
            var menuItem = sender as MenuItem;
            if (menuItem?.Tag is Tuple<Conversation, ConversationGroup> tuple)
            {
                var conversation = tuple.Item1;
                var targetGroup = tuple.Item2;

                // 更新对话的分组ID
                conversation.GroupId = targetGroup.Id;
                conversation.UpdatedAt = DateTime.Now;

                // 保存数据
                _viewModel.SaveData();

                // 刷新对话列表（如果当前选中的分组是原分组，需要从列表中移除）
                _viewModel.RefreshConversations();

                // 提示成功
                MessageBox.Show($"对话已移动到 '{targetGroup.Name}'", "提示", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        /// <summary>
        /// 从右键菜单删除对话
        /// </summary>
        private void DeleteConversationFromMenu_Click(object sender, RoutedEventArgs e)
        {
            var menuItem = sender as MenuItem;
            var conversation = menuItem?.Tag as Conversation;
            
            if (conversation != null)
            {
                _viewModel.DeleteConversation(conversation);
            }
        }

        /// <summary>
        /// 点击图片附件 - 在新窗口中查看大图
        /// </summary>
        private void ImageAttachment_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            var border = sender as System.Windows.Controls.Border;
            var imagePath = border?.Tag as string;
            ViewImage(imagePath);
        }

        /// <summary>
        /// 查看大图（右键菜单）
        /// </summary>
        private void ViewImageMenuItem_Click(object sender, RoutedEventArgs e)
        {
            var menuItem = sender as MenuItem;
            var imagePath = menuItem?.Tag as string;
            ViewImage(imagePath);
        }

        /// <summary>
        /// 查看图片的通用方法
        /// </summary>
        private void ViewImage(string imagePath)
        {
            if (!string.IsNullOrEmpty(imagePath) && System.IO.File.Exists(imagePath))
            {
                try
                {
                    var imageWindow = new Window
                    {
                        Title = "图片预览",
                        Width = 800,
                        Height = 600,
                        WindowStartupLocation = WindowStartupLocation.CenterScreen,
                        Content = new ScrollViewer
                        {
                            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                            Content = new System.Windows.Controls.Image
                            {
                                Source = new System.Windows.Media.Imaging.BitmapImage(new Uri(imagePath)),
                                Stretch = System.Windows.Media.Stretch.None,
                                Margin = new Thickness(10)
                            }
                        }
                    };
                    
                    imageWindow.ShowDialog();
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"无法打开图片：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        /// <summary>
        /// 复制图片到剪贴板（右键菜单）
        /// </summary>
        private void CopyImageMenuItem_Click(object sender, RoutedEventArgs e)
        {
            var menuItem = sender as MenuItem;
            var imagePath = menuItem?.Tag as string;
            
            if (!string.IsNullOrEmpty(imagePath) && System.IO.File.Exists(imagePath))
            {
                try
                {
                    // 重试机制，防止剪贴板被占用
                    int retryCount = 3;
                    Exception lastException = null;
                    
                    for (int i = 0; i < retryCount; i++)
                    {
                        try
                        {
                            // 清空剪贴板
                            System.Windows.Clipboard.Clear();
                            System.Threading.Thread.Sleep(50);
                            
                            // 加载图片
                            var bitmap = new System.Windows.Media.Imaging.BitmapImage();
                            bitmap.BeginInit();
                            bitmap.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                            bitmap.UriSource = new Uri(imagePath);
                            bitmap.EndInit();
                            bitmap.Freeze(); // 冻结以允许跨线程访问
                            
                            // 设置到剪贴板
                            System.Windows.Clipboard.SetImage(bitmap);
                            
                            MessageBox.Show("图片已复制到剪贴板", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                            return;
                        }
                        catch (Exception ex)
                        {
                            lastException = ex;
                            if (i < retryCount - 1)
                            {
                                System.Threading.Thread.Sleep(100);
                            }
                        }
                    }
                    
                    // 如果重试都失败了
                    throw lastException;
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"复制图片失败：{ex.Message}\n\n可能剪贴板被其他程序占用，请稍后重试。", 
                        "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        /// <summary>
        /// 下载图片（另存为）（右键菜单）
        /// </summary>
        private void DownloadImageMenuItem_Click(object sender, RoutedEventArgs e)
        {
            var menuItem = sender as MenuItem;
            
            // 尝试从不同方式获取数据
            string sourcePath = null;
            string fileName = null;
            
            // 方式1：从Tag获取（可能是MultiBinding的字符串）
            var tagData = menuItem?.Tag as string;
            if (!string.IsNullOrEmpty(tagData) && tagData.Contains("|"))
            {
                var parts = tagData.Split('|');
                if (parts.Length == 2)
                {
                    sourcePath = parts[0];
                    fileName = parts[1];
                }
            }
            
            // 方式2：从DataContext获取（MessageAttachment对象）
            if (string.IsNullOrEmpty(sourcePath))
            {
                var attachment = menuItem?.DataContext as Models.MessageAttachment;
                if (attachment != null)
                {
                    sourcePath = attachment.FilePath;
                    fileName = attachment.FileName;
                }
            }
            
            if (!string.IsNullOrEmpty(sourcePath) && System.IO.File.Exists(sourcePath))
            {
                try
                {
                    var saveDialog = new Microsoft.Win32.SaveFileDialog
                    {
                        FileName = fileName ?? System.IO.Path.GetFileName(sourcePath),
                        Filter = "图片文件|*.jpg;*.jpeg;*.png;*.gif;*.bmp|所有文件|*.*",
                        Title = "保存图片"
                    };
                    
                    if (saveDialog.ShowDialog() == true)
                    {
                        System.IO.File.Copy(sourcePath, saveDialog.FileName, true);
                        MessageBox.Show($"图片已保存到：\n{saveDialog.FileName}", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"保存图片失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            else
            {
                MessageBox.Show("无法找到图片文件", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 打开文件位置（右键菜单）
        /// </summary>
        private void OpenImageLocationMenuItem_Click(object sender, RoutedEventArgs e)
        {
            var menuItem = sender as MenuItem;
            var imagePath = menuItem?.Tag as string;
            
            if (!string.IsNullOrEmpty(imagePath) && System.IO.File.Exists(imagePath))
            {
                try
                {
                    // 打开文件所在文件夹并选中该文件
                    System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{imagePath}\"");
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"无法打开文件位置：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        #region 多选导出功能

        /// <summary>
        /// 对话列表选择变化事件
        /// </summary>
        private void ConversationListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // ⭐⭐⭐ 切换对话时，如果目录面板是打开的，刷新目录
            if (e.AddedItems.Count > 0 && e.AddedItems[0] is Conversation newConversation)
            {
                if (TocPanel.Visibility == Visibility.Visible)
                {
                    GenerateTocItems();
                    System.Diagnostics.Debug.WriteLine($"✓ 已刷新对话 {newConversation.Title} 的目录");
                }
            }
        }

        /// <summary>
        /// 对话列表快捷键处理
        /// </summary>
        private void ConversationListBox_KeyDown(object sender, KeyEventArgs e)
        {
            // Ctrl+A: 全选
            if (e.Key == Key.A && Keyboard.Modifiers == ModifierKeys.Control)
            {
                ConversationListBox.SelectAll();
                e.Handled = true;
            }
            // ⭐ ESC: 取消全选
            else if (e.Key == Key.Escape)
            {
                if (ConversationListBox.SelectedItems.Count > 0)
                {
                    ConversationListBox.UnselectAll();
                    System.Diagnostics.Debug.WriteLine("✅ ESC 已取消全选");
                    e.Handled = true;
                }
            }
            // F2: 重命名当前选中的对话
            else if (e.Key == Key.F2)
            {
                var conversation = ConversationListBox.SelectedItem as Conversation;
                if (conversation == null) return;

                var dialog = new InputDialog("重命名对话", "请输入新的对话标题：", conversation.Title)
                {
                    Owner = this
                };
                if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.InputText))
                {
                    conversation.Title = dialog.InputText;
                    conversation.UpdatedAt = System.DateTime.Now;
                    _viewModel.SaveData();
                    
                    // ✅ 修复：Title属性已支持属性通知，UI会自动更新，无需刷新列表，避免任何可能的分组跳转
                    // 不再调用 RefreshConversations()，确保当前分组不会改变
                }
                e.Handled = true;
            }
            // 上下方向键: 切换对话
            else if (e.Key == Key.Up || e.Key == Key.Down)
            {
                int currentIndex = ConversationListBox.SelectedIndex;
                int newIndex = currentIndex;

                if (e.Key == Key.Up && currentIndex > 0)
                {
                    newIndex = currentIndex - 1;
                }
                else if (e.Key == Key.Down && currentIndex < ConversationListBox.Items.Count - 1)
                {
                    newIndex = currentIndex + 1;
                }

                if (newIndex != currentIndex)
                {
                    ConversationListBox.SelectedIndex = newIndex;
                    ConversationListBox.ScrollIntoView(ConversationListBox.SelectedItem);
                    
                    // 更新当前对话
                    _viewModel.CurrentConversation = ConversationListBox.SelectedItem as Conversation;
                }
                e.Handled = true;
            }
            // Delete: 删除选中的对话
            else if (e.Key == Key.Delete)
            {
                var selectedConversations = ConversationListBox.SelectedItems.Cast<Conversation>().ToList();
                if (selectedConversations.Count == 0) return;

                // 只弹一次确认框
                var result = MessageBox.Show(
                    $"确定要删除选中的 {selectedConversations.Count} 个对话吗？",
                    "确认删除",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (result == MessageBoxResult.Yes)
                {
                    // 批量删除，不重复弹窗
                    foreach (var conversation in selectedConversations)
                    {
                        _viewModel.DeleteConversationWithoutConfirm(conversation);
                    }
                    // 统一保存一次
                    _viewModel.SaveData();
                }
                e.Handled = true;
            }
        }

        #endregion

        #region 集成式分组管理

        /// <summary>
        /// 新增分组按钮点击
        /// </summary>
        private void AddGroupButton_Click(object sender, RoutedEventArgs e)
        {
            // 关闭ComboBox下拉框
            GroupComboBox.IsDropDownOpen = false;
            
            var dialog = new InputDialog("新建分组", "请输入分组名称：")
            {
                Owner = this
            };
            
            if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.InputText))
            {
                var group = new ConversationGroup
                {
                    Name = dialog.InputText.Trim()
                };

                _viewModel.AppData.Groups.Add(group);
                _viewModel.Groups.Add(group);
                _viewModel.SelectedGroup = group;
                _viewModel.SaveData();
                
                System.Diagnostics.Debug.WriteLine($"✅ 创建新分组：{group.Name}");
            }
        }

        // ═══════════════════════════════════════════════════════════
        // ⭐ 分组拖动排序相关
        // ═══════════════════════════════════════════════════════════
        private Point _groupDragStartPoint = new Point(double.MinValue, double.MinValue);
        private ConversationGroup _draggedGroup;
        private ComboBoxItem _currentDragOverItem;
        private ComboBoxItem _groupDragSourceItem;  // ⭐ 记录鼠标按下时的分组项
        private bool _isDeleteButtonClicked = false;  // 标记是否点击了删除按钮
        private bool _isGroupDragging = false;  // 标记是否正在拖动分组
        private bool _dropAtBottom = false;     // 标记是否放在目标项下方
        
        /// <summary>
        /// ⭐ 分组下拉框关闭事件 - 如果正在拖动则重新打开
        /// </summary>
        private void GroupComboBox_DropDownClosed(object sender, EventArgs e)
        {
            if (_isGroupDragging)
            {
                // ⭐ 正在拖动时，延迟重新打开下拉框
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_isGroupDragging)
                    {
                        GroupComboBox.IsDropDownOpen = true;
                        System.Diagnostics.Debug.WriteLine("🔓 拖动期间重新打开下拉框");
                    }
                }), System.Windows.Threading.DispatcherPriority.Input);
            }
        }
        
        /// <summary>
        /// ⭐ 分组项 - 鼠标按下
        /// </summary>
        private void GroupComboBoxItem_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // ⭐ 检查点击的是否是删除按钮 - 如果是，禁止拖动
            var source = e.OriginalSource as DependencyObject;
            while (source != null)
            {
                if (source is Button button)
                {
                    // 点击的是按钮，设置无效的拖动起点，禁止拖动
                    _groupDragStartPoint = new Point(double.MinValue, double.MinValue);
                    _groupDragSourceItem = null;
                    _isDeleteButtonClicked = true;
                    System.Diagnostics.Debug.WriteLine("🔼 点击的是删除按钮，禁止拖动");
                    return;
                }
                source = VisualTreeHelper.GetParent(source);
            }
            
            _isDeleteButtonClicked = false;
            _groupDragStartPoint = e.GetPosition(null);
            _groupDragSourceItem = sender as ComboBoxItem;  // ⭐ 记住按下的分组项
            
            // ⭐ 如果点击的是默认分组，立即设为无效，禁止拖动
            var group = _groupDragSourceItem?.Content as ConversationGroup;
            if (group != null && group.Name == "默认分组")
            {
                _groupDragStartPoint = new Point(double.MinValue, double.MinValue);
                _groupDragSourceItem = null;
                System.Diagnostics.Debug.WriteLine("🔒 默认分组不能拖动");
            }
        }
        
        /// <summary>
        /// ⭐ 分组项 - 鼠标移动（开始拖动）
        /// </summary>
        private void GroupComboBoxItem_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            // ⭐ 如果点击的是删除按钮，或拖动起点无效，或没有记录源分组项，不启动拖动
            if (_isDeleteButtonClicked || _groupDragStartPoint.X == double.MinValue || _groupDragSourceItem == null)
            {
                return;
            }
            
            // ⭐ 确保只能拖动最初点击的分组项（防止鼠标移动到其他项上时触发那个项的拖动）
            var currentItem = sender as ComboBoxItem;
            if (currentItem != _groupDragSourceItem)
            {
                return;
            }
            
            if (e.LeftButton == MouseButtonState.Pressed && !_isGroupDragging)
            {
                Point currentPosition = e.GetPosition(null);
                Vector diff = _groupDragStartPoint - currentPosition;
                
                // 检查是否移动足够远以启动拖放
                if (Math.Abs(diff.X) > SystemParameters.MinimumHorizontalDragDistance ||
                    Math.Abs(diff.Y) > SystemParameters.MinimumVerticalDragDistance)
                {
                    _draggedGroup = _groupDragSourceItem.Content as ConversationGroup;
                    if (_draggedGroup != null)
                    {
                        // ⭐ 先标记开始拖动（在 DoDragDrop 之前！）
                        _isGroupDragging = true;
                        System.Diagnostics.Debug.WriteLine($"🔄 开始拖动分组：{_draggedGroup.Name}");
                        
                        // ⭐ 确保下拉框打开
                        GroupComboBox.IsDropDownOpen = true;
                        
                        try
                        {
                            // ⭐ 捕获鼠标
                            _groupDragSourceItem.CaptureMouse();
                            
                            DragDrop.DoDragDrop(_groupDragSourceItem, _draggedGroup, DragDropEffects.Move);
                        }
                        catch (System.Runtime.InteropServices.COMException ex)
                        {
                            // ⭐ 捕获拖放期间的 COM 异常
                            System.Diagnostics.Debug.WriteLine($"⚠️ 拖放操作被中断: {ex.Message}");
                        }
                        finally
                        {
                            // ⭐ 释放鼠标捕获
                            try { _groupDragSourceItem.ReleaseMouseCapture(); } catch { }
                            
                            // ⭐ 拖动结束（延迟一帧清除标志，确保 DropDownClosed 事件能正确处理）
                            Dispatcher.BeginInvoke(new Action(() =>
                            {
                                _isGroupDragging = false;
                                _draggedGroup = null;
                                _groupDragStartPoint = new Point(double.MinValue, double.MinValue);
                                _groupDragSourceItem = null;
                                System.Diagnostics.Debug.WriteLine("✓ 分组拖动结束");
                            }), System.Windows.Threading.DispatcherPriority.Background);
                        }
                    }
                }
            }
        }
        
        /// <summary>
        /// ⭐ 分组项 - 拖动悬停（判断上半部分/下半部分）
        /// </summary>
        private void GroupComboBoxItem_DragOver(object sender, DragEventArgs e)
        {
            e.Handled = true;
            
            var comboBoxItem = sender as ComboBoxItem;
            if (comboBoxItem == null) return;
            
            var targetGroup = comboBoxItem.Content as ConversationGroup;
            
            // ⭐ 默认分组不显示任何拖放指示线 - 默认分组始终固定在首位
            if (targetGroup != null && targetGroup.Name == "默认分组")
            {
                // 不允许放到默认分组位置（上半部分和下半部分都不行）
                e.Effects = DragDropEffects.None;
                HideAllGroupDropIndicators();
                _currentDragOverItem = null;
                return;
            }
            
            e.Effects = DragDropEffects.Move;
            
            // 获取鼠标在当前项中的位置
            Point position = e.GetPosition(comboBoxItem);
            double itemHeight = comboBoxItem.ActualHeight;
            bool isBottomHalf = position.Y > itemHeight / 2;
            
            // 如果是同一个项且位置没变，不需要更新
            if (comboBoxItem == _currentDragOverItem && _dropAtBottom == isBottomHalf)
                return;
            
            // 隐藏之前的指示线
            if (_currentDragOverItem != null)
            {
                var prevTop = FindVisualChild<Border>(_currentDragOverItem, "GroupDropIndicatorTop");
                var prevBottom = FindVisualChild<Border>(_currentDragOverItem, "GroupDropIndicatorBottom");
                if (prevTop != null) prevTop.Visibility = Visibility.Collapsed;
                if (prevBottom != null) prevBottom.Visibility = Visibility.Collapsed;
            }
            
            // 更新当前状态
            _currentDragOverItem = comboBoxItem;
            _dropAtBottom = isBottomHalf;
            
            // 显示对应位置的指示线
            var indicatorTop = FindVisualChild<Border>(comboBoxItem, "GroupDropIndicatorTop");
            var indicatorBottom = FindVisualChild<Border>(comboBoxItem, "GroupDropIndicatorBottom");
            
            if (isBottomHalf)
            {
                if (indicatorTop != null) indicatorTop.Visibility = Visibility.Collapsed;
                if (indicatorBottom != null) indicatorBottom.Visibility = Visibility.Visible;
            }
            else
            {
                if (indicatorTop != null) indicatorTop.Visibility = Visibility.Visible;
                if (indicatorBottom != null) indicatorBottom.Visibility = Visibility.Collapsed;
            }
        }
        
        /// <summary>
        /// ⭐ 分组项 - 拖动离开
        /// </summary>
        private void GroupComboBoxItem_DragLeave(object sender, DragEventArgs e)
        {
            var comboBoxItem = sender as ComboBoxItem;
            if (comboBoxItem != null)
            {
                var indicatorTop = FindVisualChild<Border>(comboBoxItem, "GroupDropIndicatorTop");
                var indicatorBottom = FindVisualChild<Border>(comboBoxItem, "GroupDropIndicatorBottom");
                if (indicatorTop != null) indicatorTop.Visibility = Visibility.Collapsed;
                if (indicatorBottom != null) indicatorBottom.Visibility = Visibility.Collapsed;
            }
            _currentDragOverItem = null;
        }
        
        /// <summary>
        /// ⭐ 分组项 - 放下（完成排序）
        /// </summary>
        private void GroupComboBoxItem_Drop(object sender, DragEventArgs e)
        {
            // 隐藏所有指示线
            HideAllGroupDropIndicators();
            
            if (_draggedGroup == null) return;
            
            var comboBoxItem = sender as ComboBoxItem;
            if (comboBoxItem != null)
            {
                var targetGroup = comboBoxItem.Content as ConversationGroup;
                if (targetGroup != null && targetGroup != _draggedGroup)
                {
                    int draggedIndex = _viewModel.Groups.IndexOf(_draggedGroup);
                    int targetIndex = _viewModel.Groups.IndexOf(targetGroup);
                    
                    // ⭐ 根据放置位置调整目标索引
                    // 如果放在下半部分，插入到目标之后
                    if (_dropAtBottom)
                    {
                        targetIndex++;
                    }
                    
                    // 如果从上往下拖，需要减1（因为移除后索引会变）
                    if (draggedIndex < targetIndex)
                    {
                        targetIndex--;
                    }
                    
                    // ⭐ 确保不会放到默认分组前面（默认分组应始终在位置0）
                    // 查找默认分组的位置
                    int defaultGroupIndex = -1;
                    for (int i = 0; i < _viewModel.Groups.Count; i++)
                    {
                        if (_viewModel.Groups[i].Name == "默认分组")
                        {
                            defaultGroupIndex = i;
                            break;
                        }
                    }
                    
                    // 如果默认分组在位置0，且目标位置是0，则调整为1
                    if (defaultGroupIndex == 0 && targetIndex == 0)
                    {
                        targetIndex = 1;
                        System.Diagnostics.Debug.WriteLine("🔒 默认分组固定在首位，调整目标位置为 1");
                    }
                    
                    // 确保索引有效
                    targetIndex = Math.Max(0, Math.Min(targetIndex, _viewModel.Groups.Count - 1));
                    
                    if (draggedIndex != targetIndex)
                    {
                        // 移动分组
                        _viewModel.Groups.RemoveAt(draggedIndex);
                        _viewModel.Groups.Insert(targetIndex, _draggedGroup);
                        
                        // 更新所有分组的 SortOrder
                        for (int i = 0; i < _viewModel.Groups.Count; i++)
                        {
                            _viewModel.Groups[i].SortOrder = i;
                        }
                        
                        // 保存
                        _viewModel.SaveData();
                        
                        System.Diagnostics.Debug.WriteLine($"✅ 分组已移动：{_draggedGroup.Name} → 位置 {targetIndex}");
                    }
                }
            }
            
            _currentDragOverItem = null;
            _dropAtBottom = false;
            _draggedGroup = null;
        }
        
        /// <summary>
        /// ⭐ 创建主题化按钮
        /// </summary>
        private Button CreateThemedButton(string text, Color bgColor, Color textColor)
        {
            var button = new Button
            {
                Height = 38,
                FontSize = 13,
                FontWeight = FontWeights.Medium,
                Cursor = Cursors.Hand,
                Background = new SolidColorBrush(bgColor),
                Foreground = new SolidColorBrush(textColor),
                BorderThickness = new Thickness(0)
            };
            
            // 创建圆角模板
            var template = new ControlTemplate(typeof(Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            borderFactory.SetValue(Border.PaddingProperty, new Thickness(16, 8, 16, 8));
            
            var contentFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            contentFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            contentFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(contentFactory);
            
            template.VisualTree = borderFactory;
            button.Template = template;
            button.Content = text;
            
            // 悬停效果
            button.MouseEnter += (s, e) => button.Opacity = 0.85;
            button.MouseLeave += (s, e) => button.Opacity = 1;
            
            return button;
        }
        
        /// <summary>
        /// 隐藏所有分组拖放指示线
        /// </summary>
        private void HideAllGroupDropIndicators()
        {
            try
            {
                // 遍历所有 ComboBoxItem 隐藏指示线
                foreach (var item in GroupComboBox.Items)
                {
                    var container = GroupComboBox.ItemContainerGenerator.ContainerFromItem(item) as ComboBoxItem;
                    if (container != null)
                    {
                        var indicatorTop = FindVisualChild<Border>(container, "GroupDropIndicatorTop");
                        var indicatorBottom = FindVisualChild<Border>(container, "GroupDropIndicatorBottom");
                        if (indicatorTop != null) indicatorTop.Visibility = Visibility.Collapsed;
                        if (indicatorBottom != null) indicatorBottom.Visibility = Visibility.Collapsed;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 隐藏指示线失败: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 查找可视化子元素（按名称）
        /// </summary>
        private T FindVisualChild<T>(DependencyObject parent, string name) where T : FrameworkElement
        {
            if (parent == null) return null;
            
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T element && element.Name == name)
                    return element;
                
                var result = FindVisualChild<T>(child, name);
                if (result != null)
                    return result;
            }
            return null;
        }
        
        /// <summary>
        /// 查找可视化子元素（按类型）
        /// </summary>
        private T FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null) return null;
            
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T typedChild)
                    return typedChild;
                
                var result = FindVisualChild<T>(child);
                if (result != null)
                    return result;
            }
            return null;
        }
        
        /// <summary>
        /// 设置所有 Border 的背景色（递归）
        /// </summary>
        private void SetAllBordersBackground(DependencyObject parent, Brush background, Brush borderBrush)
        {
            if (parent == null) return;
            
            if (parent is Border border)
            {
                border.Background = background;
                border.BorderBrush = borderBrush;
            }
            
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                SetAllBordersBackground(child, background, borderBrush);
            }
        }

        /// <summary>
        /// ⭐ 右键菜单 - 重命名分组
        /// </summary>
        private void RenameGroupMenuItem_Click(object sender, RoutedEventArgs e)
        {
            var menuItem = sender as MenuItem;
            var group = menuItem?.Tag as ConversationGroup;
            
            if (group != null)
            {
                RenameGroup(group);
            }
        }
        
        /// <summary>
        /// ⭐ 右键菜单 - 删除分组
        /// </summary>
        private void DeleteGroupMenuItem_Click(object sender, RoutedEventArgs e)
        {
            var menuItem = sender as MenuItem;
            var group = menuItem?.Tag as ConversationGroup;
            
            if (group != null)
            {
                DeleteGroup(group);
            }
        }
        
        /// <summary>
        /// ⭐ F2 快捷键 - 重命名分组
        /// </summary>
        private void GroupComboBoxItem_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.F2)
            {
                var comboBoxItem = sender as ComboBoxItem;
                var group = comboBoxItem?.Content as ConversationGroup;
                
                if (group != null)
                {
                    e.Handled = true;
                    RenameGroup(group);
                }
            }
        }
        
        /// <summary>
        /// ⭐ 重命名分组（核心方法）
        /// </summary>
        private void RenameGroup(ConversationGroup group)
        {
            if (group == null) return;
            
            // 关闭下拉框
            GroupComboBox.IsDropDownOpen = false;
            
            var dialog = new InputDialog("重命名分组", "请输入新的分组名称：", group.Name)
            {
                Owner = this
            };
            
            if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.InputText))
            {
                var newName = dialog.InputText.Trim();
                
                // 检查名称是否重复
                if (_viewModel.Groups.Any(g => g.Id != group.Id && g.Name == newName))
                {
                    MessageBox.Show($"已存在名为 '{newName}' 的分组，请使用其他名称。", "提示", 
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                
                // ⭐ 设置新名称（ConversationGroup.Name 现在支持属性通知，UI 会自动更新）
                group.Name = newName;
                _viewModel.SaveData();
                
                // ⭐ 强制刷新 ComboBox 选中项显示（解决下拉框关闭后显示不更新的问题）
                var selectedGroup = _viewModel.SelectedGroup;
                if (selectedGroup == group)
                {
                    _viewModel.SelectedGroup = null;
                    _viewModel.SelectedGroup = selectedGroup;
                }
                
                System.Diagnostics.Debug.WriteLine($"✅ 分组已重命名为：{newName}");
            }
        }
        
        /// <summary>
        /// ⭐ 删除分组（核心方法，调用美化对话框）
        /// </summary>
        private void DeleteGroup(ConversationGroup group)
        {
            // 统一调用美化的删除对话框
            ShowDeleteGroupDialog(group);
        }

        /// <summary>
        /// 删除按钮 - PreviewMouseDown（阻止事件冒泡到 ComboBoxItem）
        /// </summary>
        private void DeleteGroupButton_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            // ⭐ 设置标志，防止触发拖动
            _isDeleteButtonClicked = true;
            _groupDragStartPoint = new Point(double.MinValue, double.MinValue);
            _groupDragSourceItem = null;
            System.Diagnostics.Debug.WriteLine("🔘 删除按钮 PreviewMouseDown - 阻止拖动");
            // 不设置 e.Handled = true，让 Click 事件可以正常触发
        }
        
        /// <summary>
        /// 删除分组按钮点击（× 按钮）
        /// </summary>
        private void DeleteGroupButton_Click(object sender, RoutedEventArgs e)
        {
            System.Diagnostics.Debug.WriteLine("🗑️ 删除分组按钮被点击！");
            
            // 阻止事件冒泡到 ComboBox
            e.Handled = true;
            
            // ⭐ 重置拖动相关状态
            _isDeleteButtonClicked = false;
            _groupDragStartPoint = new Point(double.MinValue, double.MinValue);
            _groupDragSourceItem = null;
            _isGroupDragging = false;
            _draggedGroup = null;
            
            var button = sender as Button;
            var group = button?.Tag as ConversationGroup;
            
            if (group == null)
            {
                System.Diagnostics.Debug.WriteLine("❌ 获取分组失败，Tag 为空");
                return;
            }
            
            // ⭐ 保存分组引用（避免闭包问题）
            var groupToDelete = group;
            System.Diagnostics.Debug.WriteLine($"🗑️ 准备删除分组：{groupToDelete.Name} (Id: {groupToDelete.Id})");
            
            // 关闭下拉框后再执行删除
            GroupComboBox.IsDropDownOpen = false;
            
            // ⭐ 使用更高的调度优先级，确保对话框显示
            Dispatcher.BeginInvoke(new Action(() =>
            {
                try
                {
                    System.Diagnostics.Debug.WriteLine($"🗑️ 开始显示删除对话框：{groupToDelete.Name}");
                    ShowDeleteGroupDialog(groupToDelete);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"❌ 显示删除对话框失败：{ex.Message}");
                    MessageBox.Show($"删除操作失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }), System.Windows.Threading.DispatcherPriority.Normal);
        }
        
        /// <summary>
        /// ⭐ 显示删除分组对话框（适应主题）
        /// </summary>
        private void ShowDeleteGroupDialog(ConversationGroup group)
        {
            if (group == null || _viewModel.Groups.Count <= 1)
            {
                MessageBox.Show("至少需要保留一个分组！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 检查该分组下是否有对话
            var conversationsInGroup = _viewModel.AppData.Conversations
                .Where(c => c.GroupId == group.Id)
                .ToList();

            if (conversationsInGroup.Count > 0)
            {
                // ⭐ 检测当前主题
                bool isDarkMode = Helpers.ThemeManager.IsSystemDarkMode();
                if (_viewModel.AppData?.TraySettings?.ThemeMode == 1) isDarkMode = true;
                else if (_viewModel.AppData?.TraySettings?.ThemeMode == 0) isDarkMode = false;
                
                // ⭐ 主题颜色
                var bgColor = isDarkMode ? Color.FromRgb(30, 32, 38) : Color.FromRgb(255, 255, 255);
                var textColor = isDarkMode ? Color.FromRgb(230, 230, 235) : Color.FromRgb(33, 33, 33);
                var textSecondaryColor = isDarkMode ? Color.FromRgb(160, 165, 180) : Color.FromRgb(100, 100, 100);
                var borderColor = isDarkMode ? Color.FromRgb(60, 65, 75) : Color.FromRgb(220, 220, 220);
                var inputBgColor = isDarkMode ? Color.FromRgb(40, 42, 50) : Color.FromRgb(248, 248, 250);
                var accentColor = Color.FromRgb(99, 102, 241);  // 主题紫色
                var dangerColor = Color.FromRgb(239, 68, 68);   // 危险红色
                
                System.Diagnostics.Debug.WriteLine($"🎨 创建删除对话框 - 主题: {(isDarkMode ? "暗夜" : "明亮")}");
                
                // 创建自定义对话框
                var dialog = new Window
                {
                    Title = "删除分组",
                    Width = 450,
                    Height = 320,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Owner = this,
                    ResizeMode = ResizeMode.NoResize,
                    WindowStyle = WindowStyle.None,
                    AllowsTransparency = true,
                    Background = System.Windows.Media.Brushes.Transparent,
                    Topmost = true,  // ⭐ 确保对话框在最前面
                    ShowInTaskbar = false
                };
                
                // 外层 Border（圆角 + 阴影）
                var outerBorder = new Border
                {
                    Background = new SolidColorBrush(bgColor),
                    CornerRadius = new CornerRadius(12),
                    BorderBrush = new SolidColorBrush(borderColor),
                    BorderThickness = new Thickness(1),
                    Margin = new Thickness(10),
                    Effect = new System.Windows.Media.Effects.DropShadowEffect
                    {
                        Color = Colors.Black,
                        BlurRadius = 20,
                        ShadowDepth = 0,
                        Opacity = isDarkMode ? 0.5 : 0.15
                    }
                };

                var mainPanel = new StackPanel { Margin = new Thickness(24) };

                // 标题栏（带关闭按钮）
                var titleBar = new Grid { Margin = new Thickness(0, 0, 0, 16) };
                titleBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                titleBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                
                var titleText = new TextBlock
                {
                    Text = $"🗑️ 删除分组「{group.Name}」",
                    FontSize = 18,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(textColor),
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(titleText, 0);
                titleBar.Children.Add(titleText);
                
                var closeBtn = new Button
                {
                    Content = "✕",
                    Width = 32,
                    Height = 32,
                    FontSize = 14,
                    Background = System.Windows.Media.Brushes.Transparent,
                    Foreground = new SolidColorBrush(textSecondaryColor),
                    BorderThickness = new Thickness(0),
                    Cursor = Cursors.Hand
                };
                closeBtn.Click += (s, args) => dialog.Close();
                Grid.SetColumn(closeBtn, 1);
                titleBar.Children.Add(closeBtn);
                mainPanel.Children.Add(titleBar);

                // 提示信息（带图标）
                var infoPanel = new Border
                {
                    Background = new SolidColorBrush(isDarkMode ? Color.FromArgb(30, 239, 68, 68) : Color.FromArgb(20, 239, 68, 68)),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(60, 239, 68, 68)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(12),
                    Margin = new Thickness(0, 0, 0, 20)
                };
                var infoText = new TextBlock
                {
                    Text = $"⚠️ 该分组下有 {conversationsInGroup.Count} 个对话，请选择处理方式：",
                    FontSize = 13,
                    Foreground = new SolidColorBrush(isDarkMode ? Color.FromRgb(255, 180, 180) : Color.FromRgb(180, 50, 50)),
                    TextWrapping = TextWrapping.Wrap
                };
                infoPanel.Child = infoText;
                mainPanel.Children.Add(infoPanel);

                // 选择目标分组
                var targetGroupPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 24) };
                var targetGroupLabel = new TextBlock
                {
                    Text = "移动对话到其他分组：",
                    FontSize = 13,
                    Foreground = new SolidColorBrush(textSecondaryColor),
                    Margin = new Thickness(0, 0, 0, 8)
                };
                targetGroupPanel.Children.Add(targetGroupLabel);

                var comboBorder = new Border
                {
                    Background = new SolidColorBrush(inputBgColor),
                    BorderBrush = new SolidColorBrush(borderColor),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8)
                };
                var targetGroupCombo = new ComboBox
                {
                    ItemsSource = _viewModel.Groups.Where(g => g.Id != group.Id).ToList(),
                    SelectedIndex = 0,
                    Height = 40,
                    FontSize = 14,
                    Padding = new Thickness(12, 8, 12, 8),
                    Foreground = new SolidColorBrush(textColor),
                    Background = new SolidColorBrush(inputBgColor),
                    BorderThickness = new Thickness(0)
                };
                
                // ⭐ 使用 ItemTemplate 替代 DisplayMemberPath，确保文字颜色正确
                var itemTemplate = new DataTemplate();
                var textBlockFactory = new FrameworkElementFactory(typeof(TextBlock));
                textBlockFactory.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Name"));
                textBlockFactory.SetValue(TextBlock.ForegroundProperty, new SolidColorBrush(textColor));
                textBlockFactory.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
                itemTemplate.VisualTree = textBlockFactory;
                targetGroupCombo.ItemTemplate = itemTemplate;
                
                // ⭐ 设置下拉框背景色
                var popupBgColor = isDarkMode ? Color.FromRgb(35, 38, 45) : Color.FromRgb(255, 255, 255);
                var popupBorderColor = isDarkMode ? Color.FromRgb(55, 60, 70) : Color.FromRgb(200, 200, 200);
                
                // ⭐ 设置系统颜色资源（确保未展开时选中项和下拉列表都显示正确）
                targetGroupCombo.Resources[SystemColors.ControlBrushKey] = new SolidColorBrush(inputBgColor);
                targetGroupCombo.Resources[SystemColors.ControlTextBrushKey] = new SolidColorBrush(textColor);
                targetGroupCombo.Resources[SystemColors.WindowBrushKey] = new SolidColorBrush(popupBgColor);
                targetGroupCombo.Resources[SystemColors.WindowTextBrushKey] = new SolidColorBrush(textColor);
                targetGroupCombo.Resources[SystemColors.HighlightBrushKey] = new SolidColorBrush(isDarkMode ? Color.FromRgb(70, 75, 95) : Color.FromRgb(210, 215, 230));
                targetGroupCombo.Resources[SystemColors.HighlightTextBrushKey] = new SolidColorBrush(textColor);
                
                // ⭐ 设置 ComboBox 下拉项的样式（自适应主题）
                var itemContainerStyle = new Style(typeof(ComboBoxItem));
                itemContainerStyle.Setters.Add(new Setter(ComboBoxItem.ForegroundProperty, new SolidColorBrush(textColor)));
                itemContainerStyle.Setters.Add(new Setter(ComboBoxItem.BackgroundProperty, new SolidColorBrush(popupBgColor)));
                itemContainerStyle.Setters.Add(new Setter(ComboBoxItem.PaddingProperty, new Thickness(12, 8, 12, 8)));
                
                // 悬停效果
                var hoverTrigger = new Trigger { Property = ComboBoxItem.IsMouseOverProperty, Value = true };
                hoverTrigger.Setters.Add(new Setter(ComboBoxItem.BackgroundProperty, 
                    new SolidColorBrush(isDarkMode ? Color.FromRgb(60, 65, 80) : Color.FromRgb(230, 232, 240))));
                itemContainerStyle.Triggers.Add(hoverTrigger);
                
                // 选中效果
                var selectedTrigger = new Trigger { Property = ComboBoxItem.IsSelectedProperty, Value = true };
                selectedTrigger.Setters.Add(new Setter(ComboBoxItem.BackgroundProperty, 
                    new SolidColorBrush(isDarkMode ? Color.FromRgb(70, 75, 95) : Color.FromRgb(210, 215, 230))));
                itemContainerStyle.Triggers.Add(selectedTrigger);
                
                targetGroupCombo.ItemContainerStyle = itemContainerStyle;
                
                // ⭐ 监听下拉框打开事件，遍历并设置所有 Border 的背景色
                targetGroupCombo.DropDownOpened += (s, args) =>
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        // 查找并设置 Popup 内所有 Border 的背景
                        var popup = FindVisualChild<System.Windows.Controls.Primitives.Popup>(targetGroupCombo);
                        if (popup?.Child != null)
                        {
                            SetAllBordersBackground(popup.Child, new SolidColorBrush(popupBgColor), new SolidColorBrush(popupBorderColor));
                        }
                    }), System.Windows.Threading.DispatcherPriority.Render);
                };
                
                // ⭐ 强制设置 ComboBox 的文字颜色（选中项显示区域）
                targetGroupCombo.Foreground = new SolidColorBrush(textColor);
                
                // ⭐ 为 ComboBox 创建自定义模板，确保选中项文字颜色正确（参考 GroupComboBox 的实现）
                var comboTemplate = new ControlTemplate(typeof(ComboBox));
                var gridFactory = new FrameworkElementFactory(typeof(Grid));
                
                // ToggleButton - 用于打开下拉框
                var toggleFactory = new FrameworkElementFactory(typeof(System.Windows.Controls.Primitives.ToggleButton));
                toggleFactory.SetValue(System.Windows.Controls.Primitives.ToggleButton.FocusableProperty, false);
                toggleFactory.SetBinding(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, 
                    new System.Windows.Data.Binding("IsDropDownOpen") 
                    { 
                        RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent),
                        Mode = System.Windows.Data.BindingMode.TwoWay
                    });
                toggleFactory.SetValue(System.Windows.Controls.Primitives.ToggleButton.BackgroundProperty, new SolidColorBrush(inputBgColor));
                toggleFactory.SetValue(System.Windows.Controls.Primitives.ToggleButton.BorderThicknessProperty, new Thickness(0));
                
                // ToggleButton 内部模板
                var toggleTemplate = new ControlTemplate(typeof(System.Windows.Controls.Primitives.ToggleButton));
                var toggleBorderFactory = new FrameworkElementFactory(typeof(Border));
                toggleBorderFactory.SetValue(Border.BackgroundProperty, new SolidColorBrush(inputBgColor));
                toggleBorderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
                
                var toggleGridFactory = new FrameworkElementFactory(typeof(Grid));
                toggleGridFactory.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
                
                // 下拉箭头
                var arrowFactory = new FrameworkElementFactory(typeof(System.Windows.Shapes.Path));
                arrowFactory.SetValue(System.Windows.Shapes.Path.DataProperty, Geometry.Parse("M 0 0 L 4 4 L 8 0 Z"));
                arrowFactory.SetValue(System.Windows.Shapes.Path.FillProperty, new SolidColorBrush(textColor));
                arrowFactory.SetValue(System.Windows.Shapes.Path.HorizontalAlignmentProperty, HorizontalAlignment.Right);
                arrowFactory.SetValue(System.Windows.Shapes.Path.VerticalAlignmentProperty, VerticalAlignment.Center);
                arrowFactory.SetValue(System.Windows.Shapes.Path.MarginProperty, new Thickness(0, 0, 10, 0));
                toggleGridFactory.AppendChild(arrowFactory);
                
                toggleBorderFactory.AppendChild(toggleGridFactory);
                toggleTemplate.VisualTree = toggleBorderFactory;
                toggleFactory.SetValue(System.Windows.Controls.Primitives.ToggleButton.TemplateProperty, toggleTemplate);
                
                gridFactory.AppendChild(toggleFactory);
                
                // ⭐ 关键：使用 TextBlock 显示选中项，明确设置文字颜色
                var contentTextFactory = new FrameworkElementFactory(typeof(TextBlock));
                contentTextFactory.SetValue(TextBlock.IsHitTestVisibleProperty, false);
                contentTextFactory.SetBinding(TextBlock.TextProperty, 
                    new System.Windows.Data.Binding("SelectedItem.Name") 
                    { 
                        RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
                    });
                contentTextFactory.SetValue(TextBlock.ForegroundProperty, new SolidColorBrush(textColor));
                contentTextFactory.SetValue(TextBlock.VerticalAlignmentProperty, VerticalAlignment.Center);
                contentTextFactory.SetValue(TextBlock.MarginProperty, new Thickness(12, 0, 30, 0));
                contentTextFactory.SetValue(TextBlock.FontSizeProperty, 14.0);
                gridFactory.AppendChild(contentTextFactory);
                
                // Popup - 下拉列表（带丝滑展开动画）
                var popupFactory = new FrameworkElementFactory(typeof(System.Windows.Controls.Primitives.Popup));
                popupFactory.SetValue(System.Windows.Controls.Primitives.Popup.PlacementProperty, System.Windows.Controls.Primitives.PlacementMode.Bottom);
                popupFactory.SetBinding(System.Windows.Controls.Primitives.Popup.IsOpenProperty,
                    new System.Windows.Data.Binding("IsDropDownOpen") 
                    { 
                        RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
                    });
                popupFactory.SetValue(System.Windows.Controls.Primitives.Popup.AllowsTransparencyProperty, true);
                popupFactory.SetValue(System.Windows.Controls.Primitives.Popup.PopupAnimationProperty, System.Windows.Controls.Primitives.PopupAnimation.Slide);  // ⭐ 丝滑展开动画
                
                var popupBorderFactory = new FrameworkElementFactory(typeof(Border));
                popupBorderFactory.SetValue(Border.BackgroundProperty, new SolidColorBrush(popupBgColor));
                popupBorderFactory.SetValue(Border.BorderBrushProperty, new SolidColorBrush(popupBorderColor));
                popupBorderFactory.SetValue(Border.BorderThicknessProperty, new Thickness(1));
                popupBorderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
                popupBorderFactory.SetValue(Border.MarginProperty, new Thickness(0, 4, 0, 0));
                popupBorderFactory.SetValue(Border.PaddingProperty, new Thickness(4));
                popupBorderFactory.SetBinding(Border.MinWidthProperty,
                    new System.Windows.Data.Binding("ActualWidth") 
                    { 
                        RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)
                    });
                
                var scrollFactory = new FrameworkElementFactory(typeof(ScrollViewer));
                scrollFactory.SetValue(ScrollViewer.MaxHeightProperty, 200.0);
                
                var itemsPresenterFactory = new FrameworkElementFactory(typeof(ItemsPresenter));
                scrollFactory.AppendChild(itemsPresenterFactory);
                popupBorderFactory.AppendChild(scrollFactory);
                popupFactory.AppendChild(popupBorderFactory);
                gridFactory.AppendChild(popupFactory);
                
                comboTemplate.VisualTree = gridFactory;
                targetGroupCombo.Template = comboTemplate;
                
                comboBorder.Child = targetGroupCombo;
                targetGroupPanel.Children.Add(comboBorder);
                mainPanel.Children.Add(targetGroupPanel);

                // 按钮区域
                var buttonPanel = new Grid { Margin = new Thickness(0, 8, 0, 0) };
                buttonPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                buttonPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                buttonPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                // 移动按钮（主色调）
                var moveButton = CreateThemedButton("📦 移动对话", accentColor, Colors.White);
                moveButton.Click += (s, args) =>
                {
                    dialog.DialogResult = true;
                    dialog.Tag = targetGroupCombo.SelectedItem;
                };
                Grid.SetColumn(moveButton, 0);
                buttonPanel.Children.Add(moveButton);

                // 删除按钮（危险色）
                var deleteButton = CreateThemedButton("🗑️ 删除对话", dangerColor, Colors.White);
                deleteButton.Margin = new Thickness(8, 0, 8, 0);
                deleteButton.Click += (s, args) =>
                {
                    var confirmResult = MessageBox.Show(
                        $"确定要删除该分组及其下的 {conversationsInGroup.Count} 个对话吗？\n\n此操作不可恢复！",
                        "⚠️ 确认删除",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning);

                    if (confirmResult == MessageBoxResult.Yes)
                    {
                        dialog.DialogResult = false;
                        dialog.Tag = "DELETE";
                        dialog.Close();
                    }
                };
                Grid.SetColumn(deleteButton, 1);
                buttonPanel.Children.Add(deleteButton);

                // 取消按钮（次要色）
                var cancelButton = CreateThemedButton("取消", isDarkMode ? Color.FromRgb(55, 60, 70) : Color.FromRgb(230, 230, 235), textColor);
                cancelButton.Click += (s, args) => dialog.Close();
                Grid.SetColumn(cancelButton, 2);
                buttonPanel.Children.Add(cancelButton);

                mainPanel.Children.Add(buttonPanel);
                outerBorder.Child = mainPanel;
                dialog.Content = outerBorder;
                
                // 允许拖动窗口
                outerBorder.MouseLeftButtonDown += (s, args) => { try { dialog.DragMove(); } catch { } };

                System.Diagnostics.Debug.WriteLine($"📋 对话框已构建，准备显示...");
                System.Diagnostics.Debug.WriteLine($"📋 对话框大小: {dialog.Width}x{dialog.Height}");
                System.Diagnostics.Debug.WriteLine($"📋 Owner: {dialog.Owner?.GetType().Name}");
                
                var result = dialog.ShowDialog();
                
                System.Diagnostics.Debug.WriteLine($"📋 对话框已关闭，结果: {result}, Tag: {dialog.Tag}");

                if (result == true)
                {
                    // 移动对话到目标分组
                    var targetGroup = dialog.Tag as ConversationGroup;
                    if (targetGroup != null)
                    {
                        foreach (var conv in conversationsInGroup)
                        {
                            conv.GroupId = targetGroup.Id;
                        }

                        _viewModel.AppData.Groups.Remove(group);
                        _viewModel.Groups.Remove(group);
                        _viewModel.SelectedGroup = targetGroup;
                        _viewModel.SaveData();

                        System.Diagnostics.Debug.WriteLine($"✅ 已将 {conversationsInGroup.Count} 个对话移动到 '{targetGroup.Name}'");
                    }
                }
                else if (dialog.Tag as string == "DELETE")
                {
                    // 删除分组和所有对话
                    foreach (var conv in conversationsInGroup)
                    {
                        // ⭐ 删除对话文件（重要！否则重启后会恢复）
                        Services.ConversationStorageService.DeleteConversation(conv.Id, conv.Title);
                        _viewModel.AppData.Conversations.Remove(conv);
                    }

                    _viewModel.AppData.Groups.Remove(group);
                    _viewModel.Groups.Remove(group);
                    _viewModel.SelectedGroup = _viewModel.Groups.FirstOrDefault();
                    _viewModel.SaveData();

                    System.Diagnostics.Debug.WriteLine($"✅ 已删除分组 '{group.Name}' 及其 {conversationsInGroup.Count} 个对话");
                }
            }
            else
            {
                // 没有对话，显示美化的确认对话框
                System.Diagnostics.Debug.WriteLine($"📋 分组 '{group.Name}' 无对话，显示美化确认对话框");
                
                // ⭐ 检测当前主题
                bool isDarkMode = Helpers.ThemeManager.IsSystemDarkMode();
                if (_viewModel.AppData?.TraySettings?.ThemeMode == 1) isDarkMode = true;
                else if (_viewModel.AppData?.TraySettings?.ThemeMode == 0) isDarkMode = false;
                
                // ⭐ 主题颜色
                var bgColor = isDarkMode ? Color.FromRgb(30, 32, 38) : Color.FromRgb(255, 255, 255);
                var textColor = isDarkMode ? Color.FromRgb(230, 230, 235) : Color.FromRgb(33, 33, 33);
                var textSecondaryColor = isDarkMode ? Color.FromRgb(160, 165, 180) : Color.FromRgb(100, 100, 100);
                var borderColor = isDarkMode ? Color.FromRgb(60, 65, 75) : Color.FromRgb(220, 220, 220);
                var dangerColor = Color.FromRgb(239, 68, 68);
                
                // 创建确认对话框
                var dialog = new Window
                {
                    Title = "确认删除",
                    Width = 380,
                    Height = 200,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Owner = this,
                    ResizeMode = ResizeMode.NoResize,
                    WindowStyle = WindowStyle.None,
                    AllowsTransparency = true,
                    Background = System.Windows.Media.Brushes.Transparent,
                    Topmost = true,
                    ShowInTaskbar = false
                };
                
                // 外层 Border
                var outerBorder = new Border
                {
                    Background = new SolidColorBrush(bgColor),
                    CornerRadius = new CornerRadius(12),
                    BorderBrush = new SolidColorBrush(borderColor),
                    BorderThickness = new Thickness(1),
                    Margin = new Thickness(10),
                    Effect = new System.Windows.Media.Effects.DropShadowEffect
                    {
                        Color = Colors.Black,
                        BlurRadius = 20,
                        ShadowDepth = 0,
                        Opacity = isDarkMode ? 0.5 : 0.15
                    }
                };
                
                var mainPanel = new StackPanel { Margin = new Thickness(24) };
                
                // 标题栏
                var titleBar = new Grid { Margin = new Thickness(0, 0, 0, 16) };
                titleBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                titleBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                
                var titleText = new TextBlock
                {
                    Text = $"🗑️ 删除空分组",
                    FontSize = 18,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(textColor),
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(titleText, 0);
                titleBar.Children.Add(titleText);
                
                var closeBtn = new Button
                {
                    Content = "✕",
                    Width = 32,
                    Height = 32,
                    FontSize = 14,
                    Background = System.Windows.Media.Brushes.Transparent,
                    Foreground = new SolidColorBrush(textSecondaryColor),
                    BorderThickness = new Thickness(0),
                    Cursor = Cursors.Hand
                };
                closeBtn.Click += (s, args) => dialog.Close();
                Grid.SetColumn(closeBtn, 1);
                titleBar.Children.Add(closeBtn);
                mainPanel.Children.Add(titleBar);
                
                // 提示信息
                var infoText = new TextBlock
                {
                    Text = $"确定要删除空分组「{group.Name}」吗？",
                    FontSize = 14,
                    Foreground = new SolidColorBrush(textColor),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 24)
                };
                mainPanel.Children.Add(infoText);
                
                // 按钮区域
                var buttonPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right
                };
                
                // 删除按钮
                var deleteButton = CreateThemedButton("🗑️ 删除", dangerColor, Colors.White);
                deleteButton.Width = 100;
                deleteButton.Margin = new Thickness(0, 0, 10, 0);
                deleteButton.Click += (s, args) =>
                {
                    dialog.DialogResult = true;
                };
                buttonPanel.Children.Add(deleteButton);
                
                // 取消按钮
                var cancelButton = CreateThemedButton("取消", isDarkMode ? Color.FromRgb(55, 60, 70) : Color.FromRgb(230, 230, 235), textColor);
                cancelButton.Width = 100;
                cancelButton.Click += (s, args) => dialog.Close();
                buttonPanel.Children.Add(cancelButton);
                
                mainPanel.Children.Add(buttonPanel);
                outerBorder.Child = mainPanel;
                dialog.Content = outerBorder;
                
                // 允许拖动窗口
                outerBorder.MouseLeftButtonDown += (s, args) => { try { dialog.DragMove(); } catch { } };
                
                var result = dialog.ShowDialog();
                
                if (result == true)
                {
                    _viewModel.AppData.Groups.Remove(group);
                    _viewModel.Groups.Remove(group);
                    _viewModel.SelectedGroup = _viewModel.Groups.FirstOrDefault();
                    _viewModel.SaveData();

                    System.Diagnostics.Debug.WriteLine($"✅ 已删除空分组 '{group.Name}'");
                }
            }
        }

        /// <summary>
        /// 分组下拉框选择改变
        /// </summary>
        private void GroupComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // 这里可以添加额外的逻辑，目前保持默认行为即可
        }

        #endregion

        #region 拖放和粘贴图片功能

        /// <summary>
        /// 输入框拖放文件
        /// </summary>
        private void InputTextBox_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                foreach (var file in files)
                {
                    // 检查是否是图片文件
                    var ext = System.IO.Path.GetExtension(file).ToLower();
                    if (ext == ".jpg" || ext == ".jpeg" || ext == ".png" || ext == ".gif" || ext == ".bmp")
                    {
                        _viewModel.AddAttachment(file);
                    }
                    else
                    {
                        MessageBox.Show($"不支持的文件类型：{ext}\n仅支持图片文件（jpg, png, gif, bmp）", 
                            "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
            }
        }

        /// <summary>
        /// 拖放文件悬停
        /// </summary>
        private void InputTextBox_PreviewDragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Copy;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }
            e.Handled = true;
        }

        /// <summary>
        /// 输入框按键处理（Ctrl+A 全选、Ctrl+V 粘贴图片）
        /// </summary>
        private void InputTextBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            var textBox = sender as TextBox;
            if (textBox == null) return;

            // ⭐ Ctrl+A 全选：只选中输入框内的文本，不选中工具栏按钮
            if (e.Key == System.Windows.Input.Key.A && 
                (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                textBox.SelectAll();
                e.Handled = true;  // 阻止事件冒泡，防止选中整个容器
                System.Diagnostics.Debug.WriteLine("✅ Ctrl+A 已拦截，仅选中输入框内容");
                return;
            }

            // Ctrl+V 粘贴图片
            if (e.Key == System.Windows.Input.Key.V && 
                (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                if (System.Windows.Clipboard.ContainsImage())
                {
                    try
                    {
                        var image = System.Windows.Clipboard.GetImage();
                        if (image != null)
                        {
                            // 保存剪贴板图片到临时文件
                            var tempPath = System.IO.Path.Combine(
                                System.IO.Path.GetTempPath(), 
                                $"clipboard_{DateTime.Now:yyyyMMdd_HHmmss}.png");

                            using (var fileStream = new System.IO.FileStream(tempPath, System.IO.FileMode.Create))
                            {
                                var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
                                encoder.Save(fileStream);
                            }

                            _viewModel.AddAttachment(tempPath);
                            
                            // 标记事件已处理，阻止默认的文本粘贴
                            e.Handled = true;
                            
                            MessageBox.Show("图片已从剪贴板添加", "提示", 
                                MessageBoxButton.OK, MessageBoxImage.Information);
                        }
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"粘贴图片失败：{ex.Message}", "错误", 
                            MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
        }

        /// <summary>
        /// 重写粘贴命令（清理格式，只保留纯文本）
        /// </summary>
        private void PasteCommand_Executed(object sender, ExecutedRoutedEventArgs e)
        {
            var textBox = sender as TextBox;
            if (textBox == null) return;

            // 只处理文本粘贴
            if (!Clipboard.ContainsText()) return;

            try
            {
                // ⭐ 关键：先把剪贴板内容转成纯文本，清除所有格式
                string plainText = Clipboard.GetText(TextDataFormat.UnicodeText);
                if (string.IsNullOrEmpty(plainText)) return;

                // 直接设置纯文本（快速重试，不阻塞）
                for (int i = 0; i < 5; i++)
                {
                    try
                    {
                        Clipboard.SetDataObject(plainText, false);
                        break;
                    }
                    catch { }
                }

                // 使用 TextBox 自带的 Paste 方法（此时剪贴板只有纯文本）
                textBox.Paste();

                System.Diagnostics.Debug.WriteLine($"✅ 已清理格式粘贴: {plainText.Length} 字符");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 粘贴失败: {ex.Message}");
            }
        }

        #endregion

        #region 对话导出功能

        /// <summary>
        /// HTML编码
        /// </summary>
        private string HtmlEncode(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            return text.Replace("&", "&amp;")
                      .Replace("<", "&lt;")
                      .Replace(">", "&gt;")
                      .Replace("\"", "&quot;")
                      .Replace("'", "&#39;");
        }

        /// <summary>
        /// 导出对话按钮点击
        /// </summary>
        private void ExportConversation_Click(object sender, RoutedEventArgs e)
        {
            // 获取要导出的对话列表
            var conversationsToExport = new System.Collections.Generic.List<Conversation>();
            
            // 获取 ListBox 中选中的项
            if (ConversationListBox.SelectedItems.Count > 0)
            {
                // 多选：导出所有选中的对话
                foreach (var item in ConversationListBox.SelectedItems)
                {
                    if (item is Conversation conv && conv.Messages.Count > 0)
                    {
                        conversationsToExport.Add(conv);
                    }
                }
                
                if (conversationsToExport.Count == 0)
                {
                    MessageBox.Show("选中的对话为空，无法导出", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                
                // 显示选中数量提示 - 使用自定义确认对话框
                string countInfo = conversationsToExport.Count == 1 
                    ? "1 个对话" 
                    : $"{conversationsToExport.Count} 个对话";
                
                // 获取当前主题模式
                bool isDarkForConfirm = false;
                int themeModeForConfirm = _viewModel?.AppData?.TraySettings?.ThemeMode ?? 2;
                if (themeModeForConfirm == 2)
                {
                    isDarkForConfirm = Helpers.ThemeManager.IsSystemDarkMode();
                }
                else
                {
                    isDarkForConfirm = themeModeForConfirm == 1;
                }
                
                var confirmResult = ConfirmDialog.Show(
                    this,
                    "确认导出",
                    $"即将导出 {countInfo}，是否继续？",
                    isDarkForConfirm,
                    ConfirmDialog.DialogType.Question,
                    "确定",
                    "取消");
                
                if (confirmResult != true)
                {
                    return;
                }
            }
            else
            {
                // 没有选中：提示用户
                MessageBox.Show("请先选择要导出的对话\n\n提示：\n• 单击选择一个对话\n• 按住 Ctrl 点击可多选\n• 按住 Shift 点击可连续选择", 
                    "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            // 【设置模块】调用统一的导出对话框
            ShowExportDialog(conversationsToExport);
        }

        /// <summary>
        /// 【设置模块】显示导出对话框（统一的导出界面）- 使用新的现代化对话框
        /// </summary>
        private void ShowExportDialog(System.Collections.Generic.List<Conversation> conversationsToExport)
        {
            try
            {
                // ⭐ 获取当前主题模式
                bool isDarkMode = false;
                int themeMode = _viewModel?.AppData?.TraySettings?.ThemeMode ?? 2;
                if (themeMode == 2)
                {
                    // 跟随系统
                    isDarkMode = Helpers.ThemeManager.IsSystemDarkMode();
                }
                else
                {
                    isDarkMode = themeMode == 1;
                }
                
                // ⭐ 使用新的现代化导出对话框
                var exportSettings = _viewModel?.AppData?.ExportSettings ?? new ExportSettings();
                var exportDialog = new Views.ExportDialog(conversationsToExport.Count, exportSettings, isDarkMode)
                {
                    Owner = this
                };
                
                if (exportDialog.ShowDialog() == true)
                {
                    // 获取用户选择的结果
                    string selectedFormat = exportDialog.SelectedFormat;
                    bool isSeparateExport = exportDialog.IsSeparateExport;
                    bool isImagesOnly = exportDialog.IsImagesOnly;
                    bool isAiOnly = exportDialog.IsAiOnly;
                    bool isUserOnly = exportDialog.IsUserOnly;
                    
                    // 【设置模块】判断是否选择了"仅导出图片"
                    if (isImagesOnly)
                    {
                        ExportImagesOnly(conversationsToExport);
                    }
                    else
                    {
                        // 转换格式标志
                        bool isPdf = selectedFormat == "pdf";
                        bool isWord = selectedFormat == "word";
                        bool isPpt = false; // 新对话框暂不支持PPT
                        bool isHtml = selectedFormat == "html";
                        bool isMarkdown = selectedFormat == "markdown";
                        bool isText = selectedFormat == "text";
                        
                        if (isSeparateExport && conversationsToExport.Count > 1)
                        {
                            // ⭐ 单个导出：每个对话单独导出
                            ExportConversationsSeparately(conversationsToExport,
                                isPdf, isWord, isPpt, isHtml, isMarkdown, isText,
                                isAiOnly, isUserOnly);
                        }
                        else
                        {
                            // 合并导出
                            ExportUsingNewService(conversationsToExport, 
                                isPdf, isWord, isPpt, isHtml, isMarkdown, isText,
                                isAiOnly, isUserOnly);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"显示导出对话框失败：{ex.Message}", "错误", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
                System.Diagnostics.Debug.WriteLine($"❌ ShowExportDialog错误: {ex}");
            }
        }

        /// <summary>
        /// 【设置模块】使用新的导出服务导出对话
        /// </summary>
        private void ExportUsingNewService(System.Collections.Generic.List<Conversation> conversations, 
            bool isPdf, bool isWord, bool isPpt, bool isHtml, bool isMarkdown, bool isText,
            bool isAiOnly = false, bool isUserOnly = false)
        {
            try
            {
                // ✨ 检测 Pandoc 是否已安装
                var pandocService = new Services.PandocService();
                bool pandocInstalled = pandocService.IsPandocInstalled();

                // 如果导出 PDF/Word/PPT 但未安装 Pandoc，提示用户
                if ((isPdf || isWord || isPpt) && !pandocInstalled)
                {
                    var installResult = MessageBox.Show(
                        "检测到您尚未安装 Pandoc 文档转换工具。\n\n" +
                        "✅ 安装 Pandoc 后可以导出真正的 PDF、Word、PowerPoint 文件。\n" +
                        "❌ 不安装则只能生成 HTML 文件（需手动转换）。\n\n" +
                        "Pandoc 是免费开源工具，安装简单。\n\n" +
                        "是否立即前往官网下载安装？",
                        "推荐安装 Pandoc",
                        MessageBoxButton.YesNoCancel,
                        MessageBoxImage.Question);

                    if (installResult == MessageBoxResult.Yes)
                    {
                        System.Diagnostics.Process.Start(pandocService.GetPandocDownloadUrl());
                        MessageBox.Show(
                            "✅ 已打开 Pandoc 官网。\n\n" +
                            "请下载并安装 Pandoc，安装完成后重启本程序即可使用。\n\n" +
                            "📌 Windows 用户推荐下载 .msi 安装包。",
                            "提示",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information);
                        return;
                    }
                    else if (installResult == MessageBoxResult.Cancel)
                    {
                        return; // 用户取消导出
                    }
                    // 选择 No 则继续使用 HTML 回退方案
                }

                // 确定导出格式
                Services.ExportFormat format;
                string extension;
                string filterText;

                if (isPdf)
                {
                    format = Services.ExportFormat.PDF;
                    extension = ".pdf"; // 直接导出为真正的PDF
                    filterText = "PDF文档|*.pdf|所有文件|*.*";
                }
                else if (isWord)
                {
                    format = Services.ExportFormat.Word;
                    extension = ".docx";
                    filterText = pandocInstalled
                        ? "Word文档|*.docx;*.doc|所有文件|*.*"
                        : "Word文档（需转换）|*.html|所有文件|*.*";
                }
                else if (isPpt)
                {
                    format = Services.ExportFormat.PowerPoint;
                    extension = ".pptx";
                    filterText = pandocInstalled
                        ? "PowerPoint文档|*.pptx;*.ppt|所有文件|*.*"
                        : "PowerPoint演示（HTML）|*.html|所有文件|*.*";
                }
                else if (isHtml)
                {
                    format = Services.ExportFormat.HTML;
                    extension = ".html";
                    filterText = "HTML文件|*.html|所有文件|*.*";
                }
                else if (isMarkdown)
                {
                    format = Services.ExportFormat.Markdown;
                    extension = ".md";
                    filterText = "Markdown文件|*.md|文本文件|*.txt|所有文件|*.*";
                }
                else // isText
                {
                    format = Services.ExportFormat.PlainText;
                    extension = ".txt";
                    filterText = "文本文件|*.txt|所有文件|*.*";
                }

                // 【设置模块】使用安全的文件名生成工具，避免特殊字符和长度问题
                var rawTitle = conversations.Count == 1
                    ? conversations[0].Title
                    : "对话导出";
                var fileName = FileNameHelper.MakeSafeFileName(rawTitle, extension);

                // 显示保存对话框
                var saveDialog = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = fileName,
                    Filter = filterText,
                    Title = "保存对话"
                };

                if (saveDialog.ShowDialog() == true)
                {
                    // 获取用户选择的文件扩展名
                    var selectedExtension = System.IO.Path.GetExtension(saveDialog.FileName).ToLower();
                    
                    // 如果用户选择的是非HTML格式，确保文件扩展名正确但内容仍为HTML
                    // （Word/浏览器可以正确打开HTML内容的.doc/.pdf文件）
                    var actualFilePath = saveDialog.FileName;
                    
                    // 【设置模块】根据用户选择过滤对话内容
                    var filteredConversations = conversations;
                    if (isAiOnly || isUserOnly)
                    {
                        filteredConversations = new System.Collections.Generic.List<Conversation>();
                        foreach (var conv in conversations)
                        {
                            var filteredConv = new Conversation
                            {
                                Id = conv.Id,
                                Title = conv.Title,
                                CreatedAt = conv.CreatedAt,
                                Messages = new List<Message>()
                            };
                            
                            foreach (var msg in conv.Messages)
                            {
                                // 仅导出AI回复
                                if (isAiOnly && msg.Role == MessageRole.Assistant)
                                {
                                    filteredConv.Messages.Add(msg);
                                }
                                // 仅导出用户问题
                                else if (isUserOnly && msg.Role == MessageRole.User)
                                {
                                    filteredConv.Messages.Add(msg);
                                }
                            }
                            
                            filteredConversations.Add(filteredConv);
                        }
                    }
                    
                    // 创建导出选项
                    var exportOptions = new Services.ExportOptions
                    {
                        Format = format,
                        FilePath = actualFilePath,
                        IncludeImages = true,
                        IncludeAssistantMessages = !isUserOnly, // 【设置模块】仅导出用户问题时排除AI回复
                        IncludeUserMessages = !isAiOnly,         // 【设置模块】仅导出AI回复时排除用户问题
                        RenderMarkdown = true  // 除了Markdown格式外，其他格式都渲染Markdown
                    };

                    // Markdown格式不渲染，保持原样
                    if (format == Services.ExportFormat.Markdown)
                    {
                        exportOptions.RenderMarkdown = false;
                    }

                    // 执行导出（异步，避免阻塞UI）
                    string successMessage = "";
                    string usageHint = "";
                    
                    // 显示进度提示
                    var progressDialog = new Window
                    {
                        Title = "导出中",
                        Width = 400,
                        Height = 180,
                        WindowStartupLocation = WindowStartupLocation.CenterOwner,
                        Owner = this,
                        ResizeMode = ResizeMode.NoResize,
                        WindowStyle = WindowStyle.ToolWindow,
                        Content = new StackPanel
                        {
                            Margin = new Thickness(20),
                            Children =
                            {
                                new TextBlock
                                {
                                    Text = isPdf ? "🚀 正在生成PDF文档..." : 
                                           isWord ? "📝 正在生成Word文档..." :
                                           isPpt ? "📊 正在生成PowerPoint文档..." : "⏳ 正在导出...",
                                    FontSize = 16,
                                    FontWeight = FontWeights.Bold,
                                    Margin = new Thickness(0, 0, 0, 15)
                                },
                                new TextBlock
                                {
                                    Text = isPdf && !System.IO.File.Exists(System.IO.Path.Combine(
                                        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), 
                                        ".local-chromium")) 
                                        ? "首次使用需要下载Chrome引擎（约150MB）\n可能需要2-5分钟，请耐心等待..." 
                                        : "正在处理中，请稍候...",
                                    FontSize = 14,
                                    TextWrapping = TextWrapping.Wrap,
                                    Foreground = new SolidColorBrush(Color.FromRgb(100, 100, 100)),
                                    Margin = new Thickness(0, 0, 0, 15)
                                },
                                new ProgressBar
                                {
                                    Height = 20,
                                    IsIndeterminate = true
                                }
                            }
                        }
                    };

                    progressDialog.Show();

                    // 【设置模块】在后台线程执行导出，完全保护，避免 native 崩溃
                    var exportTask = System.Threading.Tasks.Task.Run(() =>
                    {
                        try
                        {
                            System.Diagnostics.Debug.WriteLine($"【设置模块】开始导出: {actualFilePath}");
                            System.Diagnostics.Debug.WriteLine($"【设置模块】导出格式: {format}");
                            System.Diagnostics.Debug.WriteLine($"【设置模块】对话数量: {filteredConversations.Count}");
                            
                            var exportService = new Services.ExportService(_viewModel.AppData);
                            // 【设置模块】使用过滤后的对话列表
                            exportService.Export(filteredConversations, exportOptions);
                            
                            System.Diagnostics.Debug.WriteLine($"【设置模块】导出成功: {actualFilePath}");
                            return true;
                        }
                        catch (Exception ex)
                        {
                            // 【设置模块】记录详细错误日志
                            var errorLog = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] 导出错误\n" +
                                          $"文件: {actualFilePath}\n" +
                                          $"格式: {format}\n" +
                                          $"异常类型: {ex.GetType().FullName}\n" +
                                          $"异常信息: {ex.Message}\n" +
                                          $"堆栈跟踪:\n{ex.StackTrace}\n" +
                                          $"完整异常:\n{ex.ToString()}\n" +
                                          $"{new string('=', 80)}\n\n";
                            
                            try
                            {
                                var logDir = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Logs");
                                if (!System.IO.Directory.Exists(logDir))
                                    System.IO.Directory.CreateDirectory(logDir);
                                
                                var logFile = System.IO.Path.Combine(logDir, "export_errors.log");
                                System.IO.File.AppendAllText(logFile, errorLog);
                                System.Diagnostics.Debug.WriteLine($"【设置模块】错误已记录到: {logFile}");
                            }
                            catch
                            {
                                // 记录日志失败也不要崩溃
                            }
                            
                            Dispatcher.Invoke(() =>
                            {
                                progressDialog.Close();
                                MessageBox.Show($"导出失败：{ex.Message}\n\n详细日志已保存到 Logs\\export_errors.log", "错误", 
                                    MessageBoxButton.OK, MessageBoxImage.Error);
                            });
                            return false;
                        }
                    });

                    // 等待导出完成
                    exportTask.ContinueWith(task =>
                    {
                        Dispatcher.Invoke(() =>
                        {
                            progressDialog.Close();

                            if (!task.Result)
                            {
                                return; // 已经显示了错误消息
                            }

                            // 根据文件扩展名和 Pandoc 状态生成相应的提示信息
                            successMessage = $"✅ 对话已成功导出到：\n{exportOptions.FilePath}";
                    
                            if (isPdf)
                            {
                                // PDF直接生成真实的PDF文件
                                usageHint = "\n\n✨ 已成功生成专业PDF文档！\n\n" +
                                           "🎉 特性：\n" +
                                           "• 真正的PDF文件（非HTML）\n" +
                                           "• 基于Chrome引擎生成\n" +
                                           "• 精美的封面和目录\n" +
                                           "• 完整保留所有格式\n" +
                                           "• 可直接用PDF阅读器打开\n\n" +
                                           "💡 提示：\n" +
                                           "文件可以直接使用任何PDF阅读器查看、打印或分享。";
                            }
                            else if (isWord)
                            {
                                if (pandocInstalled && (selectedExtension == ".docx" || selectedExtension == ".doc"))
                                {
                                    usageHint = "\n\n✨ 已生成标准 Word 文档！\n" +
                                               "可直接用 Microsoft Word 或 WPS 打开编辑。";
                                }
                                else if (selectedExtension == ".html")
                                {
                                    usageHint = "\n\n💡 使用说明（HTML转Word）：\n" +
                                               "1. 用 Microsoft Word 打开此HTML文件\n" +
                                               "2. Word会自动识别并显示内容\n" +
                                               "3. 点击「文件」→「另存为」\n" +
                                               "4. 选择「Word文档 (*.docx)」格式保存\n\n" +
                                               "💡 提示：安装 Pandoc 可直接导出 DOCX。";
                                }
                            }
                            else if (isPpt)
                            {
                                if (pandocInstalled && (selectedExtension == ".pptx" || selectedExtension == ".ppt"))
                                {
                                    usageHint = "\n\n✨ 已生成标准 PowerPoint 文档！\n" +
                                               "可直接用 PowerPoint 或 WPS 演示打开编辑。";
                                }
                                else if (selectedExtension == ".html")
                                {
                                    usageHint = "\n\n💡 使用说明（HTML交互演示）：\n" +
                                               "1. 在浏览器中打开查看演示\n" +
                                               "2. 使用方向键（← →）切换幻灯片\n" +
                                               "3. 按 F11 进入全屏演示模式\n\n" +
                                               "💡 提示：安装 Pandoc 可直接导出 PPTX。";
                                }
                            }
                    
                            successMessage += usageHint;
                            successMessage += "\n\n是否立即打开文件？";

                            var result = MessageBox.Show(successMessage, "导出成功", 
                                MessageBoxButton.YesNo, MessageBoxImage.Information);

                            if (result == MessageBoxResult.Yes)
                            {
                                System.Diagnostics.Process.Start(exportOptions.FilePath);
                            }
                        });
                    });
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"导出失败：{ex.Message}", "错误", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// ⭐ 单个导出：每个对话单独导出为一个文件
        /// </summary>
        private void ExportConversationsSeparately(System.Collections.Generic.List<Conversation> conversations,
            bool isPdf, bool isWord, bool isPpt, bool isHtml, bool isMarkdown, bool isText,
            bool isAiOnly = false, bool isUserOnly = false)
        {
            try
            {
                // ⭐ 让用户输入文件夹名称
                var folderNameDialog = new Views.InputDialog("请输入导出文件夹名称", 
                    $"对话导出_{DateTime.Now:yyyyMMdd_HHmmss}");
                
                if (folderNameDialog.ShowDialog() != true || string.IsNullOrWhiteSpace(folderNameDialog.InputText))
                {
                    return;
                }
                
                string folderName = FileNameHelper.MakeSafeFileName(folderNameDialog.InputText, "");
                
                // 选择父文件夹位置
                var folderDialog = new System.Windows.Forms.FolderBrowserDialog
                {
                    Description = $"选择导出位置（将创建文件夹\"{folderName}\"并导出 {conversations.Count} 个文件）",
                    ShowNewFolderButton = true
                };

                if (folderDialog.ShowDialog() != System.Windows.Forms.DialogResult.OK)
                {
                    return;
                }

                // ⭐ 创建导出文件夹
                string exportFolder = System.IO.Path.Combine(folderDialog.SelectedPath, folderName);
                
                if (!System.IO.Directory.Exists(exportFolder))
                {
                    System.IO.Directory.CreateDirectory(exportFolder);
                }
                
                // 确定文件扩展名
                string extension = "";
                if (isPdf) extension = ".pdf";
                else if (isWord) extension = ".docx";
                else if (isPpt) extension = ".pptx";
                else if (isHtml) extension = ".html";
                else if (isMarkdown) extension = ".md";
                else extension = ".txt";

                // 显示进度窗口
                var progressWindow = new Window
                {
                    Title = "批量导出中",
                    Width = 450,
                    Height = 200,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Owner = this,
                    ResizeMode = ResizeMode.NoResize,
                    WindowStyle = WindowStyle.ToolWindow
                };

                var progressPanel = new StackPanel { Margin = new Thickness(20) };
                var progressText = new TextBlock
                {
                    Text = $"正在导出第 1/{conversations.Count} 个对话...",
                    FontSize = 14,
                    FontWeight = FontWeights.Bold,
                    Margin = new Thickness(0, 0, 0, 15)
                };
                var currentFileText = new TextBlock
                {
                    Text = "",
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.Gray)
                };
                
                progressPanel.Children.Add(progressText);
                progressPanel.Children.Add(currentFileText);
                progressWindow.Content = progressPanel;

                progressWindow.Show();

                // 异步导出每个对话
                System.Threading.Tasks.Task.Run(async () =>
                {
                    int successCount = 0;
                    int failCount = 0;
                    var failedFiles = new System.Collections.Generic.List<string>();

                    for (int i = 0; i < conversations.Count; i++)
                    {
                        var conversation = conversations[i];
                        
                        // 更新进度
                        await Dispatcher.InvokeAsync(() =>
                        {
                            progressText.Text = $"正在导出第 {i + 1}/{conversations.Count} 个对话...";
                            currentFileText.Text = $"文件名：{conversation.Title}{extension}";
                        });

                        try
                        {
                            // ⭐ 使用对话标题作为文件名
                            var safeFileName = FileNameHelper.MakeSafeFileName(conversation.Title, extension);
                            var filePath = System.IO.Path.Combine(exportFolder, safeFileName);

                            // 确保文件名唯一（如果存在则添加序号）
                            int counter = 1;
                            while (System.IO.File.Exists(filePath))
                            {
                                var fileNameWithoutExt = System.IO.Path.GetFileNameWithoutExtension(safeFileName);
                                filePath = System.IO.Path.Combine(exportFolder, 
                                    $"{fileNameWithoutExt}_{counter}{extension}");
                                counter++;
                            }

                            // 导出单个对话
                            var singleConversation = new System.Collections.Generic.List<Conversation> { conversation };
                            
                            // 创建导出请求
                            await Dispatcher.InvokeAsync(() =>
                            {
                                var tempConversations = singleConversation;
                                
                                // 过滤消息（如果需要）
                                if (isAiOnly || isUserOnly)
                                {
                                    tempConversations = new System.Collections.Generic.List<Conversation>();
                                    var filteredConv = new Conversation
                                    {
                                        Id = conversation.Id,
                                        Title = conversation.Title,
                                        CreatedAt = conversation.CreatedAt,
                                        Messages = new List<Message>()
                                    };
                                    
                                    foreach (var msg in conversation.Messages)
                                    {
                                        if ((isAiOnly && msg.Role == MessageRole.Assistant) ||
                                            (isUserOnly && msg.Role == MessageRole.User))
                                        {
                                            filteredConv.Messages.Add(msg);
                                        }
                                    }
                                    
                                    tempConversations.Add(filteredConv);
                                }

                                // 确定格式
                                Services.ExportFormat format;
                                if (isPdf) format = Services.ExportFormat.PDF;
                                else if (isWord) format = Services.ExportFormat.Word;
                                else if (isPpt) format = Services.ExportFormat.PowerPoint;
                                else if (isHtml) format = Services.ExportFormat.HTML;
                                else if (isMarkdown) format = Services.ExportFormat.Markdown;
                                else format = Services.ExportFormat.PlainText;

                                // 创建导出选项
                                var exportOptions = new Services.ExportOptions
                                {
                                    Format = format,
                                    FilePath = filePath,
                                    IncludeImages = true,
                                    IncludeAssistantMessages = !isUserOnly,
                                    IncludeUserMessages = !isAiOnly,
                                    RenderMarkdown = format != Services.ExportFormat.Markdown
                                };

                                // 执行导出（传入 AppData 以应用模板设置）
                                var exportService = new Services.ExportService(_viewModel.AppData);
                                exportService.Export(tempConversations, exportOptions);
                            });

                            successCount++;
                        }
                        catch (Exception ex)
                        {
                            failCount++;
                            failedFiles.Add($"{conversation.Title}: {ex.Message}");
                            System.Diagnostics.Debug.WriteLine($"❌ 导出失败: {conversation.Title} - {ex.Message}");
                        }
                    }

                    // 导出完成，显示结果
                    await Dispatcher.InvokeAsync(() =>
                    {
                        progressWindow.Close();

                        string resultMessage = $"✅ 导出完成！\n\n" +
                            $"成功：{successCount} 个文件\n" +
                            $"失败：{failCount} 个文件\n\n" +
                            $"导出位置：{exportFolder}";

                        if (failedFiles.Count > 0)
                        {
                            resultMessage += "\n\n失败的文件：\n" + string.Join("\n", failedFiles.Take(5));
                            if (failedFiles.Count > 5)
                            {
                                resultMessage += $"\n... 还有 {failedFiles.Count - 5} 个";
                            }
                        }

                        MessageBox.Show(resultMessage, "导出完成", 
                            MessageBoxButton.OK, 
                            failCount > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);

                        // 打开导出文件夹
                        if (successCount > 0)
                        {
                            var openFolderResult = MessageBox.Show(
                                "是否打开导出文件夹？",
                                "提示",
                                MessageBoxButton.YesNo,
                                MessageBoxImage.Question);

                            if (openFolderResult == MessageBoxResult.Yes)
                            {
                                System.Diagnostics.Process.Start("explorer.exe", exportFolder);
                            }
                        }
                    });
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"批量导出失败：{ex.Message}", "错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                System.Diagnostics.Debug.WriteLine($"❌ ExportConversationsSeparately错误: {ex}");
            }
        }

        /// <summary>
        /// 仅导出图片
        /// </summary>
        private void ExportImagesOnly(System.Collections.Generic.List<Conversation> conversations)
        {
            try
            {
                // 选择保存文件夹
                var folderDialog = new System.Windows.Forms.FolderBrowserDialog
                {
                    Description = "选择图片保存文件夹"
                };

                if (folderDialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    var saveFolder = folderDialog.SelectedPath;
                    int imageCount = 0;

                    foreach (var conversation in conversations)
                    {
                        foreach (var message in conversation.Messages)
                        {
                            if (message.Attachments != null)
                            {
                                foreach (var attachment in message.Attachments)
                                {
                                    if (attachment.Type == ContentType.Image && 
                                        System.IO.File.Exists(attachment.FilePath))
                                    {
                                        try
                                        {
                                            var destFileName = $"{conversation.Title}_{message.Timestamp:yyyyMMdd_HHmmss}_{attachment.FileName}";
                                            // 清理文件名中的非法字符
                                            foreach (var c in System.IO.Path.GetInvalidFileNameChars())
                                            {
                                                destFileName = destFileName.Replace(c, '_');
                                            }
                                            
                                            var destPath = System.IO.Path.Combine(saveFolder, destFileName);
                                            System.IO.File.Copy(attachment.FilePath, destPath, true);
                                            imageCount++;
                                        }
                                        catch { }
                                    }
                                }
                            }
                        }
                    }

                    MessageBox.Show($"成功导出 {imageCount} 张图片到：\n{saveFolder}", 
                        "导出完成", MessageBoxButton.OK, MessageBoxImage.Information);
                    
                    // 打开文件夹
                    System.Diagnostics.Process.Start("explorer.exe", saveFolder);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"导出图片失败：{ex.Message}", "错误", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 【设置模块】导出单个消息
        /// </summary>
        private void ExportSingleMessage(string role, string content, List<MessageAttachment> attachments)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("【设置模块】开始导出单个消息");
                System.Diagnostics.Debug.WriteLine($"【设置模块】消息角色: {role}, 内容长度: {content?.Length ?? 0}, 附件数: {attachments?.Count ?? 0}");
                
                // 【设置模块】使用安全的标题提取工具
                string title = FileNameHelper.ExtractTitleFromContent(content, 50);
                
                var tempConversation = new Conversation
                {
                    Id = Guid.NewGuid().ToString(),
                    Title = title,
                    CreatedAt = DateTime.Now,
                    Messages = new List<Message>
                    {
                        new Message
                        {
                            Id = Guid.NewGuid().ToString(),
                            Role = role == "user" ? MessageRole.User : MessageRole.Assistant,
                            Content = content,
                            Timestamp = DateTime.Now,
                            Attachments = attachments
                        }
                    }
                };
                
                // 创建对话列表
                var conversationsToExport = new System.Collections.Generic.List<Conversation> { tempConversation };
                
                // 直接调用现有的导出逻辑（与对话列表导出一致）
                ShowExportDialog(conversationsToExport);
            }
            catch (Exception ex)
            {
                // 【设置模块】记录详细错误日志
                var errorLog = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] 单条消息导出错误\n" +
                              $"角色: {role}\n" +
                              $"内容长度: {content?.Length ?? 0}\n" +
                              $"异常类型: {ex.GetType().FullName}\n" +
                              $"异常信息: {ex.Message}\n" +
                              $"堆栈跟踪:\n{ex.StackTrace}\n" +
                              $"完整异常:\n{ex.ToString()}\n" +
                              $"{new string('=', 80)}\n\n";
                
                try
                {
                    var logDir = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Logs");
                    if (!System.IO.Directory.Exists(logDir))
                        System.IO.Directory.CreateDirectory(logDir);
                    
                    var logFile = System.IO.Path.Combine(logDir, "export_errors.log");
                    System.IO.File.AppendAllText(logFile, errorLog);
                    System.Diagnostics.Debug.WriteLine($"【设置模块】错误已记录到: {logFile}");
                }
                catch
                {
                    // 记录日志失败也不要崩溃
                }
                
                System.Diagnostics.Debug.WriteLine($"❌ 导出单条消息失败: {ex.Message}");
                MessageBox.Show($"导出失败：{ex.Message}\n\n详细日志已保存到 Logs\\export_errors.log", "错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 导出对话到文件
        /// </summary>
        private void ExportConversationToFile(System.Collections.Generic.List<Conversation> conversations, string format)
        {
            try
            {
                if (conversations == null || conversations.Count == 0) return;

                // 生成文件名
                var fileName = conversations.Count == 1
                    ? $"{conversations[0].Title}_{DateTime.Now:yyyyMMdd_HHmmss}"
                    : $"对话导出_{DateTime.Now:yyyyMMdd_HHmmss}";
                    
                // 清理文件名中的非法字符
                foreach (var c in System.IO.Path.GetInvalidFileNameChars())
                {
                    fileName = fileName.Replace(c, '_');
                }
                
                string filter = "";

                switch (format)
                {
                    case "html":
                        filter = "HTML文件|*.html";
                        break;
                    case "markdown":
                        filter = "Markdown文件|*.md";
                        break;
                    case "text":
                        filter = "文本文件|*.txt";
                        break;
                }

                var saveDialog = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = fileName,
                    Filter = filter,
                    Title = "保存对话"
                };

                if (saveDialog.ShowDialog() == true)
                {
                    string content = "";
                    
                    switch (format)
                    {
                        case "html":
                            content = GenerateHtmlContent(conversations);
                            break;
                        case "markdown":
                            content = GenerateMarkdownContent(conversations);
                            break;
                        case "text":
                            content = GenerateTextContent(conversations);
                            break;
                    }

                    System.IO.File.WriteAllText(saveDialog.FileName, content, System.Text.Encoding.UTF8);
                    
                    var result = MessageBox.Show($"对话已导出到：\n{saveDialog.FileName}\n\n是否打开文件？", 
                        "导出成功", MessageBoxButton.YesNo, MessageBoxImage.Information);
                    
                    if (result == MessageBoxResult.Yes)
                    {
                        System.Diagnostics.Process.Start(saveDialog.FileName);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"导出失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 生成HTML格式内容
        /// </summary>
        private string GenerateHtmlContent(System.Collections.Generic.List<Conversation> conversations)
        {
            var html = new System.Text.StringBuilder();
            html.AppendLine("<!DOCTYPE html>");
            html.AppendLine("<html>");
            html.AppendLine("<head>");
            html.AppendLine("<meta charset='utf-8'>");
            html.AppendLine($"<title>对话导出 - {DateTime.Now:yyyy-MM-dd}</title>");
            html.AppendLine("<style>");
            html.AppendLine("body { font-family: '微软雅黑', sans-serif; max-width: 800px; margin: 20px auto; padding: 20px; }");
            html.AppendLine("h1 { color: #333; border-bottom: 2px solid #2196F3; padding-bottom: 10px; }");
            html.AppendLine("h2 { color: #555; margin-top: 40px; border-bottom: 1px solid #ddd; padding-bottom: 8px; }");
            html.AppendLine(".message { margin: 20px 0; padding: 15px; border-radius: 8px; }");
            html.AppendLine(".user { background: #E3F2FD; text-align: right; }");
            html.AppendLine(".assistant { background: #F5F5F5; }");
            html.AppendLine(".role { font-weight: bold; margin-bottom: 8px; }");
            html.AppendLine(".time { color: #666; font-size: 12px; }");
            html.AppendLine(".content { white-space: pre-wrap; line-height: 1.6; }");
            html.AppendLine(".image { max-width: 100%; margin: 10px 0; }");
            html.AppendLine(".conversation-separator { margin: 40px 0; border-top: 3px solid #2196F3; }");
            html.AppendLine(".footer { margin-top: 40px; padding-top: 20px; border-top: 1px solid #ddd; color: #666; font-size: 12px; }");
            html.AppendLine("</style>");
            html.AppendLine("</head>");
            html.AppendLine("<body>");
            html.AppendLine($"<h1>对话导出 ({conversations.Count} 个对话)</h1>");

            for (int convIndex = 0; convIndex < conversations.Count; convIndex++)
            {
                var conversation = conversations[convIndex];
                
                if (convIndex > 0)
                {
                    html.AppendLine("<div class='conversation-separator'></div>");
                }
                
                html.AppendLine($"<h2>{HtmlEncode(conversation.Title)}</h2>");
                html.AppendLine($"<p class='time'>创建时间：{conversation.CreatedAt:yyyy-MM-dd HH:mm:ss}</p>");
                html.AppendLine($"<p class='time'>更新时间：{conversation.UpdatedAt:yyyy-MM-dd HH:mm:ss}</p>");
                html.AppendLine($"<p class='time'>消息数量：{conversation.Messages.Count} 条</p>");

                foreach (var message in conversation.Messages)
                {
                    var cssClass = message.Role == Models.MessageRole.User ? "user" : "assistant";
                    var roleText = message.Role == Models.MessageRole.User ? "用户" : "AI助手";
                    
                    html.AppendLine($"<div class='message {cssClass}'>");
                    html.AppendLine($"<div class='role'>{roleText} <span class='time'>· {message.Timestamp:HH:mm:ss}</span></div>");
                    
                    // 图片
                    if (message.Attachments != null && message.Attachments.Count > 0)
                    {
                        foreach (var attachment in message.Attachments)
                        {
                            if (attachment.Type == Models.ContentType.Image && System.IO.File.Exists(attachment.FilePath))
                            {
                                try
                                {
                                    var imageBytes = System.IO.File.ReadAllBytes(attachment.FilePath);
                                    var base64 = Convert.ToBase64String(imageBytes);
                                    var ext = System.IO.Path.GetExtension(attachment.FilePath).ToLower();
                                    var mimeType = ext == ".png" ? "image/png" : "image/jpeg";
                                    html.AppendLine($"<img class='image' src='data:{mimeType};base64,{base64}' alt='{HtmlEncode(attachment.FileName)}' />");
                                    html.AppendLine($"<p style='font-size: 11px; color: #999;'>📷 {HtmlEncode(attachment.FileName)}</p>");
                                }
                                catch { }
                            }
                        }
                    }
                    
                    html.AppendLine($"<div class='content'>{HtmlEncode(message.Content)}</div>");
                    html.AppendLine("</div>");
                }
            }

            html.AppendLine("<div class='footer'>");
            html.AppendLine($"<p>导出时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}</p>");
            html.AppendLine($"<p>总计：{conversations.Count} 个对话</p>");
            html.AppendLine("<p>由 AI调用平台 导出</p>");
            html.AppendLine("</div>");
            html.AppendLine("</body>");
            html.AppendLine("</html>");

            return html.ToString();
        }

        /// <summary>
        /// 生成Markdown格式内容
        /// </summary>
        private string GenerateMarkdownContent(System.Collections.Generic.List<Conversation> conversations)
        {
            var md = new System.Text.StringBuilder();
            md.AppendLine($"# 对话导出 ({conversations.Count} 个对话)");
            md.AppendLine();
            md.AppendLine($"- **导出时间**：{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            md.AppendLine();
            md.AppendLine("---");
            md.AppendLine();

            for (int convIndex = 0; convIndex < conversations.Count; convIndex++)
            {
                var conversation = conversations[convIndex];
                
                if (convIndex > 0)
                {
                    md.AppendLine();
                    md.AppendLine("==========================================");
                    md.AppendLine();
                }
                
                md.AppendLine($"# {conversation.Title}");
                md.AppendLine();
                md.AppendLine($"- **创建时间**：{conversation.CreatedAt:yyyy-MM-dd HH:mm:ss}");
                md.AppendLine($"- **更新时间**：{conversation.UpdatedAt:yyyy-MM-dd HH:mm:ss}");
                md.AppendLine($"- **消息数量**：{conversation.Messages.Count} 条");
                md.AppendLine();
                md.AppendLine("---");
                md.AppendLine();

                foreach (var message in conversation.Messages)
                {
                    var roleText = message.Role == Models.MessageRole.User ? "👤 用户" : "🤖 AI助手";
                    md.AppendLine($"## {roleText} ({message.Timestamp:HH:mm:ss})");
                    md.AppendLine();
                    
                    // 图片
                    if (message.Attachments != null && message.Attachments.Count > 0)
                    {
                        foreach (var attachment in message.Attachments)
                        {
                            if (attachment.Type == Models.ContentType.Image)
                            {
                                md.AppendLine($"📷 *图片附件：{attachment.FileName}*");
                                md.AppendLine();
                            }
                        }
                    }
                    
                    md.AppendLine(message.Content);
                    md.AppendLine();
                    md.AppendLine("---");
                    md.AppendLine();
                }
            }

            md.AppendLine($"*导出时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}*");
            md.AppendLine($"*总计：{conversations.Count} 个对话*");
            md.AppendLine("*由 AI调用平台 导出*");

            return md.ToString();
        }

        /// <summary>
        /// 生成纯文本格式内容
        /// </summary>
        private string GenerateTextContent(System.Collections.Generic.List<Conversation> conversations)
        {
            var txt = new System.Text.StringBuilder();
            txt.AppendLine("========================================");
            txt.AppendLine($"  对话导出 ({conversations.Count} 个对话)");
            txt.AppendLine("========================================");
            txt.AppendLine();
            txt.AppendLine($"导出时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            txt.AppendLine();

            for (int convIndex = 0; convIndex < conversations.Count; convIndex++)
            {
                var conversation = conversations[convIndex];
                
                if (convIndex > 0)
                {
                    txt.AppendLine();
                    txt.AppendLine("########################################");
                    txt.AppendLine();
                }
                
                txt.AppendLine("========================================");
                txt.AppendLine($"  {conversation.Title}");
                txt.AppendLine("========================================");
                txt.AppendLine();
                txt.AppendLine($"创建时间：{conversation.CreatedAt:yyyy-MM-dd HH:mm:ss}");
                txt.AppendLine($"更新时间：{conversation.UpdatedAt:yyyy-MM-dd HH:mm:ss}");
                txt.AppendLine($"消息数量：{conversation.Messages.Count} 条");
                txt.AppendLine();
                txt.AppendLine("----------------------------------------");
                txt.AppendLine();

                foreach (var message in conversation.Messages)
                {
                    var roleText = message.Role == Models.MessageRole.User ? "【用户】" : "【AI助手】";
                    txt.AppendLine($"{roleText} {message.Timestamp:yyyy-MM-dd HH:mm:ss}");
                    txt.AppendLine();
                    
                    // 图片
                    if (message.Attachments != null && message.Attachments.Count > 0)
                    {
                        foreach (var attachment in message.Attachments)
                        {
                            if (attachment.Type == Models.ContentType.Image)
                            {
                                txt.AppendLine($"[图片附件：{attachment.FileName}]");
                                txt.AppendLine();
                            }
                        }
                    }
                    
                    txt.AppendLine(message.Content);
                    txt.AppendLine();
                    txt.AppendLine("----------------------------------------");
                    txt.AppendLine();
                }
            }

            txt.AppendLine($"导出时间：{DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            txt.AppendLine($"总计：{conversations.Count} 个对话");
            txt.AppendLine("由 AI调用平台 导出");

            return txt.ToString();
        }

        #endregion

        #region 托盘图标和热键

        /// <summary>
        /// 初始化托盘图标
        /// </summary>
        private void InitializeTrayIcon()
        {
            try
            {
                // 如果已存在，先清理
                if (_notifyIcon != null)
                {
                    _notifyIcon.Visible = false;
                    _notifyIcon.Dispose();
                    _notifyIcon = null;
                }

                _notifyIcon = new System.Windows.Forms.NotifyIcon();
                _notifyIcon.Text = "OMNINET（万智天网） - 双击显示窗口";
                
                // 尝试提取应用程序图标，失败则使用系统默认图标
                try
                {
                    var iconPath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                    _notifyIcon.Icon = System.Drawing.Icon.ExtractAssociatedIcon(iconPath);
                }
                catch
                {
                    // 使用系统默认应用程序图标
                    _notifyIcon.Icon = System.Drawing.SystemIcons.Application;
                }
                
                // 双击托盘图标恢复窗口
                _notifyIcon.DoubleClick += (s, e) => 
                {
                    Dispatcher.Invoke(() => ShowWindow());
                };
            
            // 创建右键菜单
            var contextMenu = new System.Windows.Forms.ContextMenuStrip();
            
            // 显示/隐藏窗口
            var toggleItem = new System.Windows.Forms.ToolStripMenuItem("显示/隐藏窗口");
            toggleItem.Click += (s, e) => ToggleWindow();
            toggleItem.Font = new System.Drawing.Font(toggleItem.Font, System.Drawing.FontStyle.Bold);
            contextMenu.Items.Add(toggleItem);
            
            contextMenu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            
            // 设置快捷键
            var settingsItem = new System.Windows.Forms.ToolStripMenuItem("⚙ 设置快捷键");
            settingsItem.Click += (s, e) => {
                ShowWindow();
                Application.Current.Dispatcher.InvokeAsync(() => {
                    _viewModel.OpenSettingsCommand.Execute(null);
                });
            };
            contextMenu.Items.Add(settingsItem);
            
            contextMenu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
            
            // 退出程序
            var exitItem = new System.Windows.Forms.ToolStripMenuItem("✕ 退出程序");
            exitItem.Click += (s, e) => {
                System.Diagnostics.Debug.WriteLine("✓ 从托盘菜单退出程序");
                PerformGracefulExitAndShutdown();
            };
            contextMenu.Items.Add(exitItem);
            
                _notifyIcon.ContextMenuStrip = contextMenu;
                
                // ⭐ 托盘图标先不显示，等主窗口真正显示后再显示（避免跳过启动页）
                _notifyIcon.Visible = false;
                
                System.Diagnostics.Debug.WriteLine("✓ 托盘图标已初始化（待激活）");
            }
            catch (Exception ex)
            {
                _notifyIcon = null;
                // 不在这里弹窗，留到 Loaded 事件统一处理
                System.Diagnostics.Debug.WriteLine($"✗ 托盘图标初始化失败：{ex.Message}");
            }
        }

        /// <summary>
        /// 初始化全局热键
        /// </summary>
        private void InitializeHotKey()
        {
            // 用户自定义热键
            _hotKeyHelper = new HotKeyHelper(this, 9000);
            RegisterHotKey();
            
            // ✅ Alt+Space 全局切换热键（固定）
            _altSpaceHotKey = new HotKeyHelper(this, 9001);
            RegisterAltSpaceHotKey();
        }

        /// <summary>
        /// 注册用户自定义热键（静默模式，失败不弹窗）
        /// </summary>
        public void RegisterHotKey()
        {
            try
            {
                var settings = _viewModel?.AppData?.TraySettings;
                if (settings != null && _hotKeyHelper != null && !string.IsNullOrEmpty(settings.HotKeyModifiers) && !string.IsNullOrEmpty(settings.HotKey))
                {
                    _hotKeyHelper.Unregister();
                    bool success = _hotKeyHelper.Register(
                        settings.HotKeyModifiers, 
                        settings.HotKey, 
                        ToggleWindow);
                    
                    // ⚠️ 静默失败，不弹窗（避免启动时干扰）
                    // 如果注册失败，用户在设置中点保存时会看到错误提示
                }
            }
            catch (Exception ex)
            {
                // 静默捕获异常，不弹窗
                System.Diagnostics.Debug.WriteLine($"用户热键注册失败：{ex.Message}");
            }
        }
        
        /// <summary>
        /// 注册 Alt+Space 全局切换热键（固定）
        /// </summary>
        private void RegisterAltSpaceHotKey()
        {
            try
            {
                if (_altSpaceHotKey != null)
                {
                    _altSpaceHotKey.Unregister();
                    bool success = _altSpaceHotKey.Register("Alt", "Space", ToggleWindow);
                    
                    if (success)
                    {
                        System.Diagnostics.Debug.WriteLine("✓ Alt+Space 全局快捷键注册成功");
                    }
                    else
                    {
                        System.Diagnostics.Debug.WriteLine("✗ Alt+Space 全局快捷键注册失败（可能被其他程序占用）");
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Alt+Space 热键注册异常：{ex.Message}");
            }
        }

        /// <summary>
        /// 切换窗口显示/隐藏（支持全局快捷键 Alt+Space）
        /// </summary>
        private void ToggleWindow()
        {
            // ⭐ 如果设置窗口打开，不触发隐藏（避免设置窗口闪退）
            foreach (Window window in Application.Current.Windows)
            {
                if (window is SettingsWindow && window.IsActive)
                {
                    System.Diagnostics.Debug.WriteLine("设置窗口打开中，忽略快捷键触发");
                    return; // 设置窗口打开时，不响应快捷键
                }
            }
            
            // 判断当前窗口状态
            if (IsVisible && WindowState != WindowState.Minimized)
            {
                // 窗口可见 → 隐藏到托盘
                System.Diagnostics.Debug.WriteLine("快捷键触发：隐藏窗口到托盘");
                HideWindow();
            }
            else
            {
                // 窗口隐藏 → 显示到桌面
                System.Diagnostics.Debug.WriteLine("快捷键触发：显示窗口到桌面");
                ShowWindow();
            }
        }

        /// <summary>
        /// 显示窗口（优化版，流畅无卡顿）
        /// </summary>
        private void ShowWindow()
        {
            // 重置防抖标志
            _isHiding = false;
            
            // 立即显示窗口
            Show();
            WindowState = WindowState.Normal;
            Activate();
            
            // 聚焦到窗口（确保可以立即使用）
            Focus();
            
            // ⭐ 托盘图标始终保持显示（不隐藏）
            // _notifyIcon.Visible = false; // ❌ 删除这行，保持托盘图标一直显示
        }

        /// <summary>
        /// 隐藏窗口到托盘（优化版，流畅无卡顿）
        /// </summary>
        private void HideWindow()
        {
            // 防抖：避免重复执行
            if (_isHiding) return;
            
            try
            {
                _isHiding = true;
                
                // 如果托盘图标不可用，静默降级到最小化到任务栏
                if (_notifyIcon == null || !_notifyIcon.Visible)
                {
                    WindowState = WindowState.Minimized;
                    return;
                }
                
                var settings = _viewModel?.AppData?.TraySettings;
                
                // 仅在首次隐藏时显示提示对话框（不阻塞后续操作）
                if (!_hasShownTrayTip && settings != null && settings.ShowTrayTip)
                {
                    _hasShownTrayTip = true; // 标记为已显示，避免重复弹窗
                    
                    var hotKeyText = !string.IsNullOrEmpty(settings.HotKeyModifiers) && !string.IsNullOrEmpty(settings.HotKey)
                        ? $"{settings.HotKeyModifiers}+{settings.HotKey}"
                        : "未设置";
                    
                    // 异步显示对话框，不阻塞隐藏操作
                    Dispatcher.InvokeAsync(() =>
                    {
                        var dialog = new TrayTipDialog(hotKeyText);
                        if (dialog.ShowDialog() == true && dialog.DontShowAgain)
                        {
                            settings.ShowTrayTip = false;
                            // 异步保存，不阻塞UI
                            Task.Run(() => _viewModel.SaveData());
                        }
                    }, System.Windows.Threading.DispatcherPriority.Background);
                }
                
                // ⭐ 确保托盘图标可见
                if (_notifyIcon != null)
                {
                    _notifyIcon.Visible = true;
                }
                
                // 立即隐藏窗口（不等待对话框）
                Hide();
                
                // 异步显示气泡提示（不阻塞）
                Task.Run(() =>
                {
                    try
                    {
                        _notifyIcon?.ShowBalloonTip(
                            2000,
                            "已隐藏到托盘",
                            "双击托盘图标可恢复窗口",
                            System.Windows.Forms.ToolTipIcon.Info);
                    }
                    catch
                    {
                        // 气泡提示失败不影响功能
                    }
                });
            }
            finally
            {
                // 延迟重置防抖标志（200ms后允许再次执行）
                Task.Run(async () =>
                {
                    await Task.Delay(200);
                    _isHiding = false;
                });
            }
        }

        /// <summary>
        /// 预加载设置窗口（在后台创建，提升打开速度）
        /// </summary>
        private void PreloadSettingsWindow()
        {
            try
            {
                if (_preloadedSettingsWindow == null && _viewModel?.AppData != null)
                {
                    _preloadedSettingsWindow = new SettingsWindow(_viewModel.AppData);
                    _preloadedSettingsWindow.Owner = this;
                    
                    // ⭐ 监听窗口关闭事件，改为隐藏而不是销毁
                    _preloadedSettingsWindow.Closing += (s, e) =>
                    {
                        // 如果不是真正关闭，则隐藏窗口
                        if (!_isReallyClosing)
                        {
                            e.Cancel = true;
                            _preloadedSettingsWindow.Hide();
                            System.Diagnostics.Debug.WriteLine("✓ 设置窗口已隐藏（保持实例）");
                        }
                    };
                    
                    System.Diagnostics.Debug.WriteLine("✓ 设置窗口实例已创建");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"✗ 预加载设置窗口失败：{ex.Message}");
            }
        }
        
        /// <summary>
        /// 显示预加载的设置窗口（供 ViewModel 调用）
        /// </summary>
        public bool? ShowPreloadedSettings()
        {
            try
            {
                // 如果预加载的窗口不存在，立即创建一个
                if (_preloadedSettingsWindow == null)
                {
                    PreloadSettingsWindow();
                }
                
                if (_preloadedSettingsWindow != null)
                {
                    // 显示窗口
                    _preloadedSettingsWindow.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                    var result = _preloadedSettingsWindow.ShowDialog();
                    System.Diagnostics.Debug.WriteLine($"✓ 设置窗口已显示，结果：{result}");
                    return result;
                }
                
                System.Diagnostics.Debug.WriteLine("⚠️ 设置窗口实例为 null");
                return null;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"✗ 显示设置窗口失败：{ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// 窗口状态变化（修复版，区分用户点击和自动触发）
        /// </summary>
        private void MainWindow_StateChanged(object sender, EventArgs e)
        {
            // 防抖：避免重复触发
            if (_isHiding) return;
            
            // ⚠️ 如果是用户点击最小化按钮触发的，不隐藏到托盘，保持正常最小化
            if (_isMinimizeButtonClicked)
            {
                return; // 让用户的点击行为正常执行，不干预
            }
            
            // ⚠️ 如果是从关闭确认对话框触发的，不干预（对话框已处理）
            if (_isFromCloseDialog)
            {
                return; // 对话框已经决定了行为，不再自动隐藏
            }
            
            var settings = _viewModel?.AppData?.TraySettings;
            
            // ✅ 只有在非用户主动操作的情况下，且启用了托盘功能时，才隐藏到托盘
            // 例如：用户通过任务栏右键菜单最小化、使用 Win+D 等
            if (WindowState == WindowState.Minimized && settings != null && settings.MinimizeToTray 
                && _notifyIcon != null && _notifyIcon.Visible)
            {
                // 延迟执行，避免与系统最小化动画冲突
                Dispatcher.InvokeAsync(() =>
                {
                    HideWindow();
                }, System.Windows.Threading.DispatcherPriority.Background);
            }
        }

        /// <summary>
        /// 窗口关闭（优化版，流畅无卡顿，带确认提示）
        /// </summary>
        private void MainWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            // 如果不是真正关闭，显示确认对话框
            if (!_isReallyClosing)
            {
                e.Cancel = true; // 先取消关闭
                
                // 显示关闭确认对话框
                var result = ShowCloseConfirmDialog();
                
                switch (result)
                {
                    case CloseAction.MinimizeToTray:
                        // 最小化到托盘
                        _isFromCloseDialog = true;
                        if (_notifyIcon != null && _notifyIcon.Visible)
                        {
                            HideWindow();
                        }
                        else
                        {
                            // 托盘不可用，降级到最小化到任务栏
                            WindowState = WindowState.Minimized;
                        }
                        // 延迟重置标志
                        Task.Run(async () =>
                        {
                            await Task.Delay(200);
                            _isFromCloseDialog = false;
                        });
                        break;
                        
                    case CloseAction.MinimizeToTaskbar:
                        // 最小化到任务栏（不隐藏到托盘）
                        _isFromCloseDialog = true;
                        WindowState = WindowState.Minimized;
                        // 延迟重置标志
                        Task.Run(async () =>
                        {
                            await Task.Delay(200);
                            _isFromCloseDialog = false;
                        });
                        break;
                        
                    case CloseAction.Exit:
                        // ⭐ 彻底退出前执行优雅关闭
                        PerformGracefulExitAndShutdown();
                        break;
                        
                    case CloseAction.Cancel:
                        // 取消关闭（什么都不做）
                        break;
                }
                
                return;
            }
            
            // 如果是真正关闭（_isReallyClosing = true），优雅关闭已在 PerformGracefulShutdownAsync 中完成
            // 这里不需要额外的清理代码
        }
        
        /// <summary>
        /// 关闭动作枚举
        /// </summary>
        private enum CloseAction
        {
            MinimizeToTray,      // 最小化到托盘
            MinimizeToTaskbar,   // 最小化到任务栏
            Exit,                // 彻底退出
            Cancel               // 取消
        }
        
        /// <summary>
        /// 显示关闭确认对话框（现代无边框设计，适应暗夜/明亮模式）
        /// </summary>
        private CloseAction ShowCloseConfirmDialog()
        {
            CloseAction selectedAction = CloseAction.Cancel;
            
            // ⭐ 判断当前主题模式
            var windowBgBrush = this.TryFindResource("WindowBackgroundBrush");
            bool isDarkMode = false;
            if (windowBgBrush is SolidColorBrush solidBrush)
            {
                isDarkMode = solidBrush.Color.R < 128;
            }
            else
            {
                var textBrush = this.TryFindResource("TextBrush") as SolidColorBrush;
                isDarkMode = textBrush != null && textBrush.Color.R > 180;
            }
            
            // 主题颜色定义
            var bgColor = isDarkMode ? Color.FromRgb(32, 32, 36) : Color.FromRgb(255, 255, 255);
            var cardBgColor = isDarkMode ? Color.FromRgb(44, 44, 50) : Color.FromRgb(248, 250, 252);
            var borderColor = isDarkMode ? Color.FromRgb(60, 60, 68) : Color.FromRgb(226, 232, 240);
            var textColor = isDarkMode ? Color.FromRgb(240, 240, 245) : Color.FromRgb(30, 41, 59);
            var textSecondaryColor = isDarkMode ? Color.FromRgb(160, 160, 175) : Color.FromRgb(100, 116, 139);
            var hoverBgColor = isDarkMode ? Color.FromRgb(55, 55, 62) : Color.FromRgb(241, 245, 249);
            
            var dialog = new Window
            {
                Title = "关闭确认",
                Width = 380,
                Height = 390,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                ResizeMode = ResizeMode.NoResize,
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent
            };
            
            // ✅ 键盘事件
            dialog.KeyDown += (s, args) =>
            {
                if (args.Key == Key.Escape)
                {
                    selectedAction = CloseAction.Cancel;
                    dialog.Close();
                }
            };
            
            // 主容器（带阴影效果）
            var mainBorder = new Border
            {
                Background = new SolidColorBrush(bgColor),
                BorderBrush = new SolidColorBrush(borderColor),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    BlurRadius = 20,
                    ShadowDepth = 4,
                    Opacity = isDarkMode ? 0.5 : 0.15,
                    Color = Colors.Black
                }
            };
            
            var rootGrid = new Grid();
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(52) }); // 标题栏
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 内容
            
            // ═══════════════════════════════════════════════════════════
            // 自定义标题栏
            // ═══════════════════════════════════════════════════════════
            var titleBar = new Border
            {
                Background = Brushes.Transparent,
                CornerRadius = new CornerRadius(16, 16, 0, 0)
            };
            titleBar.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 1) dialog.DragMove(); };
            
            var titleGrid = new Grid();
            
            // 标题图标和文字
            var titlePanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(20, 0, 0, 0)
            };
            
            var iconText = new TextBlock
            {
                Text = "💭",
                FontSize = 18,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            };
            titlePanel.Children.Add(iconText);
            
            var titleText = new TextBlock
            {
                Text = "确认操作",
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(textColor),
                VerticalAlignment = VerticalAlignment.Center
            };
            titlePanel.Children.Add(titleText);
            titleGrid.Children.Add(titlePanel);
            
            // 关闭按钮
            var closeBtn = new Button
            {
                Content = "✕",
                Width = 36,
                Height = 36,
                FontSize = 14,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = new SolidColorBrush(textSecondaryColor),
                Cursor = Cursors.Hand
            };
            
            // 关闭按钮模板
            var closeBtnTemplate = new ControlTemplate(typeof(Button));
            var closeBtnBorder = new System.Windows.FrameworkElementFactory(typeof(Border));
            closeBtnBorder.SetValue(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            closeBtnBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            var closeBtnContent = new System.Windows.FrameworkElementFactory(typeof(ContentPresenter));
            closeBtnContent.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            closeBtnContent.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            closeBtnBorder.AppendChild(closeBtnContent);
            closeBtnTemplate.VisualTree = closeBtnBorder;
            closeBtn.Template = closeBtnTemplate;
            
            closeBtn.MouseEnter += (s, e) =>
            {
                ((Button)s).Background = new SolidColorBrush(Color.FromRgb(239, 68, 68));
                ((Button)s).Foreground = Brushes.White;
            };
            closeBtn.MouseLeave += (s, e) =>
            {
                ((Button)s).Background = Brushes.Transparent;
                ((Button)s).Foreground = new SolidColorBrush(textSecondaryColor);
            };
            closeBtn.Click += (s, e) =>
            {
                selectedAction = CloseAction.Cancel;
                dialog.Close();
            };
            titleGrid.Children.Add(closeBtn);
            
            titleBar.Child = titleGrid;
            Grid.SetRow(titleBar, 0);
            rootGrid.Children.Add(titleBar);
            
            // ═══════════════════════════════════════════════════════════
            // 内容区域
            // ═══════════════════════════════════════════════════════════
            var contentPanel = new StackPanel
            {
                Margin = new Thickness(24, 0, 24, 24)
            };
            
            // 提示文字
            var hintText = new TextBlock
            {
                Text = "请选择关闭窗口后的操作方式：",
                FontSize = 13,
                Foreground = new SolidColorBrush(textSecondaryColor),
                Margin = new Thickness(0, 0, 0, 16)
            };
            contentPanel.Children.Add(hintText);
            
            // ═══════════════════════════════════════════════════════════
            // 选项按钮区域
            // ═══════════════════════════════════════════════════════════
            var optionsPanel = new StackPanel();
            
            // 按钮模板（圆角卡片风格）
            Func<string, string, string, Color, Action, Border> createOptionCard = (icon, title, desc, accentColor, onClick) =>
            {
                var card = new Border
                {
                    Background = new SolidColorBrush(cardBgColor),
                    BorderBrush = new SolidColorBrush(borderColor),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Margin = new Thickness(0, 0, 0, 10),
                    Padding = new Thickness(14, 12, 14, 12),
                    Cursor = Cursors.Hand
                };
                
                var cardGrid = new Grid();
                cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(36) });
                cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                cardGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
                
                // 图标圆圈
                var iconBorder = new Border
                {
                    Width = 32,
                    Height = 32,
                    CornerRadius = new CornerRadius(16),
                    Background = new SolidColorBrush(Color.FromArgb(30, accentColor.R, accentColor.G, accentColor.B)),
                    VerticalAlignment = VerticalAlignment.Center
                };
                var iconTb = new TextBlock
                {
                    Text = icon,
                    FontSize = 14,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                iconBorder.Child = iconTb;
                Grid.SetColumn(iconBorder, 0);
                cardGrid.Children.Add(iconBorder);
                
                // 文字区域
                var textPanel = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(6, 0, 0, 0)
                };
                var titleTb = new TextBlock
                {
                    Text = title,
                    FontSize = 14,
                    FontWeight = FontWeights.Medium,
                    Foreground = new SolidColorBrush(textColor)
                };
                textPanel.Children.Add(titleTb);
                
                if (!string.IsNullOrEmpty(desc))
                {
                    var descTb = new TextBlock
                    {
                        Text = desc,
                        FontSize = 11,
                        Foreground = new SolidColorBrush(textSecondaryColor),
                        Margin = new Thickness(0, 2, 0, 0)
                    };
                    textPanel.Children.Add(descTb);
                }
                Grid.SetColumn(textPanel, 1);
                cardGrid.Children.Add(textPanel);
                
                // 箭头
                var arrowTb = new TextBlock
                {
                    Text = "›",
                    FontSize = 18,
                    Foreground = new SolidColorBrush(textSecondaryColor),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(arrowTb, 2);
                cardGrid.Children.Add(arrowTb);
                
                card.Child = cardGrid;
                
                // 悬停效果
                card.MouseEnter += (s, e) =>
                {
                    card.Background = new SolidColorBrush(hoverBgColor);
                    card.BorderBrush = new SolidColorBrush(accentColor);
                };
                card.MouseLeave += (s, e) =>
                {
                    card.Background = new SolidColorBrush(cardBgColor);
                    card.BorderBrush = new SolidColorBrush(borderColor);
                };
                card.MouseLeftButtonUp += (s, e) => onClick();
                
                return card;
            };
            
            // 最小化到托盘
            var trayCard = createOptionCard("🔽", "最小化到托盘", "程序在后台运行，可通过托盘图标恢复",
                Color.FromRgb(34, 197, 94), () =>
                {
                    selectedAction = CloseAction.MinimizeToTray;
                    dialog.Close();
                });
            optionsPanel.Children.Add(trayCard);
            
            // 最小化到任务栏
            var taskbarCard = createOptionCard("📥", "最小化到任务栏", "窗口保留在任务栏中",
                Color.FromRgb(59, 130, 246), () =>
                {
                    selectedAction = CloseAction.MinimizeToTaskbar;
                    dialog.Close();
                });
            optionsPanel.Children.Add(taskbarCard);
            
            // 彻底退出
            var exitCard = createOptionCard("⏻", "彻底退出程序", "关闭程序并释放所有资源",
                Color.FromRgb(239, 68, 68), () =>
                {
                    selectedAction = CloseAction.Exit;
                    dialog.Close();
                });
            optionsPanel.Children.Add(exitCard);
            
            contentPanel.Children.Add(optionsPanel);
            
            // ═══════════════════════════════════════════════════════════
            // 取消按钮
            // ═══════════════════════════════════════════════════════════
            var cancelBtn = new Button
            {
                Content = "取消",
                Height = 36,
                FontSize = 13,
                Margin = new Thickness(0, 6, 0, 0),
                Background = new SolidColorBrush(isDarkMode ? Color.FromRgb(55, 55, 62) : Color.FromRgb(241, 245, 249)),
                Foreground = new SolidColorBrush(textSecondaryColor),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            
            var cancelBtnTemplate = new ControlTemplate(typeof(Button));
            var cancelBtnBorder = new System.Windows.FrameworkElementFactory(typeof(Border));
            cancelBtnBorder.SetValue(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            cancelBtnBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            var cancelBtnContent = new System.Windows.FrameworkElementFactory(typeof(ContentPresenter));
            cancelBtnContent.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cancelBtnContent.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            cancelBtnBorder.AppendChild(cancelBtnContent);
            cancelBtnTemplate.VisualTree = cancelBtnBorder;
            cancelBtn.Template = cancelBtnTemplate;
            
            cancelBtn.MouseEnter += (s, e) =>
            {
                ((Button)s).Background = new SolidColorBrush(isDarkMode ? Color.FromRgb(70, 70, 78) : Color.FromRgb(226, 232, 240));
            };
            cancelBtn.MouseLeave += (s, e) =>
            {
                ((Button)s).Background = new SolidColorBrush(isDarkMode ? Color.FromRgb(55, 55, 62) : Color.FromRgb(241, 245, 249));
            };
            cancelBtn.Click += (s, e) =>
            {
                selectedAction = CloseAction.Cancel;
                dialog.Close();
            };
            contentPanel.Children.Add(cancelBtn);
            
            Grid.SetRow(contentPanel, 1);
            rootGrid.Children.Add(contentPanel);
            
            mainBorder.Child = rootGrid;
            dialog.Content = mainBorder;
            
            dialog.ShowDialog();
            
            return selectedAction;
        }

        /// <summary>
        /// 切换快捷键列表显示/隐藏
        /// </summary>
        private void ToggleKeyboardShortcuts()
        {
            // 如果窗口已经打开，关闭它
            if (_shortcutsWindow != null)
            {
                _shortcutsWindow.Close();
                _shortcutsWindow = null;
                return;
            }
            
            // 否则，显示快捷键列表
            ShowKeyboardShortcuts();
        }
        
        /// <summary>
        /// 显示快捷键列表对话框（跟随主题的无边框设计）
        /// </summary>
        private void ShowKeyboardShortcuts()
        {
            var dialog = new Window
            {
                Width = 650,
                SizeToContent = SizeToContent.Height,  // ⭐ 自适应内容高度
                MinWidth = 550,  // 最小宽度
                MaxHeight = 800, // ⭐ 最大高度限制（防止内容过多超出屏幕）
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                ResizeMode = ResizeMode.NoResize,  // ⭐ 禁止手动调整大小（自动适配）
                WindowStyle = WindowStyle.None,  // 无边框
                AllowsTransparency = true,       // 透明
                Background = Brushes.Transparent // 透明背景
            };
            
            // 保存窗口实例引用
            _shortcutsWindow = dialog;
            
            // 监听窗口关闭事件，清理引用
            dialog.Closed += (s, e) =>
            {
                if (_shortcutsWindow == dialog)
                {
                    _shortcutsWindow = null;
                }
            };
            
            // ESC 键或 Ctrl + / 关闭对话框
            dialog.KeyDown += (s, args) =>
            {
                // ESC 键关闭
                if (args.Key == Key.Escape)
                {
                    dialog.Close();
                    args.Handled = true;
                }
                
                // Ctrl + / 切换关闭
                if (args.Key == Key.OemQuestion && Keyboard.Modifiers == ModifierKeys.Control)
                {
                    dialog.Close();
                    args.Handled = true;
                }
            };
            
            // ✅ 创建圆角边框容器（跟随主题）
            var mainBorder = new Border
            {
                Background = this.TryFindResource("WindowBackgroundBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(255, 255, 255)),
                BorderBrush = this.TryFindResource("BorderBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(220, 220, 220)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12)
            };
            
            var containerGrid = new Grid();
            
            // 添加自定义标题栏（可拖动）- ⭐ 设置高层级确保可点击
            var titleBar = new Border
            {
                Height = 50,
                Background = this.TryFindResource("SidebarBackgroundBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(250, 250, 250)),
                BorderBrush = this.TryFindResource("BorderBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(220, 220, 220)),
                BorderThickness = new Thickness(0, 0, 0, 1),
                CornerRadius = new CornerRadius(12, 12, 0, 0),
                VerticalAlignment = VerticalAlignment.Top
            };
            Panel.SetZIndex(titleBar, 10); // ⭐ 设置最高层级
            
            // 标题栏内容
            var titleGrid = new Grid();
            
            // 标题文字
            var titleText = new TextBlock
            {
                Text = "⌨️ 键盘快捷方式",
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = this.TryFindResource("TextBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(51, 51, 51)),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(20, 0, 0, 0)
            };
            titleGrid.Children.Add(titleText);
            
            // 关闭按钮（修复点击事件）
            var closeButton = new Button
            {
                Content = "✕",
                Width = 40,
                Height = 40,
                FontSize = 18,
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = this.TryFindResource("TextSecondaryBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(128, 128, 128)),
                Cursor = Cursors.Hand
            };
            
            // ✅ 修复：使用强引用，确保事件不会失效
            closeButton.Click += (s, e) => 
            {
                e.Handled = true;
                dialog.Close();
            };
            
            // 鼠标悬停效果
            closeButton.MouseEnter += (s, e) =>
            {
                ((Button)s).Background = new SolidColorBrush(Color.FromRgb(232, 17, 35));
                ((Button)s).Foreground = Brushes.White;
            };
            closeButton.MouseLeave += (s, e) =>
            {
                ((Button)s).Background = Brushes.Transparent;
                ((Button)s).Foreground = this.TryFindResource("TextSecondaryBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(128, 128, 128));
            };
            
            titleGrid.Children.Add(closeButton);
            titleBar.Child = titleGrid;
            
            // 标题栏可拖动
            titleBar.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ClickCount == 1)
                {
                    dialog.DragMove();
                }
            };
            
            containerGrid.Children.Add(titleBar);
            
            // 主内容区域
            var mainPanel = new StackPanel
            {
                Margin = new Thickness(25, 15, 25, 25) // ⭐ 左右下留边距，顶部小边距（ScrollViewer已留出标题栏空间）
            };
            
            // 创建快捷键列表
            var shortcuts = new[]
            {
                new { Category = "对话管理", Items = new[]
                    {
                        new { Keys = "Ctrl + Shift + O", Description = "打开新聊天" },
                        new { Keys = "Ctrl + Shift + Backspace", Description = "删除当前聊天" },
                        new { Keys = "F2", Description = "重命名当前对话" },
                        new { Keys = "↑ / ↓", Description = "上下选择对话列表" },
                        new { Keys = "Ctrl + A", Description = "全选对话列表（聚焦对话列表时）" }
                    }
                },
                new { Category = "消息输入", Items = new[]
                    {
                        new { Keys = "Ctrl + Enter", Description = "发送消息" },
                        new { Keys = "Enter", Description = "换行（不发送）" }
                    }
                },
                new { Category = "界面操作", Items = new[]
                    {
                        new { Keys = "Ctrl + Shift + S", Description = "切换边栏显示/隐藏" },
                        new { Keys = "Shift + Esc", Description = "聚焦到输入框" },
                        new { Keys = "ESC", Description = "弹出退出确认窗口" },
                        new { Keys = "ESC + ESC", Description = "快速双击直接退出程序" }
                    }
                },
                new { Category = "设置与帮助", Items = new[]
                    {
                        new { Keys = "Ctrl + Shift + I", Description = "打开设置" },
                        new { Keys = "Ctrl + /", Description = "显示或隐藏快捷键列表" }
                    }
                },
                new { Category = "全局快捷键", Items = new[]
                    {
                        new { Keys = "Alt + Space", Description = "全局唤起窗口（系统任何位置）" }
                    }
                }
            };
            
            // 渲染快捷键列表（跟随主题，紧凑布局）
            bool isFirst = true;
            foreach (var category in shortcuts)
            {
                // 分类标题（跟随主题颜色）
                var categoryTitle = new TextBlock
                {
                    Text = category.Category,
                    FontSize = 15,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Color.FromRgb(33, 150, 243)), // 保持蓝色强调
                    Margin = isFirst ? new Thickness(0, 0, 0, 8) : new Thickness(0, 12, 0, 8) // 第一个分类上边距为0
                };
                isFirst = false;
                mainPanel.Children.Add(categoryTitle);
                
                // 分类下的快捷键项
                foreach (var item in category.Items)
                {
                    var itemGrid = new Grid
                    {
                        Margin = new Thickness(0, 4, 0, 4) // 紧凑间距
                    };
                    itemGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
                    itemGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    
                    // 快捷键
                    var keysPanel = new StackPanel
                    {
                        Orientation = System.Windows.Controls.Orientation.Horizontal
                    };
                    
                    foreach (var key in item.Keys.Split(new[] { " + " }, StringSplitOptions.None))
                    {
                        if (keysPanel.Children.Count > 0)
                        {
                            keysPanel.Children.Add(new TextBlock
                            {
                                Text = "+",
                                Margin = new Thickness(5, 0, 5, 0),
                                VerticalAlignment = VerticalAlignment.Center,
                                Foreground = this.TryFindResource("TextSecondaryBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(128, 128, 128))
                            });
                        }
                        
                        var keyBorder = new Border
                        {
                            Background = this.TryFindResource("InputBackgroundBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(255, 255, 255)),
                            BorderBrush = this.TryFindResource("BorderBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(200, 200, 200)),
                            BorderThickness = new Thickness(1),
                            CornerRadius = new CornerRadius(4),
                            Padding = new Thickness(8, 4, 8, 4),
                            Child = new TextBlock
                            {
                                Text = key.Trim(),
                                FontSize = 12,
                                FontWeight = FontWeights.Medium,
                                Foreground = this.TryFindResource("TextBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(51, 51, 51))
                            }
                        };
                        keysPanel.Children.Add(keyBorder);
                    }
                    
                    Grid.SetColumn(keysPanel, 0);
                    itemGrid.Children.Add(keysPanel);
                    
                    // 描述（跟随主题颜色）
                    var description = new TextBlock
                    {
                        Text = item.Description,
                        FontSize = 14,
                        Foreground = this.TryFindResource("TextBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(85, 85, 85)),
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    Grid.SetColumn(description, 1);
                    itemGrid.Children.Add(description);
                    
                    mainPanel.Children.Add(itemGrid);
                }
            }
            
            // 底部提示（跟随主题颜色）
            // ⭐ 判断当前是暗黑还是明亮模式（安全处理壁纸背景情况）
            var windowBgBrush = this.TryFindResource("WindowBackgroundBrush");
            bool isDarkMode = false;
            if (windowBgBrush is SolidColorBrush solidBrush)
            {
                isDarkMode = solidBrush.Color.R < 128; // 简单判断：背景色较暗则为暗黑模式
            }
            else
            {
                // 壁纸模式下，通过 TextBrush 判断主题（暗黑模式下文字为浅色）
                var textBrush = this.TryFindResource("TextBrush") as SolidColorBrush;
                isDarkMode = textBrush != null && textBrush.Color.R > 180;
            }
            
            var tipBorder = new Border
            {
                Background = isDarkMode 
                    ? new SolidColorBrush(Color.FromArgb(80, 33, 150, 243))  // 暗黑模式：半透明蓝色
                    : new SolidColorBrush(Color.FromRgb(232, 240, 254)),     // 明亮模式：浅蓝色
                BorderBrush = isDarkMode
                    ? new SolidColorBrush(Color.FromRgb(70, 130, 200))       // 暗黑模式：深蓝色边框
                    : new SolidColorBrush(Color.FromRgb(33, 150, 243)),      // 明亮模式：蓝色边框
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 15, 0, 0)
            };
            
            var tipText = new TextBlock
            {
                Text = "💡 提示：按 Esc 键或点击右上角 ✕ 关闭窗口",
                FontSize = 12,
                Foreground = isDarkMode
                    ? new SolidColorBrush(Color.FromRgb(120, 180, 255))  // 暗黑模式：浅蓝色文字
                    : new SolidColorBrush(Color.FromRgb(33, 150, 243))   // 明亮模式：蓝色文字
            };
            tipBorder.Child = tipText;
            mainPanel.Children.Add(tipBorder);
            
            // ⭐ 直接使用内容面板，不使用 ScrollViewer（自适应高度，无滚动条）
            var contentContainer = new Border
            {
                Child = mainPanel,
                Margin = new Thickness(0, 50, 0, 0) // ⭐ 从标题栏下方开始，不覆盖标题栏
            };
            Panel.SetZIndex(contentContainer, 0); // ⭐ 设置低层级，避免覆盖标题栏
            
            containerGrid.Children.Add(contentContainer);
            mainBorder.Child = containerGrid;
            dialog.Content = mainBorder;
            
            // ⭐ 使用 Show() 而不是 ShowDialog()，让窗口变成非模态
            // 这样主窗口才能接收 Ctrl + / 来关闭快捷键列表
            dialog.Show();
        }
        
        /// <summary>
        /// 为对话框添加调整大小的边框（8个方向）
        /// </summary>
        private void AddResizeBorders(Grid grid, Window window)
        {
            const int resizeBorderThickness = 5;
            
            // 上边
            var topBorder = new Border
            {
                Background = Brushes.Transparent,
                Height = resizeBorderThickness,
                VerticalAlignment = VerticalAlignment.Top,
                Cursor = Cursors.SizeNS
            };
            Panel.SetZIndex(topBorder, 5); // ⭐ 设置较高层级，确保可以拖动调整大小
            topBorder.MouseLeftButtonDown += (s, e) => ResizeDialogWindow(window, ResizeDirection.Top);
            grid.Children.Add(topBorder);
            
            // 下边
            var bottomBorder = new Border
            {
                Background = Brushes.Transparent,
                Height = resizeBorderThickness,
                VerticalAlignment = VerticalAlignment.Bottom,
                Cursor = Cursors.SizeNS
            };
            Panel.SetZIndex(bottomBorder, 5);
            bottomBorder.MouseLeftButtonDown += (s, e) => ResizeDialogWindow(window, ResizeDirection.Bottom);
            grid.Children.Add(bottomBorder);
            
            // 左边
            var leftBorder = new Border
            {
                Background = Brushes.Transparent,
                Width = resizeBorderThickness,
                HorizontalAlignment = HorizontalAlignment.Left,
                Cursor = Cursors.SizeWE
            };
            Panel.SetZIndex(leftBorder, 5);
            leftBorder.MouseLeftButtonDown += (s, e) => ResizeDialogWindow(window, ResizeDirection.Left);
            grid.Children.Add(leftBorder);
            
            // 右边
            var rightBorder = new Border
            {
                Background = Brushes.Transparent,
                Width = resizeBorderThickness,
                HorizontalAlignment = HorizontalAlignment.Right,
                Cursor = Cursors.SizeWE
            };
            Panel.SetZIndex(rightBorder, 5);
            rightBorder.MouseLeftButtonDown += (s, e) => ResizeDialogWindow(window, ResizeDirection.Right);
            grid.Children.Add(rightBorder);
            
            // 左上角
            var topLeftBorder = new Border
            {
                Background = Brushes.Transparent,
                Width = 8,
                Height = 8,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Cursor = Cursors.SizeNWSE
            };
            Panel.SetZIndex(topLeftBorder, 5);
            topLeftBorder.MouseLeftButtonDown += (s, e) => ResizeDialogWindow(window, ResizeDirection.TopLeft);
            grid.Children.Add(topLeftBorder);
            
            // 右上角
            var topRightBorder = new Border
            {
                Background = Brushes.Transparent,
                Width = 8,
                Height = 8,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Cursor = Cursors.SizeNESW
            };
            Panel.SetZIndex(topRightBorder, 5);
            topRightBorder.MouseLeftButtonDown += (s, e) => ResizeDialogWindow(window, ResizeDirection.TopRight);
            grid.Children.Add(topRightBorder);
            
            // 左下角
            var bottomLeftBorder = new Border
            {
                Background = Brushes.Transparent,
                Width = 8,
                Height = 8,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Bottom,
                Cursor = Cursors.SizeNESW
            };
            Panel.SetZIndex(bottomLeftBorder, 5);
            bottomLeftBorder.MouseLeftButtonDown += (s, e) => ResizeDialogWindow(window, ResizeDirection.BottomLeft);
            grid.Children.Add(bottomLeftBorder);
            
            // 右下角
            var bottomRightBorder = new Border
            {
                Background = Brushes.Transparent,
                Width = 8,
                Height = 8,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Cursor = Cursors.SizeNWSE
            };
            Panel.SetZIndex(bottomRightBorder, 5);
            bottomRightBorder.MouseLeftButtonDown += (s, e) => ResizeDialogWindow(window, ResizeDirection.BottomRight);
            grid.Children.Add(bottomRightBorder);
        }
        
        /// <summary>
        /// 调整对话框窗口大小
        /// </summary>
        private void ResizeDialogWindow(Window window, ResizeDirection direction)
        {
            try
            {
                var hwndSource = System.Windows.PresentationSource.FromVisual(window) as System.Windows.Interop.HwndSource;
                if (hwndSource != null)
                {
                    NativeMethods.SendMessage(hwndSource.Handle, 0x112, (IntPtr)(61440 + direction), IntPtr.Zero);
                }
            }
            catch { }
        }

        #endregion

        #region 可编辑ComboBox处理

        /// <summary>
        /// 全局鼠标点击事件 - 用于关闭下拉框
        /// </summary>
        private void Window_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            // 检查 GroupComboBox 是否打开
            if (GroupComboBox == null || !GroupComboBox.IsDropDownOpen)
                return;

            try
            {
                // 获取鼠标点击位置
                var mousePosition = e.GetPosition(this);
                
                // 使用HitTest来找到点击位置的元素
                DependencyObject hitElement = null;
                VisualTreeHelper.HitTest(
                    this,
                    null,
                    (result) =>
                    {
                        hitElement = result.VisualHit;
                        return HitTestResultBehavior.Stop;
                    },
                    new PointHitTestParameters(mousePosition)
                );

                // 检查是否点击在Popup内
                if (hitElement != null)
                {
                    // 检查是否在ComboBox或其Popup内
                    bool isInsideComboBox = IsVisualDescendant(hitElement, GroupComboBox);
                    
                    // 检查是否是Popup内的元素（通过名称识别）
                    bool isInsidePopup = CheckIfInsidePopup(hitElement);
                    
                    System.Diagnostics.Debug.WriteLine($"点击检测: isInsideComboBox={isInsideComboBox}, isInsidePopup={isInsidePopup}");
                    
                    if (!isInsideComboBox && !isInsidePopup)
                    {
                        System.Diagnostics.Debug.WriteLine("关闭下拉框");
                        GroupComboBox.IsDropDownOpen = false;
                    }
                    else
                    {
                        System.Diagnostics.Debug.WriteLine("点击在内部，保持打开");
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"下拉框关闭检测异常: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 检查元素是否在Popup内（通过查找特定的父元素名称）
        /// </summary>
        private bool CheckIfInsidePopup(DependencyObject element)
        {
            var current = element;
            int maxDepth = 20; // 防止无限循环
            int depth = 0;
            
            while (current != null && depth < maxDepth)
            {
                depth++;
                
                // 检查是否是ComboBoxItem
                if (current is ComboBoxItem)
                {
                    System.Diagnostics.Debug.WriteLine("找到 ComboBoxItem");
                    return true;
                }
                
                // 检查是否是新增分组按钮
                if (current is Button btn)
                {
                    if (btn.Name == "AddGroupButtonInDropdown")
                    {
                        System.Diagnostics.Debug.WriteLine("找到 AddGroupButtonInDropdown");
                        return true;
                    }
                }
                
                // 检查是否是Border（Popup的容器）
                if (current is Border border && border.Name == "DropDown")
                {
                    System.Diagnostics.Debug.WriteLine("找到 DropDown Border");
                    return true;
                }
                
                // 向上查找
                try
                {
                    var parent = VisualTreeHelper.GetParent(current);
                    if (parent == null)
                        parent = LogicalTreeHelper.GetParent(current);
                    current = parent;
                }
                catch
                {
                    break;
                }
            }
            
            return false;
        }
        
        /// <summary>
        /// 检查元素是否是另一个元素的可视后代
        /// </summary>
        private bool IsVisualDescendant(DependencyObject child, DependencyObject parent)
        {
            if (child == null || parent == null)
                return false;
                
            var current = child;
            int maxDepth = 20;
            int depth = 0;
            
            while (current != null && depth < maxDepth)
            {
                depth++;
                if (current == parent)
                    return true;
                    
                try
                {
                    current = VisualTreeHelper.GetParent(current);
                }
                catch
                {
                    break;
                }
            }
            
            return false;
        }
        
        /// <summary>
        /// 处理外部点击事件
        /// </summary>
        private void OnPreviewMouseDownOutsideCapturedElement(object sender, MouseButtonEventArgs e)
        {
            // 这个方法用于处理特殊的外部点击情况
        }
        
        /// <summary>
        /// Popup打开事件 - 监听外部点击
        /// </summary>
        private void Popup_Opened(object sender, EventArgs e)
        {
            try
            {
                // ⚠️ 智能焦点跟随已禁用，无需暂停
                /*
                // ⭐ 暂停智能焦点跟随，避免抢夺焦点导致Popup关闭
                if (_focusTrackingTimer != null && _focusTrackingTimer.IsEnabled)
                {
                    _focusTrackingTimer.Stop();
                    System.Diagnostics.Debug.WriteLine("⏸️ 智能焦点跟随已暂停（Popup打开）");
                }
                */
                
                // ⭐ 监听全局鼠标点击，用于检测外部点击
                this.PreviewMouseDown += Window_PreviewMouseDownForPopup;
                
                System.Diagnostics.Debug.WriteLine("✅ Popup已打开 - 监听外部点击");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Popup打开异常: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Popup关闭事件 - 清理资源
        /// </summary>
        private void Popup_Closed(object sender, EventArgs e)
        {
            try
            {
                // ⚠️ 智能焦点跟随已禁用，无需恢复
                /*
                // ⭐ 恢复智能焦点跟随
                if (_focusTrackingTimer != null && !_focusTrackingTimer.IsEnabled)
                {
                    _focusTrackingTimer.Start();
                    System.Diagnostics.Debug.WriteLine("▶️ 智能焦点跟随已恢复（Popup关闭）");
                }
                */
                
                // ⭐ 移除全局鼠标点击监听
                this.PreviewMouseDown -= Window_PreviewMouseDownForPopup;
                
                System.Diagnostics.Debug.WriteLine("❌ Popup已关闭 - 清理完成");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Popup关闭异常: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 窗口全局鼠标点击事件 - 用于检测Popup外部点击
        /// </summary>
        private void Window_PreviewMouseDownForPopup(object sender, MouseButtonEventArgs e)
        {
            if (GroupComboBox == null || !GroupComboBox.IsDropDownOpen)
                return;
            
            try
            {
                var originalSource = e.OriginalSource as DependencyObject;
                
                // 检查点击是否在 ComboBox 或其 Popup 内部
                bool isInsideComboBox = IsElementInsideControl(originalSource, GroupComboBox);
                
                if (!isInsideComboBox)
                {
                    // 点击在外部，关闭下拉框
                    GroupComboBox.IsDropDownOpen = false;
                    System.Diagnostics.Debug.WriteLine("🔽 点击外部，关闭下拉框");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine("🔼 点击在下拉框内部，保持打开");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"外部点击检测异常: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 检查元素是否在指定控件内部
        /// </summary>
        private bool IsElementInsideControl(DependencyObject element, Control control)
        {
            if (element == null || control == null)
                return false;
            
            var current = element;
            int maxDepth = 30;
            int depth = 0;
            
            while (current != null && depth < maxDepth)
            {
                depth++;
                
                if (current == control)
                    return true;
                
                // 检查是否是 ComboBox 的 Popup
                if (current is System.Windows.Controls.Primitives.Popup popup)
                {
                    // 检查这个 Popup 是否属于我们的 ComboBox
                    var popupParent = popup.PlacementTarget;
                    if (popupParent != null && IsElementInsideControl(popupParent, control))
                        return true;
                }
                
                try
                {
                    var parent = VisualTreeHelper.GetParent(current);
                    if (parent == null)
                        parent = LogicalTreeHelper.GetParent(current);
                    current = parent;
                }
                catch
                {
                    break;
                }
            }
            
            return false;
        }
        
        /// <summary>
        /// 在可视树中查找指定类型的父元素
        /// </summary>
        private T FindVisualParent<T>(DependencyObject child) where T : DependencyObject
        {
            while (child != null)
            {
                if (child is T parent)
                    return parent;
                    
                child = VisualTreeHelper.GetParent(child);
            }
            return null;
        }
        
        /// <summary>
        /// 下拉框边框的PreviewMouseDown事件（保留用于调试）
        /// </summary>
        private void DropDownBorder_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            System.Diagnostics.Debug.WriteLine("DropDownBorder PreviewMouseDown - 不做任何处理");
            // 不处理事件，让鼠标事件正常传递到子元素
        }

        /// <summary>
        /// 可编辑文本框获得焦点时打开下拉列表
        /// </summary>
        private void EditableTextBox_GotFocus(object sender, RoutedEventArgs e)
        {
            var textBox = sender as TextBox;
            if (textBox != null)
            {
                // 查找父级ComboBox
                var comboBox = FindParent<ComboBox>(textBox);
                if (comboBox != null && !comboBox.IsDropDownOpen)
                {
                    comboBox.IsDropDownOpen = true;
                }
            }
        }

        /// <summary>
        /// 查找父级控件
        /// </summary>
        private T FindParent<T>(DependencyObject child) where T : DependencyObject
        {
            var parent = System.Windows.Media.VisualTreeHelper.GetParent(child);
            if (parent == null) return null;
            
            if (parent is T typedParent)
                return typedParent;
            else
                return FindParent<T>(parent);
        }

        #endregion

        #region 窗口控制功能

        /// <summary>
        /// 标题栏拖动窗口
        /// </summary>
        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                // 双击标题栏切换最大化/还原
                MaximizeWindow_Click(null, null);
            }
            else
            {
                // 单击拖动窗口
                if (WindowState == WindowState.Maximized)
                {
                    // 如果是最大化状态，还原后调整位置
                    var point = PointToScreen(e.GetPosition(this));
                    WindowState = WindowState.Normal;
                    Left = point.X - (RestoreBounds.Width / 2);
                    Top = point.Y - 20;
                }
                DragMove();
            }
        }

        /// <summary>
        /// 最小化窗口（修复版，始终最小化到任务栏）
        /// </summary>
        private void MinimizeWindow_Click(object sender, RoutedEventArgs e)
        {
            // 防抖：避免重复点击
            if (_isHiding) return;
            
            // ✅ 最小化按钮始终最小化到任务栏（符合Windows标准行为）
            // 标记是点击最小化按钮触发的，避免 StateChanged 事件干扰
            _isMinimizeButtonClicked = true;
            WindowState = WindowState.Minimized;
            
            // 延迟重置标志（给 StateChanged 事件足够的时间检测）
            Task.Run(async () =>
            {
                await Task.Delay(100);
                _isMinimizeButtonClicked = false;
            });
        }

        /// <summary>
        /// 最大化/还原窗口
        /// </summary>
        private void MaximizeWindow_Click(object sender, RoutedEventArgs e)
        {
            if (WindowState == WindowState.Maximized)
            {
                WindowState = WindowState.Normal;
            }
            else
            {
                WindowState = WindowState.Maximized;
            }
            UpdateMaximizeButton();
        }

        /// <summary>
        /// 更新最大化按钮图标
        /// </summary>
        private void UpdateMaximizeButton()
        {
            if (MaximizeIcon != null)
            {
                if (WindowState == WindowState.Maximized)
                {
                    // 最大化状态 - 使用双框图标
                    MaximizeIcon.Text = "❐";
                    MaximizeIcon.FontSize = 18;
                    MaximizeIcon.Margin = new Thickness(0, -3, 0, 0);
                    MaximizeButton.ToolTip = "还原";
                }
                else
                {
                    // 正常状态 - 使用单框图标
                    MaximizeIcon.Text = "□";
                    MaximizeIcon.FontSize = 20;
                    MaximizeIcon.Margin = new Thickness(0, -4, 0, 0);
                    MaximizeButton.ToolTip = "最大化";
                }
            }
        }

        /// <summary>
        /// 关闭窗口（优化版，流畅无卡顿）
        /// </summary>
        private void CloseWindow_Click(object sender, RoutedEventArgs e)
        {
            // 防抖：避免重复点击
            if (_isHiding) return;
            
            // 直接调用 Close()，由 MainWindow_Closing 事件处理逻辑
            Close();
        }

        /// <summary>
        /// 调整窗口大小
        /// </summary>
        private void ResizeWindow(object sender, MouseButtonEventArgs e)
        {
            var rectangle = sender as System.Windows.Shapes.Rectangle;
            if (rectangle != null)
            {
                var direction = rectangle.Tag.ToString();
                ResizeDirection resizeDirection = ResizeDirection.Right;

                switch (direction)
                {
                    case "Top": resizeDirection = ResizeDirection.Top; break;
                    case "Bottom": resizeDirection = ResizeDirection.Bottom; break;
                    case "Left": resizeDirection = ResizeDirection.Left; break;
                    case "Right": resizeDirection = ResizeDirection.Right; break;
                    case "TopLeft": resizeDirection = ResizeDirection.TopLeft; break;
                    case "TopRight": resizeDirection = ResizeDirection.TopRight; break;
                    case "BottomLeft": resizeDirection = ResizeDirection.BottomLeft; break;
                    case "BottomRight": resizeDirection = ResizeDirection.BottomRight; break;
                }

                ResizeWindowHelper(resizeDirection);
            }
        }

        /// <summary>
        /// 调整窗口大小辅助方法
        /// </summary>
        private void ResizeWindowHelper(ResizeDirection direction)
        {
            try
            {
                var hwndSource = PresentationSource.FromVisual(this) as System.Windows.Interop.HwndSource;
                if (hwndSource != null)
                {
                    NativeMethods.SendMessage(hwndSource.Handle, 0x112, (IntPtr)(61440 + direction), IntPtr.Zero);
                }
            }
            catch { }
        }

        /// <summary>
        /// 窗口调整方向枚举
        /// </summary>
        private enum ResizeDirection
        {
            Left = 1,
            Right = 2,
            Top = 3,
            TopLeft = 4,
            TopRight = 5,
            Bottom = 6,
            BottomLeft = 7,
            BottomRight = 8,
        }

        /// <summary>
        /// Windows API 调用
        /// </summary>
        private static class NativeMethods
        {
            [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
            public static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        }

        #endregion

        #region 消息操作功能

        /// <summary>
        /// 复制消息（智能识别选中文字，零卡顿）
        /// </summary>
        private void CopyMessage_Click(object sender, RoutedEventArgs e)
        {
            var menuItem = sender as MenuItem;
            
            // ⭐ 支持从代码块（CodeBlockInfo）或普通消息（Message）获取数据
            var codeBlockInfo = menuItem?.Tag as Helpers.CodeBlockInfo;
            var message = codeBlockInfo?.Message ?? menuItem?.Tag as Models.Message;

            if (message != null && !string.IsNullOrEmpty(message.Content))
            {
                try
                {
                    // ⭐ 获取选中的文字
                    string textToCopy = message.Content;
                    bool isPartialCopy = false;
                    
                    // 查找触发菜单的 RichTextBox 或 TextBox
                    var contextMenu = menuItem.Parent as ContextMenu;
                    var richTextBox = contextMenu?.PlacementTarget as RichTextBox;
                    var textBox = contextMenu?.PlacementTarget as TextBox;
                    
                    // 优先从 RichTextBox 获取选中文本
                    if (richTextBox != null && !richTextBox.Selection.IsEmpty)
                    {
                        textToCopy = richTextBox.Selection.Text;
                        
                        // ⭐ 判断是否选中了全部内容
                        if (textToCopy.Trim() != message.Content.Trim())
                        {
                            isPartialCopy = true;
                        }
                        
                        // ⭐ 清除选中状态
                        richTextBox.Selection.Select(richTextBox.Document.ContentStart, richTextBox.Document.ContentStart);
                    }
                    // 从 TextBox 获取选中文本（代码块）
                    else if (textBox != null && codeBlockInfo != null)
                    {
                        // ⭐ 如果有选中文本，复制选中部分；否则复制整个代码块（仅代码内容，不含```标记）
                        if (!string.IsNullOrEmpty(textBox.SelectedText))
                        {
                            textToCopy = textBox.SelectedText;
                            
                            // 判断是否选中了全部代码
                            if (textToCopy.Trim() != codeBlockInfo.Code.Trim())
                            {
                                isPartialCopy = true;
                            }
                        }
                        else
                        {
                            // 未选中：复制整个代码块（纯代码，不含Markdown标记）
                            textToCopy = codeBlockInfo.Code;
                        }
                        
                        // ⭐ 立即清除选中状态
                        textBox.Select(0, 0);
                    }
                    
                    // ⭐ 复制到剪贴板（带多重容错机制）
                    bool copySuccess = false;
                    for (int i = 0; i < 3; i++)
                    {
                        try
                        {
                            // 清空剪贴板
                            System.Windows.Clipboard.Clear();
                            System.Threading.Thread.Sleep(10);
                            
                            // 设置文本
                            System.Windows.Clipboard.SetText(textToCopy, System.Windows.TextDataFormat.UnicodeText);
                            copySuccess = true;
                            break;
                        }
                        catch (System.Runtime.InteropServices.COMException ex)
                        {
                            // COM 错误（如"没有注册类"），等待后重试
                            System.Diagnostics.Debug.WriteLine($"剪贴板 COM 错误 (尝试 {i + 1}/3): {ex.Message}");
                            if (i < 2)
                            {
                                System.Threading.Thread.Sleep(100);
                            }
                        }
                        catch (System.Runtime.InteropServices.ExternalException ex)
                        {
                            // 剪贴板被占用
                            System.Diagnostics.Debug.WriteLine($"剪贴板被占用 (尝试 {i + 1}/3): {ex.Message}");
                            if (i < 2)
                            {
                                System.Threading.Thread.Sleep(100);
                            }
                        }
                    }
                    
                    if (!copySuccess)
                    {
                        // 所有重试都失败，尝试使用备用方法
                        try
                        {
                            System.Windows.Clipboard.SetDataObject(textToCopy, true);
                            copySuccess = true;
                        }
                        catch
                        {
                            throw new Exception("剪贴板访问失败，请稍后重试");
                        }
                    }
                    
                    // ⭐ 显示提示（仅整段复制时）
                    if (!isPartialCopy)
                    {
                        ShowCopyTip("✓ 已复制整段消息");
                    }
                    
                    System.Diagnostics.Debug.WriteLine(isPartialCopy 
                        ? $"✓ 已复制选中文字（{textToCopy.Length} 字符）" 
                        : "✓ 已复制整段消息");
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"复制失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }
        
        /// <summary>
        /// 显示复制提示（轻量级，不阻塞）
        /// </summary>
        private async void ShowCopyTip(string message)
        {
            try
            {
                // ⭐ 使用轻量级的 ToolTip 提示
                var tooltip = new System.Windows.Controls.ToolTip
                {
                    Content = message,
                    IsOpen = true,
                    Placement = System.Windows.Controls.Primitives.PlacementMode.Mouse,
                    StaysOpen = false
                };
                
                // 1.5秒后自动关闭
                await System.Threading.Tasks.Task.Delay(1500);
                tooltip.IsOpen = false;
            }
            catch
            {
                // 如果提示失败，不影响主功能
                System.Diagnostics.Debug.WriteLine(message);
            }
        }

        /// <summary>
        /// 复制为引用格式（智能识别选中文字，类似ChatGPT样式）
        /// </summary>
        private void CopyAsQuote_Click(object sender, RoutedEventArgs e)
        {
            var menuItem = sender as MenuItem;
            
            // ⭐ 支持从代码块（CodeBlockInfo）或普通消息（Message）获取数据
            var codeBlockInfo = menuItem?.Tag as Helpers.CodeBlockInfo;
            var message = codeBlockInfo?.Message ?? menuItem?.Tag as Models.Message;

            if (message != null && !string.IsNullOrEmpty(message.Content))
            {
                try
                {
                    // ⭐ 检测选中的文字
                    string quoteContent = message.Content;
                    bool isPartialQuote = false;
                    bool isCodeBlock = false;  // 标记是否为代码块引用
                    
                    // 查找触发菜单的 RichTextBox 或 TextBox
                    var contextMenu = menuItem.Parent as ContextMenu;
                    var richTextBox = contextMenu?.PlacementTarget as RichTextBox;
                    var textBox = contextMenu?.PlacementTarget as TextBox;
                    
                    // 优先从 RichTextBox 获取选中文本
                    if (richTextBox != null && !richTextBox.Selection.IsEmpty)
                    {
                        quoteContent = richTextBox.Selection.Text;
                        
                        // ⭐ 判断是否选中了全部内容
                        // 获取文档的全部文本内容用于比较
                        string fullText = new System.Windows.Documents.TextRange(
                            richTextBox.Document.ContentStart,
                            richTextBox.Document.ContentEnd
                        ).Text;
                        
                        // 比较选中文本和全部文本（忽略首尾空白）
                        if (quoteContent.Trim() != fullText.Trim())
                        {
                            isPartialQuote = true;
                        }
                        
                        // ⭐ 清除选中状态
                        richTextBox.Selection.Select(richTextBox.Document.ContentStart, richTextBox.Document.ContentStart);
                    }
                    // 从 TextBox 获取选中文本（代码块）
                    else if (textBox != null && codeBlockInfo != null)
                    {
                        isCodeBlock = true;
                        
                        // ⭐ 如果有选中文本，引用选中部分；否则引用整个代码块
                        if (!string.IsNullOrEmpty(textBox.SelectedText))
                        {
                            // 部分选中：只引用选中的代码
                            string selectedCode = textBox.SelectedText;
                            
                            // 比较选中文本和全部文本（忽略首尾空白）
                            if (selectedCode.Trim() != codeBlockInfo.Code.Trim())
                            {
                                isPartialQuote = true;
                                // 构造部分代码块的Markdown格式
                                quoteContent = string.IsNullOrEmpty(codeBlockInfo.Language)
                                    ? $"```\n{selectedCode}\n```"
                                    : $"```{codeBlockInfo.Language}\n{selectedCode}\n```";
                            }
                            else
                            {
                                // 全选：引用整个代码块（保持原始Markdown格式）
                                quoteContent = string.IsNullOrEmpty(codeBlockInfo.Language)
                                    ? $"```\n{codeBlockInfo.Code}\n```"
                                    : $"```{codeBlockInfo.Language}\n{codeBlockInfo.Code}\n```";
                            }
                            
                            textBox.Select(0, 0);  // 清除选中状态
                        }
                        else
                        {
                            // 未选中：引用整个代码块
                            quoteContent = string.IsNullOrEmpty(codeBlockInfo.Language)
                                ? $"```\n{codeBlockInfo.Code}\n```"
                                : $"```{codeBlockInfo.Language}\n{codeBlockInfo.Code}\n```";
                        }
                    }
                    
                    // ⭐ 创建引用消息（如果是部分引用，创建临时消息对象）
                    Models.Message quotedMsg = message;
                    if (isPartialQuote)
                    {
                        quotedMsg = new Models.Message
                        {
                            Role = message.Role,
                            Content = quoteContent,
                            Timestamp = message.Timestamp
                        };
                    }
                    
                    // 保存引用的消息到ViewModel
                    _viewModel.QuotedMessage = quotedMsg;
                    
                    // ⭐ 更新引用预览框的内容（带标记）
                    var roleText = message.Role == Models.MessageRole.User ? "用户" : "AI助手";
                    var quoteTag = isPartialQuote ? " 📝 部分引用" : " 📄 全部引用";
                    QuoteHeaderText.Text = $"引用 - {roleText} {message.Timestamp:MM-dd HH:mm}{quoteTag}";
                    
                    // ⭐ 预览内容：代码块显示简化版本，普通文本正常显示
                    string previewContent = quoteContent;
                    if (isCodeBlock && quoteContent.Contains("```"))
                    {
                        // 提取语言标识和代码片段用于预览
                        var lines = quoteContent.Split(new[] { '\n' }, StringSplitOptions.None);
                        if (lines.Length > 0)
                        {
                            var firstLine = lines[0].Replace("```", "").Trim();
                            var lang = string.IsNullOrEmpty(firstLine) ? "code" : firstLine;
                            var codePreview = lines.Length > 1 ? lines[1] : "";
                            if (lines.Length > 3)
                            {
                                codePreview += "...";
                            }
                            previewContent = $"[代码块: {lang}] {codePreview}";
                        }
                    }
                    QuoteContentText.Text = previewContent;
                    
                    // 显示引用预览框
                    QuotePreviewBorder.Visibility = Visibility.Visible;
                    
                    // 聚焦到输入框
                    InputTextBox?.Focus();
                    
                    System.Diagnostics.Debug.WriteLine(isPartialQuote 
                        ? $"✓ 引用预览已显示（部分，{quoteContent.Length} 字符）" 
                        : "✓ 引用预览已显示（完整）");
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"添加引用失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
        
        /// <summary>
        /// 关闭引用预览
        /// </summary>
        private void CloseQuotePreview_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.QuotedMessage = null;
            // QuotePreviewBorder.Visibility 会通过PropertyChanged自动更新
            System.Diagnostics.Debug.WriteLine("✓ 引用预览已关闭");
        }

        /// <summary>
        /// 添加为快捷短语（智能识别选中文字）
        /// </summary>
        private void AddToQuickPhrase_Click(object sender, RoutedEventArgs e)
        {
            var menuItem = sender as MenuItem;
            
            // ⭐ 支持从代码块（CodeBlockInfo）或普通消息（Message）获取数据
            var codeBlockInfo = menuItem?.Tag as Helpers.CodeBlockInfo;
            var message = codeBlockInfo?.Message ?? menuItem?.Tag as Models.Message;

            if (message != null && !string.IsNullOrEmpty(message.Content))
            {
                // ⭐ 智能识别选中的文字
                string phraseContent = message.Content;
                bool isPartial = false;
                
                // 查找触发菜单的 RichTextBox 或 TextBox
                var contextMenu = menuItem.Parent as ContextMenu;
                var richTextBox = contextMenu?.PlacementTarget as RichTextBox;
                var textBox = contextMenu?.PlacementTarget as TextBox;
                
                // 优先从 RichTextBox 获取选中文本
                if (richTextBox != null && !richTextBox.Selection.IsEmpty)
                {
                    phraseContent = richTextBox.Selection.Text;
                    
                    // ⭐ 判断是否选中了全部内容
                    if (phraseContent.Trim() != message.Content.Trim())
                    {
                        isPartial = true;
                    }
                    
                    // ⭐ 清除选中状态
                    richTextBox.Selection.Select(richTextBox.Document.ContentStart, richTextBox.Document.ContentStart);
                }
                // 从 TextBox 获取选中文本（代码块）
                else if (textBox != null && codeBlockInfo != null)
                {
                    // ⭐ 如果有选中文本，使用选中部分；否则使用整个代码块
                    if (!string.IsNullOrEmpty(textBox.SelectedText))
                    {
                        phraseContent = textBox.SelectedText;
                        
                        // 判断是否选中了全部代码
                        if (phraseContent.Trim() != codeBlockInfo.Code.Trim())
                        {
                            isPartial = true;
                        }
                    }
                    else
                    {
                        // 未选中：使用整个代码块（纯代码）
                        phraseContent = codeBlockInfo.Code;
                    }
                    
                    // ⭐ 立即清除选中状态
                    textBox.Select(0, 0);
                }
                
                // ⭐ 打开输入对话框，提示信息根据是否部分选择调整
                var promptText = isPartial 
                    ? $"请为这段文字设置一个标题（{phraseContent.Length} 字符）：" 
                    : "请为这条消息设置一个标题：";
                    
                var dialog = new InputDialog("添加快捷短语", promptText, "")
                {
                    Owner = this
                };
                
                if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.InputText))
                {
                    var newPhrase = new Models.QuickPhrase
                    {
                        Title = dialog.InputText,
                        Content = phraseContent,  // ⭐ 使用智能识别的内容
                        Category = "默认",
                        Order = _viewModel.AppData.QuickPhrases.Count
                    };

                    _viewModel.AppData.QuickPhrases.Add(newPhrase);
                    _viewModel.SaveData();

                    var successMsg = isPartial 
                        ? $"已添加快捷短语：{newPhrase.Title}\n（部分文字，{phraseContent.Length} 字符）" 
                        : $"已添加快捷短语：{newPhrase.Title}";
                        
                    MessageBox.Show(successMsg, "成功", 
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    
                    System.Diagnostics.Debug.WriteLine(isPartial 
                        ? $"✓ 已添加快捷短语（部分，{phraseContent.Length} 字符）" 
                        : "✓ 已添加快捷短语（完整）");
                }
            }
        }

        #endregion

        #region 快捷短语功能

        /// <summary>
        /// 快捷短语按钮点击
        /// </summary>
        private void QuickPhrase_Click(object sender, RoutedEventArgs e)
        {
            // 清空现有菜单项
            QuickPhraseMenu.Items.Clear();

            // 加载快捷短语
            var phrases = _viewModel.AppData.QuickPhrases;

            if (phrases == null || phrases.Count == 0)
            {
                var emptyItem = new MenuItem
                {
                    Header = "暂无快捷短语",
                    IsEnabled = false
                };
                QuickPhraseMenu.Items.Add(emptyItem);

                var sep = new Separator();
                QuickPhraseMenu.Items.Add(sep);

                var addItem = new MenuItem
                {
                    Header = "📝 在设置中添加",
                    FontWeight = FontWeights.SemiBold
                };
                addItem.Click += (s, args) => {
                    _viewModel.OpenSettingsCommand.Execute(null);
                };
                QuickPhraseMenu.Items.Add(addItem);
            }
            else
            {
                // 按分类分组
                var categories = phrases.GroupBy(p => p.Category).OrderBy(g => g.Key);

                foreach (var category in categories)
                {
                    // 添加分类标题（如果有多个分类）
                    if (categories.Count() > 1)
                    {
                        var categoryHeader = new MenuItem
                        {
                            Header = $"📁 {category.Key}",
                            IsEnabled = false,
                            FontWeight = FontWeights.Bold
                        };
                        QuickPhraseMenu.Items.Add(categoryHeader);
                    }

                    // 添加该分类下的短语
                    foreach (var phrase in category.OrderBy(p => p.Order))
                    {
                        var menuItem = new MenuItem
                        {
                            Header = phrase.Title,
                            Tag = phrase
                        };
                        menuItem.Click += QuickPhraseItem_Click;
                        QuickPhraseMenu.Items.Add(menuItem);
                    }

                    // 添加分隔符（最后一个分类除外）
                    if (category != categories.Last())
                    {
                        QuickPhraseMenu.Items.Add(new Separator());
                    }
                }

                // 添加底部选项
                QuickPhraseMenu.Items.Add(new Separator());

                var manageItem = new MenuItem
                {
                    Header = "⚙ 管理快捷短语",
                    FontWeight = FontWeights.SemiBold
                };
                manageItem.Click += (s, args) => {
                    _viewModel.OpenSettingsCommand.Execute(null);
                };
                QuickPhraseMenu.Items.Add(manageItem);
            }

            // 显示菜单
            QuickPhraseMenu.PlacementTarget = QuickPhraseButton;
            QuickPhraseMenu.IsOpen = true;
        }

        /// <summary>
        /// 快捷短语菜单项点击
        /// </summary>
        private async void QuickPhraseItem_Click(object sender, RoutedEventArgs e)
        {
            var menuItem = sender as MenuItem;
            var phrase = menuItem?.Tag as Models.QuickPhrase;

            if (phrase != null && _isWebViewInitialized)
            {
                // 将快捷短语插入到 WebView2 输入框
                var escapedContent = System.Text.Json.JsonSerializer.Serialize(phrase.Content);
                await ChatView.CoreWebView2.ExecuteScriptAsync(
                    $"window.chatApi.insertText({escapedContent})");

                // 更新使用次数
                phrase.UseCount++;
                _viewModel.SaveData();
            }
        }

        /// <summary>
        /// 切换目录面板显示/隐藏
        /// </summary>
        private void TocToggle_Click(object sender, RoutedEventArgs e)
        {
            if (TocPanel.Visibility == Visibility.Visible)
            {
                // 隐藏目录面板
                AnimateTocPanel(false);
            }
            else
            {
                // 显示目录面板前，先生成目录项
                GenerateTocItems();
                AnimateTocPanel(true);
            }
            
            // ⭐ 延迟同步状态到WebView（等待动画完成）
            Dispatcher.BeginInvoke(new Action(async () =>
            {
                await Task.Delay(100);
                await SyncTocStateToWebView();
            }), System.Windows.Threading.DispatcherPriority.Background);
        }

        /// <summary>
        /// 关闭目录面板
        /// </summary>
        private void CloseTocPanel_Click(object sender, RoutedEventArgs e)
        {
            AnimateTocPanel(false);
        }

        /// <summary>
        /// 目录项展开/折叠按钮点击
        /// </summary>
        private void TocExpandToggle_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is ViewModels.TocItem tocItem)
            {
                tocItem.IsExpanded = !tocItem.IsExpanded;
                System.Diagnostics.Debug.WriteLine($"📂 目录项 '{tocItem.Title}' {(tocItem.IsExpanded ? "展开" : "折叠")}");
            }
        }

        /// <summary>
        /// 一键收缩所有目录项
        /// </summary>
        private void TocCollapseAll_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel?.TocItems == null) return;
            
            foreach (var item in _viewModel.TocItems)
            {
                if (item.HasChildren)
                {
                    item.IsExpanded = false;
                }
            }
            System.Diagnostics.Debug.WriteLine("📂 已收缩所有目录项");
        }

        /// <summary>
        /// 一键展开所有目录项
        /// </summary>
        private void TocExpandAll_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel?.TocItems == null) return;
            
            foreach (var item in _viewModel.TocItems)
            {
                if (item.HasChildren)
                {
                    item.IsExpanded = true;
                }
            }
            System.Diagnostics.Debug.WriteLine("📂 已展开所有目录项");
        }

        /// <summary>
        /// 目录项点击事件 - 定位到对应消息
        /// </summary>
        private async void TocItem_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is ViewModels.TocItem tocItem)
            {
                // 通过JavaScript定位到对应的消息
                if (_isWebViewInitialized && !string.IsNullOrEmpty(tocItem.MessageId))
                {
                    try
                    {
                        // ⭐ 提取标题文本（去除emoji前缀）
                        var titleText = tocItem.Title.Replace("👤 ", "").Replace("🤖 ", "").Trim();
                        var escapedTitle = System.Text.Json.JsonSerializer.Serialize(titleText);
                        var escapedMessageId = System.Text.Json.JsonSerializer.Serialize(tocItem.MessageId);
                        var messageIndex = tocItem.MessageIndex;
                        var isGroupHeader = tocItem.IsGroupHeader;
                        
                        // ⭐ 精确定位 - 定位到消息内的具体标题/文字
                        var locateScript = $@"
                            (function() {{
                                // 注入高亮样式
                                if (!document.getElementById('toc-highlight-style')) {{
                                    var style = document.createElement('style');
                                    style.id = 'toc-highlight-style';
                                    style.textContent = `
                                        @keyframes tocFlash {{
                                            0% {{ background-color: rgba(255,215,0,0.6); box-shadow: 0 0 10px rgba(255,193,7,0.9); }}
                                            25% {{ background-color: rgba(255,193,7,0.8); box-shadow: 0 0 20px rgba(255,215,0,1); }}
                                            50% {{ background-color: rgba(255,215,0,0.6); box-shadow: 0 0 10px rgba(255,193,7,0.9); }}
                                            75% {{ background-color: rgba(255,193,7,0.8); box-shadow: 0 0 20px rgba(255,215,0,1); }}
                                            100% {{ background-color: transparent; box-shadow: none; }}
                                        }}
                                        .toc-flash {{
                                            animation: tocFlash 1.5s ease-out forwards !important;
                                            border-radius: 4px !important;
                                        }}
                                    `;
                                    document.head.appendChild(style);
                                }}
                                
                                var msgIndex = {messageIndex};
                                var titleText = {escapedTitle};
                                var isGroupHeader = {(isGroupHeader ? "true" : "false")};
                                
                                console.log('🔍 [TOC] 定位 - 消息索引:', msgIndex, '标题:', titleText, '是否抬头:', isGroupHeader);
                                
                                // ========== 1. 获取消息列表 ==========
                                var allMsgs = document.querySelectorAll('.msg');
                                console.log('📋 [TOC] 总消息数:', allMsgs.length);
                                
                                if (allMsgs.length === 0) {{
                                    return {{ success: false, reason: 'no_messages' }};
                                }}
                                
                                // 确保索引有效
                                if (msgIndex < 0 || msgIndex >= allMsgs.length) {{
                                    msgIndex = allMsgs.length - 1;
                                }}
                                
                                var msgElement = allMsgs[msgIndex];
                                var contentDiv = msgElement.querySelector('.msg-content') || msgElement;
                                
                                // ========== 2. 定位策略 ==========
                                var targetElement = null;
                                var scrollBlock = isGroupHeader ? 'start' : 'center';
                                
                                // 准备搜索文本（不截断，保留完整标题）
                                var searchText = titleText.replace(/\.\.\.$/,'').trim();
                                
                                console.log('🔎 [TOC] 定位目标:', searchText);
                                console.log('🔎 [TOC] 是否分组头:', isGroupHeader);
                                console.log('🔎 [TOC] 消息索引:', msgIndex);
                                
                                if (searchText) {{
                                    // ===== 方法1: 在 h1-h6 标题中搜索 =====
                                    var allHeadings = contentDiv.querySelectorAll('h1, h2, h3, h4, h5, h6');
                                    console.log('📑 [TOC] 找到', allHeadings.length, '个标题元素');
                                    
                                    for (var i = 0; i < allHeadings.length; i++) {{
                                        var hText = allHeadings[i].textContent.trim();
                                        console.log('  - 标题', i, ':', hText);
                                        
                                        // 精确匹配或包含匹配
                                        if (hText === searchText || hText.includes(searchText)) {{
                                            targetElement = allHeadings[i];
                                            console.log('✅ [TOC] 精确匹配到标题:', hText);
                                            break;
                                        }}
                                    }}
                                    
                                    // ===== 方法2: 如果没找到，尝试模糊匹配前15个字符 =====
                                    if (!targetElement && searchText.length >= 5) {{
                                        var searchPrefix = searchText.substring(0, Math.min(15, searchText.length));
                                        for (var i = 0; i < allHeadings.length; i++) {{
                                            var hText = allHeadings[i].textContent.trim();
                                            if (hText.includes(searchPrefix)) {{
                                                targetElement = allHeadings[i];
                                                console.log('✅ [TOC] 模糊匹配到标题:', hText);
                                                break;
                                            }}
                                        }}
                                    }}
                                    
                                    // ===== 方法3: 在段落和列表项中搜索 =====
                                    if (!targetElement) {{
                                        var textElements = contentDiv.querySelectorAll('p, li');
                                        for (var i = 0; i < textElements.length; i++) {{
                                            var elText = textElements[i].textContent.trim();
                                            if (elText.startsWith(searchText) || elText.includes(searchText)) {{
                                                targetElement = textElements[i];
                                                console.log('✅ [TOC] 匹配到文本元素:', elText.substring(0, 50));
                                                break;
                                            }}
                                        }}
                                    }}
                                }}
                                
                                // ===== 兜底策略 =====
                                if (!targetElement) {{
                                    console.warn('⚠️ [TOC] 未找到匹配元素，使用兜底策略');
                                    if (isGroupHeader) {{
                                        // 分组头兜底：定位到第一个子元素
                                        targetElement = contentDiv.firstElementChild || contentDiv;
                                        console.log('📝 [TOC] 分组头兜底 - 使用第一个子元素');
                                    }} else {{
                                        // 子标题兜底：使用内容区域
                                        targetElement = contentDiv;
                                        console.log('📝 [TOC] 子标题兜底 - 使用内容区域');
                                    }}
                                }}
                                
                                // ========== 3. 滚动到目标位置 ==========
                                console.log('📍 [TOC] 准备滚动, scrollBlock:', scrollBlock);
                                console.log('📍 [TOC] 目标元素:', targetElement.tagName, targetElement.textContent.substring(0, 50));
                                
                                var chatContainer = document.getElementById('chat');
                                if (!chatContainer) {{
                                    console.error('❌ [TOC] 找不到聊天容器 #chat');
                                    return {{ success: false, reason: 'no_container' }};
                                }}
                                
                                if (scrollBlock === 'start') {{
                                    // ⭐ 分组头：精确滚动到顶部
                                    var containerRect = chatContainer.getBoundingClientRect();
                                    var targetRect = targetElement.getBoundingClientRect();
                                    var scrollOffset = targetRect.top - containerRect.top + chatContainer.scrollTop;
                                    
                                    console.log('📍 [TOC] 分组头滚动');
                                    console.log('  - 容器top:', containerRect.top);
                                    console.log('  - 目标top:', targetRect.top);
                                    console.log('  - 当前scrollTop:', chatContainer.scrollTop);
                                    console.log('  - 计算scrollOffset:', scrollOffset);
                                    
                                    chatContainer.scrollTo({{ top: scrollOffset, behavior: 'smooth' }});
                                    console.log('✅ [TOC] 已滚动到顶部');
                                }} else {{
                                    // ⭐ 子标题：居中显示
                                    console.log('📍 [TOC] 子标题滚动到中心');
                                    targetElement.scrollIntoView({{ behavior: 'smooth', block: 'center' }});
                                    console.log('✅ [TOC] 已滚动到中心');
                                }}
                                
                                // ========== 4. 延迟后添加闪烁效果（等滚动完成） ==========
                                setTimeout(function() {{
                                    // 移除之前的高亮
                                    document.querySelectorAll('.toc-flash').forEach(function(el) {{
                                        el.classList.remove('toc-flash');
                                    }});
                                    
                                    // 只高亮目标元素（不是整个气泡）
                                    targetElement.classList.add('toc-flash');
                                    
                                    // 1.5秒后移除
                                    setTimeout(function() {{
                                        targetElement.classList.remove('toc-flash');
                                    }}, 1500);
                                }}, 300);  // 等待滚动完成
                                
                                console.log('✅ [TOC] 定位完成:', targetElement.tagName, '滚动模式:', scrollBlock);
                                return {{ success: true, index: msgIndex, element: targetElement.tagName, scrollBlock: scrollBlock }};
                            }})();
                        ";
                        var result = await ChatView.CoreWebView2.ExecuteScriptAsync(locateScript);
                        System.Diagnostics.Debug.WriteLine($"✓ 定位到目录项: {tocItem.Title}, 结果: {result}");
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"✗ 定位失败: {ex.Message}");
                    }
                }
            }
        }

        /// <summary>
        /// 生成目录项（基于当前对话的消息）
        /// </summary>
        /// <summary>
        /// ⭐ 更新目录项（仅在目录面板可见时更新）
        /// </summary>
        private void UpdateTocItems()
        {
            try
            {
                // 只有在目录面板可见时才更新
                if (TocPanel.Visibility == Visibility.Visible)
                {
                    GenerateTocItems();
                    System.Diagnostics.Debug.WriteLine($"✓ 目录已实时更新");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"✗ 更新目录失败: {ex.Message}");
            }
        }

        private void GenerateTocItems()
        {
            try
            {
                _viewModel.TocItems.Clear();

                if (_viewModel?.CurrentConversation == null || _viewModel.Messages == null)
                {
                    return;
                }

                int messageIndex = 0;
                foreach (var message in _viewModel.Messages)
                {
                    // ⭐ 使用消息记录的模型名称，而不是当前选中的模型
                    var modelName = message.ModelName ?? "AI";
                    
                    // 为每条消息创建一个目录项
                    var title = "";
                    
                    if (message.Role == MessageRole.User)
                    {
                        // 用户消息：取前50个字符作为标题
                        var cleanContent = message.Content?.Replace("\n", " ").Replace("\r", "") ?? "";
                        title = cleanContent.Length > 50 
                            ? cleanContent.Substring(0, 50) + "..." 
                            : cleanContent;
                        title = "👤 " + title;
                        
                        _viewModel.TocItems.Add(new ViewModels.TocItem
                        {
                            Title = title,
                            TimeInfo = message.Timestamp.ToString("HH:mm:ss"),
                            ModelInfo = "User",
                            MessageId = message.Id,
                            Level = 0,
                            MessageIndex = messageIndex,
                            IsGroupHeader = true
                        });
                    }
                    else if (message.Role == MessageRole.Assistant)
                    {
                        // AI消息：尝试提取Markdown标题或取前50个字符
                        var mdHeadings = ExtractMarkdownHeadings(message.Content ?? "");
                        if (mdHeadings.Count > 0)
                        {
                            // ⭐ 第一个标题作为分组头
                            var firstHeading = mdHeadings[0];
                            var groupItem = new ViewModels.TocItem
                            {
                                Title = "🤖 " + firstHeading.Item1,
                                TimeInfo = message.Timestamp.ToString("HH:mm:ss"),
                                ModelInfo = modelName,
                                MessageId = message.Id,
                                Level = firstHeading.Item2,
                                MessageIndex = messageIndex,
                                IsGroupHeader = true,
                                IsExpanded = true
                            };
                            
                            // ⭐ 其余标题作为子项
                            for (int i = 1; i < mdHeadings.Count; i++)
                            {
                                var heading = mdHeadings[i];
                                groupItem.Children.Add(new ViewModels.TocItem
                                {
                                    Title = "🤖 " + heading.Item1,
                                    TimeInfo = message.Timestamp.ToString("HH:mm:ss"),
                                    ModelInfo = modelName,
                                    MessageId = message.Id,
                                    Level = heading.Item2,
                                    MessageIndex = messageIndex,
                                    IsGroupHeader = false
                                });
                            }
                            
                            _viewModel.TocItems.Add(groupItem);
                            messageIndex++;
                            continue;
                        }
                        else
                        {
                            // 没有标题，使用前50个字符
                            var cleanContent = message.Content?.Replace("\n", " ").Replace("\r", "") ?? "";
                            title = cleanContent.Length > 50 
                                ? cleanContent.Substring(0, 50) + "..." 
                                : cleanContent;
                            title = "🤖 " + title;
                            
                            _viewModel.TocItems.Add(new ViewModels.TocItem
                            {
                                Title = title,
                                TimeInfo = message.Timestamp.ToString("HH:mm:ss"),
                                ModelInfo = modelName,
                                MessageId = message.Id,
                                Level = 0,
                                MessageIndex = messageIndex,
                                IsGroupHeader = true
                            });
                        }
                    }

                    messageIndex++;
                }

                System.Diagnostics.Debug.WriteLine($"✓ 生成目录项: {_viewModel.TocItems.Count} 个");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"✗ 生成目录项失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 提取Markdown标题
        /// </summary>
        private List<Tuple<string, int>> ExtractMarkdownHeadings(string content)
        {
            var headings = new List<Tuple<string, int>>();
            
            if (string.IsNullOrEmpty(content))
                return headings;

            var lines = content.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var line in lines)
            {
                var trimmed = line.Trim();
                if (trimmed.StartsWith("#"))
                {
                    // 计算标题级别
                    int level = 0;
                    while (level < trimmed.Length && trimmed[level] == '#')
                    {
                        level++;
                    }

                    if (level > 0 && level <= 6 && trimmed.Length > level)
                    {
                        var title = trimmed.Substring(level).Trim();
                        if (!string.IsNullOrEmpty(title))
                        {
                            headings.Add(Tuple.Create(title, level));
                        }
                    }
                }
            }

            return headings;
        }

        /// <summary>
        /// 动画显示/隐藏目录面板
        /// </summary>
        private void AnimateTocPanel(bool show)
        {
            var duration = TimeSpan.FromMilliseconds(280);
            var easing = new System.Windows.Media.Animation.QuadraticEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut };
            
            if (show)
            {
                // 显示面板和分隔条
                TocPanel.Visibility = Visibility.Visible;
                TocGridSplitter.Visibility = Visibility.Visible;
                
                // 设置初始状态（从右侧滑入）
                TocPanel.RenderTransform = new System.Windows.Media.TranslateTransform(50, 0);
                TocPanel.Opacity = 0;
                TocPanelColumn.Width = new GridLength(280);
                
                // 创建滑入动画
                var slideIn = new System.Windows.Media.Animation.DoubleAnimation
                {
                    From = 50,
                    To = 0,
                    Duration = duration,
                    EasingFunction = easing
                };
                
                var fadeIn = new System.Windows.Media.Animation.DoubleAnimation
                {
                    From = 0,
                    To = 1,
                    Duration = duration,
                    EasingFunction = easing
                };
                
                // 执行动画
                TocPanel.RenderTransform.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, slideIn);
                TocPanel.BeginAnimation(UIElement.OpacityProperty, fadeIn);
                
                System.Diagnostics.Debug.WriteLine("✓ 目录面板滑入展开");
            }
            else
            {
                // 创建滑出动画
                if (TocPanel.RenderTransform == null || !(TocPanel.RenderTransform is System.Windows.Media.TranslateTransform))
                {
                    TocPanel.RenderTransform = new System.Windows.Media.TranslateTransform(0, 0);
                }
                
                var slideOut = new System.Windows.Media.Animation.DoubleAnimation
                {
                    From = 0,
                    To = 50,
                    Duration = duration,
                    EasingFunction = easing
                };
                
                var fadeOut = new System.Windows.Media.Animation.DoubleAnimation
                {
                    From = 1,
                    To = 0,
                    Duration = duration,
                    EasingFunction = easing
                };
                
                // 动画完成后隐藏面板
                fadeOut.Completed += (s, e) =>
                {
                    TocPanelColumn.Width = new GridLength(0);
                    TocPanel.Visibility = Visibility.Collapsed;
                    TocGridSplitter.Visibility = Visibility.Collapsed;
                };
                
                // 执行动画
                TocPanel.RenderTransform.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, slideOut);
                TocPanel.BeginAnimation(UIElement.OpacityProperty, fadeOut);
                
                System.Diagnostics.Debug.WriteLine("✓ 目录面板滑出收起");
            }
        }

        #endregion

        #region 优雅退出机制

        /// <summary>
        /// 执行优雅退出（异步版本，等待后台任务完成）
        /// </summary>
        private async Task PerformGracefulShutdownAsync()
        {
            System.Diagnostics.Debug.WriteLine("🛑 [MainWindow] 开始优雅退出...");
            
            _isReallyClosing = true;
            
            try
            {
                // 1. 停止本地图片服务器
                System.Diagnostics.Debug.WriteLine("   ⏹️ 停止图片服务器...");
                _imageServer?.Stop();
                _imageServer?.Dispose();
                
                // 2. 保存 UI 布局
                System.Diagnostics.Debug.WriteLine("   💾 保存 UI 布局...");
                SaveUiLayout();
                
                // 3. 优雅关闭 ViewModel（包括后台摘要任务）
                if (_viewModel != null)
                {
                    System.Diagnostics.Debug.WriteLine("   ⏹️ 关闭后台任务...");
                    try
                    {
                        await _viewModel.ShutdownAsync(TimeSpan.FromSeconds(3));
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"   ⚠️ 关闭后台任务时出错: {ex.Message}");
                    }
                    
                    // 保存数据
                    System.Diagnostics.Debug.WriteLine("   💾 保存数据...");
                    try
                    {
                        _viewModel.SaveData();
                        System.Diagnostics.Debug.WriteLine("   ✅ 数据已保存");
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"   ⚠️ 保存数据失败: {ex.Message}");
                    }
                }
                
                // 4. 注销热键
                System.Diagnostics.Debug.WriteLine("   ⏹️ 注销热键...");
                try
                {
                    _hotKeyHelper?.Unregister();
                    _altSpaceHotKey?.Unregister();
                }
                catch { }
                
                // 5. 清理托盘图标
                System.Diagnostics.Debug.WriteLine("   ⏹️ 清理托盘图标...");
                try
                {
                    _notifyIcon?.Dispose();
                    _notifyIcon = null;
                }
                catch { }
                
                // 6. 取消订阅系统主题变化事件
                try
                {
                    Helpers.ThemeManager.SystemThemeChanged -= OnSystemThemeChanged;
                    Helpers.ThemeManager.StopMonitoringSystemTheme();
                }
                catch { }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ [MainWindow] 优雅退出时出错: {ex.Message}");
            }
            
            System.Diagnostics.Debug.WriteLine("✅ [MainWindow] 优雅退出完成");
        }

        /// <summary>
        /// 执行优雅退出并关闭应用程序
        /// </summary>
        private async void PerformGracefulExitAndShutdown()
        {
            await PerformGracefulShutdownAsync();
            Application.Current.Shutdown();
        }

        #endregion

        #region WebView2 聊天界面

        private bool _isWebViewInitialized = false;
        private Services.LocalImageServer _imageServer;
        
        /// <summary>
        /// 公共方法：同步主题和透明度到WebView2（供外部调用）
        /// </summary>
        public async Task SyncThemeAndOpacityToWebView()
        {
            if (_isWebViewInitialized)
            {
                await SyncThemeToWebView();
            }
        }

        /// <summary>
        /// 初始化 WebView2
        /// </summary>
        private async Task InitializeWebViewAsync()
        {
            try
            {
                // ⭐ 启动本地图片服务器
                var attachmentFolder = System.IO.Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory.Replace("\\bin\\Debug\\", "").Replace("\\bin\\Release\\", ""),
                    "AppData",
                    "Attachments");
                
                if (!System.IO.Directory.Exists(attachmentFolder))
                {
                    System.IO.Directory.CreateDirectory(attachmentFolder);
                }
                
                _imageServer = new Services.LocalImageServer(attachmentFolder);
                if (_imageServer.Start())
                {
                    System.Diagnostics.Debug.WriteLine($"🌐 本地图片服务器已启动: {_imageServer.ServerUrl}");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine("⚠️ 本地图片服务器启动失败，将使用 base64 DataUrl");
                }
                
                await ChatView.EnsureCoreWebView2Async();

                // ⭐⭐ 设置 WebView2 背景为透明（支持窗口透明度）
                ChatView.DefaultBackgroundColor = System.Drawing.Color.Transparent;

                // ⭐ 配置 WebView2 设置：允许访问本地资源和localhost
                ChatView.CoreWebView2.Settings.IsWebMessageEnabled = true;
                ChatView.CoreWebView2.Settings.AreDefaultScriptDialogsEnabled = true;
                ChatView.CoreWebView2.Settings.IsScriptEnabled = true;
                ChatView.CoreWebView2.Settings.AreDevToolsEnabled = true; // 允许开发者工具（调试用）
                
                // 加载 chat.html
                string htmlPath = System.IO.Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    "Assets",
                    "chat.html");

                if (!System.IO.File.Exists(htmlPath))
                {
                    MessageBox.Show($"未找到 chat.html 文件：{htmlPath}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                // ⭐ 使用虚拟主机映射，允许访问本地资源
                var assetsFolder = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets");
                ChatView.CoreWebView2.SetVirtualHostNameToFolderMapping(
                    "app.local", 
                    assetsFolder, 
                    Microsoft.Web.WebView2.Core.CoreWebView2HostResourceAccessKind.Allow);
                
                // ⭐ 在导航前添加脚本，注入主题信息（防止闪烁）
                // 读取当前主题设置
                string theme = "light";
                if (_viewModel?.AppData?.TraySettings != null)
                {
                    var themeMode = (Helpers.ThemeMode)_viewModel.AppData.TraySettings.ThemeMode;
                    bool isDark = themeMode == Helpers.ThemeMode.Dark || 
                                  (themeMode == Helpers.ThemeMode.Auto && Helpers.ThemeManager.IsSystemDarkMode());
                    theme = isDark ? "dark" : "light";
                }
                
                // 添加初始化脚本
                await ChatView.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync($@"
                    window.initialTheme = '{theme}';
                    localStorage.setItem('app_theme', '{theme}');
                    console.log('🎨 已预加载主题: {theme}');
                ");
                
                System.Diagnostics.Debug.WriteLine($"✅ 已注入主题预加载脚本: {theme}");
                
                // 使用虚拟主机加载页面（这样就是http协议，可以访问localhost）
                ChatView.CoreWebView2.Navigate("http://app.local/chat.html");

                // 监听页面消息（用于 JS 向 C# 通信）
                ChatView.CoreWebView2.WebMessageReceived += CoreWebView2_WebMessageReceived;
                
                System.Diagnostics.Debug.WriteLine("✅ WebView2 已配置：使用虚拟主机 http://app.local，允许访问localhost");

                _isWebViewInitialized = true;
                
                // ⭐ 初始化 _previousConversation 为当前对话
                _previousConversation = _viewModel?.CurrentConversation;
                
                System.Diagnostics.Debug.WriteLine("✅ WebView2 初始化成功");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"WebView2 初始化失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 处理从 WebView2 页面发来的消息
        /// </summary>
        private void CoreWebView2_WebMessageReceived(object sender, Microsoft.Web.WebView2.Core.CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                var json = e.WebMessageAsJson;
                var message = System.Text.Json.JsonSerializer.Deserialize<System.Collections.Generic.Dictionary<string, object>>(json);

                if (message != null && message.TryGetValue("type", out var type))
                {
                    var messageType = type.ToString();

                    switch (messageType)
                    {
                        case "pageLoaded":
                            System.Diagnostics.Debug.WriteLine("✅ WebView2 页面加载完成");
                            
                            // ⭐ 立即同步主题（确保主题已正确应用）
                            _ = SyncThemeToWebView();
                            
                            // ⭐ 将图片服务器URL传递给JavaScript
                            if (_imageServer != null)
                            {
                                var serverUrl = _imageServer.ServerUrl;
                                System.Diagnostics.Debug.WriteLine($"📤 发送图片服务器URL到JavaScript: {serverUrl}");
                                _ = ChatView.CoreWebView2.ExecuteScriptAsync($"window.imageServerUrl = '{serverUrl}';");
                            }
                            
                            // ⭐ 同步模型列表和UI状态到WebView
                            _ = SyncToolbarStateToWebView();
                            
                            // ⭐ 同步专家配置到WebView
                            RefreshExpertConfigs();
                            
                            // 页面加载完成后，同步现有消息
                            _ = SyncMessagesToWebView();
                            break;

                        case "sendMessage":
                            // 用户从 WebView2 输入框发送消息
                            if (message.TryGetValue("text", out var text))
                            {
                                _viewModel.InputText = text.ToString();
                                
                                // ⭐ 处理引用信息
                                Models.QuoteInfo quoteInfo = null;
                                if (message.TryGetValue("quote", out var quote) && quote is System.Text.Json.JsonElement quoteJson)
                                {
                                    if (quoteJson.ValueKind == System.Text.Json.JsonValueKind.Object)
                                    {
                                        var quoteText = quoteJson.TryGetProperty("text", out var textProp) ? textProp.GetString() : "";
                                        
                                        // ⚠️ 验证引用文本不为空
                                        if (!string.IsNullOrWhiteSpace(quoteText))
                                        {
                                            quoteInfo = new Models.QuoteInfo
                                            {
                                                Text = quoteText,
                                                FullText = quoteJson.TryGetProperty("fullText", out var fullTextProp) ? fullTextProp.GetString() : quoteText,
                                                IsPartial = quoteJson.TryGetProperty("isPartial", out var isPartialProp) ? isPartialProp.GetBoolean() : false
                                            };
                                            
                                            System.Diagnostics.Debug.WriteLine($"📝 接收到引用: {(quoteInfo.IsPartial ? "部分引用" : "完整引用")}, 长度: {quoteInfo.Text.Length}");
                                        }
                                        else
                                        {
                                            System.Diagnostics.Debug.WriteLine($"⚠️ 引用文本为空，忽略引用");
                                        }
                                    }
                                }
                                
                                // 处理图片
                                if (message.TryGetValue("images", out var images) && images is System.Text.Json.JsonElement imagesJson)
                                {
                                    if (imagesJson.ValueKind == System.Text.Json.JsonValueKind.Array)
                                    {
                                        foreach (var imageBase64 in imagesJson.EnumerateArray())
                                        {
                                            var base64 = imageBase64.GetString();
                                            if (!string.IsNullOrEmpty(base64))
                                            {
                                                // 保存图片并添加到附件
                                                var imagePath = SaveBase64Image(base64);
                                                if (!string.IsNullOrEmpty(imagePath))
                                                {
                                                    _viewModel.AddAttachment(imagePath);
                                                }
                                            }
                                        }
                                    }
                                }
                                
                                // ⭐ 将引用信息传递给ViewModel（需要扩展SendMessage方法）
                                if (quoteInfo != null && !string.IsNullOrWhiteSpace(quoteInfo.Text))
                                {
                                    _viewModel.CurrentQuote = quoteInfo;
                                }
                                else
                                {
                                    _viewModel.CurrentQuote = null;
                                }
                                
                                _viewModel.SendMessageCommand.Execute(null);
                            }
                            break;
                            
                        case "imageDropped":
                        case "imagePasted":
                            // 用户拖放或粘贴图片
                            if (message.TryGetValue("base64", out var imgBase64))
                            {
                                var imagePath = SaveBase64Image(imgBase64.ToString());
                                if (!string.IsNullOrEmpty(imagePath))
                                {
                                    _viewModel.AddAttachment(imagePath);
                                }
                            }
                            break;
                            
                        case "stopGeneration":
                            // ⭐ 用户点击停止按钮，中断AI响应
                            System.Diagnostics.Debug.WriteLine("🛑 收到停止生成请求");
                            _viewModel.StopGenerationCommand.Execute(null);
                            break;
                            
                        case "openWithSystem":
                            // ⭐ 用系统默认查看器打开图片
                            if (message.TryGetValue("filePath", out var filePath))
                            {
                                var filePathStr = filePath.ToString();
                                System.Diagnostics.Debug.WriteLine($"🖼️ 用系统查看器打开: {filePathStr}");
                                
                                try
                                {
                                    if (System.IO.File.Exists(filePathStr))
                                    {
                                        // 使用默认程序打开文件
                                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                                        {
                                            FileName = filePathStr,
                                            UseShellExecute = true
                                        });
                                        System.Diagnostics.Debug.WriteLine($"✅ 已调用系统查看器");
                                    }
                                    else
                                    {
                                        System.Diagnostics.Debug.WriteLine($"❌ 文件不存在: {filePathStr}");
                                        MessageBox.Show($"文件不存在：\n{filePathStr}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                                    }
                                }
                                catch (Exception ex)
                                {
                                    System.Diagnostics.Debug.WriteLine($"❌ 打开图片失败: {ex.Message}");
                                    MessageBox.Show($"无法打开图片：\n{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                                }
                            }
                            break;

                        case "locateFile":
                            // ⭐ 在文件管理器中定位文件
                            if (message.TryGetValue("filePath", out var locateFilePath))
                            {
                                var locateFilePathStr = locateFilePath.ToString();
                                System.Diagnostics.Debug.WriteLine($"📂 定位文件: {locateFilePathStr}");
                                
                                try
                                {
                                    if (System.IO.File.Exists(locateFilePathStr))
                                    {
                                        // 使用 explorer.exe /select 参数定位文件
                                        System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{locateFilePathStr}\"");
                                        System.Diagnostics.Debug.WriteLine($"✅ 已在文件管理器中定位文件");
                                    }
                                    else
                                    {
                                        System.Diagnostics.Debug.WriteLine($"❌ 文件不存在: {locateFilePathStr}");
                                        MessageBox.Show($"文件不存在：\n{locateFilePathStr}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                                    }
                                }
                                catch (Exception ex)
                                {
                                    System.Diagnostics.Debug.WriteLine($"❌ 定位文件失败: {ex.Message}");
                                    MessageBox.Show($"无法定位文件：\n{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                                }
                            }
                            break;

                        case "saveAs":
                            // ⭐ 另存为对话框
                            if (message.TryGetValue("filePath", out var saveAsFilePath) && 
                                message.TryGetValue("fileName", out var saveAsFileName))
                            {
                                var sourceFilePathStr = saveAsFilePath.ToString();
                                var fileNameStr = saveAsFileName.ToString();
                                System.Diagnostics.Debug.WriteLine($"💾 另存为: {fileNameStr}");
                                
                                try
                                {
                                    if (System.IO.File.Exists(sourceFilePathStr))
                                    {
                                        // 使用 SaveFileDialog
                                        var saveFileDialog = new Microsoft.Win32.SaveFileDialog
                                        {
                                            FileName = fileNameStr,
                                            Filter = "PNG 图片|*.png|JPEG 图片|*.jpg;*.jpeg|所有文件|*.*",
                                            Title = "另存为",
                                            DefaultExt = System.IO.Path.GetExtension(fileNameStr)
                                        };
                                        
                                        if (saveFileDialog.ShowDialog() == true)
                                        {
                                            System.IO.File.Copy(sourceFilePathStr, saveFileDialog.FileName, true);
                                            System.Diagnostics.Debug.WriteLine($"✅ 文件已保存到: {saveFileDialog.FileName}");
                                            MessageBox.Show($"文件已成功保存到：\n{saveFileDialog.FileName}", "保存成功", MessageBoxButton.OK, MessageBoxImage.Information);
                                        }
                                    }
                                    else
                                    {
                                        System.Diagnostics.Debug.WriteLine($"❌ 源文件不存在: {sourceFilePathStr}");
                                        MessageBox.Show($"源文件不存在：\n{sourceFilePathStr}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                                    }
                                }
                                catch (Exception ex)
                                {
                                    System.Diagnostics.Debug.WriteLine($"❌ 保存文件失败: {ex.Message}");
                                    MessageBox.Show($"保存文件失败：\n{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                                }
                            }
                            break;

                        case "saveAllImages":
                            // ⭐ 批量保存所有图片
                            if (message.TryGetValue("images", out var imagesObj))
                            {
                                try
                                {
                                    var imagesJson = imagesObj.ToString();
                                    var images = System.Text.Json.JsonSerializer.Deserialize<System.Collections.Generic.List<System.Collections.Generic.Dictionary<string, string>>>(imagesJson);
                                    
                                    if (images != null && images.Count > 0)
                                    {
                                        System.Diagnostics.Debug.WriteLine($"💾 批量保存 {images.Count} 张图片");
                                        
                                        // 使用文件夹选择对话框
                                        var folderDialog = new System.Windows.Forms.FolderBrowserDialog
                                        {
                                            Description = $"选择保存位置（将保存 {images.Count} 张图片）",
                                            ShowNewFolderButton = true
                                        };
                                        
                                        if (folderDialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                                        {
                                            int successCount = 0;
                                            int failCount = 0;
                                            
                                            foreach (var img in images)
                                            {
                                                try
                                                {
                                                    var srcPath = img["filePath"];
                                                    var fileName = img["fileName"];
                                                    var destPath = System.IO.Path.Combine(folderDialog.SelectedPath, fileName);
                                                    
                                                    if (System.IO.File.Exists(srcPath))
                                                    {
                                                        System.IO.File.Copy(srcPath, destPath, true);
                                                        successCount++;
                                                    }
                                                    else
                                                    {
                                                        failCount++;
                                                    }
                                                }
                                                catch
                                                {
                                                    failCount++;
                                                }
                                            }
                                            
                                            System.Diagnostics.Debug.WriteLine($"✅ 成功保存 {successCount} 张，失败 {failCount} 张");
                                            
                                            if (failCount == 0)
                                            {
                                                MessageBox.Show($"已成功保存 {successCount} 张图片到：\n{folderDialog.SelectedPath}", 
                                                    "保存成功", MessageBoxButton.OK, MessageBoxImage.Information);
                                            }
                                            else
                                            {
                                                MessageBox.Show($"成功保存 {successCount} 张，{failCount} 张失败\n保存位置：{folderDialog.SelectedPath}", 
                                                    "部分成功", MessageBoxButton.OK, MessageBoxImage.Warning);
                                            }
                                        }
                                    }
                                }
                                catch (Exception ex)
                                {
                                    System.Diagnostics.Debug.WriteLine($"❌ 批量保存失败: {ex.Message}");
                                    MessageBox.Show($"批量保存失败：\n{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                                }
                            }
                            break;
                            
                        case "quickPhraseUsed":
                            // ⭐ 用户使用了快捷短语，更新使用次数
                            if (message.TryGetValue("id", out var phraseId))
                            {
                                var phraseIdStr = phraseId.ToString();
                                var phrase = _viewModel.AppData?.QuickPhrases?.FirstOrDefault(p => p.Id == phraseIdStr);
                                if (phrase != null)
                                {
                                    phrase.UseCount++;
                                    _viewModel.SaveData();
                                    System.Diagnostics.Debug.WriteLine($"✅ 快捷短语使用次数+1：{phrase.Title}（{phrase.UseCount}次）");
                                }
                            }
                            break;
                        
                        case "exportSingleMessage":
                            // 【设置模块】导出单个消息
                            System.Diagnostics.Debug.WriteLine("📥 收到单条消息导出请求");
                            
                            if (message.TryGetValue("role", out var msgRole) &&
                                message.TryGetValue("content", out var msgContent))
                            {
                                string role = msgRole.ToString();
                                string content = msgContent.ToString();
                                
                                // 获取附件（如果有）
                                List<MessageAttachment> attachments = new List<MessageAttachment>();
                                if (message.TryGetValue("attachments", out var attachmentsObj) && 
                                    attachmentsObj is System.Text.Json.JsonElement attachmentsJson &&
                                    attachmentsJson.ValueKind == System.Text.Json.JsonValueKind.Array)
                                {
                                    foreach (var attJson in attachmentsJson.EnumerateArray())
                                    {
                                        try
                                        {
                                            var attachment = System.Text.Json.JsonSerializer.Deserialize<MessageAttachment>(attJson.GetRawText());
                                            if (attachment != null)
                                            {
                                                attachments.Add(attachment);
                                            }
                                        }
                                        catch { }
                                    }
                                }
                                
                                System.Diagnostics.Debug.WriteLine($"📤 导出消息 - 角色: {role}, 内容长度: {content.Length}, 附件: {attachments.Count}");
                                
                                // 调用导出方法
                                ExportSingleMessage(role, content, attachments);
                            }
                            break;
                            
                        case "toggleSidebar":
                            // ⭐ 切换侧边栏
                            System.Diagnostics.Debug.WriteLine("📤 WebView 请求切换侧边栏");
                            Dispatcher.Invoke(() => ToggleSidebar_Click(null, null));
                            break;
                            
                        // ⭐ 目录功能已迁移到WebView内部浮动面板，不再需要C#处理
                        // case "toggleToc":
                        //     System.Diagnostics.Debug.WriteLine("📤 WebView 请求切换目录");
                        //     Dispatcher.Invoke(() => TocToggle_Click(null, null));
                        //     break;
                        
                        case "openInternalBrowser":
                            // ⭐⭐⭐ 在内嵌浏览器中打开链接 ⭐⭐⭐
                            if (message.TryGetValue("url", out var urlObj))
                            {
                                var url = urlObj.ToString();
                                System.Diagnostics.Debug.WriteLine($"🌐 打开内嵌浏览器: {url}");
                                
                                Dispatcher.Invoke(() =>
                                {
                                    try
                                    {
                                        var browserWindow = new Views.WebBrowserWindow(url);
                                        browserWindow.Owner = this;
                                        browserWindow.Show();
                                    }
                                    catch (Exception ex)
                                    {
                                        System.Diagnostics.Debug.WriteLine($"❌ 打开内嵌浏览器失败: {ex.Message}");
                                        // 如果内嵌浏览器失败，回退到外部浏览器
                                        try
                                        {
                                            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                                            {
                                                FileName = url,
                                                UseShellExecute = true
                                            });
                                        }
                                        catch { }
                                    }
                                });
                            }
                            break;
                            
                        case "changeModel":
                        case "modelChanged":  // ⭐ 兼容两种消息类型
                            // ⭐ 切换模型
                            if (message.TryGetValue("modelId", out var modelIdObj))
                            {
                                var modelId = modelIdObj.ToString();
                                System.Diagnostics.Debug.WriteLine($"📤 WebView 请求切换模型: {modelId}");
                                
                                Dispatcher.Invoke(() =>
                                {
                                    var targetConfig = _viewModel?.ApiConfigs?.FirstOrDefault(c => c.Id == modelId);
                                    if (targetConfig != null)
                                    {
                                        _viewModel.CurrentApiConfig = targetConfig;
                                        System.Diagnostics.Debug.WriteLine($"✅ 模型已切换: {targetConfig.Name} (模型ID: {targetConfig.Model})");
                                    }
                                    else
                                    {
                                        System.Diagnostics.Debug.WriteLine($"⚠️ 未找到ID为 {modelId} 的API配置");
                                    }
                                });
                            }
                            break;
                            
                        case "saveTaxAssistantMessage":
                            // ⭐⭐⭐ 保存财税小助手消息到当前对话（仅保存数据，不更新UI） ⭐⭐⭐
                            // 注意：UI显示已由JavaScript的appendMessage处理，这里只负责持久化
                            if (message.TryGetValue("role", out var roleObj) &&
                                message.TryGetValue("content", out var contentObj))
                            {
                                // ⭐ 正确处理 JsonElement 类型，使用 GetString() 而不是 ToString()
                                var role = roleObj is System.Text.Json.JsonElement roleElem ? roleElem.GetString() : roleObj?.ToString();
                                var content = contentObj is System.Text.Json.JsonElement contentElem ? contentElem.GetString() : contentObj?.ToString();
                                
                                // ⭐⭐ 重要：正确提取 modelName 字符串值
                                string modelName = null;
                                if (message.TryGetValue("modelName", out var modelNameObj) && modelNameObj != null)
                                {
                                    if (modelNameObj is System.Text.Json.JsonElement modelNameElem)
                                    {
                                        // JsonElement 需要使用 GetString() 来获取原始字符串值
                                        modelName = modelNameElem.ValueKind == System.Text.Json.JsonValueKind.String 
                                            ? modelNameElem.GetString() 
                                            : null;
                                    }
                                    else
                                    {
                                        modelName = modelNameObj.ToString();
                                    }
                                }
                                
                                System.Diagnostics.Debug.WriteLine($"💾 保存财税小助手消息: Role={role}, ContentLength={content?.Length ?? 0}, ModelName={modelName ?? "null"}");
                                
                                Dispatcher.Invoke(() =>
                                {
                                    try
                                    {
                                        if (_viewModel?.CurrentConversation != null)
                                        {
                                            var msg = new Models.Message
                                            {
                                                Role = role == "user" ? Models.MessageRole.User : Models.MessageRole.Assistant,
                                                Content = content,
                                                Timestamp = DateTime.Now,
                                                ModelName = modelName
                                            };
                                            
                                            // ⭐ 只添加到Conversation.Messages用于持久化
                                            // ⭐ 不要添加到_viewModel.Messages，因为UI已由JavaScript显示
                                            _viewModel.CurrentConversation.Messages.Add(msg);
                                            
                                            // 如果是新对话，更新标题
                                            if (_viewModel.CurrentConversation.Title == "新对话" && role == "user")
                                            {
                                                _viewModel.CurrentConversation.Title = content.Length > 20 
                                                    ? content.Substring(0, 20) + "..." 
                                                    : content;
                                            }
                                            
                                            // ⭐⭐⭐ 立即保存对话到独立JSON文件 ⭐⭐⭐
                                            Services.ConversationStorageService.SaveConversation(_viewModel.CurrentConversation);
                                            
                                            // 标记数据需要保存
                                            App.CurrentData?.MarkDirty();
                                            
                                            System.Diagnostics.Debug.WriteLine($"✅ 财税小助手消息已保存到对话: {_viewModel.CurrentConversation.Title}");
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        System.Diagnostics.Debug.WriteLine($"❌ 保存财税小助手消息失败: {ex.Message}");
                                    }
                                });
                            }
                            break;
                            
                        case "taxAssistantRequest":
                            // ⭐⭐⭐ 财税小助手API代理请求 ⭐⭐⭐
                            if (message.TryGetValue("question", out var questionObj) &&
                                message.TryGetValue("requestId", out var requestIdObj))
                            {
                                var question = questionObj.ToString();
                                var requestId = requestIdObj.ToString();
                                
                                // 获取配置参数
                                var apiKey = message.TryGetValue("apiKey", out var apiKeyObj) ? apiKeyObj.ToString() : "api-key";
                                var topicId = message.TryGetValue("topicId", out var topicIdObj) ? topicIdObj.ToString() : "8583111741579341824";
                                var useStream = message.TryGetValue("stream", out var streamObj) && streamObj.ToString() == "True";
                                
                                System.Diagnostics.Debug.WriteLine($"📤 财税小助手API请求: {question.Substring(0, Math.Min(50, question.Length))}...");
                                
                                // 异步调用API
                                _ = CallTaxAssistantApiAsync(requestId, question, apiKey, topicId, useStream);
                            }
                            break;
                            
                        case "expertRequest":
                            // ⭐⭐⭐ 专家模式API代理请求 ⭐⭐⭐
                            if (message.TryGetValue("question", out var expertQuestionObj) &&
                                message.TryGetValue("requestId", out var expertRequestIdObj))
                            {
                                var expertQuestion = expertQuestionObj.ToString();
                                var expertRequestId = expertRequestIdObj.ToString();
                                var expertId = message.TryGetValue("expertId", out var expertIdObj) ? expertIdObj.ToString() : "tax";
                                
                                // 获取配置参数
                                var expertApiKey = message.TryGetValue("apiKey", out var expertApiKeyObj) ? expertApiKeyObj.ToString() : "";
                                var expertTopicId = message.TryGetValue("topicId", out var expertTopicIdObj) ? expertTopicIdObj.ToString() : "";
                                var expertUseStream = message.TryGetValue("stream", out var expertStreamObj) && expertStreamObj.ToString() == "True";
                                
                                System.Diagnostics.Debug.WriteLine($"📤 专家模式API请求 [{expertId}]: {expertQuestion.Substring(0, Math.Min(50, expertQuestion.Length))}...");
                                
                                // 如果是内置财税专家，使用原有的API调用
                                if (expertId == "tax")
                                {
                                    _ = CallTaxAssistantApiAsync(expertRequestId, expertQuestion, expertApiKey, expertTopicId, expertUseStream);
                                }
                                else
                                {
                                    // ⭐⭐⭐ 自定义专家API调用 ⭐⭐⭐
                                    // 从 AppData 中获取专家配置
                                    var expertConfig = _viewModel?.AppData?.ExpertConfigs?.FirstOrDefault(c => c.Id == expertId);
                                    if (expertConfig != null)
                                    {
                                        _ = CallCustomExpertApiAsync(expertRequestId, expertQuestion, expertConfig);
                                    }
                                    else
                                    {
                                        System.Diagnostics.Debug.WriteLine($"❌ 未找到专家配置: {expertId}");
                                        // 发送错误到前端
                                        Dispatcher.InvokeAsync(async () =>
                                        {
                                            if (ChatView?.CoreWebView2 != null)
                                            {
                                                var errorMsg = System.Text.Json.JsonSerializer.Serialize($"未找到专家配置: {expertId}");
                                                await ChatView.CoreWebView2.ExecuteScriptAsync(
                                                    $"window.handleExpertError('{expertRequestId}', {errorMsg})");
                                            }
                                        });
                                    }
                                }
                            }
                            break;
                            
                        case "expertModeChanged":
                            // ⭐ 专家模式切换通知
                            {
                                var expertEnabled = message.TryGetValue("enabled", out var enabledObj) && enabledObj.ToString() == "True";
                                var selectedExpertId = message.TryGetValue("expertId", out var selExpertIdObj) ? selExpertIdObj?.ToString() : null;
                                System.Diagnostics.Debug.WriteLine($"🧠 专家模式切换: Enabled={expertEnabled}, ExpertId={selectedExpertId}");
                            }
                            break;
                            
                        case "saveExpertMessage":
                            // ⭐⭐⭐ 保存专家模式消息 ⭐⭐⭐
                            {
                                var role = message.TryGetValue("role", out var expRoleObj) ? expRoleObj.ToString() : "assistant";
                                var content = message.TryGetValue("content", out var expContentObj) ? expContentObj.ToString() : "";
                                
                                string modelName = null;
                                if (message.TryGetValue("modelName", out var modelNameObj) && modelNameObj != null)
                                {
                                    if (modelNameObj is System.Text.Json.JsonElement modelNameElem)
                                    {
                                        modelName = modelNameElem.ValueKind == System.Text.Json.JsonValueKind.String 
                                            ? modelNameElem.GetString() 
                                            : null;
                                    }
                                    else
                                    {
                                        modelName = modelNameObj.ToString();
                                    }
                                }
                                
                                System.Diagnostics.Debug.WriteLine($"💾 保存专家模式消息: Role={role}, ContentLength={content?.Length ?? 0}, ModelName={modelName ?? "null"}");
                                
                                Dispatcher.Invoke(() =>
                                {
                                    try
                                    {
                                        if (_viewModel?.CurrentConversation != null)
                                        {
                                            var msg = new Models.Message
                                            {
                                                Role = role == "user" ? Models.MessageRole.User : Models.MessageRole.Assistant,
                                                Content = content,
                                                Timestamp = DateTime.Now,
                                                ModelName = modelName
                                            };
                                            
                                            _viewModel.CurrentConversation.Messages.Add(msg);
                                            
                                            if (_viewModel.CurrentConversation.Title == "新对话" && role == "user")
                                            {
                                                _viewModel.CurrentConversation.Title = content.Length > 20 
                                                    ? content.Substring(0, 20) + "..." 
                                                    : content;
                                            }
                                            
                                            Services.ConversationStorageService.SaveConversation(_viewModel.CurrentConversation);
                                            App.CurrentData?.MarkDirty();
                                            
                                            System.Diagnostics.Debug.WriteLine($"✅ 专家模式消息已保存到对话: {_viewModel.CurrentConversation.Title}");
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        System.Diagnostics.Debug.WriteLine($"❌ 保存专家模式消息失败: {ex.Message}");
                                    }
                                });
                            }
                            break;
                            
                        case "requestTocSummary":
                            // ⭐⭐⭐ TOC导航栏摘要请求 ⭐⭐⭐
                            if (message.TryGetValue("msgId", out var tocMsgIdObj) &&
                                message.TryGetValue("content", out var tocContentObj))
                            {
                                var tocMsgId = tocMsgIdObj.ToString();
                                var tocContent = tocContentObj.ToString();
                                
                                System.Diagnostics.Debug.WriteLine($"📝 TOC摘要请求: msgId={tocMsgId}, 内容长度={tocContent?.Length ?? 0}");
                                
                                // 固定请求所属对话；同一消息只接受最新请求的结果。
                                var tocConversationId = _viewModel?.CurrentConversation?.Id;
                                if (!string.IsNullOrEmpty(tocConversationId) &&
                                    message.TryGetValue("requestId", out var tocRequestIdObj))
                                {
                                    var requestId = tocRequestIdObj.ToString();
                                    if (!_tocSummaryRequests.ContainsKey(tocConversationId))
                                        _tocSummaryRequests[tocConversationId] = new Dictionary<string, string>();
                                    _tocSummaryRequests[tocConversationId][tocMsgId] = requestId;
                                    _ = GenerateTocSummaryAsync(tocConversationId, tocMsgId, tocContent, requestId);
                                }
                            }
                            break;
                            
                        case "clearTocSummaryCache":
                            // ⭐⭐⭐ 清空TOC摘要缓存（用户点击重新生成按钮时） ⭐⭐⭐
                            ClearCurrentConversationTocCache();
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 处理 WebView2 消息失败：{ex.Message}");
            }
        }

        // 记录每个流式消息的上次内容长度（用于计算增量）
        private readonly System.Collections.Generic.Dictionary<Message, int> _streamingMessageLastLength = 
            new System.Collections.Generic.Dictionary<Message, int>();

        /// <summary>
        /// ⭐⭐⭐ 生成TOC导航栏摘要 ⭐⭐⭐
        /// </summary>
        private async Task GenerateTocSummaryAsync(string conversationId, string msgId, string content, string requestId)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(content) || content.Length < 20)
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ TOC摘要：内容太短，跳过");
                    return;
                }
                
                // ⭐ 使用启动验证的API配置（gpt-4o-mini，固定地址，避免使用推理模型）
                var activationApiKey = App.CurrentData?.TraySettings?.ActivationApiKey;
                if (string.IsNullOrWhiteSpace(activationApiKey))
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ TOC摘要：没有可用的激活密钥");
                    return;
                }
                
                // 构建提取摘要的提示词（内容分为前文和后文，要求4-20字的精炼摘要）
                var prompt = $@"以下是一段对话内容，分为【前文】和【后文】两部分。请综合理解全文，用4-20个字概括核心主题。

要求：
1. 只输出摘要结果，不要任何前缀或解释
2. 摘要必须在4-20个字之间
3. 抓住文章的核心要点

{content}";
                
                System.Diagnostics.Debug.WriteLine($"📤 TOC摘要请求发送到AI (gpt-4o-mini)...");
                
                // ⭐ 调用API生成摘要（与启动验证完全一致的配置）
                string summary = null;
                using (var httpClient = new System.Net.Http.HttpClient())
                {
                    httpClient.Timeout = TimeSpan.FromSeconds(30);
                    
                    var requestData = new
                    {
                        model = "gpt-4o-mini",  // ⭐ 固定使用 gpt-4o-mini，与启动验证一致
                        messages = new[]
                        {
                            new { role = "user", content = prompt }
                        },
                        max_tokens = 80,       // 4-20字摘要
                        temperature = 0.3,     // 低温度确保稳定输出
                        stream = false
                    };
                    
                    var request = new System.Net.Http.HttpRequestMessage(
                        System.Net.Http.HttpMethod.Post, 
                        "https://api.gptsapi.net/v1/chat/completions"  // ⭐ 固定API地址，与启动验证一致
                    );
                    request.Headers.Add("Authorization", $"Bearer {activationApiKey}");
                    request.Content = new System.Net.Http.StringContent(
                        Newtonsoft.Json.JsonConvert.SerializeObject(requestData),
                        System.Text.Encoding.UTF8,
                        "application/json"
                    );
                    
                    var response = await httpClient.SendAsync(request);
                    var responseBody = await response.Content.ReadAsStringAsync();
                    
                    if (response.IsSuccessStatusCode)
                    {
                        var json = Newtonsoft.Json.Linq.JObject.Parse(responseBody);
                        summary = json["choices"]?[0]?["message"]?["content"]?.ToString();
                    }
                    else
                    {
                        System.Diagnostics.Debug.WriteLine($"⚠️ TOC摘要API调用失败: {(int)response.StatusCode} - {responseBody}");
                    }
                }
                
                if (!string.IsNullOrWhiteSpace(summary))
                {
                    // ⭐ 保存原始摘要用于调试和回退
                    var originalSummary = summary;
                    System.Diagnostics.Debug.WriteLine($"📥 TOC摘要原始返回: {originalSummary.Substring(0, Math.Min(200, originalSummary.Length))}...");
                    
                    // ⭐ 先移除推理模型的思考标签（如 <think>...</think>）
                    summary = System.Text.RegularExpressions.Regex.Replace(summary, @"<think>[\s\S]*?</think>", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    summary = System.Text.RegularExpressions.Regex.Replace(summary, @"<think>[\s\S]*", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    // 移除所有HTML/XML标签
                    summary = System.Text.RegularExpressions.Regex.Replace(summary, @"<[^>]+>", "");
                    // 移除转义的HTML标签
                    summary = System.Text.RegularExpressions.Regex.Replace(summary, @"&lt;[^&]*&gt;", "");
                    
                    // 清理摘要（去除多余的换行、引号等，限制4-20字）
                    summary = summary.Trim().Trim('"', '"', '"', '：', ':').Trim();
                    // 去除可能的前缀（如"摘要："、"主题："等）
                    summary = System.Text.RegularExpressions.Regex.Replace(summary, @"^(摘要|主题|核心|概括|总结|答案|回答)[：:]\s*", "");
                    // 去除"让我"、"我来"等开头
                    summary = System.Text.RegularExpressions.Regex.Replace(summary, @"^(让我|我来|我先|首先|下面)", "");
                    
                    // 如果摘要太短或为空，尝试使用原始内容的回退方案
                    if (string.IsNullOrWhiteSpace(summary) || summary.Length < 2)
                    {
                        System.Diagnostics.Debug.WriteLine($"⚠️ TOC摘要清理后为空，尝试回退方案...");
                        
                        // 回退方案：从原始摘要中提取非标签内容
                        var fallback = originalSummary;
                        // 移除think标签
                        fallback = System.Text.RegularExpressions.Regex.Replace(fallback, @"<think>[\s\S]*?</think>", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        fallback = System.Text.RegularExpressions.Regex.Replace(fallback, @"<think>[\s\S]*", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        // 移除所有标签但保留内容
                        fallback = System.Text.RegularExpressions.Regex.Replace(fallback, @"<[^>]+>", " ");
                        // 移除多余空格和换行
                        fallback = System.Text.RegularExpressions.Regex.Replace(fallback, @"[\r\n\t]+", " ");
                        fallback = System.Text.RegularExpressions.Regex.Replace(fallback, @"\s+", " ");
                        fallback = fallback.Trim();
                        
                        if (!string.IsNullOrWhiteSpace(fallback) && fallback.Length >= 2)
                        {
                            summary = fallback.Length > 20 ? fallback.Substring(0, 17) + "..." : fallback;
                            System.Diagnostics.Debug.WriteLine($"✅ TOC摘要回退成功: {summary}");
                        }
                        else
                        {
                            System.Diagnostics.Debug.WriteLine($"❌ TOC摘要回退也失败，跳过");
                            return;
                        }
                    }
                    else
                    {
                        // 限制长度在4-20字
                        if (summary.Length > 20)
                        {
                            summary = summary.Substring(0, 17) + "...";
                        }
                    }
                    
                    System.Diagnostics.Debug.WriteLine($"✅ TOC摘要生成成功: {summary}");
                    
                    // 验证、保存和发送都在UI线程执行，避免清空缓存与回写交错。
                    // 发送摘要到WebView
                    await Dispatcher.InvokeAsync(async () =>
                    {
                        if (_viewModel?.CurrentConversation?.Id != conversationId ||
                            !_tocSummaryRequests.TryGetValue(conversationId, out var requests) ||
                            !requests.TryGetValue(msgId, out var latestRequestId) ||
                            latestRequestId != requestId)
                            return;

                        SaveTocSummaryToCache(conversationId, msgId, summary);
                        if (ChatView?.CoreWebView2 != null)
                        {
                            var escapedSummary = summary.Replace("\\", "\\\\").Replace("'", "\\'").Replace("\n", " ").Replace("\r", "");
                            await ChatView.CoreWebView2.ExecuteScriptAsync(
                                $"window.receiveTocSummary({Newtonsoft.Json.JsonConvert.SerializeObject(msgId)}, '{escapedSummary}', {Newtonsoft.Json.JsonConvert.SerializeObject(requestId)});"
                            );
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ TOC摘要生成失败: {ex.Message}");
            }
        }
        
        /// <summary>
        /// ⭐ TOC摘要缓存（按对话ID存储）
        /// </summary>
        private Dictionary<string, Dictionary<string, string>> _tocSummaryCache = new Dictionary<string, Dictionary<string, string>>();
        // UI线程维护；清空或切换对话后，旧请求不能再写入缓存。
        private readonly Dictionary<string, Dictionary<string, string>> _tocSummaryRequests = new Dictionary<string, Dictionary<string, string>>();
        
        /// <summary>
        /// ⭐ 保存TOC摘要到缓存和文件
        /// </summary>
        private void SaveTocSummaryToCache(string conversationId, string msgId, string summary)
        {
            try
            {
                if (string.IsNullOrEmpty(conversationId)) return;
                
                // 添加到内存缓存
                if (!_tocSummaryCache.ContainsKey(conversationId))
                {
                    _tocSummaryCache[conversationId] = new Dictionary<string, string>();
                }
                _tocSummaryCache[conversationId][msgId] = summary;
                
                // 保存到文件
                var summaryFile = System.IO.Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    "AppData", "Conversations", $"{conversationId}_summaries.json"
                );
                
                var dir = System.IO.Path.GetDirectoryName(summaryFile);
                if (!System.IO.Directory.Exists(dir))
                {
                    System.IO.Directory.CreateDirectory(dir);
                }
                
                var json = Newtonsoft.Json.JsonConvert.SerializeObject(_tocSummaryCache[conversationId], Newtonsoft.Json.Formatting.Indented);
                System.IO.File.WriteAllText(summaryFile, json, System.Text.Encoding.UTF8);
                
                System.Diagnostics.Debug.WriteLine($"💾 TOC摘要已保存: {msgId} -> {summary}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 保存TOC摘要失败: {ex.Message}");
            }
        }
        
        /// <summary>
        /// ⭐ 清空当前对话的TOC摘要缓存（用户点击重新生成按钮时调用）
        /// </summary>
        private void ClearCurrentConversationTocCache()
        {
            try
            {
                var conversationId = _viewModel?.CurrentConversation?.Id;
                if (string.IsNullOrEmpty(conversationId))
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ 清空TOC缓存：没有当前对话");
                    return;
                }
                
                _tocSummaryRequests.Remove(conversationId);

                // 清空内存缓存
                if (_tocSummaryCache.ContainsKey(conversationId))
                {
                    _tocSummaryCache[conversationId].Clear();
                    System.Diagnostics.Debug.WriteLine($"🗑️ TOC内存缓存已清空: {conversationId}");
                }
                
                // 删除缓存文件（重新生成后会创建新文件）
                var summaryFile = System.IO.Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    "AppData", "Conversations", $"{conversationId}_summaries.json"
                );
                
                if (System.IO.File.Exists(summaryFile))
                {
                    System.IO.File.Delete(summaryFile);
                    System.Diagnostics.Debug.WriteLine($"🗑️ TOC摘要文件已删除: {summaryFile}");
                }
                
                System.Diagnostics.Debug.WriteLine($"✅ TOC摘要缓存已清空，准备重新生成");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 清空TOC摘要缓存失败: {ex.Message}");
            }
        }
        
        /// <summary>
        /// ⭐ 加载TOC摘要缓存
        /// </summary>
        private void LoadTocSummaryCache(string conversationId)
        {
            try
            {
                if (string.IsNullOrEmpty(conversationId)) return;
                
                var summaryFile = System.IO.Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    "AppData", "Conversations", $"{conversationId}_summaries.json"
                );
                
                if (System.IO.File.Exists(summaryFile))
                {
                    var json = System.IO.File.ReadAllText(summaryFile, System.Text.Encoding.UTF8);
                    var cache = Newtonsoft.Json.JsonConvert.DeserializeObject<Dictionary<string, string>>(json);
                    if (cache != null)
                    {
                        _tocSummaryCache[conversationId] = cache;
                        System.Diagnostics.Debug.WriteLine($"📂 TOC摘要缓存已加载: {cache.Count} 条");
                        
                        // 发送缓存到WebView
                        _ = SendCachedSummariesToWebView(conversationId, cache);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 加载TOC摘要缓存失败: {ex.Message}");
            }
        }
        
        /// <summary>
        /// ⭐ 发送缓存的摘要到WebView
        /// </summary>
        private async Task SendCachedSummariesToWebView(string conversationId, Dictionary<string, string> cache)
        {
            try
            {
                await Dispatcher.InvokeAsync(async () =>
                {
                    if (_viewModel?.CurrentConversation?.Id == conversationId && ChatView?.CoreWebView2 != null)
                    {
                        var cacheJson = Newtonsoft.Json.JsonConvert.SerializeObject(cache);
                        var escapedJson = cacheJson.Replace("\\", "\\\\").Replace("'", "\\'");
                        await ChatView.CoreWebView2.ExecuteScriptAsync(
                            $"window.loadTocSummaryCache && window.loadTocSummaryCache('{escapedJson}');"
                        );
                    }
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 发送TOC摘要缓存失败: {ex.Message}");
            }
        }

        /// <summary>
        /// ⭐⭐⭐ 财税小助手API代理调用（支持流式输出） ⭐⭐⭐
        /// </summary>
        private async Task CallTaxAssistantApiAsync(string requestId, string question, string apiKey, string topicId, bool useStream)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine($"════════════════════════════════════════");
                System.Diagnostics.Debug.WriteLine($"📤 财税小助手API开始调用");
                System.Diagnostics.Debug.WriteLine($"   RequestId: {requestId}");
                System.Diagnostics.Debug.WriteLine($"   问题: {question}");
                System.Diagnostics.Debug.WriteLine($"   TopicId: {topicId}");
                System.Diagnostics.Debug.WriteLine($"   流式: {useStream}");
                System.Diagnostics.Debug.WriteLine($"════════════════════════════════════════");

                using (var httpClient = new System.Net.Http.HttpClient())
                {
                    httpClient.Timeout = TimeSpan.FromSeconds(120);
                    
                    var requestBody = new
                    {
                        question = question,
                        searchTopicId = topicId,
                        stream = useStream,
                        lang = "zh"
                    };
                    
                    var jsonContent = System.Text.Json.JsonSerializer.Serialize(requestBody);
                    var content = new System.Net.Http.StringContent(jsonContent, System.Text.Encoding.UTF8, "application/json");
                    
                    httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {apiKey}");
                    
                    if (useStream)
                    {
                        // ⭐⭐⭐ 流式响应处理 ⭐⭐⭐
                        var request = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Post, "https://metaso.cn/api/open/search/v2");
                        request.Content = content;
                        
                        var response = await httpClient.SendAsync(request, System.Net.Http.HttpCompletionOption.ResponseHeadersRead);
                        
                        System.Diagnostics.Debug.WriteLine($"📥 流式响应状态: {(int)response.StatusCode} {response.StatusCode}");
                        
                        if (!response.IsSuccessStatusCode)
                        {
                            var errorText = await response.Content.ReadAsStringAsync();
                            throw new Exception($"API请求失败: {(int)response.StatusCode} - {errorText}");
                        }
                        
                        // 通知JavaScript开始流式输出
                        System.Diagnostics.Debug.WriteLine($"🚀 准备调用JS: handleTaxAssistantStreamStart");
                        await Dispatcher.InvokeAsync(async () =>
                        {
                            if (ChatView?.CoreWebView2 != null)
                            {
                                try
                                {
                                    var result = await ChatView.CoreWebView2.ExecuteScriptAsync(
                                        $"window.handleTaxAssistantStreamStart('{requestId}')");
                                    System.Diagnostics.Debug.WriteLine($"✅ JS StreamStart 调用成功: {result}");
                                }
                                catch (Exception jsEx)
                                {
                                    System.Diagnostics.Debug.WriteLine($"❌ JS StreamStart 调用失败: {jsEx.Message}");
                                }
                            }
                            else
                            {
                                System.Diagnostics.Debug.WriteLine($"⚠️ ChatView 或 CoreWebView2 为空");
                            }
                        });
                        
                        // 读取流式响应
                        using (var stream = await response.Content.ReadAsStreamAsync())
                        using (var reader = new System.IO.StreamReader(stream))
                        {
                            string line;
                            int lineCount = 0;
                            int textChunkCount = 0;
                            
                            while ((line = await reader.ReadLineAsync()) != null)
                            {
                                lineCount++;
                                if (string.IsNullOrWhiteSpace(line)) continue;
                                
                                // 调试：显示收到的每一行（前100字符）
                                if (lineCount <= 5 || line.Contains("append-text"))
                                {
                                    System.Diagnostics.Debug.WriteLine($"📦 Line {lineCount}: {line.Substring(0, Math.Min(100, line.Length))}...");
                                }
                                
                                if (line.StartsWith("data:"))
                                {
                                    var dataStr = line.Substring(5).Trim();
                                    if (dataStr == "[DONE]")
                                    {
                                        System.Diagnostics.Debug.WriteLine($"✅ 流式响应结束，共 {lineCount} 行，{textChunkCount} 个文本块");
                                        break;
                                    }
                                    
                                    try
                                    {
                                        var jsonDoc = System.Text.Json.JsonDocument.Parse(dataStr);
                                        var root = jsonDoc.RootElement;
                                        
                                        if (root.TryGetProperty("type", out var typeElem))
                                        {
                                            var msgType = typeElem.GetString();
                                            
                                            if (msgType == "append-text" && root.TryGetProperty("text", out var textElem))
                                            {
                                                var text = textElem.GetString();
                                                if (!string.IsNullOrEmpty(text))
                                                {
                                                    textChunkCount++;
                                                    if (textChunkCount <= 3)
                                                    {
                                                        System.Diagnostics.Debug.WriteLine($"📝 文本块 #{textChunkCount}: {text.Substring(0, Math.Min(50, text.Length))}...");
                                                    }
                                                    
                                                    // 发送文本块到JavaScript
                                                    var chunkJson = System.Text.Json.JsonSerializer.Serialize(text);
                                                    await Dispatcher.InvokeAsync(async () =>
                                                    {
                                                        if (ChatView?.CoreWebView2 != null)
                                                        {
                                                            try
                                                            {
                                                                await ChatView.CoreWebView2.ExecuteScriptAsync(
                                                                    $"window.handleTaxAssistantStreamChunk('{requestId}', {chunkJson})");
                                                            }
                                                            catch (Exception jsEx)
                                                            {
                                                                System.Diagnostics.Debug.WriteLine($"❌ JS Chunk 调用失败: {jsEx.Message}");
                                                            }
                                                        }
                                                    });
                                                }
                                            }
                                            else if (msgType == "set-reference" && root.TryGetProperty("list", out var listElem))
                                            {
                                                // 保存参考来源，稍后发送
                                                var refsJson = listElem.GetRawText();
                                                System.Diagnostics.Debug.WriteLine($"📚 收到参考来源");
                                                await Dispatcher.InvokeAsync(async () =>
                                                {
                                                    if (ChatView?.CoreWebView2 != null)
                                                    {
                                                        await ChatView.CoreWebView2.ExecuteScriptAsync(
                                                            $"window.handleTaxAssistantReferences('{requestId}', {refsJson})");
                                                    }
                                                });
                                            }
                                            else if (msgType == "balance" && root.TryGetProperty("data", out var balanceElem))
                                            {
                                                System.Diagnostics.Debug.WriteLine($"💰 API余额: {balanceElem}");
                                            }
                                            else if (msgType == "heartbeat")
                                            {
                                                // 心跳消息，忽略
                                            }
                                            else if (msgType == "query")
                                            {
                                                System.Diagnostics.Debug.WriteLine($"🔍 查询信息收到");
                                            }
                                            else
                                            {
                                                System.Diagnostics.Debug.WriteLine($"📦 其他消息类型: {msgType}");
                                            }
                                        }
                                    }
                                    catch (System.Text.Json.JsonException ex)
                                    {
                                        System.Diagnostics.Debug.WriteLine($"⚠️ JSON解析失败: {ex.Message}");
                                    }
                                }
                            }
                            
                            System.Diagnostics.Debug.WriteLine($"📊 流式读取统计: 共 {lineCount} 行, {textChunkCount} 个文本块");
                        }
                        
                        // 通知JavaScript流式输出结束
                        System.Diagnostics.Debug.WriteLine($"🏁 准备调用JS: handleTaxAssistantStreamEnd");
                        await Dispatcher.InvokeAsync(async () =>
                        {
                            if (ChatView?.CoreWebView2 != null)
                            {
                                try
                                {
                                    var result = await ChatView.CoreWebView2.ExecuteScriptAsync(
                                        $"window.handleTaxAssistantStreamEnd('{requestId}')");
                                    System.Diagnostics.Debug.WriteLine($"✅ JS StreamEnd 调用成功: {result}");
                                    System.Diagnostics.Debug.WriteLine($"✅ 财税小助手流式输出完成");
                                }
                                catch (Exception jsEx)
                                {
                                    System.Diagnostics.Debug.WriteLine($"❌ JS StreamEnd 调用失败: {jsEx.Message}");
                                }
                            }
                        });
                    }
                    else
                    {
                        // ⭐⭐⭐ 非流式响应处理 ⭐⭐⭐
                        var response = await httpClient.PostAsync("https://metaso.cn/api/open/search/v2", content);
                        
                        System.Diagnostics.Debug.WriteLine($"📥 响应状态: {(int)response.StatusCode} {response.StatusCode}");
                        
                        var responseText = await response.Content.ReadAsStringAsync();
                        System.Diagnostics.Debug.WriteLine($"📥 响应内容: {responseText.Substring(0, Math.Min(500, responseText.Length))}...");
                        
                        // 将响应发送回JavaScript
                        var responseData = new
                        {
                            type = "taxAssistantResponse",
                            requestId = requestId,
                            success = response.IsSuccessStatusCode,
                            statusCode = (int)response.StatusCode,
                            data = responseText
                        };
                        
                        var responseJson = System.Text.Json.JsonSerializer.Serialize(responseData);
                        
                        await Dispatcher.InvokeAsync(async () =>
                        {
                            if (ChatView?.CoreWebView2 != null)
                            {
                                await ChatView.CoreWebView2.ExecuteScriptAsync(
                                    $"window.handleTaxAssistantResponse({responseJson})");
                                System.Diagnostics.Debug.WriteLine($"✅ 财税小助手响应已发送到WebView");
                            }
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 财税小助手API调用失败: {ex.Message}");
                
                // 发送错误响应
                var errorData = new
                {
                    type = "taxAssistantResponse",
                    requestId = requestId,
                    success = false,
                    error = ex.Message
                };
                
                var errorJson = System.Text.Json.JsonSerializer.Serialize(errorData);
                
                await Dispatcher.InvokeAsync(async () =>
                {
                    if (ChatView?.CoreWebView2 != null)
                    {
                        await ChatView.CoreWebView2.ExecuteScriptAsync(
                            $"window.handleTaxAssistantResponse({errorJson})");
                    }
                });
            }
        }

        /// <summary>
        /// ⭐⭐⭐ 自定义专家API调用（使用ExpertConfig配置） ⭐⭐⭐
        /// </summary>
        private async Task CallCustomExpertApiAsync(string requestId, string question, Models.ExpertConfig expertConfig)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine($"════════════════════════════════════════");
                System.Diagnostics.Debug.WriteLine($"📤 自定义专家API开始调用");
                System.Diagnostics.Debug.WriteLine($"   RequestId: {requestId}");
                System.Diagnostics.Debug.WriteLine($"   专家名称: {expertConfig.Name}");
                System.Diagnostics.Debug.WriteLine($"   URL: {expertConfig.Url}");
                System.Diagnostics.Debug.WriteLine($"   问题: {question}");
                System.Diagnostics.Debug.WriteLine($"   流式: {expertConfig.EnableStreaming}");
                System.Diagnostics.Debug.WriteLine($"════════════════════════════════════════");

                // 验证URL
                if (string.IsNullOrWhiteSpace(expertConfig.Url))
                {
                    throw new Exception("专家配置的URL不能为空");
                }

                using (var httpClient = new System.Net.Http.HttpClient())
                {
                    httpClient.Timeout = TimeSpan.FromSeconds(120);
                    
                    // 构建请求体
                    string requestBody = expertConfig.BuildRequestBody(question);
                    
                    // 创建请求
                    var request = new System.Net.Http.HttpRequestMessage(
                        new System.Net.Http.HttpMethod(expertConfig.Method.ToString()),
                        expertConfig.Url
                    );
                    
                    // 添加请求头
                    foreach (var header in expertConfig.Headers)
                    {
                        if (!string.IsNullOrWhiteSpace(header.Key))
                        {
                            request.Headers.TryAddWithoutValidation(header.Key, header.Value);
                        }
                    }
                    
                    // 添加认证头
                    if (!string.IsNullOrWhiteSpace(expertConfig.ApiKey))
                    {
                        request.Headers.TryAddWithoutValidation(
                            expertConfig.AuthHeaderName ?? "Authorization",
                            (expertConfig.AuthPrefix ?? "Bearer ") + expertConfig.ApiKey
                        );
                    }
                    
                    // 添加请求体（POST/PUT/PATCH）
                    if (expertConfig.Method == Models.ExpertHttpMethod.POST ||
                        expertConfig.Method == Models.ExpertHttpMethod.PUT ||
                        expertConfig.Method == Models.ExpertHttpMethod.PATCH)
                    {
                        request.Content = new System.Net.Http.StringContent(
                            requestBody, 
                            System.Text.Encoding.UTF8, 
                            "application/json"
                        );
                    }
                    
                    System.Diagnostics.Debug.WriteLine($"📤 请求体: {requestBody.Substring(0, Math.Min(200, requestBody.Length))}...");
                    
                    if (expertConfig.EnableStreaming)
                    {
                        // ⭐⭐⭐ 流式响应处理 ⭐⭐⭐
                        var response = await httpClient.SendAsync(request, System.Net.Http.HttpCompletionOption.ResponseHeadersRead);
                        
                        System.Diagnostics.Debug.WriteLine($"📥 流式响应状态: {(int)response.StatusCode} {response.StatusCode}");
                        
                        if (!response.IsSuccessStatusCode)
                        {
                            var errorText = await response.Content.ReadAsStringAsync();
                            throw new Exception($"API请求失败: {(int)response.StatusCode} - {errorText}");
                        }
                        
                        // 通知JavaScript开始流式输出
                        var expertNameJson = System.Text.Json.JsonSerializer.Serialize(expertConfig.Name);
                        await Dispatcher.InvokeAsync(async () =>
                        {
                            if (ChatView?.CoreWebView2 != null)
                            {
                                await ChatView.CoreWebView2.ExecuteScriptAsync(
                                    $"window.handleExpertStreamStart('{requestId}', {expertNameJson})");
                            }
                        });
                        
                        // 读取流式响应
                        using (var stream = await response.Content.ReadAsStreamAsync())
                        using (var reader = new System.IO.StreamReader(stream))
                        {
                            string line;
                            int lineCount = 0;
                            int textChunkCount = 0;
                            
                            while ((line = await reader.ReadLineAsync()) != null)
                            {
                                lineCount++;
                                if (string.IsNullOrWhiteSpace(line)) continue;
                                
                                if (line.StartsWith("data:"))
                                {
                                    var dataStr = line.Substring(5).Trim();
                                    if (dataStr == "[DONE]") break;
                                    
                                    try
                                    {
                                        var jsonDoc = System.Text.Json.JsonDocument.Parse(dataStr);
                                        var root = jsonDoc.RootElement;
                                        
                                        // ⭐ 处理 metaso 格式的流式响应 {"type":"append-text","text":"..."}
                                        if (root.TryGetProperty("type", out var typeElem))
                                        {
                                            var msgType = typeElem.GetString();
                                            
                                            if (msgType == "append-text" && root.TryGetProperty("text", out var textElem))
                                            {
                                                var text = textElem.GetString();
                                                if (!string.IsNullOrEmpty(text))
                                                {
                                                    textChunkCount++;
                                                    if (textChunkCount <= 3)
                                                    {
                                                        System.Diagnostics.Debug.WriteLine($"📝 [自定义专家] 文本块 #{textChunkCount}: {text.Substring(0, Math.Min(50, text.Length))}...");
                                                    }
                                                    
                                                    var chunkJson = System.Text.Json.JsonSerializer.Serialize(text);
                                                    await Dispatcher.InvokeAsync(async () =>
                                                    {
                                                        if (ChatView?.CoreWebView2 != null)
                                                        {
                                                            await ChatView.CoreWebView2.ExecuteScriptAsync(
                                                                $"window.handleExpertStreamChunk('{requestId}', {chunkJson})");
                                                        }
                                                    });
                                                }
                                            }
                                            else if (msgType == "set-reference" && root.TryGetProperty("list", out var listElem))
                                            {
                                                // 处理参考来源
                                                var refsJson = listElem.GetRawText();
                                                System.Diagnostics.Debug.WriteLine($"📚 [自定义专家] 收到参考来源");
                                                await Dispatcher.InvokeAsync(async () =>
                                                {
                                                    if (ChatView?.CoreWebView2 != null)
                                                    {
                                                        await ChatView.CoreWebView2.ExecuteScriptAsync(
                                                            $"window.handleExpertReferences('{requestId}', {refsJson})");
                                                    }
                                                });
                                            }
                                        }
                                        else
                                        {
                                            // 尝试使用配置的 ContentPath 提取内容
                                            var content = ExtractContentFromExpertResponse(dataStr, expertConfig);
                                            if (!string.IsNullOrEmpty(content))
                                            {
                                                var chunkJson = System.Text.Json.JsonSerializer.Serialize(content);
                                                await Dispatcher.InvokeAsync(async () =>
                                                {
                                                    if (ChatView?.CoreWebView2 != null)
                                                    {
                                                        await ChatView.CoreWebView2.ExecuteScriptAsync(
                                                            $"window.handleExpertStreamChunk('{requestId}', {chunkJson})");
                                                    }
                                                });
                                            }
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        System.Diagnostics.Debug.WriteLine($"⚠️ [自定义专家] 解析流式数据失败: {ex.Message}");
                                    }
                                }
                            }
                            
                            System.Diagnostics.Debug.WriteLine($"📊 [自定义专家] 流式读取完成: 共 {lineCount} 行, {textChunkCount} 个文本块");
                        }
                        
                        // 通知流式输出结束
                        await Dispatcher.InvokeAsync(async () =>
                        {
                            if (ChatView?.CoreWebView2 != null)
                            {
                                await ChatView.CoreWebView2.ExecuteScriptAsync(
                                    $"window.handleExpertStreamEnd('{requestId}')");
                            }
                        });
                    }
                    else
                    {
                        // ⭐⭐⭐ 非流式响应处理 ⭐⭐⭐
                        var response = await httpClient.SendAsync(request);
                        
                        System.Diagnostics.Debug.WriteLine($"📥 响应状态: {(int)response.StatusCode} {response.StatusCode}");
                        
                        var responseText = await response.Content.ReadAsStringAsync();
                        System.Diagnostics.Debug.WriteLine($"📥 响应内容: {responseText.Substring(0, Math.Min(500, responseText.Length))}...");
                        
                        if (!response.IsSuccessStatusCode)
                        {
                            throw new Exception($"API请求失败: {(int)response.StatusCode} - {responseText}");
                        }
                        
                        // 解析响应内容
                        var content = ExtractContentFromExpertResponse(responseText, expertConfig);
                        
                        // 发送响应到JavaScript
                        var expertNameJson = System.Text.Json.JsonSerializer.Serialize(expertConfig.Name);
                        var contentJson = System.Text.Json.JsonSerializer.Serialize(content ?? responseText);
                        
                        await Dispatcher.InvokeAsync(async () =>
                        {
                            if (ChatView?.CoreWebView2 != null)
                            {
                                await ChatView.CoreWebView2.ExecuteScriptAsync(
                                    $"window.handleExpertResponse('{requestId}', {contentJson}, {expertNameJson})");
                            }
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 自定义专家API调用失败: {ex.Message}");
                
                var errorMsg = System.Text.Json.JsonSerializer.Serialize(ex.Message);
                
                await Dispatcher.InvokeAsync(async () =>
                {
                    if (ChatView?.CoreWebView2 != null)
                    {
                        await ChatView.CoreWebView2.ExecuteScriptAsync(
                            $"window.handleExpertError('{requestId}', {errorMsg})");
                    }
                });
            }
        }

        /// <summary>
        /// 从专家API响应中提取内容
        /// </summary>
        private string ExtractContentFromExpertResponse(string responseText, Models.ExpertConfig expertConfig)
        {
            try
            {
                var jsonDoc = System.Text.Json.JsonDocument.Parse(responseText);
                var root = jsonDoc.RootElement;
                
                // 使用配置的路径提取内容
                var contentPath = expertConfig.ResponseConfig?.ContentPath ?? "data.content";
                var pathParts = contentPath.Split('.');
                
                var current = root;
                foreach (var part in pathParts)
                {
                    // 处理数组索引，如 "choices[0]"
                    if (part.Contains("["))
                    {
                        var bracketIndex = part.IndexOf('[');
                        var propName = part.Substring(0, bracketIndex);
                        var indexStr = part.Substring(bracketIndex + 1, part.Length - bracketIndex - 2);
                        
                        if (int.TryParse(indexStr, out int index))
                        {
                            if (current.TryGetProperty(propName, out var arrayElem) && 
                                arrayElem.ValueKind == System.Text.Json.JsonValueKind.Array)
                            {
                                current = arrayElem[index];
                            }
                            else
                            {
                                return null;
                            }
                        }
                    }
                    else
                    {
                        if (current.TryGetProperty(part, out var nextElem))
                        {
                            current = nextElem;
                        }
                        else
                        {
                            return null;
                        }
                    }
                }
                
                return current.ValueKind == System.Text.Json.JsonValueKind.String 
                    ? current.GetString() 
                    : current.GetRawText();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 解析专家响应失败: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// 消息集合变化时的处理（同步到 WebView2）
        /// </summary>
        private async void Messages_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (!_isWebViewInitialized) return;

            try
            {
                // 新增消息
                if (e.Action == NotifyCollectionChangedAction.Add && e.NewItems != null)
                {
                    foreach (Message msg in e.NewItems)
                    {
                        // 如果是流式输出的消息，开始流式模式
                        if (msg.IsStreaming)
                        {
                            // ⭐ 传递消息ID用于目录定位
                            var msgIdJson = System.Text.Json.JsonSerializer.Serialize(msg.Id);
                            // ⭐⭐ 传递当前模型名称
                            var modelNameJson = System.Text.Json.JsonSerializer.Serialize(_viewModel?.CurrentApiConfig?.Name ?? "AI助手");
                            await ChatView.CoreWebView2.ExecuteScriptAsync(
                                $"window.chatApi.startStreaming('{msg.Role.ToString().ToLower()}', {msgIdJson}, {modelNameJson})");

                            // 初始化长度记录
                            _streamingMessageLastLength[msg] = 0;

                            // 监听消息内容变化
                            msg.PropertyChanged += async (s, pe) =>
                            {
                                if (pe.PropertyName == nameof(msg.Content))
                                {
                                    // 计算新增的内容块（增量）
                                    var currentContent = msg.Content ?? "";
                                    var lastLength = _streamingMessageLastLength.ContainsKey(msg) ? _streamingMessageLastLength[msg] : 0;
                                    
                                    if (currentContent.Length > lastLength)
                                    {
                                        var chunk = currentContent.Substring(lastLength);
                                        _streamingMessageLastLength[msg] = currentContent.Length;
                                        
                                        System.Diagnostics.Debug.WriteLine($"📤 [MainWindow] 发送 chunk 到 WebView: {chunk.Length} 字符");
                                        var escapedChunk = System.Text.Json.JsonSerializer.Serialize(chunk);
                                        await ChatView.CoreWebView2.ExecuteScriptAsync(
                                            $"window.chatApi.appendStreamChunk({escapedChunk})");
                                    }
                                }
                                // ⭐ 注意：不在这里处理 IsStreaming = false，统一由 StreamingCompleted 事件处理
                                // 这样可以避免重复调用 endStreaming() 和确保最终内容完整
                            };
                        }
                        else
                        {
                            // 普通消息，直接显示（包含附件）
                            var role = msg.Role.ToString().ToLower();
                            var contentLength = msg.Content?.Length ?? 0;
                            
                            System.Diagnostics.Debug.WriteLine($"📝 准备同步消息: Role={role}, Content长度={contentLength}");
                            
                            // 序列化附件
                            string attachmentsJson = "null";
                            if (msg.Attachments != null && msg.Attachments.Count > 0)
                            {
                                System.Diagnostics.Debug.WriteLine($"📎 消息包含 {msg.Attachments.Count} 个附件");
                                
                                var attachmentData = msg.Attachments.Select(att => {
                                    var dataUrl = GetImageDataUrl(att);
                                    System.Diagnostics.Debug.WriteLine($"   - {att.FileName}: DataUrl长度={dataUrl?.Length ?? 0}");
                                    return new
                                    {
                                        FileName = att.FileName,
                                        FilePath = att.FilePath,
                                        Type = (int)att.Type,
                                        DataUrl = dataUrl
                                    };
                                }).ToList();
                                
                                attachmentsJson = System.Text.Json.JsonSerializer.Serialize(attachmentData);
                                System.Diagnostics.Debug.WriteLine($"📦 附件JSON长度: {attachmentsJson.Length}");
                            }
                            
                            // ⭐ 序列化引用信息
                            string quoteJson = "null";
                            if (msg.Quote != null)
                            {
                                quoteJson = System.Text.Json.JsonSerializer.Serialize(new
                                {
                                    Text = msg.Quote.Text,
                                    FullText = msg.Quote.FullText,
                                    IsPartial = msg.Quote.IsPartial
                                });
                                System.Diagnostics.Debug.WriteLine($"📑 消息包含引用: {(msg.Quote.IsPartial ? "部分" : "完整")}");
                            }
                            
                            var content = System.Text.Json.JsonSerializer.Serialize(msg.Content ?? "");
                            var messageIdJson = System.Text.Json.JsonSerializer.Serialize(msg.Id);
                            var script = $"window.chatApi.appendMessage('{role}', {content}, {attachmentsJson}, {quoteJson}, {messageIdJson})";
                            var scriptLength = script.Length;
                            
                            System.Diagnostics.Debug.WriteLine($"🚀 执行脚本，总长度: {scriptLength} ({scriptLength / 1024:F1} KB)");
                            
                            try
                            {
                                // 🚀 对超大数据（>2MB）使用 PostWebMessageAsJson 避免 ExecuteScriptAsync 限制
                                if (scriptLength > 2 * 1024 * 1024)
                                {
                                    System.Diagnostics.Debug.WriteLine($"📊 数据过大({scriptLength / 1024 / 1024:F2} MB)，使用 PostWebMessageAsJson");
                                    
                                    var messageData = new
                                    {
                                        type = "appendMessage",
                                        role = role,
                                        content = msg.Content ?? "",
                                        attachments = msg.Attachments?.Select(att => new
                                        {
                                            FileName = att.FileName,
                                            FilePath = att.FilePath,
                                            Type = (int)att.Type,
                                            DataUrl = GetImageDataUrl(att)
                                        }).ToList(),
                                        quote = msg.Quote != null ? new
                                        {
                                            Text = msg.Quote.Text,
                                            FullText = msg.Quote.FullText,
                                            IsPartial = msg.Quote.IsPartial
                                        } : null,
                                        messageId = msg.Id
                                    };
                                    
                                    var json = System.Text.Json.JsonSerializer.Serialize(messageData);
                                    ChatView.CoreWebView2.PostWebMessageAsJson(json); // 注意：此方法是 void，不需要 await
                                    System.Diagnostics.Debug.WriteLine($"✅ 大数据通过 PostWebMessageAsJson 发送成功");
                                }
                                else
                                {
                                    await ChatView.CoreWebView2.ExecuteScriptAsync(script);
                                    System.Diagnostics.Debug.WriteLine($"✅ 消息同步成功");
                                }
                            }
                            catch (Exception scriptEx)
                            {
                                System.Diagnostics.Debug.WriteLine($"❌ 消息同步失败: {scriptEx.Message}");
                                System.Diagnostics.Debug.WriteLine($"❌ 堆栈跟踪: {scriptEx.StackTrace}");
                                
                                // 如果是因为字符串太长
                                if (scriptLength > 1000000)
                                {
                                    System.Diagnostics.Debug.WriteLine($"⚠️ 数据过大 ({scriptLength / 1024 / 1024:F2} MB)");
                                    MessageBox.Show($"数据过大，无法显示！\n\n大小: {scriptLength / 1024 / 1024:F2} MB\n\n这可能是由于：\n1. 消息内容过长（超过{contentLength}字符）\n2. 图片过大\n\n建议：\n- 使用较小的图片\n- 分段发送长文本", 
                                        "数据过大", MessageBoxButton.OK, MessageBoxImage.Warning);
                                }
                                throw;
                            }
                        }
                    }
                }
                // 清空消息
                else if (e.Action == NotifyCollectionChangedAction.Reset)
                {
                    await ChatView.CoreWebView2.ExecuteScriptAsync("window.chatApi.clearChat()");
                    _streamingMessageLastLength.Clear();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 同步消息到 WebView2 失败：{ex.Message}");
            }
        }

        /// <summary>
        /// 对话切换事件处理 - 保存旧对话输入，恢复新对话输入
        /// </summary>
        private async void OnConversationSwitched(object sender, Conversation newConversation)
        {
            _tocSummaryRequests.Clear();
            if (!_isWebViewInitialized) return;

            try
            {
                // ⭐ 保存上一个对话的输入内容
                if (_previousConversation != null && _previousConversation != newConversation)
                {
                    var previousInput = await GetWebViewInputText();
                    _previousConversation.PendingInput = previousInput ?? string.Empty;
                    System.Diagnostics.Debug.WriteLine($"💾 保存对话 [{_previousConversation.Title}] 的输入: {previousInput?.Length ?? 0} 字符");
                }
                
                // ⭐ 清空WebView中的TOC摘要缓存
                if (ChatView?.CoreWebView2 != null)
                {
                    await ChatView.CoreWebView2.ExecuteScriptAsync("window.clearTocSummaryCache && window.clearTocSummaryCache();");
                }
                
                // ⭐ 恢复新对话的输入内容（或清空）
                if (newConversation != null)
                {
                    var pendingInput = newConversation.PendingInput ?? string.Empty;
                    if (!string.IsNullOrEmpty(pendingInput))
                    {
                        await SetWebViewInputText(pendingInput);
                        System.Diagnostics.Debug.WriteLine($"📥 恢复对话 [{newConversation.Title}] 的输入: {pendingInput.Length} 字符");
                    }
                    else
                    {
                        await ClearWebViewInput();
                        System.Diagnostics.Debug.WriteLine($"🗑️ 清空新对话 [{newConversation.Title}] 的输入框");
                    }
                    
                    // ⭐ 加载新对话的TOC摘要缓存
                    LoadTocSummaryCache(newConversation.Id);
                }
                else
                {
                    await ClearWebViewInput();
                }
                
                // ⭐ 更新上一个对话引用
                _previousConversation = newConversation;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 对话切换输入框处理失败：{ex.Message}");
            }
        }
        
        /// <summary>
        /// 获取 WebView2 输入框文本
        /// </summary>
        public async Task<string> GetWebViewInputText()
        {
            if (_isWebViewInitialized && ChatView?.CoreWebView2 != null)
            {
                try
                {
                    var result = await ChatView.CoreWebView2.ExecuteScriptAsync("window.chatApi.getInputText()");
                    // 返回的是 JSON 字符串，需要反序列化
                    if (!string.IsNullOrEmpty(result) && result != "null")
                    {
                        return System.Text.Json.JsonSerializer.Deserialize<string>(result);
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ 获取 WebView2 输入框文本失败：{ex.Message}");
                }
            }
            return string.Empty;
        }

        /// <summary>
        /// 流式输出完成事件处理 - 确保最后一条消息同步到WebView
        /// </summary>
        private async void OnStreamingCompleted(object sender, Message completedMessage)
        {
            if (!_isWebViewInitialized || completedMessage == null) return;

            try
            {
                var finalLength = completedMessage.Content?.Length ?? 0;
                System.Diagnostics.Debug.WriteLine($"🔔 [MainWindow] 收到 StreamingCompleted 事件，最终消息长度: {finalLength}");
                
                // ⭐ 步骤1：检查是否还有未发送的 chunk（PropertyChanged 可能有延迟）
                var lastSentLength = _streamingMessageLastLength.ContainsKey(completedMessage) 
                    ? _streamingMessageLastLength[completedMessage] : 0;
                
                if (finalLength > lastSentLength)
                {
                    // 发送最后的 chunk
                    var finalChunk = completedMessage.Content.Substring(lastSentLength);
                    System.Diagnostics.Debug.WriteLine($"📤 [MainWindow] 发送最后的 chunk: {finalChunk.Length} 字符（从 {lastSentLength} 到 {finalLength}）");
                    
                    var escapedChunk = System.Text.Json.JsonSerializer.Serialize(finalChunk);
                    await ChatView.CoreWebView2.ExecuteScriptAsync(
                        $"window.chatApi.appendStreamChunk({escapedChunk})");
                    
                    _streamingMessageLastLength[completedMessage] = finalLength;
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine($"✓ [MainWindow] 所有 chunks 已发送完毕（{lastSentLength}/{finalLength}）");
                }
                
                // ⭐ 步骤2：调用 endStreaming() 结束流式输出
                System.Diagnostics.Debug.WriteLine($"🔄 [MainWindow] 调用 endStreaming()...");
                await ChatView.CoreWebView2.ExecuteScriptAsync("window.chatApi.endStreaming()");
                
                System.Diagnostics.Debug.WriteLine($"✅ [MainWindow] 流式输出完成处理已完成");
                
                // ⭐ 步骤3：更新目录导航
                UpdateTocItems();
                
                // 清理流式输出记录
                _streamingMessageLastLength.Remove(completedMessage);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ [MainWindow] OnStreamingCompleted 失败: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"⚠️ 堆栈跟踪: {ex.StackTrace}");
            }
        }

        /// <summary>
        /// 流式输出暂停事件处理 - 添加暂停标记或移除空消息
        /// </summary>
        private async void OnStreamingPaused(object sender, Message pausedMessage)
        {
            if (!_isWebViewInitialized || pausedMessage == null) return;

            try
            {
                var finalLength = pausedMessage.Content?.Length ?? 0;
                System.Diagnostics.Debug.WriteLine($"🔔 [MainWindow] 收到 StreamingPaused 事件，消息长度: {finalLength}");
                
                // ⭐ 步骤1：检查是否还有未发送的 chunk
                var lastSentLength = _streamingMessageLastLength.ContainsKey(pausedMessage) 
                    ? _streamingMessageLastLength[pausedMessage] : 0;
                
                if (finalLength > lastSentLength)
                {
                    // 发送最后的 chunk
                    var finalChunk = pausedMessage.Content.Substring(lastSentLength);
                    System.Diagnostics.Debug.WriteLine($"📤 [MainWindow] 发送最后的 chunk: {finalChunk.Length} 字符");
                    
                    var escapedChunk = System.Text.Json.JsonSerializer.Serialize(finalChunk);
                    await ChatView.CoreWebView2.ExecuteScriptAsync(
                        $"window.chatApi.appendStreamChunk({escapedChunk})");
                    
                    _streamingMessageLastLength[pausedMessage] = finalLength;
                }
                
                // ⭐ 步骤2：调用 endStreaming(true) 添加暂停标记（无论是否有内容都显示）
                System.Diagnostics.Debug.WriteLine($"🔄 [MainWindow] 调用 endStreaming(true) 添加暂停标记...");
                await ChatView.CoreWebView2.ExecuteScriptAsync("window.chatApi.endStreaming(true)");
                System.Diagnostics.Debug.WriteLine($"✅ [MainWindow] 流式输出暂停处理已完成（已添加暂停标记）");
                
                // 清理流式输出记录
                _streamingMessageLastLength.Remove(pausedMessage);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ [MainWindow] OnStreamingPaused 失败: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"⚠️ 堆栈跟踪: {ex.StackTrace}");
            }
        }

        /// <summary>
        /// 同步现有消息到 WebView2（页面加载后调用）
        /// </summary>
        private async Task SyncMessagesToWebView()
        {
            if (!_isWebViewInitialized || _viewModel == null) return;

            try
            {
                // ⭐ 先同步主题
                await SyncThemeToWebView();
                
                // ⭐⭐ 同步用户配置（头像和名称）
                await SyncUserConfigToWebView();
                
                // ⭐⭐ 同步AI配置（模型名称和头像）
                await SyncAiConfigToWebView();
                
                // ⭐ 同步快捷短语
                await SyncQuickPhrasesToWebView();
                
                // 清空聊天记录
                await ChatView.CoreWebView2.ExecuteScriptAsync("window.chatApi.clearChat()");

                // 添加所有现有消息（包含附件）
                foreach (var msg in _viewModel.Messages)
                {
                    var role = msg.Role.ToString().ToLower();
                    var content = System.Text.Json.JsonSerializer.Serialize(msg.Content ?? "");
                    
                    System.Diagnostics.Debug.WriteLine($"📝 同步历史消息: Role={role}, Content长度={msg.Content?.Length ?? 0}");
                    
                    // 序列化附件
                    string attachmentsJson = "null";
                    if (msg.Attachments != null && msg.Attachments.Count > 0)
                    {
                        System.Diagnostics.Debug.WriteLine($"📎 消息包含 {msg.Attachments.Count} 个附件");
                        
                        var attachmentData = msg.Attachments.Select(att => {
                            var dataUrl = GetImageDataUrl(att);
                            System.Diagnostics.Debug.WriteLine($"   - {att.FileName}: DataUrl长度={dataUrl?.Length ?? 0}");
                            return new
                            {
                                FileName = att.FileName,
                                FilePath = att.FilePath,
                                Type = (int)att.Type,
                                DataUrl = dataUrl
                            };
                        }).ToList();
                        attachmentsJson = System.Text.Json.JsonSerializer.Serialize(attachmentData);
                        System.Diagnostics.Debug.WriteLine($"📦 附件JSON长度: {attachmentsJson.Length}");
                        System.Diagnostics.Debug.WriteLine($"📦 附件JSON内容: {attachmentsJson}");
                    }
                    
                    // ⭐ 序列化引用信息
                    string quoteJson = "null";
                    if (msg.Quote != null)
                    {
                        quoteJson = System.Text.Json.JsonSerializer.Serialize(new
                        {
                            Text = msg.Quote.Text,
                            FullText = msg.Quote.FullText,
                            IsPartial = msg.Quote.IsPartial
                        });
                        System.Diagnostics.Debug.WriteLine($"📑 历史消息包含引用: {(msg.Quote.IsPartial ? "部分" : "完整")}");
                    }
                    
                    // ⭐⭐⭐ 传递消息ID，用于目录定位
                    var messageIdJson = System.Text.Json.JsonSerializer.Serialize(msg.Id);
                    // ⭐⭐ 传递消息记录的模型名称（保持历史消息的模型名称不变）
                    // 注意：如果 ModelName 为 null，应传递 null 而不是空字符串，以便 JavaScript 正确处理
                    var modelNameJson = string.IsNullOrEmpty(msg.ModelName) ? "null" : System.Text.Json.JsonSerializer.Serialize(msg.ModelName);
                    var script = $"window.chatApi.appendMessage('{role}', {content}, {attachmentsJson}, {quoteJson}, {messageIdJson}, {modelNameJson})";
                    System.Diagnostics.Debug.WriteLine($"🚀 执行脚本，总长度: {script.Length}, 模型: {msg.ModelName ?? "未记录"}");
                    
                    try
                    {
                        await ChatView.CoreWebView2.ExecuteScriptAsync(script);
                        System.Diagnostics.Debug.WriteLine($"✅ 历史消息同步成功 (ID: {msg.Id})");
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"❌ 同步历史消息失败: {ex.Message}");
                        // 历史消息失败不阻塞继续加载
                    }
                }

                System.Diagnostics.Debug.WriteLine($"✅ 已同步 {_viewModel.Messages.Count} 条消息到 WebView2");
                
                // ⭐ 切换对话后，刷新目录面板
                await ChatView.CoreWebView2.ExecuteScriptAsync("if(window.chatAPI && window.chatAPI.refreshToc) window.chatAPI.refreshToc();");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 同步消息到 WebView2 失败：{ex.Message}");
            }
        }

        /// <summary>
        /// ⭐ 同步用户配置到 WebView2（头像和名称）
        /// </summary>
        private async Task SyncUserConfigToWebView()
        {
            if (!_isWebViewInitialized || _viewModel == null || _viewModel.AppData == null) return;
            
            try
            {
                var profile = _viewModel.AppData.UserProfile;
                var userName = profile?.Name ?? "我";
                var avatarPath = profile?.AvatarPath ?? "";
                
                // 如果有头像，转换为 Base64
                string avatarBase64 = "";
                if (!string.IsNullOrEmpty(avatarPath) && System.IO.File.Exists(avatarPath))
                {
                    try
                    {
                        var bytes = System.IO.File.ReadAllBytes(avatarPath);
                        var ext = System.IO.Path.GetExtension(avatarPath).ToLower();
                        var mimeType = ext == ".png" ? "image/png" : 
                                       ext == ".gif" ? "image/gif" : "image/jpeg";
                        avatarBase64 = $"data:{mimeType};base64,{Convert.ToBase64String(bytes)}";
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"⚠️ 读取头像失败: {ex.Message}");
                    }
                }
                
                var configJson = System.Text.Json.JsonSerializer.Serialize(new
                {
                    name = userName,
                    avatar = "",  // 路径方式不适用于 WebView
                    avatarBase64 = avatarBase64
                });
                
                await ChatView.CoreWebView2.ExecuteScriptAsync($"window.chatApi.setUserConfig({configJson})");
                System.Diagnostics.Debug.WriteLine($"✅ 用户配置已同步到 WebView: {userName}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 同步用户配置失败: {ex.Message}");
            }
        }
        
        /// <summary>
        /// ⭐ 同步AI配置到 WebView2（模型名称和头像）
        /// </summary>
        private async Task SyncAiConfigToWebView()
        {
            if (!_isWebViewInitialized || _viewModel == null) return;
            
            try
            {
                // 获取当前选中的模型名称
                var modelName = _viewModel.CurrentApiConfig?.Name ?? "AI助手";
                
                // AI头像使用应用 logo（转换为 Base64）
                string aiAvatarBase64 = "";
                try
                {
                    var logoPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app_logo_small.png");
                    if (System.IO.File.Exists(logoPath))
                    {
                        var bytes = System.IO.File.ReadAllBytes(logoPath);
                        aiAvatarBase64 = $"data:image/png;base64,{Convert.ToBase64String(bytes)}";
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ 读取AI头像失败: {ex.Message}");
                }
                
                var configJson = System.Text.Json.JsonSerializer.Serialize(new
                {
                    name = modelName,
                    avatar = aiAvatarBase64
                });
                
                await ChatView.CoreWebView2.ExecuteScriptAsync($"window.chatApi.setAiConfig({configJson})");
                System.Diagnostics.Debug.WriteLine($"✅ AI配置已同步到 WebView: {modelName}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 同步AI配置失败: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 同步快捷短语到 WebView2
        /// </summary>
        private async Task SyncQuickPhrasesToWebView()
        {
            if (!_isWebViewInitialized || _viewModel == null || _viewModel.AppData == null) return;

            try
            {
                // 同步快捷短语列表
                var quickPhrases = _viewModel.AppData.QuickPhrases ?? new System.Collections.Generic.List<Models.QuickPhrase>();
                var phrasesJson = System.Text.Json.JsonSerializer.Serialize(quickPhrases);
                await ChatView.CoreWebView2.ExecuteScriptAsync(
                    $"window.chatApi.setQuickPhrases({phrasesJson})");
                
                System.Diagnostics.Debug.WriteLine($"✅ 已同步 {quickPhrases.Count} 个快捷短语到 WebView2");
                
                // 同步分类列表
                var categories = _viewModel.AppData.QuickPhraseCategories ?? new System.Collections.Generic.List<string> { "默认" };
                var categoriesJson = System.Text.Json.JsonSerializer.Serialize(categories);
                await ChatView.CoreWebView2.ExecuteScriptAsync(
                    $"window.chatApi.setQuickPhraseCategories({categoriesJson})");
                
                System.Diagnostics.Debug.WriteLine($"✅ 已同步 {categories.Count} 个分类到 WebView2");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 同步快捷短语到 WebView2 失败：{ex.Message}");
            }
        }
        
        /// <summary>
        /// 刷新快捷短语数据到聊天界面（供设置窗口调用）
        /// </summary>
        public async void RefreshQuickPhrasesInChat()
        {
            await SyncQuickPhrasesToWebView();
        }
        
        /// <summary>
        /// ⭐ 刷新用户配置到聊天界面（供设置窗口调用）
        /// </summary>
        public async void RefreshUserConfigInChat()
        {
            await SyncUserConfigToWebView();
        }

        /// <summary>
        /// 清空 WebView2 输入框
        /// </summary>
        public async Task ClearWebViewInput()
        {
            if (_isWebViewInitialized && ChatView?.CoreWebView2 != null)
            {
                try
                {
                    await ChatView.CoreWebView2.ExecuteScriptAsync("window.chatApi.clearInput()");
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ 清空 WebView2 输入框失败：{ex.Message}");
                }
            }
        }

        /// <summary>
        /// 设置 WebView2 输入框文本
        /// </summary>
        public async Task SetWebViewInputText(string text)
        {
            if (_isWebViewInitialized && ChatView?.CoreWebView2 != null)
            {
                try
                {
                    var escapedText = System.Text.Json.JsonSerializer.Serialize(text);
                    await ChatView.CoreWebView2.ExecuteScriptAsync($"window.chatApi.setInputText({escapedText})");
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ 设置 WebView2 输入框文本失败：{ex.Message}");
                }
            }
        }

        /// <summary>
        /// 获取图片的 URL（优先使用 HTTP URL，降级到 base64 DataUrl）
        /// </summary>
        private string GetImageDataUrl(Models.MessageAttachment attachment)
        {
            try
            {
                if (attachment == null)
                {
                    System.Diagnostics.Debug.WriteLine("⚠️ GetImageDataUrl: attachment 为 null");
                    return null;
                }
                
                System.Diagnostics.Debug.WriteLine($"📷 处理图片附件: Type={attachment.Type}, FileName={attachment.FileName}, FilePath={attachment.FilePath}");
                
                if (attachment.Type == Models.ContentType.Image)
                {
                    if (!System.IO.File.Exists(attachment.FilePath))
                    {
                        System.Diagnostics.Debug.WriteLine($"❌ 图片文件不存在: {attachment.FilePath}");
                        return null;
                    }
                    
                    // ⭐ 优先使用本地 HTTP 服务器
                    if (_imageServer != null)
                    {
                        var httpUrl = _imageServer.GetImageUrl(attachment.FilePath);
                        if (!string.IsNullOrEmpty(httpUrl))
                        {
                            System.Diagnostics.Debug.WriteLine($"✅ 使用 HTTP URL: {httpUrl}");
                            return httpUrl;
                        }
                    }
                    
                    // 降级方案：使用 base64 DataUrl（适用于小图片）
                    System.Diagnostics.Debug.WriteLine($"⚠️ 本地服务器不可用，使用 base64 DataUrl");
                    
                    var fileInfo = new System.IO.FileInfo(attachment.FilePath);
                    var fileSizeKB = fileInfo.Length / 1024;
                    
                    // 如果文件过大（> 1MB），警告用户
                    if (fileSizeKB > 1024)
                    {
                        System.Diagnostics.Debug.WriteLine($"⚠️ 图片过大 ({fileSizeKB} KB)，可能无法正常显示");
                    }
                    
                    var bytes = System.IO.File.ReadAllBytes(attachment.FilePath);
                    var base64 = Convert.ToBase64String(bytes);
                    var ext = System.IO.Path.GetExtension(attachment.FilePath)?.ToLower();
                    var mimeType = ext == ".png" ? "image/png" : 
                                   ext == ".gif" ? "image/gif" : 
                                   ext == ".webp" ? "image/webp" : "image/jpeg";
                    
                    var dataUrl = $"data:{mimeType};base64,{base64}";
                    System.Diagnostics.Debug.WriteLine($"✅ 生成 base64 DataUrl，文件大小: {bytes.Length} bytes, DataUrl长度: {dataUrl.Length}");
                    return dataUrl;
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ 附件类型不是图片: {attachment.Type}");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ GetImageDataUrl 失败: {ex.Message}");
            }
            return null;
        }

        /// <summary>
        /// 保存 Base64 图片到本地
        /// </summary>
        private string SaveBase64Image(string base64)
        {
            try
            {
                // ⚠️ 调试：检查base64字符串
                if (string.IsNullOrEmpty(base64))
                {
                    System.Diagnostics.Debug.WriteLine($"❌ 保存图片失败：base64字符串为空");
                    return null;
                }
                
                System.Diagnostics.Debug.WriteLine($"📸 正在保存图片，base64长度: {base64.Length}");
                
                var bytes = Convert.FromBase64String(base64);
                var attachmentFolder = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Attachments");
                
                if (!System.IO.Directory.Exists(attachmentFolder))
                {
                    System.IO.Directory.CreateDirectory(attachmentFolder);
                }
                
                // ⚠️ 检查图片大小，如果超过5MB则压缩
                const long MAX_SIZE = 5 * 1024 * 1024; // 5MB
                System.Diagnostics.Debug.WriteLine($"   原始大小: {bytes.Length / 1024.0:F2} KB ({bytes.Length / 1024.0 / 1024.0:F2} MB)");
                
                if (bytes.Length > MAX_SIZE)
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ 图片过大，正在压缩...");
                    bytes = CompressImage(bytes, MAX_SIZE);
                    System.Diagnostics.Debug.WriteLine($"   压缩后大小: {bytes.Length / 1024.0:F2} KB ({bytes.Length / 1024.0 / 1024.0:F2} MB)");
                }
                
                var fileName = $"{Guid.NewGuid()}.jpg"; // 使用jpg格式以获得更好的压缩
                var filePath = System.IO.Path.Combine(attachmentFolder, fileName);
                System.IO.File.WriteAllBytes(filePath, bytes);
                
                System.Diagnostics.Debug.WriteLine($"✅ 图片已保存: {filePath}, 最终大小: {bytes.Length} bytes");
                
                return filePath;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 保存图片失败：{ex.Message}");
                System.Diagnostics.Debug.WriteLine($"   堆栈跟踪: {ex.StackTrace}");
                return null;
            }
        }
        
        /// <summary>
        /// 压缩图片到指定大小以下
        /// </summary>
        private byte[] CompressImage(byte[] imageBytes, long maxSizeBytes)
        {
            try
            {
                using (var ms = new System.IO.MemoryStream(imageBytes))
                using (var image = DrawingImage.FromStream(ms))
                {
                    // 计算缩放比例
                    int maxDimension = 2048; // 最大边长
                    int width = image.Width;
                    int height = image.Height;
                    
                    if (width > maxDimension || height > maxDimension)
                    {
                        double scale = Math.Min((double)maxDimension / width, (double)maxDimension / height);
                        width = (int)(width * scale);
                        height = (int)(height * scale);
                        System.Diagnostics.Debug.WriteLine($"   缩放尺寸: {image.Width}x{image.Height} → {width}x{height}");
                    }
                    
                    // 尝试不同的质量级别
                    for (int quality = 85; quality >= 30; quality -= 10)
                    {
                        var compressed = CompressImageWithQuality(image, width, height, quality);
                        System.Diagnostics.Debug.WriteLine($"   尝试质量 {quality}%: {compressed.Length / 1024.0:F2} KB");
                        
                        if (compressed.Length <= maxSizeBytes || quality <= 30)
                        {
                            System.Diagnostics.Debug.WriteLine($"   ✅ 使用质量 {quality}%");
                            return compressed;
                        }
                    }
                    
                    // 如果还是太大，进一步缩小尺寸
                    width = width * 2 / 3;
                    height = height * 2 / 3;
                    System.Diagnostics.Debug.WriteLine($"   进一步缩小到: {width}x{height}");
                    return CompressImageWithQuality(image, width, height, 70);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 压缩图片失败: {ex.Message}");
                return imageBytes; // 返回原始数据
            }
        }
        
        /// <summary>
        /// 使用指定质量压缩图片
        /// </summary>
        private byte[] CompressImageWithQuality(DrawingImage originalImage, int width, int height, int quality)
        {
            using (var bitmap = new System.Drawing.Bitmap(width, height))
            {
                using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
                {
                    graphics.CompositingQuality = System.Drawing.Drawing2D.CompositingQuality.HighQuality;
                    graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                    graphics.DrawImage(originalImage, 0, 0, width, height);
                }
                
                var jpegEncoder = GetJpegEncoder();
                var encoderParams = new System.Drawing.Imaging.EncoderParameters(1);
                encoderParams.Param[0] = new System.Drawing.Imaging.EncoderParameter(
                    System.Drawing.Imaging.Encoder.Quality, (long)quality);
                
                using (var ms = new System.IO.MemoryStream())
                {
                    bitmap.Save(ms, jpegEncoder, encoderParams);
                    return ms.ToArray();
                }
            }
        }
        
        /// <summary>
        /// 获取JPEG编码器
        /// </summary>
        private System.Drawing.Imaging.ImageCodecInfo GetJpegEncoder()
        {
            var codecs = System.Drawing.Imaging.ImageCodecInfo.GetImageEncoders();
            foreach (var codec in codecs)
            {
                if (codec.FormatID == System.Drawing.Imaging.ImageFormat.Jpeg.Guid)
                {
                    return codec;
                }
            }
            return null;
        }

        /// <summary>
        /// 聚焦 WebView2 内部的输入框
        /// </summary>
        private async Task FocusWebViewInputAsync()
        {
            if (!_isWebViewInitialized)
            {
                System.Diagnostics.Debug.WriteLine("❌ WebView2 未初始化，无法聚焦输入框");
                return;
            }

            try
            {
                System.Diagnostics.Debug.WriteLine("🔍 开始聚焦流程...");
                
                // ⭐ 步骤1：确保在 UI 线程上执行
                await Dispatcher.InvokeAsync(async () =>
                {
                    // ⭐ 步骤2：先让 WebView2 控件本身获得焦点
                    var focusResult = ChatView.Focus();
                    System.Diagnostics.Debug.WriteLine($"  ├─ WebView2.Focus() 返回: {focusResult}");
                    
                    // 确保焦点真正设置
                    Keyboard.Focus(ChatView);
                    System.Diagnostics.Debug.WriteLine("  ├─ Keyboard.Focus(ChatView) 已调用");
                    
                    // ⭐ 步骤3：短暂等待焦点设置（优化延迟 30ms）
                    await Task.Delay(30);
                    
                    // ⭐ 步骤4：调用 JavaScript API 聚焦内部输入框
                    var script = @"
                        try {
                            window.chatApi.focusInput();
                            'success';
                        } catch (e) {
                            'error: ' + e.message;
                        }
                    ";
                    var result = await ChatView.CoreWebView2.ExecuteScriptAsync(script);
                    System.Diagnostics.Debug.WriteLine($"  ├─ JavaScript 执行: {result}");
                    System.Diagnostics.Debug.WriteLine("  └─ ✅ 聚焦完成！");
                    
                }, System.Windows.Threading.DispatcherPriority.Input);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 聚焦 WebView2 输入框失败：{ex.Message}");
                System.Diagnostics.Debug.WriteLine($"   堆栈: {ex.StackTrace}");
            }
        }

        #endregion
        
        /// <summary>
        /// 重新加载数据（用于 WelcomeScreen 关闭后刷新激活状态）
        /// </summary>
        public void ReloadData()
        {
            System.Diagnostics.Debug.WriteLine("═══════════════════════════════════════════════════════════");
            System.Diagnostics.Debug.WriteLine("🔄 MainWindow.ReloadData() 开始执行");
            System.Diagnostics.Debug.WriteLine("═══════════════════════════════════════════════════════════");
            
            if (_viewModel != null)
            {
                // 使用反射调用 ViewModel 的 LoadData 方法
                var loadDataMethod = _viewModel.GetType().GetMethod("LoadData",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                
                if (loadDataMethod != null)
                {
                    System.Diagnostics.Debug.WriteLine("✓ 找到 LoadData 方法，开始重新加载数据...");
                    loadDataMethod.Invoke(_viewModel, null);
                    System.Diagnostics.Debug.WriteLine("✅ 数据重新加载完成");
                    
                    // ⭐⭐⭐ 数据加载完成后，重新应用界面布局和主题
                    LoadUiLayout();
                    InitializeTheme();
                    System.Diagnostics.Debug.WriteLine("✅ 界面布局和主题已重新应用（重新加载数据）");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine("❌ 未找到 LoadData 方法");
                }
            }
            else
            {
                System.Diagnostics.Debug.WriteLine("❌ _viewModel 为 null");
            }
            
            System.Diagnostics.Debug.WriteLine("═══════════════════════════════════════════════════════════");
        }
        
        #region 专家模式
        
        /// <summary>
        /// 将专家图标转换为 WebView 可用的格式（支持 emoji 和本地图片路径转 Base64）
        /// </summary>
        private string ConvertExpertIconForWebView(string icon)
        {
            if (string.IsNullOrEmpty(icon))
                return "🧠";
            
            // 如果是本地文件路径，转换为 Base64 数据 URL
            if ((icon.Contains("\\") || icon.Contains("/")) && !icon.StartsWith("http") && !icon.StartsWith("data:"))
            {
                try
                {
                    if (System.IO.File.Exists(icon))
                    {
                        var bytes = System.IO.File.ReadAllBytes(icon);
                        var ext = System.IO.Path.GetExtension(icon)?.ToLower();
                        var mimeType = ext == ".png" ? "image/png" :
                                       ext == ".gif" ? "image/gif" :
                                       ext == ".webp" ? "image/webp" : "image/jpeg";
                        var base64Url = $"data:{mimeType};base64,{Convert.ToBase64String(bytes)}";
                        System.Diagnostics.Debug.WriteLine($"✅ 专家图标已转换为 Base64: {icon} -> {base64Url.Length} chars");
                        return base64Url;
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ 转换专家图标失败: {ex.Message}");
                }
                return "🧠"; // 转换失败时使用默认图标
            }
            
            // emoji 或 http URL 直接返回
            return icon;
        }
        
        /// <summary>
        /// 刷新专家配置到 WebView
        /// </summary>
        public async void RefreshExpertConfigs()
        {
            try
            {
                if (!_isWebViewInitialized || ChatView?.CoreWebView2 == null)
                {
                    System.Diagnostics.Debug.WriteLine("⚠️ WebView2 未初始化，无法刷新专家配置");
                    return;
                }
                
                var expertConfigs = App.CurrentData?.ExpertConfigs ?? new List<Models.ExpertConfig>();
                
                // 只传递启用的专家配置 - 包含完整配置以便 JavaScript 可以正确调用 API
                var enabledConfigs = expertConfigs
                    .Where(c => c.IsEnabled)
                    .Select(c => new
                    {
                        id = c.Id,
                        name = c.Name,
                        icon = ConvertExpertIconForWebView(c.Icon), // ⭐ 转换本地图片为 Base64
                        description = c.Description,
                        url = c.Url,
                        apiKey = c.ApiKey,
                        method = c.Method.ToString(),
                        enableStreaming = c.EnableStreaming,
                        stream = c.EnableStreaming, // JavaScript 兼容性
                        bodyTemplate = c.BodyTemplate,
                        isEnabled = c.IsEnabled,
                        isDefault = c.IsDefault,
                        // ⭐ 添加缺失的重要字段
                        headers = c.Headers?.Select(h => new { key = h.Key, value = h.Value }).ToList(),
                        authHeaderName = c.AuthHeaderName,
                        authPrefix = c.AuthPrefix,
                        bodyParams = c.BodyParams?.Select(p => new { 
                            key = p.Key, 
                            value = p.Value, 
                            valueType = p.ValueType,
                            required = p.Required
                        }).ToList(),
                        responseConfig = new {
                            contentPath = c.ResponseConfig?.ContentPath,
                            errorCodePath = c.ResponseConfig?.ErrorCodePath,
                            errorMessagePath = c.ResponseConfig?.ErrorMessagePath,
                            successCode = c.ResponseConfig?.SuccessCode,
                            referencesPath = c.ResponseConfig?.ReferencesPath
                        },
                        // ⭐ Metaso API 特定字段
                        topicId = c.TopicId
                    })
                    .ToList();
                
                var configsJson = System.Text.Json.JsonSerializer.Serialize(enabledConfigs);
                
                await Dispatcher.InvokeAsync(async () =>
                {
                    if (ChatView?.CoreWebView2 != null)
                    {
                        await ChatView.CoreWebView2.ExecuteScriptAsync(
                            $"window.updateExpertOptions({configsJson})");
                        System.Diagnostics.Debug.WriteLine($"✅ 已刷新 {enabledConfigs.Count} 个专家配置到 WebView");
                    }
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 刷新专家配置失败: {ex.Message}");
            }
        }
        
        /// <summary>
        /// WebView 初始化完成后同步专家配置
        /// </summary>
        private void SyncExpertConfigsToWebView()
        {
            RefreshExpertConfigs();
        }
        
        #endregion
        
        #region 智能体配置同步
        
        /// <summary>
        /// 刷新智能体配置到 WebView（供设置窗口调用）
        /// </summary>
        public async void RefreshApiConfigs()
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("🔄 刷新智能体配置到 WebView...");
                
                // 同时刷新 ViewModel 的配置列表
                if (_viewModel != null)
                {
                    _viewModel.RefreshApiConfigs();
                }
                
                // 同步模型列表到 WebView
                await SyncModelListToWebView();
                
                System.Diagnostics.Debug.WriteLine("✅ 智能体配置已刷新");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 刷新智能体配置失败: {ex.Message}");
            }
        }
        
        #endregion
    }
}
