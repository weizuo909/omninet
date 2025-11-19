using System;
using System.IO;
using Newtonsoft.Json;
using AiCallPlatform.Models;

namespace AiCallPlatform.Services
{
    /// <summary>
    /// 主题配置服务 - 独立管理主题设置的保存和加载
    /// </summary>
    public class ThemeConfigService
    {
        private readonly string _themeConfigPath;

        public ThemeConfigService()
        {
            // 获取AppData目录（与DataService保持一致）
            var appDataPath = GetAppDataPath();
            _themeConfigPath = Path.Combine(appDataPath, "theme.json");
            
            System.Diagnostics.Debug.WriteLine($"📁 主题配置文件路径: {_themeConfigPath}");
        }

        /// <summary>
        /// 获取AppData目录（与DataService保持一致）
        /// </summary>
        private static string GetAppDataPath()
        {
            string exeDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
            string dataDir = Path.Combine(exeDir, "Data");
            
            // 如果是在 bin\Debug 或 bin\Release 目录，向上查找到项目根目录
            if (exeDir.Contains(@"\bin\Debug") || exeDir.Contains(@"\bin\Release"))
            {
                // 开发模式：使用项目根目录的 AppData 文件夹
                DirectoryInfo parent = Directory.GetParent(exeDir); // bin\Debug => bin
                if (parent != null)
                {
                    parent = Directory.GetParent(parent.FullName); // bin => 项目根目录
                    if (parent != null)
                    {
                        dataDir = Path.Combine(parent.FullName, "AppData");
                    }
                }
            }
            
            return dataDir;
        }

        /// <summary>
        /// 保存主题设置到独立文件
        /// </summary>
        public bool SaveThemeSettings(ThemeSettings settings)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("=== 保存主题设置到独立文件 ===");
                System.Diagnostics.Debug.WriteLine($"文件路径: {_themeConfigPath}");
                System.Diagnostics.Debug.WriteLine($"字体: {settings.FontFamily}, {settings.FontSize}px");
                System.Diagnostics.Debug.WriteLine($"主题模式: {settings.ThemeMode}");

                // 序列化为JSON
                var json = JsonConvert.SerializeObject(settings, Formatting.Indented);

                // 确保目录存在
                var directory = Path.GetDirectoryName(_themeConfigPath);
                if (!Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                // 写入文件
                File.WriteAllText(_themeConfigPath, json, System.Text.Encoding.UTF8);

                var fileInfo = new FileInfo(_themeConfigPath);
                System.Diagnostics.Debug.WriteLine($"✓ 主题配置文件已写入，大小: {fileInfo.Length} 字节");
                System.Diagnostics.Debug.WriteLine("====================");

                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 保存主题设置失败: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"堆栈: {ex.StackTrace}");
                return false;
            }
        }

        /// <summary>
        /// 从独立文件加载主题设置
        /// </summary>
        public ThemeSettings LoadThemeSettings()
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("=== 从独立文件加载主题设置 ===");
                System.Diagnostics.Debug.WriteLine($"文件路径: {_themeConfigPath}");
                System.Diagnostics.Debug.WriteLine($"文件是否存在: {File.Exists(_themeConfigPath)}");

                if (!File.Exists(_themeConfigPath))
                {
                    System.Diagnostics.Debug.WriteLine("⚠️ 主题配置文件不存在，返回默认设置");
                    System.Diagnostics.Debug.WriteLine("====================");
                    return new ThemeSettings();
                }

                // 读取文件
                var json = File.ReadAllText(_themeConfigPath, System.Text.Encoding.UTF8);
                var fileInfo = new FileInfo(_themeConfigPath);
                System.Diagnostics.Debug.WriteLine($"文件大小: {fileInfo.Length} 字节");
                System.Diagnostics.Debug.WriteLine($"JSON内容前100字符: {json.Substring(0, Math.Min(100, json.Length))}...");

                // 反序列化
                var settings = JsonConvert.DeserializeObject<ThemeSettings>(json);

                if (settings == null)
                {
                    System.Diagnostics.Debug.WriteLine("❌ 反序列化失败，返回默认设置");
                    System.Diagnostics.Debug.WriteLine("====================");
                    return new ThemeSettings();
                }

                System.Diagnostics.Debug.WriteLine("✓ 主题设置加载完成");
                System.Diagnostics.Debug.WriteLine($"  字体: {settings.FontFamily}, {settings.FontSize}px");
                System.Diagnostics.Debug.WriteLine($"  主题模式: {settings.ThemeMode}");
                System.Diagnostics.Debug.WriteLine("====================");

                return settings;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 加载主题设置失败: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"堆栈: {ex.StackTrace}");
                System.Diagnostics.Debug.WriteLine("====================");
                return new ThemeSettings();
            }
        }

        /// <summary>
        /// 删除主题配置文件
        /// </summary>
        public bool DeleteThemeSettings()
        {
            try
            {
                if (File.Exists(_themeConfigPath))
                {
                    File.Delete(_themeConfigPath);
                    System.Diagnostics.Debug.WriteLine($"✓ 主题配置文件已删除: {_themeConfigPath}");
                    return true;
                }
                return false;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 删除主题配置文件失败: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 检查主题配置文件是否存在
        /// </summary>
        public bool ThemeConfigExists()
        {
            return File.Exists(_themeConfigPath);
        }
    }
}

