using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AiCallPlatform.Models;
using AiCallPlatform.Services;

namespace AiCallPlatform.Views
{
    public partial class ModelManagementWindow : Window
    {
        private AppData _appData;
        private ObservableCollection<string> _categories;
        private ObservableCollection<ModelInfo> _allModels;
        private string _selectedCategory;

        public ModelManagementWindow(AppData appData)
        {
            InitializeComponent();
            _appData = appData;
            
            LoadData();
        }

        private void LoadData()
        {
            // 加载所有模型
            _allModels = new ObservableCollection<ModelInfo>(ModelConfigRepository.GetAllModels());
            
            // 提取所有分类
            _categories = new ObservableCollection<string>(
                _allModels.Select(m => m.Category).Distinct().OrderBy(c => c)
            );
            
            CategoryListBox.ItemsSource = _categories;
            
            System.Diagnostics.Debug.WriteLine($"✅ 加载了 {_categories.Count} 个分类，{_allModels.Count} 个模型");
        }

        private void CategoryListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CategoryListBox.SelectedItem == null)
            {
                BtnDeleteCategory.IsEnabled = false;
                BtnAddModel.IsEnabled = false;
                ModelsDataGrid.ItemsSource = null;
                TxtModelsTitle.Text = "🤖 模型列表";
                return;
            }

            _selectedCategory = CategoryListBox.SelectedItem.ToString();
            BtnDeleteCategory.IsEnabled = true;
            BtnAddModel.IsEnabled = true;

            // 筛选该分类下的模型
            var categoryModels = _allModels.Where(m => m.Category == _selectedCategory).ToList();
            ModelsDataGrid.ItemsSource = categoryModels;
            
            TxtModelsTitle.Text = $"🤖 {_selectedCategory} 模型列表 ({categoryModels.Count})";
            
            BtnDeleteModel.IsEnabled = categoryModels.Count > 0;
            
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

                if (_categories.Contains(newCategory))
                {
                    MessageBox.Show("该分类已存在！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                _categories.Add(newCategory);
                CategoryListBox.SelectedItem = newCategory;
                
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

            _categories.Remove(_selectedCategory);
            CategoryListBox.SelectedItem = null;
            
            System.Diagnostics.Debug.WriteLine($"✅ 删除分类: {_selectedCategory}");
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

                _allModels.Add(newModel);
                
                // 刷新列表
                CategoryListBox_SelectionChanged(CategoryListBox, null);
                
                System.Diagnostics.Debug.WriteLine($"✅ 添加模型: {newModel.Name} ({newModel.DisplayName})");
            }
        }

        private void DeleteModel_Click(object sender, RoutedEventArgs e)
        {
            if (ModelsDataGrid.SelectedItem == null) return;

            var selectedModel = ModelsDataGrid.SelectedItem as ModelInfo;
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
                
                // 刷新列表
                CategoryListBox_SelectionChanged(CategoryListBox, null);
                
                System.Diagnostics.Debug.WriteLine($"✅ 删除模型: {selectedModel.Name}");
            }
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // 保存模型配置
                ModelConfigRepository.SaveModels(_allModels.ToList());
                
                DialogResult = true;
                Close();
                
                System.Diagnostics.Debug.WriteLine("✅ 模型配置已保存");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"✗ 保存模型配置失败: {ex.Message}");
                MessageBox.Show($"保存失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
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

        public ModelInfo ModelInfo { get; private set; }

        public ModelEditDialog(ModelInfo model, string category)
        {
            _category = category;
            
            Width = 450;
            Height = 400;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Title = model == null ? "添加模型" : "编辑模型";
            Background = System.Windows.Media.Brushes.White;

            var grid = new Grid { Margin = new Thickness(20) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // 模型ID
            var lblName = new TextBlock { Text = "模型ID (例如: gpt-4o):", Margin = new Thickness(0, 0, 0, 8) };
            Grid.SetRow(lblName, 0);
            _txtName = new TextBox { Height = 36, Padding = new Thickness(10, 0, 10, 0), VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 16) };
            Grid.SetRow(_txtName, 1);

            // 显示名称
            var lblDisplayName = new TextBlock { Text = "显示名称:", Margin = new Thickness(0, 0, 0, 8) };
            Grid.SetRow(lblDisplayName, 2);
            _txtDisplayName = new TextBox { Height = 36, Padding = new Thickness(10, 0, 10, 0), VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 16) };
            Grid.SetRow(_txtDisplayName, 3);

            // 价格
            var pricePanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 16) };
            pricePanel.Children.Add(new TextBlock { Text = "输入价格:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
            _txtInputPrice = new TextBox { Width = 100, Height = 36, Padding = new Thickness(10, 0, 10, 0), VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 20, 0) };
            pricePanel.Children.Add(_txtInputPrice);
            pricePanel.Children.Add(new TextBlock { Text = "输出价格:", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
            _txtOutputPrice = new TextBox { Width = 100, Height = 36, Padding = new Thickness(10, 0, 10, 0), VerticalContentAlignment = VerticalAlignment.Center };
            pricePanel.Children.Add(_txtOutputPrice);
            Grid.SetRow(pricePanel, 4);

            // 按钮
            var buttonPanel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var btnOk = new Button { Content = "确定", Width = 80, Height = 36, Margin = new Thickness(0, 0, 10, 0) };
            btnOk.Click += (s, e) => { if (Validate()) { DialogResult = true; Close(); } };
            var btnCancel = new Button { Content = "取消", Width = 80, Height = 36 };
            btnCancel.Click += (s, e) => { DialogResult = false; Close(); };
            buttonPanel.Children.Add(btnOk);
            buttonPanel.Children.Add(btnCancel);
            Grid.SetRow(buttonPanel, 5);

            grid.Children.Add(lblName);
            grid.Children.Add(_txtName);
            grid.Children.Add(lblDisplayName);
            grid.Children.Add(_txtDisplayName);
            grid.Children.Add(pricePanel);
            grid.Children.Add(buttonPanel);

            Content = grid;

            // 如果是编辑模式，填充数据
            if (model != null)
            {
                _txtName.Text = model.Name;
                _txtDisplayName.Text = model.DisplayName;
                _txtInputPrice.Text = model.InputPrice.ToString("F2");
                _txtOutputPrice.Text = model.OutputPrice.ToString("F2");
                _txtName.IsReadOnly = true; // 不允许修改ID
            }
            else
            {
                _txtInputPrice.Text = "0.00";
                _txtOutputPrice.Text = "0.00";
            }
        }

        private bool Validate()
        {
            if (string.IsNullOrWhiteSpace(_txtName.Text))
            {
                MessageBox.Show("模型ID不能为空！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            if (string.IsNullOrWhiteSpace(_txtDisplayName.Text))
            {
                MessageBox.Show("显示名称不能为空！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            if (!decimal.TryParse(_txtInputPrice.Text, out decimal inputPrice) || inputPrice < 0)
            {
                MessageBox.Show("输入价格格式错误！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            if (!decimal.TryParse(_txtOutputPrice.Text, out decimal outputPrice) || outputPrice < 0)
            {
                MessageBox.Show("输出价格格式错误！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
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

