using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace AiCallPlatform.Views
{
    /// <summary>
    /// 自定义快捷键输入控件
    /// </summary>
    public partial class HotKeyInput : UserControl
    {
        public event EventHandler<HotKeyChangedEventArgs> HotKeyChanged;

        private string _modifiers = "";
        private string _key = "";
        private bool _isCapturing = false;
        private Window _parentWindow;
        private Brush _defaultBorderBrush;
        private Brush _defaultBackgroundBrush;

        public HotKeyInput()
        {
            InitializeComponent();
            this.Focusable = true;
            Loaded += HotKeyInput_Loaded;
            Unloaded += HotKeyInput_Unloaded;
        }

        private void HotKeyInput_Loaded(object sender, RoutedEventArgs e)
        {
            // 记录默认样式
            _defaultBorderBrush = MainBorder.BorderBrush;
            _defaultBackgroundBrush = MainBorder.Background;
        }

        private void HotKeyInput_Unloaded(object sender, RoutedEventArgs e)
        {
            StopCapture();
        }

        /// <summary>
        /// 设置快捷键
        /// </summary>
        public void SetHotKey(string modifiers, string key)
        {
            _modifiers = modifiers ?? "";
            _key = key ?? "";
            UpdateDisplay();
        }

        /// <summary>
        /// 获取快捷键
        /// </summary>
        public (string modifiers, string key) GetHotKey()
        {
            return (_modifiers, _key);
        }

        /// <summary>
        /// 点击 Border 开始捕获
        /// </summary>
        private void Border_MouseDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            StartCapture();
        }

        /// <summary>
        /// 开始捕获快捷键
        /// </summary>
        private void StartCapture()
        {
            if (_isCapturing) return;
            
            _isCapturing = true;
            TxtHotKey.Text = "请按下快捷键...";
            TxtHotKey.Foreground = new SolidColorBrush(Color.FromRgb(33, 150, 243)); // 蓝色

            // 高亮边框
            MainBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(33, 150, 243));
            MainBorder.Background = new SolidColorBrush(Color.FromRgb(227, 242, 253));
            MainBorder.BorderThickness = new Thickness(2.2);

            // 获取父窗口并监听键盘事件（保证能捕获到所有按键）
            _parentWindow = Window.GetWindow(this);
            if (_parentWindow != null)
            {
                _parentWindow.PreviewKeyDown += HotKeyInput_PreviewKeyDown;
                _parentWindow.PreviewMouseDown += ParentWindow_PreviewMouseDown;
                _parentWindow.Deactivated += ParentWindow_Deactivated;
            }

            // 仍然监听自身的键盘事件，作为双保险
            this.PreviewKeyDown += HotKeyInput_PreviewKeyDown;
            this.KeyDown += HotKeyInput_PreviewKeyDown;

            // 聚焦当前控件，提示用户正在输入
            if (_parentWindow != null)
            {
                FocusManager.SetFocusedElement(_parentWindow, this);
            }
            Keyboard.Focus(this);
        }

        /// <summary>
        /// 停止捕获快捷键
        /// </summary>
        private void StopCapture()
        {
            _isCapturing = false;

            if (_parentWindow != null)
            {
                _parentWindow.PreviewKeyDown -= HotKeyInput_PreviewKeyDown;
                _parentWindow.PreviewMouseDown -= ParentWindow_PreviewMouseDown;
                _parentWindow.Deactivated -= ParentWindow_Deactivated;
                _parentWindow = null;
            }

            this.PreviewKeyDown -= HotKeyInput_PreviewKeyDown;
            this.KeyDown -= HotKeyInput_PreviewKeyDown;

            // 恢复默认样式
            if (_defaultBorderBrush != null)
            {
                MainBorder.BorderBrush = _defaultBorderBrush;
            }
            if (_defaultBackgroundBrush != null)
            {
                MainBorder.Background = _defaultBackgroundBrush;
            }
            MainBorder.BorderThickness = new Thickness(1.5);
            UpdateDisplay();
        }

        /// <summary>
        /// 按键处理
        /// </summary>
        private void HotKeyInput_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (!_isCapturing) return;

            e.Handled = true;

            // 获取按下的键
            Key key = (e.Key == Key.System) ? e.SystemKey : e.Key;

            // ESC 键取消捕获
            if (key == Key.Escape)
            {
                StopCapture();
                return;
            }

            // 忽略单独的修饰键
            if (key == Key.LeftCtrl || key == Key.RightCtrl ||
                key == Key.LeftAlt || key == Key.RightAlt ||
                key == Key.LeftShift || key == Key.RightShift ||
                key == Key.LWin || key == Key.RWin)
            {
                return;
            }

            // 构建修饰键字符串
            var modifiers = "";
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
                modifiers += "Ctrl+";
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))
                modifiers += "Alt+";
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
                modifiers += "Shift+";
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Windows))
                modifiers += "Win+";

            // 移除最后的 +
            if (modifiers.EndsWith("+"))
                modifiers = modifiers.Substring(0, modifiers.Length - 1);

            // 必须有修饰键
            if (string.IsNullOrEmpty(modifiers))
            {
                TxtHotKey.Text = "请使用修饰键组合（如 Ctrl+Alt+Q）";
                TxtHotKey.Foreground = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(244, 67, 54)); // 红色
                return;
            }

            // 获取主键
            string keyString = key.ToString();

            // 保存快捷键
            _modifiers = modifiers;
            _key = keyString;

            // 停止捕获
            StopCapture();

            // 触发事件
            HotKeyChanged?.Invoke(this, new HotKeyChangedEventArgs(_modifiers, _key));
        }

        private void ParentWindow_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!_isCapturing)
                return;

            // 如果点击到控件外部，结束捕获
            if (!IsMouseOver)
            {
                StopCapture();
            }
        }

        private void ParentWindow_Deactivated(object sender, EventArgs e)
        {
            if (_isCapturing)
            {
                StopCapture();
            }
        }

        /// <summary>
        /// 更新显示
        /// </summary>
        private void UpdateDisplay()
        {
            if (string.IsNullOrEmpty(_modifiers) || string.IsNullOrEmpty(_key))
            {
                TxtHotKey.Text = "点击后按下您想要的快捷键...";
                TxtHotKey.Foreground = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(102, 102, 102)); // 灰色
                BtnClear.Visibility = Visibility.Collapsed;
            }
            else
            {
                TxtHotKey.Text = $"{_modifiers}+{_key}";
                TxtHotKey.Foreground = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(76, 175, 80)); // 绿色
                BtnClear.Visibility = Visibility.Visible;
            }
        }

        /// <summary>
        /// 清除快捷键
        /// </summary>
        private void BtnClear_Click(object sender, RoutedEventArgs e)
        {
            _modifiers = "";
            _key = "";
            UpdateDisplay();
            HotKeyChanged?.Invoke(this, new HotKeyChangedEventArgs("", ""));
        }
    }

    /// <summary>
    /// 快捷键变化事件参数
    /// </summary>
    public class HotKeyChangedEventArgs : EventArgs
    {
        public string Modifiers { get; }
        public string Key { get; }

        public HotKeyChangedEventArgs(string modifiers, string key)
        {
            Modifiers = modifiers;
            Key = key;
        }
    }
}





