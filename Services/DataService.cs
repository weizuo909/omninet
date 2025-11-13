using System;
using System.IO;
using Newtonsoft.Json;
using AiCallPlatform.Models;

namespace AiCallPlatform.Services
{
    /// <summary>
    /// 数据持久化服务
    /// </summary>
    public class DataService
    {
        // ⭐ 数据保存在用户的AppData目录（避免VS调试时被清空）
        private static readonly string DataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "OMNINET");
        private static readonly string DataFile = Path.Combine(DataFolder, "data.json");
        
        // 调试：输出数据文件路径
        static DataService()
        {
            System.Diagnostics.Debug.WriteLine($"数据文件路径: {DataFile}");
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
                var json = JsonConvert.SerializeObject(data, Formatting.Indented);
                File.WriteAllText(DataFile, json);
            }
            catch (Exception ex)
            {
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
                if (!File.Exists(DataFile))
                {
                    return CreateDefaultData();
                }

                var json = File.ReadAllText(DataFile);
                var data = JsonConvert.DeserializeObject<AppData>(json) ?? new AppData();
                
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
                }
                
                return data;
            }
            catch (Exception ex)
            {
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
    }
}



