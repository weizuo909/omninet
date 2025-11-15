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
using AiCallPlatform.Models;
using AiCallPlatform.Helpers;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AiCallPlatform.Views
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

        public SettingsWindow(AppData appData)
        {
            try
            {
                InitializeComponent();
                
                // 应用屏幕自适应大小（占屏幕70%）
                ScreenHelper.ApplyScreenPercentSize(this, 0.7, 0.7);
                
                _appData = appData;
                
                // ✅ 添加 ESC 键关闭功能
                KeyDown += SettingsWindow_KeyDown;
                
                try
                {
                    _allModels = ModelLibrary.GetAllModels();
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
                    // 加载快捷方式状态
                    LoadShortcutStatus();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"加载快捷方式状态失败：{ex.Message}\n{ex.StackTrace}");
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

        private void LoadAllModels()
        {
            CmbModel.Items.Clear();
            foreach (var model in _allModels)
            {
                CmbModel.Items.Add(model.DisplayName);
            }
        }

        private void CmbCategory_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_allModels == null || _allModels.Count == 0)
                return;

            if (CmbCategory.SelectedItem is ComboBoxItem item)
            {
                var category = item.Content.ToString();
                CmbModel.Items.Clear();

                var filteredModels = category == "全部" 
                    ? _allModels 
                    : _allModels.Where(m => m.Category == category ||
                                           (category == "其他" && !new[] { "Claude", "GPT", "o1", "Gemini", "DeepSeek", "Grok" }.Contains(m.Category))).ToList();

                foreach (var model in filteredModels)
                {
                    CmbModel.Items.Add(model.DisplayName);
                }

                if (CmbModel.Items.Count > 0 && string.IsNullOrEmpty(CmbModel.Text))
                {
                    CmbModel.SelectedIndex = 0;
                }
            }
        }

        private void CmbModel_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_allModels == null || _allModels.Count == 0)
                return;

            var selectedText = CmbModel.Text;
            if (string.IsNullOrEmpty(selectedText))
            {
                PricePanel.Visibility = Visibility.Collapsed;
                return;
            }

            var modelInfo = _allModels.FirstOrDefault(m => m.DisplayName == selectedText);
            if (modelInfo != null)
            {
                TxtInputPrice.Text = $"${modelInfo.InputPrice:F2}/M tokens";
                TxtOutputPrice.Text = $"${modelInfo.OutputPrice:F2}/M tokens";
                PricePanel.Visibility = Visibility.Visible;
            }
            else
            {
                PricePanel.Visibility = Visibility.Collapsed;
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

        private void LoadConfigToForm(ApiConfig config)
        {
            if (config == null) return;
            
            TxtName.Text = config.Name;
            
            PwdApiKey.Password = config.ApiKey;
            TxtApiKey.Text = config.ApiKey;
            
            // ⭐ 判断是否使用官网默认配置
            bool isDefaultUrl = config.BaseUrl == "https://api.gptsapi.net/v1" || string.IsNullOrWhiteSpace(config.BaseUrl);
            
            // 先取消事件，避免触发
            ChkUseDefaultUrl.Checked -= ChkUseDefaultUrl_Changed;
            ChkUseDefaultUrl.Unchecked -= ChkUseDefaultUrl_Changed;
            
            ChkUseDefaultUrl.IsChecked = isDefaultUrl;
            
            // ⭐ 根据配置设置URL输入框的可见性和内容
            if (isDefaultUrl)
            {
                // 使用默认配置：隐藏输入框
                TxtBaseUrl.Visibility = Visibility.Collapsed;
                TxtBaseUrl.Text = "";
            }
            else
            {
                // 自定义配置：显示输入框并填充URL
                TxtBaseUrl.Visibility = Visibility.Visible;
                TxtBaseUrl.Text = config.BaseUrl;
            }
            
            // 根据是否使用默认配置设置服务提供商
            if (CmbProvider != null)
            {
                CmbProvider.Text = isDefaultUrl ? "官网默认配置" : "自定义";
            }
            
            // 重新添加事件
            ChkUseDefaultUrl.Checked += ChkUseDefaultUrl_Changed;
            ChkUseDefaultUrl.Unchecked += ChkUseDefaultUrl_Changed;
            
            var modelInfo = _allModels?.FirstOrDefault(m => m.Name == config.Model);
            CmbModel.Text = modelInfo != null ? modelInfo.DisplayName : config.Model;
            
            if (modelInfo != null)
            {
                TxtInputPrice.Text = $"${modelInfo.InputPrice:F2}/M tokens";
                TxtOutputPrice.Text = $"${modelInfo.OutputPrice:F2}/M tokens";
                PricePanel.Visibility = Visibility.Visible;
            }
            else
            {
                PricePanel.Visibility = Visibility.Collapsed;
            }
            
            SliderTemperature.Value = config.Temperature;
            TxtMaxTokens.Text = config.MaxTokens.ToString();
            ChkIsDefault.IsChecked = config.IsDefault;
        }

        private void SaveConfigFromForm(ApiConfig config)
        {
            config.Name = TxtName.Text;
            config.Provider = ChkUseDefaultUrl.IsChecked == true ? "官网默认配置" : "自定义";
            config.ApiKey = _isPasswordVisible ? TxtApiKey.Text : PwdApiKey.Password;
            
            // ⭐ 根据复选框状态决定使用官网配置还是自定义URL
            if (ChkUseDefaultUrl.IsChecked == true)
            {
                // 使用官网默认配置
                config.BaseUrl = "https://api.gptsapi.net/v1";
            }
            else
            {
                // 使用自定义URL（已在SaveConfig_Click中验证非空）
                config.BaseUrl = TxtBaseUrl.Text.Trim();
            }
            
            var displayText = CmbModel.Text;
            var modelInfo = _allModels?.FirstOrDefault(m => m.DisplayName == displayText);
            config.Model = modelInfo != null ? modelInfo.Name : displayText;
            
            config.Temperature = SliderTemperature.Value;
            config.MaxTokens = int.TryParse(TxtMaxTokens.Text, out int maxTokens) ? maxTokens : 0;  // ⭐ 默认不限制（0 表示无限制）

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
            var newConfig = new ApiConfig
            {
                Name = "新配置",
                Provider = "官网默认配置",
                ApiKey = "",
                BaseUrl = "https://api.gptsapi.net/v1",
                Model = "gpt-4o-mini"
            };

            _appData.ApiConfigs.Add(newConfig);
            ConfigListBox.Items.Refresh();
            ConfigListBox.SelectedItem = newConfig;
        }

        private void SaveConfig_Click(object sender, RoutedEventArgs e)
        {
            if (_currentConfig == null)
                return;

            if (string.IsNullOrWhiteSpace(TxtName.Text) ||
                string.IsNullOrWhiteSpace((_isPasswordVisible ? TxtApiKey.Text : PwdApiKey.Password)) ||
                string.IsNullOrWhiteSpace(CmbModel.Text))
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
            }
        }

        private async void TestCurrentConfig_Click(object sender, RoutedEventArgs e)
        {
            var apiKey = _isPasswordVisible ? TxtApiKey.Text : PwdApiKey.Password;
            
            // ⭐ 获取实际使用的BaseUrl（考虑默认配置）
            string baseUrl = ChkUseDefaultUrl.IsChecked == true 
                ? "https://api.gptsapi.net/v1" 
                : TxtBaseUrl.Text;
            
            if (string.IsNullOrWhiteSpace(apiKey) ||
                string.IsNullOrWhiteSpace(CmbModel.Text))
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
                // ⭐ baseUrl已在前面定义，这里不需要重复定义
                var displayText = CmbModel.Text.Trim();
                var modelInfo = _allModels?.FirstOrDefault(m => m.DisplayName == displayText);
                var model = modelInfo != null ? modelInfo.Name : displayText;

                using (var httpClient = new HttpClient())
                {
                    httpClient.Timeout = TimeSpan.FromSeconds(30);

                    var requestData = new
                    {
                        model = model,
                        messages = new[] { new { role = "user", content = "你好" } },
                        temperature = 0.7,
                        max_tokens = 100,
                        stream = false
                    };

                    var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/chat/completions");
                    request.Headers.Add("Authorization", $"Bearer {apiKey}");
                    request.Content = new StringContent(
                        JsonConvert.SerializeObject(requestData),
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
        }

        private void ChkUseDefaultUrl_Changed(object sender, RoutedEventArgs e)
        {
            if (TxtBaseUrl == null || CmbProvider == null) return;
            
            if (ChkUseDefaultUrl.IsChecked == true)
            {
                // ⭐ 使用官网默认配置：隐藏URL输入框
                TxtBaseUrl.Visibility = Visibility.Collapsed;
                TxtBaseUrl.Text = "";
                CmbProvider.Text = "官网默认配置";
            }
            else
            {
                // ⭐ 自定义URL：显示空白输入框
                TxtBaseUrl.Visibility = Visibility.Visible;
                TxtBaseUrl.Text = "";
                CmbProvider.Text = "自定义";
                TxtBaseUrl.Focus();
            }
        }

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
            _currentPhrase.Category = CmbPhraseCategory.Text;
            _currentPhrase.Content = TxtPhraseContent.Text;
            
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
                FontSize = 14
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
                if (listBox.SelectedItem is string category)
                {
                    // 检查是否有快捷短语使用该分类
                    var usedCount = _appData.QuickPhrases.Count(p => p.Category == category);
                    
                    if (usedCount > 0)
                    {
                        var result = MessageBox.Show(
                            $"有 {usedCount} 个快捷短语使用了该分类，删除后这些短语的分类将变为\"默认\"。\n\n确定要删除吗？",
                            "确认删除",
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Question);
                        
                        if (result == MessageBoxResult.No)
                            return;
                        
                        // 将使用该分类的快捷短语改为"默认"
                        foreach (var phrase in _appData.QuickPhrases.Where(p => p.Category == category))
                        {
                            phrase.Category = "默认";
                        }
                    }
                    
                    _appData.QuickPhraseCategories.Remove(category);
                    listBox.Items.Refresh();
                    LoadCategories();
                    
                    var dataService = new Services.DataService();
                    dataService.SaveData(_appData);
                    
                    // 通知主窗口更新聊天界面的快捷短语分类
                    if (Owner is MainWindow mainWindow)
                    {
                        mainWindow.RefreshQuickPhrasesInChat();
                    }
                }
                else
                {
                    MessageBox.Show("请先选择要删除的分类！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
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
            DialogResult = true;
            Close();
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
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
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"加载数据管理统计失败：{ex.Message}");
            }
        }
        
        /// <summary>
        /// 更新图片附件统计
        /// </summary>
        private void UpdateAttachmentStatistics()
        {
            Task.Run(() =>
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
                    });
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"更新图片统计失败：{ex.Message}");
                }
            });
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

                        // 1. 导出API配置
                        if (_appData.ApiConfigs != null && _appData.ApiConfigs.Count > 0)
                        {
                            var apiJson = JsonConvert.SerializeObject(_appData.ApiConfigs, Formatting.Indented);
                            File.WriteAllText(Path.Combine(tempDir, "api_configs.json"), apiJson);
                            exportSummary.AppendLine($"✓ API配置：{_appData.ApiConfigs.Count} 个");
                            exportedCount++;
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
                            exportSummary.AppendLine($"✓ 聊天记录：{_appData.Conversations.Count} 个对话");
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

                        // 6. 导出图片附件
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

                        // 7. 创建说明文件
                        var readmeContent = "AIPT 完整数据备份\n" +
                            "====================\n\n" +
                            $"备份时间：{DateTime.Now:yyyy年MM月dd日 HH:mm:ss}\n\n" +
                            "📦 备份内容：\n" +
                            "━━━━━━━━━━━━━━━━━━━━\n" +
                            "1. api_configs.json - API配置信息\n" +
                            "   包含所有API密钥、模型设置\n\n" +
                            "2. user_profile.json - 全局配置\n" +
                            "   包含系统提示词、用户信息\n\n" +
                            "3. quick_phrases.json - 快捷短语\n" +
                            "   包含所有快捷短语和分类\n\n" +
                            "4. conversations.json - 聊天记录\n" +
                            "   包含所有对话历史和分组\n\n" +
                            "5. tray_settings.json - 托盘设置\n" +
                            "   包含快捷键、主题、激活密钥\n\n" +
                            "6. Attachments/ - 图片附件文件夹\n" +
                            "   包含所有聊天中上传的图片\n\n" +
                            "📥 导入方法：\n" +
                            "━━━━━━━━━━━━━━━━━━━━\n" +
                            "1. 打开 AIPT 应用程序\n" +
                            "2. 点击\"设置\"按钮（⚙️图标）\n" +
                            "3. 切换到\"数据管理\"选项卡\n" +
                            "4. 点击\"📥 一键导入全部数据\"按钮\n" +
                            "5. 选择此ZIP文件\n" +
                            "6. 确认导入并重启应用\n\n" +
                            "⚠️ 重要提示：\n" +
                            "━━━━━━━━━━━━━━━━━━━━\n" +
                            "• 导入会完全覆盖当前所有数据\n" +
                            "• 强烈建议导入前先导出当前数据作为备份\n" +
                            "• 导入后必须重启应用才能正确加载所有数据\n" +
                            "• 图片附件会自动恢复到正确位置\n" +
                            "• 激活密钥会被恢复（如果原备份已激活）\n\n" +
                            "📝 技术说明：\n" +
                            "━━━━━━━━━━━━━━━━━━━━\n" +
                            "- 文件格式：ZIP压缩包\n" +
                            "- 数据格式：JSON + 二进制文件\n" +
                            "- 兼容版本：AIPT v3.5+\n" +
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
                    "• API配置和密钥\n" +
                    "• 全局配置（系统提示词、用户信息）\n" +
                    "• 快捷短语和分类\n" +
                    "• 聊天记录和分组\n" +
                    "• 托盘设置（快捷键、主题、激活密钥）\n" +
                    "• 图片附件\n\n" +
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

                        // 1. 导入API配置
                        var apiConfigFile = Path.Combine(tempDir, "api_configs.json");
                        if (File.Exists(apiConfigFile))
                        {
                            var json = File.ReadAllText(apiConfigFile);
                            var apiConfigs = JsonConvert.DeserializeObject<List<ApiConfig>>(json);
                            if (apiConfigs != null && apiConfigs.Count > 0)
                            {
                                _appData.ApiConfigs.Clear();
                                foreach (var config in apiConfigs)
                                    _appData.ApiConfigs.Add(config);
                                importSummary.AppendLine($"✓ API配置：{apiConfigs.Count} 个");
                                importedCount++;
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
                                    
                                    importSummary.AppendLine($"✓ 聊天记录：{conversations.Count} 个对话");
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

                        // 6. 导入图片附件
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

                        // 刷新界面统计
                        LoadUserProfile();
                        LoadQuickPhrases();
                        LoadDataManagementStats();

                        importSummary.AppendLine($"\n✅ 数据已保存！");
                        importSummary.AppendLine($"\n⚠️ 建议重启应用以确保所有数据正确加载。");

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
                    var json = JsonConvert.SerializeObject(conversations, Formatting.Indented);
                    File.WriteAllText(dialog.FileName, json);

                    MessageBox.Show(
                        $"✅ 成功导出 {conversations.Count} 个对话\n\n文件位置：\n{dialog.FileName}",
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
        /// 导入聊天记录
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
                    var conversations = JsonConvert.DeserializeObject<List<Conversation>>(json);

                    if (conversations != null && conversations.Count > 0)
                    {
                        var result = MessageBox.Show(
                            $"确定要导入 {conversations.Count} 个对话吗？\n\n" +
                            "⚠️ 这将添加到现有对话中（不会覆盖）",
                            "确认导入",
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Question
                        );

                        if (result == MessageBoxResult.Yes)
                        {
                            // ⭐ 检查并处理分组ID：如果对话的分组不存在，分配到默认分组
                            var defaultGroup = _appData.Groups.FirstOrDefault();
                            if (defaultGroup == null)
                            {
                                // 如果没有分组，创建一个默认分组
                                defaultGroup = new ConversationGroup { Name = "默认分组" };
                                _appData.Groups.Add(defaultGroup);
                            }
                            
                            int assignedToDefault = 0;
                            foreach (var conv in conversations)
                            {
                                // 检查对话的分组是否存在
                                bool groupExists = _appData.Groups.Any(g => g.Id == conv.GroupId);
                                if (!groupExists)
                                {
                                    // 分组不存在，分配到默认分组
                                    conv.GroupId = defaultGroup.Id;
                                    assignedToDefault++;
                                }
                                
                                _appData.Conversations.Add(conv);
                            }

                            var dataService = new Services.DataService();
                            dataService.SaveData(_appData);
                            TxtConversationCount.Text = _appData.Conversations.Count.ToString();

                            string message = $"✅ 成功导入 {conversations.Count} 个对话";
                            if (assignedToDefault > 0)
                            {
                                message += $"\n\n其中 {assignedToDefault} 个对话的原分组不存在，已分配到默认分组。";
                            }
                            message += "\n\n对话已添加，关闭设置窗口后将自动刷新。";
                            
                            MessageBox.Show(
                                message,
                                "导入成功",
                                MessageBoxButton.OK,
                                MessageBoxImage.Information
                            );
                        }
                    }
                    else
                    {
                        MessageBox.Show(
                            "文件中没有找到有效的对话数据",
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
                    var json = JsonConvert.SerializeObject(apiConfigs, Formatting.Indented);
                    File.WriteAllText(dialog.FileName, json);

                    MessageBox.Show(
                        $"✅ 成功导出 {apiConfigs.Count} 个API配置\n\n文件位置：\n{dialog.FileName}",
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

                        // 添加导入的配置
                        foreach (var config in apiConfigs)
                        {
                            _appData.ApiConfigs.Add(config);
                        }

                        var dataService = new Services.DataService();
                        dataService.SaveData(_appData);
                        TxtApiConfigCount.Text = _appData.ApiConfigs.Count.ToString();
                        
                        // 刷新API配置列表
                        ConfigListBox.ItemsSource = null;
                        ConfigListBox.ItemsSource = _appData.ApiConfigs;

                        string mode = result == MessageBoxResult.Yes ? "覆盖" : "叠加";
                        MessageBox.Show(
                            $"✅ 成功以【{mode}模式】导入 {apiConfigs.Count} 个API配置\n\n" +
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

                    // 更新统计
                    UpdateAttachmentStatistics();

                    var files = Directory.GetFiles(attachmentPath);
                    MessageBox.Show(
                        $"✅ 成功导入图片附件\n\n" +
                        $"当前图片总数：{files.Length} 张",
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

        #endregion

        /// <summary>
        /// 清理聊天记录（保留用于清理按钮）
        /// </summary>
        private void CleanConversations_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                int count = _appData.Conversations?.Count ?? 0;
                if (count == 0)
                {
                    MessageBox.Show("没有可清理的聊天记录", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var result = MessageBox.Show(
                    $"⚠️ 确定要删除所有聊天记录吗？\n\n" +
                    $"将删除 {count} 个对话，此操作不可撤销！",
                    "确认清理",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning
                );

                if (result == MessageBoxResult.Yes)
                {
                    _appData.Conversations.Clear();
                    var dataService = new Services.DataService();
                    dataService.SaveData(_appData);

                    // 更新界面统计
                    TxtConversationCount.Text = "0";
                    LoadDataManagementStats();

                    MessageBox.Show(
                        $"✅ 成功清理 {count} 个对话",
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
                    "• 所有聊天记录和分组\n" +
                    "• 所有 API 配置\n" +
                    "• 全局配置（系统提示词、用户信息）\n" +
                    "• 所有快捷短语和分类\n" +
                    "• 所有图片附件\n" +
                    "• 托盘设置（快捷键、主题、激活密钥）\n\n" +
                    "恢复为：\n" +
                    "• 默认的快捷短语分类（默认、问候、请求、感谢、工作、编程）\n" +
                    "• 固定快捷键：Alt+空格（快速呼出/隐藏）\n" +
                    "• 可选快捷键：Ctrl+Shift+A（可在设置中自定义）\n" +
                    "• 明亮主题\n\n" +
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

                // 1. 清理聊天记录
                int convCount = _appData.Conversations?.Count ?? 0;
                _appData.Conversations?.Clear();
                _appData.Groups?.Clear();
                summary.AppendLine($"• 清除聊天记录：{convCount} 个对话");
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

                // 5. 重置托盘设置
                _appData.TraySettings = new TraySettings
                {
                    HotKeyModifiers = "Ctrl+Shift",
                    HotKey = "A",
                    ThemeMode = 0, // 0=明亮模式
                    ShowTrayTip = true,
                    MinimizeToTray = false,
                    IsActivated = false,
                    ActivationApiKey = null,
                    ActivationDate = null
                };
                summary.AppendLine("• 重置托盘设置：Alt+空格(固定)、Ctrl+Shift+A(可选)、主题(明亮)");

                // 6. 清理图片附件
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
                summary.AppendLine($"• 清除图片附件：{imageCount} 张");

                // 保存数据
                var dataService = new Services.DataService();
                dataService.SaveData(_appData);

                // 刷新界面
                LoadUserProfile();
                LoadQuickPhrases();
                LoadCategories();
                LoadDataManagementStats();

                // 刷新聊天界面
                var mainWindow = Application.Current.MainWindow as MainWindow;
                mainWindow?.RefreshQuickPhrasesInChat();

                summary.AppendLine($"\n✅ 共处理 {totalItems + imageCount} 项数据");
                summary.AppendLine("\n⚠️ 建议立即重启应用以确保所有设置生效！");

                MessageBox.Show(
                    summary.ToString(),
                    "初始化完成",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information
                );

                // 提示重启
                var restartResult = MessageBox.Show(
                    "初始化已完成！\n\n" +
                    "建议立即重启应用以确保所有设置正确加载。\n\n" +
                    "是否立即关闭应用？\n" +
                    "（关闭后请手动重新启动）",
                    "建议重启",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question
                );

                if (restartResult == MessageBoxResult.Yes)
                {
                    Application.Current.Shutdown();
                }
                else
                {
                    Close();
                }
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
    }
}
