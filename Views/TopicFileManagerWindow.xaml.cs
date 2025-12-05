using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Win32;
using OMNINET.Models;
using OMNINET.Services;

namespace OMNINET.Views
{
    /// <summary>
    /// 专题文件管理窗口
    /// </summary>
    public partial class TopicFileManagerWindow : Window
    {
        private readonly MetasoTopic _topic;
        private readonly MetasoApiService _metasoApiService;
        private readonly string _apiKey;
        private readonly ObservableCollection<MetasoTopicFile> _files;
        private string _selectedFilePath;
        private bool _isPolling;
        private readonly object _filesLock = new object();

        public TopicFileManagerWindow(MetasoTopic topic, string apiKey)
        {
            InitializeComponent();
            
            _topic = topic;
            _apiKey = apiKey;
            _metasoApiService = new MetasoApiService();
            _metasoApiService.SetApiKey(apiKey);
            _files = new ObservableCollection<MetasoTopicFile>();
            
            // 启用跨线程访问 ObservableCollection
            BindingOperations.EnableCollectionSynchronization(_files, _filesLock);
            
            FileListView.ItemsSource = _files;
            
            TxtTopicName.Text = $"📁 {topic.Name}";
            
            // 确保主题资源正确继承（从 Application.Current.Resources 获取）
            EnsureThemeResources();
            
            Closing += (s, e) => _isPolling = false;
            
            System.Diagnostics.Debug.WriteLine($"[TopicFileManager] 窗口初始化完成，专题: {topic.Name}");
        }
        
        /// <summary>
        /// 确保主题资源正确应用
        /// </summary>
        private void EnsureThemeResources()
        {
            try
            {
                // 从 Application.Current.Resources 获取主题资源并应用
                var appResources = Application.Current.Resources;
                
                // 窗口背景
                if (appResources["WindowBackgroundBrush"] is System.Windows.Media.Brush windowBg)
                {
                    this.Background = windowBg;
                }
                
                // 前景色（文本颜色）
                if (appResources["TextBrush"] is System.Windows.Media.Brush textBrush)
                {
                    this.Foreground = textBrush;
                }
                
                // 字体设置
                if (appResources["GlobalFontFamily"] is System.Windows.Media.FontFamily fontFamily)
                {
                    this.FontFamily = fontFamily;
                }
                if (appResources["GlobalFontSize"] is double fontSize && fontSize > 0)
                {
                    this.FontSize = fontSize;
                }
                
                System.Diagnostics.Debug.WriteLine($"[TopicFileManager] 主题资源已应用: Background={this.Background?.GetType().Name}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[TopicFileManager] 应用主题资源失败: {ex.Message}");
            }
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            System.Diagnostics.Debug.WriteLine("[TopicFileManager] Window_Loaded 触发");
            await LoadFiles();
        }

        /// <summary>
        /// 加载文件列表（如果服务器API失败，保持本地已有数据）
        /// </summary>
        private async System.Threading.Tasks.Task LoadFiles()
        {
            System.Diagnostics.Debug.WriteLine($"[TopicFileManager] LoadFiles 开始，DirRootId: {_topic.DirRootId}");
            
            if (string.IsNullOrEmpty(_topic.DirRootId))
            {
                System.Diagnostics.Debug.WriteLine("[TopicFileManager] DirRootId 为空，跳过加载");
                await Dispatcher.InvokeAsync(() => UpdateUI());
                return;
            }

            try
            {
                System.Diagnostics.Debug.WriteLine($"[TopicFileManager] 正在请求文件列表...");
                
                var result = await _metasoApiService.GetTopicFilesAsync(_topic.DirRootId);
                
                System.Diagnostics.Debug.WriteLine($"[TopicFileManager] API响应: IsSuccess={result.IsSuccess}, DataCount={result.Data?.Count ?? 0}");
                
                if (result.IsSuccess && result.Data != null)
                {
                    // 在UI线程上更新集合
                    await Dispatcher.InvokeAsync(() =>
                    {
                        System.Diagnostics.Debug.WriteLine($"[TopicFileManager] 开始更新文件集合，当前数量: {_files.Count}");
                        
                        _files.Clear();
                        
                        foreach (var file in result.Data)
                        {
                            System.Diagnostics.Debug.WriteLine($"[TopicFileManager] 添加文件: {file.FileName} - Progress: {file.Progress}%, Size: {file.Size}");
                            var topicFile = new MetasoTopicFile
                            {
                                Id = file.Id,
                                FileName = file.FileName,
                                ContentType = file.ContentType,
                                Size = file.Size,
                                Progress = file.Progress,
                                CreateTime = file.CreateTime
                            };
                            _files.Add(topicFile);
                        }
                        
                        System.Diagnostics.Debug.WriteLine($"[TopicFileManager] 文件集合更新完成，新数量: {_files.Count}");
                        
                        UpdateUI();
                    });
                    
                    // 开始轮询未完成的文件（Progress 为 0-99 的都需要轮询）
                    var pendingCount = _files.Count(f => f.Progress < 100);
                    if (pendingCount > 0)
                    {
                        System.Diagnostics.Debug.WriteLine($"[TopicFileManager] 有 {pendingCount} 个文件待处理，开始轮询");
                        StartPolling();
                    }
                }
                else
                {
                    // 服务器返回错误，但不清空本地已有数据，只显示提示
                    System.Diagnostics.Debug.WriteLine($"[TopicFileManager] 服务器返回错误: {result.ErrMsg}，保持本地数据不变");
                    
                    // 如果本地有数据，不显示错误提示（可能是临时服务器问题）
                    if (_files.Count == 0)
                    {
                        // 只有在本地也没有数据时才更新UI
                        await Dispatcher.InvokeAsync(() => UpdateUI());
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[TopicFileManager] 加载异常: {ex.Message}，保持本地数据不变");
                // 不显示错误消息，保持本地数据
            }
        }

        private void UpdateUI()
        {
            // 确保在UI线程上执行
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(UpdateUI);
                return;
            }
            
            var totalCount = _files.Count;
            var readyCount = _files.Count(f => f.Progress >= 100);
            var processingCount = _files.Count(f => f.Progress > 0 && f.Progress < 100);
            var pendingCount = _files.Count(f => f.Progress == 0);
            
            System.Diagnostics.Debug.WriteLine($"[TopicFileManager] UpdateUI: 总数={totalCount}, 就绪={readyCount}, 处理中={processingCount}, 待处理={pendingCount}");
            
            TxtFileCount.Text = totalCount.ToString();
            TxtReadyCount.Text = $"{readyCount} 个已就绪";
            TxtProcessingCount.Text = processingCount > 0 ? $"{processingCount} 个处理中" : $"{pendingCount} 个待处理";
            
            EmptyState.Visibility = totalCount == 0 ? Visibility.Visible : Visibility.Collapsed;
            FileScrollViewer.Visibility = totalCount > 0 ? Visibility.Visible : Visibility.Collapsed;
            
            // 强制刷新 ItemsControl
            FileListView.Items.Refresh();
            
            _topic.FileCount = readyCount;
        }
        
        #region 内嵌提示功能
        
        /// <summary>
        /// 显示成功提示
        /// </summary>
        private void ShowSuccessToast(string message, int autoHideSeconds = 5)
        {
            ShowToast(message, "#10B981", "✅", autoHideSeconds);
        }
        
        /// <summary>
        /// 显示错误提示
        /// </summary>
        private void ShowErrorToast(string message, int autoHideSeconds = 0)
        {
            ShowToast(message, "#EF4444", "❌", autoHideSeconds);
        }
        
        /// <summary>
        /// 显示警告提示
        /// </summary>
        private void ShowWarningToast(string message, int autoHideSeconds = 5)
        {
            ShowToast(message, "#F59E0B", "⚠️", autoHideSeconds);
        }
        
        /// <summary>
        /// 显示信息提示
        /// </summary>
        private void ShowInfoToast(string message, int autoHideSeconds = 5)
        {
            ShowToast(message, "#3B82F6", "ℹ️", autoHideSeconds);
        }
        
        /// <summary>
        /// 显示提示
        /// </summary>
        private async void ShowToast(string message, string backgroundColor, string icon, int autoHideSeconds)
        {
            await Dispatcher.InvokeAsync(() =>
            {
                ToastIcon.Text = icon;
                ToastMessage.Text = message;
                ToastPanel.Background = new System.Windows.Media.SolidColorBrush(
                    (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(backgroundColor));
                ToastPanel.Visibility = Visibility.Visible;
            });
            
            // 自动隐藏
            if (autoHideSeconds > 0)
            {
                await System.Threading.Tasks.Task.Delay(autoHideSeconds * 1000);
                await Dispatcher.InvokeAsync(() =>
                {
                    ToastPanel.Visibility = Visibility.Collapsed;
                });
            }
        }
        
        /// <summary>
        /// 关闭提示
        /// </summary>
        private void CloseToast_Click(object sender, RoutedEventArgs e)
        {
            ToastPanel.Visibility = Visibility.Collapsed;
        }
        
        #endregion

        /// <summary>
        /// 开始轮询文件进度
        /// </summary>
        private async void StartPolling()
        {
            if (_isPolling) return;
            _isPolling = true;

            System.Diagnostics.Debug.WriteLine("[TopicFileManager] 开始轮询文件处理进度...");

            while (_isPolling)
            {
                await System.Threading.Tasks.Task.Delay(3000); // 每3秒检查一次
                
                if (!_isPolling) break;

                // 获取所有未完成的文件（Progress < 100 都需要轮询）
                var pendingFiles = _files.Where(f => f.Progress < 100).ToList();
                
                System.Diagnostics.Debug.WriteLine($"[TopicFileManager] 轮询中，待处理文件数: {pendingFiles.Count}");
                
                if (pendingFiles.Count == 0)
                {
                    System.Diagnostics.Debug.WriteLine("[TopicFileManager] ✅ 所有文件处理完成");
                    _isPolling = false;
                    break;
                }

                bool hasChanges = false;
                foreach (var file in pendingFiles)
                {
                    try
                    {
                        var progressResult = await _metasoApiService.GetFileProgressAsync(file.Id);
                        if (progressResult.IsSuccess)
                        {
                            var newProgress = progressResult.Progress;
                            if (newProgress != file.Progress)
                            {
                                System.Diagnostics.Debug.WriteLine($"[TopicFileManager] 📄 {file.FileName}: {file.Progress}% → {newProgress}%");
                                
                                // 在UI线程上更新属性
                                await Dispatcher.InvokeAsync(() =>
                                {
                                    file.Progress = newProgress;
                                });
                                hasChanges = true;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"[TopicFileManager] ⚠️ 获取进度失败 {file.FileName}: {ex.Message}");
                    }
                }
                
                // 有变化时更新UI
                if (hasChanges)
                {
                    await Dispatcher.InvokeAsync(UpdateUI);
                }
            }
            
            System.Diagnostics.Debug.WriteLine("[TopicFileManager] 轮询结束");
        }

        private void SelectFile_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Title = "选择要上传的文件",
                Filter = "支持的文件|*.pdf;*.doc;*.docx;*.xls;*.xlsx;*.ppt;*.pptx;*.txt;*.md|" +
                        "PDF|*.pdf|Word|*.doc;*.docx|Excel|*.xls;*.xlsx|PPT|*.ppt;*.pptx|文本|*.txt;*.md|所有文件|*.*"
            };

            if (dialog.ShowDialog() == true)
            {
                _selectedFilePath = dialog.FileName;
                TxtSelectedFile.Text = System.IO.Path.GetFileName(_selectedFilePath);
                TxtSelectedFile.Foreground = (System.Windows.Media.Brush)FindResource("TextBrush");
                BtnUpload.IsEnabled = true;
            }
        }

        private async void UploadFile_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_selectedFilePath)) return;
            if (string.IsNullOrEmpty(_topic.DirRootId))
            {
                MessageBox.Show("专题未正确创建，请先在专题库中创建专题。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var filePath = _selectedFilePath;
            var fileName = System.IO.Path.GetFileName(filePath);
            
            try
            {
                BtnUpload.IsEnabled = false;
                UploadProgressPanel.Visibility = Visibility.Visible;
                UploadProgressBar.Value = 0;
                UploadProgressText.Text = "准备中...";
                UploadProgressBar.Foreground = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(59, 130, 246)); // 蓝色

                System.Diagnostics.Debug.WriteLine($"[TopicFileManager] ⬆️ 开始上传: {filePath}");

                var result = await _metasoApiService.UploadFileAsync(
                    _topic.DirRootId,
                    filePath,
                    (uploaded, total) =>
                    {
                        Dispatcher.Invoke(() =>
                        {
                            var progress = (int)(uploaded * 100 / total);
                            UploadProgressBar.Value = progress;
                            UploadProgressText.Text = $"上传中 {progress}%";
                        });
                    });

                if (result.IsSuccess)
                {
                    var uploadedFile = result.Data?.FirstOrDefault();
                    var uploadedFileId = uploadedFile?.Id ?? result.ExistingFileId ?? "未知";
                    System.Diagnostics.Debug.WriteLine($"[TopicFileManager] ✅ 上传成功！FileId: {uploadedFileId}");
                    
                    UploadProgressText.Text = "✅ 上传成功！";
                    UploadProgressBar.Value = 100;
                    UploadProgressBar.Foreground = new System.Windows.Media.SolidColorBrush(
                        System.Windows.Media.Color.FromRgb(16, 185, 129)); // 绿色
                    
                    // 直接从上传响应中添加文件到本地列表（不依赖刷新API）
                    if (uploadedFile != null)
                    {
                        await Dispatcher.InvokeAsync(() =>
                        {
                            // 检查是否已存在（避免重复）
                            var existing = _files.FirstOrDefault(f => f.Id == uploadedFile.Id);
                            if (existing == null)
                            {
                                var newFile = new MetasoTopicFile
                                {
                                    Id = uploadedFile.Id,
                                    FileName = uploadedFile.FileName,
                                    ContentType = uploadedFile.ContentType,
                                    Size = uploadedFile.Size,
                                    Progress = uploadedFile.Progress, // 通常是 0，表示待处理
                                    CreateTime = uploadedFile.CreateTime
                                };
                                _files.Add(newFile);
                                System.Diagnostics.Debug.WriteLine($"[TopicFileManager] 📄 已添加文件到本地列表: {newFile.FileName}");
                            }
                            UpdateUI();
                        });
                        
                        // 开始轮询这个新文件的进度
                        StartPolling();
                    }
                    
                    // 重置选择
                    _selectedFilePath = null;
                    TxtSelectedFile.Text = "未选择文件";
                    TxtSelectedFile.Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush");
                    
                    // 显示成功提示（内嵌，不阻塞）
                    ShowSuccessToast($"文件 \"{fileName}\" 上传成功！正在后台处理中...", 8);
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine($"[TopicFileManager] ❌ 上传失败: {result.GetErrorMessage()}");
                    
                    UploadProgressText.Text = "❌ 上传失败";
                    UploadProgressBar.Foreground = new System.Windows.Media.SolidColorBrush(
                        System.Windows.Media.Color.FromRgb(239, 68, 68)); // 红色
                    ShowErrorToast($"上传失败: {result.GetErrorMessage()}");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[TopicFileManager] ❌ 上传异常: {ex.Message}\n{ex.StackTrace}");
                
                UploadProgressText.Text = "❌ 上传失败";
                UploadProgressBar.Foreground = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(239, 68, 68));
                ShowErrorToast($"上传错误: {ex.Message}");
            }
            finally
            {
                await System.Threading.Tasks.Task.Delay(1500);
                UploadProgressPanel.Visibility = Visibility.Collapsed;
                BtnUpload.IsEnabled = !string.IsNullOrEmpty(_selectedFilePath);
            }
        }

        private void CopyFileId_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string fileId)
            {
                Clipboard.SetText(fileId);
                ShowSuccessToast($"文件ID已复制到剪贴板！", 3);
            }
        }

        private async void DeleteFile_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string fileId)
            {
                var file = _files.FirstOrDefault(f => f.Id == fileId);
                var fileName = file?.FileName ?? fileId;

                var result = MessageBox.Show(
                    $"确定要删除文件 \"{fileName}\" 吗？\n\n此操作将从服务器永久删除该文件，不可恢复。",
                    "确认删除",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (result == MessageBoxResult.Yes)
                {
                    try
                    {
                        var deleteResult = await _metasoApiService.DeleteFilesAsync(fileId);
                        if (deleteResult.IsSuccess)
                        {
                            _files.Remove(file);
                            UpdateUI();
                            ShowSuccessToast($"文件 \"{fileName}\" 已删除！", 3);
                        }
                        else
                        {
                            ShowErrorToast($"删除失败: {deleteResult.GetErrorMessage()}");
                        }
                    }
                    catch (Exception ex)
                    {
                        ShowErrorToast($"删除错误: {ex.Message}");
                    }
                }
            }
        }

        private async void RefreshFiles_Click(object sender, RoutedEventArgs e)
        {
            await LoadFiles();
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
