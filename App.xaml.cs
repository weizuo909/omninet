using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using AiCallPlatform.Helpers;
using AiCallPlatform.Views;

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

            // ⭐ 创建主窗口（但先不显示）
            var mainWindow = new MainWindow();
            this.MainWindow = mainWindow; // ✅ 关键：先设置为应用程序主窗口
            System.Diagnostics.Debug.WriteLine("✓ 主窗口已创建并设置为应用程序主窗口");
            
            // ⭐ 显示启动欢迎界面（可配置是否启用）
            bool showWelcomeScreen = true; // ✅ 启用欢迎界面，充满仪式感！
            
            if (showWelcomeScreen)
            {
                try
                {
                    var welcomeScreen = new WelcomeScreen();
                    System.Diagnostics.Debug.WriteLine("✓ 欢迎界面已创建，准备显示");
                    
                    // ⭐ 显示欢迎界面（模态对话框）
                    var result = welcomeScreen.ShowDialog();
                    
                    System.Diagnostics.Debug.WriteLine($"✓ 欢迎界面已关闭，结果: {result}");
                    
                    // ⭐ 如果用户点击了关闭按钮（DialogResult为false或null），退出应用
                    if (result != true)
                    {
                        System.Diagnostics.Debug.WriteLine("⚠️ 用户取消启动，退出应用");
                        this.Shutdown();
                        return;
                    }
                    
                    System.Diagnostics.Debug.WriteLine("✓ 准备显示主窗口");
                    
                    // ⭐⭐⭐ 关键修复：WelcomeScreen 关闭后，重新加载主窗口数据
                    // 因为用户可能在 WelcomeScreen 中激活了程序，保存了新的激活状态
                    System.Diagnostics.Debug.WriteLine("🔄 重新加载主窗口数据，以获取最新的激活状态...");
                    mainWindow.ReloadData();
                    System.Diagnostics.Debug.WriteLine("✅ 主窗口数据已重新加载");
                }
                catch (Exception ex)
                {
                    // 如果欢迎界面加载失败，记录错误但继续显示主窗口
                    System.Diagnostics.Debug.WriteLine($"✗ 欢迎界面加载失败: {ex.Message}\n{ex.StackTrace}");
                    MessageBox.Show($"欢迎界面加载失败，将直接启动主界面。\n\n错误：{ex.Message}", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            
            // ⭐ 显示主窗口（无论欢迎界面是否显示）
            System.Diagnostics.Debug.WriteLine("✓ 准备显示主窗口");
            mainWindow.Show();
            mainWindow.Activate(); // ✅ 激活窗口，确保它获得焦点
            System.Diagnostics.Debug.WriteLine("✓ 主窗口已显示并激活");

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
