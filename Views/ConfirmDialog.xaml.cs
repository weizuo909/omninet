using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace OMNINET.Views
{
    /// <summary>
    /// 现代化确认对话框 - 支持明暗主题
    /// </summary>
    public partial class ConfirmDialog : Window
    {
        public enum DialogType
        {
            Question,
            Warning,
            Info,
            Success,
            Error
        }

        private bool _isDarkMode;

        public ConfirmDialog(string title, string message, bool isDarkMode, DialogType type = DialogType.Question, 
            string confirmText = "确定", string cancelText = "取消")
        {
            InitializeComponent();
            
            _isDarkMode = isDarkMode;
            
            // 应用主题
            ApplyTheme();
            
            // 设置内容
            TitleText.Text = title;
            MessageText.Text = message;
            ConfirmBtn.Content = confirmText;
            CancelBtn.Content = cancelText;
            
            // 设置图标
            SetIcon(type);
        }

        #region 主题相关
        
        private void ApplyTheme()
        {
            if (_isDarkMode)
            {
                ApplyDarkTheme();
            }
            else
            {
                ApplyLightTheme();
            }
        }
        
        private void ApplyLightTheme()
        {
            Resources["BgBrush"] = new SolidColorBrush(Color.FromRgb(255, 255, 255));
            Resources["CardBgBrush"] = new SolidColorBrush(Color.FromRgb(248, 249, 252));
            Resources["CardHoverBrush"] = new SolidColorBrush(Color.FromRgb(240, 243, 248));
            Resources["BorderBrush"] = new SolidColorBrush(Color.FromRgb(218, 220, 224));
            Resources["TextBrush"] = new SolidColorBrush(Color.FromRgb(32, 33, 36));
            Resources["TextSecondaryBrush"] = new SolidColorBrush(Color.FromRgb(95, 99, 104));
            Resources["AccentBrush"] = new SolidColorBrush(Color.FromRgb(26, 115, 232));
            Resources["IconBgBrush"] = new SolidColorBrush(Color.FromArgb(15, 26, 115, 232));
        }
        
        private void ApplyDarkTheme()
        {
            Resources["BgBrush"] = new SolidColorBrush(Color.FromRgb(32, 33, 36));
            Resources["CardBgBrush"] = new SolidColorBrush(Color.FromRgb(41, 42, 45));
            Resources["CardHoverBrush"] = new SolidColorBrush(Color.FromRgb(53, 54, 58));
            Resources["BorderBrush"] = new SolidColorBrush(Color.FromRgb(60, 64, 67));
            Resources["TextBrush"] = new SolidColorBrush(Color.FromRgb(232, 234, 237));
            Resources["TextSecondaryBrush"] = new SolidColorBrush(Color.FromRgb(154, 160, 166));
            Resources["AccentBrush"] = new SolidColorBrush(Color.FromRgb(138, 180, 248));
            Resources["IconBgBrush"] = new SolidColorBrush(Color.FromArgb(25, 138, 180, 248));
        }
        
        #endregion

        private void SetIcon(DialogType type)
        {
            switch (type)
            {
                case DialogType.Question:
                    IconText.Text = "❓";
                    break;
                case DialogType.Warning:
                    IconText.Text = "⚠️";
                    break;
                case DialogType.Info:
                    IconText.Text = "ℹ️";
                    break;
                case DialogType.Success:
                    IconText.Text = "✅";
                    break;
                case DialogType.Error:
                    IconText.Text = "❌";
                    break;
            }
        }

        #region 事件处理
        
        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            DragMove();
        }
        
        private void CloseBtn_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
        
        private void CancelBtn_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
        
        private void ConfirmBtn_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
            Close();
        }
        
        #endregion

        /// <summary>
        /// 静态方法：显示确认对话框
        /// </summary>
        public static bool? Show(Window owner, string title, string message, bool isDarkMode, 
            DialogType type = DialogType.Question, string confirmText = "确定", string cancelText = "取消")
        {
            var dialog = new ConfirmDialog(title, message, isDarkMode, type, confirmText, cancelText);
            dialog.Owner = owner;
            return dialog.ShowDialog();
        }
    }
}

