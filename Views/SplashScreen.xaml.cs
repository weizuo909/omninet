using System;
using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace AiCallPlatform.Views
{
    /// <summary>
    /// 启动欢迎界面
    /// </summary>
    public partial class WelcomeScreen : Window
    {
        private DispatcherTimer _timer;
        private DispatcherTimer _progressTimer;
        private double _progress = 0;

        public WelcomeScreen()
        {
            InitializeComponent();
            Loaded += WelcomeScreen_Loaded;
        }

        private void WelcomeScreen_Loaded(object sender, RoutedEventArgs e)
        {
            // 播放进入动画
            var storyboard = (Storyboard)FindResource("FadeInStoryboard");
            storyboard.Begin();

            // 进度条动画
            StartProgressAnimation();

            // 3秒后自动关闭
            _timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(3)
            };
            _timer.Tick += (s, args) =>
            {
                _timer.Stop();
                _progressTimer?.Stop();
                
                // 淡出动画
                var fadeOut = new DoubleAnimation
                {
                    From = 1,
                    To = 0,
                    Duration = TimeSpan.FromSeconds(0.5)
                };
                fadeOut.Completed += (ss, ee) =>
                {
                    DialogResult = true;
                    Close();
                };
                MainBorder.BeginAnimation(OpacityProperty, fadeOut);
            };
            _timer.Start();
        }

        private void StartProgressAnimation()
        {
            _progressTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(30)
            };
            
            _progressTimer.Tick += (s, e) =>
            {
                _progress += 1;
                
                if (_progress <= 100)
                {
                    // 更新进度条宽度
                    var animation = new DoubleAnimation
                    {
                        To = _progress * 3, // 300 * progress / 100
                        Duration = TimeSpan.FromMilliseconds(30)
                    };
                    ProgressBar.BeginAnimation(WidthProperty, animation);
                    
                    // 更新加载文字
                    if (_progress < 30)
                    {
                        LoadingText.Text = "正在初始化...";
                    }
                    else if (_progress < 60)
                    {
                        LoadingText.Text = "正在加载配置...";
                    }
                    else if (_progress < 90)
                    {
                        LoadingText.Text = "正在准备界面...";
                    }
                    else
                    {
                        LoadingText.Text = "启动完成！";
                    }
                }
                else
                {
                    _progressTimer.Stop();
                }
            };
            
            _progressTimer.Start();
        }

        protected override void OnClosed(EventArgs e)
        {
            _timer?.Stop();
            _progressTimer?.Stop();
            base.OnClosed(e);
        }
    }
}

