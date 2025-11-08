using System.Windows;

namespace AiCallPlatform.Views
{
    /// <summary>
    /// TrayTipDialog.xaml 的交互逻辑
    /// </summary>
    public partial class TrayTipDialog : Window
    {
        public bool DontShowAgain { get; private set; }

        public TrayTipDialog(string hotKeyText)
        {
            InitializeComponent();
            TxtHotKey.Text = hotKeyText;
        }

        private void OK_Click(object sender, RoutedEventArgs e)
        {
            DontShowAgain = ChkDontShowAgain.IsChecked == true;
            DialogResult = true;
            Close();
        }
    }
}






