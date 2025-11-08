using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AiCallPlatform.Models;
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
        private List<ModelInfo> _allModels;
        private bool _isPasswordVisible = false;

        public SettingsWindow(AppData appData)
        {
            InitializeComponent();
            _appData = appData;
            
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
            
            ConfigListBox.ItemsSource = _appData.ApiConfigs;

            if (_appData.ApiConfigs.Count > 0)
            {
                ConfigListBox.SelectedIndex = 0;
            }
        }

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
            // 确保模型库已加载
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
            // 更新价格显示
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

        private string ExtractModelName(string displayText)
        {
            // 从显示文本中提取真实模型名称
            if (_allModels == null || _allModels.Count == 0)
                return displayText;
                
            var model = _allModels.FirstOrDefault(m => m.DisplayName == displayText);
            return model?.Name ?? displayText;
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
            TxtName.Text = config.Name;
            CmbProvider.Text = config.Provider;
            
            // 设置密钥到PasswordBox和TextBox
            PwdApiKey.Password = config.ApiKey;
            TxtApiKey.Text = config.ApiKey;
            
            TxtBaseUrl.Text = config.BaseUrl;
            
            // 尝试找到匹配的模型并显示名称
            var modelInfo = _allModels?.FirstOrDefault(m => m.Name == config.Model);
            CmbModel.Text = modelInfo != null ? modelInfo.DisplayName : config.Model;
            
            // 触发价格显示更新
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
            config.Provider = CmbProvider.Text;
            
            // 从当前显示的控件获取密钥
            config.ApiKey = _isPasswordVisible ? TxtApiKey.Text : PwdApiKey.Password;
            
            config.BaseUrl = TxtBaseUrl.Text;
            
            // 从显示名称中提取真实模型名称
            var displayText = CmbModel.Text;
            var modelInfo = _allModels?.FirstOrDefault(m => m.DisplayName == displayText);
            config.Model = modelInfo != null ? modelInfo.Name : displayText;
            
            config.Temperature = SliderTemperature.Value;
            config.MaxTokens = int.TryParse(TxtMaxTokens.Text, out int maxTokens) ? maxTokens : 2000;

            if (ChkIsDefault.IsChecked == true)
            {
                // 取消其他配置的默认状态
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
                Provider = "自定义",
                ApiKey = "",
                BaseUrl = "https://api.gptsapi.net/v1",
                Model = "gpt-4o"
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
                string.IsNullOrWhiteSpace(TxtApiKey.Text) ||
                string.IsNullOrWhiteSpace(TxtBaseUrl.Text) ||
                string.IsNullOrWhiteSpace(CmbModel.Text))
            {
                MessageBox.Show("请填写所有必填字段！", "验证错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            SaveConfigFromForm(_currentConfig);
            ConfigListBox.Items.Refresh();
            
            // 保存数据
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
            }
        }

        private async void TestCurrentConfig_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtApiKey.Text) ||
                string.IsNullOrWhiteSpace(TxtBaseUrl.Text) ||
                string.IsNullOrWhiteSpace(CmbModel.Text))
            {
                MessageBox.Show("请先填写 API Key、Base URL 和模型！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var button = sender as Button;
            var originalContent = button.Content;
            button.Content = "测试中...";
            button.IsEnabled = false;

            try
            {
                var baseUrl = TxtBaseUrl.Text.Trim();
                var apiKey = TxtApiKey.Text.Trim();
                
                // 从显示名称中提取真实模型名称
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
                // 显示密钥
                TxtApiKey.Text = PwdApiKey.Password;
                PwdApiKey.Visibility = Visibility.Collapsed;
                TxtApiKey.Visibility = Visibility.Visible;
                BtnTogglePassword.Content = "🙈";
                BtnTogglePassword.ToolTip = "隐藏密钥";
            }
            else
            {
                // 隐藏密钥
                PwdApiKey.Password = TxtApiKey.Text;
                TxtApiKey.Visibility = Visibility.Collapsed;
                PwdApiKey.Visibility = Visibility.Visible;
                BtnTogglePassword.Content = "👁";
                BtnTogglePassword.ToolTip = "显示密钥";
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
            Close();
        }


        #region 窗口控制功能

        /// <summary>
        /// 标题栏拖动窗口
        /// </summary>
        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 1)
            {
                DragMove();
            }
        }

        /// <summary>
        /// 关闭窗口
        /// </summary>
        private void CloseWindow_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
            Close();
        }

        #endregion

        #region 可编辑ComboBox处理

        /// <summary>
        /// 可编辑文本框点击时打开下拉列表
        /// </summary>
        private void EditableTextBox_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            var textBox = sender as TextBox;
            if (textBox != null)
            {
                // 查找父级ComboBox
                var comboBox = FindParent<ComboBox>(textBox);
                if (comboBox != null && !comboBox.IsDropDownOpen)
                {
                    comboBox.IsDropDownOpen = true;
                    e.Handled = true;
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

        /// <summary>
        /// 调整窗口大小
        /// </summary>
        private void ResizeWindow(object sender, System.Windows.Input.MouseButtonEventArgs e)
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
                var hwndSource = System.Windows.PresentationSource.FromVisual(this) as System.Windows.Interop.HwndSource;
                if (hwndSource != null)
                {
                    NativeMethods.SendMessage(hwndSource.Handle, 0x112, (System.IntPtr)(61440 + direction), System.IntPtr.Zero);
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
            public static extern System.IntPtr SendMessage(System.IntPtr hWnd, uint Msg, System.IntPtr wParam, System.IntPtr lParam);
        }

        #endregion
    }
}



