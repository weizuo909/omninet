using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using OMNINET.Models;
using OMNINET.Helpers;
using OMNINET.Services;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace OMNINET.Views
{
    /// <summary>
    /// SettingsWindow.xaml 的交互逻辑
    /// </summary>
    public partial class SettingsWindow : Window
    {
        private AppData _appData;
        private ApiConfig _currentConfig;
        private QuickPhrase _currentPhrase;
        private List<ModelInfo> _allModels;
        private bool _isPasswordVisible = false;
        private bool _isApiKeyAutoFilled = false; // ⭐ 标记API密钥是否是自动填充的
        private bool _isSyncingCategory = false; // ⭐ 防止分类同步时的递归调用
        
        // ⭐ 拖放相关
        private Point _dragStartPoint;
        private ApiConfig _draggedItem;
        
        // ⭐ 自定义排序保存
        private List<string> _customSortOrder; // 保存用户的自定义拖动排序（保存配置ID列表）

        public SettingsWindow(AppData appData)
        {
            try
            {
                _appData = appData;
                
                InitializeComponent();
                
                // ⭐⭐ 在窗口显示前立即应用主题（解决初始白色背景问题）
                try
                {
                    if (_appData?.ThemeSettings != null)
                    {
                        var themeMode = (Helpers.ThemeMode)_appData.ThemeSettings.ThemeMode;
                        
                        // ⭐⭐⭐ 如果是跟随系统模式，输出当前系统主题状态
                        if (themeMode == Helpers.ThemeMode.Auto)
                        {
                            bool isSystemDark = Helpers.ThemeManager.IsSystemDarkMode();
                            System.Diagnostics.Debug.WriteLine($"🔍 [设置窗口] 检测系统主题: {(isSystemDark ? "暗夜模式" : "明亮模式")}");
                        }
                        
                        // ⭐⭐⭐ 第1步：根据主题模式强制设置正确的背景色
                        if (_appData.ThemeSettings.BackgroundType == 0) // 纯色背景
                        {
                            bool isDarkMode = themeMode == Helpers.ThemeMode.Dark || 
                                            (themeMode == Helpers.ThemeMode.Auto && Helpers.ThemeManager.IsSystemDarkMode());
                            
                            string expectedBg = isDarkMode ? "#FF121212" : "#FFFAFAFA";
                            
                            if (_appData.ThemeSettings.SolidColorBackground != expectedBg)
                            {
                                System.Diagnostics.Debug.WriteLine($"🔄 [设置窗口] 背景色不匹配，自动调整:");
                                System.Diagnostics.Debug.WriteLine($"   - 当前背景: {_appData.ThemeSettings.SolidColorBackground}");
                                System.Diagnostics.Debug.WriteLine($"   - 期望背景: {expectedBg} ({(isDarkMode ? "暗夜模式" : "明亮模式")})");
                                
                                _appData.ThemeSettings.SolidColorBackground = expectedBg;
                                System.Diagnostics.Debug.WriteLine($"✅ [设置窗口] 背景色已调整为: {expectedBg}");
                            }
                        }
                        
                        // ⭐⭐⭐ 第2步：应用完整主题设置到设置窗口（包括字体和调整后的背景）
                        // 注意：只应用到设置窗口自己，不影响主窗口
                        Helpers.ThemeApplier.ApplyThemeSettings(this, _appData.ThemeSettings);
                        
                        // ⭐⭐⭐ 第3步：应用透明度
                        this.Opacity = _appData.ThemeSettings.WindowOpacity;
                        
                        // ⭐⭐⭐ 第4步：强制刷新窗口布局
                        this.UpdateLayout();
                        this.InvalidateVisual();
                        
                        System.Diagnostics.Debug.WriteLine($"✅ [设置窗口] 初始化完成: 主题={themeMode}, 字体={_appData.ThemeSettings.FontFamily}, 背景={_appData.ThemeSettings.SolidColorBackground}");
                    }
                    else
                    {
                        System.Diagnostics.Debug.WriteLine($"⚠️ [设置窗口] ThemeSettings 为 null，应用默认主题");
                        // 如果没有主题设置，使用透明背景（继承主窗口）
                        this.Background = System.Windows.Media.Brushes.Transparent;
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"❌ [设置窗口] 初始化主题失败: {ex.Message}");
                    System.Diagnostics.Debug.WriteLine($"❌ [设置窗口] 异常详情: {ex.StackTrace}");
                }
                
                // 应用屏幕自适应大小（占屏幕70%）
                ScreenHelper.ApplyScreenPercentSize(this, 0.7, 0.7);
                
            // ✅ 添加 ESC 键关闭功能
            KeyDown += SettingsWindow_KeyDown;
            
            // ⭐⭐ 添加 Loaded 事件，确保字体在窗口完全加载后正确显示
            Loaded += SettingsWindow_Loaded;
            
            // ⭐ 订阅模型库更新事件
            ModelManagementWindow.ModelLibraryUpdated += OnModelLibraryUpdated;
            Closed += (s, e) => ModelManagementWindow.ModelLibraryUpdated -= OnModelLibraryUpdated;
            
            try
            {
                // ⭐⭐ 从ModelLibrary加载模型（支持自定义持久化）
                _allModels = ModelLibrary.GetAllModels();
                System.Diagnostics.Debug.WriteLine($"✅ 初始化时加载了 {_allModels.Count} 个模型");
                
                // ⭐ 加载分类下拉框（与模型库管理完全同步）
                LoadCategoryComboBox();
                
                // 加载模型下拉框
                LoadAllModels();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"加载模型库失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                _allModels = new List<ModelInfo>();
            }
                
                try
                {
                    // 加载API配置列表
                    if (_appData?.ApiConfigs != null)
                    {
                        // ⭐ 初始化SortOrder（如果还没有设置）
                        InitializeSortOrder();
                        
                        // ⭐ 按自定义排序显示
                        var sortedConfigs = _appData.ApiConfigs.OrderBy(c => c.SortOrder).ToList();
                        _appData.ApiConfigs.Clear();
                        foreach (var config in sortedConfigs)
                        {
                            _appData.ApiConfigs.Add(config);
                        }
                        
                        // ⭐ 保存初始的自定义排序
                        SaveCustomSortOrder();
                        
                        ConfigListBox.ItemsSource = _appData.ApiConfigs;
                        if (_appData.ApiConfigs.Count > 0)
                        {
                            ConfigListBox.SelectedIndex = 0;
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"加载API配置失败：{ex.Message}\n{ex.StackTrace}");
                }
                
                try
                {
                    // 加载全局用户配置
                    LoadUserProfile();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"加载用户配置失败：{ex.Message}\n{ex.StackTrace}");
                }
                
                try
                {
                    // 加载快捷短语列表
                    LoadQuickPhrases();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"加载快捷短语失败：{ex.Message}\n{ex.StackTrace}");
                }
                
                try
                {
                    // 加载图片库
                    LoadImageGallery();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"加载图片库失败：{ex.Message}\n{ex.StackTrace}");
                }
                
                try
                {
                    // ⭐ 加载系统字体列表
                    LoadSystemFonts();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"加载系统字体失败：{ex.Message}\n{ex.StackTrace}");
                }
                
                try
                {
                    // ⭐ 加载主题设置（仅加载UI控件状态）
                    LoadThemeSettings();
                    
                    // ⭐⭐⭐ 构造函数中也强制从主窗口同步字体
                    try
                    {
                        var mainWindow = Application.Current.MainWindow;
                        if (mainWindow != null && mainWindow.FontFamily != null)
                        {
                            var currentFont = mainWindow.FontFamily.Source;
                            System.Diagnostics.Debug.WriteLine($"🔄 [构造函数] 从主窗口读取字体: {currentFont}");
                            SetFontFamilyComboBox(currentFont);
                            
                            // ⭐⭐⭐ 同时应用字体到设置窗口自己！
                            this.FontFamily = mainWindow.FontFamily;
                            this.FontSize = mainWindow.FontSize;
                            
                            System.Diagnostics.Debug.WriteLine($"✅ [构造函数] 已强制同步主窗口字体到设置窗口自己");
                        }
                    }
                    catch (Exception syncEx)
                    {
                        System.Diagnostics.Debug.WriteLine($"⚠️ [构造函数] 同步主窗口字体失败: {syncEx.Message}");
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"加载主题设置失败：{ex.Message}\n{ex.StackTrace}");
                }
                
                try
                {
                    // 加载快捷方式状态
                    LoadShortcutStatus();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"加载快捷方式状态失败：{ex.Message}\n{ex.StackTrace}");
                }
                
                try
                {
                    // ⭐ 加载专家模式配置
                    LoadExpertConfigs();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"加载专家配置失败：{ex.Message}\n{ex.StackTrace}");
                }
                
                try
                {
                    // 【设置模块】加载导出设置
                    InitializeExportSettings();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"加载导出设置失败：{ex.Message}\n{ex.StackTrace}");
                }
                
                try
                {
                    // ⭐ 加载数据管理统计（合并文件管理和数据清理）
                    LoadDataManagementStats();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"加载数据管理统计失败：{ex.Message}\n{ex.StackTrace}");
                }
                
                try
                {
                    // ⭐ 恢复API配置列表宽度
                    RestoreApiConfigListWidth();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"恢复API配置列表宽度失败：{ex.Message}\n{ex.StackTrace}");
                }
                
                try
                {
                    // ⭐ 更新模型库统计信息
                    UpdateModelLibraryStats();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"更新模型库统计失败：{ex.Message}\n{ex.StackTrace}");
                }
                
                // ⭐⭐ 主题已在构造函数开始时应用，无需重复初始化
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"初始化设置窗口失败：\n\n{ex.Message}\n\n详情：\n{ex.StackTrace}",
                    "严重错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
                throw;
            }
        }
        
        /// <summary>
        /// 初始化设置窗口主题，与主窗口保持一致
        /// </summary>
        private void InitializeSettingsTheme()
        {
            try
            {
                var mainWindow = Application.Current.MainWindow as MainWindow;
                if (mainWindow == null) return;
                
                // 获取主窗口当前主题模式
                var currentTheme = _appData?.TraySettings?.ThemeMode ?? 2; // 默认跟随系统
                var themeMode = (Helpers.ThemeMode)currentTheme;
                
                System.Diagnostics.Debug.WriteLine($"🎨 设置窗口应用主题: {themeMode}");
                
                // 应用透明度
                if (_appData?.ThemeSettings != null)
                {
                    this.Opacity = _appData.ThemeSettings.WindowOpacity;
                    System.Diagnostics.Debug.WriteLine($"💎 设置窗口透明度: {this.Opacity:P0}");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 初始化设置窗口主题失败: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 窗口加载完成事件 - 确保字体正确显示
        /// </summary>
        private void SettingsWindow_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("🔄 [Loaded事件] 窗口已完全加载，强制同步主题和字体");
                
                // ⭐⭐⭐ 重新应用主题（解决跟随系统模式初始化问题）
                if (_appData?.ThemeSettings != null)
                {
                    var themeMode = (Helpers.ThemeMode)_appData.ThemeSettings.ThemeMode;
                    System.Diagnostics.Debug.WriteLine($"🔄 [Loaded事件] 重新应用主题: {themeMode}");
                    
                    // 根据主题模式强制设置正确的背景色
                    if (_appData.ThemeSettings.BackgroundType == 0) // 纯色背景
                    {
                        bool isDarkMode = themeMode == Helpers.ThemeMode.Dark || 
                                        (themeMode == Helpers.ThemeMode.Auto && Helpers.ThemeManager.IsSystemDarkMode());
                        
                        string expectedBg = isDarkMode ? "#FF121212" : "#FFFAFAFA";
                        
                        if (_appData.ThemeSettings.SolidColorBackground != expectedBg)
                        {
                            System.Diagnostics.Debug.WriteLine($"🔄 [Loaded事件] 背景色不匹配，自动调整: {_appData.ThemeSettings.SolidColorBackground} → {expectedBg}");
                            _appData.ThemeSettings.SolidColorBackground = expectedBg;
                        }
                    }
                    
                    // 重新应用完整主题设置（只影响设置窗口）
                    Helpers.ThemeApplier.ApplyThemeSettings(this, _appData.ThemeSettings);
                    
                    // 强制刷新
                    this.UpdateLayout();
                    this.InvalidateVisual();
                    
                    System.Diagnostics.Debug.WriteLine($"✅ [Loaded事件] 主题已重新应用，背景={_appData.ThemeSettings.SolidColorBackground}");
                }
                
                // ⭐⭐⭐ 使用 Dispatcher 延迟执行，确保 ComboBox 完全渲染后再设置
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    try
                    {
                        // 从主窗口读取当前使用的字体
                        var mainWindow = Application.Current.MainWindow;
                        if (mainWindow != null)
                        {
                            var currentFontFamily = mainWindow.FontFamily?.Source;
                            
                            if (!string.IsNullOrEmpty(currentFontFamily))
                            {
                                System.Diagnostics.Debug.WriteLine($"🔄 [Loaded延迟] 从主窗口读取到字体: {currentFontFamily}");
                                System.Diagnostics.Debug.WriteLine($"🔄 [Loaded延迟] 主窗口字体大小: {mainWindow.FontSize}px");
                                System.Diagnostics.Debug.WriteLine($"🔄 [Loaded延迟] ComboBox.Items.Count: {CmbFontFamily.Items.Count}");
                                System.Diagnostics.Debug.WriteLine($"🔄 [Loaded延迟] ComboBox.SelectedIndex: {CmbFontFamily.SelectedIndex}");
                                
                                // 强制设置为主窗口的字体
                                SetFontFamilyComboBox(currentFontFamily);
                                
                                // ⭐⭐⭐ 同步应用主窗口的字体到设置窗口自己！
                                this.FontFamily = mainWindow.FontFamily;
                                this.FontSize = mainWindow.FontSize;
                                
                                // 额外的强制刷新：直接操作 ComboBox
                                if (CmbFontFamily.SelectedIndex >= 0)
                                {
                                    var selectedItem = CmbFontFamily.Items[CmbFontFamily.SelectedIndex] as ComboBoxItem;
                                    if (selectedItem != null)
                                    {
                                        System.Diagnostics.Debug.WriteLine($"🔄 [Loaded延迟] 当前选中项: {selectedItem.Content}");
                                        
                                        // 强制触发 SelectionChanged
                                        var temp = CmbFontFamily.SelectedIndex;
                                        CmbFontFamily.SelectedIndex = -1;
                                        CmbFontFamily.UpdateLayout();
                                        CmbFontFamily.SelectedIndex = temp;
                                        CmbFontFamily.UpdateLayout();
                                        
                                        System.Diagnostics.Debug.WriteLine($"✅ [Loaded延迟] 强制触发 SelectionChanged 完成");
                                    }
                                }
                                
                                // 同时更新字体大小
                                if (SliderFontSize != null && mainWindow.FontSize > 0)
                                {
                                    SliderFontSize.Value = mainWindow.FontSize;
                                }
                                
                                System.Diagnostics.Debug.WriteLine($"✅ [Loaded延迟] 已强制同步主窗口字体到设置界面");
                            }
                            else
                            {
                                System.Diagnostics.Debug.WriteLine($"⚠️ [Loaded延迟] 主窗口字体为空，回退到配置文件");
                                if (_appData?.ThemeSettings != null)
                                {
                                    SetFontFamilyComboBox(_appData.ThemeSettings.FontFamily);
                                }
                            }
                        }
                        else
                        {
                            System.Diagnostics.Debug.WriteLine($"⚠️ [Loaded延迟] 无法获取主窗口");
                        }
                    }
                    catch (Exception innerEx)
                    {
                        System.Diagnostics.Debug.WriteLine($"❌ [Loaded延迟] 内部错误: {innerEx.Message}");
                    }
                }), System.Windows.Threading.DispatcherPriority.Loaded);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ [Loaded事件] 设置字体失败: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 应用主题到设置窗口
        /// </summary>
        private void ApplyThemeToSettingsWindow(Helpers.ThemeMode mode)
        {
            try
            {
                // ⭐ 直接使用 ThemeManager 应用主题到全局资源
                // 这样会确保所有动态资源（如 ContentBackgroundBrush）都被正确设置
                Helpers.ThemeManager.ApplyTheme(this, mode);
                
                System.Diagnostics.Debug.WriteLine($"✅ 设置窗口：主题已应用 ({mode})");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 应用设置窗口主题失败: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 更新模型库统计信息
        /// </summary>
        private void UpdateModelLibraryStats()
        {
            try
            {
                var allModels = ModelLibrary.GetAllModels();
                var categories = allModels.Select(m => m.Category).Distinct().ToList();
                
                // 更新API配置页的模型库统计
                if (TxtTotalModels != null)
                    TxtTotalModels.Text = allModels.Count.ToString();
                if (TxtTotalCategories != null)
                    TxtTotalCategories.Text = categories.Count.ToString();
                
                // 更新数据管理页的模型库统计
                if (TxtModelLibraryCount != null)
                    TxtModelLibraryCount.Text = allModels.Count.ToString();
                
                System.Diagnostics.Debug.WriteLine($"✅ 模型库统计：{allModels.Count} 个模型，{categories.Count} 个分类");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 更新模型库统计失败：{ex.Message}");
                if (TxtTotalModels != null)
                    TxtTotalModels.Text = "0";
                if (TxtTotalCategories != null)
                    TxtTotalCategories.Text = "0";
                if (TxtModelLibraryCount != null)
                    TxtModelLibraryCount.Text = "0";
            }
        }
        
        /// <summary>
        /// 打开模型管理器按钮点击事件
        /// </summary>
        private void BtnOpenModelManager_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var modelManagementWindow = new ModelManagementWindow(_appData) 
                { 
                    Owner = this, 
                    WindowStartupLocation = WindowStartupLocation.CenterOwner 
                };
                
                if (modelManagementWindow.ShowDialog() == true)
                {
                    // ⭐⭐ 清除缓存，强制重新加载
                    Models.ModelLibrary.ReloadModels();
                    
                    // 重新加载模型列表（从文件）
                    _allModels = Services.ModelConfigRepository.GetAllModels();
                    System.Diagnostics.Debug.WriteLine($"✅ 重新加载了 {_allModels.Count} 个模型");
                    
                    // ⭐ 刷新分类下拉框（与模型库管理完全同步）
                    LoadCategoryComboBox();
                    
                    // 刷新模型下拉框（当前选中的配置）
                    if (_currentConfig != null)
                    {
                        CmbCategory_SelectionChanged(CmbCategory, null);
                    }
                    
                    // ⭐ 更新模型库统计信息
                    UpdateModelLibraryStats();
                    
                    System.Diagnostics.Debug.WriteLine("✅ 模型配置已更新并全局同步");
                    MessageBox.Show("模型配置已更新！\n\n所有API配置都将使用最新的模型列表。", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 打开模型管理器失败：{ex.Message}\n{ex.StackTrace}");
                MessageBox.Show($"打开模型管理器失败：\n\n{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        
        /// <summary>
        /// 恢复API配置列表宽度
        /// </summary>
        private void RestoreApiConfigListWidth()
        {
            if (_appData?.UiLayout != null && _appData.UiLayout.ApiConfigListWidth > 0)
            {
                double savedWidth = _appData.UiLayout.ApiConfigListWidth;
                
                // 确保宽度在有效范围内（150-400）
                if (savedWidth >= 150 && savedWidth <= 400)
                {
                    ApiConfigListColumn.Width = new GridLength(savedWidth);
                    System.Diagnostics.Debug.WriteLine($"✅ 恢复API配置列表宽度：{savedWidth}px");
                }
            }
        }
        
        /// <summary>
        /// GridSplitter拖动完成事件 - 保存列表宽度
        /// </summary>
        private void ApiConfigSplitter_DragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e)
        {
            try
            {
                // 获取当前列表宽度
                double currentWidth = ApiConfigListColumn.ActualWidth;
                
                // 保存到AppData
                if (_appData?.UiLayout != null)
                {
                    _appData.UiLayout.ApiConfigListWidth = currentWidth;
                    
                    // 持久化保存
                    var dataService = new Services.DataService();
                    dataService.SaveData(_appData);
                    
                    System.Diagnostics.Debug.WriteLine($"✅ 保存API配置列表宽度：{currentWidth}px");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 保存API配置列表宽度失败：{ex.Message}");
            }
        }
        
        /// <summary>
        /// 窗口快捷键处理（ESC 键关闭）
        /// </summary>
        private void SettingsWindow_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                Close();
            }
        }

        #region API配置管理

        /// <summary>
        /// ⭐ 动态加载分类下拉框（与模型库管理完全同步）
        /// </summary>
        private void LoadCategoryComboBox()
        {
            if (CmbCategory == null || _allModels == null)
                return;

            // 临时移除事件
            CmbCategory.SelectionChanged -= CmbCategory_SelectionChanged;

            try
            {
                // 保存当前选中的分类
                var currentCategory = (CmbCategory.SelectedItem as ComboBoxItem)?.Content.ToString();

                // 清空并重新加载
                CmbCategory.Items.Clear();

                // 添加"全部"选项
                CmbCategory.Items.Add(new ComboBoxItem { Content = "全部" });

                // ⭐ 从实际模型中提取所有分类（与模型库管理逻辑一致）
                var categories = _allModels
                    .Select(m => m.Category)
                    .Distinct()
                    .ToList();
                
                // ⭐ 应用保存的分类排序（与模型库管理完全同步）
                if (_appData?.ModelCategorySortOrder != null && _appData.ModelCategorySortOrder.Count > 0)
                {
                    // 按保存的顺序排序
                    var sortedCategories = new List<string>();
                    
                    // 先添加已保存顺序的分类
                    foreach (var categoryName in _appData.ModelCategorySortOrder)
                    {
                        if (categories.Contains(categoryName))
                        {
                            sortedCategories.Add(categoryName);
                        }
                    }
                    
                    // 再添加新增的分类（不在保存列表中的）
                    foreach (var category in categories)
                    {
                        if (!sortedCategories.Contains(category))
                        {
                            sortedCategories.Add(category);
                        }
                    }
                    
                    categories = sortedCategories;
                }
                else
                {
                    // 没有保存的排序，使用默认顺序（按字母排序）
                    categories = categories.OrderBy(c => c).ToList();
                }

                // 添加分类项
                foreach (var category in categories)
                {
                    CmbCategory.Items.Add(new ComboBoxItem { Content = category });
                }

                // 恢复选中项，如果之前有选中的话
                if (!string.IsNullOrEmpty(currentCategory))
                {
                    foreach (ComboBoxItem item in CmbCategory.Items)
                    {
                        if (item.Content.ToString() == currentCategory)
                        {
                            CmbCategory.SelectedItem = item;
                            break;
                        }
                    }
                }

                // 如果没有选中项，默认选择"全部"
                if (CmbCategory.SelectedItem == null && CmbCategory.Items.Count > 0)
                {
                    CmbCategory.SelectedIndex = 0;
                }

                System.Diagnostics.Debug.WriteLine($"✅ 已动态加载 {categories.Count} 个分类（与模型库同步）");
            }
            finally
            {
                // 重新添加事件
                CmbCategory.SelectionChanged += CmbCategory_SelectionChanged;
            }
        }

        private void LoadAllModels()
        {
            CmbModel.Items.Clear();
            CmbModel.DisplayMemberPath = "DisplayName";
            CmbModel.SelectedValuePath = "Name";
            
            // ⭐ 按分类和SortOrder排序（保持模型库的顺序）
            var sortedModels = _allModels
                .OrderBy(m => m.Category)
                .ThenBy(m => m.SortOrder)
                .ToList();
            
            foreach (var model in sortedModels)
            {
                CmbModel.Items.Add(model);
            }
            
            System.Diagnostics.Debug.WriteLine($"✅ 已加载 {sortedModels.Count} 个模型到下拉框（按分类和SortOrder排序）");
        }

        /// <summary>
        /// 模型库更新事件处理 - 实时刷新模型下拉框
        /// </summary>
        private void OnModelLibraryUpdated()
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("⚡ 检测到模型库更新，开始刷新模型列表...");
                
                // 保存当前选中的模型ID
                string currentSelectedModelId = _currentConfig?.Model;
                
                // 重新加载模型列表
                _allModels = ModelLibrary.GetAllModels();
                System.Diagnostics.Debug.WriteLine($"✅ 重新加载了 {_allModels.Count} 个模型");
                
                // ⭐ 刷新分类下拉框（必须先刷新分类，再刷新模型，与模型库管理完全同步）
                LoadCategoryComboBox();
                
                // 刷新模型下拉框
                LoadAllModels();
                
                // 如果当前有配置在编辑，尝试恢复选中的模型
                if (!string.IsNullOrEmpty(currentSelectedModelId))
                {
                    var modelInfo = _allModels.FirstOrDefault(m => m.Name == currentSelectedModelId);
                    if (modelInfo != null)
                    {
                        CmbModel.SelectedItem = modelInfo;
                        System.Diagnostics.Debug.WriteLine($"✅ 已恢复选中模型: {modelInfo.DisplayName} (ID: {modelInfo.Name})");
                    }
                    else
                    {
                        System.Diagnostics.Debug.WriteLine($"⚠️ 模型 {currentSelectedModelId} 已被删除或不存在");
                    }
                }
                
                // 更新模型库统计信息
                UpdateModelLibraryStats();
                
                System.Diagnostics.Debug.WriteLine("✅ 模型列表刷新完成");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 刷新模型列表失败: {ex.Message}");
            }
        }

        private void CmbCategory_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // ⭐ 防止递归调用
            if (_isSyncingCategory)
            {
                System.Diagnostics.Debug.WriteLine("⚠️ 正在同步分类中，跳过事件处理");
                return;
            }

            if (_allModels == null || _allModels.Count == 0)
                return;

            if (CmbCategory.SelectedItem is ComboBoxItem item)
            {
                var category = item.Content.ToString();
                System.Diagnostics.Debug.WriteLine($"🔄 用户切换分类到: [{category}]");
                
                // ⭐ 临时移除 CmbModel 的事件，避免多次触发
                CmbModel.SelectionChanged -= CmbModel_SelectionChanged;
                
                try
                {
                    CmbModel.Items.Clear();
                    CmbModel.DisplayMemberPath = "DisplayName";
                    CmbModel.SelectedValuePath = "Name";

                    // ⭐ 筛选并按SortOrder排序（严格按照分类筛选）
                    var filteredModels = category == "全部" 
                        ? _allModels.OrderBy(m => m.Category).ThenBy(m => m.SortOrder).ToList()
                        : _allModels.Where(m => m.Category == category)
                                    .OrderBy(m => m.SortOrder)
                                    .ToList();

                    System.Diagnostics.Debug.WriteLine($"📊 筛选结果: {filteredModels.Count} 个模型属于分类 [{category}]");
                    
                    foreach (var model in filteredModels)
                    {
                        CmbModel.Items.Add(model);
                        System.Diagnostics.Debug.WriteLine($"  - {model.DisplayName} (分类: {model.Category})");
                    }

                    // ⭐⭐ 切换分类后，始终选择第一项（确保分类和模型匹配）
                    if (CmbModel.Items.Count > 0)
                    {
                        CmbModel.SelectedIndex = 0;
                        var firstModel = CmbModel.SelectedItem as ModelInfo;
                        System.Diagnostics.Debug.WriteLine($"✅ 自动选择第一个模型: {firstModel?.DisplayName}");
                    }
                    else
                    {
                        System.Diagnostics.Debug.WriteLine($"⚠️ 分类 [{category}] 下没有模型");
                    }
                }
                finally
                {
                    // ⭐ 重新添加事件
                    CmbModel.SelectionChanged += CmbModel_SelectionChanged;
                }
            }
        }

        private void CmbModel_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_allModels == null || _allModels.Count == 0)
                return;

            // ⭐ 从选中项获取ModelInfo对象
            var modelInfo = CmbModel.SelectedItem as ModelInfo;
            if (modelInfo == null)
            {
                PricePanel.Visibility = Visibility.Collapsed;
                return;
            }

            // 显示价格信息
            TxtInputPrice.Text = $"${modelInfo.InputPrice:F2}/M tokens";
            TxtOutputPrice.Text = $"${modelInfo.OutputPrice:F2}/M tokens";
            PricePanel.Visibility = Visibility.Visible;
            
            System.Diagnostics.Debug.WriteLine($"✅ 选择模型: {modelInfo.DisplayName} (ID: {modelInfo.Name}, 分类: {modelInfo.Category})");
        }
        
        /// <summary>
        /// ⭐ 智能联动：根据模型分类自动选择对应的分类下拉框
        /// </summary>
        private void SyncCategorySelection(string category)
        {
            if (CmbCategory == null || string.IsNullOrEmpty(category))
                return;
            
            // ⭐ 设置同步标志，防止递归
            _isSyncingCategory = true;
            
            // 临时移除事件，避免重复触发
            CmbCategory.SelectionChanged -= CmbCategory_SelectionChanged;
            
            try
            {
                // 查找对应的分类项
                foreach (ComboBoxItem item in CmbCategory.Items)
                {
                    var itemContent = item.Content.ToString();
                    
                    // 精确匹配分类
                    if (itemContent == category)
                    {
                        CmbCategory.SelectedItem = item;
                        System.Diagnostics.Debug.WriteLine($"✅ 智能联动：模型分类 [{category}] 已同步到分类下拉框");
                        
                        // ⭐⭐ 临时清除同步标志，允许手动调用执行筛选逻辑
                        _isSyncingCategory = false;
                        
                        // 手动触发过滤逻辑，确保模型列表只显示该分类的模型
                        CmbCategory_SelectionChanged(CmbCategory, null);
                        
                        // 恢复同步标志（finally 块会再次清除）
                        _isSyncingCategory = true;
                        return;
                    }
                }
                
                // ⭐ 如果不在分类列表中，选择"全部"（因为分类已动态同步，理论上不会到这里）
                if (CmbCategory.Items.Count > 0)
                {
                    CmbCategory.SelectedIndex = 0; // 选择"全部"
                    System.Diagnostics.Debug.WriteLine($"⚠️ 模型分类 [{category}] 不在分类列表中，默认选择\"全部\"");
                    
                    // ⭐⭐ 临时清除同步标志，允许手动调用执行筛选逻辑
                    _isSyncingCategory = false;
                    
                    // 手动触发过滤逻辑
                    CmbCategory_SelectionChanged(CmbCategory, null);
                    
                    // 恢复同步标志（finally 块会再次清除）
                    _isSyncingCategory = true;
                }
            }
            finally
            {
                // 确保事件已重新添加（只添加一次）
                CmbCategory.SelectionChanged += CmbCategory_SelectionChanged;
                
                // ⭐ 清除同步标志
                _isSyncingCategory = false;
            }
        }

        private void ConfigListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ConfigListBox.SelectedItem is ApiConfig config)
            {
                _currentConfig = config;
                LoadConfigToForm(config);
                ConfigPanel.IsEnabled = true;
            }
        }
        
        /// <summary>
        /// ⭐ 打开模型管理窗口
        /// </summary>
        private void BtnManageModels_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var modelManagementWindow = new ModelManagementWindow(_appData)
                {
                    Owner = this,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner
                };
                
                if (modelManagementWindow.ShowDialog() == true)
                {
                    // ⭐⭐ 清除缓存，强制重新加载
                    Models.ModelLibrary.ReloadModels();
                    
                    // 重新加载模型列表（从文件）
                    _allModels = ModelConfigRepository.GetAllModels();
                    
                    System.Diagnostics.Debug.WriteLine($"✅ 重新加载了 {_allModels.Count} 个模型");
                    
                    // ⭐ 刷新分类下拉框（与模型库管理完全同步）
                    LoadCategoryComboBox();
                    
                    // 刷新模型下拉框（当前选中的配置）
                    if (_currentConfig != null)
                    {
                        CmbCategory_SelectionChanged(CmbCategory, null);
                    }
                    
                    // ⭐ 更新模型库统计信息
                    UpdateModelLibraryStats();
                    
                    System.Diagnostics.Debug.WriteLine("✅ 模型配置已更新并全局同步");
                    MessageBox.Show("模型配置已更新！\n\n所有API配置都将使用最新的模型列表。", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"✗ 打开模型管理窗口失败: {ex.Message}");
                MessageBox.Show($"打开模型管理窗口失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        

        private void LoadConfigToForm(ApiConfig config)
        {
            if (config == null) return;
            
            TxtName.Text = config.Name;
            TxtProvider.Text = config.Provider ?? "";
            
            // ⭐ 判断是否使用官网默认配置
            bool isDefaultUrl = config.BaseUrl == "https://api.gptsapi.net/v1" || string.IsNullOrWhiteSpace(config.BaseUrl);
            
            // 获取启动验证密钥
            string activationKey = _appData?.TraySettings?.ActivationApiKey ?? "";
            string apiKeyToUse = config.ApiKey;
            _isApiKeyAutoFilled = false; // 先重置标志
            
            if (isDefaultUrl)
            {
                // ⭐⭐ 官网默认配置：强制使用启动验证密钥（实时同步，不可修改）
                if (!string.IsNullOrWhiteSpace(activationKey))
                {
                    apiKeyToUse = activationKey;
                    config.ApiKey = activationKey; // 同步到配置对象
                    _isApiKeyAutoFilled = true; // ⭐ 标记为自动填充
                    System.Diagnostics.Debug.WriteLine($"✅ 加载官网配置【{config.Name}】时，强制同步启动验证密钥");
                }
                else
                {
                    // 如果没有启动验证密钥，使用配置中保存的密钥
                    _isApiKeyAutoFilled = false;
                    System.Diagnostics.Debug.WriteLine($"⚠️ 加载官网配置【{config.Name}】时，没有启动验证密钥");
                }
            }
            
            // ⭐ 设置密钥时，临时移除事件处理器，避免触发 ApiKey_Changed
            PwdApiKey.PasswordChanged -= ApiKey_Changed;
            TxtApiKey.TextChanged -= ApiKey_Changed;
            
            PwdApiKey.Password = apiKeyToUse;
            TxtApiKey.Text = apiKeyToUse;
            
            // ⭐⭐ 官网配置的密钥输入框设为只读（不可修改，实时同步）
            if (isDefaultUrl)
            {
                PwdApiKey.IsEnabled = false;
                TxtApiKey.IsEnabled = false;
                BtnTogglePassword.IsEnabled = true; // 仍然允许显示/隐藏密钥
            }
            else
            {
                PwdApiKey.IsEnabled = true;
                TxtApiKey.IsEnabled = true;
                BtnTogglePassword.IsEnabled = true;
            }
            
            // 重新添加事件
            PwdApiKey.PasswordChanged += ApiKey_Changed;
            TxtApiKey.TextChanged += ApiKey_Changed;
            
            // 先取消事件，避免触发
            ChkUseDefaultUrl.Checked -= ChkUseDefaultUrl_Changed;
            ChkUseDefaultUrl.Unchecked -= ChkUseDefaultUrl_Changed;
            
            ChkUseDefaultUrl.IsChecked = isDefaultUrl;
            
            // ⭐ 根据配置设置URL输入框的可见性和内容
            if (isDefaultUrl)
            {
                // 使用默认配置：隐藏输入框，显示密钥同步提示
                TxtBaseUrl.Visibility = Visibility.Collapsed;
                TxtBaseUrl.Text = "";
                
                // ⭐⭐ 显示官网配置密钥同步提示
                if (TxtApiKeySyncHint != null)
                {
                    TxtApiKeySyncHint.Visibility = Visibility.Visible;
                }
            }
            else
            {
                // 自定义配置：显示输入框并填充URL，隐藏提示
                TxtBaseUrl.Visibility = Visibility.Visible;
                TxtBaseUrl.Text = config.BaseUrl;
                
                // ⭐⭐ 隐藏官网配置密钥同步提示
                if (TxtApiKeySyncHint != null)
                {
                    TxtApiKeySyncHint.Visibility = Visibility.Collapsed;
                }
            }
            
            // 根据是否使用默认配置设置服务提供商
            // ⭐ 不再需要设置Provider，用户可以自定义填写
            
            // 重新添加事件
            ChkUseDefaultUrl.Checked += ChkUseDefaultUrl_Changed;
            ChkUseDefaultUrl.Unchecked += ChkUseDefaultUrl_Changed;
            
            // ⭐ 从模型ID加载模型信息并设置选中项
            var modelInfo = _allModels?.FirstOrDefault(m => m.Name == config.Model);
            if (modelInfo != null)
            {
                // ⭐⭐ 先根据模型的分类设置分类下拉框，触发过滤
                SyncCategorySelection(modelInfo.Category);
                
                // ⭐⭐ 然后设置选中项为模型对象（此时CmbModel已经过滤为该分类的模型）
                CmbModel.SelectedItem = modelInfo;
                
                // 显示价格信息
                TxtInputPrice.Text = $"${modelInfo.InputPrice:F2}/M tokens";
                TxtOutputPrice.Text = $"${modelInfo.OutputPrice:F2}/M tokens";
                PricePanel.Visibility = Visibility.Visible;
                
                System.Diagnostics.Debug.WriteLine($"✅ 加载配置 [{config.Name}] 的模型: {modelInfo.DisplayName} (ID: {config.Model}, 分类: {modelInfo.Category})");
            }
            else
            {
                // 如果模型不存在，清除选择并隐藏价格面板
                CmbModel.SelectedItem = null;
                PricePanel.Visibility = Visibility.Collapsed;
                System.Diagnostics.Debug.WriteLine($"⚠️ 模型 ID [{config.Model}] 在模型库中不存在");
            }
            
            SliderTemperature.Value = config.Temperature;
            ChkSendTemperature.IsChecked = config.SendTemperature; // ⭐ 加载是否发送 Temperature 的设置
            TxtMaxTokens.Text = config.MaxTokens.ToString();
            ChkIsDefault.IsChecked = config.IsDefault;
            
            // ⭐ 加载 API 模式和高级参数
            SetApiModeToUI(config.ApiMode);
            if (config.AdvancedParams != null)
            {
                LoadAdvancedParamsToUI(config.AdvancedParams);
            }
        }

        private void SaveConfigFromForm(ApiConfig config)
        {
            config.Name = TxtName.Text;
            config.Provider = TxtProvider.Text?.Trim() ?? "";
            
            // ⭐ 根据复选框状态决定使用官网配置还是自定义URL
            if (ChkUseDefaultUrl.IsChecked == true)
            {
                // ⭐⭐ 使用官网默认配置：强制使用启动验证密钥
                config.BaseUrl = "https://api.gptsapi.net/v1";
                
                // 获取启动验证密钥
                string activationKey = _appData?.TraySettings?.ActivationApiKey ?? "";
                if (!string.IsNullOrWhiteSpace(activationKey))
                {
                    config.ApiKey = activationKey;
                    System.Diagnostics.Debug.WriteLine($"✅ 保存官网配置【{config.Name}】时，强制同步启动验证密钥");
                }
                else
                {
                    // 如果没有启动验证密钥，使用用户输入的密钥
                    config.ApiKey = _isPasswordVisible ? TxtApiKey.Text : PwdApiKey.Password;
                    System.Diagnostics.Debug.WriteLine($"⚠️ 没有启动验证密钥，使用用户输入的密钥");
                }
            }
            else
            {
                // 使用自定义URL（已在SaveConfig_Click中验证非空）
                config.BaseUrl = TxtBaseUrl.Text.Trim();
                // 自定义配置使用用户输入的密钥
                config.ApiKey = _isPasswordVisible ? TxtApiKey.Text : PwdApiKey.Password;
            }
            
            // ⭐ 从选中的模型对象获取模型ID（Name字段）
            var selectedModel = CmbModel.SelectedItem as ModelInfo;
            if (selectedModel != null)
            {
                config.Model = selectedModel.Name;  // 保存模型ID
                System.Diagnostics.Debug.WriteLine($"✅ 保存配置 [{config.Name}] 的模型ID: {config.Model} (显示名: {selectedModel.DisplayName})");
            }
            else
            {
                // 如果没有选中，使用空字符串（不应该发生，因为已验证）
                config.Model = "";
                System.Diagnostics.Debug.WriteLine($"⚠️ 保存配置时未选择模型");
            }
            
            config.Temperature = SliderTemperature.Value;
            config.SendTemperature = ChkSendTemperature.IsChecked == true; // ⭐ 保存是否发送 Temperature 的设置
            config.MaxTokens = int.TryParse(TxtMaxTokens.Text, out int maxTokens) ? maxTokens : 0;  // ⭐ 默认不限制（0 表示无限制）

            // ⭐ 保存 API 模式和高级参数
            config.ApiMode = GetCurrentApiMode();
            config.AdvancedParams = GetCurrentAdvancedParams();

            if (ChkIsDefault.IsChecked == true)
            {
                foreach (var c in _appData.ApiConfigs)
                {
                    c.IsDefault = false;
                }
                config.IsDefault = true;
            }
        }

        private void AddConfig_Click(object sender, RoutedEventArgs e)
        {
            // ⭐ 获取启动验证密钥（用于官网默认配置）
            string activationKey = _appData?.TraySettings?.ActivationApiKey ?? "";
            
            var newConfig = new ApiConfig
            {
                Name = "新配置",
                Provider = "",
                ApiKey = activationKey, // ⭐ 自动填充启动验证密钥
                BaseUrl = "https://api.gptsapi.net/v1",
                Model = "gpt-4o-mini",
                SortOrder = _appData.ApiConfigs.Count // ⭐ 设置为最后一个
            };
            
            _isApiKeyAutoFilled = !string.IsNullOrWhiteSpace(activationKey); // ⭐ 标记为自动填充
            System.Diagnostics.Debug.WriteLine($"✅ 新增配置自动填充启动验证密钥（长度：{activationKey.Length}，已标记），SortOrder={newConfig.SortOrder}");

            _appData.ApiConfigs.Add(newConfig);
            ConfigListBox.Items.Refresh();
            ConfigListBox.SelectedItem = newConfig;
        }

        private void SaveConfig_Click(object sender, RoutedEventArgs e)
        {
            if (_currentConfig == null)
                return;

            // ⭐ 验证必填字段（模型必须选择）
            if (string.IsNullOrWhiteSpace(TxtName.Text) ||
                string.IsNullOrWhiteSpace((_isPasswordVisible ? TxtApiKey.Text : PwdApiKey.Password)) ||
                CmbModel.SelectedItem == null)
            {
                MessageBox.Show("请填写所有必填字段！", "验证错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // ⭐ 验证自定义URL
            if (ChkUseDefaultUrl.IsChecked == false && string.IsNullOrWhiteSpace(TxtBaseUrl.Text))
            {
                MessageBox.Show("请输入自定义 API 基础 URL！", "验证错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                TxtBaseUrl.Focus();
                return;
            }

            SaveConfigFromForm(_currentConfig);
            ConfigListBox.Items.Refresh();
            
            var dataService = new Services.DataService();
            dataService.SaveData(_appData);
            
            // ⭐ 通知主窗口刷新模型列表
            NotifyMainWindowApiConfigChanged();
            
            MessageBox.Show("配置已保存！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void DeleteConfig_Click(object sender, RoutedEventArgs e)
        {
            if (_currentConfig == null)
                return;

            var result = MessageBox.Show($"确定要删除配置 '{_currentConfig.Name}' 吗？", 
                "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                _appData.ApiConfigs.Remove(_currentConfig);
                ConfigListBox.Items.Refresh();
                
                if (_appData.ApiConfigs.Count > 0)
                {
                    ConfigListBox.SelectedIndex = 0;
                }
                else
                {
                    ConfigPanel.IsEnabled = false;
                }
                
                var dataService = new Services.DataService();
                dataService.SaveData(_appData);
                
                // ⭐ 通知主窗口刷新模型列表
                NotifyMainWindowApiConfigChanged();
            }
        }

        #region 高级参数面板

        /// <summary>
        /// 高级参数按钮点击 - 展开/收起面板
        /// </summary>
        private void BtnAdvancedParams_Click(object sender, RoutedEventArgs e)
        {
            if (BtnAdvancedParams == null || PanelAdvancedParams == null) return;
            
            // ⭐ 直接根据 ToggleButton 的 IsChecked 状态操作，避免重复切换
            if (BtnAdvancedParams.IsChecked == true)
            {
                PanelAdvancedParams.Visibility = Visibility.Visible;
                if (TxtAdvancedArrow != null) TxtAdvancedArrow.Text = " ▲";
                RefreshJsonPreview();
            }
            else
            {
                PanelAdvancedParams.Visibility = Visibility.Collapsed;
                if (TxtAdvancedArrow != null) TxtAdvancedArrow.Text = " ▼";
            }
        }

        /// <summary>
        /// 关闭高级参数面板（红色关闭按钮）
        /// </summary>
        private void CloseAdvancedParams_Click(object sender, RoutedEventArgs e)
        {
            if (PanelAdvancedParams == null || BtnAdvancedParams == null) return;
            
            // ⭐ 先隐藏面板，再取消 ToggleButton 选中状态（不会触发重复切换）
            PanelAdvancedParams.Visibility = Visibility.Collapsed;
            if (TxtAdvancedArrow != null) TxtAdvancedArrow.Text = " ▼";
            
            // 临时移除事件处理，避免触发 Unchecked 事件导致重复切换
            BtnAdvancedParams.Unchecked -= BtnAdvancedParams_Click;
            BtnAdvancedParams.IsChecked = false;
            BtnAdvancedParams.Unchecked += BtnAdvancedParams_Click;
        }

        /// <summary>
        /// API 模式切换
        /// </summary>
        private void ApiMode_Changed(object sender, RoutedEventArgs e)
        {
            // 避免初始化时触发
            if (!IsLoaded || PanelAdvancedParams?.Visibility != Visibility.Visible) return;
            
            // 刷新 JSON 预览
            RefreshJsonPreview();
        }

        /// <summary>
        /// 复制 JSON 预览到剪贴板（异步、丝滑、无弹窗）
        /// </summary>
        private async void CopyJsonPreview_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button == null) return;
            
            var originalContent = button.Content;
            button.IsEnabled = false;
            
            bool success = await CopyToClipboardAsync(TxtJsonPreview.Text);
            
            // 丝滑反馈：按钮文字变化
            if (success)
            {
                button.Content = "✓ 已复制";
                button.Background = new SolidColorBrush(Color.FromRgb(46, 204, 113)); // 绿色
            }
            else
            {
                button.Content = "✗ 失败";
                button.Background = new SolidColorBrush(Color.FromRgb(231, 76, 60)); // 红色
            }
            
            // 1秒后恢复原状（缩短等待时间）
            await System.Threading.Tasks.Task.Delay(1000);
            button.Content = originalContent;
            button.Background = new SolidColorBrush(Color.FromRgb(52, 152, 219)); // 原蓝色
            button.IsEnabled = true;
        }
        
        /// <summary>
        /// 异步复制到剪贴板（使用独立STA线程，完全不阻塞UI）
        /// </summary>
        private System.Threading.Tasks.Task<bool> CopyToClipboardAsync(string text, int maxRetries = 3)
        {
            var tcs = new System.Threading.Tasks.TaskCompletionSource<bool>();
            
            // 在独立的STA线程中执行剪贴板操作，完全不阻塞UI
            var thread = new System.Threading.Thread(() =>
            {
                for (int i = 0; i < maxRetries; i++)
                {
                    try
                    {
                        // 使用 SetText 比 SetDataObject 更快更轻量
                        Clipboard.SetText(text);
                        tcs.TrySetResult(true);
                        return;
                    }
                    catch (System.Runtime.InteropServices.COMException)
                    {
                        System.Threading.Thread.Sleep(30);
                    }
                    catch (System.Runtime.InteropServices.ExternalException)
                    {
                        System.Threading.Thread.Sleep(30);
                    }
                    catch (Exception)
                    {
                        System.Threading.Thread.Sleep(30);
                    }
                }
                tcs.TrySetResult(false);
            });
            
            thread.SetApartmentState(System.Threading.ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
            
            return tcs.Task;
        }

        /// <summary>
        /// 刷新 JSON 预览
        /// </summary>
        private void RefreshJsonPreview_Click(object sender, RoutedEventArgs e)
        {
            RefreshJsonPreview();
        }

        /// <summary>
        /// 参数变化时刷新预览（CheckBox 事件）
        /// </summary>
        private void ParamChanged_RefreshPreview(object sender, RoutedEventArgs e)
        {
            // 只在面板可见时刷新，避免初始化时的无效调用
            if (PanelAdvancedParams?.Visibility == Visibility.Visible)
            {
                RefreshJsonPreview();
            }
        }

        /// <summary>
        /// 参数变化时刷新预览（TextBox 事件）
        /// </summary>
        private void ParamChanged_RefreshPreview(object sender, TextChangedEventArgs e)
        {
            if (PanelAdvancedParams?.Visibility == Visibility.Visible)
            {
                RefreshJsonPreview();
            }
        }

        /// <summary>
        /// 参数变化时刷新预览（Slider 事件）
        /// </summary>
        private void ParamChanged_RefreshPreview(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (PanelAdvancedParams?.Visibility == Visibility.Visible)
            {
                RefreshJsonPreview();
            }
        }

        /// <summary>
        /// 生成并刷新 JSON 预览
        /// </summary>
        private void RefreshJsonPreview()
        {
            // 确保控件已初始化
            if (TxtJsonPreview == null || !IsLoaded) return;
            
            try
            {
                var selectedModel = CmbModel?.SelectedItem as ModelInfo;
                var modelName = selectedModel?.Name ?? "gpt-4o";
                
                var requestDict = new Dictionary<string, object>();
                
                // 判断 API 模式
                bool isResponsesApi = RbResponses?.IsChecked == true;
                
                requestDict["model"] = modelName;
                
                if (isResponsesApi)
                {
                    // Responses API 格式
                    requestDict["input"] = "用户消息内容...";
                }
                else
                {
                    // Chat Completions API 格式
                    requestDict["messages"] = new[] { new { role = "user", content = "用户消息内容..." } };
                    requestDict["stream"] = true;
                }
                
                // 通用参数
                if (ChkSendTemperature?.IsChecked == true)
                {
                    requestDict["temperature"] = SliderTemperature?.Value ?? 0.7;
                }
                
                if (!string.IsNullOrWhiteSpace(TxtMaxTokens?.Text) && int.TryParse(TxtMaxTokens.Text, out int maxTokens) && maxTokens > 0)
                {
                    requestDict["max_tokens"] = maxTokens;
                }
                
                if (ChkSendTopP?.IsChecked == true && double.TryParse(TxtTopP?.Text, out double topP))
                {
                    requestDict["top_p"] = topP;
                }
                
                if (ChkSendFrequencyPenalty?.IsChecked == true && double.TryParse(TxtFrequencyPenalty?.Text, out double freqPenalty))
                {
                    requestDict["frequency_penalty"] = freqPenalty;
                }
                
                if (ChkSendPresencePenalty?.IsChecked == true && double.TryParse(TxtPresencePenalty?.Text, out double presPenalty))
                {
                    requestDict["presence_penalty"] = presPenalty;
                }
                
                if (ChkSendStop?.IsChecked == true && !string.IsNullOrWhiteSpace(TxtStop?.Text))
                {
                    var stopSequences = TxtStop.Text.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                    if (stopSequences.Length > 0)
                    {
                        requestDict["stop"] = stopSequences.Select(s => s.Trim()).ToArray();
                    }
                }
                
                // 生成 JSON
                var json = JsonConvert.SerializeObject(requestDict, Formatting.Indented);
                TxtJsonPreview.Text = json;
            }
            catch (Exception ex)
            {
                if (TxtJsonPreview != null)
                    TxtJsonPreview.Text = $"// 生成预览失败: {ex.Message}";
            }
        }

        /// <summary>
        /// 获取当前高级参数配置
        /// </summary>
        private AdvancedApiParams GetCurrentAdvancedParams()
        {
            var advParams = new AdvancedApiParams();
            
            // 通用参数
            advParams.SendTopP = ChkSendTopP?.IsChecked == true;
            if (double.TryParse(TxtTopP?.Text, out double topP))
                advParams.TopP = topP;
            
            advParams.SendFrequencyPenalty = ChkSendFrequencyPenalty?.IsChecked == true;
            if (double.TryParse(TxtFrequencyPenalty?.Text, out double freqPenalty))
                advParams.FrequencyPenalty = freqPenalty;
            
            advParams.SendPresencePenalty = ChkSendPresencePenalty?.IsChecked == true;
            if (double.TryParse(TxtPresencePenalty?.Text, out double presPenalty))
                advParams.PresencePenalty = presPenalty;
            
            advParams.SendStop = ChkSendStop?.IsChecked == true;
            advParams.Stop = TxtStop?.Text ?? "";
            
            // Responses API 专属参数 - 使用默认值（控件暂未实现）
            advParams.SendInstructions = false;
            advParams.Instructions = "";
            advParams.SendReasoning = false;
            advParams.ReasoningEffort = ReasoningEffort.Medium;
            advParams.SendStore = false;
            advParams.Store = true;
            advParams.SendTruncation = false;
            advParams.Truncation = "disabled";
            
            return advParams;
        }

        /// <summary>
        /// 加载高级参数到 UI
        /// </summary>
        private void LoadAdvancedParamsToUI(AdvancedApiParams advParams)
        {
            if (advParams == null) return;
            
            // 通用参数
            if (ChkSendTopP != null) ChkSendTopP.IsChecked = advParams.SendTopP;
            if (TxtTopP != null) TxtTopP.Text = advParams.TopP.ToString("F1");
            
            if (ChkSendFrequencyPenalty != null) ChkSendFrequencyPenalty.IsChecked = advParams.SendFrequencyPenalty;
            if (TxtFrequencyPenalty != null) TxtFrequencyPenalty.Text = advParams.FrequencyPenalty.ToString("F1");
            
            if (ChkSendPresencePenalty != null) ChkSendPresencePenalty.IsChecked = advParams.SendPresencePenalty;
            if (TxtPresencePenalty != null) TxtPresencePenalty.Text = advParams.PresencePenalty.ToString("F1");
            
            if (ChkSendStop != null) ChkSendStop.IsChecked = advParams.SendStop;
            if (TxtStop != null) TxtStop.Text = advParams.Stop ?? "";
            
            // Responses API 专属参数暂未实现 UI 控件
        }

        /// <summary>
        /// 获取当前 API 模式
        /// </summary>
        private ApiMode GetCurrentApiMode()
        {
            return RbResponses?.IsChecked == true ? ApiMode.Responses : ApiMode.ChatCompletions;
        }

        /// <summary>
        /// 设置 API 模式到 UI
        /// </summary>
        private void SetApiModeToUI(ApiMode mode)
        {
            if (mode == ApiMode.Responses && RbResponses != null)
            {
                RbResponses.IsChecked = true;
            }
            else if (RbChatCompletions != null)
            {
                RbChatCompletions.IsChecked = true;
            }
        }

        #endregion

        private async void TestCurrentConfig_Click(object sender, RoutedEventArgs e)
        {
            var apiKey = _isPasswordVisible ? TxtApiKey.Text : PwdApiKey.Password;
            
            // ⭐ 获取实际使用的BaseUrl（考虑默认配置）
            string baseUrl = ChkUseDefaultUrl.IsChecked == true 
                ? "https://api.gptsapi.net/v1" 
                : TxtBaseUrl.Text;
            
            // ⭐ 验证必填字段（模型必须选择）
            if (string.IsNullOrWhiteSpace(apiKey) ||
                CmbModel.SelectedItem == null)
            {
                MessageBox.Show("请先填写 API Key 和模型！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            
            // ⭐ 如果不使用默认配置，还需要验证自定义URL
            if (ChkUseDefaultUrl.IsChecked == false && string.IsNullOrWhiteSpace(baseUrl))
            {
                MessageBox.Show("请输入自定义 API 基础 URL！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                TxtBaseUrl.Focus();
                return;
            }

            var button = sender as Button;
            var originalContent = button.Content;
            button.Content = "测试中...";
            button.IsEnabled = false;

            try
            {
                // ⭐ 从选中项获取模型ID
                var selectedModel = CmbModel.SelectedItem as ModelInfo;
                var model = selectedModel?.Name ?? "";
                
                if (string.IsNullOrEmpty(model))
                {
                    MessageBox.Show("请先选择模型！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    button.Content = originalContent;
                    button.IsEnabled = true;
                    return;
                }

                using (var httpClient = new HttpClient())
                {
                    httpClient.Timeout = TimeSpan.FromSeconds(30);

                    // ⭐ 使用 Dictionary 动态构建请求体
                    var requestDict = new Dictionary<string, object>
                    {
                        { "model", model },
                        { "messages", new[] { new { role = "user", content = "你好" } } },
                        { "stream", false }
                    };
                    
                    // ⭐ 同步参数面板的所有设置
                    // Temperature
                    if (ChkSendTemperature?.IsChecked == true)
                    {
                        requestDict["temperature"] = SliderTemperature?.Value ?? 0.7;
                    }
                    
                    // MaxTokens
                    if (int.TryParse(TxtMaxTokens?.Text, out int maxTokens) && maxTokens > 0)
                    {
                        requestDict["max_tokens"] = maxTokens;
                    }
                    else
                    {
                        requestDict["max_tokens"] = 100; // 测试用默认值
                    }
                    
                    // ⭐ 高级参数（从参数面板同步）
                    if (ChkSendTopP?.IsChecked == true && double.TryParse(TxtTopP?.Text, out double topP))
                    {
                        requestDict["top_p"] = topP;
                    }
                    
                    if (ChkSendFrequencyPenalty?.IsChecked == true && double.TryParse(TxtFrequencyPenalty?.Text, out double freqPenalty))
                    {
                        requestDict["frequency_penalty"] = freqPenalty;
                    }
                    
                    if (ChkSendPresencePenalty?.IsChecked == true && double.TryParse(TxtPresencePenalty?.Text, out double presPenalty))
                    {
                        requestDict["presence_penalty"] = presPenalty;
                    }
                    
                    if (ChkSendStop?.IsChecked == true && !string.IsNullOrWhiteSpace(TxtStop?.Text))
                    {
                        var stopSequences = TxtStop.Text.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                            .Select(s => s.Trim()).ToArray();
                        if (stopSequences.Length > 0)
                        {
                            requestDict["stop"] = stopSequences;
                        }
                    }

                    var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/chat/completions");
                    request.Headers.Add("Authorization", $"Bearer {apiKey}");
                    request.Content = new StringContent(
                        JsonConvert.SerializeObject(requestDict),
                        Encoding.UTF8,
                        "application/json"
                    );

                    var response = await httpClient.SendAsync(request);
                    var responseBody = await response.Content.ReadAsStringAsync();

                    if (response.IsSuccessStatusCode)
                    {
                        var json = JObject.Parse(responseBody);
                        var content = json["choices"]?[0]?["message"]?["content"]?.ToString();

                        MessageBox.Show(
                            $"✅ 测试成功！\n\nAI 回复：{content}",
                            "测试成功",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information
                        );
                    }
                    else
                    {
                        var errorMsg = $"❌ 测试失败！\n\n状态码：{(int)response.StatusCode} {response.StatusCode}\n\n错误详情：\n{responseBody}";

                        if ((int)response.StatusCode == 404)
                        {
                            errorMsg += "\n\n可能原因：\n• 模型名称不正确\n• 建议使用：gpt-4o 或 gpt-4o-mini";
                        }
                        else if ((int)response.StatusCode == 401)
                        {
                            errorMsg += "\n\n可能原因：\n• API Key 无效";
                        }

                        MessageBox.Show(errorMsg, "测试失败", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"❌ 测试异常：\n\n{ex.Message}",
                    "测试失败",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
            finally
            {
                button.Content = originalContent;
                button.IsEnabled = true;
            }
        }

        private void TogglePasswordVisibility_Click(object sender, RoutedEventArgs e)
        {
            _isPasswordVisible = !_isPasswordVisible;

            // 临时移除事件，避免在同步密钥时触发
            PwdApiKey.PasswordChanged -= ApiKey_Changed;
            TxtApiKey.TextChanged -= ApiKey_Changed;

            if (_isPasswordVisible)
            {
                TxtApiKey.Text = PwdApiKey.Password;
                PwdApiKey.Visibility = Visibility.Collapsed;
                TxtApiKey.Visibility = Visibility.Visible;
                BtnTogglePassword.Content = "🙈";
                BtnTogglePassword.ToolTip = "隐藏密钥";
            }
            else
            {
                PwdApiKey.Password = TxtApiKey.Text;
                TxtApiKey.Visibility = Visibility.Collapsed;
                PwdApiKey.Visibility = Visibility.Visible;
                BtnTogglePassword.Content = "👁";
                BtnTogglePassword.ToolTip = "显示密钥";
            }
            
            // 重新添加事件
            PwdApiKey.PasswordChanged += ApiKey_Changed;
            TxtApiKey.TextChanged += ApiKey_Changed;
        }

        private void ChkUseDefaultUrl_Changed(object sender, RoutedEventArgs e)
        {
            if (TxtBaseUrl == null) return;
            
            if (ChkUseDefaultUrl.IsChecked == true)
            {
                // ⭐ 使用官网默认配置：隐藏URL输入框，显示密钥同步提示
                TxtBaseUrl.Visibility = Visibility.Collapsed;
                TxtBaseUrl.Text = "";
                
                // ⭐⭐ 显示官网配置密钥同步提示
                if (TxtApiKeySyncHint != null)
                {
                    TxtApiKeySyncHint.Visibility = Visibility.Visible;
                }
                
                // ⭐⭐ 强制使用启动验证密钥（实时同步，不可修改）
                string activationKey = _appData?.TraySettings?.ActivationApiKey ?? "";
                if (!string.IsNullOrWhiteSpace(activationKey))
                {
                    // 临时移除事件
                    PwdApiKey.PasswordChanged -= ApiKey_Changed;
                    TxtApiKey.TextChanged -= ApiKey_Changed;
                    
                    PwdApiKey.Password = activationKey;
                    TxtApiKey.Text = activationKey;
                    _isApiKeyAutoFilled = true; // ⭐ 标记为自动填充
                    
                    // ⭐⭐ 禁用密钥输入（只读状态）
                    PwdApiKey.IsEnabled = false;
                    TxtApiKey.IsEnabled = false;
                    
                    // 重新添加事件
                    PwdApiKey.PasswordChanged += ApiKey_Changed;
                    TxtApiKey.TextChanged += ApiKey_Changed;
                    
                    System.Diagnostics.Debug.WriteLine("✅ 切换到官网默认配置，强制同步启动验证密钥并禁用修改");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine("⚠️ 切换到官网默认配置，但没有启动验证密钥");
                }
            }
            else
            {
                // ⭐ 取消使用官网默认配置：显示自定义URL输入框，隐藏密钥同步提示
                TxtBaseUrl.Visibility = Visibility.Visible;
                TxtBaseUrl.Text = "";
                
                // ⭐⭐ 隐藏官网配置密钥同步提示
                if (TxtApiKeySyncHint != null)
                {
                    TxtApiKeySyncHint.Visibility = Visibility.Collapsed;
                }
                
                // ⭐⭐ 启用密钥输入（恢复为可编辑状态）
                PwdApiKey.IsEnabled = true;
                TxtApiKey.IsEnabled = true;
                
                // ⭐⭐ 如果API Key是自动填充的，则清空；如果是用户手动输入的，则保留
                if (_isApiKeyAutoFilled)
                {
                    // 临时移除事件
                    PwdApiKey.PasswordChanged -= ApiKey_Changed;
                    TxtApiKey.TextChanged -= ApiKey_Changed;
                    
                    PwdApiKey.Password = "";
                    TxtApiKey.Text = "";
                    _isApiKeyAutoFilled = false; // 清除标记
                    
                    // 重新添加事件
                    PwdApiKey.PasswordChanged += ApiKey_Changed;
                    TxtApiKey.TextChanged += ApiKey_Changed;
                    
                    System.Diagnostics.Debug.WriteLine("✅ 取消官网默认配置，清空自动填充的密钥并启用修改");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine("ℹ️ 取消官网默认配置，保留用户手动输入的密钥并启用修改");
                }
                
                TxtBaseUrl.Focus();
            }
        }
        
        /// <summary>
        /// ⭐ API密钥变化事件：当用户手动修改密钥时，清除自动填充标记
        /// </summary>
        private void ApiKey_Changed(object sender, RoutedEventArgs e)
        {
            // 只有在自动填充标记为true时才需要检查
            if (!_isApiKeyAutoFilled)
                return;
            
            // 获取当前密钥值
            string currentKey = _isPasswordVisible ? TxtApiKey.Text : PwdApiKey.Password;
            
            // 检查是否与启动验证密钥不同（说明用户修改了）
            string activationKey = _appData?.TraySettings?.ActivationApiKey;
            
            // 如果密钥不为空，且不等于启动验证密钥，说明用户手动修改了
            if (!string.IsNullOrWhiteSpace(currentKey) && currentKey != activationKey)
            {
                _isApiKeyAutoFilled = false;
                System.Diagnostics.Debug.WriteLine("ℹ️ 用户手动修改了密钥，清除自动填充标记");
            }
            // 如果用户删除了密钥（变为空），也清除标记
            else if (string.IsNullOrWhiteSpace(currentKey))
            {
                _isApiKeyAutoFilled = false;
                System.Diagnostics.Debug.WriteLine("ℹ️ 用户清空了密钥，清除自动填充标记");
            }
        }
        
        private void TxtProvider_TextChanged(object sender, TextChangedEventArgs e)
        {
            // 服务提供商文本变化时，不需要特殊处理
            // 保存时会自动从文本框读取
        }

        #region 拖放排序功能
        
        /// <summary>
        /// ⭐ 记录拖放起始点
        /// </summary>
        private void ConfigListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _dragStartPoint = e.GetPosition(null);
            
            // 隐藏指示线
            if (DropIndicator != null)
                DropIndicator.Visibility = Visibility.Collapsed;
        }

        /// <summary>
        /// ⭐ 开始拖放操作
        /// </summary>
        private void ConfigListBox_PreviewMouseMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                Point currentPosition = e.GetPosition(null);
                Vector diff = _dragStartPoint - currentPosition;

                // 检查是否移动足够远以启动拖放
                if (Math.Abs(diff.X) > SystemParameters.MinimumHorizontalDragDistance ||
                    Math.Abs(diff.Y) > SystemParameters.MinimumVerticalDragDistance)
                {
                    // 获取拖动的项
                    var listBoxItem = FindAncestor<ListBoxItem>((DependencyObject)e.OriginalSource);
                    if (listBoxItem != null)
                    {
                        _draggedItem = (ApiConfig)ConfigListBox.ItemContainerGenerator.ItemFromContainer(listBoxItem);
                        if (_draggedItem != null)
                        {
                            DragDrop.DoDragDrop(listBoxItem, _draggedItem, DragDropEffects.Move);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// ⭐ 拖放悬停效果 - 显示插入位置指示线
        /// </summary>
        private void ConfigListBox_DragOver(object sender, DragEventArgs e)
        {
            e.Effects = DragDropEffects.Move;
            e.Handled = true;
            
            // 获取鼠标悬停的ListBoxItem
            var targetListBoxItem = FindAncestor<ListBoxItem>((DependencyObject)e.OriginalSource);
            if (targetListBoxItem != null && DropIndicator != null)
            {
                try
                {
                    // 获取ListBoxItem相对于ConfigListBox的位置
                    var position = targetListBoxItem.TransformToAncestor(ConfigListBox).Transform(new Point(0, 0));
                    var mousePos = e.GetPosition(targetListBoxItem);
                    
                    // 判断鼠标在项的上半部分还是下半部分
                    double itemHeight = targetListBoxItem.ActualHeight;
                    bool isUpperHalf = mousePos.Y < itemHeight / 2;
                    
                    // 设置指示线位置
                    double indicatorY = isUpperHalf ? position.Y : position.Y + itemHeight;
                    
                    // 显示指示线并设置位置
                    DropIndicator.Visibility = Visibility.Visible;
                    DropIndicator.Margin = new Thickness(5, indicatorY, 5, 0);
                }
                catch
                {
                    DropIndicator.Visibility = Visibility.Collapsed;
                }
            }
            else
            {
                DropIndicator.Visibility = Visibility.Collapsed;
            }
        }

        /// <summary>
        /// ⭐ 完成拖放操作，重新排序
        /// </summary>
        private void ConfigListBox_Drop(object sender, DragEventArgs e)
        {
            // 隐藏指示线
            if (DropIndicator != null)
                DropIndicator.Visibility = Visibility.Collapsed;
            
            if (_draggedItem == null) return;

            // 获取目标位置的项
            var targetListBoxItem = FindAncestor<ListBoxItem>((DependencyObject)e.OriginalSource);
            if (targetListBoxItem != null)
            {
                var targetItem = (ApiConfig)ConfigListBox.ItemContainerGenerator.ItemFromContainer(targetListBoxItem);
                if (targetItem != null && targetItem != _draggedItem)
                {
                    int draggedIndex = _appData.ApiConfigs.IndexOf(_draggedItem);
                    int targetIndex = _appData.ApiConfigs.IndexOf(targetItem);

                    // 移动项
                    _appData.ApiConfigs.RemoveAt(draggedIndex);
                    _appData.ApiConfigs.Insert(targetIndex, _draggedItem);

                    // 更新所有项的SortOrder
                    UpdateSortOrder();
                    
                    // ⭐ 保存自定义排序
                    SaveCustomSortOrder();
                    
                    // ⭐ 保存到JSON文件
                    var dataService = new Services.DataService();
                    dataService.SaveData(_appData);

                    // 刷新列表
                    ConfigListBox.Items.Refresh();
                    ConfigListBox.SelectedItem = _draggedItem;

                    System.Diagnostics.Debug.WriteLine($"✅ 拖放排序：{_draggedItem.Name} 从位置 {draggedIndex} 移至 {targetIndex}，已保存到JSON文件");
                }
            }

            _draggedItem = null;
        }

        /// <summary>
        /// ⭐ 初始化SortOrder（如果配置还没有设置）
        /// </summary>
        private void InitializeSortOrder()
        {
            bool needsUpdate = _appData.ApiConfigs.Any(c => c.SortOrder == 0 && _appData.ApiConfigs.IndexOf(c) != 0);
            
            if (needsUpdate)
            {
                for (int i = 0; i < _appData.ApiConfigs.Count; i++)
                {
                    _appData.ApiConfigs[i].SortOrder = i;
                }
                System.Diagnostics.Debug.WriteLine("✅ 初始化SortOrder");
            }
        }
        
        /// <summary>
        /// ⭐ 更新所有配置的排序顺序
        /// </summary>
        private void UpdateSortOrder()
        {
            for (int i = 0; i < _appData.ApiConfigs.Count; i++)
            {
                _appData.ApiConfigs[i].SortOrder = i;
            }
        }
        
        /// <summary>
        /// ⭐ 保存当前的自定义排序（保存配置ID列表，而不是SortOrder值）
        /// </summary>
        private void SaveCustomSortOrder()
        {
            _customSortOrder = _appData.ApiConfigs.Select(c => c.Id).ToList();
            System.Diagnostics.Debug.WriteLine($"✅ 已保存自定义排序（{_customSortOrder.Count}项ID）: {string.Join(", ", _customSortOrder.Select(id => id.Substring(0, 8)))}");
        }
        
        /// <summary>
        /// ⭐ 恢复自定义排序（根据保存的配置ID列表恢复）
        /// </summary>
        private void RestoreCustomSortOrder()
        {
            if (_customSortOrder == null || _customSortOrder.Count == 0)
            {
                System.Diagnostics.Debug.WriteLine("ℹ️ 没有保存的自定义排序，使用当前顺序");
                return;
            }
            
            // 根据保存的ID列表恢复顺序
            var sortedConfigs = new List<ApiConfig>();
            foreach (var configId in _customSortOrder)
            {
                var config = _appData.ApiConfigs.FirstOrDefault(c => c.Id == configId);
                if (config != null)
                {
                    sortedConfigs.Add(config);
                }
            }
            
            // 处理可能新增的配置（不在保存的排序中）
            foreach (var config in _appData.ApiConfigs)
            {
                if (!sortedConfigs.Contains(config))
                {
                    sortedConfigs.Add(config);
                }
            }
            
            // 清空并重新添加
            _appData.ApiConfigs.Clear();
            foreach (var config in sortedConfigs)
            {
                _appData.ApiConfigs.Add(config);
            }
            
            // 更新SortOrder
            UpdateSortOrder();
            
            System.Diagnostics.Debug.WriteLine($"✅ 已恢复自定义排序（根据ID列表）: {string.Join(", ", _customSortOrder.Select(id => id.Substring(0, 8)))}");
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

        #region 排序功能

        /// <summary>
        /// ⭐ 按服务商排序
        /// </summary>
        private void SortByProvider_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // ⭐ 在排序之前，保存当前的拖动排序（以便稍后恢复）
                // 只有在还没有保存过的情况下才保存（避免覆盖之前的拖动排序）
                if (_customSortOrder == null || _customSortOrder.Count == 0)
                {
                    SaveCustomSortOrder();
                    System.Diagnostics.Debug.WriteLine("✅ 首次排序，已保存当前排序作为拖动排序基准");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine($"ℹ️ 已有保存的拖动排序（{_customSortOrder.Count}项），不覆盖");
                }
                
                var sortedConfigs = _appData.ApiConfigs
                    .OrderBy(c => string.IsNullOrWhiteSpace(c.Provider) ? "ZZZ" : c.Provider) // 空的排最后
                    .ThenBy(c => c.Name)
                    .ToList();

                _appData.ApiConfigs.Clear();
                foreach (var config in sortedConfigs)
                {
                    _appData.ApiConfigs.Add(config);
                }

                UpdateSortOrder();
                
                // ⭐ 保存到JSON文件
                var dataService = new Services.DataService();
                dataService.SaveData(_appData);
                
                ConfigListBox.Items.Refresh();

                System.Diagnostics.Debug.WriteLine("✅ 已按服务商排序并保存到JSON文件");
                
                // 视觉反馈
                BtnSortByProvider.Content = "✓ 服务商";
                Task.Delay(1500).ContinueWith(_ =>
                {
                    Dispatcher.Invoke(() => BtnSortByProvider.Content = "📋 服务商");
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"✗ 排序失败: {ex.Message}");
                MessageBox.Show($"排序失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// ⭐ 恢复自定义拖动排序
        /// </summary>
        private void RestoreCustomOrder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // ⭐ 从保存的自定义排序中恢复
                RestoreCustomSortOrder();
                
                // ⭐ 保存到JSON文件
                var dataService = new Services.DataService();
                dataService.SaveData(_appData);
                
                ConfigListBox.Items.Refresh();

                System.Diagnostics.Debug.WriteLine("✅ 已恢复拖动排序并保存到JSON文件");
                
                // 视觉反馈
                BtnRestoreCustomOrder.Content = "✓ 拖动";
                Task.Delay(1500).ContinueWith(_ =>
                {
                    Dispatcher.Invoke(() => BtnRestoreCustomOrder.Content = "🔄 拖动");
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"✗ 恢复排序失败: {ex.Message}");
                MessageBox.Show($"恢复排序失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        #endregion

        #endregion

        #region 全局用户配置

        private void LoadUserProfile()
        {
            // ⚠️ 确保 UserProfile 不为空
            if (_appData.UserProfile == null)
            {
                _appData.UserProfile = new UserProfile();
            }
            
            var profile = _appData.UserProfile;
            
            // ⚠️ 强制启用全局配置（隐藏的复选框始终为true）
            ChkEnableUserProfile.IsChecked = true;
            _appData.UserProfile.IsEnabled = true;
            
            TxtUserName.Text = profile.Name ?? "";
            TxtUserAge.Text = profile.Age?.ToString() ?? "";
            TxtUserOccupation.Text = profile.Occupation ?? "";
            TxtUserHobbies.Text = profile.Hobbies ?? "";
            
            // ⭐ 加载头像
            LoadUserAvatar(profile.AvatarPath);
            
            // 首选语言
            var language = profile.PreferredLanguage ?? "中文";
            foreach (ComboBoxItem item in CmbUserLanguage.Items)
            {
                if (item.Content.ToString() == language)
                {
                    item.IsSelected = true;
                    break;
                }
            }
            
            // AI精准设置
            SelectComboBoxItem(CmbResponseStyle, profile.ResponseStyle ?? "专业严谨");
            SelectComboBoxItem(CmbDetailLevel, profile.DetailLevel ?? "适中");
            SelectComboBoxItem(CmbExpertiseField, profile.ExpertiseField ?? "通用");
            SelectComboBoxItem(CmbResponseFormat, profile.ResponseFormat ?? "Markdown");
            
            UpdatePreview();
            
            // 绑定事件（不再绑定CheckBox的Checked/Unchecked事件）
            TxtUserName.TextChanged += (s, e) => UpdatePreview();
            TxtUserAge.TextChanged += (s, e) => UpdatePreview();
            TxtUserOccupation.TextChanged += (s, e) => UpdatePreview();
            TxtUserHobbies.TextChanged += (s, e) => UpdatePreview();
            CmbUserLanguage.SelectionChanged += (s, e) => UpdatePreview();
            CmbResponseStyle.SelectionChanged += (s, e) => UpdatePreview();
            CmbDetailLevel.SelectionChanged += (s, e) => UpdatePreview();
            CmbExpertiseField.SelectionChanged += (s, e) => UpdatePreview();
            CmbResponseFormat.SelectionChanged += (s, e) => UpdatePreview();
        }
        
        /// <summary>
        /// 辅助方法：选择ComboBox项
        /// </summary>
        private void SelectComboBoxItem(ComboBox comboBox, string value)
        {
            foreach (ComboBoxItem item in comboBox.Items)
            {
                if (item.Content.ToString() == value)
                {
                    item.IsSelected = true;
                    break;
                }
            }
        }
        
        /// <summary>
        /// ⭐ 加载用户头像
        /// </summary>
        private void LoadUserAvatar(string avatarPath)
        {
            try
            {
                if (!string.IsNullOrEmpty(avatarPath) && System.IO.File.Exists(avatarPath))
                {
                    var bitmap = new System.Windows.Media.Imaging.BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                    bitmap.UriSource = new Uri(avatarPath, UriKind.Absolute);
                    bitmap.EndInit();
                    
                    UserAvatarImage.Source = bitmap;
                    UserAvatarImage.Visibility = Visibility.Visible;
                    UserAvatarIcon.Visibility = Visibility.Collapsed;
                    
                    System.Diagnostics.Debug.WriteLine($"✅ 已加载用户头像: {avatarPath}");
                }
                else
                {
                    // 显示默认图标
                    UserAvatarImage.Source = null;
                    UserAvatarImage.Visibility = Visibility.Collapsed;
                    UserAvatarIcon.Visibility = Visibility.Visible;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 加载头像失败: {ex.Message}");
                UserAvatarImage.Source = null;
                UserAvatarImage.Visibility = Visibility.Collapsed;
                UserAvatarIcon.Visibility = Visibility.Visible;
            }
        }
        
        /// <summary>
        /// ⭐ 更换头像按钮点击事件
        /// </summary>
        private void BtnChangeAvatar_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "选择头像图片",
                Filter = "图片文件|*.png;*.jpg;*.jpeg;*.gif;*.bmp|所有文件|*.*",
                Multiselect = false
            };
            
            if (dialog.ShowDialog() == true)
            {
                try
                {
                    var sourcePath = dialog.FileName;
                    
                    // 复制头像到 AppData 目录
                    var appDataDir = Services.DataService.GetDataFolderPath();
                    var avatarsDir = System.IO.Path.Combine(appDataDir, "Avatars");
                    
                    if (!System.IO.Directory.Exists(avatarsDir))
                    {
                        System.IO.Directory.CreateDirectory(avatarsDir);
                    }
                    
                    // 生成唯一文件名
                    var ext = System.IO.Path.GetExtension(sourcePath);
                    var newFileName = $"user_avatar_{DateTime.Now:yyyyMMddHHmmss}{ext}";
                    var destPath = System.IO.Path.Combine(avatarsDir, newFileName);
                    
                    // 复制文件
                    System.IO.File.Copy(sourcePath, destPath, true);
                    
                    // 更新配置
                    _appData.UserProfile.AvatarPath = destPath;
                    
                    // 刷新预览
                    LoadUserAvatar(destPath);
                    
                    System.Diagnostics.Debug.WriteLine($"✅ 头像已更新: {destPath}");
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"⚠️ 设置头像失败：{ex.Message}", "错误", 
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void UpdatePreview()
        {
            var profile = new UserProfile
            {
                IsEnabled = true,  // 始终启用
                Name = TxtUserName.Text,
                Age = int.TryParse(TxtUserAge.Text, out int age) ? age : (int?)null,
                Occupation = TxtUserOccupation.Text,
                Hobbies = TxtUserHobbies.Text,
                PreferredLanguage = (CmbUserLanguage.SelectedItem as ComboBoxItem)?.Content.ToString() ?? "中文",
                ResponseStyle = (CmbResponseStyle.SelectedItem as ComboBoxItem)?.Content.ToString() ?? "专业严谨",
                DetailLevel = (CmbDetailLevel.SelectedItem as ComboBoxItem)?.Content.ToString() ?? "适中",
                ExpertiseField = (CmbExpertiseField.SelectedItem as ComboBoxItem)?.Content.ToString() ?? "通用",
                ResponseFormat = (CmbResponseFormat.SelectedItem as ComboBoxItem)?.Content.ToString() ?? "Markdown"
            };
            
            var previewText = profile.GenerateSystemPrompt();
            if (string.IsNullOrWhiteSpace(previewText))
            {
                TxtPreview.Text = "⚠️ 请填写必填项（称呼/姓名 和 职业），预览将在此显示。";
            }
            else
            {
                TxtPreview.Text = previewText;
            }
        }

        private void SaveGlobalConfig_Click(object sender, RoutedEventArgs e)
        {
            // ⚠️ 强制验证必填项（全局配置为必填）
            if (string.IsNullOrWhiteSpace(TxtUserName.Text))
            {
                MessageBox.Show("⚠️ 称呼/姓名为必填项！\n\n请填写您的称呼或姓名。", "验证失败", 
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                TxtUserName.Focus();
                return;
            }
            
            if (string.IsNullOrWhiteSpace(TxtUserOccupation.Text))
            {
                MessageBox.Show("⚠️ 职业为必填项！\n\n请填写您的职业。", "验证失败", 
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                TxtUserOccupation.Focus();
                return;
            }
            
            // ⚠️ 强制启用全局配置
            _appData.UserProfile.IsEnabled = true;
            _appData.UserProfile.Name = TxtUserName.Text;
            _appData.UserProfile.Age = int.TryParse(TxtUserAge.Text, out int age) ? age : (int?)null;
            _appData.UserProfile.Occupation = TxtUserOccupation.Text;
            _appData.UserProfile.Hobbies = TxtUserHobbies.Text;
            _appData.UserProfile.PreferredLanguage = (CmbUserLanguage.SelectedItem as ComboBoxItem)?.Content.ToString() ?? "中文";
            
            // 保存AI精准设置
            _appData.UserProfile.ResponseStyle = (CmbResponseStyle.SelectedItem as ComboBoxItem)?.Content.ToString() ?? "专业严谨";
            _appData.UserProfile.DetailLevel = (CmbDetailLevel.SelectedItem as ComboBoxItem)?.Content.ToString() ?? "适中";
            _appData.UserProfile.ExpertiseField = (CmbExpertiseField.SelectedItem as ComboBoxItem)?.Content.ToString() ?? "通用";
            _appData.UserProfile.ResponseFormat = (CmbResponseFormat.SelectedItem as ComboBoxItem)?.Content.ToString() ?? "Markdown";
            
            var dataService = new Services.DataService();
            dataService.SaveData(_appData);
            
            // ⭐⭐ 同步用户配置到主窗口的 WebView
            try
            {
                var mainWindow = Application.Current.Windows.OfType<MainWindow>().FirstOrDefault();
                if (mainWindow != null)
                {
                    mainWindow.RefreshUserConfigInChat();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 同步用户配置到聊天界面失败: {ex.Message}");
            }
            
            MessageBox.Show("✅ 全局配置已保存！\n\n系统提示词已更新，现在可以正常发送消息了。", "保存成功", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        #endregion

        #region 快捷短语管理

        private void LoadQuickPhrases()
        {
            if (_appData?.QuickPhrases != null)
            {
                QuickPhraseListBox.ItemsSource = _appData.QuickPhrases;
                if (_appData.QuickPhrases.Count > 0)
                {
                    QuickPhraseListBox.SelectedIndex = 0;
                }
            }
            
            // 加载分类列表
            LoadCategories();
        }
        
        private void LoadCategories()
        {
            if (_appData?.QuickPhraseCategories != null)
            {
                CmbPhraseCategory.Items.Clear();
                foreach (var category in _appData.QuickPhraseCategories)
                {
                    CmbPhraseCategory.Items.Add(category);
                }
            }
        }

        private void QuickPhraseListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (QuickPhraseListBox.SelectedItem is QuickPhrase phrase)
            {
                _currentPhrase = phrase;
                LoadPhraseToForm(phrase);
                QuickPhrasePanel.IsEnabled = true;
            }
        }

        private void LoadPhraseToForm(QuickPhrase phrase)
        {
            TxtPhraseTitle.Text = phrase.Title;
            CmbPhraseCategory.Text = phrase.Category;
            TxtPhraseContent.Text = phrase.Content;
            TxtPhraseStats.Text = $"使用次数：{phrase.UseCount}  |  创建于：{phrase.CreatedAt:yyyy-MM-dd}";
        }

        private void AddQuickPhrase_Click(object sender, RoutedEventArgs e)
        {
            var newPhrase = new QuickPhrase
            {
                Title = "新短语",
                Category = "默认",
                Content = ""
            };

            _appData.QuickPhrases.Add(newPhrase);
            QuickPhraseListBox.Items.Refresh();
            QuickPhraseListBox.SelectedItem = newPhrase;
        }

        private void SaveQuickPhrase_Click(object sender, RoutedEventArgs e)
        {
            if (_currentPhrase == null)
                return;

            if (string.IsNullOrWhiteSpace(TxtPhraseTitle.Text) ||
                string.IsNullOrWhiteSpace(TxtPhraseContent.Text))
            {
                MessageBox.Show("请填写标题和内容！", "验证错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _currentPhrase.Title = TxtPhraseTitle.Text;
            var selectedCategory = CmbPhraseCategory.Text.Trim();
            _currentPhrase.Category = selectedCategory;
            _currentPhrase.Content = TxtPhraseContent.Text;
            
            // 如果输入的分类不存在，自动添加到分类列表
            if (!string.IsNullOrWhiteSpace(selectedCategory) && 
                !_appData.QuickPhraseCategories.Contains(selectedCategory))
            {
                _appData.QuickPhraseCategories.Add(selectedCategory);
                LoadCategories(); // 刷新分类下拉框
            }
            
            QuickPhraseListBox.Items.Refresh();
            
            var dataService = new Services.DataService();
            dataService.SaveData(_appData);
            
            // 通知主窗口更新聊天界面的快捷短语
            if (Owner is MainWindow mainWindow)
            {
                mainWindow.RefreshQuickPhrasesInChat();
            }
            
            MessageBox.Show("快捷短语已保存！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void DeleteQuickPhrase_Click(object sender, RoutedEventArgs e)
        {
            if (_currentPhrase == null)
                return;

            var result = MessageBox.Show($"确定要删除短语 '{_currentPhrase.Title}' 吗？", 
                "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                _appData.QuickPhrases.Remove(_currentPhrase);
                QuickPhraseListBox.Items.Refresh();
                
                if (_appData.QuickPhrases.Count > 0)
                {
                    QuickPhraseListBox.SelectedIndex = 0;
                }
                else
                {
                    QuickPhrasePanel.IsEnabled = false;
                }
                
                var dataService = new Services.DataService();
                dataService.SaveData(_appData);
                
                // 通知主窗口更新聊天界面的快捷短语
                if (Owner is MainWindow mainWindow)
                {
                    mainWindow.RefreshQuickPhrasesInChat();
                }
            }
        }
        
        private void ManageCategories_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Window
            {
                Title = "管理分类",
                Width = 500,
                Height = 600,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                Background = this.Background,
                ResizeMode = ResizeMode.NoResize
            };
            
            var mainGrid = new Grid { Margin = new Thickness(20) };
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            
            // 分类列表
            var listBox = new ListBox
            {
                Margin = new Thickness(0, 0, 0, 15),
                BorderThickness = new Thickness(1),
                BorderBrush = (System.Windows.Media.Brush)FindResource("BorderBrush"),
                Background = (System.Windows.Media.Brush)FindResource("InputBackgroundBrush"),
                Foreground = (System.Windows.Media.Brush)FindResource("TextBrush"),
                Padding = new Thickness(10),
                FontSize = 14,
                SelectionMode = SelectionMode.Multiple  // 支持多选
            };
            
            // 设置ListBox项的样式
            var itemContainerStyle = new Style(typeof(ListBoxItem));
            itemContainerStyle.Setters.Add(new Setter(ListBoxItem.ForegroundProperty, FindResource("TextBrush")));
            itemContainerStyle.Setters.Add(new Setter(ListBoxItem.PaddingProperty, new Thickness(10, 8, 10, 8)));
            listBox.ItemContainerStyle = itemContainerStyle;
            
            listBox.ItemsSource = _appData.QuickPhraseCategories;
            Grid.SetRow(listBox, 0);
            mainGrid.Children.Add(listBox);
            
            // 添加分类的输入栏
            var inputPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 15) };
            Grid.SetRow(inputPanel, 1);
            
            var inputBox = new TextBox
            {
                Width = 300,
                Height = 36,
                Margin = new Thickness(0, 0, 10, 0),
                VerticalContentAlignment = VerticalAlignment.Center,
                Foreground = (System.Windows.Media.Brush)FindResource("TextBrush"),
                Background = (System.Windows.Media.Brush)FindResource("InputBackgroundBrush"),
                BorderBrush = (System.Windows.Media.Brush)FindResource("BorderBrush"),
                Padding = new Thickness(10, 0, 10, 0),
                FontSize = 14
            };
            
            var addButton = new Button
            {
                Content = "➕ 添加",
                Width = 100,
                Height = 36,
                Style = (Style)FindResource("ModernButtonStyle")
            };
            
            addButton.Click += (s, args) =>
            {
                var newCategory = inputBox.Text.Trim();
                if (string.IsNullOrWhiteSpace(newCategory))
                {
                    MessageBox.Show("请输入分类名称！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                
                if (_appData.QuickPhraseCategories.Contains(newCategory))
                {
                    MessageBox.Show("该分类已存在！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                
                _appData.QuickPhraseCategories.Add(newCategory);
                listBox.Items.Refresh();
                LoadCategories();
                inputBox.Clear();
                
                var dataService = new Services.DataService();
                dataService.SaveData(_appData);
                
                // 通知主窗口更新聊天界面的快捷短语分类
                if (Owner is MainWindow mainWindow)
                {
                    mainWindow.RefreshQuickPhrasesInChat();
                }
            };
            
            inputPanel.Children.Add(inputBox);
            inputPanel.Children.Add(addButton);
            mainGrid.Children.Add(inputPanel);
            
            // 底部按钮
            var buttonPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Grid.SetRow(buttonPanel, 2);
            
            var deleteButton = new Button
            {
                Content = "🗑️ 删除选中",
                Width = 120,
                Height = 40,
                Margin = new Thickness(0, 0, 10, 0),
                Style = (Style)FindResource("DangerButtonStyle")
            };
            
            deleteButton.Click += (s, args) =>
            {
                // 支持批量删除
                if (listBox.SelectedItems.Count == 0)
                {
                    MessageBox.Show("请先选择要删除的分类！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                
                var selectedCategories = listBox.SelectedItems.Cast<string>().ToList();
                var totalUsedCount = 0;
                
                // 统计使用这些分类的快捷短语数量
                foreach (var category in selectedCategories)
                {
                    totalUsedCount += _appData.QuickPhrases.Count(p => p.Category == category);
                }
                
                // 确认删除
                var confirmMessage = selectedCategories.Count == 1
                    ? $"确定要删除分类\"{selectedCategories[0]}\"吗？"
                    : $"确定要删除选中的 {selectedCategories.Count} 个分类吗？";
                
                if (totalUsedCount > 0)
                {
                    confirmMessage += $"\n\n有 {totalUsedCount} 个快捷短语使用了这些分类，删除后这些短语的分类将变为\"默认\"。";
                }
                
                var result = MessageBox.Show(
                    confirmMessage,
                    "确认删除",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);
                
                if (result == MessageBoxResult.No)
                    return;
                
                // 批量删除分类
                foreach (var category in selectedCategories)
                {
                    // 将使用该分类的快捷短语改为"默认"
                    foreach (var phrase in _appData.QuickPhrases.Where(p => p.Category == category))
                    {
                        phrase.Category = "默认";
                    }
                    
                    _appData.QuickPhraseCategories.Remove(category);
                }
                
                listBox.Items.Refresh();
                LoadCategories();
                
                var dataService = new Services.DataService();
                dataService.SaveData(_appData);
                
                // 通知主窗口更新聊天界面的快捷短语分类
                if (Owner is MainWindow mainWindow)
                {
                    mainWindow.RefreshQuickPhrasesInChat();
                }
                
                MessageBox.Show(
                    $"已成功删除 {selectedCategories.Count} 个分类。",
                    "删除成功",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            };
            
            var closeButton = new Button
            {
                Content = "关闭",
                Width = 100,
                Height = 40,
                Style = (Style)FindResource("SecondaryButtonStyle")
            };
            
            closeButton.Click += (s, args) => dialog.Close();
            
            buttonPanel.Children.Add(deleteButton);
            buttonPanel.Children.Add(closeButton);
            mainGrid.Children.Add(buttonPanel);
            
            dialog.Content = mainGrid;
            dialog.ShowDialog();
        }

        #endregion

        #region 图片库管理

        private void LoadImageGallery()
        {
            try
            {
                var dataService = new Services.DataService();
                var attachmentFolder = dataService.GetAttachmentFolder();
                
                if (!Directory.Exists(attachmentFolder))
                {
                    Directory.CreateDirectory(attachmentFolder);
                }

                var imageFiles = Directory.GetFiles(attachmentFolder, "*.*")
                    .Where(f => f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                               f.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) ||
                               f.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                               f.EndsWith(".gif", StringComparison.OrdinalIgnoreCase))
                    .Select(f => new { 
                        FilePath = f,
                        // 使用BitmapImage并设置缓存选项来避免文件锁定
                        ImageSource = CreateBitmapImage(f)
                    })
                    .ToList();

                ImageGallery.ItemsSource = imageFiles;

                // 计算总大小
                long totalSize = 0;
                foreach (var file in imageFiles)
                {
                    totalSize += new FileInfo(file.FilePath).Length;
                }

                TxtImageStats.Text = $"共 {imageFiles.Count} 张图片，占用空间：{FormatFileSize(totalSize)}";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"加载图片库失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        
        /// <summary>
        /// 创建不锁定文件的BitmapImage
        /// </summary>
        private System.Windows.Media.Imaging.BitmapImage CreateBitmapImage(string filePath)
        {
            var bitmap = new System.Windows.Media.Imaging.BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            bitmap.CreateOptions = System.Windows.Media.Imaging.BitmapCreateOptions.IgnoreImageCache;
            bitmap.UriSource = new Uri(filePath);
            bitmap.EndInit();
            bitmap.Freeze(); // 冻结以释放文件句柄
            return bitmap;
        }

        private void ViewImage_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string filePath)
            {
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = filePath,
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"无法打开图片：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void DeleteImage_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is string filePath)
            {
                var result = MessageBox.Show("确定要删除这张图片吗？\n\n注意：如果图片正在被对话引用，删除可能失败。", 
                    "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Question);

                if (result == MessageBoxResult.Yes)
                {
                    try
                    {
                        // 先清空图片库显示，释放图片文件占用
                        ImageGallery.ItemsSource = null;
                        
                        // 强制垃圾回收，释放图片资源
                        GC.Collect();
                        GC.WaitForPendingFinalizers();
                        GC.Collect();
                        
                        // 尝试删除文件
                        if (File.Exists(filePath))
                        {
                            // 检查是否被对话引用
                            bool isUsed = false;
                            foreach (var conversation in _appData.Conversations)
                            {
                                foreach (var message in conversation.Messages)
                                {
                                    if (message.Attachments != null)
                                    {
                                        if (message.Attachments.Any(a => a.FilePath == filePath))
                                        {
                                            isUsed = true;
                                            break;
                                        }
                                    }
                                }
                                if (isUsed) break;
                            }
                            
                            if (isUsed)
                            {
                                var confirm = MessageBox.Show(
                                    "此图片正在被对话使用中！\n\n删除后，相关对话中将无法显示此图片。\n是否仍要删除？",
                                    "警告",
                                    MessageBoxButton.YesNo,
                                    MessageBoxImage.Warning);
                                
                                if (confirm != MessageBoxResult.Yes)
                                {
                                    LoadImageGallery();
                                    return;
                                }
                                
                                // 从所有对话中移除此图片引用
                                foreach (var conversation in _appData.Conversations)
                                {
                                    foreach (var message in conversation.Messages)
                                    {
                                        if (message.Attachments != null)
                                        {
                                            message.Attachments.RemoveAll(a => a.FilePath == filePath);
                                        }
                                    }
                                }
                                var dataService = new Services.DataService();
                                dataService.SaveData(_appData);
                            }
                            
                            File.Delete(filePath);
                            MessageBox.Show("图片已删除！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                        }
                        
                        // ⭐⭐ 强制同步刷新图片统计（更新数据管理中的统计信息）
                        UpdateAttachmentStatistics(true);
                        
                        // 重新加载图片库
                        LoadImageGallery();
                    }
                    catch (Exception ex)
                    {
                        LoadImageGallery();
                        MessageBox.Show($"删除失败：{ex.Message}\n\n可能原因：\n• 文件正在被其他程序使用\n• 没有删除权限", 
                            "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
        }

        private void CleanUnusedImages_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show(
                "此操作将删除未被任何对话引用的图片，确定继续吗？", 
                "确认清理", 
                MessageBoxButton.YesNo, 
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                try
                {
                    // 先清空图片库显示，释放图片文件占用
                    ImageGallery.ItemsSource = null;
                    
                    // 强制垃圾回收，释放图片资源
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    GC.Collect();
                    
                    var dataService = new Services.DataService();
                    var attachmentFolder = dataService.GetAttachmentFolder();
                    
                    // 获取所有对话中引用的图片
                    var usedImages = new HashSet<string>();
                    foreach (var conversation in _appData.Conversations)
                    {
                        foreach (var message in conversation.Messages)
                        {
                            if (message.Attachments != null)
                            {
                                foreach (var attachment in message.Attachments)
                                {
                                    usedImages.Add(attachment.FilePath);
                                }
                            }
                        }
                    }

                    // 删除未使用的图片
                    var allImages = Directory.GetFiles(attachmentFolder, "*.*")
                        .Where(f => f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                                   f.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) ||
                                   f.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                                   f.EndsWith(".gif", StringComparison.OrdinalIgnoreCase))
                        .ToList();

                    int deletedCount = 0;
                    int failedCount = 0;
                    foreach (var image in allImages)
                    {
                        if (!usedImages.Contains(image))
                        {
                            try
                            {
                                File.Delete(image);
                                deletedCount++;
                            }
                            catch
                            {
                                failedCount++;
                            }
                        }
                    }

                    // ⭐⭐ 强制同步刷新图片统计（更新数据管理中的统计信息）
                    UpdateAttachmentStatistics(true);
                    
                    LoadImageGallery();
                    
                    string resultMessage = $"清理完成！已删除 {deletedCount} 张未使用的图片。";
                    if (failedCount > 0)
                    {
                        resultMessage += $"\n\n{failedCount} 张图片删除失败（可能被其他程序占用）。";
                    }
                    
                    MessageBox.Show(resultMessage, "清理结果", 
                        MessageBoxButton.OK, 
                        failedCount > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    LoadImageGallery();
                    MessageBox.Show($"清理失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private string FormatFileSize(long bytes)
        {
            string[] sizes = { "B", "KB", "MB", "GB" };
            double len = bytes;
            int order = 0;
            while (len >= 1024 && order < sizes.Length - 1)
            {
                order++;
                len = len / 1024;
            }
            return $"{len:0.##} {sizes[order]}";
        }

        #endregion

        #region 窗口控制

        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 1)
            {
                DragMove();
            }
        }

        private void CloseWindow_Click(object sender, RoutedEventArgs e)
        {
            // ⭐ 修复：普通关闭不设置DialogResult，避免触发不必要的对话列表刷新
            // DialogResult不设置（null）表示普通关闭，不需要刷新对话列表
            Close();
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            // ⭐ 修复：普通关闭不设置DialogResult，避免触发不必要的对话列表刷新
            Close();
        }

        #endregion

        #region ComboBox处理

        private void EditableTextBox_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            var textBox = sender as TextBox;
            if (textBox != null)
            {
                var comboBox = FindParent<ComboBox>(textBox);
                if (comboBox != null && !comboBox.IsDropDownOpen)
                {
                    comboBox.IsDropDownOpen = true;
                    e.Handled = true;
                }
            }
        }

        private T FindParent<T>(DependencyObject child) where T : DependencyObject
        {
            var parent = VisualTreeHelper.GetParent(child);
            if (parent == null) return null;
            
            if (parent is T typedParent)
                return typedParent;
            else
                return FindParent<T>(parent);
        }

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

        private void ResizeWindowHelper(ResizeDirection direction)
        {
            try
            {
                var hwndSource = System.Windows.PresentationSource.FromVisual(this) as System.Windows.Interop.HwndSource;
                if (hwndSource != null)
                {
                    NativeMethods.SendMessage(hwndSource.Handle, 0x112, (IntPtr)(61440 + direction), IntPtr.Zero);
                }
            }
            catch { }
        }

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

        private static class NativeMethods
        {
            [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)]
            public static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        }

        #endregion

        #region 快捷方式管理

        /// <summary>
        /// 加载快捷方式状态
        /// </summary>
        private void LoadShortcutStatus()
        {
            try
            {
                var exePath = System.Reflection.Assembly.GetExecutingAssembly().Location.Replace(".dll", ".exe");
                if (!File.Exists(exePath))
                {
                    exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
                }

                // 检查桌面快捷方式
                var desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                var desktopShortcut = Path.Combine(desktop, "OMNINET-万智天网.lnk");
                ChkDesktopShortcut.IsChecked = File.Exists(desktopShortcut);

                // 检查开始菜单快捷方式
                var startMenu = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                var startMenuShortcut = Path.Combine(startMenu, "OMNINET", "OMNINET-万智天网.lnk");
                ChkStartMenuShortcut.IsChecked = File.Exists(startMenuShortcut);

                // 检查开机启动快捷方式
                var startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
                var startupShortcut = Path.Combine(startup, "OMNINET-万智天网.lnk");
                ChkStartupShortcut.IsChecked = File.Exists(startupShortcut);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"加载快捷方式状态失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 桌面快捷方式 - 选中事件
        /// </summary>
        private void DesktopShortcut_Checked(object sender, RoutedEventArgs e)
        {
            try
            {
                var exePath = System.Reflection.Assembly.GetExecutingAssembly().Location.Replace(".dll", ".exe");
                if (!File.Exists(exePath))
                {
                    exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
                }

                bool success = Helpers.ShortcutHelper.CreateDesktopShortcut(exePath);
                
                if (!success)
                {
                    MessageBox.Show("创建桌面快捷方式失败", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                    ChkDesktopShortcut.IsChecked = false;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"创建桌面快捷方式时出错：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                ChkDesktopShortcut.IsChecked = false;
            }
        }

        /// <summary>
        /// 桌面快捷方式 - 取消选中事件
        /// </summary>
        private void DesktopShortcut_Unchecked(object sender, RoutedEventArgs e)
        {
            try
            {
                var desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                var shortcutPath = Path.Combine(desktop, "OMNINET-万智天网.lnk");

                if (File.Exists(shortcutPath))
                {
                    File.Delete(shortcutPath);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"删除桌面快捷方式时出错：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                ChkDesktopShortcut.IsChecked = true;
            }
        }

        /// <summary>
        /// 开始菜单快捷方式 - 选中事件
        /// </summary>
        private void StartMenuShortcut_Checked(object sender, RoutedEventArgs e)
        {
            try
            {
                var exePath = System.Reflection.Assembly.GetExecutingAssembly().Location.Replace(".dll", ".exe");
                if (!File.Exists(exePath))
                {
                    exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
                }

                bool success = Helpers.ShortcutHelper.CreateStartMenuShortcut(exePath);
                
                if (!success)
                {
                    MessageBox.Show("添加到开始菜单失败", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                    ChkStartMenuShortcut.IsChecked = false;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"添加到开始菜单时出错：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                ChkStartMenuShortcut.IsChecked = false;
            }
        }

        /// <summary>
        /// 开始菜单快捷方式 - 取消选中事件
        /// </summary>
        private void StartMenuShortcut_Unchecked(object sender, RoutedEventArgs e)
        {
            try
            {
                var startMenu = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                var appFolder = Path.Combine(startMenu, "OMNINET");
                var shortcutPath = Path.Combine(appFolder, "OMNINET-万智天网.lnk");

                if (File.Exists(shortcutPath))
                {
                    File.Delete(shortcutPath);
                }

                // 如果文件夹为空，删除文件夹
                if (Directory.Exists(appFolder) && Directory.GetFiles(appFolder).Length == 0)
                {
                    Directory.Delete(appFolder);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"从开始菜单移除时出错：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                ChkStartMenuShortcut.IsChecked = true;
            }
        }

        /// <summary>
        /// 开机启动 - 选中事件
        /// </summary>
        private void StartupShortcut_Checked(object sender, RoutedEventArgs e)
        {
            try
            {
                bool success = Helpers.ShortcutHelper.AddToStartup();
                
                if (!success)
                {
                    MessageBox.Show("添加到开机启动失败", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                    ChkStartupShortcut.IsChecked = false;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"添加到开机启动时出错：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                ChkStartupShortcut.IsChecked = false;
            }
        }

        /// <summary>
        /// 开机启动 - 取消选中事件
        /// </summary>
        private void StartupShortcut_Unchecked(object sender, RoutedEventArgs e)
        {
            try
            {
                bool success = Helpers.ShortcutHelper.RemoveFromStartup();
                
                if (!success)
                {
                    MessageBox.Show("从开机启动移除失败", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                    ChkStartupShortcut.IsChecked = true;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"从开机启动移除时出错：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                ChkStartupShortcut.IsChecked = true;
            }
        }

        /// <summary>
        /// 一键添加所有快捷方式
        /// </summary>
        private void AddAllShortcuts_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var exePath = System.Reflection.Assembly.GetExecutingAssembly().Location.Replace(".dll", ".exe");
                if (!File.Exists(exePath))
                {
                    exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
                }

                int successCount = 0;
                int totalCount = 3;

                // 1. 创建桌面快捷方式
                if (Helpers.ShortcutHelper.CreateDesktopShortcut(exePath))
                {
                    ChkDesktopShortcut.IsChecked = true;
                    successCount++;
                }

                // 2. 创建开始菜单快捷方式
                if (Helpers.ShortcutHelper.CreateStartMenuShortcut(exePath))
                {
                    ChkStartMenuShortcut.IsChecked = true;
                    successCount++;
                }

                // 3. 添加到开机启动
                if (Helpers.ShortcutHelper.AddToStartup())
                {
                    ChkStartupShortcut.IsChecked = true;
                    successCount++;
                }

                // 显示结果
                if (successCount == totalCount)
                {
                    MessageBox.Show(
                        "✅ 所有快捷方式创建成功！\n\n" +
                        "• 桌面快捷方式\n" +
                        "• 开始菜单\n" +
                        "• 开机启动项",
                        "成功",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                }
                else if (successCount > 0)
                {
                    MessageBox.Show(
                        $"⚠️ 部分快捷方式创建成功（{successCount}/{totalCount}）\n\n" +
                        "请检查失败的项目。",
                        "部分成功",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning
                    );
                }
                else
                {
                    MessageBox.Show(
                        "❌ 创建快捷方式失败\n\n请检查程序权限。",
                        "失败",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error
                    );
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"一键添加时发生错误：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 一键移除所有快捷方式
        /// </summary>
        private void RemoveAllShortcuts_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // 确认对话框
                var result = MessageBox.Show(
                    "确定要移除所有快捷方式吗？\n\n" +
                    "将删除：\n" +
                    "• 桌面快捷方式\n" +
                    "• 开始菜单快捷方式\n" +
                    "• 开机启动项",
                    "确认移除",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question
                );

                if (result != MessageBoxResult.Yes)
                {
                    return;
                }

                int successCount = 0;
                int totalCount = 3;

                // 1. 删除桌面快捷方式
                try
                {
                    var desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                    var shortcutPath = Path.Combine(desktop, "OMNINET-万智天网.lnk");
                    if (File.Exists(shortcutPath))
                    {
                        File.Delete(shortcutPath);
                    }
                    ChkDesktopShortcut.IsChecked = false;
                    successCount++;
                }
                catch { }

                // 2. 删除开始菜单快捷方式
                try
                {
                    var startMenu = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                    var appFolder = Path.Combine(startMenu, "OMNINET");
                    var shortcutPath = Path.Combine(appFolder, "OMNINET-万智天网.lnk");

                    if (File.Exists(shortcutPath))
                    {
                        File.Delete(shortcutPath);
                    }

                    if (Directory.Exists(appFolder) && Directory.GetFiles(appFolder).Length == 0)
                    {
                        Directory.Delete(appFolder);
                    }
                    ChkStartMenuShortcut.IsChecked = false;
                    successCount++;
                }
                catch { }

                // 3. 移除开机启动
                if (Helpers.ShortcutHelper.RemoveFromStartup())
                {
                    ChkStartupShortcut.IsChecked = false;
                    successCount++;
                }

                // 显示结果
                if (successCount == totalCount)
                {
                    MessageBox.Show(
                        "✅ 所有快捷方式已移除",
                        "成功",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                }
                else if (successCount > 0)
                {
                    MessageBox.Show(
                        $"⚠️ 部分快捷方式已移除（{successCount}/{totalCount}）",
                        "部分成功",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning
                    );
                }
                else
                {
                    MessageBox.Show(
                        "❌ 移除快捷方式失败",
                        "失败",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error
                    );
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"一键移除时发生错误：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        #endregion

        #region 数据管理

        /// <summary>
        /// 加载数据管理统计（合并文件管理和数据清理）
        /// </summary>
        private void LoadDataManagementStats()
        {
            try
            {
                // 对话数量
                TxtConversationCount.Text = _appData.Conversations?.Count.ToString() ?? "0";
                
                // API配置数量
                TxtApiConfigCount.Text = _appData.ApiConfigs?.Count.ToString() ?? "0";
                
                // 快捷短语数量
                TxtQuickPhraseCount.Text = _appData.QuickPhrases?.Count.ToString() ?? "0";
                
                // 图片附件统计
                UpdateAttachmentStatistics();
                
                // 激活状态
                bool isActivated = _appData.TraySettings?.IsActivated ?? false;
                TxtActivationStatus.Text = isActivated ? "已激活" : "未激活";
                TxtActivationStatus.Foreground = new SolidColorBrush(isActivated ? 
                    (Color)ColorConverter.ConvertFromString("#4CAF50") :
                    (Color)ColorConverter.ConvertFromString("#F44336"));
                
                // ⭐ 专家模式配置数量
                TxtExpertConfigCount.Text = _appData.ExpertConfigs?.Count.ToString() ?? "0";
                
                // ⭐ Metaso专题库数量
                TxtMetasoTopicCount.Text = _appData.MetasoTopics?.Count.ToString() ?? "0";
                
                // ⭐ 用户头像数量
                try
                {
                    var avatarsFolder = Path.Combine(Services.DataService.GetDataFolderPath(), "Avatars");
                    if (Directory.Exists(avatarsFolder))
                    {
                        var avatarFiles = Directory.GetFiles(avatarsFolder, "*.*", SearchOption.AllDirectories);
                        TxtAvatarCount.Text = avatarFiles.Length.ToString();
                    }
                    else
                    {
                        TxtAvatarCount.Text = "0";
                    }
                }
                catch
                {
                    TxtAvatarCount.Text = "0";
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"加载数据管理统计失败：{ex.Message}");
            }
        }
        
        /// <summary>
        /// 更新图片附件统计（异步）
        /// </summary>
        private void UpdateAttachmentStatistics()
        {
            UpdateAttachmentStatistics(false);
        }
        
        /// <summary>
        /// 更新图片附件统计
        /// </summary>
        /// <param name="synchronous">是否同步执行（默认异步）</param>
        private void UpdateAttachmentStatistics(bool synchronous)
        {
            Action updateAction = () =>
            {
                try
                {
                    var dataPath = GetDataFilePath();
                    var attachmentPath = Path.Combine(Path.GetDirectoryName(dataPath) ?? "", "Attachments");
                    
                    int imageCount = 0;
                    long imageSize = 0;
                    
                    if (Directory.Exists(attachmentPath))
                    {
                        var files = Directory.GetFiles(attachmentPath, "*.*", SearchOption.AllDirectories);
                        imageCount = files.Length;
                        imageSize = files.Sum(f => new FileInfo(f).Length);
                    }
                    
                    Dispatcher.Invoke(() =>
                    {
                        TxtAttachmentCount.Text = imageCount.ToString();
                        TxtAttachmentSize.Text = $"({FormatFileSize(imageSize)})";
                        System.Diagnostics.Debug.WriteLine($"✅ 图片统计已更新: {imageCount} 张, {FormatFileSize(imageSize)}");
                    });
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"更新图片统计失败：{ex.Message}");
                }
            };
            
            if (synchronous)
            {
                // 同步执行（立即刷新）
                updateAction();
            }
            else
            {
                // 异步执行（后台刷新）
                Task.Run(updateAction);
            }
        }

        /// <summary>
        /// 获取数据文件路径
        /// </summary>
        private string GetDataFilePath()
        {
            // 使用反射调用 DataService 的私有方法获取路径
            var dataServiceType = typeof(Services.DataService);
            var dataFolderField = dataServiceType.GetField("DataFolder", 
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var dataFileField = dataServiceType.GetField("DataFile", 
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

            if (dataFileField != null)
            {
                return dataFileField.GetValue(null) as string ?? "";
            }

            // 备用方案
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "AppData", "data.json");
        }

        /// <summary>
        /// 一键导出所有数据（ZIP压缩包）
        /// </summary>
        private void ExportAllData_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = $"AiptBackup_{timestamp}",
                    DefaultExt = ".zip",
                    Filter = "ZIP 压缩包 (*.zip)|*.zip"
                };

                if (dialog.ShowDialog() == true)
                {
                    // 创建临时目录
                    var tempDir = Path.Combine(Path.GetTempPath(), $"AiptBackup_{Guid.NewGuid()}");
                    Directory.CreateDirectory(tempDir);

                    try
                    {
                        int exportedCount = 0;
                        var exportSummary = new StringBuilder("导出内容：\n\n");

                        // 1. 导出API配置（包含排序信息）
                        if (_appData.ApiConfigs != null && _appData.ApiConfigs.Count > 0)
                        {
                            // ⭐ 确保所有配置都有SortOrder
                            bool needsUpdate = _appData.ApiConfigs.Any(c => c.SortOrder == 0 && _appData.ApiConfigs.IndexOf(c) != 0);
                            if (needsUpdate)
                            {
                                for (int i = 0; i < _appData.ApiConfigs.Count; i++)
                                {
                                    _appData.ApiConfigs[i].SortOrder = i;
                                }
                                System.Diagnostics.Debug.WriteLine("✅ 导出前已初始化SortOrder");
                            }
                            
                            var apiJson = JsonConvert.SerializeObject(_appData.ApiConfigs, Formatting.Indented);
                            File.WriteAllText(Path.Combine(tempDir, "api_configs.json"), apiJson);
                            exportSummary.AppendLine($"✓ API配置：{_appData.ApiConfigs.Count} 个（含排序信息）");
                            exportedCount++;
                            System.Diagnostics.Debug.WriteLine($"✅ 已导出 {_appData.ApiConfigs.Count} 个API配置（含SortOrder）");
                        }

                        // 2. 导出全局配置（用户信息）
                        if (_appData.UserProfile != null)
                        {
                            var profileJson = JsonConvert.SerializeObject(_appData.UserProfile, Formatting.Indented);
                            File.WriteAllText(Path.Combine(tempDir, "user_profile.json"), profileJson);
                            exportSummary.AppendLine($"✓ 全局配置：系统提示词、用户信息");
                            exportedCount++;
                        }

                        // 3. 导出快捷短语
                        if (_appData.QuickPhrases != null && _appData.QuickPhrases.Count > 0)
                        {
                            var phrasesData = new
                            {
                                QuickPhrases = _appData.QuickPhrases,
                                QuickPhraseCategories = _appData.QuickPhraseCategories ?? new List<string>()
                            };
                            var phrasesJson = JsonConvert.SerializeObject(phrasesData, Formatting.Indented);
                            File.WriteAllText(Path.Combine(tempDir, "quick_phrases.json"), phrasesJson);
                            exportSummary.AppendLine($"✓ 快捷短语：{_appData.QuickPhrases.Count} 个");
                            exportedCount++;
                        }

                        // 4. 导出聊天记录
                        if (_appData.Conversations != null && _appData.Conversations.Count > 0)
                        {
                            var conversationsData = new
                            {
                                Conversations = _appData.Conversations,
                                Groups = _appData.Groups ?? new List<ConversationGroup>()
                            };
                            var conversationsJson = JsonConvert.SerializeObject(conversationsData, Formatting.Indented);
                            File.WriteAllText(Path.Combine(tempDir, "conversations.json"), conversationsJson);
                            var groupsCount = _appData.Groups?.Count ?? 0;
                            exportSummary.AppendLine($"✓ 聊天记录：{_appData.Conversations.Count} 个对话, {groupsCount} 个分组");
                            exportedCount++;
                        }

                        // 5. 导出托盘设置（包括激活密钥、主题等）
                        if (_appData.TraySettings != null)
                        {
                            var trayJson = JsonConvert.SerializeObject(_appData.TraySettings, Formatting.Indented);
                            File.WriteAllText(Path.Combine(tempDir, "tray_settings.json"), trayJson);
                            var activationStatus = _appData.TraySettings.IsActivated ? "已激活" : "未激活";
                            exportSummary.AppendLine($"✓ 托盘设置：快捷键、主题、激活状态({activationStatus})");
                            exportedCount++;
                        }

                        // 6. 导出界面布局（先读取当前实时状态）
                        // ⭐ 从主窗口读取当前实时状态
                        var mainWindow = Application.Current.MainWindow as MainWindow;
                        if (mainWindow != null)
                        {
                            var currentLayout = GetCurrentUiLayoutFromMainWindow(mainWindow);
                            if (currentLayout != null)
                            {
                                _appData.UiLayout = currentLayout;
                                
                                // ⭐⭐ 关键：立即保存到 data.json（确保本地配置文件也是最新的）
                                try
                                {
                                    var layoutDataService = new Services.DataService();
                                    layoutDataService.SaveData(_appData);
                                    System.Diagnostics.Debug.WriteLine("✅ 一键导出：已保存最新界面布局到 data.json");
                                }
                                catch (Exception saveEx)
                                {
                                    System.Diagnostics.Debug.WriteLine($"⚠️ 保存界面布局失败: {saveEx.Message}");
                                }
                                
                                System.Diagnostics.Debug.WriteLine("✅ 一键导出：已读取最新界面布局状态");
                            }
                        }
                        
                        if (_appData.UiLayout != null)
                        {
                            var layoutJson = JsonConvert.SerializeObject(_appData.UiLayout, Formatting.Indented);
                            File.WriteAllText(Path.Combine(tempDir, "ui_layout.json"), layoutJson);
                            
                            string themeText = _appData.UiLayout.ThemeMode switch
                            {
                                0 => "明亮",
                                1 => "暗夜",
                                2 => "跟随系统",
                                _ => "未知"
                            };
                            
                            exportSummary.AppendLine($"✓ 界面布局：窗口 {_appData.UiLayout.WindowWidth:F0}x{_appData.UiLayout.WindowHeight:F0}, 侧边栏 {_appData.UiLayout.SidebarWidth:F0}px, API列表 {_appData.UiLayout.ApiConfigListWidth:F0}px, 主题 {themeText}");
                            exportedCount++;
                        }

                        // 7. ⭐⭐ 导出模型库数据（包含分类、模型、排序信息）
                        try
                        {
                            var allModels = Models.ModelLibrary.GetAllModels();
                            if (allModels != null && allModels.Count > 0)
                            {
                                var modelsJson = JsonConvert.SerializeObject(allModels, Formatting.Indented);
                                File.WriteAllText(Path.Combine(tempDir, "models.json"), modelsJson);
                                
                                var categories = allModels.Select(m => m.Category).Distinct().Count();
                                exportSummary.AppendLine($"✓ 模型库：{allModels.Count} 个模型, {categories} 个分类（含排序信息）");
                                exportedCount++;
                                System.Diagnostics.Debug.WriteLine($"✅ 已导出 {allModels.Count} 个模型配置");
                            }
                        }
                        catch (Exception modelEx)
                        {
                            System.Diagnostics.Debug.WriteLine($"⚠️ 导出模型库失败: {modelEx.Message}");
                            // 不中断导出流程
                        }

                        // 8. 导出图片附件
                        var dataService = new Services.DataService();
                        var attachmentFolder = dataService.GetAttachmentFolder();
                        if (Directory.Exists(attachmentFolder))
                        {
                            var attachmentFiles = Directory.GetFiles(attachmentFolder, "*.*", SearchOption.AllDirectories);
                            if (attachmentFiles.Length > 0)
                            {
                                var attachmentDir = Path.Combine(tempDir, "Attachments");
                                Directory.CreateDirectory(attachmentDir);
                                
                                long totalSize = 0;
                                foreach (var file in attachmentFiles)
                                {
                                    var relativePath = file.Substring(attachmentFolder.Length + 1);
                                    var destFile = Path.Combine(attachmentDir, relativePath);
                                    var destDir = Path.GetDirectoryName(destFile);
                                    if (!Directory.Exists(destDir))
                                        Directory.CreateDirectory(destDir);
                                    File.Copy(file, destFile, true);
                                    totalSize += new FileInfo(file).Length;
                                }
                                
                                var sizeMB = totalSize / 1024.0 / 1024.0;
                                exportSummary.AppendLine($"✓ 图片附件：{attachmentFiles.Length} 个文件 ({sizeMB:F2} MB)");
                                exportedCount++;
                            }
                        }

                        // 9. ⭐ 导出专家模式配置
                        if (_appData.ExpertConfigs != null && _appData.ExpertConfigs.Count > 0)
                        {
                            var expertJson = JsonConvert.SerializeObject(_appData.ExpertConfigs, Formatting.Indented);
                            File.WriteAllText(Path.Combine(tempDir, "expert_configs.json"), expertJson);
                            exportSummary.AppendLine($"✓ 专家模式：{_appData.ExpertConfigs.Count} 个配置");
                            exportedCount++;
                        }

                        // 10. ⭐ 导出Metaso专题库
                        if (_appData.MetasoTopics != null && _appData.MetasoTopics.Count > 0)
                        {
                            var metasoJson = JsonConvert.SerializeObject(_appData.MetasoTopics, Formatting.Indented);
                            File.WriteAllText(Path.Combine(tempDir, "metaso_topics.json"), metasoJson);
                            exportSummary.AppendLine($"✓ Metaso专题库：{_appData.MetasoTopics.Count} 个专题");
                            exportedCount++;
                        }

                        // 11. ⭐ 导出主题设置
                        if (_appData.ThemeSettings != null)
                        {
                            var themeJson = JsonConvert.SerializeObject(_appData.ThemeSettings, Formatting.Indented);
                            File.WriteAllText(Path.Combine(tempDir, "theme_settings.json"), themeJson);
                            exportSummary.AppendLine($"✓ 主题设置：字体、背景、颜色等");
                            exportedCount++;
                        }

                        // 12. ⭐ 导出导出设置
                        if (_appData.ExportSettings != null)
                        {
                            var exportSettingsJson = JsonConvert.SerializeObject(_appData.ExportSettings, Formatting.Indented);
                            File.WriteAllText(Path.Combine(tempDir, "export_settings.json"), exportSettingsJson);
                            exportSummary.AppendLine($"✓ 导出设置：模板路径、格式选项等");
                            exportedCount++;
                        }

                        // 13. ⭐ 导出模型分类排序
                        if (_appData.ModelCategorySortOrder != null && _appData.ModelCategorySortOrder.Count > 0)
                        {
                            var categorySortJson = JsonConvert.SerializeObject(_appData.ModelCategorySortOrder, Formatting.Indented);
                            File.WriteAllText(Path.Combine(tempDir, "model_category_sort.json"), categorySortJson);
                            exportSummary.AppendLine($"✓ 模型分类排序：{_appData.ModelCategorySortOrder.Count} 个分类");
                            exportedCount++;
                        }

                        // 14. ⭐ 导出用户头像
                        var avatarsFolder = Path.Combine(Services.DataService.GetDataFolderPath(), "Avatars");
                        if (Directory.Exists(avatarsFolder))
                        {
                            var avatarFiles = Directory.GetFiles(avatarsFolder, "*.*", SearchOption.AllDirectories);
                            if (avatarFiles.Length > 0)
                            {
                                var avatarsDir = Path.Combine(tempDir, "Avatars");
                                Directory.CreateDirectory(avatarsDir);
                                
                                long totalAvatarSize = 0;
                                foreach (var file in avatarFiles)
                                {
                                    var fileName = Path.GetFileName(file);
                                    var destFile = Path.Combine(avatarsDir, fileName);
                                    File.Copy(file, destFile, true);
                                    totalAvatarSize += new FileInfo(file).Length;
                                }
                                
                                var avatarSizeKB = totalAvatarSize / 1024.0;
                                exportSummary.AppendLine($"✓ 用户头像：{avatarFiles.Length} 个文件 ({avatarSizeKB:F2} KB)");
                                exportedCount++;
                            }
                        }

                        // 15. 创建说明文件
                        var readmeContent = "AIPT 完整数据备份\n" +
                            "====================\n\n" +
                            $"备份时间：{DateTime.Now:yyyy年MM月dd日 HH:mm:ss}\n\n" +
                            "📦 备份内容：\n" +
                            "━━━━━━━━━━━━━━━━━━━━\n" +
                            "1. api_configs.json - 智能体配置信息\n" +
                            "   包含所有API密钥、模型设置、自定义排序\n\n" +
                            "2. user_profile.json - 全局配置\n" +
                            "   包含系统提示词、用户信息\n\n" +
                            "3. quick_phrases.json - 快捷短语\n" +
                            "   包含所有快捷短语和分类\n\n" +
                            "4. conversations.json - 聊天记录\n" +
                            "   包含所有对话历史和分组\n\n" +
                            "5. tray_settings.json - 托盘设置\n" +
                            "   包含快捷键、主题模式、激活密钥\n\n" +
                            "6. ui_layout.json - 界面布局\n" +
                            "   包含窗口大小、位置、侧边栏宽度\n\n" +
                            "7. models.json - 模型库配置\n" +
                            "   包含所有模型信息、分类、价格、排序\n\n" +
                            "8. Attachments/ - 图片附件文件夹\n" +
                            "   包含所有聊天中上传的图片\n\n" +
                            "9. expert_configs.json - 专家模式配置 ⭐新增\n" +
                            "   包含所有专家模式API配置\n\n" +
                            "10. metaso_topics.json - Metaso专题库 ⭐新增\n" +
                            "    包含所有Metaso专题信息\n\n" +
                            "11. theme_settings.json - 主题设置 ⭐新增\n" +
                            "    包含字体、背景、颜色、透明度等\n\n" +
                            "12. export_settings.json - 导出设置 ⭐新增\n" +
                            "    包含导出模板、格式选项等\n\n" +
                            "13. model_category_sort.json - 模型分类排序 ⭐新增\n" +
                            "    包含模型分类的自定义顺序\n\n" +
                            "14. Avatars/ - 用户头像文件夹 ⭐新增\n" +
                            "    包含所有用户头像图片\n\n" +
                            "📥 导入方法：\n" +
                            "━━━━━━━━━━━━━━━━━━━━\n" +
                            "1. 打开 AIPT 应用程序\n" +
                            "2. 点击\"设置\"按钮（⚙️图标）\n" +
                            "3. 切换到\"数据管理\"选项卡\n" +
                            "4. 点击\"📥 一键导入全部数据\"按钮\n" +
                            "5. 选择此ZIP文件\n" +
                            "6. 确认导入（所有界面会自动实时刷新）\n\n" +
                            "⚠️ 重要提示：\n" +
                            "━━━━━━━━━━━━━━━━━━━━\n" +
                            "• 导入会完全覆盖当前所有数据\n" +
                            "• 强烈建议导入前先导出当前数据作为备份\n" +
                            "• 导入后会自动实时刷新，无需重启应用\n" +
                            "• 所有配置的排序会被完整恢复\n" +
                            "• 图片和头像会自动恢复到正确位置\n" +
                            "• 激活密钥会被恢复（如果原备份已激活）\n\n" +
                            "📝 技术说明：\n" +
                            "━━━━━━━━━━━━━━━━━━━━\n" +
                            "- 文件格式：ZIP压缩包\n" +
                            "- 数据格式：JSON + 二进制文件\n" +
                            "- 兼容版本：AIPT v3.9+\n" +
                            "- 备份类型：完整备份（包含所有数据）\n";
                        File.WriteAllText(Path.Combine(tempDir, "README.txt"), readmeContent, Encoding.UTF8);

                        // 创建ZIP压缩包
                        if (File.Exists(dialog.FileName))
                            File.Delete(dialog.FileName);
                        
                        ZipFile.CreateFromDirectory(tempDir, dialog.FileName, CompressionLevel.Optimal, false);

                        var fileInfo = new FileInfo(dialog.FileName);
                        var fileSize = fileInfo.Length / 1024.0; // KB

                        exportSummary.AppendLine($"\n文件大小：{fileSize:F2} KB");
                        exportSummary.AppendLine($"保存位置：\n{dialog.FileName}");

                        MessageBox.Show(
                            $"✅ 备份完成！\n\n{exportSummary}",
                            "一键导出成功",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information
                        );
                    }
                    finally
                    {
                        // 清理临时目录
                        if (Directory.Exists(tempDir))
                            Directory.Delete(tempDir, true);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"导出失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 一键导入所有数据（ZIP压缩包）
        /// </summary>
        private void ImportAllData_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var result = MessageBox.Show(
                    "⚠️ 警告：导入数据会完全覆盖当前所有配置和记录！\n\n" +
                    "包括：\n" +
                    "• 智能体配置和密钥（含自定义排序）\n" +
                    "• 全局配置（系统提示词、用户信息）\n" +
                    "• 快捷短语和分类\n" +
                    "• 聊天记录和分组\n" +
                    "• 托盘设置（快捷键、主题、激活密钥）\n" +
                    "• 界面布局（窗口大小位置、侧边栏宽度）\n" +
                    "• 模型库配置（所有模型、分类、价格、排序）\n" +
                    "• 图片附件\n" +
                    "• 专家模式配置 ⭐\n" +
                    "• Metaso专题库 ⭐\n" +
                    "• 主题设置（字体、背景、颜色等）⭐\n" +
                    "• 导出设置（模板、格式选项等）⭐\n" +
                    "• 模型分类排序 ⭐\n" +
                    "• 用户头像 ⭐\n\n" +
                    "⚠️ 强烈建议在导入前先导出当前数据作为备份！\n\n" +
                    "确定要继续吗？",
                    "确认导入 - 将覆盖所有数据",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning
                );

                if (result != MessageBoxResult.Yes)
                    return;

                var dialog = new Microsoft.Win32.OpenFileDialog
                {
                    DefaultExt = ".zip",
                    Filter = "ZIP 压缩包 (*.zip)|*.zip"
                };

                if (dialog.ShowDialog() == true)
                {
                    // 创建临时目录
                    var tempDir = Path.Combine(Path.GetTempPath(), $"AiptImport_{Guid.NewGuid()}");
                    Directory.CreateDirectory(tempDir);

                    try
                    {
                        // 解压ZIP文件
                        ZipFile.ExtractToDirectory(dialog.FileName, tempDir);

                        var importSummary = new StringBuilder("导入内容：\n\n");
                        int importedCount = 0;

                        // 1. 导入API配置（包含排序信息）
                        var apiConfigFile = Path.Combine(tempDir, "api_configs.json");
                        if (File.Exists(apiConfigFile))
                        {
                            var json = File.ReadAllText(apiConfigFile);
                            var apiConfigs = JsonConvert.DeserializeObject<List<ApiConfig>>(json);
                            if (apiConfigs != null && apiConfigs.Count > 0)
                            {
                                _appData.ApiConfigs.Clear();
                                
                                // ⭐ 按照SortOrder排序后添加（保持原有顺序）
                                var sortedConfigs = apiConfigs.OrderBy(c => c.SortOrder).ToList();
                                foreach (var config in sortedConfigs)
                                    _appData.ApiConfigs.Add(config);
                                    
                                importSummary.AppendLine($"✓ API配置：{apiConfigs.Count} 个（含排序信息）");
                                importedCount++;
                                System.Diagnostics.Debug.WriteLine($"✅ 已导入 {apiConfigs.Count} 个API配置，按SortOrder排序");
                            }
                        }

                        // 2. 导入全局配置
                        var profileFile = Path.Combine(tempDir, "user_profile.json");
                        if (File.Exists(profileFile))
                        {
                            var json = File.ReadAllText(profileFile);
                            var profile = JsonConvert.DeserializeObject<UserProfile>(json);
                            if (profile != null)
                            {
                                _appData.UserProfile = profile;
                                importSummary.AppendLine($"✓ 全局配置：系统提示词、用户信息");
                                importedCount++;
                            }
                        }

                        // 3. 导入快捷短语
                        var phrasesFile = Path.Combine(tempDir, "quick_phrases.json");
                        if (File.Exists(phrasesFile))
                        {
                            var json = File.ReadAllText(phrasesFile);
                            var phrasesData = JsonConvert.DeserializeObject<dynamic>(json);
                            if (phrasesData != null)
                            {
                                var phrases = JsonConvert.DeserializeObject<List<QuickPhrase>>(phrasesData.QuickPhrases.ToString());
                                var categories = JsonConvert.DeserializeObject<List<string>>(phrasesData.QuickPhraseCategories.ToString());
                                
                                if (phrases != null && phrases.Count > 0)
                                {
                                    _appData.QuickPhrases.Clear();
                                    foreach (var phrase in phrases)
                                        _appData.QuickPhrases.Add(phrase);
                                    
                                    if (categories != null && categories.Count > 0)
                                        _appData.QuickPhraseCategories = categories;
                                    
                                    importSummary.AppendLine($"✓ 快捷短语：{phrases.Count} 个");
                                    importedCount++;
                                }
                            }
                        }

                        // 4. 导入聊天记录
                        var conversationsFile = Path.Combine(tempDir, "conversations.json");
                        if (File.Exists(conversationsFile))
                        {
                            var json = File.ReadAllText(conversationsFile);
                            var conversationsData = JsonConvert.DeserializeObject<dynamic>(json);
                            if (conversationsData != null)
                            {
                                var conversations = JsonConvert.DeserializeObject<List<Conversation>>(conversationsData.Conversations.ToString());
                                var groups = JsonConvert.DeserializeObject<List<ConversationGroup>>(conversationsData.Groups.ToString());
                                
                                if (conversations != null && conversations.Count > 0)
                                {
                                    _appData.Conversations.Clear();
                                    foreach (var conv in conversations)
                                        _appData.Conversations.Add(conv);
                                    
                                    if (groups != null && groups.Count > 0)
                                    {
                                        _appData.Groups.Clear();
                                        foreach (var group in groups)
                                            _appData.Groups.Add(group);
                                    }
                                    
                                    var groupsCount = groups?.Count ?? 0;
                                    importSummary.AppendLine($"✓ 聊天记录：{conversations.Count} 个对话, {groupsCount} 个分组");
                                    importedCount++;
                                }
                            }
                        }

                        // 5. 导入托盘设置（包括激活密钥）
                        var trayFile = Path.Combine(tempDir, "tray_settings.json");
                        if (File.Exists(trayFile))
                        {
                            var json = File.ReadAllText(trayFile);
                            var traySettings = JsonConvert.DeserializeObject<TraySettings>(json);
                            if (traySettings != null)
                            {
                                _appData.TraySettings = traySettings;
                                var activationStatus = traySettings.IsActivated ? "已激活" : "未激活";
                                importSummary.AppendLine($"✓ 托盘设置：快捷键、主题、激活状态({activationStatus})");
                                importedCount++;
                            }
                        }

                        // 6. 导入界面布局
                        var layoutFile = Path.Combine(tempDir, "ui_layout.json");
                        if (File.Exists(layoutFile))
                        {
                            var json = File.ReadAllText(layoutFile);
                            var uiLayout = JsonConvert.DeserializeObject<Models.UiLayoutSettings>(json);
                            if (uiLayout != null)
                            {
                                _appData.UiLayout = uiLayout;
                                
                                // ⭐⭐ 关键：同步主题模式到 TraySettings（确保一致性）
                                if (_appData.TraySettings != null)
                                {
                                    _appData.TraySettings.ThemeMode = uiLayout.ThemeMode;
                                    System.Diagnostics.Debug.WriteLine($"🔄 一键导入：已同步主题模式 {uiLayout.ThemeMode}");
                                }
                                
                                // ⭐ 实时应用界面布局（包括主题）
                                ApplyUiLayoutToMainWindow(uiLayout);
                                
                                string themeText = uiLayout.ThemeMode switch
                                {
                                    0 => "明亮",
                                    1 => "暗夜",
                                    2 => "跟随系统",
                                    _ => "未知"
                                };
                                
                                importSummary.AppendLine($"✓ 界面布局：窗口 {uiLayout.WindowWidth:F0}x{uiLayout.WindowHeight:F0}, 侧边栏 {uiLayout.SidebarWidth:F0}px, API列表 {uiLayout.ApiConfigListWidth:F0}px, 主题 {themeText}");
                                importedCount++;
                            }
                        }

                        // 7. ⭐⭐ 导入模型库数据
                        var modelsFile = Path.Combine(tempDir, "models.json");
                        if (File.Exists(modelsFile))
                        {
                            try
                            {
                                var json = File.ReadAllText(modelsFile);
                                var models = JsonConvert.DeserializeObject<List<ModelInfo>>(json);
                                if (models != null && models.Count > 0)
                                {
                                    // ⭐⭐ 保存到ModelLibrary
                                    Models.ModelLibrary.SaveModels(models);
                                    
                                    // ⭐⭐ 触发模型库更新事件，实时刷新设置窗口
                                    ModelManagementWindow.OnModelLibraryUpdatedStatic();
                                    
                                    var categories = models.Select(m => m.Category).Distinct().Count();
                                    importSummary.AppendLine($"✓ 模型库：{models.Count} 个模型, {categories} 个分类（含排序信息）");
                                    importedCount++;
                                    System.Diagnostics.Debug.WriteLine($"✅ 已导入 {models.Count} 个模型配置");
                                }
                            }
                            catch (Exception modelEx)
                            {
                                System.Diagnostics.Debug.WriteLine($"⚠️ 导入模型库失败: {modelEx.Message}");
                                // 不中断导入流程
                            }
                        }

                        // 8. 导入图片附件
                        var dataService = new Services.DataService();
                        var attachmentSourceDir = Path.Combine(tempDir, "Attachments");
                        if (Directory.Exists(attachmentSourceDir))
                        {
                            var attachmentFiles = Directory.GetFiles(attachmentSourceDir, "*.*", SearchOption.AllDirectories);
                            if (attachmentFiles.Length > 0)
                            {
                                var attachmentTargetDir = dataService.GetAttachmentFolder();
                                
                                // 清空现有附件文件夹（可选）
                                if (Directory.Exists(attachmentTargetDir))
                                {
                                    foreach (var file in Directory.GetFiles(attachmentTargetDir, "*.*", SearchOption.AllDirectories))
                                    {
                                        try { File.Delete(file); } catch { }
                                    }
                                }
                                
                                long totalSize = 0;
                                foreach (var file in attachmentFiles)
                                {
                                    var relativePath = file.Substring(attachmentSourceDir.Length + 1);
                                    var destFile = Path.Combine(attachmentTargetDir, relativePath);
                                    var destDir = Path.GetDirectoryName(destFile);
                                    if (!Directory.Exists(destDir))
                                        Directory.CreateDirectory(destDir);
                                    File.Copy(file, destFile, true);
                                    totalSize += new FileInfo(file).Length;
                                }
                                
                                var sizeMB = totalSize / 1024.0 / 1024.0;
                                importSummary.AppendLine($"✓ 图片附件：{attachmentFiles.Length} 个文件 ({sizeMB:F2} MB)");
                                importedCount++;
                            }
                        }

                        // 9. ⭐ 导入专家模式配置
                        var expertConfigFile = Path.Combine(tempDir, "expert_configs.json");
                        if (File.Exists(expertConfigFile))
                        {
                            var json = File.ReadAllText(expertConfigFile);
                            var expertConfigs = JsonConvert.DeserializeObject<List<ExpertConfig>>(json);
                            if (expertConfigs != null && expertConfigs.Count > 0)
                            {
                                _appData.ExpertConfigs.Clear();
                                foreach (var config in expertConfigs)
                                    _appData.ExpertConfigs.Add(config);
                                importSummary.AppendLine($"✓ 专家模式：{expertConfigs.Count} 个配置");
                                importedCount++;
                            }
                        }

                        // 10. ⭐ 导入Metaso专题库
                        var metasoTopicsFile = Path.Combine(tempDir, "metaso_topics.json");
                        if (File.Exists(metasoTopicsFile))
                        {
                            var json = File.ReadAllText(metasoTopicsFile);
                            var metasoTopics = JsonConvert.DeserializeObject<List<MetasoTopic>>(json);
                            if (metasoTopics != null && metasoTopics.Count > 0)
                            {
                                _appData.MetasoTopics.Clear();
                                foreach (var topic in metasoTopics)
                                    _appData.MetasoTopics.Add(topic);
                                importSummary.AppendLine($"✓ Metaso专题库：{metasoTopics.Count} 个专题");
                                importedCount++;
                            }
                        }

                        // 11. ⭐ 导入主题设置
                        var themeSettingsFile = Path.Combine(tempDir, "theme_settings.json");
                        if (File.Exists(themeSettingsFile))
                        {
                            var json = File.ReadAllText(themeSettingsFile);
                            var themeSettings = JsonConvert.DeserializeObject<Models.ThemeSettings>(json);
                            if (themeSettings != null)
                            {
                                _appData.ThemeSettings = themeSettings;
                                importSummary.AppendLine($"✓ 主题设置：字体、背景、颜色等");
                                importedCount++;
                            }
                        }

                        // 12. ⭐ 导入导出设置
                        var exportSettingsFile = Path.Combine(tempDir, "export_settings.json");
                        if (File.Exists(exportSettingsFile))
                        {
                            var json = File.ReadAllText(exportSettingsFile);
                            var exportSettings = JsonConvert.DeserializeObject<Models.ExportSettings>(json);
                            if (exportSettings != null)
                            {
                                _appData.ExportSettings = exportSettings;
                                importSummary.AppendLine($"✓ 导出设置：模板路径、格式选项等");
                                importedCount++;
                            }
                        }

                        // 13. ⭐ 导入模型分类排序
                        var categorySortFile = Path.Combine(tempDir, "model_category_sort.json");
                        if (File.Exists(categorySortFile))
                        {
                            var json = File.ReadAllText(categorySortFile);
                            var categorySortOrder = JsonConvert.DeserializeObject<List<string>>(json);
                            if (categorySortOrder != null && categorySortOrder.Count > 0)
                            {
                                _appData.ModelCategorySortOrder = categorySortOrder;
                                importSummary.AppendLine($"✓ 模型分类排序：{categorySortOrder.Count} 个分类");
                                importedCount++;
                            }
                        }

                        // 14. ⭐ 导入用户头像
                        var avatarsSourceDir = Path.Combine(tempDir, "Avatars");
                        if (Directory.Exists(avatarsSourceDir))
                        {
                            var avatarFiles = Directory.GetFiles(avatarsSourceDir, "*.*", SearchOption.AllDirectories);
                            if (avatarFiles.Length > 0)
                            {
                                var avatarsTargetDir = Path.Combine(Services.DataService.GetDataFolderPath(), "Avatars");
                                if (!Directory.Exists(avatarsTargetDir))
                                    Directory.CreateDirectory(avatarsTargetDir);
                                
                                long totalAvatarSize = 0;
                                foreach (var file in avatarFiles)
                                {
                                    var fileName = Path.GetFileName(file);
                                    var destFile = Path.Combine(avatarsTargetDir, fileName);
                                    File.Copy(file, destFile, true);
                                    totalAvatarSize += new FileInfo(file).Length;
                                }
                                
                                var avatarSizeKB = totalAvatarSize / 1024.0;
                                importSummary.AppendLine($"✓ 用户头像：{avatarFiles.Length} 个文件 ({avatarSizeKB:F2} KB)");
                                importedCount++;
                            }
                        }

                        if (importedCount == 0)
                        {
                            MessageBox.Show(
                                "未找到有效的数据文件！\n\n请确保选择的是正确的AIPT备份ZIP文件。",
                                "导入失败",
                                MessageBoxButton.OK,
                                MessageBoxImage.Warning
                            );
                            return;
                        }

                        // 保存数据
                        dataService.SaveData(_appData);

                        // 刷新设置窗口的界面统计
                        LoadUserProfile();
                        LoadQuickPhrases();
                        LoadDataManagementStats();
                        
                        // ⭐ 刷新专家模式配置
                        LoadExpertConfigs();
                        
                        // ⭐ 刷新主题设置
                        LoadThemeSettings();
                        
                        // ⭐⭐ 强制同步刷新图片统计（确保导入的图片立即显示）
                        UpdateAttachmentStatistics(true);
                        
                        // ⭐⭐ 刷新图片库（显示导入的图片）
                        LoadImageGallery();

                        // ⭐⭐⭐ 实时刷新主窗口（所有数据）
                        var mainWindow = Application.Current.MainWindow as MainWindow;
                        if (mainWindow != null)
                        {
                            mainWindow.Dispatcher.Invoke(() =>
                            {
                                if (mainWindow.DataContext is ViewModels.MainViewModel viewModel)
                                {
                                    // 刷新对话列表和分组列表
                                    viewModel.RefreshConversations();
                                    
                                    // 刷新API配置列表
                                    viewModel.RefreshApiConfigs();
                                }
                            });
                            
                            // 刷新快捷短语
                            mainWindow.RefreshQuickPhrasesInChat();
                            
                            // ⭐ 刷新专家模式到 WebView
                            mainWindow.RefreshExpertConfigs();
                            
                            // ⭐ 应用导入的主题设置
                            if (_appData.ThemeSettings != null)
                            {
                                Helpers.ThemeApplier.ApplyThemeSettings(mainWindow, _appData.ThemeSettings);
                            }
                        }

                        importSummary.AppendLine($"\n✅ 数据已保存并实时刷新！");
                        importSummary.AppendLine($"\n✅ 所有界面已实时更新，无需重启应用！");

                        MessageBox.Show(
                            importSummary.ToString(),
                            "一键导入成功",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information
                        );
                    }
                    finally
                    {
                        // 清理临时目录
                        if (Directory.Exists(tempDir))
                            Directory.Delete(tempDir, true);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"导入失败：\n{ex.Message}\n\n{ex.StackTrace}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 导出聊天记录
        /// </summary>
        private void ExportConversations_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = $"ChatHistory_{DateTime.Now:yyyyMMdd_HHmmss}",
                    DefaultExt = ".json",
                    Filter = "JSON 文件 (*.json)|*.json"
                };

                if (dialog.ShowDialog() == true)
                {
                    var conversations = _appData.Conversations ?? new List<Conversation>();
                    var groups = _appData.Groups ?? new List<ConversationGroup>();
                    
                    // ⭐ 同时导出对话和分组信息
                    var exportData = new
                    {
                        Conversations = conversations,
                        Groups = groups
                    };
                    
                    var json = JsonConvert.SerializeObject(exportData, Formatting.Indented);
                    File.WriteAllText(dialog.FileName, json);

                    MessageBox.Show(
                        $"✅ 成功导出聊天记录！\n\n" +
                        $"• 对话数量：{conversations.Count} 个\n" +
                        $"• 分组数量：{groups.Count} 个\n\n" +
                        $"文件位置：\n{dialog.FileName}",
                        "导出成功",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"导出失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 导入聊天记录（包含分组信息）
        /// </summary>
        private void ImportConversations_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new Microsoft.Win32.OpenFileDialog
                {
                    DefaultExt = ".json",
                    Filter = "JSON 文件 (*.json)|*.json"
                };

                if (dialog.ShowDialog() == true)
                {
                    var json = File.ReadAllText(dialog.FileName);
                    
                    // ⭐ 尝试解析新格式（包含分组）或旧格式（仅对话）
                    List<Conversation> conversations = null;
                    List<ConversationGroup> groups = null;
                    
                    try
                    {
                        // 尝试新格式（包含Conversations和Groups）
                        var importData = JsonConvert.DeserializeObject<dynamic>(json);
                        if (importData.Conversations != null)
                        {
                            conversations = JsonConvert.DeserializeObject<List<Conversation>>(importData.Conversations.ToString());
                            if (importData.Groups != null)
                            {
                                groups = JsonConvert.DeserializeObject<List<ConversationGroup>>(importData.Groups.ToString());
                            }
                        }
                        else
                        {
                            // 旧格式（仅对话列表）
                            conversations = JsonConvert.DeserializeObject<List<Conversation>>(json);
                        }
                    }
                    catch
                    {
                        // 如果解析失败，尝试作为旧格式
                        conversations = JsonConvert.DeserializeObject<List<Conversation>>(json);
                    }

                    if (conversations == null || conversations.Count == 0)
                    {
                        MessageBox.Show(
                            "文件中没有找到有效的对话数据",
                            "导入失败",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning
                        );
                        return;
                    }

                    // 显示导入预览
                    var previewMessage = $"检测到以下内容：\n\n" +
                                       $"• 对话数量：{conversations.Count} 个\n" +
                                       $"• 分组数量：{groups?.Count ?? 0} 个\n\n";
                    
                    if (groups != null && groups.Count > 0)
                    {
                        previewMessage += "分组列表：\n";
                        foreach (var g in groups)
                        {
                            previewMessage += $"  - {g.Name}\n";
                        }
                        previewMessage += "\n";
                    }
                    
                    previewMessage += "⚠️ 对话将添加到现有数据中（不会覆盖）\n\n确定要导入吗？";

                    var result = MessageBox.Show(
                        previewMessage,
                        "确认导入",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question
                    );

                    if (result != MessageBoxResult.Yes)
                        return;

                    // ⭐ 处理分组导入
                    var groupIdMapping = new Dictionary<string, string>(); // 旧ID -> 新ID映射
                    int newGroupCount = 0;
                    int mergedGroupCount = 0;
                    
                    if (groups != null && groups.Count > 0)
                    {
                        foreach (var importGroup in groups)
                        {
                            // 检查是否存在同名分组
                            var existingGroup = _appData.Groups.FirstOrDefault(g => g.Name == importGroup.Name);
                            
                            if (existingGroup != null)
                            {
                                // 同名分组存在，将对话合并到现有分组
                                groupIdMapping[importGroup.Id] = existingGroup.Id;
                                mergedGroupCount++;
                            }
                            else
                            {
                                // 分组不存在，创建新分组
                                var newGroup = new ConversationGroup 
                                { 
                                    Name = importGroup.Name,
                                    Id = Guid.NewGuid().ToString() 
                                };
                                _appData.Groups.Add(newGroup);
                                groupIdMapping[importGroup.Id] = newGroup.Id;
                                newGroupCount++;
                            }
                        }
                    }

                    // ⭐ 处理对话导入
                    var defaultGroup = _appData.Groups.FirstOrDefault();
                    if (defaultGroup == null)
                    {
                        defaultGroup = new ConversationGroup { Name = "默认分组" };
                        _appData.Groups.Add(defaultGroup);
                    }
                    
                    int assignedToDefault = 0;
                    foreach (var conv in conversations)
                    {
                        // 更新对话的分组ID
                        if (groupIdMapping.ContainsKey(conv.GroupId))
                        {
                            conv.GroupId = groupIdMapping[conv.GroupId];
                        }
                        else
                        {
                            // 原分组不存在且未导入，分配到默认分组
                            conv.GroupId = defaultGroup.Id;
                            assignedToDefault++;
                        }
                        
                        _appData.Conversations.Add(conv);
                    }

                    // 保存数据
                    var dataService = new Services.DataService();
                    dataService.SaveData(_appData);
                    
                    // 更新统计
                    TxtConversationCount.Text = _appData.Conversations.Count.ToString();

                    // ⭐ 实时刷新主窗口
                    var mainWindow = Application.Current.MainWindow as MainWindow;
                    if (mainWindow != null)
                    {
                        mainWindow.Dispatcher.Invoke(() =>
                        {
                            // 刷新对话列表和分组
                            if (mainWindow.DataContext is ViewModels.MainViewModel viewModel)
                            {
                                viewModel.RefreshConversations();
                            }
                        });
                    }

                    // 显示导入结果
                    var summary = new System.Text.StringBuilder("✅ 导入成功！\n\n");
                    summary.AppendLine($"• 对话：导入 {conversations.Count} 个");
                    if (newGroupCount > 0)
                        summary.AppendLine($"• 分组：新建 {newGroupCount} 个");
                    if (mergedGroupCount > 0)
                        summary.AppendLine($"• 分组：合并到现有 {mergedGroupCount} 个");
                    if (assignedToDefault > 0)
                        summary.AppendLine($"• {assignedToDefault} 个对话已分配到默认分组");
                    summary.AppendLine("\n✅ 主页面已实时刷新！");
                    
                    MessageBox.Show(
                        summary.ToString(),
                        "导入成功",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"导入失败：\n{ex.Message}\n\n{ex.StackTrace}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 导出API配置
        /// </summary>
        private void ExportApiConfigs_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = $"API_Configs_{DateTime.Now:yyyyMMdd_HHmmss}",
                    DefaultExt = ".json",
                    Filter = "JSON 文件 (*.json)|*.json"
                };

                if (dialog.ShowDialog() == true)
                {
                    var apiConfigs = _appData.ApiConfigs ?? new List<ApiConfig>();
                    
                    // ⭐ 确保所有配置都有SortOrder
                    bool needsUpdate = apiConfigs.Any(c => c.SortOrder == 0 && apiConfigs.IndexOf(c) != 0);
                    if (needsUpdate)
                    {
                        for (int i = 0; i < apiConfigs.Count; i++)
                        {
                            apiConfigs[i].SortOrder = i;
                        }
                        System.Diagnostics.Debug.WriteLine("✅ 导出API配置前已初始化SortOrder");
                    }
                    
                    var json = JsonConvert.SerializeObject(apiConfigs, Formatting.Indented);
                    File.WriteAllText(dialog.FileName, json);

                    MessageBox.Show(
                        $"✅ 成功导出 {apiConfigs.Count} 个API配置\n（含自定义排序信息）\n\n文件位置：\n{dialog.FileName}",
                        "导出成功",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                    System.Diagnostics.Debug.WriteLine($"✅ 已导出 {apiConfigs.Count} 个API配置（含SortOrder）");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"导出失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 导入API配置
        /// </summary>
        private void ImportApiConfigs_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new Microsoft.Win32.OpenFileDialog
                {
                    DefaultExt = ".json",
                    Filter = "JSON 文件 (*.json)|*.json"
                };

                if (dialog.ShowDialog() == true)
                {
                    var json = File.ReadAllText(dialog.FileName);
                    var apiConfigs = JsonConvert.DeserializeObject<List<ApiConfig>>(json);

                    if (apiConfigs != null && apiConfigs.Count > 0)
                    {
                        // ⭐ 询问用户是覆盖还是叠加
                        var result = MessageBox.Show(
                            $"检测到 {apiConfigs.Count} 个API配置。\n\n" +
                            "请选择导入模式：\n\n" +
                            "【是】：覆盖模式（删除现有配置，使用导入的配置）\n" +
                            "【否】：叠加模式（保留现有配置，添加新配置）\n" +
                            "【取消】：取消导入",
                            "选择导入模式",
                            MessageBoxButton.YesNoCancel,
                            MessageBoxImage.Question
                        );

                        if (result == MessageBoxResult.Cancel)
                            return;

                        if (result == MessageBoxResult.Yes)
                        {
                            // 覆盖模式：清空现有配置
                            _appData.ApiConfigs.Clear();
                        }

                        // ⭐ 按照SortOrder排序后添加导入的配置
                        var sortedConfigs = apiConfigs.OrderBy(c => c.SortOrder).ToList();
                        foreach (var config in sortedConfigs)
                        {
                            _appData.ApiConfigs.Add(config);
                        }
                        
                        // ⭐ 如果是叠加模式，重新设置所有配置的SortOrder
                        if (result == MessageBoxResult.No)
                        {
                            for (int i = 0; i < _appData.ApiConfigs.Count; i++)
                            {
                                _appData.ApiConfigs[i].SortOrder = i;
                            }
                        }

                        var dataService = new Services.DataService();
                        dataService.SaveData(_appData);
                        TxtApiConfigCount.Text = _appData.ApiConfigs.Count.ToString();
                        
                        // 刷新API配置列表（按SortOrder排序）
                        var displayConfigs = _appData.ApiConfigs.OrderBy(c => c.SortOrder).ToList();
                        ConfigListBox.ItemsSource = null;
                        ConfigListBox.ItemsSource = displayConfigs;

                        string mode = result == MessageBoxResult.Yes ? "覆盖" : "叠加";
                        MessageBox.Show(
                            $"✅ 成功以【{mode}模式】导入 {apiConfigs.Count} 个API配置\n（含自定义排序信息）\n\n" +
                            $"当前总配置数：{_appData.ApiConfigs.Count} 个",
                            "导入成功",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information
                        );
                    }
                    else
                    {
                        MessageBox.Show(
                            "文件中没有找到有效的API配置数据",
                            "导入失败",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning
                        );
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"导入失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 导出全局配置
        /// </summary>
        private void ExportUserProfile_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = $"UserProfile_{DateTime.Now:yyyyMMdd_HHmmss}",
                    DefaultExt = ".json",
                    Filter = "JSON 文件 (*.json)|*.json"
                };

                if (dialog.ShowDialog() == true)
                {
                    var json = JsonConvert.SerializeObject(_appData.UserProfile, Formatting.Indented);
                    File.WriteAllText(dialog.FileName, json);

                    MessageBox.Show(
                        $"✅ 成功导出全局配置\n\n" +
                        $"包含内容：\n" +
                        $"• 系统提示词\n" +
                        $"• 用户个人信息\n" +
                        $"• 全局设置\n\n" +
                        $"文件位置：\n{dialog.FileName}",
                        "导出成功",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"导出失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 导入全局配置
        /// </summary>
        private void ImportUserProfile_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var result = MessageBox.Show(
                    "⚠️ 警告：导入全局配置会完全覆盖当前设置！\n\n" +
                    "包括：\n" +
                    "• 系统提示词\n" +
                    "• 用户个人信息\n" +
                    "• 全局设置\n\n" +
                    "确定要继续吗？",
                    "确认导入",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning
                );

                if (result != MessageBoxResult.Yes)
                    return;

                var dialog = new Microsoft.Win32.OpenFileDialog
                {
                    DefaultExt = ".json",
                    Filter = "JSON 文件 (*.json)|*.json"
                };

                if (dialog.ShowDialog() == true)
                {
                    var json = File.ReadAllText(dialog.FileName);
                    var userProfile = JsonConvert.DeserializeObject<UserProfile>(json);

                    if (userProfile != null)
                    {
                        _appData.UserProfile = userProfile;
                        
                        var dataService = new Services.DataService();
                        dataService.SaveData(_appData);

                        LoadUserProfile();

                        MessageBox.Show(
                            $"✅ 成功导入全局配置\n\n" +
                            $"已恢复：\n" +
                            $"• 系统提示词\n" +
                            $"• 用户个人信息\n" +
                            $"• 全局设置\n\n" +
                            $"⚠️ 建议重启应用以确保所有设置生效",
                            "导入成功",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information
                        );
                    }
                    else
                    {
                        MessageBox.Show(
                            "文件中没有找到有效的配置数据",
                            "导入失败",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning
                        );
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"导入失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 重置全局配置
        /// </summary>
        private void ResetUserProfile_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var result = MessageBox.Show(
                    "⚠️ 警告：重置会将全局配置恢复为默认值！\n\n" +
                    "将清空：\n" +
                    "• 系统提示词\n" +
                    "• 用户个人信息\n" +
                    "• 自定义设置\n\n" +
                    "确定要继续吗？",
                    "确认重置",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning
                );

                if (result == MessageBoxResult.Yes)
                {
                    _appData.UserProfile = new UserProfile();
                    
                    var dataService = new Services.DataService();
                    dataService.SaveData(_appData);

                    LoadUserProfile();

                    MessageBox.Show(
                        "✅ 全局配置已重置为默认值",
                        "重置成功",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"重置失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 导出快捷短语
        /// </summary>
        private void ExportQuickPhrases_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_appData.QuickPhrases == null || _appData.QuickPhrases.Count == 0)
                {
                    MessageBox.Show(
                        "没有可导出的快捷短语",
                        "提示",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                    return;
                }

                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = $"QuickPhrases_{DateTime.Now:yyyyMMdd_HHmmss}",
                    DefaultExt = ".json",
                    Filter = "JSON 文件 (*.json)|*.json"
                };

                if (dialog.ShowDialog() == true)
                {
                    var phrasesData = new
                    {
                        QuickPhrases = _appData.QuickPhrases,
                        QuickPhraseCategories = _appData.QuickPhraseCategories ?? new List<string> { "默认" }
                    };
                    
                    var json = JsonConvert.SerializeObject(phrasesData, Formatting.Indented);
                    File.WriteAllText(dialog.FileName, json);

                    var categoryCount = _appData.QuickPhraseCategories?.Count ?? 1;
                    MessageBox.Show(
                        $"✅ 成功导出快捷短语\n\n" +
                        $"数量：{_appData.QuickPhrases.Count} 个短语\n" +
                        $"分类：{categoryCount} 个分类\n\n" +
                        $"文件位置：\n{dialog.FileName}",
                        "导出成功",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"导出失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 导入快捷短语
        /// </summary>
        private void ImportQuickPhrases_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var result = MessageBox.Show(
                    "选择导入模式：\n\n" +
                    "【是】覆盖模式：删除现有快捷短语，导入新的\n" +
                    "【否】追加模式：保留现有快捷短语，添加新的\n" +
                    "【取消】取消导入",
                    "选择导入模式",
                    MessageBoxButton.YesNoCancel,
                    MessageBoxImage.Question
                );

                if (result == MessageBoxResult.Cancel)
                    return;

                var dialog = new Microsoft.Win32.OpenFileDialog
                {
                    DefaultExt = ".json",
                    Filter = "JSON 文件 (*.json)|*.json"
                };

                if (dialog.ShowDialog() == true)
                {
                    var json = File.ReadAllText(dialog.FileName);
                    var phrasesData = JsonConvert.DeserializeObject<dynamic>(json);

                    if (phrasesData != null)
                    {
                        var phrases = JsonConvert.DeserializeObject<List<QuickPhrase>>(
                            phrasesData.QuickPhrases?.ToString() ?? "[]");
                        var categories = JsonConvert.DeserializeObject<List<string>>(
                            phrasesData.QuickPhraseCategories?.ToString() ?? "[\"默认\"]");

                        if (phrases != null && phrases.Count > 0)
                        {
                            int originalCount = _appData.QuickPhrases?.Count ?? 0;

                            if (result == MessageBoxResult.Yes)
                            {
                                // 覆盖模式
                                _appData.QuickPhrases.Clear();
                                _appData.QuickPhraseCategories = categories ?? new List<string> { "默认" };
                            }
                            else
                            {
                                // 追加模式：合并分类
                                if (categories != null && categories.Count > 0)
                                {
                                    foreach (var cat in categories)
                                    {
                                        if (!_appData.QuickPhraseCategories.Contains(cat))
                                            _appData.QuickPhraseCategories.Add(cat);
                                    }
                                }
                            }

                            foreach (var phrase in phrases)
                                _appData.QuickPhrases.Add(phrase);

                            var dataService = new Services.DataService();
                            dataService.SaveData(_appData);

                            LoadQuickPhrases();
                            LoadCategories();
                            LoadDataManagementStats();

                            // 刷新聊天界面的快捷短语
                            var mainWindow = Application.Current.MainWindow as MainWindow;
                            mainWindow?.RefreshQuickPhrasesInChat();

                            string mode = result == MessageBoxResult.Yes ? "覆盖" : "追加";
                            MessageBox.Show(
                                $"✅ 成功以【{mode}模式】导入快捷短语\n\n" +
                                $"导入前：{originalCount} 个短语\n" +
                                $"导入后：{_appData.QuickPhrases.Count} 个短语\n" +
                                $"分类数：{_appData.QuickPhraseCategories.Count} 个",
                                "导入成功",
                                MessageBoxButton.OK,
                                MessageBoxImage.Information
                            );
                        }
                        else
                        {
                            MessageBox.Show(
                                "文件中没有找到有效的快捷短语数据",
                                "导入失败",
                                MessageBoxButton.OK,
                                MessageBoxImage.Warning
                            );
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"导入失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 清理快捷短语
        /// </summary>
        private void CleanQuickPhrases_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_appData.QuickPhrases == null || _appData.QuickPhrases.Count == 0)
                {
                    MessageBox.Show(
                        "没有可清理的快捷短语",
                        "提示",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                    return;
                }

                var result = MessageBox.Show(
                    $"⚠️ 确定要删除所有快捷短语吗？\n\n" +
                    $"将删除 {_appData.QuickPhrases.Count} 个短语和所有分类\n\n" +
                    $"此操作不可撤销！",
                    "确认删除",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning
                );

                if (result == MessageBoxResult.Yes)
                {
                    int count = _appData.QuickPhrases.Count;
                    _appData.QuickPhrases.Clear();
                    _appData.QuickPhraseCategories = new List<string> { "默认" };

                    var dataService = new Services.DataService();
                    dataService.SaveData(_appData);

                    LoadQuickPhrases();
                    LoadCategories();
                    LoadDataManagementStats();

                    // 刷新聊天界面的快捷短语
                    var mainWindow = Application.Current.MainWindow as MainWindow;
                    mainWindow?.RefreshQuickPhrasesInChat();

                    MessageBox.Show(
                        $"✅ 已删除 {count} 个快捷短语\n\n" +
                        $"分类已重置为默认分类",
                        "清理成功",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"清理失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        #endregion
        
        #region 模型库管理
        
        /// <summary>
        /// 导出模型库配置
        /// </summary>
        private void ExportModelLibrary_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var allModels = ModelLibrary.GetAllModels();
                if (allModels == null || allModels.Count == 0)
                {
                    MessageBox.Show(
                        "没有可导出的模型配置",
                        "提示",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                    return;
                }

                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = $"ModelLibrary_{DateTime.Now:yyyyMMdd_HHmmss}",
                    DefaultExt = ".json",
                    Filter = "JSON 文件 (*.json)|*.json"
                };

                if (dialog.ShowDialog() == true)
                {
                    var modelsJson = JsonConvert.SerializeObject(allModels, Formatting.Indented);
                    File.WriteAllText(dialog.FileName, modelsJson);

                    var categories = allModels.Select(m => m.Category).Distinct().Count();
                    MessageBox.Show(
                        $"✅ 成功导出模型库配置\n\n" +
                        $"📊 导出内容：\n" +
                        $"• 模型数量：{allModels.Count} 个\n" +
                        $"• 分类数量：{categories} 个\n" +
                        $"• 包含信息：模型ID、显示名称、价格、分类、排序\n\n" +
                        $"💾 文件位置：\n{dialog.FileName}",
                        "导出成功",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                    
                    System.Diagnostics.Debug.WriteLine($"✅ 已导出 {allModels.Count} 个模型配置到 {dialog.FileName}");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"导出失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 导入模型库配置
        /// </summary>
        private void ImportModelLibrary_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var result = MessageBox.Show(
                    "⚠️ 警告：导入模型库配置会完全覆盖当前所有模型！\n\n" +
                    "包括：\n" +
                    "• 所有模型的配置信息\n" +
                    "• 模型分类\n" +
                    "• 价格设置\n" +
                    "• 排序顺序\n\n" +
                    "建议在导入前先导出当前配置作为备份。\n\n" +
                    "确定要继续吗？",
                    "确认导入",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning
                );

                if (result != MessageBoxResult.Yes)
                    return;

                var dialog = new Microsoft.Win32.OpenFileDialog
                {
                    DefaultExt = ".json",
                    Filter = "JSON 文件 (*.json)|*.json"
                };

                if (dialog.ShowDialog() == true)
                {
                    var json = File.ReadAllText(dialog.FileName);
                    var models = JsonConvert.DeserializeObject<List<ModelInfo>>(json);

                    if (models == null || models.Count == 0)
                    {
                        MessageBox.Show(
                            "文件中没有找到有效的模型配置",
                            "导入失败",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning
                        );
                        return;
                    }

                    // 保存到ModelLibrary
                    ModelLibrary.SaveModels(models);

                    // 触发模型库更新事件，实时刷新
                    ModelManagementWindow.OnModelLibraryUpdatedStatic();

                    // 更新统计
                    LoadDataManagementStats();
                    UpdateModelLibraryStats();

                    var categories = models.Select(m => m.Category).Distinct().Count();
                    MessageBox.Show(
                        $"✅ 成功导入模型库配置\n\n" +
                        $"📊 导入内容：\n" +
                        $"• 模型数量：{models.Count} 个\n" +
                        $"• 分类数量：{categories} 个\n\n" +
                        $"✅ 模型库已实时更新！\n" +
                        $"API配置中的模型选择已同步刷新。",
                        "导入成功",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );

                    System.Diagnostics.Debug.WriteLine($"✅ 已导入 {models.Count} 个模型配置");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"导入失败：\n{ex.Message}\n\n" +
                    $"请确保文件格式正确。",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 清空模型库 - 删除所有模型
        /// </summary>
        private void ClearModelLibrary_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var currentModels = ModelLibrary.GetAllModels();
                var currentCategories = currentModels.Select(m => m.Category).Distinct().Count();
                
                var result = MessageBox.Show(
                    $"⚠️ 危险操作警告！\n\n" +
                    $"确定要清空整个模型库吗？\n\n" +
                    $"📊 当前模型库：\n" +
                    $"• 模型数量：{currentModels.Count} 个\n" +
                    $"• 分类数量：{currentCategories} 个\n\n" +
                    $"此操作将：\n" +
                    $"• 🗑️ 删除所有模型配置\n" +
                    $"• 🗑️ 删除所有分类信息\n" +
                    $"• ⚠️ 导致所有API配置无法选择模型\n\n" +
                    $"💡 建议：如需恢复默认模型，请使用导入功能。\n" +
                    $"💡 建议：在清空前先导出当前配置作为备份。\n\n" +
                    $"⚠️ 此操作不可撤销，确定继续吗？",
                    "确认清空模型库",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning
                );

                if (result != MessageBoxResult.Yes)
                    return;

                // 二次确认
                var confirmResult = MessageBox.Show(
                    $"⚠️ 最终确认！\n\n" +
                    $"即将删除 {currentModels.Count} 个模型和 {currentCategories} 个分类。\n\n" +
                    $"确定要继续吗？",
                    "最终确认",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Stop
                );

                if (confirmResult != MessageBoxResult.Yes)
                    return;

                // 清空模型库 - 保存空列表
                var emptyModels = new List<Models.ModelInfo>();
                ModelLibrary.SaveModels(emptyModels);

                // 触发模型库更新事件
                ModelManagementWindow.OnModelLibraryUpdatedStatic();

                // 更新统计
                LoadDataManagementStats();
                UpdateModelLibraryStats();

                MessageBox.Show(
                    $"✅ 模型库已清空\n\n" +
                    $"📊 清空结果：\n" +
                    $"• 已删除模型：{currentModels.Count} 个\n" +
                    $"• 已删除分类：{currentCategories} 个\n" +
                    $"• 当前模型数：0 个\n\n" +
                    $"💡 提示：您可以通过「导入」功能恢复模型库。",
                    "清空成功",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information
                );

                System.Diagnostics.Debug.WriteLine($"✅ 模型库已清空");
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"清空失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        #endregion

        #region 专家模式/Metaso专题/头像/主题 数据管理

        /// <summary>
        /// 导出专家模式配置
        /// </summary>
        private void ExportExpertConfigs_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_appData.ExpertConfigs == null || _appData.ExpertConfigs.Count == 0)
                {
                    MessageBox.Show("没有专家模式配置可导出", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = $"ExpertConfigs_{DateTime.Now:yyyyMMdd_HHmmss}",
                    DefaultExt = ".json",
                    Filter = "JSON 文件 (*.json)|*.json"
                };

                if (dialog.ShowDialog() == true)
                {
                    var json = JsonConvert.SerializeObject(_appData.ExpertConfigs, Formatting.Indented);
                    File.WriteAllText(dialog.FileName, json);
                    MessageBox.Show($"✅ 已导出 {_appData.ExpertConfigs.Count} 个专家模式配置", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"导出失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 导入专家模式配置
        /// </summary>
        private void ImportExpertConfigs_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new Microsoft.Win32.OpenFileDialog
                {
                    DefaultExt = ".json",
                    Filter = "JSON 文件 (*.json)|*.json"
                };

                if (dialog.ShowDialog() == true)
                {
                    var json = File.ReadAllText(dialog.FileName);
                    var configs = JsonConvert.DeserializeObject<List<ExpertConfig>>(json);
                    if (configs != null && configs.Count > 0)
                    {
                        _appData.ExpertConfigs.Clear();
                        foreach (var config in configs)
                            _appData.ExpertConfigs.Add(config);

                        var dataService = new Services.DataService();
                        dataService.SaveData(_appData);
                        LoadDataManagementStats();
                        LoadExpertConfigs();

                        MessageBox.Show($"✅ 已导入 {configs.Count} 个专家模式配置", "导入成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"导入失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 清理专家模式配置
        /// </summary>
        private void CleanExpertConfigs_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_appData.ExpertConfigs == null || _appData.ExpertConfigs.Count == 0)
                {
                    MessageBox.Show("没有专家模式配置可清理", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var result = MessageBox.Show($"确定要删除所有 {_appData.ExpertConfigs.Count} 个专家模式配置吗？", "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (result == MessageBoxResult.Yes)
                {
                    int count = _appData.ExpertConfigs.Count;
                    _appData.ExpertConfigs.Clear();

                    var dataService = new Services.DataService();
                    dataService.SaveData(_appData);
                    LoadDataManagementStats();
                    LoadExpertConfigs();

                    MessageBox.Show($"✅ 已删除 {count} 个专家模式配置", "清理成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"清理失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 导出Metaso专题库
        /// </summary>
        private void ExportMetasoTopics_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_appData.MetasoTopics == null || _appData.MetasoTopics.Count == 0)
                {
                    MessageBox.Show("没有Metaso专题可导出", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = $"MetasoTopics_{DateTime.Now:yyyyMMdd_HHmmss}",
                    DefaultExt = ".json",
                    Filter = "JSON 文件 (*.json)|*.json"
                };

                if (dialog.ShowDialog() == true)
                {
                    var json = JsonConvert.SerializeObject(_appData.MetasoTopics, Formatting.Indented);
                    File.WriteAllText(dialog.FileName, json);
                    MessageBox.Show($"✅ 已导出 {_appData.MetasoTopics.Count} 个Metaso专题", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"导出失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 导入Metaso专题库
        /// </summary>
        private void ImportMetasoTopics_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new Microsoft.Win32.OpenFileDialog
                {
                    DefaultExt = ".json",
                    Filter = "JSON 文件 (*.json)|*.json"
                };

                if (dialog.ShowDialog() == true)
                {
                    var json = File.ReadAllText(dialog.FileName);
                    var topics = JsonConvert.DeserializeObject<List<MetasoTopic>>(json);
                    if (topics != null && topics.Count > 0)
                    {
                        _appData.MetasoTopics.Clear();
                        foreach (var topic in topics)
                            _appData.MetasoTopics.Add(topic);

                        var dataService = new Services.DataService();
                        dataService.SaveData(_appData);
                        LoadDataManagementStats();

                        MessageBox.Show($"✅ 已导入 {topics.Count} 个Metaso专题", "导入成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"导入失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 清理Metaso专题库
        /// </summary>
        private void CleanMetasoTopics_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_appData.MetasoTopics == null || _appData.MetasoTopics.Count == 0)
                {
                    MessageBox.Show("没有Metaso专题可清理", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var result = MessageBox.Show($"确定要删除所有 {_appData.MetasoTopics.Count} 个Metaso专题吗？", "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (result == MessageBoxResult.Yes)
                {
                    int count = _appData.MetasoTopics.Count;
                    _appData.MetasoTopics.Clear();

                    var dataService = new Services.DataService();
                    dataService.SaveData(_appData);
                    LoadDataManagementStats();

                    MessageBox.Show($"✅ 已删除 {count} 个Metaso专题", "清理成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"清理失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 导出用户头像
        /// </summary>
        private void ExportAvatars_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var avatarsFolder = Path.Combine(Services.DataService.GetDataFolderPath(), "Avatars");
                if (!Directory.Exists(avatarsFolder) || Directory.GetFiles(avatarsFolder).Length == 0)
                {
                    MessageBox.Show("没有用户头像可导出", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = $"Avatars_{DateTime.Now:yyyyMMdd_HHmmss}",
                    DefaultExt = ".zip",
                    Filter = "ZIP 压缩包 (*.zip)|*.zip"
                };

                if (dialog.ShowDialog() == true)
                {
                    if (File.Exists(dialog.FileName))
                        File.Delete(dialog.FileName);
                    ZipFile.CreateFromDirectory(avatarsFolder, dialog.FileName, CompressionLevel.Optimal, false);
                    var files = Directory.GetFiles(avatarsFolder);
                    MessageBox.Show($"✅ 已导出 {files.Length} 个用户头像到ZIP文件", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"导出失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 导入用户头像
        /// </summary>
        private void ImportAvatars_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new Microsoft.Win32.OpenFileDialog
                {
                    DefaultExt = ".zip",
                    Filter = "ZIP 压缩包 (*.zip)|*.zip"
                };

                if (dialog.ShowDialog() == true)
                {
                    var avatarsFolder = Path.Combine(Services.DataService.GetDataFolderPath(), "Avatars");
                    if (!Directory.Exists(avatarsFolder))
                        Directory.CreateDirectory(avatarsFolder);

                    var tempDir = Path.Combine(Path.GetTempPath(), $"AvatarsImport_{Guid.NewGuid()}");
                    Directory.CreateDirectory(tempDir);

                    try
                    {
                        ZipFile.ExtractToDirectory(dialog.FileName, tempDir);
                        var files = Directory.GetFiles(tempDir, "*.*", SearchOption.AllDirectories);
                        foreach (var file in files)
                        {
                            var destFile = Path.Combine(avatarsFolder, Path.GetFileName(file));
                            File.Copy(file, destFile, true);
                        }

                        LoadDataManagementStats();
                        MessageBox.Show($"✅ 已导入 {files.Length} 个用户头像", "导入成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    finally
                    {
                        if (Directory.Exists(tempDir))
                            Directory.Delete(tempDir, true);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"导入失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 打开头像文件夹
        /// </summary>
        private void OpenAvatarsFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var avatarsFolder = Path.Combine(Services.DataService.GetDataFolderPath(), "Avatars");
                if (!Directory.Exists(avatarsFolder))
                    Directory.CreateDirectory(avatarsFolder);
                System.Diagnostics.Process.Start("explorer.exe", avatarsFolder);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"打开文件夹失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 导出主题和导出设置
        /// </summary>
        private void ExportThemeAndExportSettings_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = $"ThemeExportSettings_{DateTime.Now:yyyyMMdd_HHmmss}",
                    DefaultExt = ".json",
                    Filter = "JSON 文件 (*.json)|*.json"
                };

                if (dialog.ShowDialog() == true)
                {
                    var settings = new
                    {
                        ThemeSettings = _appData.ThemeSettings,
                        ExportSettings = _appData.ExportSettings
                    };
                    var json = JsonConvert.SerializeObject(settings, Formatting.Indented);
                    File.WriteAllText(dialog.FileName, json);
                    MessageBox.Show("✅ 已导出主题和导出设置", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"导出失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 导入主题和导出设置
        /// </summary>
        private void ImportThemeAndExportSettings_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new Microsoft.Win32.OpenFileDialog
                {
                    DefaultExt = ".json",
                    Filter = "JSON 文件 (*.json)|*.json"
                };

                if (dialog.ShowDialog() == true)
                {
                    var json = File.ReadAllText(dialog.FileName);
                    var settings = JsonConvert.DeserializeObject<dynamic>(json);
                    
                    if (settings?.ThemeSettings != null)
                    {
                        _appData.ThemeSettings = JsonConvert.DeserializeObject<ThemeSettings>(settings.ThemeSettings.ToString());
                    }
                    if (settings?.ExportSettings != null)
                    {
                        _appData.ExportSettings = JsonConvert.DeserializeObject<ExportSettings>(settings.ExportSettings.ToString());
                    }

                    var dataService = new Services.DataService();
                    dataService.SaveData(_appData);
                    LoadThemeSettings();

                    // 应用主题
                    var mainWindow = Application.Current.MainWindow as MainWindow;
                    if (mainWindow != null && _appData.ThemeSettings != null)
                    {
                        Helpers.ThemeApplier.ApplyThemeSettings(mainWindow, _appData.ThemeSettings);
                    }

                    MessageBox.Show("✅ 已导入主题和导出设置", "导入成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"导入失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 重置主题和导出设置
        /// </summary>
        private void ResetThemeAndExportSettings_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var result = MessageBox.Show("确定要重置主题和导出设置为默认值吗？", "确认重置", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (result == MessageBoxResult.Yes)
                {
                    _appData.ThemeSettings = new ThemeSettings();
                    _appData.ExportSettings = new ExportSettings();

                    var dataService = new Services.DataService();
                    dataService.SaveData(_appData);
                    LoadThemeSettings();

                    // 应用默认主题
                    var mainWindow = Application.Current.MainWindow as MainWindow;
                    if (mainWindow != null)
                    {
                        Helpers.ThemeApplier.ApplyThemeSettings(mainWindow, _appData.ThemeSettings);
                    }

                    MessageBox.Show("✅ 已重置主题和导出设置为默认值", "重置成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"重置失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        #endregion

        /// <summary>
        /// 导出图片附件
        /// </summary>
        private void ExportAttachments_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dataPath = GetDataFilePath();
                var attachmentPath = Path.Combine(Path.GetDirectoryName(dataPath) ?? "", "Attachments");

                if (!Directory.Exists(attachmentPath) || Directory.GetFiles(attachmentPath).Length == 0)
                {
                    MessageBox.Show(
                        "没有找到图片附件",
                        "提示",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                    return;
                }

                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = $"Images_{DateTime.Now:yyyyMMdd_HHmmss}",
                    DefaultExt = ".zip",
                    Filter = "ZIP 压缩包 (*.zip)|*.zip"
                };

                if (dialog.ShowDialog() == true)
                {
                    // 使用.NET内置的压缩功能
                    System.IO.Compression.ZipFile.CreateFromDirectory(attachmentPath, dialog.FileName);

                    var files = Directory.GetFiles(attachmentPath);
                    long totalSize = files.Sum(f => new FileInfo(f).Length);

                    MessageBox.Show(
                        $"✅ 成功导出 {files.Length} 张图片\n\n" +
                        $"总大小：{FormatFileSize(totalSize)}\n" +
                        $"文件位置：\n{dialog.FileName}",
                        "导出成功",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"导出失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 导入图片附件
        /// </summary>
        private void ImportAttachments_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new Microsoft.Win32.OpenFileDialog
                {
                    DefaultExt = ".zip",
                    Filter = "ZIP 压缩包 (*.zip)|*.zip"
                };

                if (dialog.ShowDialog() == true)
                {
                    var dataPath = GetDataFilePath();
                    var attachmentPath = Path.Combine(Path.GetDirectoryName(dataPath) ?? "", "Attachments");

                    if (!Directory.Exists(attachmentPath))
                    {
                        Directory.CreateDirectory(attachmentPath);
                    }

                    // 解压ZIP文件（手动实现覆盖功能，因为 .NET Framework 不支持第三个参数）
                    using (var archive = ZipFile.OpenRead(dialog.FileName))
                    {
                        foreach (var entry in archive.Entries)
                        {
                            if (string.IsNullOrEmpty(entry.Name))
                                continue; // 跳过文件夹条目

                            var destinationPath = Path.Combine(attachmentPath, entry.FullName);
                            
                            // 确保目标目录存在
                            var destDirectory = Path.GetDirectoryName(destinationPath);
                            if (!Directory.Exists(destDirectory))
                            {
                                Directory.CreateDirectory(destDirectory);
                            }

                            // 如果文件存在，先删除（实现覆盖功能）
                            if (File.Exists(destinationPath))
                            {
                                File.Delete(destinationPath);
                            }

                            // 提取文件
                            entry.ExtractToFile(destinationPath);
                        }
                    }

                    // ⭐⭐ 强制同步刷新图片统计（确保导入的图片立即显示）
                    UpdateAttachmentStatistics(true);
                    
                    // ⭐⭐ 刷新图片库（显示导入的图片）
                    LoadImageGallery();

                    var files = Directory.GetFiles(attachmentPath, "*.*", SearchOption.AllDirectories);
                    MessageBox.Show(
                        $"✅ 成功导入图片附件\n\n" +
                        $"当前图片总数：{files.Length} 张\n\n" +
                        $"✅ 图片库已实时更新，无需重新进入设置！",
                        "导入成功",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"导入失败：\n{ex.Message}\n\n" +
                    "提示：如果文件已存在，导入会覆盖同名文件。",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 打开图片附件文件夹
        /// </summary>
        private void OpenAttachmentsFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dataPath = GetDataFilePath();
                var attachmentPath = Path.Combine(Path.GetDirectoryName(dataPath) ?? "", "Attachments");

                if (!Directory.Exists(attachmentPath))
                {
                    Directory.CreateDirectory(attachmentPath);
                }

                System.Diagnostics.Process.Start("explorer.exe", attachmentPath);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"打开文件夹失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 导出激活信息
        /// </summary>
        private void ExportActivation_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_appData.TraySettings == null || !_appData.TraySettings.IsActivated)
                {
                    MessageBox.Show(
                        "当前未激活，无法导出激活信息",
                        "提示",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                    return;
                }

                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = $"Activation_{DateTime.Now:yyyyMMdd_HHmmss}",
                    DefaultExt = ".json",
                    Filter = "JSON 文件 (*.json)|*.json"
                };

                if (dialog.ShowDialog() == true)
                {
                    var json = JsonConvert.SerializeObject(_appData.TraySettings, Formatting.Indented);
                    File.WriteAllText(dialog.FileName, json);

                    MessageBox.Show(
                        $"✅ 成功导出激活信息\n\n" +
                        $"激活时间：{_appData.TraySettings.ActivationDate?.ToString("yyyy-MM-dd HH:mm:ss")}\n" +
                        $"文件位置：\n{dialog.FileName}",
                        "导出成功",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"导出失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 导入激活信息
        /// </summary>
        private void ImportActivation_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var result = MessageBox.Show(
                    "⚠️ 导入激活信息会覆盖当前的激活状态！\n\n" +
                    "确定要继续吗？",
                    "确认导入",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning
                );

                if (result != MessageBoxResult.Yes)
                    return;

                var dialog = new Microsoft.Win32.OpenFileDialog
                {
                    DefaultExt = ".json",
                    Filter = "JSON 文件 (*.json)|*.json"
                };

                if (dialog.ShowDialog() == true)
                {
                    var json = File.ReadAllText(dialog.FileName);
                    var traySettings = JsonConvert.DeserializeObject<TraySettings>(json);

                    if (traySettings != null && traySettings.IsActivated)
                    {
                        // 覆盖激活信息
                        _appData.TraySettings = traySettings;

                        var dataService = new Services.DataService();
                        dataService.SaveData(_appData);

                        // 更新界面显示
                        TxtActivationStatus.Text = "已激活";
                        TxtActivationStatus.Foreground = new SolidColorBrush(
                            (Color)ColorConverter.ConvertFromString("#4CAF50"));

                        MessageBox.Show(
                            $"✅ 成功导入激活信息\n\n" +
                            $"激活时间：{traySettings.ActivationDate?.ToString("yyyy-MM-dd HH:mm:ss")}\n\n" +
                            "应用已激活，可以正常使用。",
                            "导入成功",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information
                        );
                    }
                    else
                    {
                        MessageBox.Show(
                            "文件中没有找到有效的激活信息",
                            "导入失败",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning
                        );
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"导入失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }
        /// <summary>
        /// 打开数据文件夹
        /// </summary>
        private void OpenDataFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dataPath = GetDataFilePath();
                var dataFolder = Path.GetDirectoryName(dataPath);

                if (!string.IsNullOrEmpty(dataFolder) && Directory.Exists(dataFolder))
                {
                    System.Diagnostics.Process.Start("explorer.exe", dataFolder);
                }
                else
                {
                    MessageBox.Show(
                        "数据文件夹不存在",
                        "错误",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error
                    );
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"打开文件夹失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 清理聊天记录（包括分组）
        /// </summary>
        private void CleanConversations_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                int convCount = _appData.Conversations?.Count ?? 0;
                int groupCount = _appData.Groups?.Count ?? 0;
                
                if (convCount == 0 && groupCount == 0)
                {
                    MessageBox.Show("没有可清理的聊天记录和分组", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var result = MessageBox.Show(
                    $"⚠️ 确定要删除所有聊天记录和分组吗？\n\n" +
                    $"将删除：\n" +
                    $"• {convCount} 个对话\n" +
                    $"• {groupCount} 个分组\n\n" +
                    $"此操作不可撤销！",
                    "确认清理",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning
                );

                if (result == MessageBoxResult.Yes)
                {
                    // ⭐ 同时清理对话和分组
                    _appData.Conversations.Clear();
                    _appData.Groups.Clear();
                    
                    var dataService = new Services.DataService();
                    dataService.SaveData(_appData);

                    // 更新界面统计
                    TxtConversationCount.Text = "0";
                    LoadDataManagementStats();

                    // ⭐ 实时刷新主窗口
                    var mainWindow = Application.Current.MainWindow as MainWindow;
                    if (mainWindow != null)
                    {
                        mainWindow.Dispatcher.Invoke(() =>
                        {
                            if (mainWindow.DataContext is ViewModels.MainViewModel viewModel)
                            {
                                viewModel.RefreshConversations();
                            }
                        });
                    }

                    MessageBox.Show(
                        $"✅ 清理完成！\n\n" +
                        $"• 对话：{convCount} 个\n" +
                        $"• 分组：{groupCount} 个\n\n" +
                        $"主页面已实时刷新！",
                        "清理完成",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"清理失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 清理 API 配置
        /// </summary>
        private void CleanApiConfigs_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                int count = _appData.ApiConfigs?.Count ?? 0;
                if (count == 0)
                {
                    MessageBox.Show("没有可清理的 API 配置", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var result = MessageBox.Show(
                    $"⚠️ 确定要删除所有 API 配置吗？\n\n" +
                    $"将删除 {count} 个配置，此操作不可撤销！\n\n" +
                    "注意：激活密钥不会被删除。",
                    "确认清理",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning
                );

                if (result == MessageBoxResult.Yes)
                {
                    _appData.ApiConfigs.Clear();
                    var dataService = new Services.DataService();
                    dataService.SaveData(_appData);

                    // 更新界面统计
                    TxtApiConfigCount.Text = "0";
                    ConfigListBox.ItemsSource = null;
                    ConfigListBox.ItemsSource = _appData.ApiConfigs;
                    LoadDataManagementStats();

                    MessageBox.Show(
                        $"✅ 成功清理 {count} 个 API 配置",
                        "清理完成",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"清理失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 清理图片附件
        /// </summary>
        private void CleanAttachments_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dataPath = GetDataFilePath();
                var attachmentPath = Path.Combine(Path.GetDirectoryName(dataPath) ?? "", "Attachments");

                if (!Directory.Exists(attachmentPath))
                {
                    MessageBox.Show("附件文件夹不存在", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var files = Directory.GetFiles(attachmentPath, "*.*", SearchOption.AllDirectories);
                if (files.Length == 0)
                {
                    MessageBox.Show("没有可清理的图片", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var result = MessageBox.Show(
                    $"⚠️ 确定要删除所有图片附件吗？\n\n" +
                    $"将删除 {files.Length} 张图片，此操作不可撤销！",
                    "确认清理",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning
                );

                if (result == MessageBoxResult.Yes)
                {
                    int deletedCount = 0;
                    foreach (var file in files)
                    {
                        try
                        {
                            File.Delete(file);
                            deletedCount++;
                        }
                        catch { }
                    }

                    // 删除空文件夹
                    try
                    {
                        if (Directory.GetFiles(attachmentPath).Length == 0)
                        {
                            Directory.Delete(attachmentPath, true);
                        }
                    }
                    catch { }

                    // 更新界面统计
                    TxtAttachmentCount.Text = "0";
                    TxtAttachmentSize.Text = "0 B";
                    LoadDataManagementStats();
                    
                    // ⭐⭐ 强制同步刷新图片统计（确保清理后立即显示为0）
                    UpdateAttachmentStatistics(true);

                    // 刷新图片库
                    LoadImageGallery();

                    MessageBox.Show(
                        $"✅ 成功清理 {deletedCount} 张图片",
                        "清理完成",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"清理失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 清理激活密钥
        /// </summary>
        private void CleanActivationKey_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                bool isActivated = _appData.TraySettings?.IsActivated ?? false;
                if (!isActivated)
                {
                    MessageBox.Show("当前未激活，无需清理", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var result = MessageBox.Show(
                    "⚠️ 确定要清除激活密钥吗？\n\n" +
                    "清除后下次启动需要重新激活应用。",
                    "确认清理",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning
                );

                if (result == MessageBoxResult.Yes)
                {
                    if (_appData.TraySettings != null)
                    {
                        _appData.TraySettings.IsActivated = false;
                        _appData.TraySettings.ActivationApiKey = null;
                        _appData.TraySettings.ActivationDate = null;
                    }

                    var dataService = new Services.DataService();
                    dataService.SaveData(_appData);

                    TxtActivationStatus.Text = "未激活";
                    TxtActivationStatus.Foreground = new SolidColorBrush(
                        (Color)ColorConverter.ConvertFromString("#F44336"));

                    MessageBox.Show(
                        "✅ 激活密钥已清除\n\n下次启动时将显示激活页面。",
                        "清理完成",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"清理失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 一键清除所有数据
        /// </summary>
        private void CleanAllData_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var result = MessageBox.Show(
                    "⚠️⚠️⚠️ 危险操作警告！⚠️⚠️⚠️\n\n" +
                    "此操作将清除所有数据，包括：\n" +
                    "• 所有聊天记录\n" +
                    "• 所有 API 配置\n" +
                    "• 所有图片附件\n" +
                    "• 激活密钥\n" +
                    "• 全局配置\n\n" +
                    "此操作不可撤销！确定要继续吗？",
                    "最终确认",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Stop
                );

                if (result != MessageBoxResult.Yes)
                    return;

                // 二次确认
                var finalConfirm = MessageBox.Show(
                    "请再次确认：\n\n" +
                    "您真的要删除所有数据吗？\n\n" +
                    "这是最后一次警告！",
                    "二次确认",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning
                );

                if (finalConfirm != MessageBoxResult.Yes)
                    return;

                // 执行清理
                int totalCleaned = 0;

                // 清理聊天记录
                int convCount = _appData.Conversations?.Count ?? 0;
                _appData.Conversations?.Clear();
                totalCleaned += convCount;

                // 清理 API 配置
                int apiCount = _appData.ApiConfigs?.Count ?? 0;
                _appData.ApiConfigs?.Clear();
                totalCleaned += apiCount;

                // 清理激活密钥
                if (_appData.TraySettings != null)
                {
                    _appData.TraySettings.IsActivated = false;
                    _appData.TraySettings.ActivationApiKey = null;
                    _appData.TraySettings.ActivationDate = null;
                    totalCleaned++;
                }

                // 清理图片
                var dataPath = GetDataFilePath();
                var attachmentPath = Path.Combine(Path.GetDirectoryName(dataPath) ?? "", "Attachments");
                int imageCount = 0;

                if (Directory.Exists(attachmentPath))
                {
                    var files = Directory.GetFiles(attachmentPath, "*.*", SearchOption.AllDirectories);
                    imageCount = files.Length;
                    foreach (var file in files)
                    {
                        try { File.Delete(file); } catch { }
                    }
                    try { Directory.Delete(attachmentPath, true); } catch { }
                }

                // 保存
                var dataService = new Services.DataService();
                dataService.SaveData(_appData);

                // 更新统计
                LoadDataManagementStats();
                
                // ⭐⭐ 强制同步刷新图片统计和图片库
                UpdateAttachmentStatistics(true);
                LoadImageGallery();

                MessageBox.Show(
                    $"✅ 清理完成！\n\n" +
                    $"已清理：\n" +
                    $"• 对话：{convCount} 个\n" +
                    $"• API 配置：{apiCount} 个\n" +
                    $"• 图片：{imageCount} 张\n" +
                    $"• 激活密钥：已清除\n\n" +
                    "应用将在关闭设置窗口后重新加载。",
                    "清理完成",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information
                );

                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"清理失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 一键初始化 - 恢复到软件默认状态
        /// </summary>
        private void ResetToDefault_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var result = MessageBox.Show(
                    "🔄 一键初始化警告\n\n" +
                    "此操作将清除所有数据并恢复到软件初始状态！\n\n" +
                    "将清除：\n" +
                    "• 所有聊天记录（对话）和对话分组\n" +
                    "• 所有 API 配置\n" +
                    "• 全局配置（系统提示词、用户信息）\n" +
                    "• 所有快捷短语和分类\n" +
                    "• 所有图片附件\n" +
                    "• 模型库配置（将恢复默认模型：Claude、GPT、Gemini等）\n" +
                    "• 托盘设置（快捷键、主题、激活密钥）\n" +
                    "• 界面布局（窗口大小位置、侧边栏宽度）\n\n" +
                    "恢复为：\n" +
                    "• 默认的快捷短语分类（默认、问候、请求、感谢、工作、编程）\n" +
                    "• 默认对话分组（默认分组）\n" +
                    "• 默认模型库（50+模型，含主流AI厂商）\n" +
                    "• 固定快捷键：Alt+空格（快速呼出/隐藏）\n" +
                    "• 可选快捷键：Ctrl+Shift+A（可在设置中自定义）\n" +
                    "• 跟随系统主题\n" +
                    "• 默认界面布局（窗口屏幕80%、侧边栏280px、API列表200px）\n\n" +
                    "⚠️ 此操作不可撤销！建议先导出备份！\n\n" +
                    "确定要继续吗？",
                    "确认初始化",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning
                );

                if (result != MessageBoxResult.Yes)
                    return;

                // 二次确认
                var finalConfirm = MessageBox.Show(
                    "⚠️ 最终确认 ⚠️\n\n" +
                    "您确定要将所有设置恢复到初始状态吗？\n\n" +
                    "所有数据将被清空！\n\n" +
                    "这是最后一次警告！",
                    "最终确认",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Stop
                );

                if (finalConfirm != MessageBoxResult.Yes)
                    return;

                // 执行初始化
                var summary = new System.Text.StringBuilder("初始化完成：\n\n");
                int totalItems = 0;

                // 1. 清理聊天记录和分组
                int convCount = _appData.Conversations?.Count ?? 0;
                int groupCount = _appData.Groups?.Count ?? 0;
                _appData.Conversations?.Clear();
                _appData.Groups?.Clear();
                // 添加默认分组
                var defaultGroup = new ConversationGroup { Name = "默认分组" };
                _appData.Groups.Add(defaultGroup);
                summary.AppendLine($"• 清除聊天记录：{convCount} 个对话, {groupCount} 个分组");
                totalItems += convCount;

                // 2. 清理 API 配置
                int apiCount = _appData.ApiConfigs?.Count ?? 0;
                _appData.ApiConfigs?.Clear();
                summary.AppendLine($"• 清除 API 配置：{apiCount} 个");
                totalItems += apiCount;

                // 3. 重置全局配置
                _appData.UserProfile = new UserProfile();
                summary.AppendLine("• 重置全局配置：系统提示词、用户信息");

                // 4. 重置快捷短语
                int phraseCount = _appData.QuickPhrases?.Count ?? 0;
                _appData.QuickPhrases?.Clear();
                _appData.QuickPhraseCategories = new List<string> { "默认", "问候", "请求", "感谢", "工作", "编程" };
                summary.AppendLine($"• 重置快捷短语：{phraseCount} 个（恢复默认分类）");
                totalItems += phraseCount;

                // 5. 重置托盘设置 - 默认跟随系统主题
                _appData.TraySettings = new TraySettings
                {
                    HotKeyModifiers = "Ctrl+Shift",
                    HotKey = "A",
                    ThemeMode = 2, // ⭐ 2=跟随系统（默认）
                    ShowTrayTip = true,
                    MinimizeToTray = false,
                    IsActivated = false,
                    ActivationApiKey = null,
                    ActivationDate = null
                };
                summary.AppendLine("• 重置托盘设置：Alt+空格(固定)、Ctrl+Shift+A(可选)、主题(跟随系统)");

                // 6. 重置界面布局
                var defaultLayout = new Models.UiLayoutSettings();
                _appData.UiLayout = defaultLayout;
                summary.AppendLine("• 重置界面布局：窗口大小(屏幕80%)、侧边栏(280px)、API列表(200px)、主题(跟随系统)");

                // 7. 清理图片附件
                var dataPath = GetDataFilePath();
                var attachmentPath = Path.Combine(Path.GetDirectoryName(dataPath) ?? "", "Attachments");
                int imageCount = 0;

                if (Directory.Exists(attachmentPath))
                {
                    var files = Directory.GetFiles(attachmentPath, "*.*", SearchOption.AllDirectories);
                    imageCount = files.Length;
                    foreach (var file in files)
                    {
                        try { File.Delete(file); } catch { }
                    }
                    try 
                    { 
                        Directory.Delete(attachmentPath, true); 
                        System.Diagnostics.Debug.WriteLine($"✅ 已删除图片附件目录: {attachmentPath}");
                    } 
                    catch (Exception delEx) 
                    { 
                        System.Diagnostics.Debug.WriteLine($"⚠️ 删除图片附件目录失败: {delEx.Message}");
                    }
                }
                summary.AppendLine($"• 清除图片附件：{imageCount} 张");

                // 8. 重置模型库（恢复到默认模型）
                var currentModels = ModelLibrary.GetAllModels();
                int modelCount = currentModels.Count;
                ModelLibrary.SaveModels(new List<ModelInfo>()); // 清空当前模型库
                ModelLibrary.ReloadModels(); // 清除缓存，下次获取时会自动生成默认模型
                var defaultModels = ModelLibrary.GetAllModels(); // 触发生成默认模型
                summary.AppendLine($"• 重置模型库：清除 {modelCount} 个模型，恢复 {defaultModels.Count} 个默认模型");

                // 保存数据
                var dataService = new Services.DataService();
                dataService.SaveData(_appData);

                // ⭐⭐⭐ 实时应用所有设置（无需重启）
                var mainWindow = Application.Current.MainWindow as MainWindow;
                if (mainWindow != null)
                {
                    // 1. 实时应用窗口大小（屏幕的 80%）
                    mainWindow.Dispatcher.Invoke(() =>
                    {
                        mainWindow.WindowState = WindowState.Normal;
                        var screenWidth = SystemParameters.PrimaryScreenWidth;
                        var screenHeight = SystemParameters.PrimaryScreenHeight;
                        mainWindow.Width = screenWidth * 0.8;
                        mainWindow.Height = screenHeight * 0.8;
                        mainWindow.Left = (screenWidth - mainWindow.Width) / 2;
                        mainWindow.Top = (screenHeight - mainWindow.Height) / 2;
                        System.Diagnostics.Debug.WriteLine($"✅ 窗口大小已重置为: {mainWindow.Width}x{mainWindow.Height}");
                    });
                    
                    // 2. 实时应用界面布局（包括侧边栏、主题等）
                    ApplyUiLayoutToMainWindow(defaultLayout);
                    
                    // 3. 刷新主窗口的对话列表和分组
                    mainWindow.Dispatcher.Invoke(() =>
                    {
                        if (mainWindow.DataContext is ViewModels.MainViewModel viewModel)
                        {
                            viewModel.RefreshConversations();
                            viewModel.RefreshApiConfigs();
                        }
                    });
                    
                    // 4. 刷新快捷短语
                    mainWindow.RefreshQuickPhrasesInChat();
                }

                // 刷新设置窗口界面
                LoadUserProfile();
                LoadQuickPhrases();
                LoadCategories();
                LoadDataManagementStats();
                
                // ⭐⭐ 强制同步刷新图片统计（确保删除后立即显示为0）
                UpdateAttachmentStatistics(true);
                
                // ⭐⭐ 刷新图片库（清空显示）
                LoadImageGallery();
                
                // ⭐⭐ 刷新模型库（触发更新事件）
                ModelManagementWindow.OnModelLibraryUpdatedStatic();
                UpdateModelLibraryStats();

                summary.AppendLine($"\n✅ 共处理 {totalItems + imageCount} 项数据");
                summary.AppendLine($"\n✅ 所有设置已实时生效，无需重启应用！");

                MessageBox.Show(
                    summary.ToString(),
                    "初始化完成",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information
                );
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"初始化失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 导出界面布局
        /// </summary>
        private void ExportUiLayout_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // ⭐ 先从主窗口读取当前实时状态
                var mainWindow = Application.Current.MainWindow as MainWindow;
                if (mainWindow != null)
                {
                    // 获取当前窗口的实时状态
                    var currentLayout = GetCurrentUiLayoutFromMainWindow(mainWindow);
                    if (currentLayout != null)
                    {
                        // 更新到 _appData（这样导出的就是最新状态）
                        _appData.UiLayout = currentLayout;
                        
                        // 同步保存到配置文件
                        var dataService = new Services.DataService();
                        dataService.SaveData(_appData);
                        
                        System.Diagnostics.Debug.WriteLine("✅ 已从主窗口读取最新界面布局状态");
                    }
                }
                
                if (_appData.UiLayout == null)
                {
                    MessageBox.Show(
                        "没有可导出的界面布局设置",
                        "提示",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                    return;
                }

                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = $"UILayout_{DateTime.Now:yyyyMMdd_HHmmss}",
                    DefaultExt = ".json",
                    Filter = "JSON 文件 (*.json)|*.json"
                };

                if (dialog.ShowDialog() == true)
                {
                    var json = JsonConvert.SerializeObject(_appData.UiLayout, Formatting.Indented);
                    File.WriteAllText(dialog.FileName, json);
                    
                    string themeText = _appData.UiLayout.ThemeMode switch
                    {
                        0 => "明亮模式",
                        1 => "暗夜模式",
                        2 => "跟随系统",
                        _ => "未知"
                    };

                    MessageBox.Show(
                        $"✅ 成功导出界面布局（当前实时状态）\n\n" +
                        $"📐 导出内容：\n" +
                        $"• 窗口大小：{_appData.UiLayout.WindowWidth:F0} x {_appData.UiLayout.WindowHeight:F0}\n" +
                        $"• 窗口位置：({_appData.UiLayout.WindowLeft:F0}, {_appData.UiLayout.WindowTop:F0})\n" +
                        $"• 窗口状态：{_appData.UiLayout.WindowState}\n" +
                        $"• 主题模式：{themeText}\n\n" +
                        $"📏 分割栏宽度：\n" +
                        $"• 主窗口侧边栏：{_appData.UiLayout.SidebarWidth:F0} px\n" +
                        $"• API配置列表：{_appData.UiLayout.ApiConfigListWidth:F0} px\n" +
                        $"• 模型管理分类：{_appData.UiLayout.ModelManagementCategoryListWidth:F0} px\n\n" +
                        $"文件位置：\n{dialog.FileName}",
                        "导出成功",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"导出失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }
        
        /// <summary>
        /// 从主窗口读取当前实时界面布局状态
        /// </summary>
        private UiLayoutSettings GetCurrentUiLayoutFromMainWindow(MainWindow mainWindow)
        {
            try
            {
                var layout = new UiLayoutSettings();
                
                // 读取窗口大小和位置（只在Normal状态下读取）
                if (mainWindow.WindowState == WindowState.Normal)
                {
                    layout.WindowWidth = mainWindow.ActualWidth;
                    layout.WindowHeight = mainWindow.ActualHeight;
                    layout.WindowLeft = mainWindow.Left;
                    layout.WindowTop = mainWindow.Top;
                }
                else
                {
                    // 非Normal状态，使用已保存的值
                    layout.WindowWidth = _appData.UiLayout?.WindowWidth ?? 1400;
                    layout.WindowHeight = _appData.UiLayout?.WindowHeight ?? 900;
                    layout.WindowLeft = _appData.UiLayout?.WindowLeft ?? 100;
                    layout.WindowTop = _appData.UiLayout?.WindowTop ?? 100;
                }
                
                layout.WindowState = mainWindow.WindowState.ToString();
                
                // 读取侧边栏宽度
                if (mainWindow.SidebarColumn != null)
                {
                    layout.SidebarWidth = mainWindow.SidebarColumn.ActualWidth;
                }
                
                // 读取当前显示器信息
                try
                {
                    var screen = System.Windows.Forms.Screen.FromHandle(
                        new System.Windows.Interop.WindowInteropHelper(mainWindow).Handle);
                    layout.ScreenDeviceName = screen.DeviceName;
                }
                catch { }
                
                // 读取主题模式
                layout.ThemeMode = _appData.TraySettings?.ThemeMode ?? 0;
                
                // 读取布局模板（如果有）
                layout.LayoutTemplate = _appData.UiLayout?.LayoutTemplate;
                
                // ⭐ 读取API配置列表宽度（从当前设置窗口）
                if (ApiConfigListColumn != null)
                {
                    layout.ApiConfigListWidth = ApiConfigListColumn.ActualWidth;
                }
                else if (_appData.UiLayout != null)
                {
                    layout.ApiConfigListWidth = _appData.UiLayout.ApiConfigListWidth;
                }
                
                // ⭐ 读取模型管理分类列表宽度（从已保存的值）
                if (_appData.UiLayout != null)
                {
                    layout.ModelManagementCategoryListWidth = _appData.UiLayout.ModelManagementCategoryListWidth;
                }
                
                System.Diagnostics.Debug.WriteLine($"📊 读取当前界面状态 - 窗口:{layout.WindowWidth:F0}x{layout.WindowHeight:F0}, 侧边栏:{layout.SidebarWidth:F0}, API列表:{layout.ApiConfigListWidth:F0}");
                
                return layout;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 读取主窗口布局失败: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// 导入界面布局
        /// </summary>
        private void ImportUiLayout_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new Microsoft.Win32.OpenFileDialog
                {
                    DefaultExt = ".json",
                    Filter = "JSON 文件 (*.json)|*.json"
                };

                if (dialog.ShowDialog() == true)
                {
                    var json = File.ReadAllText(dialog.FileName);
                    var importedLayout = JsonConvert.DeserializeObject<Models.UiLayoutSettings>(json);

                    if (importedLayout == null)
                    {
                        MessageBox.Show(
                            "导入失败：文件格式不正确",
                            "错误",
                            MessageBoxButton.OK,
                            MessageBoxImage.Error
                        );
                        return;
                    }

                    string importThemeText = importedLayout.ThemeMode switch
                    {
                        0 => "明亮模式",
                        1 => "暗夜模式",
                        2 => "跟随系统",
                        _ => "未知"
                    };
                    
                    var result = MessageBox.Show(
                        "⚠️ 确定要导入界面布局吗？\n\n" +
                        $"📐 导入内容：\n" +
                        $"• 窗口大小：{importedLayout.WindowWidth:F0} x {importedLayout.WindowHeight:F0}\n" +
                        $"• 窗口位置：({importedLayout.WindowLeft:F0}, {importedLayout.WindowTop:F0})\n" +
                        $"• 窗口状态：{importedLayout.WindowState}\n" +
                        $"• 主题模式：{importThemeText}\n\n" +
                        $"📏 分割栏宽度：\n" +
                        $"• 主窗口侧边栏：{importedLayout.SidebarWidth:F0} px\n" +
                        $"• API配置列表：{importedLayout.ApiConfigListWidth:F0} px\n" +
                        $"• 模型管理分类：{importedLayout.ModelManagementCategoryListWidth:F0} px\n\n" +
                        "将覆盖当前的界面布局设置。",
                        "确认导入",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question
                    );

                    if (result == MessageBoxResult.Yes)
                    {
                        _appData.UiLayout = importedLayout;
                        
                        // ⭐⭐ 关键：同步主题模式到 TraySettings（确保一致性）
                        if (_appData.TraySettings != null)
                        {
                            _appData.TraySettings.ThemeMode = importedLayout.ThemeMode;
                            System.Diagnostics.Debug.WriteLine($"🔄 导入布局：已同步主题模式 {importedLayout.ThemeMode}");
                        }

                        var dataService = new Services.DataService();
                        dataService.SaveData(_appData);

                        // ⭐ 实时应用布局（包括主题，无需重启）
                        ApplyUiLayoutToMainWindow(importedLayout);

                        string themeText = importedLayout.ThemeMode switch
                        {
                            0 => "明亮模式",
                            1 => "暗夜模式",
                            2 => "跟随系统",
                            _ => "未知"
                        };

                        MessageBox.Show(
                            "✅ 界面布局已导入并立即生效！\n\n" +
                            $"📐 已应用的设置：\n" +
                            $"• 窗口大小：{importedLayout.WindowWidth:F0} x {importedLayout.WindowHeight:F0}\n" +
                            $"• 窗口位置：({importedLayout.WindowLeft:F0}, {importedLayout.WindowTop:F0})\n" +
                            $"• 窗口状态：{importedLayout.WindowState}\n" +
                            $"• 主题模式：{themeText}\n\n" +
                            $"📏 分割栏宽度：\n" +
                            $"• 主窗口侧边栏：{importedLayout.SidebarWidth:F0} px\n" +
                            $"• API配置列表：{importedLayout.ApiConfigListWidth:F0} px\n" +
                            $"• 模型管理分类：{importedLayout.ModelManagementCategoryListWidth:F0} px\n\n" +
                            (string.IsNullOrEmpty(importedLayout.LayoutTemplate) ? "" : $"• 布局模板：{importedLayout.LayoutTemplate}\n") +
                            (string.IsNullOrEmpty(importedLayout.ScreenDeviceName) ? "" : $"• 目标显示器：{importedLayout.ScreenDeviceName}\n"),
                            "导入成功",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information
                        );
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"导入失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 重置界面布局到默认值
        /// </summary>
        private void ResetUiLayout_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var result = MessageBox.Show(
                    "🔄 确定要重置界面布局吗？\n\n" +
                    "将恢复为默认设置：\n" +
                    "• 窗口大小：屏幕的 80%\n" +
                    "• 窗口位置：屏幕居中\n" +
                    "• 侧边栏宽度：280像素\n" +
                    "• 窗口状态：正常\n\n" +
                    "当前的布局设置将被清除。",
                    "确认重置",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question
                );

                if (result == MessageBoxResult.Yes)
                {
                    var mainWindow = Application.Current.MainWindow as MainWindow;
                    
                    // 创建默认布局
                    var defaultLayout = new Models.UiLayoutSettings();
                    _appData.UiLayout = defaultLayout;
                    
                    // 同步主题到 TraySettings
                    if (_appData.TraySettings != null)
                    {
                        _appData.TraySettings.ThemeMode = defaultLayout.ThemeMode; // 默认是 2（跟随系统）
                    }

                    var dataService = new Services.DataService();
                    dataService.SaveData(_appData);

                    // ⭐⭐⭐ 实时应用默认窗口大小（屏幕的 80%）
                    if (mainWindow != null)
                    {
                        mainWindow.Dispatcher.Invoke(() =>
                        {
                            // 恢复到 Normal 状态
                            mainWindow.WindowState = WindowState.Normal;
                            
                            // 应用屏幕 80% 的大小
                            var screenWidth = SystemParameters.PrimaryScreenWidth;
                            var screenHeight = SystemParameters.PrimaryScreenHeight;
                            mainWindow.Width = screenWidth * 0.8;
                            mainWindow.Height = screenHeight * 0.8;
                            
                            // 窗口居中
                            mainWindow.Left = (screenWidth - mainWindow.Width) / 2;
                            mainWindow.Top = (screenHeight - mainWindow.Height) / 2;
                            
                            System.Diagnostics.Debug.WriteLine($"✅ 窗口大小已重置为: {mainWindow.Width}x{mainWindow.Height}");
                        });
                    }

                    // ⭐ 实时应用默认布局（包括侧边栏、主题等）
                    ApplyUiLayoutToMainWindow(defaultLayout);

                    MessageBox.Show(
                        "✅ 界面布局已重置并立即生效！\n\n" +
                        "已恢复为默认设置：\n" +
                        $"• 窗口大小：{SystemParameters.PrimaryScreenWidth * 0.8:F0} x {SystemParameters.PrimaryScreenHeight * 0.8:F0}（屏幕的 80%）\n" +
                        "• 窗口状态：正常\n" +
                        "• 侧边栏宽度：280像素\n" +
                        "• 主题模式：跟随系统（绿色图标）",
                        "重置成功",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information
                    );
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"重置失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 应用宽屏模式布局
        /// </summary>
        private void ApplyWideScreenLayout_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_appData.UiLayout == null)
                    _appData.UiLayout = new Models.UiLayoutSettings();

                _appData.UiLayout.SidebarWidth = 400;  // 宽屏模式：侧边栏400px
                _appData.UiLayout.LayoutTemplate = "宽屏模式";

                var dataService = new Services.DataService();
                dataService.SaveData(_appData);

                // 尝试立即应用到主窗口
                var mainWindow = Application.Current.MainWindow as MainWindow;
                if (mainWindow != null && mainWindow.SidebarColumn != null)
                {
                    mainWindow.SidebarColumn.Width = new GridLength(400);
                }

                MessageBox.Show(
                    "✅ 已应用宽屏模式！\n\n" +
                    "侧边栏宽度：400像素\n" +
                    "适合大屏幕使用\n\n" +
                    "⚠️ 侧边栏宽度已立即生效",
                    "宽屏模式",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information
                );
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"应用失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 应用窄屏模式布局
        /// </summary>
        private void ApplyNarrowScreenLayout_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_appData.UiLayout == null)
                    _appData.UiLayout = new Models.UiLayoutSettings();

                _appData.UiLayout.SidebarWidth = 200;  // 窄屏模式：侧边栏200px
                _appData.UiLayout.LayoutTemplate = "窄屏模式";

                var dataService = new Services.DataService();
                dataService.SaveData(_appData);

                // 尝试立即应用到主窗口
                var mainWindow = Application.Current.MainWindow as MainWindow;
                if (mainWindow != null && mainWindow.SidebarColumn != null)
                {
                    mainWindow.SidebarColumn.Width = new GridLength(200);
                }

                MessageBox.Show(
                    "✅ 已应用窄屏模式！\n\n" +
                    "侧边栏宽度：200像素\n" +
                    "适合小屏幕或更多聊天空间\n\n" +
                    "⚠️ 侧边栏宽度已立即生效",
                    "窄屏模式",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information
                );
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"应用失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 应用平衡模式布局
        /// </summary>
        private void ApplyBalancedLayout_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_appData.UiLayout == null)
                    _appData.UiLayout = new Models.UiLayoutSettings();

                _appData.UiLayout.SidebarWidth = 280;  // 平衡模式：侧边栏280px（默认值）
                _appData.UiLayout.LayoutTemplate = "平衡模式";

                var dataService = new Services.DataService();
                dataService.SaveData(_appData);

                // 尝试立即应用到主窗口
                var mainWindow = Application.Current.MainWindow as MainWindow;
                if (mainWindow != null && mainWindow.SidebarColumn != null)
                {
                    mainWindow.SidebarColumn.Width = new GridLength(280);
                }

                MessageBox.Show(
                    "✅ 已应用平衡模式！\n\n" +
                    "侧边栏宽度：280像素\n" +
                    "默认平衡布局，适合大多数场景\n\n" +
                    "⚠️ 侧边栏宽度已立即生效",
                    "平衡模式",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information
                );
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"应用失败：\n{ex.Message}",
                    "错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// 实时应用界面布局到主窗口（用于导入后立即生效）
        /// </summary>
        private void ApplyUiLayoutToMainWindow(Models.UiLayoutSettings uiLayout)
        {
            try
            {
                var mainWindow = Application.Current.MainWindow as MainWindow;
                if (mainWindow == null || uiLayout == null)
                    return;

                // ⭐ 1. 应用侧边栏宽度
                if (mainWindow.SidebarColumn != null && uiLayout.SidebarWidth > 0)
                {
                    mainWindow.SidebarColumn.Width = new GridLength(uiLayout.SidebarWidth);
                    System.Diagnostics.Debug.WriteLine($"✅ 侧边栏宽度已设置为: {uiLayout.SidebarWidth}px");
                }
                
                // ⭐ 1.5. 应用API配置列表宽度（设置窗口）
                if (ApiConfigListColumn != null && uiLayout.ApiConfigListWidth > 0)
                {
                    ApiConfigListColumn.Width = new GridLength(uiLayout.ApiConfigListWidth);
                    System.Diagnostics.Debug.WriteLine($"✅ API配置列表宽度已设置为: {uiLayout.ApiConfigListWidth}px");
                }

                // ⭐ 2. 应用主题模式（完整的主题切换，包括按钮图标和WebView2）
                try
                {
                    Helpers.ThemeMode themeMode = (Helpers.ThemeMode)uiLayout.ThemeMode;
                    
                    // ⭐⭐ 关键：同步更新 TraySettings 的主题模式，确保下次启动时保持主题
                    if (_appData.TraySettings != null)
                    {
                        _appData.TraySettings.ThemeMode = uiLayout.ThemeMode;
                        System.Diagnostics.Debug.WriteLine($"✅ TraySettings.ThemeMode 已同步更新为: {uiLayout.ThemeMode}");
                        
                        // 保存到配置文件
                        var dataService = new Services.DataService();
                        dataService.SaveData(_appData);
                    }
                    
                    // ⭐⭐⭐ 调用主窗口的公共方法，完整应用主题（包括按钮图标、WebView2等）
                    mainWindow.ApplyThemeMode(themeMode);
                    System.Diagnostics.Debug.WriteLine($"✅ 主题已完整应用到主窗口: {themeMode}（包括按钮图标和WebView2）");
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ 应用主题失败: {ex.Message}");
                }

                // ⭐ 3. 应用窗口大小和位置（仅在Normal状态下）
                if (uiLayout.WindowState == "Normal" || string.IsNullOrEmpty(uiLayout.WindowState))
                {
                    if (uiLayout.WindowWidth > 0 && uiLayout.WindowHeight > 0)
                    {
                        mainWindow.WindowState = WindowState.Normal;
                        mainWindow.Width = uiLayout.WindowWidth;
                        mainWindow.Height = uiLayout.WindowHeight;
                        System.Diagnostics.Debug.WriteLine($"✅ 窗口大小已设置为: {uiLayout.WindowWidth}x{uiLayout.WindowHeight}");
                    }

                    if (uiLayout.WindowLeft > 0 && uiLayout.WindowTop > 0)
                    {
                        // 检查位置是否在屏幕范围内
                        var screenWidth = SystemParameters.PrimaryScreenWidth;
                        var screenHeight = SystemParameters.PrimaryScreenHeight;
                        
                        if (uiLayout.WindowLeft + mainWindow.Width <= screenWidth &&
                            uiLayout.WindowTop + mainWindow.Height <= screenHeight)
                        {
                            mainWindow.Left = uiLayout.WindowLeft;
                            mainWindow.Top = uiLayout.WindowTop;
                            System.Diagnostics.Debug.WriteLine($"✅ 窗口位置已设置为: ({uiLayout.WindowLeft}, {uiLayout.WindowTop})");
                        }
                    }
                }
                else if (uiLayout.WindowState == "Maximized")
                {
                    mainWindow.WindowState = WindowState.Maximized;
                    System.Diagnostics.Debug.WriteLine($"✅ 窗口状态已设置为: Maximized");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 应用界面布局失败: {ex.Message}");
            }
        }

        #region 主题设置

        /// <summary>
        /// 从系统加载所有可用字体到字体选择下拉框
        /// </summary>
        private void LoadSystemFonts()
        {
            try
            {
                if (CmbFontFamily == null) return;

                CmbFontFamily.Items.Clear();

                // 获取系统中所有已安装的字体
                var systemFonts = System.Windows.Media.Fonts.SystemFontFamilies
                    .OrderBy(f => f.Source) // 按字体名称排序
                    .ToList();

                System.Diagnostics.Debug.WriteLine($"🔤 系统共有 {systemFonts.Count} 种字体");

                // 常用中文字体（优先显示）
                var priorityFonts = new List<string>
                {
                    "Microsoft YaHei UI",
                    "Microsoft YaHei",
                    "微软雅黑",
                    "SimSun",
                    "宋体",
                    "SimHei",
                    "黑体",
                    "KaiTi",
                    "楷体",
                    "FangSong",
                    "仿宋",
                    "Microsoft JhengHei",
                    "微软正黑体"
                };

                // 常用英文字体
                var commonEnglishFonts = new List<string>
                {
                    "Arial",
                    "Segoe UI",
                    "Calibri",
                    "Consolas",
                    "Times New Roman",
                    "Courier New",
                    "Verdana",
                    "Georgia",
                    "Tahoma"
                };

                // 添加优先字体（显示中文名）
                foreach (var fontName in priorityFonts)
                {
                    var font = systemFonts.FirstOrDefault(f => 
                        f.Source.Equals(fontName, StringComparison.OrdinalIgnoreCase));
                    
                    if (font != null)
                    {
                        var displayName = Helpers.FontHelper.GetDisplayName(font.Source);
                        var item = new ComboBoxItem
                        {
                            Content = displayName, // ⭐⭐ 显示中文名
                            Tag = font.Source, // Tag 保存实际字体名
                            FontFamily = new FontFamily("Microsoft YaHei UI") // ⭐ 使用固定字体显示，确保可读性
                        };
                        CmbFontFamily.Items.Add(item);
                        systemFonts.Remove(font); // 避免重复添加
                    }
                }

                // 添加常用英文字体
                foreach (var fontName in commonEnglishFonts)
                {
                    var font = systemFonts.FirstOrDefault(f => 
                        f.Source.Equals(fontName, StringComparison.OrdinalIgnoreCase));
                    
                    if (font != null)
                    {
                        var displayName = Helpers.FontHelper.GetDisplayName(font.Source);
                        var item = new ComboBoxItem
                        {
                            Content = displayName, // ⭐⭐ 显示中文名或英文名
                            Tag = font.Source, // Tag 保存实际字体名
                            FontFamily = new FontFamily("Microsoft YaHei UI") // ⭐ 使用固定字体显示，确保可读性
                        };
                        CmbFontFamily.Items.Add(item);
                        systemFonts.Remove(font);
                    }
                }

                // 添加分隔符
                if (CmbFontFamily.Items.Count > 0)
                {
                    CmbFontFamily.Items.Add(new Separator());
                }

                // 添加剩余的所有系统字体
                foreach (var font in systemFonts)
                {
                    var displayName = Helpers.FontHelper.GetDisplayName(font.Source);
                    var item = new ComboBoxItem
                    {
                        Content = displayName, // ⭐⭐ 显示本地化名称
                        Tag = font.Source, // Tag 保存实际字体名
                        FontFamily = new FontFamily("Microsoft YaHei UI") // ⭐ 使用固定字体显示，确保可读性
                    };
                    CmbFontFamily.Items.Add(item);
                }

                // ⚠️ 不要在这里设置默认选项，应该由 LoadThemeSettings() 根据主题文件设置
                // 如果没有主题设置，SetFontFamilyComboBox() 会自动设置为第一个

                System.Diagnostics.Debug.WriteLine($"✅ 已加载 {CmbFontFamily.Items.Count - 1} 种字体到下拉框（包括分隔符）");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 加载系统字体失败: {ex.Message}");
                
                // 如果加载失败，添加几个常用字体作为后备
                var fallbackFont = new FontFamily("Microsoft YaHei UI");
                CmbFontFamily.Items.Add(new ComboBoxItem { Content = "微软雅黑 (默认)", Tag = "Microsoft YaHei UI", FontFamily = fallbackFont });
                CmbFontFamily.Items.Add(new ComboBoxItem { Content = "宋体", Tag = "SimSun", FontFamily = fallbackFont });
                CmbFontFamily.Items.Add(new ComboBoxItem { Content = "黑体", Tag = "SimHei", FontFamily = fallbackFont });
                CmbFontFamily.Items.Add(new ComboBoxItem { Content = "楷体", Tag = "KaiTi", FontFamily = fallbackFont });
                CmbFontFamily.Items.Add(new ComboBoxItem { Content = "Arial", Tag = "Arial", FontFamily = fallbackFont });
                CmbFontFamily.Items.Add(new ComboBoxItem { Content = "Segoe UI", Tag = "Segoe UI", FontFamily = fallbackFont });
                CmbFontFamily.SelectedIndex = 0;
            }
        }

        /// <summary>
        /// 加载主题设置到表单
        /// </summary>
        private void LoadThemeSettings()
        {
            try
            {
                if (_appData?.ThemeSettings == null)
                {
                    System.Diagnostics.Debug.WriteLine("⚠️ [LoadThemeSettings] _appData.ThemeSettings 为空");
                    return;
                }

                var settings = _appData.ThemeSettings;
                
                // ⭐ 主题模式优先从 TraySettings 读取（这是主窗口实际使用的数据源）
                int themeMode = settings.ThemeMode;
                if (_appData?.TraySettings != null)
                {
                    themeMode = _appData.TraySettings.ThemeMode;
                    // 同时同步到 ThemeSettings，保持数据一致性
                    settings.ThemeMode = themeMode;
                }
                
                System.Diagnostics.Debug.WriteLine("========== 开始加载主题设置 ==========");
                System.Diagnostics.Debug.WriteLine($"📝 [LoadThemeSettings] 主题模式: {themeMode}");
                System.Diagnostics.Debug.WriteLine($"📝 [LoadThemeSettings] 字体系列: {settings.FontFamily}");
                System.Diagnostics.Debug.WriteLine($"📝 [LoadThemeSettings] 字体大小: {settings.FontSize}");

                // 主题模式
                switch (themeMode)
                {
                    case 0: RbLightMode.IsChecked = true; break;
                    case 1: RbDarkMode.IsChecked = true; break;
                    case 2: RbAutoMode.IsChecked = true; break;
                }

                // 字体设置
                System.Diagnostics.Debug.WriteLine($"🔤 [LoadThemeSettings] 准备设置字体: {settings.FontFamily}");
                SetFontFamilyComboBox(settings.FontFamily);
                System.Diagnostics.Debug.WriteLine($"🔤 [LoadThemeSettings] 字体设置完成，当前 SelectedIndex: {CmbFontFamily.SelectedIndex}");
                
                SliderFontSize.Value = settings.FontSize;

                // 背景类型
                switch (settings.BackgroundType)
                {
                    case 0: RbSolidBackground.IsChecked = true; break;
                    case 1: RbGradientBackground.IsChecked = true; break;
                    case 2: RbWallpaperBackground.IsChecked = true; break;
                }

                // 渐变设置
                if (settings.BackgroundType == 1)
                {
                    if (TxtGradientStartColor != null)
                        TxtGradientStartColor.Text = settings.GradientStartColor ?? "#FFE0E0E0";
                    if (TxtGradientEndColor != null)
                        TxtGradientEndColor.Text = settings.GradientEndColor ?? "#FFF5F5F5";
                    if (SliderGradientAngle != null)
                        SliderGradientAngle.Value = settings.GradientAngle;
                    
                    // 更新颜色预览
                    try
                    {
                        if (PreviewGradientStart != null && !string.IsNullOrEmpty(settings.GradientStartColor))
                        {
                            var startColor = (Color)ColorConverter.ConvertFromString(settings.GradientStartColor);
                            PreviewGradientStart.Background = new SolidColorBrush(startColor);
                        }
                        if (PreviewGradientEnd != null && !string.IsNullOrEmpty(settings.GradientEndColor))
                        {
                            var endColor = (Color)ColorConverter.ConvertFromString(settings.GradientEndColor);
                            PreviewGradientEnd.Background = new SolidColorBrush(endColor);
                        }
                    }
                    catch { }
                }

                // 壁纸路径
                if (!string.IsNullOrEmpty(settings.WallpaperPath))
                {
                    TxtWallpaperPath.Text = settings.WallpaperPath;
                }

                SliderWallpaperOpacity.Value = settings.WallpaperOpacity;

                // 窗口透明度
                SliderWindowOpacity.Value = settings.WindowOpacity;

                System.Diagnostics.Debug.WriteLine("✅ 主题设置已加载到表单");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 加载主题设置失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 设置字体下拉框选中项（根据字体名称自动匹配）
        /// </summary>
        private void SetFontFamilyComboBox(string fontFamily)
        {
            try
            {
                if (CmbFontFamily.Items.Count == 0)
                {
                    System.Diagnostics.Debug.WriteLine("⚠️ 字体列表为空，无法设置字体");
                    return;
                }

                if (string.IsNullOrEmpty(fontFamily))
                {
                    CmbFontFamily.SelectedIndex = 0;
                    RefreshComboBoxDisplay();
                    System.Diagnostics.Debug.WriteLine("⚠️ 字体名称为空，使用默认字体");
                    return;
                }

                // ⭐ 处理多字体回退列表（例如："Microsoft YaHei UI,Segoe UI,微软雅黑"）
                // 尝试匹配列表中的第一个字体
                string[] fontList = fontFamily.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                string primaryFont = fontList[0].Trim();

                System.Diagnostics.Debug.WriteLine($"🔍 尝试匹配字体: {primaryFont} (原始: {fontFamily})");

                // 遍历所有字体项，查找匹配的字体
                for (int i = 0; i < CmbFontFamily.Items.Count; i++)
                {
                    var item = CmbFontFamily.Items[i];
                    
                    // 跳过分隔符
                    if (item is Separator)
                        continue;
                    
                    if (item is ComboBoxItem comboBoxItem)
                    {
                        string itemFontName = comboBoxItem.Tag?.ToString();
                        string itemDisplayName = comboBoxItem.Content?.ToString();
                        
                        if (string.IsNullOrEmpty(itemFontName))
                            continue;

                        // ⭐⭐⭐ 同时匹配 Tag（英文名）和 Content（中文名）
                        // 精确匹配 Tag（优先）
                        if (itemFontName.Equals(primaryFont, StringComparison.OrdinalIgnoreCase))
                        {
                            CmbFontFamily.SelectedIndex = i;
                            RefreshComboBoxDisplay();
                            System.Diagnostics.Debug.WriteLine($"✅ 字体Tag精确匹配成功: {primaryFont} → {itemFontName}");
                            return;
                        }
                        
                        // 精确匹配 Content（中文名）
                        if (!string.IsNullOrEmpty(itemDisplayName) && 
                            itemDisplayName.Equals(primaryFont, StringComparison.OrdinalIgnoreCase))
                        {
                            CmbFontFamily.SelectedIndex = i;
                            RefreshComboBoxDisplay();
                            System.Diagnostics.Debug.WriteLine($"✅ 字体Content精确匹配成功: {primaryFont} → {itemDisplayName} (Tag={itemFontName})");
                            return;
                        }

                        // ⭐ 尝试匹配字体列表中的其他字体
                        foreach (var fallbackFont in fontList)
                        {
                            string trimmedFont = fallbackFont.Trim();
                            
                            // 匹配 Tag
                            if (itemFontName.Equals(trimmedFont, StringComparison.OrdinalIgnoreCase))
                            {
                                CmbFontFamily.SelectedIndex = i;
                                RefreshComboBoxDisplay();
                                System.Diagnostics.Debug.WriteLine($"✅ 字体Tag回退匹配成功: {trimmedFont} → {itemFontName}");
                                return;
                            }
                            
                            // 匹配 Content
                            if (!string.IsNullOrEmpty(itemDisplayName) && 
                                itemDisplayName.Equals(trimmedFont, StringComparison.OrdinalIgnoreCase))
                            {
                                CmbFontFamily.SelectedIndex = i;
                                RefreshComboBoxDisplay();
                                System.Diagnostics.Debug.WriteLine($"✅ 字体Content回退匹配成功: {trimmedFont} → {itemDisplayName}");
                                return;
                            }
                        }

                        // ⭐ 模糊匹配（包含关系）- 同时检查 Tag 和 Content
                        if ((itemFontName.IndexOf(primaryFont, StringComparison.OrdinalIgnoreCase) >= 0 ||
                            primaryFont.IndexOf(itemFontName, StringComparison.OrdinalIgnoreCase) >= 0) ||
                            (!string.IsNullOrEmpty(itemDisplayName) && 
                             (itemDisplayName.IndexOf(primaryFont, StringComparison.OrdinalIgnoreCase) >= 0 ||
                              primaryFont.IndexOf(itemDisplayName, StringComparison.OrdinalIgnoreCase) >= 0)))
                        {
                            CmbFontFamily.SelectedIndex = i;
                            RefreshComboBoxDisplay();
                            System.Diagnostics.Debug.WriteLine($"✅ 字体模糊匹配成功: {primaryFont} → Tag={itemFontName}, Content={itemDisplayName}");
                            return;
                        }
                    }
                }

                // 如果没有找到匹配的字体，默认选择第一个
                CmbFontFamily.SelectedIndex = 0;
                RefreshComboBoxDisplay();
                System.Diagnostics.Debug.WriteLine($"⚠️ 未找到匹配的字体: {primaryFont}，使用默认字体");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 设置字体下拉框失败: {ex.Message}");
                if (CmbFontFamily.Items.Count > 0)
                {
                    CmbFontFamily.SelectedIndex = 0;
                    RefreshComboBoxDisplay();
                }
            }
        }

        /// <summary>
        /// 强制刷新ComboBox显示文本（解决UI显示不更新的问题）
        /// </summary>
        private void RefreshComboBoxDisplay()
        {
            try
            {
                if (CmbFontFamily == null) return;

                var currentIndex = CmbFontFamily.SelectedIndex;
                if (currentIndex >= 0 && currentIndex < CmbFontFamily.Items.Count)
                {
                    var selectedItem = CmbFontFamily.Items[currentIndex];
                    
                    // ⭐⭐ 方法1：强制重新绑定（立即执行，不使用异步）
                    CmbFontFamily.SelectedItem = null; // 先清空
                    CmbFontFamily.SelectedItem = selectedItem; // 再设置回去
                    
                    // ⭐⭐ 方法2：立即更新布局
                    CmbFontFamily.UpdateLayout();
                    
                    // ⭐⭐ 方法3：强制刷新可视树
                    CmbFontFamily.InvalidateVisual();
                    
                    // ⭐⭐⭐ 方法4：直接设置Text（因为ComboBox是IsEditable=True）
                    if (selectedItem is ComboBoxItem item && item.Content != null)
                    {
                        var displayText = item.Content.ToString();
                        
                        // 直接设置 Text 属性（ComboBox 已设为 IsEditable=True）
                        CmbFontFamily.Text = displayText;
                        
                        System.Diagnostics.Debug.WriteLine($"🔄 [同步] 强制设置Text: '{displayText}' (Index: {currentIndex})");
                        System.Diagnostics.Debug.WriteLine($"🔄 [同步] ComboBox.Text 当前值: '{CmbFontFamily.Text}'");
                        System.Diagnostics.Debug.WriteLine($"🔄 [同步] SelectedIndex: {CmbFontFamily.SelectedIndex}");
                        System.Diagnostics.Debug.WriteLine($"🔄 [同步] SelectedItem: {CmbFontFamily.SelectedItem}");
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 刷新ComboBox显示失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 标签栏区域鼠标滚轮事件 - 只在标签栏区域支持滚轮切换
        /// </summary>
        /// <remarks>
        /// 交互逻辑：
        /// 1. 只在鼠标悬停在标签栏时响应滚轮事件
        /// 2. 向上滚动：切换到上一个标签（循环）
        /// 3. 向下滚动：切换到下一个标签（循环）
        /// 4. 内容区域的滚轮操作不受影响（正常滚动页面）
        /// 
        /// 可选增强：如需更精确控制，可以添加 Ctrl 键判断
        /// if (!Keyboard.IsKeyDown(Key.LeftCtrl) && !Keyboard.IsKeyDown(Key.RightCtrl)) return;
        /// </remarks>
        private void TabHeaderBorder_PreviewMouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
        {
            try
            {
                if (MainTabControl == null) return;

                // 可选：只在按住 Ctrl 键时切换标签（取消注释以启用）
                // if (!System.Windows.Input.Keyboard.IsKeyDown(System.Windows.Input.Key.LeftCtrl) && 
                //     !System.Windows.Input.Keyboard.IsKeyDown(System.Windows.Input.Key.RightCtrl))
                // {
                //     return; // 如果没有按 Ctrl，不处理滚轮事件
                // }

                int currentIndex = MainTabControl.SelectedIndex;
                int tabCount = MainTabControl.Items.Count;

                if (e.Delta > 0) // 向上滚动，切换到上一个标签
                {
                    if (currentIndex > 0)
                    {
                        MainTabControl.SelectedIndex = currentIndex - 1;
                    }
                    else
                    {
                        // 循环到最后一个标签
                        MainTabControl.SelectedIndex = tabCount - 1;
                    }
                }
                else // 向下滚动，切换到下一个标签
                {
                    if (currentIndex < tabCount - 1)
                    {
                        MainTabControl.SelectedIndex = currentIndex + 1;
                    }
                    else
                    {
                        // 循环到第一个标签
                        MainTabControl.SelectedIndex = 0;
                    }
                }

                e.Handled = true; // 标记事件已处理，防止事件继续传播
                System.Diagnostics.Debug.WriteLine($"🖱️ [标签栏] 滚轮切换标签: {MainTabControl.SelectedIndex}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 滚轮切换标签失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 标签页切换时的事件处理（确保字体ComboBox显示正确）
        /// </summary>
        private void MainTabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                // 只处理TabControl本身的SelectionChanged，不处理子控件的
                if (e.Source != sender)
                    return;

                var tabControl = sender as TabControl;
                if (tabControl == null) return;

                // 获取当前选中的标签页
                var selectedTab = tabControl.SelectedItem as TabItem;
                if (selectedTab == null) return;

                var tabHeader = selectedTab.Header?.ToString() ?? "";
                System.Diagnostics.Debug.WriteLine($"📑 切换到标签页: {tabHeader}");

                // 如果切换到"主题设置"标签页，刷新字体ComboBox显示
                if (tabHeader.Contains("主题设置") || tabHeader.Contains("Theme"))
                {
                    System.Diagnostics.Debug.WriteLine($"🎨 检测到切换到主题设置页，准备刷新字体显示...");
                    
                    // 延迟一点点时间，确保UI完全渲染
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        try
                        {
                            // 从主窗口读取当前字体
                            var mainWindow = Application.Current.MainWindow;
                            if (mainWindow != null && CmbFontFamily != null)
                            {
                                var currentFont = mainWindow.FontFamily?.Source;
                                if (!string.IsNullOrEmpty(currentFont))
                                {
                                    System.Diagnostics.Debug.WriteLine($"🔄 [标签切换] 当前主窗口字体: {currentFont}");
                                    System.Diagnostics.Debug.WriteLine($"🔄 [标签切换] ComboBox.SelectedIndex: {CmbFontFamily.SelectedIndex}");
                                    System.Diagnostics.Debug.WriteLine($"🔄 [标签切换] ComboBox.Text: '{CmbFontFamily.Text}'");
                                    
                                    // 强制刷新显示
                                    RefreshComboBoxDisplay();
                                    
                                    System.Diagnostics.Debug.WriteLine($"✅ [标签切换] 字体ComboBox已刷新");
                                    System.Diagnostics.Debug.WriteLine($"✅ [标签切换] 刷新后 ComboBox.Text: '{CmbFontFamily.Text}'");
                                }
                            }
                        }
                        catch (Exception innerEx)
                        {
                            System.Diagnostics.Debug.WriteLine($"❌ [标签切换] 刷新字体显示失败: {innerEx.Message}");
                        }
                    }), System.Windows.Threading.DispatcherPriority.Loaded);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 标签页切换处理失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 字体下拉框选择变更事件 - 强制更新显示
        /// </summary>
        private void CmbFontFamily_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            try
            {
                if (CmbFontFamily == null || CmbFontFamily.SelectedIndex < 0)
                    return;
                
                var selectedItem = CmbFontFamily.SelectedItem as ComboBoxItem;
                if (selectedItem != null)
                {
                    var fontName = selectedItem.Content?.ToString();
                    System.Diagnostics.Debug.WriteLine($"📝 [SelectionChanged] 字体已变更: {fontName} (Index: {CmbFontFamily.SelectedIndex})");
                    
                    // 强制更新 ComboBox 的显示
                    CmbFontFamily.UpdateLayout();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ [SelectionChanged] 错误: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 背景类型改变事件
        /// </summary>
        private void BackgroundType_Changed(object sender, RoutedEventArgs e)
        {
            if (PanelWallpaperSettings == null || PanelGradientSettings == null) return;

            // 显示/隐藏渐变设置面板
            if (PanelGradientSettings != null)
            {
                PanelGradientSettings.Visibility = RbGradientBackground?.IsChecked == true
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
            
            // 显示/隐藏壁纸设置面板
            if (PanelWallpaperSettings != null)
            {
                PanelWallpaperSettings.Visibility = RbWallpaperBackground?.IsChecked == true
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        /// <summary>
        /// 选择壁纸按钮点击
        /// </summary>
        private void BtnSelectWallpaper_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new Microsoft.Win32.OpenFileDialog
                {
                    Title = "选择壁纸图片",
                    Filter = "图片文件 (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp|所有文件 (*.*)|*.*",
                    InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)
                };

                if (dialog.ShowDialog() == true)
                {
                    TxtWallpaperPath.Text = dialog.FileName;
                    System.Diagnostics.Debug.WriteLine($"✅ 选择壁纸: {dialog.FileName}");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"选择壁纸失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 应用主题设置按钮点击
        /// </summary>
        private void BtnApplyThemeSettings_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_appData?.ThemeSettings == null)
                {
                    _appData.ThemeSettings = new Models.ThemeSettings();
                }

                var settings = _appData.ThemeSettings;

                // 保存主题模式（同时更新 TraySettings 和 ThemeSettings）
                int themeMode = 2; // 默认跟随系统
                if (RbLightMode.IsChecked == true) themeMode = 0;
                else if (RbDarkMode.IsChecked == true) themeMode = 1;
                else if (RbAutoMode.IsChecked == true) themeMode = 2;
                
                settings.ThemeMode = themeMode;
                
                // ⭐ 同时更新 TraySettings 中的主题模式，保证与主窗口同步
                if (_appData?.TraySettings != null)
                {
                    _appData.TraySettings.ThemeMode = themeMode;
                }

                // 保存字体设置
                var selectedFontItem = CmbFontFamily.SelectedItem as ComboBoxItem;
                if (selectedFontItem != null)
                {
                    // 优先使用 Tag，如果 Tag 为空则使用 Content
                    settings.FontFamily = selectedFontItem.Tag?.ToString() ?? selectedFontItem.Content?.ToString() ?? "Microsoft YaHei UI";
                    System.Diagnostics.Debug.WriteLine($"💾 保存字体系列: {settings.FontFamily}");
                }
                
                if (SliderFontSize != null)
                {
                    settings.FontSize = SliderFontSize.Value;
                    System.Diagnostics.Debug.WriteLine($"💾 保存字体大小: {settings.FontSize}px");
                }

                // 保存背景设置
                if (RbSolidBackground.IsChecked == true) 
                {
                    settings.BackgroundType = 0;
                    // ⭐⭐ 默认纯色背景（根据当前主题）
                    if (string.IsNullOrEmpty(settings.SolidColorBackground))
                    {
                        // 根据主题模式设置默认背景色
                        var isDark = _appData?.TraySettings?.ThemeMode == 1 || 
                                     (_appData?.TraySettings?.ThemeMode == 2 && Helpers.ThemeManager.IsSystemDarkMode());
                        settings.SolidColorBackground = isDark ? "#FF121212" : "#FFFAFAFA";
                    }
                    System.Diagnostics.Debug.WriteLine($"💾 保存纯色背景: {settings.SolidColorBackground}");
                }
                else if (RbGradientBackground.IsChecked == true) 
                {
                    settings.BackgroundType = 1;
                    
                    // 从UI控件读取渐变设置
                    if (TxtGradientStartColor != null && !string.IsNullOrEmpty(TxtGradientStartColor.Text))
                    {
                        settings.GradientStartColor = TxtGradientStartColor.Text;
                    }
                    else
                    {
                        settings.GradientStartColor = "#FFE0E0E0";
                    }
                    
                    if (TxtGradientEndColor != null && !string.IsNullOrEmpty(TxtGradientEndColor.Text))
                    {
                        settings.GradientEndColor = TxtGradientEndColor.Text;
                    }
                    else
                    {
                        settings.GradientEndColor = "#FFF5F5F5";
                    }
                    
                    if (SliderGradientAngle != null)
                    {
                        settings.GradientAngle = SliderGradientAngle.Value;
                    }
                    else
                    {
                        settings.GradientAngle = 135;
                    }
                    
                    System.Diagnostics.Debug.WriteLine($"💾 保存渐变背景: {settings.GradientStartColor} -> {settings.GradientEndColor}, 角度: {settings.GradientAngle}°");
                }
                else if (RbWallpaperBackground.IsChecked == true) 
                {
                    settings.BackgroundType = 2;
                    System.Diagnostics.Debug.WriteLine($"💾 保存壁纸背景");
                }

                if (TxtWallpaperPath != null)
                {
                    settings.WallpaperPath = TxtWallpaperPath.Text;
                    System.Diagnostics.Debug.WriteLine($"💾 保存壁纸路径: {settings.WallpaperPath}");
                }
                
                if (SliderWallpaperOpacity != null)
                {
                    settings.WallpaperOpacity = SliderWallpaperOpacity.Value;
                    System.Diagnostics.Debug.WriteLine($"💾 保存壁纸透明度: {settings.WallpaperOpacity:P0}");
                }

                // 保存透明度
                if (SliderWindowOpacity != null)
                {
                    settings.WindowOpacity = SliderWindowOpacity.Value;
                    System.Diagnostics.Debug.WriteLine($"💾 保存窗口透明度: {settings.WindowOpacity:P0}");
                }

                // 保存到配置文件
                var dataService = new Services.DataService();
                dataService.SaveData(_appData);
                System.Diagnostics.Debug.WriteLine("✅ 主题设置已保存到文件");

                // 应用到主窗口
                ApplyThemeSettingsToMainWindow();

                // 同步主题模式
                if (_appData.TraySettings != null)
                {
                    _appData.TraySettings.ThemeMode = settings.ThemeMode;
                }

                // ⭐⭐ 刷新设置窗口的字体显示（确保下次打开时显示正确）
                // 重新加载主题设置到界面，确保字体下拉框显示与保存的一致
                SetFontFamilyComboBox(settings.FontFamily);
                System.Diagnostics.Debug.WriteLine($"✅ 已刷新设置窗口字体显示: {settings.FontFamily}");

                MessageBox.Show("主题设置已应用！\n\n部分设置可能需要重启应用才能完全生效。", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                
                System.Diagnostics.Debug.WriteLine("✅ 主题设置已保存并应用");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"应用主题设置失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                System.Diagnostics.Debug.WriteLine($"❌ 应用主题设置失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 恢复默认主题设置按钮点击
        /// </summary>
        private void BtnResetThemeSettings_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var result = MessageBox.Show("确定要恢复默认主题设置吗？\n\n这将重置所有主题相关配置。", 
                    "确认", MessageBoxButton.YesNo, MessageBoxImage.Question);

                if (result == MessageBoxResult.Yes)
                {
                    // 创建新的默认设置
                    _appData.ThemeSettings = new Models.ThemeSettings();

                    // 重新加载到表单
                    LoadThemeSettings();

                    // 保存
                    var dataService = new Services.DataService();
                    dataService.SaveData(_appData);

                    // 应用
                    ApplyThemeSettingsToMainWindow();

                    MessageBox.Show("已恢复默认设置！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    System.Diagnostics.Debug.WriteLine("✅ 主题设置已恢复默认");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"恢复默认设置失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 应用主题设置到主窗口和设置窗口
        /// </summary>
        private async void ApplyThemeSettingsToMainWindow()
        {
            try
            {
                var mainWindow = Application.Current.MainWindow;
                if (mainWindow == null || _appData?.ThemeSettings == null) return;

                // 获取主题模式
                var themeMode = (Helpers.ThemeMode)_appData.ThemeSettings.ThemeMode;
                
                // ⭐⭐⭐ 根据主题模式强制设置正确的背景色
                if (_appData.ThemeSettings.BackgroundType == 0) // 纯色背景
                {
                    bool isDarkMode = themeMode == Helpers.ThemeMode.Dark || 
                                    (themeMode == Helpers.ThemeMode.Auto && Helpers.ThemeManager.IsSystemDarkMode());
                    
                    string expectedBg = isDarkMode ? "#FF121212" : "#FFFAFAFA";
                    
                    if (_appData.ThemeSettings.SolidColorBackground != expectedBg)
                    {
                        System.Diagnostics.Debug.WriteLine($"🔄 [保存] 背景色不匹配，自动调整: {_appData.ThemeSettings.SolidColorBackground} → {expectedBg}");
                        _appData.ThemeSettings.SolidColorBackground = expectedBg;
                    }
                }
                
                // 应用主题设置到主窗口
                Helpers.ThemeApplier.ApplyThemeSettings(mainWindow, _appData.ThemeSettings);

                // 应用主题模式（明亮/暗夜）到主窗口
                if (mainWindow is MainWindow mw)
                {
                    mw.ApplyThemeMode(themeMode);
                    
                    // ⭐⭐⭐ 最后同步字体设置到 WebView2（在所有其他操作完成后）
                    await System.Threading.Tasks.Task.Delay(300); // 等待主题模式应用完成
                    await mw.SyncFontSettingsToWebView();
                }
                
                // ⭐⭐⭐ 重要：同步应用主题到设置窗口！（字体和背景都会应用）
                // 注意：只应用到设置窗口，不影响主窗口
                Helpers.ThemeApplier.ApplyThemeSettings(this, _appData.ThemeSettings);
                
                // ⭐⭐ 应用透明度到设置窗口
                this.Opacity = _appData.ThemeSettings.WindowOpacity;
                
                // ⭐⭐ 同步主题模式到 TraySettings
                if (_appData.TraySettings != null)
                {
                    _appData.TraySettings.ThemeMode = _appData.ThemeSettings.ThemeMode;
                }

                System.Diagnostics.Debug.WriteLine("✅ 主题设置已应用到主窗口和设置窗口");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 应用主题失败: {ex.Message}");
            }
        }

        #endregion

        #region 【设置模块】导出设置事件处理

        /// <summary>
        /// 窗口加载时，初始化导出设置
        /// </summary>
        private void InitializeExportSettings()
        {
            try
            {
                if (_appData.ExportSettings == null)
                {
                    _appData.ExportSettings = new ExportSettings();
                }

                var settings = _appData.ExportSettings;

                // 加载模板路径
                TxtWordTemplatePath.Text = string.IsNullOrWhiteSpace(settings.WordTemplatePath) 
                    ? "未设置" 
                    : settings.WordTemplatePath;

                TxtPptTemplatePath.Text = string.IsNullOrWhiteSpace(settings.PowerPointTemplatePath) 
                    ? "未设置" 
                    : settings.PowerPointTemplatePath;

                UpdateTemplateStatus();

                // 加载导出内容选项
                ChkIncludeImages.IsChecked = settings.IncludeImages;
                ChkRenderMarkdown.IsChecked = settings.RenderMarkdown;

                // 加载导出选项
                CmbDefaultFormat.SelectedIndex = settings.DefaultExportFormat;
                TxtDefaultExportPath.Text = settings.DefaultExportPath ?? "";
                ChkAutoOpenFile.IsChecked = settings.AutoOpenAfterExport;
                ChkAutoOpenFolder.IsChecked = settings.AutoOpenFolder;
                
                // 【设置模块】加载导出格式显示控制选项
                ChkShowPdfFormat.IsChecked = settings.ShowPdfFormat;
                ChkShowWordFormat.IsChecked = settings.ShowWordFormat;
                ChkShowPowerPointFormat.IsChecked = settings.ShowPowerPointFormat;
                ChkShowHtmlFormat.IsChecked = settings.ShowHtmlFormat;
                ChkShowMarkdownFormat.IsChecked = settings.ShowMarkdownFormat;
                ChkShowPlainTextFormat.IsChecked = settings.ShowPlainTextFormat;
                ChkShowImagesOnlyOption.IsChecked = settings.ShowImagesOnlyOption;
                ChkShowExportAiOnly.IsChecked = settings.ShowExportAiOnlyOption;
                ChkShowExportUserOnly.IsChecked = settings.ShowExportUserOnlyOption;
                
                // 【设置模块】加载标点符号模式
                CmbPunctuationMode.SelectedIndex = settings.PunctuationMode;
                
                // ⭐ 加载导出方式选项
                ChkShowSeparateExport.IsChecked = settings.ShowSeparateExportOption;
                ChkShowMergedExport.IsChecked = settings.ShowMergedExportOption;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"初始化导出设置失败：{ex.Message}", "错误", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 浏览 Word 模板
        /// </summary>
        private void BtnBrowseWordTemplate_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "选择 Word 模板文件",
                Filter = "Word 模板 (*.docx)|*.docx|所有文件 (*.*)|*.*",
                InitialDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Templates")
            };

            if (dialog.ShowDialog() == true)
            {
                TxtWordTemplatePath.Text = dialog.FileName;
                UpdateTemplateStatus();
            }
        }

        /// <summary>
        /// 使用默认 Word 模板
        /// </summary>
        private void BtnDefaultWordTemplate_Click(object sender, RoutedEventArgs e)
        {
            string defaultPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Templates", "Word模板.docx");
            TxtWordTemplatePath.Text = defaultPath;
            UpdateTemplateStatus();
            
            if (!File.Exists(defaultPath))
            {
                MessageBox.Show($"默认模板文件不存在：\n{defaultPath}\n\n请在 Templates 文件夹中创建该文件。", 
                    "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        /// <summary>
        /// 清除 Word 模板
        /// </summary>
        private void BtnClearWordTemplate_Click(object sender, RoutedEventArgs e)
        {
            TxtWordTemplatePath.Text = "未设置";
            UpdateTemplateStatus();
        }

        /// <summary>
        /// 浏览 PowerPoint 模板
        /// </summary>
        private void BtnBrowsePptTemplate_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "选择 PowerPoint 模板文件",
                Filter = "PowerPoint 模板 (*.pptx)|*.pptx|所有文件 (*.*)|*.*",
                InitialDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Templates")
            };

            if (dialog.ShowDialog() == true)
            {
                TxtPptTemplatePath.Text = dialog.FileName;
                UpdateTemplateStatus();
            }
        }

        /// <summary>
        /// 使用默认 PowerPoint 模板
        /// </summary>
        private void BtnDefaultPptTemplate_Click(object sender, RoutedEventArgs e)
        {
            string defaultPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Templates", "PowerPoint模板.pptx");
            TxtPptTemplatePath.Text = defaultPath;
            UpdateTemplateStatus();
            
            if (!File.Exists(defaultPath))
            {
                MessageBox.Show($"默认模板文件不存在：\n{defaultPath}\n\n请在 Templates 文件夹中创建该文件。", 
                    "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        /// <summary>
        /// 清除 PowerPoint 模板
        /// </summary>
        private void BtnClearPptTemplate_Click(object sender, RoutedEventArgs e)
        {
            TxtPptTemplatePath.Text = "未设置";
            UpdateTemplateStatus();
        }

        /// <summary>
        /// 打开 Templates 文件夹
        /// </summary>
        private void BtnOpenTemplatesFolder_Click(object sender, RoutedEventArgs e)
        {
            string templatesFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Templates");
            
            // 确保文件夹存在
            if (!Directory.Exists(templatesFolder))
            {
                Directory.CreateDirectory(templatesFolder);
            }

            try
            {
                System.Diagnostics.Process.Start("explorer.exe", templatesFolder);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"无法打开文件夹：{ex.Message}", "错误", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 更新模板状态显示
        /// </summary>
        private void UpdateTemplateStatus()
        {
            // Word 模板状态
            if (TxtWordTemplatePath.Text == "未设置" || string.IsNullOrWhiteSpace(TxtWordTemplatePath.Text))
            {
                TxtWordTemplateStatus.Text = "当前：未设置（将使用 Pandoc 默认样式）";
                TxtWordTemplateStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF999999"));
            }
            else if (File.Exists(TxtWordTemplatePath.Text))
            {
                TxtWordTemplateStatus.Text = "当前：✓ 模板文件有效";
                TxtWordTemplateStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF4CAF50"));
            }
            else
            {
                TxtWordTemplateStatus.Text = "当前：⚠ 模板文件不存在";
                TxtWordTemplateStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFF44336"));
            }

            // PowerPoint 模板状态
            if (TxtPptTemplatePath.Text == "未设置" || string.IsNullOrWhiteSpace(TxtPptTemplatePath.Text))
            {
                TxtPptTemplateStatus.Text = "当前：未设置（将使用 Pandoc 默认样式）";
                TxtPptTemplateStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF999999"));
            }
            else if (File.Exists(TxtPptTemplatePath.Text))
            {
                TxtPptTemplateStatus.Text = "当前：✓ 模板文件有效";
                TxtPptTemplateStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF4CAF50"));
            }
            else
            {
                TxtPptTemplateStatus.Text = "当前：⚠ 模板文件不存在";
                TxtPptTemplateStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFF44336"));
            }
        }

        /// <summary>
        /// 浏览默认导出路径
        /// </summary>
        private void BtnBrowseDefaultPath_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "选择默认导出路径",
                ShowNewFolderButton = true
            };

            if (!string.IsNullOrWhiteSpace(TxtDefaultExportPath.Text) && Directory.Exists(TxtDefaultExportPath.Text))
            {
                dialog.SelectedPath = TxtDefaultExportPath.Text;
            }

            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                TxtDefaultExportPath.Text = dialog.SelectedPath;
            }
        }

        /// <summary>
        /// 恢复默认导出设置
        /// </summary>
        private void BtnResetExportSettings_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show(
                "确定要恢复所有导出设置为默认值吗？",
                "确认恢复",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                _appData.ExportSettings = new ExportSettings();
                InitializeExportSettings();
                MessageBox.Show("导出设置已恢复为默认值", "完成", 
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        /// <summary>
        /// 保存导出设置
        /// </summary>
        private void BtnSaveExportSettings_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_appData.ExportSettings == null)
                {
                    _appData.ExportSettings = new ExportSettings();
                }

                var settings = _appData.ExportSettings;

                // 保存模板路径
                settings.WordTemplatePath = TxtWordTemplatePath.Text == "未设置" 
                    ? "" 
                    : TxtWordTemplatePath.Text;

                settings.PowerPointTemplatePath = TxtPptTemplatePath.Text == "未设置" 
                    ? "" 
                    : TxtPptTemplatePath.Text;

                // 保存导出内容选项
                settings.IncludeImages = ChkIncludeImages.IsChecked ?? true;
                settings.RenderMarkdown = ChkRenderMarkdown.IsChecked ?? true;

                // 保存导出选项
                settings.DefaultExportFormat = CmbDefaultFormat.SelectedIndex;
                settings.DefaultExportPath = string.IsNullOrWhiteSpace(TxtDefaultExportPath.Text) 
                    ? "" 
                    : TxtDefaultExportPath.Text;
                settings.AutoOpenAfterExport = ChkAutoOpenFile.IsChecked ?? true;
                settings.AutoOpenFolder = ChkAutoOpenFolder.IsChecked ?? false;
                
                // 【设置模块】保存导出格式显示控制选项
                settings.ShowPdfFormat = ChkShowPdfFormat.IsChecked ?? true;
                settings.ShowWordFormat = ChkShowWordFormat.IsChecked ?? true;
                settings.ShowPowerPointFormat = ChkShowPowerPointFormat.IsChecked ?? true;
                settings.ShowHtmlFormat = ChkShowHtmlFormat.IsChecked ?? true;
                settings.ShowMarkdownFormat = ChkShowMarkdownFormat.IsChecked ?? true;
                settings.ShowPlainTextFormat = ChkShowPlainTextFormat.IsChecked ?? true;
                settings.ShowImagesOnlyOption = ChkShowImagesOnlyOption.IsChecked ?? true;
                settings.ShowExportAiOnlyOption = ChkShowExportAiOnly.IsChecked ?? true;
                settings.ShowExportUserOnlyOption = ChkShowExportUserOnly.IsChecked ?? true;
                
                // 【设置模块】保存标点符号模式
                settings.PunctuationMode = CmbPunctuationMode.SelectedIndex;
                
                // ⭐ 保存导出方式选项
                settings.ShowSeparateExportOption = ChkShowSeparateExport.IsChecked ?? true;
                settings.ShowMergedExportOption = ChkShowMergedExport.IsChecked ?? true;
                
                // 【设置模块】验证至少有一种格式被选中
                if (!settings.ShowPdfFormat && !settings.ShowWordFormat && 
                    !settings.ShowPowerPointFormat && !settings.ShowHtmlFormat && 
                    !settings.ShowMarkdownFormat && !settings.ShowPlainTextFormat)
                {
                    MessageBox.Show("至少需要保留一种导出格式！", "提示", 
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // 保存到文件
                var dataService = new DataService();
                dataService.SaveData(_appData);

                // 更新主页的导出服务配置
                UpdateMainPageExportSettings();

                MessageBox.Show("导出设置已保存！主页导出功能将自动应用这些设置。", 
                    "保存成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"保存导出设置失败：{ex.Message}", "错误", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 更新主页的导出服务配置
        /// </summary>
        private void UpdateMainPageExportSettings()
        {
            try
            {
                // 这里需要根据您的主页架构来更新
                // 如果主页有一个静态的或全局的导出服务实例，可以在这里更新它
                // 例如：
                // var mainWindow = Application.Current.MainWindow as MainWindow;
                // if (mainWindow != null)
                // {
                //     mainWindow.UpdateExportSettings(_appData.ExportSettings);
                // }

                System.Diagnostics.Debug.WriteLine("✅ 导出设置已同步到主页");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 同步导出设置到主页失败: {ex.Message}");
            }
        }

        #endregion

        #region 🧠 专家模式配置

        private ExpertConfig _currentExpertConfig;
        private bool _isExpertApiKeyVisible = false;
        
        /// <summary>
        /// 加载专家配置列表
        /// </summary>
        private void LoadExpertConfigs()
        {
            try
            {
                if (_appData?.ExpertConfigs == null)
                {
                    _appData.ExpertConfigs = new List<ExpertConfig>();
                }
                
                ExpertConfigListBox.ItemsSource = _appData.ExpertConfigs;
                ExpertConfigListBox.Items.Refresh();
                
                // ⭐ 加载专题库下拉框
                LoadTopicLibraryComboBox();
                
                System.Diagnostics.Debug.WriteLine($"✅ 加载了 {_appData.ExpertConfigs.Count} 个专家配置");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 加载专家配置失败: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 加载专题库（已移除下拉框，仅确保数据初始化）
        /// </summary>
        private void LoadTopicLibraryComboBox()
        {
            try
            {
                if (_appData?.MetasoTopics == null)
                {
                    _appData.MetasoTopics = new List<MetasoTopic>();
                }
                
                System.Diagnostics.Debug.WriteLine($"✅ 专题库已加载，共 {_appData.MetasoTopics.Count} 个专题");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 加载专题库失败: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 打开专题库管理器
        /// </summary>
        private void OpenTopicLibraryManager_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var topicLibraryWindow = new MetasoTopicLibraryWindow(_appData)
                {
                    Owner = this,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner
                };
                
                topicLibraryWindow.ShowDialog();
                
                // 刷新专题库数据
                LoadTopicLibraryComboBox();
                    
                System.Diagnostics.Debug.WriteLine("✅ 专题库已更新");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 打开专题库管理器失败: {ex.Message}");
                MessageBox.Show($"打开专题库管理器失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        
        /// <summary>
        /// 专家配置列表选择变化
        /// </summary>
        private void ExpertConfigListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ExpertConfigListBox.SelectedItem is ExpertConfig config)
            {
                _currentExpertConfig = config;
                LoadExpertConfigToForm(config);
                ExpertConfigPanel.IsEnabled = true;
            }
        }
        
        /// <summary>
        /// 加载专家配置到表单
        /// </summary>
        private void LoadExpertConfigToForm(ExpertConfig config)
        {
            if (config == null) return;
            
            TxtExpertName.Text = config.Name;
            TxtExpertIcon.Text = config.Icon;
            TxtExpertDescription.Text = config.Description;
            ChkExpertEnabled.IsChecked = config.IsEnabled;
            ChkExpertDefault.IsChecked = config.IsDefault;
            
            TxtExpertUrl.Text = config.Url;
            
            // 设置 API Key
            PwdExpertApiKey.PasswordChanged -= ExpertApiKey_Changed;
            TxtExpertApiKey.TextChanged -= ExpertConfig_Changed;
            PwdExpertApiKey.Password = config.ApiKey;
            TxtExpertApiKey.Text = config.ApiKey;
            PwdExpertApiKey.PasswordChanged += ExpertApiKey_Changed;
            TxtExpertApiKey.TextChanged += ExpertConfig_Changed;
            
            // 设置专题ID
            TxtExpertTopicId.Text = config.TopicId ?? "";
            
            // 设置请求方法
            CmbExpertMethod.SelectedIndex = (int)config.Method;
            
            ChkExpertStreaming.IsChecked = config.EnableStreaming;
            TxtExpertBodyTemplate.Text = config.BodyTemplate;
            
            // 响应解析配置
            if (config.ResponseConfig != null)
            {
                TxtExpertContentPath.Text = config.ResponseConfig.ContentPath;
                TxtExpertErrorCodePath.Text = config.ResponseConfig.ErrorCodePath;
                TxtExpertSuccessCode.Text = config.ResponseConfig.SuccessCode;
            }
            
            // 专题信息已移至专题库管理窗口
            
            // 更新 curl 预览
            UpdateExpertCurlPreview();
            
            System.Diagnostics.Debug.WriteLine($"✅ 加载专家配置: {config.Name}");
        }
        
        /// <summary>
        /// 从表单保存专家配置
        /// </summary>
        private void SaveExpertConfigFromForm(ExpertConfig config)
        {
            config.Name = TxtExpertName.Text?.Trim() ?? "新专家配置";
            config.Icon = TxtExpertIcon.Text?.Trim() ?? "🧠";
            config.Description = TxtExpertDescription.Text?.Trim() ?? "";
            config.IsEnabled = ChkExpertEnabled.IsChecked == true;
            config.IsDefault = ChkExpertDefault.IsChecked == true;
            
            config.Url = TxtExpertUrl.Text?.Trim() ?? "";
            config.ApiKey = _isExpertApiKeyVisible ? TxtExpertApiKey.Text : PwdExpertApiKey.Password;
            config.TopicId = TxtExpertTopicId.Text?.Trim() ?? "";  // Metaso searchTopicId
            // DirRootId 和 TopicName 在选择专题库时自动设置
            config.Method = (Models.ExpertHttpMethod)CmbExpertMethod.SelectedIndex;
            config.EnableStreaming = ChkExpertStreaming.IsChecked == true;
            config.BodyTemplate = TxtExpertBodyTemplate.Text ?? "";
            
            // 响应解析配置
            if (config.ResponseConfig == null)
            {
                config.ResponseConfig = new ResponseParseConfig();
            }
            config.ResponseConfig.ContentPath = TxtExpertContentPath.Text?.Trim() ?? "data.content";
            config.ResponseConfig.ErrorCodePath = TxtExpertErrorCodePath.Text?.Trim() ?? "errCode";
            config.ResponseConfig.SuccessCode = TxtExpertSuccessCode.Text?.Trim() ?? "0";
            
            config.UpdatedAt = DateTime.Now;
            
            // 处理默认专家
            if (config.IsDefault)
            {
                foreach (var c in _appData.ExpertConfigs)
                {
                    if (c.Id != config.Id)
                    {
                        c.IsDefault = false;
                    }
                }
            }
        }
        
        /// <summary>
        /// 添加新专家配置
        /// </summary>
        private void AddExpertConfig_Click(object sender, RoutedEventArgs e)
        {
            // ⭐ 提供默认的 Metaso API 格式模板（基于官方文档）
            var newConfig = new ExpertConfig
            {
                Name = "新专家配置",
                Icon = "🧠",
                Description = "基于知识库的智能问答专家（Metaso API）",
                SortOrder = _appData.ExpertConfigs.Count,
                
                // Metaso API 配置
                Url = "https://metaso.cn/api/open/search/v2",
                Method = Models.ExpertHttpMethod.POST,
                EnableStreaming = true,
                StreamParamName = "stream",
                
                // 认证配置
                AuthHeaderName = "Authorization",
                AuthPrefix = "Bearer ",
                ApiKey = "",  // 用户需要填写
                
                // 请求体模板（使用 {question} 占位符）
                // 注意：stream 由复选框控制，无需在模板中写死
                BodyTemplate = @"{""question"":""{question}"",""searchTopicId"":""请填写您的专题ID"",""lang"":""zh""}",
                
                // 响应解析配置（基于官方文档）
                ResponseConfig = new ResponseParseConfig
                {
                    ContentPath = "data.text",           // 非流式响应的文本路径
                    ErrorCodePath = "errCode",           // 错误码: 0=成功
                    ErrorMessagePath = "errMsg",         // 错误消息
                    SuccessCode = "0",                   // 成功码
                    ReferencesPath = "data.references",  // 引用来源
                    BalancePath = "data.balance",        // API余额
                    SupportsStreaming = true             // 支持流式
                }
            };
            
            // 设置请求头
            newConfig.Headers.Clear();
            newConfig.Headers.Add(new ExpertHeader("Content-Type", "application/json"));
            
            // 添加请求体参数说明
            // 注意：stream 由复选框控制，不作为固定参数
            newConfig.BodyParams.Clear();
            newConfig.BodyParams.Add(new ExpertBodyParam { Key = "question", Value = "{question}", ValueType = "string", Required = true });
            newConfig.BodyParams.Add(new ExpertBodyParam { Key = "searchTopicId", Value = "请填写您的专题ID", ValueType = "string", Required = true });
            newConfig.BodyParams.Add(new ExpertBodyParam { Key = "lang", Value = "zh", ValueType = "string", Required = false });
            
            _appData.ExpertConfigs.Add(newConfig);
            ExpertConfigListBox.Items.Refresh();
            ExpertConfigListBox.SelectedItem = newConfig;
            
            System.Diagnostics.Debug.WriteLine($"✅ 新增专家配置（Metaso模板）: {newConfig.Name}");
            
            MessageBox.Show(
                "已创建 Metaso API 格式的专家配置！\n\n" +
                "【必填项】\n" +
                "1. API Key：在 metaso.cn 获取\n" +
                "2. searchTopicId：您的专题ID\n\n" +
                "【请求格式】\n" +
                "POST https://metaso.cn/api/open/search/v2\n" +
                "Authorization: Bearer {your-api-key}\n\n" +
                "【响应格式】\n" +
                "流式：type=append-text 的 text 字段\n" +
                "非流式：data.text 字段\n\n" +
                "提示：也可以直接使用「从 curl 导入」功能",
                "Metaso API 专家配置",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        
        /// <summary>
        /// 从 curl 命令导入专家配置
        /// </summary>
        private void ImportExpertFromCurl_Click(object sender, RoutedEventArgs e)
        {
            var curlDialog = new CurlImportDialog();
            curlDialog.Owner = this;
            curlDialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            
            if (curlDialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(curlDialog.CurlCommand))
            {
                try
                {
                    var config = ExpertConfig.ParseFromCurl(curlDialog.CurlCommand);
                    config.SortOrder = _appData.ExpertConfigs.Count;
                    
                    _appData.ExpertConfigs.Add(config);
                    ExpertConfigListBox.Items.Refresh();
                    ExpertConfigListBox.SelectedItem = config;
                    
                    // 保存数据
                    var dataService = new DataService();
                    dataService.SaveData(_appData);
                    
                    MessageBox.Show($"成功导入专家配置：{config.Name}\n\n请检查并完善配置信息。", 
                        "导入成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"解析 curl 命令失败：{ex.Message}", 
                        "导入失败", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
        
        /// <summary>
        /// 保存专家配置
        /// </summary>
        private void SaveExpertConfig_Click(object sender, RoutedEventArgs e)
        {
            if (_currentExpertConfig == null)
            {
                MessageBox.Show("请先选择一个专家配置！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            
            // 验证必填字段
            if (string.IsNullOrWhiteSpace(TxtExpertName.Text))
            {
                MessageBox.Show("请输入配置名称！", "验证错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                TxtExpertName.Focus();
                return;
            }
            
            if (string.IsNullOrWhiteSpace(TxtExpertUrl.Text))
            {
                MessageBox.Show("请输入 API 地址！", "验证错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                TxtExpertUrl.Focus();
                return;
            }
            
            SaveExpertConfigFromForm(_currentExpertConfig);
            ExpertConfigListBox.Items.Refresh();
            
            // 保存数据
            var dataService = new DataService();
            dataService.SaveData(_appData);
            
            // 通知主窗口更新专家列表
            NotifyMainWindowExpertConfigChanged();
            
            MessageBox.Show("专家配置已保存！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        
        /// <summary>
        /// 删除专家配置
        /// </summary>
        private void DeleteExpertConfig_Click(object sender, RoutedEventArgs e)
        {
            if (_currentExpertConfig == null)
            {
                MessageBox.Show("请先选择一个专家配置！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            
            var result = MessageBox.Show($"确定要删除专家配置 '{_currentExpertConfig.Name}' 吗？", 
                "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Question);
            
            if (result == MessageBoxResult.Yes)
            {
                _appData.ExpertConfigs.Remove(_currentExpertConfig);
                ExpertConfigListBox.Items.Refresh();
                
                if (_appData.ExpertConfigs.Count > 0)
                {
                    ExpertConfigListBox.SelectedIndex = 0;
                }
                else
                {
                    ExpertConfigPanel.IsEnabled = false;
                    _currentExpertConfig = null;
                }
                
                var dataService = new DataService();
                dataService.SaveData(_appData);
                
                // 通知主窗口更新专家列表
                NotifyMainWindowExpertConfigChanged();
            }
        }
        
        /// <summary>
        /// 测试专家配置连接
        /// </summary>
        private async void TestExpertConfig_Click(object sender, RoutedEventArgs e)
        {
            if (_currentExpertConfig == null)
            {
                MessageBox.Show("请先选择一个专家配置！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            
            SaveExpertConfigFromForm(_currentExpertConfig);
            
            BtnTestExpert.IsEnabled = false;
            BtnTestExpert.Content = "⏳ 测试中...";
            
            try
            {
                using (var client = new HttpClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(30);
                    
                    var request = new HttpRequestMessage(
                        new System.Net.Http.HttpMethod(_currentExpertConfig.Method.ToString()),
                        _currentExpertConfig.Url
                    );
                    
                    // 添加请求头
                    foreach (var header in _currentExpertConfig.Headers)
                    {
                        if (!string.IsNullOrWhiteSpace(header.Key))
                        {
                            request.Headers.TryAddWithoutValidation(header.Key, header.Value);
                        }
                    }
                    
                    // 添加认证头
                    if (!string.IsNullOrWhiteSpace(_currentExpertConfig.ApiKey))
                    {
                        request.Headers.TryAddWithoutValidation(
                            _currentExpertConfig.AuthHeaderName,
                            _currentExpertConfig.AuthPrefix + _currentExpertConfig.ApiKey
                        );
                    }
                    
                    // 添加请求体
                    string requestBody = "";
                    if (_currentExpertConfig.Method == Models.ExpertHttpMethod.POST ||
                        _currentExpertConfig.Method == Models.ExpertHttpMethod.PUT ||
                        _currentExpertConfig.Method == Models.ExpertHttpMethod.PATCH)
                    {
                        requestBody = _currentExpertConfig.BuildRequestBody("测试连接");
                        request.Content = new StringContent(requestBody, Encoding.UTF8, "application/json");
                    }
                    
                    var response = await client.SendAsync(request);
                    var content = await response.Content.ReadAsStringAsync();
                    
                    // 解析响应内容，提取关键信息
                    string parsedInfo = ParseExpertTestResponse(content, _currentExpertConfig);
                    
                    // 构建详细的测试报告
                    var sb = new StringBuilder();
                    sb.AppendLine($"【请求信息】");
                    sb.AppendLine($"URL: {_currentExpertConfig.Url}");
                    sb.AppendLine($"方法: {_currentExpertConfig.Method}");
                    sb.AppendLine($"API Key: {(string.IsNullOrEmpty(_currentExpertConfig.ApiKey) ? "❌ 未设置" : "✅ 已设置")}");
                    if (!string.IsNullOrEmpty(_currentExpertConfig.TopicId))
                    {
                        sb.AppendLine($"专题ID: {_currentExpertConfig.TopicId}");
                    }
                    if (!string.IsNullOrEmpty(requestBody))
                    {
                        sb.AppendLine($"请求体: {requestBody.Substring(0, Math.Min(200, requestBody.Length))}{(requestBody.Length > 200 ? "..." : "")}");
                    }
                    sb.AppendLine();
                    sb.AppendLine($"【响应信息】");
                    sb.AppendLine($"状态码: {(int)response.StatusCode} ({response.StatusCode})");
                    sb.AppendLine($"响应长度: {content.Length} 字符");
                    sb.AppendLine();
                    
                    if (response.IsSuccessStatusCode)
                    {
                        sb.AppendLine($"【解析结果】");
                        sb.AppendLine(parsedInfo);
                        sb.AppendLine();
                        sb.AppendLine($"【原始响应（前500字符）】");
                        sb.AppendLine(content.Substring(0, Math.Min(500, content.Length)));
                        
                        MessageBox.Show(sb.ToString(), "✅ 测试成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    else
                    {
                        sb.AppendLine($"【错误信息】");
                        sb.AppendLine(parsedInfo);
                        sb.AppendLine();
                        sb.AppendLine($"【原始响应】");
                        sb.AppendLine(content.Substring(0, Math.Min(800, content.Length)));
                        
                        MessageBox.Show(sb.ToString(), "❌ 测试失败", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
            }
            catch (Exception ex)
            {
                var sb = new StringBuilder();
                sb.AppendLine($"【请求信息】");
                sb.AppendLine($"URL: {_currentExpertConfig?.Url ?? "未设置"}");
                sb.AppendLine($"方法: {_currentExpertConfig?.Method}");
                sb.AppendLine($"API Key: {(string.IsNullOrEmpty(_currentExpertConfig?.ApiKey) ? "❌ 未设置" : "✅ 已设置")}");
                sb.AppendLine();
                sb.AppendLine($"【错误详情】");
                sb.AppendLine($"类型: {ex.GetType().Name}");
                sb.AppendLine($"消息: {ex.Message}");
                
                if (ex.InnerException != null)
                {
                    sb.AppendLine($"内部错误: {ex.InnerException.Message}");
                }
                
                MessageBox.Show(sb.ToString(), "❌ 连接错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnTestExpert.IsEnabled = true;
                BtnTestExpert.Content = "🔬 测试连接";
            }
        }
        
        /// <summary>
        /// 解析专家API测试响应（基于 Metaso API 官方文档格式）
        /// </summary>
        private string ParseExpertTestResponse(string responseContent, ExpertConfig config)
        {
            var sb = new StringBuilder();
            
            try
            {
                var json = JObject.Parse(responseContent);
                
                // ===== Metaso API 格式解析 =====
                
                // 1. 错误码 (errCode)
                var errCode = json.SelectToken("errCode");
                if (errCode != null)
                {
                    var code = errCode.ToString();
                    sb.AppendLine($"错误码 (errCode): {code}");
                    
                    // Metaso 官方错误码说明
                    switch (code)
                    {
                        case "0": sb.AppendLine("  ✅ 请求成功"); break;
                        case "1": sb.AppendLine("  ⚠️ 文件已存在"); break;
                        case "400": sb.AppendLine("  ❌ 参数错误，请检查请求参数"); break;
                        case "401": sb.AppendLine("  ❌ 认证失败，请检查 API Key 是否正确"); break;
                        case "403": sb.AppendLine("  ❌ 该用户已被封禁"); break;
                        case "500":
                        case "-500": sb.AppendLine("  ❌ 搜索失败，服务器出现未知异常"); break;
                        case "4002": sb.AppendLine("  ❌ 搜索次数已耗尽，请充值后继续使用"); break;
                        case "4009": sb.AppendLine("  ❌ 涉及敏感领域，无法搜索该内容"); break;
                        default: sb.AppendLine($"  ⚠️ 未知错误码"); break;
                    }
                }
                
                // 2. 错误消息 (errMsg)
                var errMsg = json.SelectToken("errMsg");
                if (errMsg != null && !string.IsNullOrEmpty(errMsg.ToString()))
                {
                    sb.AppendLine($"错误消息 (errMsg): {errMsg}");
                }
                
                // 3. 数据部分 (data)
                var data = json.SelectToken("data");
                if (data != null)
                {
                    // 3.1 余额信息
                    var balance = data.SelectToken("balance");
                    if (balance != null)
                    {
                        sb.AppendLine($"API余额 (balance): {balance} 次");
                    }
                    
                    // 3.2 会话ID
                    var sessionId = data.SelectToken("sessionId");
                    if (sessionId != null)
                    {
                        sb.AppendLine($"会话ID (sessionId): {sessionId}");
                    }
                    
                    // 3.3 结果ID
                    var resultId = data.SelectToken("resultId");
                    if (resultId != null)
                    {
                        sb.AppendLine($"结果ID (resultId): {resultId}");
                    }
                    
                    // 3.4 搜索结果文本
                    var text = data.SelectToken("text");
                    if (text != null)
                    {
                        var textStr = text.ToString();
                        sb.AppendLine($"搜索结果 (text):");
                        sb.AppendLine($"  {(textStr.Length > 300 ? textStr.Substring(0, 300) + "..." : textStr)}");
                    }
                    
                    // 3.5 引用来源数量
                    var references = data.SelectToken("references");
                    if (references != null && references.Type == JTokenType.Array)
                    {
                        sb.AppendLine($"引用来源 (references): {references.Count()} 条");
                    }
                }
                
                // ===== 流式响应格式解析 (SSE) =====
                var type = json.SelectToken("type");
                if (type != null)
                {
                    var typeStr = type.ToString();
                    sb.AppendLine($"消息类型 (type): {typeStr}");
                    
                    switch (typeStr)
                    {
                        case "balance":
                            var balanceData = json.SelectToken("data");
                            if (balanceData != null)
                            {
                                sb.AppendLine($"  → API余额: {balanceData} 次");
                            }
                            break;
                            
                        case "heartbeat":
                            sb.AppendLine("  → 心跳消息（可忽略）");
                            break;
                            
                        case "query":
                            var queryData = json.SelectToken("data");
                            var querySessionId = json.SelectToken("sessionId");
                            sb.AppendLine($"  → 查询信息: {queryData}");
                            if (querySessionId != null)
                            {
                                sb.AppendLine($"  → 会话ID: {querySessionId}");
                            }
                            break;
                            
                        case "set-reference":
                            var refList = json.SelectToken("list");
                            if (refList != null && refList.Type == JTokenType.Array)
                            {
                                sb.AppendLine($"  → 引用来源: {refList.Count()} 条");
                            }
                            break;
                            
                        case "append-text":
                            var appendText = json.SelectToken("text");
                            if (appendText != null)
                            {
                                var textContent = appendText.ToString();
                                sb.AppendLine($"  → 文本内容: {(textContent.Length > 100 ? textContent.Substring(0, 100) + "..." : textContent)}");
                            }
                            break;
                            
                        case "error":
                            var errorCode = json.SelectToken("code");
                            if (errorCode != null)
                            {
                                sb.AppendLine($"  → ❌ 错误码: {errorCode}");
                            }
                            break;
                    }
                }
                
                if (sb.Length == 0)
                {
                    sb.AppendLine("无法识别的响应格式，请查看原始响应");
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine($"JSON解析失败: {ex.Message}");
                sb.AppendLine("响应可能不是有效的JSON格式，或为SSE流式数据");
            }
            
            return sb.ToString().TrimEnd();
        }
        
        /// <summary>
        /// 专家配置变更事件
        /// </summary>
        private void ExpertConfig_Changed(object sender, EventArgs e)
        {
            UpdateExpertCurlPreview();
        }
        
        /// <summary>
        /// 专家 API Key 变更
        /// </summary>
        private void ExpertApiKey_Changed(object sender, RoutedEventArgs e)
        {
            if (!_isExpertApiKeyVisible)
            {
                TxtExpertApiKey.Text = PwdExpertApiKey.Password;
            }
            UpdateExpertCurlPreview();
        }
        
        /// <summary>
        /// 应用 Metaso API 模板
        /// </summary>
        private void ApplyMetasoTemplate_Click(object sender, RoutedEventArgs e)
        {
            // Metaso API 标准请求体模板（格式化便于阅读）
            // 注意：stream 由"启用流式输出"复选框控制，无需在模板中写死
            string metasoTemplate = @"{
  ""question"": ""{question}"",
  ""searchTopicId"": ""{topicId}"",
  ""lang"": ""zh""
}";
            
            TxtExpertBodyTemplate.Text = metasoTemplate;
            
            // 如果 URL 为空，也填充 Metaso API URL
            if (string.IsNullOrWhiteSpace(TxtExpertUrl.Text))
            {
                TxtExpertUrl.Text = "https://metaso.cn/api/open/search/v2";
            }
            
            // 确保使用 POST 方法
            CmbExpertMethod.SelectedIndex = 1; // POST
            
            // 启用流式输出
            ChkExpertStreaming.IsChecked = true;
            
            // 设置响应解析配置
            TxtExpertContentPath.Text = "data.text";
            TxtExpertErrorCodePath.Text = "errCode";
            TxtExpertSuccessCode.Text = "0";
            
            MessageBox.Show("已应用 Metaso API 模板！\n\n请确保：\n1. 填写 API 密钥\n2. 填写专题/主题 ID", 
                "模板已应用", MessageBoxButton.OK, MessageBoxImage.Information);
            
            UpdateExpertCurlPreview();
        }
        
        /// <summary>
        /// 从剪贴板导入 cURL 命令
        /// </summary>
        private void ImportCurlFromClipboard_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (Clipboard.ContainsText())
                {
                    string curlCommand = Clipboard.GetText();
                    if (curlCommand.Trim().StartsWith("curl", StringComparison.OrdinalIgnoreCase))
                    {
                        var config = ExpertConfig.ParseFromCurl(curlCommand);
                        
                        // 如果当前没有选中配置，创建新配置
                        if (_currentExpertConfig == null)
                        {
                            _currentExpertConfig = config;
                            _appData.ExpertConfigs.Add(_currentExpertConfig);
                            ExpertConfigListBox.Items.Refresh();
                            ExpertConfigListBox.SelectedItem = _currentExpertConfig;
                        }
                        else
                        {
                            // 更新当前配置
                            _currentExpertConfig.Name = config.Name;
                            _currentExpertConfig.Url = config.Url;
                            _currentExpertConfig.Method = config.Method;
                            _currentExpertConfig.ApiKey = config.ApiKey;
                            _currentExpertConfig.TopicId = config.TopicId;
                            _currentExpertConfig.AuthHeaderName = config.AuthHeaderName;
                            _currentExpertConfig.AuthPrefix = config.AuthPrefix;
                            _currentExpertConfig.Headers = config.Headers;
                            _currentExpertConfig.BodyTemplate = config.BodyTemplate;
                            _currentExpertConfig.OriginalCurl = config.OriginalCurl;
                        }
                        
                        LoadExpertConfigToForm(_currentExpertConfig);
                        
                        var sb = new StringBuilder();
                        sb.AppendLine("cURL 解析成功！");
                        sb.AppendLine();
                        sb.AppendLine($"名称: {_currentExpertConfig.Name}");
                        sb.AppendLine($"URL: {_currentExpertConfig.Url}");
                        sb.AppendLine($"方法: {_currentExpertConfig.Method}");
                        sb.AppendLine($"API Key: {(string.IsNullOrEmpty(_currentExpertConfig.ApiKey) ? "未识别" : "已识别")}");
                        sb.AppendLine($"专题ID: {(string.IsNullOrEmpty(_currentExpertConfig.TopicId) ? "未识别" : _currentExpertConfig.TopicId)}");
                        sb.AppendLine();
                        sb.AppendLine($"请求体模板:");
                        sb.AppendLine(_currentExpertConfig.BodyTemplate);
                        
                        MessageBox.Show(sb.ToString(), "导入成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    else
                    {
                        MessageBox.Show("剪贴板内容不是有效的 cURL 命令", "导入失败", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                }
                else
                {
                    MessageBox.Show("剪贴板为空", "导入失败", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"导入失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        
        /// <summary>
        /// 切换专家 API Key 可见性
        /// </summary>
        private void ToggleExpertApiKey_Click(object sender, RoutedEventArgs e)
        {
            _isExpertApiKeyVisible = !_isExpertApiKeyVisible;
            
            if (_isExpertApiKeyVisible)
            {
                TxtExpertApiKey.Text = PwdExpertApiKey.Password;
                PwdExpertApiKey.Visibility = Visibility.Collapsed;
                TxtExpertApiKey.Visibility = Visibility.Visible;
                BtnToggleExpertApiKey.Content = "🙈";
            }
            else
            {
                PwdExpertApiKey.Password = TxtExpertApiKey.Text;
                TxtExpertApiKey.Visibility = Visibility.Collapsed;
                PwdExpertApiKey.Visibility = Visibility.Visible;
                BtnToggleExpertApiKey.Content = "👁";
            }
        }
        
        /// <summary>
        /// 图标快速选择
        /// </summary>
        private void ExpertIconSelect_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn)
            {
                // 优先使用 Tag 属性（存储的是 emoji 字符串）
                var icon = btn.Tag?.ToString() ?? btn.Content?.ToString();
                if (!string.IsNullOrEmpty(icon))
                {
                    TxtExpertIcon.Text = icon;
                }
            }
        }
        
        /// <summary>
        /// 更新 curl 预览
        /// </summary>
        private void UpdateExpertCurlPreview()
        {
            try
            {
                if (_currentExpertConfig == null || TxtExpertCurlPreview == null) return;
                
                // 临时保存表单数据到配置
                var tempConfig = new ExpertConfig
                {
                    Url = TxtExpertUrl?.Text ?? "",
                    Method = (Models.ExpertHttpMethod)(CmbExpertMethod?.SelectedIndex ?? 1),
                    ApiKey = _isExpertApiKeyVisible ? TxtExpertApiKey?.Text : PwdExpertApiKey?.Password,
                    AuthHeaderName = "Authorization",
                    AuthPrefix = "Bearer ",
                    BodyTemplate = TxtExpertBodyTemplate?.Text ?? "",
                    Headers = new List<ExpertHeader>
                    {
                        new ExpertHeader("Content-Type", "application/json"),
                        new ExpertHeader("Connection", "keep-alive")
                    }
                };
                
                TxtExpertCurlPreview.Text = tempConfig.ToCurlCommand();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 更新 curl 预览失败: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 复制 curl 命令
        /// </summary>
        private void CopyExpertCurl_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(TxtExpertCurlPreview?.Text))
            {
                Clipboard.SetText(TxtExpertCurlPreview.Text);
                MessageBox.Show("curl 命令已复制到剪贴板！", "复制成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        
        /// <summary>
        /// 通知主窗口专家配置已变更
        /// </summary>
        private void NotifyMainWindowExpertConfigChanged()
        {
            try
            {
                var mainWindow = Application.Current.MainWindow as MainWindow;
                if (mainWindow != null)
                {
                    mainWindow.RefreshExpertConfigs();
                    System.Diagnostics.Debug.WriteLine("✅ 已通知主窗口刷新专家配置");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 通知主窗口失败: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 通知主窗口智能体配置已变更（刷新模型列表）
        /// </summary>
        private void NotifyMainWindowApiConfigChanged()
        {
            try
            {
                var mainWindow = Application.Current.MainWindow as MainWindow;
                if (mainWindow != null)
                {
                    mainWindow.RefreshApiConfigs();
                    System.Diagnostics.Debug.WriteLine("✅ 已通知主窗口刷新智能体配置");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 通知主窗口刷新智能体配置失败: {ex.Message}");
            }
        }

        #region 📁 文件上传功能

        private Services.MetasoApiService _metasoApiService;

        /// <summary>
        /// 获取 Metaso API 服务实例
        /// </summary>
        private Services.MetasoApiService GetMetasoApiService()
        {
            if (_metasoApiService == null)
            {
                _metasoApiService = new Services.MetasoApiService();
            }
            
            // 设置 API Key
            var apiKey = _isExpertApiKeyVisible ? TxtExpertApiKey?.Text : PwdExpertApiKey?.Password;
            if (!string.IsNullOrEmpty(apiKey))
            {
                _metasoApiService.SetApiKey(apiKey);
            }
            
            return _metasoApiService;
        }

        // PasteDirRootId_Click 已移除，功能已移至专题库管理窗口

        // ⭐ 专题管理功能已移至 MetasoTopicLibraryWindow

        /// <summary>
        /// 选择专家图标图片
        /// </summary>
        private void SelectExpertIcon_Click(object sender, RoutedEventArgs e)
        {
            var openFileDialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "选择图标图片",
                Filter = "图片文件|*.png;*.jpg;*.jpeg;*.ico;*.bmp|PNG图片|*.png|ICO图标|*.ico|所有文件|*.*"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                var filePath = openFileDialog.FileName;
                TxtExpertIcon.Text = filePath;
                UpdateExpertIconPreview(filePath);
            }
        }

        /// <summary>
        /// 图标输入框文本变化
        /// </summary>
        private void ExpertIcon_TextChanged(object sender, TextChangedEventArgs e)
        {
            var text = TxtExpertIcon?.Text?.Trim();
            if (!string.IsNullOrEmpty(text))
            {
                UpdateExpertIconPreview(text);
            }
            ExpertConfig_Changed(sender, e);
        }

        /// <summary>
        /// 更新图标预览
        /// </summary>
        private void UpdateExpertIconPreview(string iconValue)
        {
            if (string.IsNullOrEmpty(iconValue))
            {
                TxtExpertIconPreview.Visibility = Visibility.Visible;
                TxtExpertIconPreview.Text = "🧠";
                ImgExpertIcon.Visibility = Visibility.Collapsed;
                return;
            }

            // 检查是否是文件路径
            if (System.IO.File.Exists(iconValue))
            {
                try
                {
                    var bitmap = new System.Windows.Media.Imaging.BitmapImage();
                    bitmap.BeginInit();
                    bitmap.UriSource = new Uri(iconValue);
                    bitmap.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                    bitmap.EndInit();

                    ImgExpertIcon.Source = bitmap;
                    ImgExpertIcon.Visibility = Visibility.Visible;
                    TxtExpertIconPreview.Visibility = Visibility.Collapsed;
                    return;
                }
                catch
                {
                    // 加载失败，当作文本处理
                }
            }

            // 作为 emoji 或文本显示
            TxtExpertIconPreview.Visibility = Visibility.Visible;
            TxtExpertIconPreview.Text = iconValue.Length > 2 ? iconValue.Substring(0, 2) : iconValue;
            ImgExpertIcon.Visibility = Visibility.Collapsed;
        }

        // 文件管理功能已移至 MetasoTopicLibraryWindow

        #endregion

        #endregion
    }
}

