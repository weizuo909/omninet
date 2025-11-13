using System;
using System.Collections.Generic;
using System.IO;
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
            
            // 加载API配置列表
            ConfigListBox.ItemsSource = _appData.ApiConfigs;
            if (_appData.ApiConfigs.Count > 0)
            {
                ConfigListBox.SelectedIndex = 0;
            }
            
            // 加载全局用户配置
            LoadUserProfile();
            
            // 加载快捷短语列表
            LoadQuickPhrases();
            
            // 加载图片库
            LoadImageGallery();
            
            // 加载快捷方式状态
            LoadShortcutStatus();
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
            config.MaxTokens = int.TryParse(TxtMaxTokens.Text, out int maxTokens) ? maxTokens : 2000;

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
            QuickPhraseListBox.ItemsSource = _appData.QuickPhrases;
            if (_appData.QuickPhrases.Count > 0)
            {
                QuickPhraseListBox.SelectedIndex = 0;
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
            }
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
    }
}
