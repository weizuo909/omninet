using System.Collections.Generic;
using System.Linq;
using AiCallPlatform.Models;

namespace AiCallPlatform.Services
{
    /// <summary>
    /// 模型配置仓库 - 统一管理所有平台所有模型的配置
    /// 这是"配置表"的核心实现
    /// </summary>
    public static class ModelConfigRepository
    {
        private static readonly List<ModelConfig> _allConfigs = new List<ModelConfig>();
        private static readonly Dictionary<string, ModelConfig> _configByName = new Dictionary<string, ModelConfig>();

        static ModelConfigRepository()
        {
            InitializeConfigs();
        }

        /// <summary>
        /// 初始化所有模型配置
        /// </summary>
        private static void InitializeConfigs()
        {
            _allConfigs.Clear();
            _configByName.Clear();

            // ===== Claude 4 系列 =====
            AddConfig(new ModelConfig
            {
                Provider = "Anthropic",
                ModelName = "claude-sonnet-4-5",
                DisplayName = "Claude Sonnet 4.5",
                TokenizerType = "anthropic-cl-4",
                PriceTextIn = 3.00m,
                PriceTextOut = 15.00m,
                PriceImage = 4.80m,
                SupportsImage = true,
                ImageMode = ImageProcessingMode.TileBased,
                Category = "Claude"
            });

            AddConfig(new ModelConfig
            {
                Provider = "Anthropic",
                ModelName = "claude-haiku-4-5-20251001",
                DisplayName = "Claude Haiku 4.5",
                TokenizerType = "anthropic-cl-4",
                PriceTextIn = 1.00m,
                PriceTextOut = 5.00m,
                PriceImage = 1.60m,
                SupportsImage = true,
                ImageMode = ImageProcessingMode.TileBased,
                Category = "Claude"
            });

            AddConfig(new ModelConfig
            {
                Provider = "Anthropic",
                ModelName = "claude-opus-4-1-20250805",
                DisplayName = "Claude Opus 4.1",
                TokenizerType = "anthropic-cl-4",
                PriceTextIn = 15.00m,
                PriceTextOut = 75.00m,
                PriceImage = 24.00m,
                SupportsImage = true,
                ImageMode = ImageProcessingMode.TileBased,
                Category = "Claude"
            });

            // ===== GPT-5 系列 =====
            AddConfig(new ModelConfig
            {
                Provider = "OpenAI",
                ModelName = "gpt-5-chat",
                DisplayName = "GPT-5 Chat",
                TokenizerType = "openai-gpt",
                PriceTextIn = 1.25m,
                PriceTextOut = 10.00m,
                PriceImage = 1.28m,
                SupportsImage = true,
                ImageMode = ImageProcessingMode.TileBased,
                Category = "GPT"
            });

            AddConfig(new ModelConfig
            {
                Provider = "OpenAI",
                ModelName = "gpt-5-mini",
                DisplayName = "GPT-5 Mini",
                TokenizerType = "openai-gpt",
                PriceTextIn = 0.25m,
                PriceTextOut = 2.00m,
                PriceImage = 0.26m,
                SupportsImage = true,
                ImageMode = ImageProcessingMode.TileBased,
                Category = "GPT"
            });

            AddConfig(new ModelConfig
            {
                Provider = "OpenAI",
                ModelName = "gpt-5-nano",
                DisplayName = "GPT-5 Nano",
                TokenizerType = "openai-gpt",
                PriceTextIn = 0.05m,
                PriceTextOut = 0.40m,
                PriceImage = 0.05m,
                SupportsImage = true,
                ImageMode = ImageProcessingMode.TileBased,
                Category = "GPT"
            });

            // ===== GPT-4.1 系列 =====
            AddConfig(new ModelConfig
            {
                Provider = "OpenAI",
                ModelName = "gpt-4.1",
                DisplayName = "GPT-4.1",
                TokenizerType = "openai-gpt",
                PriceTextIn = 2.00m,
                PriceTextOut = 8.00m,
                PriceImage = 1.02m,
                SupportsImage = true,
                ImageMode = ImageProcessingMode.TileBased,
                Category = "GPT"
            });

            AddConfig(new ModelConfig
            {
                Provider = "OpenAI",
                ModelName = "gpt-4.1-mini",
                DisplayName = "GPT-4.1 Mini",
                TokenizerType = "openai-gpt",
                PriceTextIn = 0.40m,
                PriceTextOut = 1.60m,
                PriceImage = 0.20m,
                SupportsImage = true,
                ImageMode = ImageProcessingMode.TileBased,
                Category = "GPT"
            });

            // ===== GPT-4o 系列 =====
            AddConfig(new ModelConfig
            {
                Provider = "OpenAI",
                ModelName = "gpt-4o",
                DisplayName = "GPT-4o",
                TokenizerType = "openai-gpt",
                PriceTextIn = 2.50m,
                PriceTextOut = 10.00m,
                PriceImage = 1.28m,
                SupportsImage = true,
                ImageMode = ImageProcessingMode.TileBased,
                Category = "GPT"
            });

            AddConfig(new ModelConfig
            {
                Provider = "OpenAI",
                ModelName = "gpt-4o-mini",
                DisplayName = "GPT-4o Mini",
                TokenizerType = "openai-gpt",
                PriceTextIn = 0.15m,
                PriceTextOut = 0.60m,
                PriceImage = 0.08m,
                SupportsImage = true,
                ImageMode = ImageProcessingMode.TileBased,
                Category = "GPT"
            });

            // ===== o1 & o3 系列 =====
            AddConfig(new ModelConfig
            {
                Provider = "OpenAI",
                ModelName = "o3-mini",
                DisplayName = "o3 Mini",
                TokenizerType = "openai-gpt",
                PriceTextIn = 1.10m,
                PriceTextOut = 4.40m,
                SupportsImage = false,
                Category = "o1"
            });

            AddConfig(new ModelConfig
            {
                Provider = "OpenAI",
                ModelName = "o1",
                DisplayName = "o1",
                TokenizerType = "openai-gpt",
                PriceTextIn = 16.50m,
                PriceTextOut = 66.00m,
                SupportsImage = false,
                Category = "o1"
            });

            AddConfig(new ModelConfig
            {
                Provider = "OpenAI",
                ModelName = "o1-mini",
                DisplayName = "o1 Mini",
                TokenizerType = "openai-gpt",
                PriceTextIn = 3.00m,
                PriceTextOut = 12.00m,
                SupportsImage = false,
                Category = "o1"
            });

            // ===== Gemini 系列 =====
            AddConfig(new ModelConfig
            {
                Provider = "Google",
                ModelName = "gemini-2.5-flash",
                DisplayName = "Gemini 2.5 Flash",
                TokenizerType = "gemini",
                PriceTextIn = 0.30m,
                PriceTextOut = 2.50m,
                PriceImage = 0.26m,
                SupportsImage = true,
                ImageMode = ImageProcessingMode.FlatPerImage,
                Category = "Gemini"
            });

            AddConfig(new ModelConfig
            {
                Provider = "Google",
                ModelName = "gemini-2.5-pro",
                DisplayName = "Gemini 2.5 Pro",
                TokenizerType = "gemini",
                PriceTextIn = 1.25m,
                PriceTextOut = 10.00m,
                PriceImage = 1.06m,
                SupportsImage = true,
                ImageMode = ImageProcessingMode.FlatPerImage,
                Category = "Gemini"
            });

            AddConfig(new ModelConfig
            {
                Provider = "Google",
                ModelName = "gemini-2.0-flash",
                DisplayName = "Gemini 2.0 Flash",
                TokenizerType = "gemini",
                PriceTextIn = 0.10m,
                PriceTextOut = 0.40m,
                PriceImage = 0.09m,
                SupportsImage = true,
                ImageMode = ImageProcessingMode.FlatPerImage,
                Category = "Gemini"
            });

            // ===== DeepSeek 系列 =====
            AddConfig(new ModelConfig
            {
                Provider = "DeepSeek",
                ModelName = "deepseek-r1",
                DisplayName = "DeepSeek R1",
                TokenizerType = "deepseek",
                PriceTextIn = 0.55m,
                PriceTextOut = 2.48m,
                SupportsImage = false,
                Category = "DeepSeek"
            });

            // ===== Grok 系列 =====
            AddConfig(new ModelConfig
            {
                Provider = "xAI",
                ModelName = "grok-4",
                DisplayName = "Grok 4",
                TokenizerType = "grok",
                PriceTextIn = 3.00m,
                PriceTextOut = 15.00m,
                PriceImage = 3.00m,
                SupportsImage = true,
                ImageMode = ImageProcessingMode.TileBased,
                Category = "Grok"
            });

            AddConfig(new ModelConfig
            {
                Provider = "xAI",
                ModelName = "grok-3-mini",
                DisplayName = "Grok 3 Mini",
                TokenizerType = "grok",
                PriceTextIn = 0.30m,
                PriceTextOut = 0.50m,
                SupportsImage = false,
                Category = "Grok"
            });
        }

        private static void AddConfig(ModelConfig config)
        {
            _allConfigs.Add(config);
            _configByName[config.ModelName] = config;
        }

        /// <summary>
        /// 根据模型名称获取配置
        /// </summary>
        public static ModelConfig GetConfig(string modelName)
        {
            if (string.IsNullOrEmpty(modelName))
                return null;

            return _configByName.ContainsKey(modelName) ? _configByName[modelName] : null;
        }

        /// <summary>
        /// 获取所有模型配置
        /// </summary>
        public static List<ModelConfig> GetAllConfigs()
        {
            return new List<ModelConfig>(_allConfigs);
        }

        /// <summary>
        /// 根据厂商筛选
        /// </summary>
        public static List<ModelConfig> GetConfigsByProvider(string provider)
        {
            return _allConfigs.Where(c => c.Provider == provider).ToList();
        }

        /// <summary>
        /// 根据分类筛选
        /// </summary>
        public static List<ModelConfig> GetConfigsByCategory(string category)
        {
            return _allConfigs.Where(c => c.Category == category).ToList();
        }

        /// <summary>
        /// 获取所有支持图片的模型
        /// </summary>
        public static List<ModelConfig> GetImageSupportedConfigs()
        {
            return _allConfigs.Where(c => c.SupportsImage).ToList();
        }
        
        /// <summary>
        /// ⭐ 获取所有模型（用于UI显示）- 从ModelLibrary获取
        /// </summary>
        public static List<ModelInfo> GetAllModels()
        {
            return ModelLibrary.GetAllModels();
        }
        
        /// <summary>
        /// ⭐ 保存模型列表（持久化到文件）
        /// </summary>
        public static void SaveModels(List<ModelInfo> models)
        {
            ModelLibrary.SaveModels(models);
            System.Diagnostics.Debug.WriteLine($"✅ 已保存 {models.Count} 个模型（通过ModelLibrary持久化）");
        }
    }
}

