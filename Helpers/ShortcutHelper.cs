using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace AiCallPlatform.Helpers
{
    /// <summary>
    /// 快捷方式创建帮助类
    /// </summary>
    public static class ShortcutHelper
    {
        /// <summary>
        /// 首次运行标记文件
        /// </summary>
        private static string FirstRunFlagFile => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "AiCallPlatform",
            ".firstrun"
        );

        /// <summary>
        /// 检查是否首次运行
        /// </summary>
        public static bool IsFirstRun()
        {
            return !File.Exists(FirstRunFlagFile);
        }

        /// <summary>
        /// 标记已运行
        /// </summary>
        public static void MarkAsRun()
        {
            try
            {
                var dir = Path.GetDirectoryName(FirstRunFlagFile);
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                File.WriteAllText(FirstRunFlagFile, DateTime.Now.ToString());
            }
            catch { }
        }

        /// <summary>
        /// 创建所有快捷方式（首次运行时调用）
        /// </summary>
        public static bool CreateAllShortcuts()
        {
            try
            {
                var exePath = Assembly.GetExecutingAssembly().Location.Replace(".dll", ".exe");
                if (!File.Exists(exePath))
                {
                    exePath = Process.GetCurrentProcess().MainModule.FileName;
                }

                bool success = true;

                // 1. 创建桌面快捷方式
                success &= CreateDesktopShortcut(exePath);

                // 2. 创建开始菜单快捷方式
                success &= CreateStartMenuShortcut(exePath);

                // 3. 在程序目录创建快捷方式
                success &= CreateProgramDirShortcut(exePath);

                return success;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 创建桌面快捷方式
        /// </summary>
        public static bool CreateDesktopShortcut(string exePath)
        {
            try
            {
                var desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                var shortcutPath = Path.Combine(desktop, "OMNINET-万智天网.lnk");

                // 如果已存在，不重复创建
                if (File.Exists(shortcutPath))
                    return true;

                return CreateShortcut(exePath, shortcutPath, "OMNINET - 万智天网 AI对话平台");
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 创建开始菜单快捷方式
        /// </summary>
        public static bool CreateStartMenuShortcut(string exePath)
        {
            try
            {
                var startMenu = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                var appFolder = Path.Combine(startMenu, "OMNINET");
                
                if (!Directory.Exists(appFolder))
                {
                    Directory.CreateDirectory(appFolder);
                }

                var shortcutPath = Path.Combine(appFolder, "OMNINET-万智天网.lnk");

                // 如果已存在，不重复创建
                if (File.Exists(shortcutPath))
                    return true;

                return CreateShortcut(exePath, shortcutPath, "OMNINET - 万智天网 AI对话平台");
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 在程序目录创建快捷方式
        /// </summary>
        public static bool CreateProgramDirShortcut(string exePath)
        {
            try
            {
                var programDir = Path.GetDirectoryName(exePath);
                var shortcutPath = Path.Combine(programDir, "启动 OMNINET.lnk");

                // 总是更新程序目录的快捷方式
                if (File.Exists(shortcutPath))
                {
                    File.Delete(shortcutPath);
                }

                return CreateShortcut(exePath, shortcutPath, "启动 OMNINET - 万智天网");
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 创建快捷方式的核心方法
        /// </summary>
        private static bool CreateShortcut(string targetPath, string shortcutPath, string description)
        {
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                dynamic shell = Activator.CreateInstance(shellType);
                var shortcut = shell.CreateShortcut(shortcutPath);

                shortcut.TargetPath = targetPath;
                shortcut.WorkingDirectory = Path.GetDirectoryName(targetPath);
                shortcut.Description = description;
                shortcut.IconLocation = targetPath + ",0";
                shortcut.Save();

                Marshal.ReleaseComObject(shortcut);
                Marshal.ReleaseComObject(shell);

                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 添加到开机启动
        /// </summary>
        public static bool AddToStartup()
        {
            try
            {
                var exePath = Assembly.GetExecutingAssembly().Location.Replace(".dll", ".exe");
                if (!File.Exists(exePath))
                {
                    exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
                }

                var startupFolder = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
                var shortcutPath = Path.Combine(startupFolder, "OMNINET-万智天网.lnk");

                // 如果已存在，不重复创建
                if (File.Exists(shortcutPath))
                    return true;

                return CreateShortcut(exePath, shortcutPath, "OMNINET - 万智天网（开机启动）");
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 从开机启动移除
        /// </summary>
        public static bool RemoveFromStartup()
        {
            try
            {
                var startupFolder = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
                var shortcutPath = Path.Combine(startupFolder, "OMNINET-万智天网.lnk");

                if (File.Exists(shortcutPath))
                {
                    File.Delete(shortcutPath);
                }

                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}

