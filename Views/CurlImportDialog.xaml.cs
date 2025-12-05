using System;
using System.Windows;

namespace OMNINET.Views
{
    /// <summary>
    /// CurlImportDialog.xaml 的交互逻辑
    /// </summary>
    public partial class CurlImportDialog : Window
    {
        /// <summary>
        /// 获取用户输入的 curl 命令
        /// </summary>
        public string CurlCommand => TxtCurlCommand.Text;
        
        public CurlImportDialog()
        {
            InitializeComponent();
            
            // 尝试自动从剪贴板获取内容
            try
            {
                string clipboardText = Clipboard.GetText();
                if (!string.IsNullOrWhiteSpace(clipboardText) && 
                    clipboardText.TrimStart().StartsWith("curl", StringComparison.OrdinalIgnoreCase))
                {
                    TxtCurlCommand.Text = clipboardText;
                }
            }
            catch { }
            
            Loaded += (s, e) => TxtCurlCommand.Focus();
        }
        
        private void PasteFromClipboard_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string clipboardText = Clipboard.GetText();
                if (!string.IsNullOrWhiteSpace(clipboardText))
                {
                    TxtCurlCommand.Text = clipboardText;
                }
                else
                {
                    MessageBox.Show("剪贴板为空！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"读取剪贴板失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        
        private void Confirm_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtCurlCommand.Text))
            {
                MessageBox.Show("请输入 curl 命令！", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                TxtCurlCommand.Focus();
                return;
            }
            
            // 简单验证是否是 curl 命令
            if (!TxtCurlCommand.Text.TrimStart().StartsWith("curl", StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show("请输入有效的 curl 命令！（必须以 'curl' 开头）", "验证错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            
            DialogResult = true;
            Close();
        }
        
        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}


