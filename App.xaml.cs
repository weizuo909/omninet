using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using AiCallPlatform.Helpers;

namespace AiCallPlatform
{
    /// <summary>
    /// App.xaml 的交互逻辑
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // 检查是否首次运行
            if (ShortcutHelper.IsFirstRun())
            {
                // 首次运行，创建快捷方式
                try
                {
                    bool success = ShortcutHelper.CreateAllShortcuts();
                    
                    // 添加到开机启动
                    bool startupSuccess = ShortcutHelper.AddToStartup();
                    
                    if (success)
                    {
                        // 显示欢迎提示
                        MessageBox.Show(
                            "欢迎使用 OMNINET · 万智天网！\n\n" +
                            "✅ 已为您创建桌面快捷方式\n" +
                            "✅ 已添加到开始菜单\n" +
                            "✅ 已在程序目录创建快捷方式\n" +
                            "✅ 已添加到开机启动项\n\n" +
                            "提示：您可以通过 Alt+Space 快捷键快速唤起程序窗口。",
                            "欢迎使用 OMNINET",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information
                        );
                    }

                    // 标记为已运行
                    ShortcutHelper.MarkAsRun();
                }
                catch (Exception ex)
                {
                    // 忽略错误，不影响程序启动
                    System.Diagnostics.Debug.WriteLine($"创建快捷方式失败: {ex.Message}");
                }
            }
        }
    }
}
