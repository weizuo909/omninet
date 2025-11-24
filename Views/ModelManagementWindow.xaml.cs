using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AiCallPlatform.Models;
using AiCallPlatform.Services;

namespace AiCallPlatform.Views
{
    public partial class ModelManagementWindow : Window
    {
        private AppData _appData;
        private ObservableCollection<CategoryItem> _categories;
        private ObservableCollection<ModelInfo> _allModels;
        private ObservableCollection<ModelInfo> _currentCategoryModels;
        private string _selectedCategory;

        // 拖动相关字段
        private Point _dragStartPoint;
        private object _draggedItem;  // 可以是CategoryItem或ModelInfo
        private bool _isDragging = false;
        
        // ⭐ 拖动视觉反馈相关字段
        private ListBoxItem _lastHighlightedItem;  // 上一个高亮的项（用于分类高亮）
        private Brush _originalBackground;  // 保存原始背景色
        private ListBoxItem _draggedListBoxItem;  // 正在拖动的ListBoxItem
        private double _originalOpacity;  // 保存原始透明度
        
        // ⭐ 插入指示器相关字段（通过调整Margin创造"挤开"效果）
        private ListBoxItem _leftItem;   // 指示器左侧的模型
        private ListBoxItem _rightItem;  // 指示器右侧的模型
        private Thickness _leftItemOriginalMargin;   // 左侧模型原始边距
        private Thickness _rightItemOriginalMargin;  // 右侧模型原始边距

        public ModelManagementWindow(AppData appData)
        {
            InitializeComponent();
            _appData = appData;
            
            _currentCategoryModels = new ObservableCollection<ModelInfo>();
            ModelsListBox.ItemsSource = _currentCategoryModels;
            
            LoadData();
            RestoreSplitterPosition();
            UpdateStatistics();
            
            // ⭐ 添加 ESC 键支持
            this.KeyDown += ModelManagementWindow_KeyDown;
            
            // ⭐ 初始化插入指示器
            InitializeDropIndicator();
        }
        
        /// <summary>
        /// 键盘事件处理（支持 ESC 关闭）
        /// </summary>
        private void ModelManagementWindow_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                this.Close();
            }
        }

        /// <summary>
        /// 分类项（包含分类名和模型数量）
        /// </summary>
        public class CategoryItem
        {
            public string Category { get; set; }
            public int Count { get; set; }
            public int SortOrder { get; set; }
        }

        private void LoadData()
        {
            try
            {
                // 加载所有模型
                _allModels = new ObservableCollection<ModelInfo>(ModelConfigRepository.GetAllModels());
                
                // ⭐ 初始化SortOrder（如果未设置）
                InitializeModelSortOrder();
                
                // 提取所有分类并统计每个分类的模型数量
                var categoryGroups = _allModels
                    .GroupBy(m => m.Category)
                    .Select(g => new CategoryItem 
                    { 
                        Category = g.Key, 
                        Count = g.Count(),
                        SortOrder = 0
                    })
                    .ToList();
                
                // ⭐ 应用保存的分类排序
                if (_appData?.ModelCategorySortOrder != null && _appData.ModelCategorySortOrder.Count > 0)
                {
                    // 按保存的顺序排序
                    var sortedCategories = new List<CategoryItem>();
                    
                    // 先添加已保存顺序的分类
                    foreach (var categoryName in _appData.ModelCategorySortOrder)
                    {
                        var category = categoryGroups.FirstOrDefault(c => c.Category == categoryName);
                        if (category != null)
                        {
                            category.SortOrder = sortedCategories.Count;
                            sortedCategories.Add(category);
                        }
                    }
                    
                    // 再添加新增的分类（不在保存列表中的）
                    foreach (var category in categoryGroups)
                    {
                        if (!sortedCategories.Contains(category))
                        {
                            category.SortOrder = sortedCategories.Count;
                            sortedCategories.Add(category);
                        }
                    }
                    
                    categoryGroups = sortedCategories;
                    System.Diagnostics.Debug.WriteLine($"✅ 已应用保存的分类排序: {string.Join(", ", _appData.ModelCategorySortOrder)}");
                }
                else
                {
                    // 没有保存的排序，使用默认顺序（按字母排序）
                    categoryGroups = categoryGroups.OrderBy(c => c.Category).ToList();
                    for (int i = 0; i < categoryGroups.Count; i++)
                    {
                        categoryGroups[i].SortOrder = i;
                    }
                }
                
                _categories = new ObservableCollection<CategoryItem>(categoryGroups);
                CategoryListBox.ItemsSource = _categories;
                
                System.Diagnostics.Debug.WriteLine($"✅ 加载了 {_categories.Count} 个分类，{_allModels.Count} 个模型");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 加载数据失败: {ex.Message}");
                MessageBox.Show($"加载数据失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        
        /// <summary>
        /// ⭐ 初始化模型的SortOrder（按分类分组）
        /// </summary>
        private void InitializeModelSortOrder()
        {
            var categories = _allModels.GroupBy(m => m.Category);
            foreach (var categoryGroup in categories)
            {
                var models = categoryGroup.OrderBy(m => m.SortOrder).ToList();
                for (int i = 0; i < models.Count; i++)
                {
                    if (models[i].SortOrder == 0 && i > 0)
                    {
                        models[i].SortOrder = i;
                    }
                }
            }
        }

        private void UpdateStatistics()
        {
            var categoryCount = _categories?.Count.ToString() ?? "0";
            var modelCount = _allModels?.Count.ToString() ?? "0";
            
            // 更新左侧面板的统计
            TxtCategoryCount.Text = categoryCount;
            TxtModelCount.Text = modelCount;
            
            // 更新顶部标题栏的统计
            if (TxtCategoryCountTop != null)
                TxtCategoryCountTop.Text = categoryCount;
            if (TxtModelCountTop != null)
                TxtModelCountTop.Text = modelCount;
        }

        private void UpdateCategoryCount(string category)
        {
            var categoryItem = _categories.FirstOrDefault(c => c.Category == category);
            if (categoryItem != null)
            {
                categoryItem.Count = _allModels.Count(m => m.Category == category);
                CategoryListBox.Items.Refresh();
            }
        }

        #region 分类管理

        private void CategoryListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CategoryListBox.SelectedItem == null)
            {
                BtnDeleteCategory.IsEnabled = false;
                BtnAddModel.IsEnabled = false;
                _currentCategoryModels.Clear();
                TxtModelsTitle.Text = "🤖 模型列表";
                return;
            }

            var selectedCategoryItem = CategoryListBox.SelectedItem as CategoryItem;
            if (selectedCategoryItem == null) return;

            _selectedCategory = selectedCategoryItem.Category;
            BtnDeleteCategory.IsEnabled = true;
            BtnAddModel.IsEnabled = true;

            // ⭐ 筛选该分类下的模型并按SortOrder排序
            var categoryModels = _allModels
                .Where(m => m.Category == _selectedCategory)
                .OrderBy(m => m.SortOrder)
                .ToList();
            
            _currentCategoryModels.Clear();
            foreach (var model in categoryModels)
            {
                _currentCategoryModels.Add(model);
            }
            
            TxtModelsTitle.Text = $"🤖 {_selectedCategory} ({categoryModels.Count} 个模型)";
            
            System.Diagnostics.Debug.WriteLine($"✅ 选择分类: {_selectedCategory}，模型数: {categoryModels.Count}");
        }

        private void AddCategory_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new InputDialog("添加分类", "请输入新分类名称：", "")
            {
                Owner = this
            };

            if (dialog.ShowDialog() == true)
            {
                var newCategory = dialog.InputText?.Trim() ?? "";
                
                if (string.IsNullOrWhiteSpace(newCategory))
                {
                    MessageBox.Show("分类名称不能为空！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (_categories.Any(c => c.Category == newCategory))
                {
                    MessageBox.Show("该分类已存在！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var newCategoryItem = new CategoryItem 
                { 
                    Category = newCategory, 
                    Count = 0,
                    SortOrder = _categories.Count
                };
                _categories.Add(newCategoryItem);
                CategoryListBox.SelectedItem = newCategoryItem;
                UpdateStatistics();
                
                System.Diagnostics.Debug.WriteLine($"✅ 添加分类: {newCategory}");
            }
        }

        private void DeleteCategory_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedCategory == null) return;

            var modelsInCategory = _allModels.Where(m => m.Category == _selectedCategory).ToList();
            
            if (modelsInCategory.Count > 0)
            {
                var result = MessageBox.Show(
                    $"该分类下有 {modelsInCategory.Count} 个模型，删除分类将同时删除这些模型。\n\n确定要删除吗？",
                    "确认删除",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning
                );

                if (result != MessageBoxResult.Yes)
                    return;
                
                // 删除该分类下的所有模型
                foreach (var model in modelsInCategory.ToList())
                {
                    _allModels.Remove(model);
                }
            }

            var categoryToRemove = _categories.FirstOrDefault(c => c.Category == _selectedCategory);
            if (categoryToRemove != null)
            {
                _categories.Remove(categoryToRemove);
            }
            
            CategoryListBox.SelectedItem = null;
            UpdateStatistics();
            
            // ⭐ 触发模型库更新事件，实时同步统计数据
            OnModelLibraryUpdated();
            
            System.Diagnostics.Debug.WriteLine($"✅ 删除分类: {_selectedCategory}");
        }

        #endregion

        #region 模型管理

        private void ModelsListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            bool hasSelection = ModelsListBox.SelectedItem != null;
            BtnEditModel.IsEnabled = hasSelection;
            BtnDeleteModel.IsEnabled = hasSelection;
        }
        
        /// <summary>
        /// 双击模型进入编辑
        /// </summary>
        private void ModelsListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (ModelsListBox.SelectedItem != null)
            {
                EditModel_Click(sender, e);
            }
        }

        private void AddModel_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_selectedCategory)) return;

            var dialog = new ModelEditDialog(null, _selectedCategory)
            {
                Owner = this
            };

            if (dialog.ShowDialog() == true)
            {
                var newModel = dialog.ModelInfo;
                
                // 检查是否已存在同名模型
                if (_allModels.Any(m => m.Name == newModel.Name))
                {
                    MessageBox.Show("该模型ID已存在！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // ⭐ 设置新模型的SortOrder为当前分类中的最大值+1
                var maxSortOrder = _currentCategoryModels.Any() 
                    ? _currentCategoryModels.Max(m => m.SortOrder) 
                    : -1;
                newModel.SortOrder = maxSortOrder + 1;

                _allModels.Add(newModel);
                _currentCategoryModels.Add(newModel);
                
                UpdateCategoryCount(_selectedCategory);
                UpdateStatistics();
                
                // ⭐ 触发模型库更新事件，实时同步统计数据
                OnModelLibraryUpdated();
                
                System.Diagnostics.Debug.WriteLine($"✅ 添加模型: {newModel.Name} ({newModel.DisplayName}), SortOrder: {newModel.SortOrder}");
            }
        }

        private void EditModel_Click(object sender, RoutedEventArgs e)
        {
            if (ModelsListBox.SelectedItem == null) return;

            var selectedModel = ModelsListBox.SelectedItem as ModelInfo;
            if (selectedModel == null) return;

            var dialog = new ModelEditDialog(selectedModel, _selectedCategory)
            {
                Owner = this
            };

            if (dialog.ShowDialog() == true)
            {
                var editedModel = dialog.ModelInfo;
                
                // 更新模型信息
                selectedModel.DisplayName = editedModel.DisplayName;
                selectedModel.InputPrice = editedModel.InputPrice;
                selectedModel.OutputPrice = editedModel.OutputPrice;
                
                // 刷新显示
                ModelsListBox.Items.Refresh();
                
                // ⭐ 触发模型库更新事件，实时同步统计数据
                OnModelLibraryUpdated();
                
                System.Diagnostics.Debug.WriteLine($"✅ 编辑模型: {selectedModel.Name}");
            }
        }

        private void DeleteModel_Click(object sender, RoutedEventArgs e)
        {
            if (ModelsListBox.SelectedItem == null) return;

            var selectedModel = ModelsListBox.SelectedItem as ModelInfo;
            if (selectedModel == null) return;

            var result = MessageBox.Show(
                $"确定要删除模型 [{selectedModel.DisplayName}] 吗？",
                "确认删除",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question
            );

            if (result == MessageBoxResult.Yes)
            {
                _allModels.Remove(selectedModel);
                _currentCategoryModels.Remove(selectedModel);
                
                UpdateCategoryCount(_selectedCategory);
                UpdateStatistics();
                
                // ⭐ 触发模型库更新事件，实时同步统计数据
                OnModelLibraryUpdated();
                
                System.Diagnostics.Debug.WriteLine($"✅ 删除模型: {selectedModel.Name}");
            }
        }

        #endregion

        #region 拖动视觉反馈

        /// <summary>
        /// 初始化插入指示器（不再使用独立的Border，直接修改ListBoxItem边框）
        /// </summary>
        private void InitializeDropIndicator()
        {
            // 不再需要独立的指示器元素
        }

        /// <summary>
        /// 显示插入位置指示器（通过边框和间距创造"挤开"效果）
        /// </summary>
        private void ShowDropIndicator(ListBoxItem targetItem, bool insertBefore)
        {
            if (targetItem == null)
                return;

            // 清除之前的指示器效果
            ClearDropIndicator();

            try
            {
                // ⚠️ 修复：使用DataContext获取数据项，然后查找索引
                var targetData = targetItem.DataContext;
                int targetModelIndex = ModelsListBox.Items.IndexOf(targetData);
                if (targetModelIndex == -1)
                    return;

                // 找到相邻的 ListBoxItem
                if (insertBefore)
                {
                    _rightItem = targetItem;
                    if (targetModelIndex > 0)
                    {
                        _leftItem = ModelsListBox.ItemContainerGenerator.ContainerFromIndex(targetModelIndex - 1) as ListBoxItem;
                    }
                }
                else
                {
                    _leftItem = targetItem;
                    if (targetModelIndex < ModelsListBox.Items.Count - 1)
                    {
                        _rightItem = ModelsListBox.ItemContainerGenerator.ContainerFromIndex(targetModelIndex + 1) as ListBoxItem;
                    }
                }

                // 保存原始Margin并添加"挤开"效果（增加间距）
                if (_leftItem != null)
                {
                    _leftItemOriginalMargin = _leftItem.Margin;
                    _leftItem.Margin = new Thickness(_leftItem.Margin.Left, _leftItem.Margin.Top, 
                                                     _leftItem.Margin.Right + 16, _leftItem.Margin.Bottom);
                }
                if (_rightItem != null)
                {
                    _rightItemOriginalMargin = _rightItem.Margin;
                    _rightItem.Margin = new Thickness(_rightItem.Margin.Left + 16, _rightItem.Margin.Top, 
                                                      _rightItem.Margin.Right, _rightItem.Margin.Bottom);
                }

                System.Diagnostics.Debug.WriteLine($"✅ 显示插入指示器 (挤开效果), 目标索引={targetModelIndex}, 方向={(insertBefore ? "左" : "右")}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 显示指示器失败: {ex.Message}");
                // 发生异常时不影响拖动功能
            }
        }

        /// <summary>
        /// 清除插入位置指示器
        /// </summary>
        private void ClearDropIndicator()
        {
            // 恢复左右项的原始Margin（取消"挤开"效果）
            if (_leftItem != null)
            {
                _leftItem.Margin = _leftItemOriginalMargin;
                _leftItem = null;
            }
            if (_rightItem != null)
            {
                _rightItem.Margin = _rightItemOriginalMargin;
                _rightItem = null;
            }
        }
        
        /// <summary>
        /// 查找父级元素
        /// </summary>
        private T FindVisualParent<T>(DependencyObject child) where T : DependencyObject
        {
            var parent = VisualTreeHelper.GetParent(child);
            if (parent == null)
                return null;
            
            if (parent is T typedParent)
                return typedParent;
            
            return FindVisualParent<T>(parent);
        }

        /// <summary>
        /// 高亮显示目标项（用于拖动到分类时）
        /// </summary>
        private void HighlightItem(ListBoxItem item)
        {
            if (item == null)
                return;

            // 恢复上一个高亮项
            if (_lastHighlightedItem != null && _lastHighlightedItem != item)
            {
                _lastHighlightedItem.Background = _originalBackground;
            }

            // 保存原始背景并设置高亮
            if (_lastHighlightedItem != item)
            {
                _originalBackground = item.Background;
                _lastHighlightedItem = item;
            }

            // 设置高亮背景色（浅蓝色）
            item.Background = new SolidColorBrush(Color.FromArgb(80, 33, 150, 243));
            
            System.Diagnostics.Debug.WriteLine($"✅ 高亮显示目标项");
        }

        /// <summary>
        /// 清除所有高亮
        /// </summary>
        private void ClearHighlight()
        {
            if (_lastHighlightedItem != null)
            {
                _lastHighlightedItem.Background = _originalBackground;
                _lastHighlightedItem = null;
            }
        }

        #endregion

        #region 分类拖动排序

        private void CategoryListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _dragStartPoint = e.GetPosition(null);
            _isDragging = false;
        }

        private void CategoryListBox_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed && !_isDragging)
            {
                Point currentPosition = e.GetPosition(null);
                Vector diff = _dragStartPoint - currentPosition;

                if (Math.Abs(diff.X) > SystemParameters.MinimumHorizontalDragDistance ||
                    Math.Abs(diff.Y) > SystemParameters.MinimumVerticalDragDistance)
                {
                    var listBoxItem = FindAncestor<ListBoxItem>((DependencyObject)e.OriginalSource);
                    if (listBoxItem != null)
                    {
                        // ⚠️ 修复：使用DataContext而不是ItemFromContainer
                        _draggedItem = listBoxItem.DataContext as CategoryItem;
                        if (_draggedItem != null && _draggedItem is CategoryItem)
                        {
                            _isDragging = true;
                            
                            System.Diagnostics.Debug.WriteLine($"🎯 开始拖动分类: {(_draggedItem as CategoryItem)?.Category}");
                            
                            DragDrop.DoDragDrop(listBoxItem, _draggedItem, DragDropEffects.Move);
                            _isDragging = false;
                            
                            // ⚠️ 清空_draggedItem，为下次拖动做准备
                            _draggedItem = null;
                        }
                    }
                }
            }
        }

        private void CategoryListBox_DragOver(object sender, DragEventArgs e)
        {
            if (_draggedItem is CategoryItem)
            {
                e.Effects = DragDropEffects.Move;
                
                // ⭐ 显示插入位置指示器（分类拖动排序）
                var targetItem = GetTargetListBoxItem(e, CategoryListBox);
                if (targetItem != null)
                {
                    var mousePos = e.GetPosition(targetItem);
                    bool insertBefore = mousePos.Y < targetItem.ActualHeight / 2;
                    ShowDropIndicator(targetItem, insertBefore);
                }
            }
            else if (_draggedItem is ModelInfo draggedModel)
            {
                // 允许模型拖动到分类
                e.Effects = DragDropEffects.Move;
                
                // ⭐ 高亮显示目标分类
                var targetItem = GetTargetListBoxItem(e, CategoryListBox);
                if (targetItem != null)
                {
                    HighlightItem(targetItem);
                    
                    // ⚠️ 修复：使用DataContext而不是ItemFromContainer
                    var targetCategory = targetItem.DataContext as CategoryItem;
                    if (targetCategory != null && targetCategory.Category != draggedModel.Category)
                    {
                        System.Diagnostics.Debug.WriteLine($"💡 将移动到分类: {targetCategory.Category}");
                    }
                }
            }
            else
            {
                e.Effects = DragDropEffects.None;
                ClearDropIndicator();
                ClearHighlight();
            }
            e.Handled = true;
        }

        private void CategoryListBox_Drop(object sender, DragEventArgs e)
        {
            // ⭐ 清除视觉反馈
            ClearDropIndicator();
            ClearHighlight();
            
            if (_draggedItem is CategoryItem draggedCategory)
            {
                // 分类拖动排序
                var targetItem = GetTargetItem<CategoryItem>(e);
                if (targetItem != null && targetItem != draggedCategory)
                {
                    int draggedIndex = _categories.IndexOf(draggedCategory);
                    int targetIndex = _categories.IndexOf(targetItem);

                    _categories.RemoveAt(draggedIndex);
                    _categories.Insert(targetIndex, draggedCategory);

                    CategoryListBox.SelectedItem = draggedCategory;

                    System.Diagnostics.Debug.WriteLine($"✅ 分类拖动排序：{draggedCategory.Category} 从位置 {draggedIndex} 移至 {targetIndex}");
                }
            }
            else if (_draggedItem is ModelInfo draggedModel)
            {
                // 模型拖动到其他分类
                var targetCategory = GetTargetItem<CategoryItem>(e);
                if (targetCategory != null && targetCategory.Category != draggedModel.Category)
                {
                    var result = MessageBox.Show(
                        $"确定要将模型 [{draggedModel.DisplayName}] 从分类 [{draggedModel.Category}] 移动到 [{targetCategory.Category}] 吗？",
                        "确认移动",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question
                    );

                    if (result == MessageBoxResult.Yes)
                    {
                        string oldCategory = draggedModel.Category;
                        draggedModel.Category = targetCategory.Category;

                        // 从当前分类列表中移除
                        _currentCategoryModels.Remove(draggedModel);

                        // 更新两个分类的计数
                        UpdateCategoryCount(oldCategory);
                        UpdateCategoryCount(targetCategory.Category);

                        System.Diagnostics.Debug.WriteLine($"✅ 模型移动：{draggedModel.DisplayName} 从 {oldCategory} 移至 {targetCategory.Category}");
                    }
                }
            }

            _draggedItem = null;
        }

        #endregion

        #region 模型拖动排序

        private void ModelsListBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _dragStartPoint = e.GetPosition(null);
            _isDragging = false;
        }

        private void ModelsListBox_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed && !_isDragging)
            {
                Point currentPosition = e.GetPosition(null);
                Vector diff = _dragStartPoint - currentPosition;

                if (Math.Abs(diff.X) > SystemParameters.MinimumHorizontalDragDistance ||
                    Math.Abs(diff.Y) > SystemParameters.MinimumVerticalDragDistance)
                {
                    var listBoxItem = FindAncestor<ListBoxItem>((DependencyObject)e.OriginalSource);
                    if (listBoxItem != null)
                    {
                        // ⚠️ 修复：使用DataContext而不是ItemFromContainer，避免容器重新生成导致的问题
                        _draggedItem = listBoxItem.DataContext as ModelInfo;
                        if (_draggedItem != null && _draggedItem is ModelInfo)
                        {
                            // ⭐ 保存被拖动项的引用和原始透明度
                            _draggedListBoxItem = listBoxItem;
                            _originalOpacity = listBoxItem.Opacity;
                            
                            // ⭐ 设置被拖动项为半透明
                            listBoxItem.Opacity = 0.5;
                            
                            _isDragging = true;
                            
                            System.Diagnostics.Debug.WriteLine($"🎯 开始拖动模型: {(_draggedItem as ModelInfo)?.DisplayName}");
                            
                            DragDrop.DoDragDrop(listBoxItem, _draggedItem, DragDropEffects.Move);
                            _isDragging = false;
                            
                            System.Diagnostics.Debug.WriteLine($"🎯 拖动操作完成，_draggedItem={_draggedItem?.GetType().Name}");
                            
                            // ⭐ 恢复透明度
                            if (_draggedListBoxItem != null)
                            {
                                _draggedListBoxItem.Opacity = _originalOpacity;
                                _draggedListBoxItem = null;
                            }
                            
                            // ⚠️ 重要：清空_draggedItem，为下次拖动做准备
                            _draggedItem = null;
                        }
                    }
                }
            }
        }

        private void ModelsListBox_DragOver(object sender, DragEventArgs e)
        {
            if (_draggedItem is ModelInfo)
            {
                e.Effects = DragDropEffects.Move;
                
                // ⭐ 显示插入位置指示器（模型拖动排序）
                var targetItem = GetTargetListBoxItem(e, ModelsListBox);
                if (targetItem != null)
                {
                    var mousePos = e.GetPosition(targetItem);
                    // ⭐ 网格布局中使用X坐标判断左右位置
                    bool insertBefore = mousePos.X < targetItem.ActualWidth / 2;
                    ShowDropIndicator(targetItem, insertBefore);
                }
                else
                {
                    // ⭐ 优化：即使没有直接悬停在模型上，也尝试显示插入指示器
                    ShowDropIndicatorByPosition(e);
                }
            }
            else
            {
                e.Effects = DragDropEffects.None;
                ClearDropIndicator();
            }
            e.Handled = true;
        }
        
        /// <summary>
        /// ⭐ 根据鼠标位置显示插入指示器（用于空白区域）
        /// </summary>
        private void ShowDropIndicatorByPosition(DragEventArgs e)
        {
            if (_currentCategoryModels.Count == 0)
            {
                ClearDropIndicator();
                return;
            }
            
            var mousePos = e.GetPosition(ModelsListBox);
            
            // 找到最接近的模型项
            ListBoxItem closestItem = null;
            double minDistance = double.MaxValue;
            bool shouldInsertBefore = false;
            
            for (int i = 0; i < _currentCategoryModels.Count; i++)
            {
                var model = _currentCategoryModels[i];
                var container = ModelsListBox.ItemContainerGenerator.ContainerFromItem(model) as ListBoxItem;
                
                if (container != null)
                {
                    var itemPos = container.TransformToAncestor(ModelsListBox).Transform(new Point(0, 0));
                    var itemCenter = new Point(
                        itemPos.X + container.ActualWidth / 2,
                        itemPos.Y + container.ActualHeight / 2
                    );
                    
                    // 计算鼠标到项中心的距离
                    double distance = Math.Sqrt(
                        Math.Pow(mousePos.X - itemCenter.X, 2) +
                        Math.Pow(mousePos.Y - itemCenter.Y, 2)
                    );
                    
                    if (distance < minDistance)
                    {
                        minDistance = distance;
                        closestItem = container;
                        // 根据鼠标相对于项中心的位置决定插入方向
                        shouldInsertBefore = mousePos.X < itemCenter.X;
                    }
                }
            }
            
            // 显示指示器
            if (closestItem != null)
            {
                ShowDropIndicator(closestItem, shouldInsertBefore);
            }
            else
            {
                ClearDropIndicator();
            }
        }

        private void ModelsListBox_Drop(object sender, DragEventArgs e)
        {
            // ⭐ 清除视觉反馈
            ClearDropIndicator();
            ClearHighlight();
            
            if (_draggedItem is ModelInfo draggedModel)
            {
                int targetIndex = -1;
                
                // ⭐ 优化1：尝试获取目标模型
                var targetListBoxItem = GetTargetListBoxItem(e, ModelsListBox);
                var targetModel = targetListBoxItem?.DataContext as ModelInfo;
                
                if (targetModel != null && targetModel != draggedModel)
                {
                    // 有明确的目标模型，根据鼠标位置决定插入到前面还是后面
                    var mousePos = e.GetPosition(targetListBoxItem);
                    bool insertBefore = mousePos.X < targetListBoxItem.ActualWidth / 2;
                    
                    targetIndex = _currentCategoryModels.IndexOf(targetModel);
                    if (!insertBefore && targetIndex < _currentCategoryModels.Count - 1)
                    {
                        targetIndex++; // 插入到后面
                    }
                    
                    System.Diagnostics.Debug.WriteLine($"🎯 拖到目标模型 {targetModel.DisplayName}，插入位置: {(insertBefore ? "前" : "后")}, 索引={targetIndex}");
                }
                else
                {
                    // ⭐ 优化2：没有明确目标模型，根据鼠标位置智能计算插入位置
                    targetIndex = CalculateDropIndex(e);
                    System.Diagnostics.Debug.WriteLine($"🎯 拖到空白区域，智能计算插入索引={targetIndex}");
                }
                
                // 执行插入操作
                if (targetIndex >= 0 && targetIndex < _currentCategoryModels.Count)
                {
                    int draggedIndex = _currentCategoryModels.IndexOf(draggedModel);
                    
                    // 如果拖动位置和目标位置不同，才执行移动
                    if (draggedIndex != targetIndex)
                    {
                        _currentCategoryModels.RemoveAt(draggedIndex);
                        
                        // 如果目标位置在拖动位置之后，需要调整索引
                        if (targetIndex > draggedIndex)
                        {
                            targetIndex--;
                        }
                        
                        _currentCategoryModels.Insert(targetIndex, draggedModel);

                        // ⭐ 更新所有模型的SortOrder（同一分类内）
                        UpdateModelSortOrder();

                        ModelsListBox.SelectedItem = draggedModel;

                        System.Diagnostics.Debug.WriteLine($"✅ 模型拖动排序：{draggedModel.DisplayName} 从位置 {draggedIndex} 移至 {targetIndex}");
                        
                        // ⭐ 触发模型库更新事件，同步到设置窗口
                        OnModelLibraryUpdated();
                    }
                }
            }

            _draggedItem = null;
        }
        
        /// <summary>
        /// ⭐ 根据鼠标位置智能计算插入索引（用于拖到空白区域）
        /// </summary>
        private int CalculateDropIndex(DragEventArgs e)
        {
            if (_currentCategoryModels.Count == 0)
                return 0;
            
            // 获取鼠标在ListBox中的位置
            var mousePos = e.GetPosition(ModelsListBox);
            
            // 遍历所有模型项，找到最接近的插入位置
            int closestIndex = -1;
            double minDistance = double.MaxValue;
            
            for (int i = 0; i < _currentCategoryModels.Count; i++)
            {
                var model = _currentCategoryModels[i];
                var container = ModelsListBox.ItemContainerGenerator.ContainerFromItem(model) as ListBoxItem;
                
                if (container != null)
                {
                    var itemPos = container.TransformToAncestor(ModelsListBox).Transform(new Point(0, 0));
                    var itemCenter = new Point(
                        itemPos.X + container.ActualWidth / 2,
                        itemPos.Y + container.ActualHeight / 2
                    );
                    
                    // 计算鼠标到项中心的距离
                    double distance = Math.Sqrt(
                        Math.Pow(mousePos.X - itemCenter.X, 2) +
                        Math.Pow(mousePos.Y - itemCenter.Y, 2)
                    );
                    
                    if (distance < minDistance)
                    {
                        minDistance = distance;
                        closestIndex = i;
                        
                        // 如果鼠标在项的右侧，插入到后面
                        if (mousePos.X > itemCenter.X)
                        {
                            closestIndex = Math.Min(i + 1, _currentCategoryModels.Count - 1);
                        }
                    }
                }
            }
            
            // 如果没有找到合适的位置，插入到末尾
            return closestIndex >= 0 ? closestIndex : _currentCategoryModels.Count - 1;
        }
        
        /// <summary>
        /// ⭐ 更新当前分类下所有模型的SortOrder
        /// </summary>
        private void UpdateModelSortOrder()
        {
            for (int i = 0; i < _currentCategoryModels.Count; i++)
            {
                _currentCategoryModels[i].SortOrder = i;
            }
            System.Diagnostics.Debug.WriteLine($"✅ 已更新 {_selectedCategory} 分类下 {_currentCategoryModels.Count} 个模型的排序");
        }

        /// <summary>
        /// ⭐ 修复WrapPanel中鼠标滚轮失效的问题
        /// </summary>
        private void ModelsScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            var scrollViewer = sender as ScrollViewer;
            if (scrollViewer == null)
                return;

            // 计算滚动偏移量（每次滚动3行的高度，约90px * 3）
            double offset = e.Delta > 0 ? -270 : 270;
            
            // 应用滚动
            scrollViewer.ScrollToVerticalOffset(scrollViewer.VerticalOffset + offset);
            
            // 标记事件已处理
            e.Handled = true;
        }

        #endregion

        #region GridSplitter保存和恢复

        private void ModelManagementSplitter_DragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e)
        {
            try
            {
                // 保存分割栏位置
                if (_appData?.UiLayout != null)
                {
                    _appData.UiLayout.ModelManagementCategoryListWidth = CategoryListColumn.ActualWidth;
                    var dataService = new DataService();
                    dataService.SaveData(_appData);
                    System.Diagnostics.Debug.WriteLine($"✅ 已保存模型管理分割栏位置: {CategoryListColumn.ActualWidth:F0}px");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 保存分割栏位置失败: {ex.Message}");
            }
        }

        private void RestoreSplitterPosition()
        {
            try
            {
                if (_appData?.UiLayout != null && _appData.UiLayout.ModelManagementCategoryListWidth > 0)
                {
                    double savedWidth = _appData.UiLayout.ModelManagementCategoryListWidth;
                    
                    // 确保宽度在合理范围内
                    if (savedWidth >= CategoryListColumn.MinWidth && savedWidth <= CategoryListColumn.MaxWidth)
                    {
                        CategoryListColumn.Width = new GridLength(savedWidth);
                        System.Diagnostics.Debug.WriteLine($"✅ 已恢复模型管理分割栏位置: {savedWidth:F0}px");
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 恢复分割栏位置失败: {ex.Message}");
            }
        }

        #endregion

        #region 辅助方法

        /// <summary>
        /// 获取拖动目标的ListBoxItem
        /// </summary>
        private ListBoxItem GetTargetListBoxItem(DragEventArgs e, ListBox listBox)
        {
            var element = e.OriginalSource as UIElement;
            if (element == null) return null;

            return FindAncestor<ListBoxItem>(element);
        }

        private T GetTargetItem<T>(DragEventArgs e) where T : class
        {
            var element = e.OriginalSource as UIElement;
            if (element == null) return null;

            var listBoxItem = FindAncestor<ListBoxItem>(element);
            if (listBoxItem == null) return null;

            // ⚠️ 修复：使用DataContext而不是ItemFromContainer，避免容器重新生成导致的问题
            return listBoxItem.DataContext as T;
        }

        private static T FindAncestor<T>(DependencyObject current) where T : DependencyObject
        {
            do
            {
                if (current is T ancestor)
                {
                    return ancestor;
                }
                current = System.Windows.Media.VisualTreeHelper.GetParent(current);
            }
            while (current != null);
            return null;
        }

        #endregion

        #region 保存和关闭

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // 保存模型配置
                ModelConfigRepository.SaveModels(_allModels.ToList());
                
                // ⭐ 保存分类排序
                SaveCategorySortOrder();
                
                // 通知模型库已更新，触发其他窗口刷新
                OnModelLibraryUpdated();
                
                DialogResult = true;
                Close();
                
                System.Diagnostics.Debug.WriteLine("✅ 模型配置已保存");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 保存模型配置失败: {ex.Message}");
                MessageBox.Show($"保存失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        
        /// <summary>
        /// ⭐ 保存分类排序到 AppData
        /// </summary>
        private void SaveCategorySortOrder()
        {
            try
            {
                if (_appData != null && _categories != null)
                {
                    // 按当前显示顺序保存分类名称列表
                    _appData.ModelCategorySortOrder = _categories.Select(c => c.Category).ToList();
                    
                    // 保存到文件
                    var dataService = new DataService();
                    dataService.SaveData(_appData);
                    
                    System.Diagnostics.Debug.WriteLine($"✅ 已保存分类排序: {string.Join(", ", _appData.ModelCategorySortOrder)}");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 保存分类排序失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 模型库更新事件
        /// </summary>
        public static event Action ModelLibraryUpdated;

        /// <summary>
        /// 触发模型库更新事件（实例方法）
        /// </summary>
        private void OnModelLibraryUpdated()
        {
            ModelLibraryUpdated?.Invoke();
        }
        
        /// <summary>
        /// 触发模型库更新事件（静态方法，用于外部调用）
        /// </summary>
        public static void OnModelLibraryUpdatedStatic()
        {
            ModelLibraryUpdated?.Invoke();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                BtnCancel_Click(sender, e);
            }
        }
        
        /// <summary>
        /// 标题栏拖动窗口
        /// </summary>
        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
            {
                this.DragMove();
            }
        }
        
        /// <summary>
        /// 关闭按钮
        /// </summary>
        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        #endregion
    }

    /// <summary>
    /// 模型编辑对话框
    /// </summary>
    public class ModelEditDialog : Window
    {
        private TextBox _txtName;
        private TextBox _txtDisplayName;
        private TextBox _txtInputPrice;
        private TextBox _txtOutputPrice;
        private string _category;
        private bool _isEditMode;

        public ModelInfo ModelInfo { get; private set; }

        public ModelEditDialog(ModelInfo model, string category)
        {
            _category = category;
            _isEditMode = model != null;
            
            Width = 500;
            Height = 420;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Title = model == null ? "添加模型" : "编辑模型";
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(250, 250, 250));
            ResizeMode = ResizeMode.NoResize;

            var mainGrid = new Grid { Margin = new Thickness(24) };
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // 标题
            var titleBlock = new TextBlock 
            { 
                Text = model == null ? "➕ 添加新模型" : "✏️ 编辑模型",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 20)
            };
            Grid.SetRow(titleBlock, 0);

            // 表单区域
            var formGrid = new Grid { Margin = new Thickness(0, 0, 0, 20) };
            formGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            formGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            formGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            formGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            formGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            formGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            formGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            formGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(formGrid, 1);

            // 模型ID
            var lblName = new TextBlock 
            { 
                Text = "模型ID (例如: gpt-4o):", 
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 6) 
            };
            Grid.SetRow(lblName, 0);
            
            _txtName = new TextBox 
            { 
                Height = 38, 
                Padding = new Thickness(12, 0, 12, 0), 
                VerticalContentAlignment = VerticalAlignment.Center, 
                Margin = new Thickness(0, 0, 0, 16),
                FontSize = 13
            };
            Grid.SetRow(_txtName, 1);

            // 显示名称
            var lblDisplayName = new TextBlock 
            { 
                Text = "显示名称:", 
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 6) 
            };
            Grid.SetRow(lblDisplayName, 2);
            
            _txtDisplayName = new TextBox 
            { 
                Height = 38, 
                Padding = new Thickness(12, 0, 12, 0), 
                VerticalContentAlignment = VerticalAlignment.Center, 
                Margin = new Thickness(0, 0, 0, 16),
                FontSize = 13
            };
            Grid.SetRow(_txtDisplayName, 3);

            // 价格标签
            var lblPrices = new TextBlock 
            { 
                Text = "价格 (¥/M tokens):", 
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 6) 
            };
            Grid.SetRow(lblPrices, 4);

            // 价格输入
            var pricePanel = new StackPanel 
            { 
                Orientation = Orientation.Horizontal, 
                Margin = new Thickness(0, 0, 0, 16) 
            };
            Grid.SetRow(pricePanel, 5);
            
            pricePanel.Children.Add(new TextBlock 
            { 
                Text = "输入:", 
                VerticalAlignment = VerticalAlignment.Center, 
                Margin = new Thickness(0, 0, 10, 0),
                FontSize = 13
            });
            _txtInputPrice = new TextBox 
            { 
                Width = 120, 
                Height = 38, 
                Padding = new Thickness(12, 0, 12, 0), 
                VerticalContentAlignment = VerticalAlignment.Center, 
                Margin = new Thickness(0, 0, 30, 0),
                FontSize = 13
            };
            pricePanel.Children.Add(_txtInputPrice);
            
            pricePanel.Children.Add(new TextBlock 
            { 
                Text = "输出:", 
                VerticalAlignment = VerticalAlignment.Center, 
                Margin = new Thickness(0, 0, 10, 0),
                FontSize = 13
            });
            _txtOutputPrice = new TextBox 
            { 
                Width = 120, 
                Height = 38, 
                Padding = new Thickness(12, 0, 12, 0), 
                VerticalContentAlignment = VerticalAlignment.Center,
                FontSize = 13
            };
            pricePanel.Children.Add(_txtOutputPrice);

            // 分类提示
            var lblCategory = new TextBlock 
            { 
                Text = $"📁 分类: {_category}", 
                FontSize = 12,
                Foreground = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(100, 100, 100)),
                Margin = new Thickness(0, 8, 0, 0) 
            };
            Grid.SetRow(lblCategory, 6);

            formGrid.Children.Add(lblName);
            formGrid.Children.Add(_txtName);
            formGrid.Children.Add(lblDisplayName);
            formGrid.Children.Add(_txtDisplayName);
            formGrid.Children.Add(lblPrices);
            formGrid.Children.Add(pricePanel);
            formGrid.Children.Add(lblCategory);

            // 按钮
            var buttonPanel = new StackPanel 
            { 
                Orientation = Orientation.Horizontal, 
                HorizontalAlignment = HorizontalAlignment.Right 
            };
            Grid.SetRow(buttonPanel, 2);
            
            var btnOk = new Button 
            { 
                Content = "✅ 确定", 
                Width = 110, 
                Height = 40,
                Margin = new Thickness(0, 0, 10, 0),
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(76, 175, 80)),
                Foreground = System.Windows.Media.Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            btnOk.Click += (s, e) => { if (Validate()) { DialogResult = true; Close(); } };
            
            var btnCancel = new Button 
            { 
                Content = "❌ 取消", 
                Width = 90, 
                Height = 40,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(220, 220, 220)),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            btnCancel.Click += (s, e) => { DialogResult = false; Close(); };
            
            buttonPanel.Children.Add(btnOk);
            buttonPanel.Children.Add(btnCancel);

            mainGrid.Children.Add(titleBlock);
            mainGrid.Children.Add(formGrid);
            mainGrid.Children.Add(buttonPanel);

            Content = mainGrid;

            // 如果是编辑模式，填充数据
            if (model != null)
            {
                _txtName.Text = model.Name;
                _txtDisplayName.Text = model.DisplayName;
                _txtInputPrice.Text = model.InputPrice.ToString("F2");
                _txtOutputPrice.Text = model.OutputPrice.ToString("F2");
                _txtName.IsReadOnly = true; // 不允许修改ID
                _txtName.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(240, 240, 240));
            }
            else
            {
                _txtInputPrice.Text = "0.00";
                _txtOutputPrice.Text = "0.00";
            }

            _txtName.Focus();
        }

        private bool Validate()
        {
            if (string.IsNullOrWhiteSpace(_txtName.Text))
            {
                MessageBox.Show("模型ID不能为空！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                _txtName.Focus();
                return false;
            }

            if (string.IsNullOrWhiteSpace(_txtDisplayName.Text))
            {
                MessageBox.Show("显示名称不能为空！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                _txtDisplayName.Focus();
                return false;
            }

            if (!decimal.TryParse(_txtInputPrice.Text, out decimal inputPrice) || inputPrice < 0)
            {
                MessageBox.Show("输入价格格式错误！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                _txtInputPrice.Focus();
                return false;
            }

            if (!decimal.TryParse(_txtOutputPrice.Text, out decimal outputPrice) || outputPrice < 0)
            {
                MessageBox.Show("输出价格格式错误！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                _txtOutputPrice.Focus();
                return false;
            }

            ModelInfo = new ModelInfo
            {
                Name = _txtName.Text.Trim(),
                DisplayName = _txtDisplayName.Text.Trim(),
                Category = _category,
                InputPrice = inputPrice,
                OutputPrice = outputPrice
            };

            return true;
        }
    }
}
