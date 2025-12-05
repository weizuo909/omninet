using System;
using System.Collections.Generic;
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
        private readonly AppData _appData;
        private readonly ObservableCollection<MetasoTopicFile> _files;
        private List<string> _selectedFilePaths = new List<string>();
        private bool _isPolling;
        private readonly object _filesLock = new object();
        
        /// <summary>
        /// 文件数量变化事件（用于通知父窗口更新）
        /// </summary>
        public event Action<int> FileCountChanged;

        public TopicFileManagerWindow(MetasoTopic topic, string apiKey, AppData appData)
        {
            InitializeComponent();
            
            _topic = topic;
            _apiKey = apiKey;
            _appData = appData;
            _metasoApiService = new MetasoApiService();
            _metasoApiService.SetApiKey(apiKey);
            _files = new ObservableCollection<MetasoTopicFile>();
            
            // 启用跨线程访问 ObservableCollection
            BindingOperations.EnableCollectionSynchronization(_files, _filesLock);
            
            FileListView.ItemsSource = _files;
            
            TxtTopicName.Text = $"📁 {topic.Name}";
            
            // 确保主题资源正确继承（从 Application.Current.Resources 获取）
            EnsureThemeResources();
            
            // 窗口关闭时停止轮询并保存数据
            Closing += (s, e) => 
            {
                _isPolling = false;
                SaveData();
            };
            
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
            
            // 首先从本地缓存加载文件列表
            LoadFilesFromCache();
            
            // 然后尝试从服务器刷新
            await LoadFilesFromServer();
        }
        
        /// <summary>
        /// 从本地缓存加载文件列表
        /// </summary>
        private void LoadFilesFromCache()
        {
            System.Diagnostics.Debug.WriteLine($"[TopicFileManager] 从缓存加载文件，缓存数量: {_topic.Files?.Count ?? 0}");
            
            _files.Clear();
            
            if (_topic.Files != null && _topic.Files.Count > 0)
            {
                foreach (var file in _topic.Files)
                {
                    _files.Add(file);
                    System.Diagnostics.Debug.WriteLine($"[TopicFileManager] 从缓存恢复: {file.FileName}");
                }
            }
            
            UpdateUI();
        }

        /// <summary>
        /// 从服务器加载文件列表（如果服务器API失败，保持本地已有数据）
        /// </summary>
        private async System.Threading.Tasks.Task LoadFilesFromServer()
        {
            System.Diagnostics.Debug.WriteLine($"[TopicFileManager] LoadFilesFromServer 开始，DirRootId: {_topic.DirRootId}");
            
            if (string.IsNullOrEmpty(_topic.DirRootId))
            {
                System.Diagnostics.Debug.WriteLine("[TopicFileManager] DirRootId 为空，跳过服务器加载");
                return;
            }

            try
            {
                System.Diagnostics.Debug.WriteLine($"[TopicFileManager] 正在请求服务器文件列表...");
                
                var result = await _metasoApiService.GetTopicFilesAsync(_topic.DirRootId);
                
                System.Diagnostics.Debug.WriteLine($"[TopicFileManager] API响应: IsSuccess={result.IsSuccess}, DataCount={result.Data?.Count ?? 0}");
                
                if (result.IsSuccess && result.Data != null)
                {
                    // 在UI线程上更新集合
                    await Dispatcher.InvokeAsync(() =>
                    {
                        System.Diagnostics.Debug.WriteLine($"[TopicFileManager] 服务器数据更新文件集合");
                        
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
                        
                        // 同步到本地缓存
                        SyncFilesToCache();
                        
                        UpdateUI();
                    });
                    
                    // 开始轮询未完成的文件
                    var pendingCount = _files.Count(f => f.Progress < 100);
                    if (pendingCount > 0)
                    {
                        System.Diagnostics.Debug.WriteLine($"[TopicFileManager] 有 {pendingCount} 个文件待处理，开始轮询");
                        StartPolling();
                    }
                }
                else
                {
                    // 服务器返回错误，保持本地缓存数据
                    System.Diagnostics.Debug.WriteLine($"[TopicFileManager] 服务器返回错误: {result.ErrMsg}，保持本地缓存数据");
                    
                    // 开始轮询未完成的文件（使用本地缓存的数据）
                    var pendingCount = _files.Count(f => f.Progress < 100);
                    if (pendingCount > 0)
                    {
                        System.Diagnostics.Debug.WriteLine($"[TopicFileManager] 有 {pendingCount} 个文件待处理，开始轮询");
                        StartPolling();
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[TopicFileManager] 服务器加载异常: {ex.Message}，保持本地缓存数据");
            }
        }
        
        /// <summary>
        /// 同步文件列表到本地缓存
        /// </summary>
        private void SyncFilesToCache()
        {
            _topic.Files.Clear();
            foreach (var file in _files)
            {
                _topic.Files.Add(file);
            }
            _topic.FileCount = _files.Count;
            SaveData();
            System.Diagnostics.Debug.WriteLine($"[TopicFileManager] 文件列表已同步到缓存，数量: {_files.Count}");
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
            
            // 更新统计数字
            TxtFileCount.Text = totalCount.ToString();
            TxtReadyCount.Text = readyCount.ToString();
            TxtProcessingCount.Text = (processingCount + pendingCount).ToString();
            
            EmptyState.Visibility = totalCount == 0 ? Visibility.Visible : Visibility.Collapsed;
            FileScrollViewer.Visibility = totalCount > 0 ? Visibility.Visible : Visibility.Collapsed;
            
            // 强制刷新 ItemsControl
            FileListView.Items.Refresh();
            
            // 更新专题文件数量
            var oldCount = _topic.FileCount;
            _topic.FileCount = totalCount; // 使用总数而非就绪数，更直观
            
            // 同步文件列表到本地缓存（每次 UI 更新时都同步）
            SyncFilesToCache();
            
            // 如果数量变化，触发事件
            if (oldCount != totalCount)
            {
                FileCountChanged?.Invoke(totalCount);
                System.Diagnostics.Debug.WriteLine($"[TopicFileManager] 文件数量已更新: {oldCount} → {totalCount}");
            }
        }
        
        /// <summary>
        /// 保存数据到 AppData
        /// </summary>
        private void SaveData()
        {
            try
            {
                if (_appData != null)
                {
                    _appData.MarkDirty();
                    System.Diagnostics.Debug.WriteLine("[TopicFileManager] 数据已标记为需要保存");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[TopicFileManager] 保存数据失败: {ex.Message}");
            }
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
                Title = "选择要上传的文件（支持多选）",
                Filter = "支持的文件|*.pdf;*.doc;*.docx;*.xls;*.xlsx;*.ppt;*.pptx;*.txt;*.md|" +
                        "PDF|*.pdf|Word|*.doc;*.docx|Excel|*.xls;*.xlsx|PPT|*.ppt;*.pptx|文本|*.txt;*.md|所有文件|*.*",
                Multiselect = true  // 启用多选
            };

            if (dialog.ShowDialog() == true)
            {
                _selectedFilePaths = dialog.FileNames.ToList();
                
                if (_selectedFilePaths.Count == 1)
                {
                    TxtSelectedFile.Text = System.IO.Path.GetFileName(_selectedFilePaths[0]);
                }
                else
                {
                    TxtSelectedFile.Text = $"已选择 {_selectedFilePaths.Count} 个文件";
                }
                
                TxtSelectedFile.Foreground = (System.Windows.Media.Brush)FindResource("TextBrush");
                BtnUpload.IsEnabled = _selectedFilePaths.Count > 0;
            }
        }

        private async void UploadFile_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedFilePaths == null || _selectedFilePaths.Count == 0) return;
            if (string.IsNullOrEmpty(_topic.DirRootId))
            {
                MessageBox.Show("专题未正确创建，请先在专题库中创建专题。", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // 过滤空文件
            var filesToUpload = new List<string>();
            var skippedFiles = new List<string>();
            foreach (var path in _selectedFilePaths)
            {
                try
                {
                    var fileInfo = new System.IO.FileInfo(path);
                    if (fileInfo.Length == 0)
                    {
                        skippedFiles.Add(System.IO.Path.GetFileName(path));
                        System.Diagnostics.Debug.WriteLine($"[TopicFileManager] ⚠️ 跳过空文件: {path}");
                    }
                    else
                    {
                        filesToUpload.Add(path);
                    }
                }
                catch
                {
                    skippedFiles.Add(System.IO.Path.GetFileName(path));
                }
            }
            
            if (skippedFiles.Count > 0)
            {
                ShowWarningToast($"已跳过 {skippedFiles.Count} 个空文件", 3);
            }
            
            if (filesToUpload.Count == 0)
            {
                ShowErrorToast("没有可上传的文件（所有文件都是空的）");
                return;
            }

            var totalFiles = filesToUpload.Count;
            var successCount = 0;
            var existsCount = 0;
            var failCount = 0;
            
            try
            {
                BtnUpload.IsEnabled = false;
                UploadProgressPanel.Visibility = Visibility.Visible;
                UploadProgressBar.Value = 0;
                UploadProgressBar.Foreground = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(59, 130, 246)); // 蓝色

                System.Diagnostics.Debug.WriteLine($"[TopicFileManager] ⬆️ 开始上传 {totalFiles} 个文件");

                for (int i = 0; i < filesToUpload.Count; i++)
                {
                    var filePath = filesToUpload[i];
                    var fileName = System.IO.Path.GetFileName(filePath);
                    
                    // 更新进度显示
                    var fileProgress = (int)((i * 100.0) / totalFiles);
                    UploadProgressBar.Value = fileProgress;
                    UploadProgressText.Text = $"上传中 ({i + 1}/{totalFiles}) {fileName}";
                    
                    try
                    {
                        var result = await _metasoApiService.UploadFileAsync(
                            _topic.DirRootId,
                            filePath,
                            (uploaded, total) =>
                            {
                                Dispatcher.Invoke(() =>
                                {
                                    var singleFileProgress = (int)(uploaded * 100 / total);
                                    var overallProgress = (int)((i * 100.0 + singleFileProgress) / totalFiles);
                                    UploadProgressBar.Value = overallProgress;
                                });
                            });

                        if (result.IsSuccess)
                        {
                            var uploadedFile = result.Data?.FirstOrDefault();
                            
                            // 处理"文件已存在"的情况
                            if (result.FileAlreadyExists)
                            {
                                existsCount++;
                                System.Diagnostics.Debug.WriteLine($"[TopicFileManager] ℹ️ 文件已存在: {fileName}, ID: {result.ExistingFileId}");
                                
                                // 文件已存在时，添加到本地列表（如果不存在）
                                var existingFileId = result.ExistingFileId;
                                if (!string.IsNullOrEmpty(existingFileId))
                                {
                                    await Dispatcher.InvokeAsync(() =>
                                    {
                                        var existing = _files.FirstOrDefault(f => f.Id == existingFileId);
                                        if (existing == null)
                                        {
                                            var fileInfo = new System.IO.FileInfo(filePath);
                                            var newFile = new MetasoTopicFile
                                            {
                                                Id = existingFileId,
                                                FileName = fileName,
                                                ContentType = GetMimeType(filePath),
                                                Size = fileInfo.Length,
                                                Progress = 100, // 已存在的文件通常已处理完成
                                                CreateTime = DateTime.Now
                                            };
                                            _files.Add(newFile);
                                        }
                                        UpdateUI();
                                    });
                                }
                            }
                            else
                            {
                                successCount++;
                                System.Diagnostics.Debug.WriteLine($"[TopicFileManager] ✅ 上传成功: {fileName}");
                            }
                            
                            // 添加新上传的文件到本地列表
                            if (uploadedFile != null && !result.FileAlreadyExists)
                            {
                                await Dispatcher.InvokeAsync(() =>
                                {
                                    var existing = _files.FirstOrDefault(f => f.Id == uploadedFile.Id);
                                    if (existing == null)
                                    {
                                        var newFile = new MetasoTopicFile
                                        {
                                            Id = uploadedFile.Id,
                                            FileName = uploadedFile.FileName ?? fileName,
                                            ContentType = uploadedFile.ContentType ?? GetMimeType(filePath),
                                            Size = uploadedFile.Size,
                                            Progress = uploadedFile.Progress,
                                            CreateTime = uploadedFile.CreateTime ?? DateTime.Now
                                        };
                                        _files.Add(newFile);
                                    }
                                    UpdateUI();
                                });
                            }
                        }
                        else
                        {
                            failCount++;
                            System.Diagnostics.Debug.WriteLine($"[TopicFileManager] ❌ 上传失败: {fileName} - {result.GetErrorMessage()}");
                        }
                    }
                    catch (Exception ex)
                    {
                        failCount++;
                        System.Diagnostics.Debug.WriteLine($"[TopicFileManager] ❌ 上传异常: {fileName} - {ex.Message}");
                    }
                }
                
                // 上传完成
                UploadProgressBar.Value = 100;
                
                var totalSuccess = successCount + existsCount;
                
                if (failCount == 0)
                {
                    UploadProgressText.Text = $"✅ 全部完成！";
                    UploadProgressBar.Foreground = new System.Windows.Media.SolidColorBrush(
                        System.Windows.Media.Color.FromRgb(16, 185, 129)); // 绿色
                    
                    if (existsCount > 0)
                    {
                        ShowSuccessToast($"完成！新增 {successCount} 个，{existsCount} 个已存在", 5);
                    }
                    else
                    {
                        ShowSuccessToast($"成功上传 {successCount} 个文件！正在后台处理中...", 5);
                    }
                }
                else
                {
                    UploadProgressText.Text = $"完成 ({totalSuccess}成功, {failCount}失败)";
                    UploadProgressBar.Foreground = new System.Windows.Media.SolidColorBrush(
                        System.Windows.Media.Color.FromRgb(245, 158, 11)); // 橙色
                    ShowWarningToast($"上传完成: {successCount} 新增, {existsCount} 已存在, {failCount} 失败", 5);
                }
                
                // 开始轮询新文件的进度
                StartPolling();
                
                // 重置选择
                _selectedFilePaths.Clear();
                TxtSelectedFile.Text = "点击选择文件（支持多选）";
                TxtSelectedFile.Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[TopicFileManager] ❌ 批量上传异常: {ex.Message}");
                
                UploadProgressText.Text = "❌ 上传失败";
                UploadProgressBar.Foreground = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(239, 68, 68));
                ShowErrorToast($"上传错误: {ex.Message}");
            }
            finally
            {
                await System.Threading.Tasks.Task.Delay(2000);
                UploadProgressPanel.Visibility = Visibility.Collapsed;
                BtnUpload.IsEnabled = _selectedFilePaths.Count > 0;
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
            await LoadFilesFromServer();
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
        
        /// <summary>
        /// 标题栏拖拽移动窗口
        /// </summary>
        private void TitleBar_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                // 双击切换最大化
                WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            }
            else
            {
                DragMove();
            }
        }
        
        /// <summary>
        /// 获取文件 MIME 类型
        /// </summary>
        private string GetMimeType(string filePath)
        {
            var ext = System.IO.Path.GetExtension(filePath).ToLower();
            switch (ext)
            {
                case ".pdf": return "application/pdf";
                case ".doc": return "application/msword";
                case ".docx": return "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
                case ".xls": return "application/vnd.ms-excel";
                case ".xlsx": return "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
                case ".ppt": return "application/vnd.ms-powerpoint";
                case ".pptx": return "application/vnd.openxmlformats-officedocument.presentationml.presentation";
                case ".txt": return "text/plain";
                case ".md": return "text/markdown";
                default: return "application/octet-stream";
            }
        }
    }
}
