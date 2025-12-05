using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using OMNINET.Models;
using OMNINET.Services;

namespace OMNINET.Views
{
    /// <summary>
    /// Metaso 专题库管理窗口
    /// </summary>
    public partial class MetasoTopicLibraryWindow : Window
    {
        private readonly AppData _appData;
        private readonly MetasoApiService _metasoApiService;
        private MetasoTopic _currentTopic;
        
        // 拖放相关
        private Point _dragStartPoint;
        #pragma warning disable CS0414 // 为将来扩展保留
        private bool _isDragging;
        #pragma warning restore CS0414

        public MetasoTopicLibraryWindow(AppData appData)
        {
            InitializeComponent();
            _appData = appData;
            _metasoApiService = new MetasoApiService();
            
            // 确保列表已初始化
            if (_appData.MetasoTopics == null)
            {
                _appData.MetasoTopics = new List<MetasoTopic>();
            }
            
            LoadTopics();
            UpdateStatistics();
        }

        #region 窗口操作

        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                // 双击最大化/还原
                WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            }
            else
            {
                DragMove();
            }
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                Close();
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            SaveAllChanges();
            DialogResult = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        #endregion

        #region 专题列表操作

        private void LoadTopics()
        {
            TopicListBox.ItemsSource = null;
            TopicListBox.ItemsSource = _appData.MetasoTopics.OrderBy(t => t.SortOrder).ToList();
        }

        private void UpdateStatistics()
        {
            var topicCount = _appData.MetasoTopics?.Count ?? 0;
            var totalFiles = _appData.MetasoTopics?.Sum(t => t.FileCount) ?? 0;

            TxtTopicCount.Text = topicCount.ToString();
            TxtTopicCountTop.Text = topicCount.ToString();
            TxtTotalFileCount.Text = totalFiles.ToString();
            TxtFileCountTop.Text = totalFiles.ToString();
        }

        private void TopicListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (TopicListBox.SelectedItem is MetasoTopic topic)
            {
                _currentTopic = topic;
                LoadTopicDetails(topic);
                BtnDeleteTopic.IsEnabled = true;
                
                // 显示详情面板
                TopicDetailPanel.Visibility = Visibility.Visible;
                FileUploadPanel.Visibility = Visibility.Visible;
                NoTopicSelectedPanel.Visibility = Visibility.Collapsed;
                
                // 更新文件数显示
                UpdateFileCountDisplay();
            }
            else
            {
                _currentTopic = null;
                BtnDeleteTopic.IsEnabled = false;
                
                // 隐藏详情面板
                TopicDetailPanel.Visibility = Visibility.Collapsed;
                FileUploadPanel.Visibility = Visibility.Collapsed;
                NoTopicSelectedPanel.Visibility = Visibility.Visible;
            }
        }

        private void LoadTopicDetails(MetasoTopic topic)
        {
            TxtTopicName.Text = topic.Name;
            TxtTopicDescription.Text = topic.Description;
            TxtTopicTopicId.Text = topic.TopicId;
            TxtTopicDirRootId.Text = topic.DirRootId;
            
            TxtTopicTitle.Text = $"📁 {topic.DisplayName}";
            
            // 判断专题是否已在服务器创建
            var isCreated = !string.IsNullOrEmpty(topic.TopicId) && !string.IsNullOrEmpty(topic.DirRootId);
            
            // 控制字段的可编辑状态
            TxtTopicName.IsReadOnly = isCreated;
            TxtTopicDescription.IsReadOnly = isCreated;
            TxtTopicName.Background = isCreated ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(240, 240, 240)) : System.Windows.Media.Brushes.White;
            TxtTopicDescription.Background = isCreated ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(240, 240, 240)) : System.Windows.Media.Brushes.White;
            
            // 控制按钮和状态显示
            BtnCreateTopic.Visibility = isCreated ? Visibility.Collapsed : Visibility.Visible;
            TopicCreatedStatus.Visibility = isCreated ? Visibility.Visible : Visibility.Collapsed;
            
            // 更新信息显示
            if (isCreated)
            {
                TxtInfoTopicId.Text = topic.TopicId ?? "-";
                TxtInfoDirRootId.Text = topic.DirRootId ?? "-";
                TxtInfoFileCount.Text = topic.FileCount.ToString();
                TopicInfoBorder.Visibility = Visibility.Visible;
            }
            else
            {
                TopicInfoBorder.Visibility = Visibility.Collapsed;
            }
        }

        private void AddTopic_Click(object sender, RoutedEventArgs e)
        {
            var newTopic = new MetasoTopic
            {
                Name = "新专题",
                Description = "",
                SortOrder = _appData.MetasoTopics.Count
            };

            _appData.MetasoTopics.Add(newTopic);
            LoadTopics();
            TopicListBox.SelectedItem = newTopic;
            UpdateStatistics();
        }

        private async void DeleteTopic_Click(object sender, RoutedEventArgs e)
        {
            if (_currentTopic == null) return;

            // 判断专题是否已在服务器创建
            var isCreatedOnServer = !string.IsNullOrEmpty(_currentTopic.TopicId);
            
            string message;
            if (isCreatedOnServer)
            {
                message = $"确定要删除专题 '{_currentTopic.DisplayName}' 吗？\n\n" +
                         $"⚠️ 此操作将同时删除 Metaso 服务器上的专题及其所有文件！\n\n" +
                         $"此操作不可恢复，是否继续？";
            }
            else
            {
                message = $"确定要删除专题 '{_currentTopic.DisplayName}' 吗？\n\n" +
                         $"该专题尚未在服务器创建，仅删除本地配置。";
            }
            
            var result = MessageBox.Show(message, "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (result != MessageBoxResult.Yes) return;
            
            // 如果已在服务器创建，尝试删除服务器上的专题
            if (isCreatedOnServer)
            {
                var apiKey = GetMetasoApiKey();
                if (string.IsNullOrEmpty(apiKey))
                {
                    var forceDelete = MessageBox.Show(
                        "未配置 Metaso API Key，无法删除服务器上的专题。\n\n" +
                        "是否强制删除本地配置？\n" +
                        "（服务器上的专题需要在 Metaso 网站手动删除）",
                        "强制删除",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning);
                    if (forceDelete != MessageBoxResult.Yes) return;
                }
                else
                {
                    try
                    {
                        _metasoApiService.SetApiKey(apiKey);
                        var deleteResult = await _metasoApiService.DeleteTopicAsync(_currentTopic.TopicId);
                        
                        if (!deleteResult.IsSuccess)
                        {
                            var forceDelete = MessageBox.Show(
                                $"从服务器删除失败: {deleteResult.GetErrorMessage()}\n\n" +
                                $"是否强制删除本地配置？\n" +
                                $"（服务器上的专题可能需要手动删除）",
                                "强制删除",
                                MessageBoxButton.YesNo,
                                MessageBoxImage.Warning);
                            if (forceDelete != MessageBoxResult.Yes) return;
                        }
                        else
                        {
                            System.Diagnostics.Debug.WriteLine($"✅ 服务器专题已删除: {_currentTopic.TopicId}");
                        }
                    }
                    catch (Exception ex)
                    {
                        var forceDelete = MessageBox.Show(
                            $"删除服务器专题时出错: {ex.Message}\n\n" +
                            $"是否强制删除本地配置？",
                            "强制删除",
                            MessageBoxButton.YesNo,
                            MessageBoxImage.Warning);
                        if (forceDelete != MessageBoxResult.Yes) return;
                    }
                }
            }
            
            // 删除本地配置
            _appData.MetasoTopics.Remove(_currentTopic);
            _currentTopic = null;
            LoadTopics();
            UpdateStatistics();
            
            // 清空详情
            TopicDetailPanel.Visibility = Visibility.Collapsed;
            FileUploadPanel.Visibility = Visibility.Collapsed;
            NoTopicSelectedPanel.Visibility = Visibility.Visible;
            
            MessageBox.Show("专题已删除！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void SaveTopic_Click(object sender, RoutedEventArgs e)
        {
            if (_currentTopic == null) return;

            _currentTopic.Name = TxtTopicName.Text?.Trim() ?? "未命名专题";
            _currentTopic.Description = TxtTopicDescription.Text?.Trim() ?? "";
            _currentTopic.TopicId = TxtTopicTopicId.Text?.Trim() ?? "";
            _currentTopic.DirRootId = TxtTopicDirRootId.Text?.Trim() ?? "";
            _currentTopic.UpdatedAt = DateTime.Now;

            LoadTopics();
            
            // 重新选中当前专题
            TopicListBox.SelectedItem = _appData.MetasoTopics.FirstOrDefault(t => t.Id == _currentTopic.Id);
            
            MessageBox.Show("专题已保存！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        #endregion

        #region Metaso API 操作

        /// <summary>
        /// 快速创建专题（从欢迎界面）
        /// </summary>
        private async void QuickCreateTopic_Click(object sender, RoutedEventArgs e)
        {
            var name = TxtQuickTopicName.Text?.Trim();
            if (string.IsNullOrEmpty(name))
            {
                MessageBox.Show("请输入专题名称！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // 获取 API Key
            var apiKey = GetMetasoApiKey();
            if (string.IsNullOrEmpty(apiKey))
            {
                MessageBox.Show("请先在专家模式配置中设置 Metaso API Key！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                _metasoApiService.SetApiKey(apiKey);
                
                var result = await _metasoApiService.CreateTopicAsync(name, TxtQuickTopicDesc.Text?.Trim());
                
                if (result.IsSuccess && result.Data != null)
                {
                    // 创建本地专题对象
                    var newTopic = new MetasoTopic
                    {
                        Name = name,
                        Description = TxtQuickTopicDesc.Text?.Trim() ?? "",
                        TopicId = result.Data.Id,
                        DirRootId = result.Data.DirRootId,
                        SortOrder = _appData.MetasoTopics.Count
                    };
                    _appData.MetasoTopics.Add(newTopic);
                    
                    // 保存引用和ID，因为 LoadTopics() 会触发 SelectionChanged
                    var createdTopicId = newTopic.Id;
                    
                    // 更新 UI
                    LoadTopics();
                    // 使用保存的 ID 查找
                    TopicListBox.SelectedItem = _appData.MetasoTopics.FirstOrDefault(t => t.Id == createdTopicId);
                    _currentTopic = newTopic; // 设置当前专题
                    UpdateStatistics();
                    
                    // 显示详情面板
                    TopicDetailPanel.Visibility = Visibility.Visible;
                    FileUploadPanel.Visibility = Visibility.Visible;
                    NoTopicSelectedPanel.Visibility = Visibility.Collapsed;
                    
                    // 填充详情表单
                    TxtTopicName.Text = name;
                    TxtTopicDescription.Text = TxtQuickTopicDesc.Text?.Trim() ?? "";
                    TxtTopicTopicId.Text = result.Data.Id;
                    TxtTopicDirRootId.Text = result.Data.DirRootId;
                    
                    TxtInfoTopicId.Text = result.Data.Id;
                    TxtInfoDirRootId.Text = result.Data.DirRootId;
                    TopicInfoBorder.Visibility = Visibility.Visible;
                    
                    // 重新加载详情以更新 UI 状态（锁定字段）
                    LoadTopicDetails(_currentTopic);
                    
                    MessageBox.Show(
                        $"✅ 专题创建成功！\n\n" +
                        $"专题名称: {name}\n" +
                        $"searchTopicId: {result.Data.Id}\n" +
                        $"dirRootId: {result.Data.DirRootId}\n\n" +
                        $"信息已锁定，与服务器保持同步。",
                        "成功",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show($"创建专题失败: {result.GetErrorMessage()}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"创建专题时发生错误: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void CreateMetasoTopic_Click(object sender, RoutedEventArgs e)
        {
            var name = TxtTopicName.Text?.Trim();
            if (string.IsNullOrEmpty(name))
            {
                MessageBox.Show("请先输入专题名称！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // 获取 API Key
            var apiKey = GetMetasoApiKey();
            if (string.IsNullOrEmpty(apiKey))
            {
                MessageBox.Show("请先在专家模式配置中设置 Metaso API Key！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                _metasoApiService.SetApiKey(apiKey);
                
                var result = await _metasoApiService.CreateTopicAsync(name, TxtTopicDescription.Text?.Trim());
                
                if (result.IsSuccess && result.Data != null)
                {
                    // 如果当前没有选中专题，先创建一个本地专题对象
                    if (_currentTopic == null)
                    {
                        _currentTopic = new MetasoTopic
                        {
                            Name = name,
                            Description = TxtTopicDescription.Text?.Trim() ?? "",
                            SortOrder = _appData.MetasoTopics.Count
                        };
                        _appData.MetasoTopics.Add(_currentTopic);
                    }
                    
                    _currentTopic.TopicId = result.Data.Id;
                    _currentTopic.DirRootId = result.Data.DirRootId;
                    _currentTopic.Name = name;
                    _currentTopic.Description = TxtTopicDescription.Text?.Trim() ?? ""; // 保存描述
                    _currentTopic.UpdatedAt = DateTime.Now;
                    
                    // 保存引用，因为 LoadTopics() 会触发 SelectionChanged 导致 _currentTopic 被重置
                    var createdTopic = _currentTopic;
                    var createdTopicId = _currentTopic.Id;
                    
                    // 更新 UI
                    TxtTopicTopicId.Text = result.Data.Id;
                    TxtTopicDirRootId.Text = result.Data.DirRootId;
                    
                    TxtInfoTopicId.Text = result.Data.Id;
                    TxtInfoDirRootId.Text = result.Data.DirRootId;
                    TopicInfoBorder.Visibility = Visibility.Visible;
                    
                    // 显示详情面板和文件上传区
                    TopicDetailPanel.Visibility = Visibility.Visible;
                    FileUploadPanel.Visibility = Visibility.Visible;
                    NoTopicSelectedPanel.Visibility = Visibility.Collapsed;
                    
                    LoadTopics();
                    // 使用保存的 ID 查找，避免 _currentTopic 被重置为 null
                    TopicListBox.SelectedItem = _appData.MetasoTopics.FirstOrDefault(t => t.Id == createdTopicId);
                    _currentTopic = createdTopic; // 恢复引用
                    UpdateStatistics();
                    
                    // 重新加载详情以更新 UI 状态（锁定字段）
                    LoadTopicDetails(_currentTopic);
                    
                    MessageBox.Show(
                        $"✅ 专题创建成功！\n\n" +
                        $"专题名称: {name}\n" +
                        $"searchTopicId: {result.Data.Id}\n" +
                        $"dirRootId: {result.Data.DirRootId}\n\n" +
                        $"信息已锁定，与服务器保持同步。",
                        "成功",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
                else
                {
                    MessageBox.Show($"创建专题失败: {result.GetErrorMessage()}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"创建专题时发生错误: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private string GetMetasoApiKey()
        {
            // 从专家配置中获取 Metaso API Key
            var metasoConfig = _appData.ExpertConfigs?.FirstOrDefault(c => 
                c.Url?.Contains("metaso.cn") == true && !string.IsNullOrEmpty(c.ApiKey));
            
            return metasoConfig?.ApiKey;
        }

        #endregion

        #region 文件管理

        /// <summary>
        /// 打开文件管理器
        /// </summary>
        private void OpenFileManager_Click(object sender, RoutedEventArgs e)
        {
            if (_currentTopic == null) return;
            
            if (string.IsNullOrEmpty(_currentTopic.DirRootId))
            {
                MessageBox.Show("请先创建专题后再管理文件！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var apiKey = GetMetasoApiKey();
            if (string.IsNullOrEmpty(apiKey))
            {
                MessageBox.Show("请先在专家模式配置中设置 Metaso API Key！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var fileManager = new TopicFileManagerWindow(_currentTopic, apiKey, _appData)
            {
                Owner = this,
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            
            // 订阅文件数量变化事件，实时更新显示
            fileManager.FileCountChanged += (newCount) =>
            {
                Dispatcher.Invoke(() =>
                {
                    if (_currentTopic != null)
                    {
                        _currentTopic.FileCount = newCount;
                        // 更新相关显示控件
                        TxtInfoFileCount.Text = newCount.ToString();
                        TxtTotalFileCount.Text = newCount.ToString();
                        UpdateStatistics(); // 更新统计信息
                        _appData.MarkDirty(); // 标记数据需要保存
                    }
                });
            };
            
            fileManager.ShowDialog();
            
            // 刷新文件数显示（作为后备）
            UpdateFileCountDisplay();
        }

        /// <summary>
        /// 更新文件数显示
        /// </summary>
        private async void UpdateFileCountDisplay()
        {
            if (_currentTopic == null || string.IsNullOrEmpty(_currentTopic.DirRootId)) return;

            var apiKey = GetMetasoApiKey();
            if (string.IsNullOrEmpty(apiKey)) return;

            try
            {
                _metasoApiService.SetApiKey(apiKey);
                var result = await _metasoApiService.GetTopicFilesAsync(_currentTopic.DirRootId);
                
                if (result.IsSuccess && result.Data != null)
                {
                    var fileCount = result.Data.Count;
                    _currentTopic.FileCount = fileCount;
                    TxtInfoFileCount.Text = fileCount.ToString();
                    TxtFileCountDisplay.Text = $"{fileCount} 个文件";
                    UpdateStatistics();
                }
            }
            catch { }
        }

        #endregion

        #region 拖放排序

        private void TopicListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _dragStartPoint = e.GetPosition(null);
        }

        private void TopicListBox_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed) return;

            Point mousePos = e.GetPosition(null);
            Vector diff = _dragStartPoint - mousePos;

            if (Math.Abs(diff.X) > SystemParameters.MinimumHorizontalDragDistance ||
                Math.Abs(diff.Y) > SystemParameters.MinimumVerticalDragDistance)
            {
                if (TopicListBox.SelectedItem is MetasoTopic topic)
                {
                    _isDragging = true;
                    DragDrop.DoDragDrop(TopicListBox, topic, DragDropEffects.Move);
                    _isDragging = false;
                }
            }
        }

        private void TopicListBox_DragOver(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(typeof(MetasoTopic)))
            {
                e.Effects = DragDropEffects.None;
                return;
            }
            e.Effects = DragDropEffects.Move;
        }

        private void TopicListBox_Drop(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(typeof(MetasoTopic))) return;

            var droppedTopic = e.Data.GetData(typeof(MetasoTopic)) as MetasoTopic;
            if (droppedTopic == null) return;

            // 获取放置位置
            var targetElement = e.OriginalSource as FrameworkElement;
            while (targetElement != null && !(targetElement.DataContext is MetasoTopic))
            {
                targetElement = targetElement.Parent as FrameworkElement;
            }

            if (targetElement?.DataContext is MetasoTopic targetTopic && targetTopic != droppedTopic)
            {
                var oldIndex = _appData.MetasoTopics.IndexOf(droppedTopic);
                var newIndex = _appData.MetasoTopics.IndexOf(targetTopic);

                if (oldIndex >= 0 && newIndex >= 0)
                {
                    _appData.MetasoTopics.RemoveAt(oldIndex);
                    _appData.MetasoTopics.Insert(newIndex, droppedTopic);

                    // 更新排序顺序
                    for (int i = 0; i < _appData.MetasoTopics.Count; i++)
                    {
                        _appData.MetasoTopics[i].SortOrder = i;
                    }

                    LoadTopics();
                    TopicListBox.SelectedItem = droppedTopic;
                }
            }
        }

        #endregion

        #region 保存

        private void SaveAllChanges()
        {
            try
            {
                var dataService = new DataService();
                dataService.SaveData(_appData);
                System.Diagnostics.Debug.WriteLine("✅ 专题库数据已保存");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 保存专题库数据失败: {ex.Message}");
            }
        }

        #endregion
    }
}

