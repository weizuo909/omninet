using System;
using System.Collections.Generic;
using System.Linq;

namespace AiCallPlatform.Models
{
    /// <summary>
    /// 模型信息
    /// </summary>
    public class ModelInfo
    {
        public string Name { get; set; }
        public string DisplayName { get; set; }
        public decimal InputPrice { get; set; }  // 输入价格（每百万tokens）
        public decimal OutputPrice { get; set; } // 输出价格（每百万tokens）
        public string Category { get; set; }     // 分类：Claude, GPT, o1, Gemini等
        public int SortOrder { get; set; }       // ⭐ 排序顺序（同一分类内）

        public string GetPriceDisplay()
        {
            return $"输入:${InputPrice:F2} 输出:${OutputPrice:F2}";
        }

        public string GetFullDisplay()
        {
            return $"{DisplayName} - {GetPriceDisplay()}";
        }
    }

    /// <summary>
    /// 模型库 - 支持动态加载和保存
    /// </summary>
    public static class ModelLibrary
    {
        private static List<ModelInfo> _cachedModels = null;
        private static readonly string _modelFilePath = System.IO.Path.Combine(
            System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location),
            "AppData", "models.json"
        );

        /// <summary>
        /// ⭐ 获取所有模型（支持自定义持久化）
        /// </summary>
        public static List<ModelInfo> GetAllModels()
        {
            // 如果已缓存，直接返回
            if (_cachedModels != null)
            {
                return new List<ModelInfo>(_cachedModels);
            }

            // 尝试从文件加载
            _cachedModels = LoadFromFile();
            
            // ⭐ 只在文件不存在时使用默认列表（如果文件存在但为空，说明用户主动清空，应保持空状态）
            if (_cachedModels == null)
            {
                _cachedModels = GetDefaultModels();
                SaveToFile(_cachedModels); // 保存默认列表到文件
            }

            return new List<ModelInfo>(_cachedModels);
        }

        /// <summary>
        /// ⭐ 保存模型列表（持久化到文件）
        /// </summary>
        public static void SaveModels(List<ModelInfo> models)
        {
            _cachedModels = new List<ModelInfo>(models);
            SaveToFile(models);
            System.Diagnostics.Debug.WriteLine($"✅ 已保存 {models.Count} 个模型到文件");
        }

        /// <summary>
        /// ⭐ 从文件加载模型
        /// </summary>
        private static List<ModelInfo> LoadFromFile()
        {
            try
            {
                if (System.IO.File.Exists(_modelFilePath))
                {
                    var json = System.IO.File.ReadAllText(_modelFilePath);
                    
                    // ⭐ 如果文件为空或只有空白字符，返回空列表（用户可能清空了）
                    if (string.IsNullOrWhiteSpace(json))
                    {
                        System.Diagnostics.Debug.WriteLine("✅ 模型文件为空，返回空列表");
                        return new List<ModelInfo>();
                    }
                    
                    var models = Newtonsoft.Json.JsonConvert.DeserializeObject<List<ModelInfo>>(json);
                    
                    // ⭐ 如果反序列化失败返回null，则返回空列表
                    if (models == null)
                    {
                        System.Diagnostics.Debug.WriteLine("⚠️ 反序列化失败，返回空列表");
                        return new List<ModelInfo>();
                    }
                    
                    System.Diagnostics.Debug.WriteLine($"✅ 从文件加载了 {models.Count} 个模型");
                    return models;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"✗ 加载模型文件失败: {ex.Message}");
            }
            
            // ⭐ 文件不存在时返回 null（触发生成默认模型）
            return null;
        }

        /// <summary>
        /// ⭐ 保存模型到文件
        /// </summary>
        private static void SaveToFile(List<ModelInfo> models)
        {
            try
            {
                var directory = System.IO.Path.GetDirectoryName(_modelFilePath);
                if (!System.IO.Directory.Exists(directory))
                {
                    System.IO.Directory.CreateDirectory(directory);
                }

                var json = Newtonsoft.Json.JsonConvert.SerializeObject(models, Newtonsoft.Json.Formatting.Indented);
                System.IO.File.WriteAllText(_modelFilePath, json);
                System.Diagnostics.Debug.WriteLine($"✅ 已保存模型到: {_modelFilePath}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"✗ 保存模型文件失败: {ex.Message}");
                throw;
            }
        }

        /// <summary>
        /// ⭐ 重新加载模型（清除缓存）
        /// </summary>
        public static void ReloadModels()
        {
            _cachedModels = null;
            System.Diagnostics.Debug.WriteLine("✅ 已清除模型缓存，下次获取将重新加载");
        }

        /// <summary>
        /// 获取默认模型列表
        /// </summary>
        private static List<ModelInfo> GetDefaultModels()
        {
            return new List<ModelInfo>
            {
                // Claude 4 系列
                new ModelInfo { Name = "claude-sonnet-4-5", DisplayName = "Claude Sonnet 4.5", InputPrice = 3.00m, OutputPrice = 15.00m, Category = "Claude" },
                new ModelInfo { Name = "claude-sonnet-4-5-20250929-thinking", DisplayName = "Claude Sonnet 4.5 (Thinking)", InputPrice = 3.00m, OutputPrice = 15.00m, Category = "Claude" },
                new ModelInfo { Name = "claude-haiku-4-5-20251001", DisplayName = "Claude Haiku 4.5", InputPrice = 1.00m, OutputPrice = 5.00m, Category = "Claude" },
                new ModelInfo { Name = "claude-opus-4-1-20250805", DisplayName = "Claude Opus 4.1", InputPrice = 15.00m, OutputPrice = 75.00m, Category = "Claude" },
                new ModelInfo { Name = "claude-opus-4-1-20250805-thinking", DisplayName = "Claude Opus 4.1 (Thinking)", InputPrice = 15.00m, OutputPrice = 75.00m, Category = "Claude" },
                new ModelInfo { Name = "claude-opus-4-20250514", DisplayName = "Claude Opus 4", InputPrice = 15.00m, OutputPrice = 75.00m, Category = "Claude" },
                new ModelInfo { Name = "claude-sonnet-4-20250514", DisplayName = "Claude Sonnet 4", InputPrice = 3.00m, OutputPrice = 15.00m, Category = "Claude" },
                new ModelInfo { Name = "claude-sonnet-4-20250514-thinking", DisplayName = "Claude Sonnet 4 (Thinking)", InputPrice = 3.00m, OutputPrice = 15.00m, Category = "Claude" },
                
                // Claude 3.7 系列
                new ModelInfo { Name = "claude-3-7-sonnet-20250219", DisplayName = "Claude 3.7 Sonnet", InputPrice = 3.00m, OutputPrice = 15.00m, Category = "Claude" },
                new ModelInfo { Name = "claude-3-7-sonnet-20250219-thinking", DisplayName = "Claude 3.7 Sonnet (Thinking)", InputPrice = 3.00m, OutputPrice = 15.00m, Category = "Claude" },
                
                // GPT-5 系列
                new ModelInfo { Name = "gpt-5-chat", DisplayName = "GPT-5 Chat", InputPrice = 1.25m, OutputPrice = 10.00m, Category = "GPT" },
                new ModelInfo { Name = "gpt-5", DisplayName = "GPT-5", InputPrice = 1.25m, OutputPrice = 10.00m, Category = "GPT" },
                new ModelInfo { Name = "gpt-5-2025-08-07", DisplayName = "GPT-5 (2025-08-07)", InputPrice = 1.25m, OutputPrice = 10.00m, Category = "GPT" },
                new ModelInfo { Name = "gpt-5-chat-latest", DisplayName = "GPT-5 Chat Latest", InputPrice = 1.25m, OutputPrice = 10.00m, Category = "GPT" },
                new ModelInfo { Name = "gpt-5-mini", DisplayName = "GPT-5 Mini", InputPrice = 0.25m, OutputPrice = 2.00m, Category = "GPT" },
                new ModelInfo { Name = "gpt-5-mini-2025-08-07", DisplayName = "GPT-5 Mini (2025-08-07)", InputPrice = 0.25m, OutputPrice = 2.00m, Category = "GPT" },
                new ModelInfo { Name = "gpt-5-nano", DisplayName = "GPT-5 Nano", InputPrice = 0.05m, OutputPrice = 0.40m, Category = "GPT" },
                
                // GPT-4.1 系列
                new ModelInfo { Name = "gpt-4.1", DisplayName = "GPT-4.1", InputPrice = 2.00m, OutputPrice = 8.00m, Category = "GPT" },
                new ModelInfo { Name = "gpt-4.1-2025-04-14", DisplayName = "GPT-4.1 (2025-04-14)", InputPrice = 2.00m, OutputPrice = 8.00m, Category = "GPT" },
                new ModelInfo { Name = "gpt-4.1-mini", DisplayName = "GPT-4.1 Mini", InputPrice = 0.40m, OutputPrice = 1.60m, Category = "GPT" },
                new ModelInfo { Name = "gpt-4.1-mini-2025-04-14", DisplayName = "GPT-4.1 Mini (2025-04-14)", InputPrice = 0.40m, OutputPrice = 1.60m, Category = "GPT" },
                new ModelInfo { Name = "gpt-4.1-nano", DisplayName = "GPT-4.1 Nano", InputPrice = 0.05m, OutputPrice = 0.40m, Category = "GPT" },
                
                // o4 系列
                new ModelInfo { Name = "o4-mini", DisplayName = "o4 Mini", InputPrice = 1.10m, OutputPrice = 4.40m, Category = "o1" },
                
                // GPT-4o 系列
                new ModelInfo { Name = "gpt-4o", DisplayName = "GPT-4o", InputPrice = 2.50m, OutputPrice = 10.00m, Category = "GPT" },
                new ModelInfo { Name = "gpt-4o-2024-08-06", DisplayName = "GPT-4o (2024-08-06)", InputPrice = 2.50m, OutputPrice = 10.00m, Category = "GPT" },
                new ModelInfo { Name = "gpt-4o-2024-05-13", DisplayName = "GPT-4o (2024-05-13)", InputPrice = 5.00m, OutputPrice = 15.00m, Category = "GPT" },
                new ModelInfo { Name = "gpt-4o-mini", DisplayName = "GPT-4o Mini", InputPrice = 0.15m, OutputPrice = 0.60m, Category = "GPT" },
                new ModelInfo { Name = "gpt-4o-mini-2024-07-18", DisplayName = "GPT-4o Mini (2024-07-18)", InputPrice = 0.15m, OutputPrice = 0.60m, Category = "GPT" },
                
                // GPT-4 Turbo 系列
                new ModelInfo { Name = "gpt-4-turbo", DisplayName = "GPT-4 Turbo", InputPrice = 10.00m, OutputPrice = 30.00m, Category = "GPT" },
                new ModelInfo { Name = "gpt-4-turbo-2024-04-09", DisplayName = "GPT-4 Turbo (2024-04-09)", InputPrice = 10.00m, OutputPrice = 30.00m, Category = "GPT" },
                
                // o1 & o3 系列
                new ModelInfo { Name = "o3-mini", DisplayName = "o3 Mini", InputPrice = 1.10m, OutputPrice = 4.40m, Category = "o1" },
                new ModelInfo { Name = "o3-mini-2025-01-31", DisplayName = "o3 Mini (2025-01-31)", InputPrice = 1.10m, OutputPrice = 4.40m, Category = "o1" },
                new ModelInfo { Name = "o1", DisplayName = "o1", InputPrice = 16.50m, OutputPrice = 66.00m, Category = "o1" },
                new ModelInfo { Name = "o1-mini", DisplayName = "o1 Mini", InputPrice = 3.00m, OutputPrice = 12.00m, Category = "o1" },
                
                // 嵌入模型
                new ModelInfo { Name = "text-embedding-ada-002", DisplayName = "Text Embedding Ada 002", InputPrice = 0.10m, OutputPrice = 0, Category = "Embedding" },
                new ModelInfo { Name = "text-embedding-3-small", DisplayName = "Text Embedding 3 Small", InputPrice = 0.02m, OutputPrice = 0, Category = "Embedding" },
                new ModelInfo { Name = "text-embedding-3-large", DisplayName = "Text Embedding 3 Large", InputPrice = 0.13m, OutputPrice = 0, Category = "Embedding" },
                
                // TTS 系列
                new ModelInfo { Name = "tts-1", DisplayName = "TTS 1", InputPrice = 15.00m, OutputPrice = 0, Category = "TTS" },
                new ModelInfo { Name = "tts-1-hd", DisplayName = "TTS 1 HD", InputPrice = 30.00m, OutputPrice = 0, Category = "TTS" },
                
                // Whisper 系列
                new ModelInfo { Name = "whisper-1", DisplayName = "Whisper 1", InputPrice = 0.006m, OutputPrice = 0, Category = "Audio" },
                
                // Gemini 系列
                new ModelInfo { Name = "gemini-2.5-flash", DisplayName = "Gemini 2.5 Flash", InputPrice = 0.30m, OutputPrice = 2.50m, Category = "Gemini" },
                new ModelInfo { Name = "gemini-2.5-flash-lite", DisplayName = "Gemini 2.5 Flash Lite", InputPrice = 0.10m, OutputPrice = 0.40m, Category = "Gemini" },
                new ModelInfo { Name = "gemini-2.5-pro", DisplayName = "Gemini 2.5 Pro", InputPrice = 1.25m, OutputPrice = 10.00m, Category = "Gemini" },
                new ModelInfo { Name = "gemini-2.5-flash-nothinking", DisplayName = "Gemini 2.5 Flash (No Thinking)", InputPrice = 0.30m, OutputPrice = 2.50m, Category = "Gemini" },
                new ModelInfo { Name = "gemini-2.0-flash", DisplayName = "Gemini 2.0 Flash", InputPrice = 0.10m, OutputPrice = 0.40m, Category = "Gemini" },
                
                // DeepSeek 系列
                new ModelInfo { Name = "deepseek-r1", DisplayName = "DeepSeek R1", InputPrice = 0.55m, OutputPrice = 2.48m, Category = "DeepSeek" },
                
                // Grok 系列
                new ModelInfo { Name = "grok-4", DisplayName = "Grok 4", InputPrice = 3.00m, OutputPrice = 15.00m, Category = "Grok" },
                new ModelInfo { Name = "grok-3-mini", DisplayName = "Grok 3 Mini", InputPrice = 0.30m, OutputPrice = 0.50m, Category = "Grok" },
                new ModelInfo { Name = "grok-3-reasoner-r", DisplayName = "Grok 3 Reasoner R", InputPrice = 3.00m, OutputPrice = 15.00m, Category = "Grok" },
                new ModelInfo { Name = "grok-3", DisplayName = "Grok 3", InputPrice = 3.00m, OutputPrice = 15.00m, Category = "Grok" },
            };
        }

        public static List<string> GetCategories()
        {
            return new List<string>
            {
                "全部",
                "Claude",
                "GPT",
                "o1",
                "Gemini",
                "DeepSeek",
                "Grok",
                "Embedding",
                "TTS",
                "Audio"
            };
        }

        /// <summary>
        /// 根据模型名称获取模型信息
        /// </summary>
        public static ModelInfo GetModelInfo(string modelName)
        {
            return GetAllModels().FirstOrDefault(m => m.Name == modelName);
        }
    }
}








