using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using OMNINET.Models;

namespace OMNINET.Services
{
    /// <summary>
    /// 数据持久化服务
    /// </summary>
    public class DataService
    {
        // ⭐ 获取统一的数据存储目录（无论Debug还是Release都使用同一个位置）
        private static string GetDataFolder()
        {
            // 获取 exe 所在目录
            string exeDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
            string dataDir = Path.Combine(exeDir, "Data");
            
            System.Diagnostics.Debug.WriteLine($"🔍 EXE目录: {exeDir}");
            
            // 如果是在 bin\Debug 或 bin\Release 目录，向上查找到项目根目录
            if (exeDir.Contains(@"\bin\Debug") || exeDir.Contains(@"\bin\Release"))
            {
                // 开发模式：使用项目根目录的 AppData 文件夹
                // 路径示例: D:\gitdemo\Aipt-v3.5\bin\Debug
                // 向上2层: bin\Debug → bin → Aipt-v3.5（项目根目录）
                
                DirectoryInfo parent = Directory.GetParent(exeDir); // → bin\Debug => bin
                System.Diagnostics.Debug.WriteLine($"🔍 向上1层: {parent?.FullName}");
                
                if (parent != null)
                {
                    parent = Directory.GetParent(parent.FullName); // → bin => Aipt-v3.5（项目根目录）
                    System.Diagnostics.Debug.WriteLine($"🔍 向上2层（项目根目录）: {parent?.FullName}");
                    
                    if (parent != null)
                    {
                        dataDir = Path.Combine(parent.FullName, "AppData");
                        System.Diagnostics.Debug.WriteLine($"✅ 开发模式数据目录: {dataDir}");
                    }
                }
            }
            else
            {
                // 发布模式：使用 exe 所在目录的 Data 文件夹
                System.Diagnostics.Debug.WriteLine($"✅ 发布模式数据目录: {dataDir}");
            }
            
            return dataDir;
        }
        
        private static readonly string DataFolder = GetDataFolder();
        private static readonly string DataFile = Path.Combine(DataFolder, "data.json");
        
        /// <summary>
        /// ⭐ 获取数据文件完整路径（供外部使用）
        /// </summary>
        public static string GetDataFilePath() => DataFile;
        
        /// <summary>
        /// ⭐ 获取数据目录路径（供外部使用）
        /// </summary>
        public static string GetDataFolderPath() => DataFolder;
        
        // 调试：输出数据文件路径
        static DataService()
        {
            System.Diagnostics.Debug.WriteLine("════════════════════════════════════════════════════════════");
            System.Diagnostics.Debug.WriteLine($"📁 数据文件路径: {DataFile}");
            System.Diagnostics.Debug.WriteLine($"📁 数据文件夹: {DataFolder}");
            System.Diagnostics.Debug.WriteLine($"📁 EXE位置: {System.Reflection.Assembly.GetExecutingAssembly().Location}");
            System.Diagnostics.Debug.WriteLine($"📁 当前目录: {Environment.CurrentDirectory}");
            System.Diagnostics.Debug.WriteLine($"📁 BaseDirectory: {AppDomain.CurrentDomain.BaseDirectory}");
            System.Diagnostics.Debug.WriteLine("════════════════════════════════════════════════════════════");
        }

        public DataService()
        {
            if (!Directory.Exists(DataFolder))
            {
                Directory.CreateDirectory(DataFolder);
            }
        }

        /// <summary>
        /// 保存数据
        /// </summary>
        public void SaveData(AppData data)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine($"=== 保存数据到文件 ===");
                System.Diagnostics.Debug.WriteLine($"文件路径: {DataFile}");
                System.Diagnostics.Debug.WriteLine($"IsActivated: {data.TraySettings?.IsActivated}");
                System.Diagnostics.Debug.WriteLine($"ActivationApiKey长度: {data.TraySettings?.ActivationApiKey?.Length ?? 0}");
                
                // ⭐⭐⭐ 关键日志：保存前检查 ThemeSettings.FontFamily
                if (data.ThemeSettings != null)
                {
                    System.Diagnostics.Debug.WriteLine($"💾 [保存前] ThemeSettings.FontFamily: {data.ThemeSettings.FontFamily}");
                    System.Diagnostics.Debug.WriteLine($"💾 [保存前] ThemeSettings.FontSize: {data.ThemeSettings.FontSize}");
                    System.Diagnostics.Debug.WriteLine($"💾 [保存前] ThemeSettings.ThemeMode: {data.ThemeSettings.ThemeMode}");
                    
                    // ⭐⭐⭐ 保护机制：确保字体名称的一致性（中英文名称映射）
                    // 使用 Dispatcher 确保在 UI 线程访问主窗口属性
                    try
                    {
                        var app = System.Windows.Application.Current;
                        if (app != null && app.Dispatcher != null)
                        {
                            app.Dispatcher.Invoke(() =>
                            {
                                try
                                {
                                    var mainWindow = app.MainWindow;
                                    if (mainWindow != null && mainWindow.FontFamily != null)
                                    {
                                        var mainWindowFont = mainWindow.FontFamily.Source;
                                        
                                        // 检查是否是同一字体的不同名称表示（如 "楷体" vs "KaiTi"）
                                        bool isSameFont = false;
                                        if (!string.IsNullOrEmpty(mainWindowFont) && !string.IsNullOrEmpty(data.ThemeSettings.FontFamily))
                                        {
                                            // 直接相等
                                            if (mainWindowFont.Equals(data.ThemeSettings.FontFamily, StringComparison.OrdinalIgnoreCase))
                                            {
                                                isSameFont = true;
                                            }
                                            // 检查中英文映射关系
                                            else if ((mainWindowFont == "KaiTi" && data.ThemeSettings.FontFamily == "楷体") ||
                                                     (mainWindowFont == "楷体" && data.ThemeSettings.FontFamily == "KaiTi") ||
                                                     (mainWindowFont == "SimSun" && data.ThemeSettings.FontFamily == "宋体") ||
                                                     (mainWindowFont == "宋体" && data.ThemeSettings.FontFamily == "SimSun") ||
                                                     (mainWindowFont == "SimHei" && data.ThemeSettings.FontFamily == "黑体") ||
                                                     (mainWindowFont == "黑体" && data.ThemeSettings.FontFamily == "SimHei") ||
                                                     (mainWindowFont == "FangSong" && data.ThemeSettings.FontFamily == "仿宋") ||
                                                     (mainWindowFont == "仿宋" && data.ThemeSettings.FontFamily == "FangSong") ||
                                                     (mainWindowFont == "Microsoft YaHei" && data.ThemeSettings.FontFamily == "微软雅黑") ||
                                                     (mainWindowFont == "微软雅黑" && data.ThemeSettings.FontFamily == "Microsoft YaHei") ||
                                                     (mainWindowFont == "Microsoft YaHei UI" && data.ThemeSettings.FontFamily == "微软雅黑 UI") ||
                                                     (mainWindowFont == "微软雅黑 UI" && data.ThemeSettings.FontFamily == "Microsoft YaHei UI"))
                                            {
                                                isSameFont = true;
                                                System.Diagnostics.Debug.WriteLine($"✅ [保存前] 字体名称映射匹配: {mainWindowFont} ↔ {data.ThemeSettings.FontFamily}");
                                            }
                                        }
                                        
                                        // 只有当字体真的不同时才需要同步（避免覆盖用户的新选择）
                                        if (!isSameFont && !string.IsNullOrEmpty(mainWindowFont) && 
                                            data.ThemeSettings.FontFamily == "Microsoft YaHei UI") // 只有默认字体才覆盖
                                        {
                                            System.Diagnostics.Debug.WriteLine($"⚠️ [保存前] 检测到使用默认字体，同步主窗口字体");
                                            System.Diagnostics.Debug.WriteLine($"  - ThemeSettings.FontFamily: {data.ThemeSettings.FontFamily}");
                                            System.Diagnostics.Debug.WriteLine($"  - 主窗口FontFamily: {mainWindowFont}");
                                            
                                            // 使用主窗口的字体
                                            data.ThemeSettings.FontFamily = mainWindowFont;
                                            
                                            System.Diagnostics.Debug.WriteLine($"✅ [保存前] FontFamily 已同步为主窗口字体: {mainWindowFont}");
                                        }
                                        
                                        // 同时同步字体大小
                                        if (mainWindow.FontSize > 0 && Math.Abs(mainWindow.FontSize - data.ThemeSettings.FontSize) > 0.1)
                                        {
                                            System.Diagnostics.Debug.WriteLine($"⚠️ [保存前] 字体大小不一致: ThemeSettings={data.ThemeSettings.FontSize}, 主窗口={mainWindow.FontSize}");
                                            data.ThemeSettings.FontSize = mainWindow.FontSize;
                                            System.Diagnostics.Debug.WriteLine($"✅ [保存前] FontSize 已同步为主窗口字体大小: {mainWindow.FontSize}");
                                        }
                                    }
                                }
                                catch (Exception innerEx)
                                {
                                    System.Diagnostics.Debug.WriteLine($"⚠️ [保存前] Dispatcher内同步字体失败: {innerEx.Message}");
                                }
                            });
                        }
                    }
                    catch (Exception syncEx)
                    {
                        System.Diagnostics.Debug.WriteLine($"⚠️ [保存前] 同步主窗口字体失败: {syncEx.Message}");
                    }
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ [保存前] ThemeSettings 为 null！");
                }
                
                var json = JsonConvert.SerializeObject(data, Formatting.Indented);
                File.WriteAllText(DataFile, json);
                
                System.Diagnostics.Debug.WriteLine($"✓ 文件已写入，大小: {new FileInfo(DataFile).Length} 字节");
                System.Diagnostics.Debug.WriteLine("====================");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"✗ 保存失败: {ex.Message}");
                throw new Exception($"保存数据失败: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// 加载数据
        /// </summary>
        public AppData LoadData()
        {
            try
            {
                System.Diagnostics.Debug.WriteLine($"=== 加载数据文件 ===");
                System.Diagnostics.Debug.WriteLine($"文件路径: {DataFile}");
                System.Diagnostics.Debug.WriteLine($"文件是否存在: {File.Exists(DataFile)}");
                
                if (!File.Exists(DataFile))
                {
                    System.Diagnostics.Debug.WriteLine("文件不存在，创建默认数据");
                    System.Diagnostics.Debug.WriteLine("==================");
                    return CreateDefaultData();
                }

                System.Diagnostics.Debug.WriteLine($"文件大小: {new FileInfo(DataFile).Length} 字节");
                var json = File.ReadAllText(DataFile);
                System.Diagnostics.Debug.WriteLine($"JSON内容前100字符: {(json.Length > 100 ? json.Substring(0, 100) : json)}...");
                
                var data = JsonConvert.DeserializeObject<AppData>(json) ?? new AppData();
                
                System.Diagnostics.Debug.WriteLine($"反序列化成功");
                System.Diagnostics.Debug.WriteLine($"TraySettings是否为空: {data.TraySettings == null}");
                if (data.TraySettings != null)
                {
                    System.Diagnostics.Debug.WriteLine($"IsActivated: {data.TraySettings.IsActivated}");
                    System.Diagnostics.Debug.WriteLine($"ActivationApiKey: {(data.TraySettings.ActivationApiKey?.Length > 0 ? $"{data.TraySettings.ActivationApiKey.Length}字符" : "空")}");
                }
                
                // ⭐ 确保数据完整性（防止反序列化后某些字段为null）
                if (data.ApiConfigs == null)
                {
                    data.ApiConfigs = new System.Collections.Generic.List<ApiConfig>();
                }
                if (data.Conversations == null)
                {
                    data.Conversations = new System.Collections.Generic.List<Conversation>();
                }
                if (data.Groups == null)
                {
                    data.Groups = new System.Collections.Generic.List<ConversationGroup>();
                }
                if (data.TraySettings == null)
                {
                    data.TraySettings = new TraySettings();
                }
                if (data.UserProfile == null)
                {
                    data.UserProfile = new UserProfile();
                }
                if (data.QuickPhrases == null)
                {
                    data.QuickPhrases = new System.Collections.Generic.List<QuickPhrase>();
                }
                // ⭐⭐ 关键：确保 ThemeSettings 不为 null
                if (data.ThemeSettings == null)
                {
                    data.ThemeSettings = new ThemeSettings();
                    System.Diagnostics.Debug.WriteLine("⚠️ ThemeSettings 为空，创建默认对象");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine($"✅ ThemeSettings 已加载: FontFamily={data.ThemeSettings.FontFamily}, FontSize={data.ThemeSettings.FontSize}");
                }
                if (data.QuickPhraseCategories == null || data.QuickPhraseCategories.Count == 0)
                {
                    data.QuickPhraseCategories = new System.Collections.Generic.List<string> { "默认", "问候", "请求", "感谢", "工作", "编程" };
                }
                else
                {
                    // 去除重复的分类标签
                    data.QuickPhraseCategories = data.QuickPhraseCategories
                        .Where(c => !string.IsNullOrWhiteSpace(c))
                        .Distinct()
                        .ToList();
                    
                    // 确保至少有"默认"分类
                    if (!data.QuickPhraseCategories.Contains("默认"))
                    {
                        data.QuickPhraseCategories.Insert(0, "默认");
                    }
                }
                
                // ⭐ 如果没有API配置，添加默认配置（但不替换整个data对象）
                if (data.ApiConfigs.Count == 0)
                {
                    data.ApiConfigs.Add(new ApiConfig
                    {
                        Name = "GPT-4o Mini 经济",
                        Provider = "官网默认配置",
                        ApiKey = "",
                        BaseUrl = "https://api.gptsapi.net/v1",
                        Model = "gpt-4o-mini",
                        Temperature = 0.7,
                        MaxTokens = 2000,
                        IsDefault = true
                    });
                    System.Diagnostics.Debug.WriteLine("添加了默认API配置");
                }
                
                // ⭐⭐⭐ 从独立JSON文件恢复对话消息 ⭐⭐⭐
                LoadConversationsFromFiles(data);
                
                // 最终确认加载的数据状态
                System.Diagnostics.Debug.WriteLine($"✓ 数据加载完成");
                System.Diagnostics.Debug.WriteLine($"最终 IsActivated: {data.TraySettings?.IsActivated}");
                System.Diagnostics.Debug.WriteLine($"最终 ActivationApiKey: {(data.TraySettings?.ActivationApiKey?.Length > 0 ? "已保存" : "空")}");
                System.Diagnostics.Debug.WriteLine("==================");
                
                return data;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"✗ 加载数据异常: {ex.Message}");
                throw new Exception($"加载数据失败: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// 创建默认数据（包含预设配置）
        /// </summary>
        private AppData CreateDefaultData()
        {
            var data = new AppData();
            
            // 添加默认API配置模板（最便宜的模型：gpt-4o-mini）
            data.ApiConfigs.Add(new ApiConfig
            {
                Name = "GPT-4o Mini 经济",
                Provider = "官网默认配置",
                ApiKey = "",
                BaseUrl = "https://api.gptsapi.net/v1",
                Model = "gpt-4o-mini",
                Temperature = 0.7,
                MaxTokens = 2000,
                IsDefault = true
            });

            return data;
        }

        /// <summary>
        /// 获取附件存储文件夹
        /// </summary>
        public string GetAttachmentFolder()
        {
            var folder = Path.Combine(DataFolder, "Attachments");
            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
            }
            return folder;
        }
        
        /// <summary>
        /// ⭐⭐⭐ 从独立JSON文件恢复对话消息
        /// </summary>
        private void LoadConversationsFromFiles(AppData data)
        {
            try
            {
                var conversationsFolder = Path.Combine(DataFolder, "Conversations");
                if (!Directory.Exists(conversationsFolder))
                {
                    System.Diagnostics.Debug.WriteLine($"📁 对话文件夹不存在，跳过加载");
                    return;
                }
                
                var files = Directory.GetFiles(conversationsFolder, "*.json");
                System.Diagnostics.Debug.WriteLine($"📁 找到 {files.Length} 个对话文件");
                
                int restoredCount = 0;
                
                foreach (var file in files)
                {
                    try
                    {
                        var json = File.ReadAllText(file);
                        var saveData = JsonConvert.DeserializeObject<ConversationSaveData>(json);
                        
                        if (saveData?.Id != null)
                        {
                            // 查找对应的对话
                            var conversation = data.Conversations?.FirstOrDefault(c => c.Id == saveData.Id);
                            
                            if (conversation != null)
                            {
                                // 如果文件中的消息更新，使用文件中的消息
                                if (saveData.Messages != null && saveData.Messages.Count > 0)
                                {
                                    // 比较消息数量，使用消息更多的版本
                                    if (saveData.Messages.Count >= (conversation.Messages?.Count ?? 0))
                                    {
                                        conversation.Messages = saveData.Messages;
                                        conversation.Title = saveData.Title ?? conversation.Title;
                                        // ⭐ 不覆盖排序顺序，保持主数据中的排序
                                        restoredCount++;
                                        System.Diagnostics.Debug.WriteLine($"   ✓ 恢复对话: {conversation.Title} ({saveData.Messages.Count} 条消息)");
                                    }
                                }
                            }
                            else
                            {
                                // 对话不存在于主数据中，创建新对话
                                var newConversation = new Conversation
                                {
                                    Id = saveData.Id,
                                    Title = saveData.Title ?? "恢复的对话",
                                    CreatedAt = saveData.CreatedAt,
                                    GroupId = saveData.GroupId,
                                    SortOrder = saveData.SortOrder,  // ⭐ 恢复排序顺序
                                    Messages = saveData.Messages ?? new List<Message>()
                                };
                                
                                data.Conversations.Add(newConversation);
                                restoredCount++;
                                System.Diagnostics.Debug.WriteLine($"   ✓ 恢复丢失的对话: {newConversation.Title} ({newConversation.Messages.Count} 条消息)");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"   ⚠️ 加载对话文件失败: {Path.GetFileName(file)} - {ex.Message}");
                    }
                }
                
                System.Diagnostics.Debug.WriteLine($"📁 已从文件恢复 {restoredCount} 个对话");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 加载对话文件失败: {ex.Message}");
            }
        }
    }
    
}



