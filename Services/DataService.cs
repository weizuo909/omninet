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
        // 数据保存在程序所在目录下的Data文件夹
        private static readonly string DataFolder = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory,
            "Data");
        private static readonly string DataFile = Path.Combine(DataFolder, "data.json");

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
                
                // 如果没有配置，创建默认配置
                if (data.ApiConfigs.Count == 0)
                {
                    data = CreateDefaultData();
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
            
            // 添加默认API配置模板（需用户自行填写密钥）
            data.ApiConfigs.Add(new ApiConfig
            {
                Name = "GPT-4o 推荐",
                Provider = "自定义",
                ApiKey = "",
                BaseUrl = "https://api.gptsapi.net/v1",
                Model = "gpt-4o",
                Temperature = 0.7,
                MaxTokens = 2000,
                IsDefault = true
            });

            data.ApiConfigs.Add(new ApiConfig
            {
                Name = "GPT-4o Mini 经济",
                Provider = "自定义",
                ApiKey = "",
                BaseUrl = "https://api.gptsapi.net/v1",
                Model = "gpt-4o-mini",
                Temperature = 0.7,
                MaxTokens = 2000,
                IsDefault = false
            });

            data.ApiConfigs.Add(new ApiConfig
            {
                Name = "Claude Sonnet 4.5",
                Provider = "自定义",
                ApiKey = "",
                BaseUrl = "https://api.gptsapi.net/v1",
                Model = "claude-sonnet-4-5",
                Temperature = 0.7,
                MaxTokens = 2000,
                IsDefault = false
            });

            data.ApiConfigs.Add(new ApiConfig
            {
                Name = "GPT-5 最新",
                Provider = "自定义",
                ApiKey = "",
                BaseUrl = "https://api.gptsapi.net/v1",
                Model = "gpt-5-chat",
                Temperature = 0.7,
                MaxTokens = 2000,
                IsDefault = false
            });

            data.ApiConfigs.Add(new ApiConfig
            {
                Name = "Gemini 2.5 Pro",
                Provider = "自定义",
                ApiKey = "",
                BaseUrl = "https://api.gptsapi.net/v1",
                Model = "gemini-2.5-pro",
                Temperature = 0.7,
                MaxTokens = 2000,
                IsDefault = false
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



