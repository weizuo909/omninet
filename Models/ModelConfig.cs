using System;

namespace AiCallPlatform.Models
{
    /// <summary>
    /// 图片处理模式
    /// </summary>
    public enum ImageProcessingMode
    {
        /// <summary>
        /// 不支持图片
        /// </summary>
        NotSupported,
        
        /// <summary>
        /// 使用切块(tile)模式计算
        /// </summary>
        TileBased,
        
        /// <summary>
        /// 将base64当作文本token计算
        /// </summary>
        Base64AsText,
        
        /// <summary>
        /// 按分辨率档位固定计费
        /// </summary>
        FlatPerImage
    }

    /// <summary>
    /// 图片计费规则配置
    /// </summary>
    public class ImageTokenRule
    {
        /// <summary>
        /// 最大宽度限制
        /// </summary>
        public int MaxWidth { get; set; }
        
        /// <summary>
        /// 最大高度限制
        /// </summary>
        public int MaxHeight { get; set; }
        
        /// <summary>
        /// Tile宽度 (a_m)
        /// </summary>
        public int TileWidth { get; set; }
        
        /// <summary>
        /// Tile高度 (b_m)
        /// </summary>
        public int TileHeight { get; set; }
        
        /// <summary>
        /// 每个tile的token数 (c_m)
        /// </summary>
        public int TokensPerTile { get; set; }
        
        /// <summary>
        /// 基础token数（某些模型有固定基础开销）
        /// </summary>
        public int BaseTokens { get; set; }

        public ImageTokenRule()
        {
            // OpenAI默认规则
            MaxWidth = 2048;
            MaxHeight = 2048;
            TileWidth = 512;
            TileHeight = 512;
            TokensPerTile = 170;
            BaseTokens = 85;
        }
    }

    /// <summary>
    /// 模型完整配置 - 统一管理所有平台所有模型
    /// </summary>
    public class ModelConfig
    {
        /// <summary>
        /// 厂商/平台名称
        /// </summary>
        public string Provider { get; set; }
        
        /// <summary>
        /// 模型名称（唯一标识）
        /// </summary>
        public string ModelName { get; set; }
        
        /// <summary>
        /// 显示名称
        /// </summary>
        public string DisplayName { get; set; }
        
        /// <summary>
        /// Tokenizer类型
        /// </summary>
        public string TokenizerType { get; set; }
        
        /// <summary>
        /// 文本输入单价 ($/1M tokens)
        /// p_m^{text,in}
        /// </summary>
        public decimal PriceTextIn { get; set; }
        
        /// <summary>
        /// 文本输出单价 ($/1M tokens)
        /// p_m^{text,out}
        /// </summary>
        public decimal PriceTextOut { get; set; }
        
        /// <summary>
        /// 图片单价 ($/1M image tokens)
        /// p_m^{img}
        /// </summary>
        public decimal PriceImage { get; set; }
        
        /// <summary>
        /// 缓存输入单价（如果支持）
        /// </summary>
        public decimal PriceCachedIn { get; set; }
        
        /// <summary>
        /// 是否支持图片
        /// </summary>
        public bool SupportsImage { get; set; }
        
        /// <summary>
        /// 图片处理模式
        /// </summary>
        public ImageProcessingMode ImageMode { get; set; }
        
        /// <summary>
        /// 图片token规则
        /// </summary>
        public ImageTokenRule ImageRule { get; set; }
        
        /// <summary>
        /// 是否支持音频
        /// </summary>
        public bool SupportsAudio { get; set; }
        
        /// <summary>
        /// 模型分类
        /// </summary>
        public string Category { get; set; }
        
        /// <summary>
        /// 计费模式：per_request 或 per_sum
        /// </summary>
        public string RoundingMode { get; set; }

        public ModelConfig()
        {
            TokenizerType = "openai-gpt";
            ImageMode = ImageProcessingMode.NotSupported;
            SupportsImage = false;
            SupportsAudio = false;
            RoundingMode = "per_sum";
            ImageRule = new ImageTokenRule();
        }

        /// <summary>
        /// 获取价格显示字符串
        /// </summary>
        public string GetPriceDisplay()
        {
            return $"💰 ${PriceTextIn:F2} / ${PriceTextOut:F2} 每百万tokens";
        }

        /// <summary>
        /// 计算单次请求的文本费用
        /// cost_m^{text} = (T_in / 1M) * p_in + (T_out / 1M) * p_out
        /// </summary>
        public decimal CalculateTextCost(int inputTokens, int outputTokens, int cachedTokens = 0)
        {
            decimal inputCost = (inputTokens / 1000000m) * PriceTextIn;
            decimal outputCost = (outputTokens / 1000000m) * PriceTextOut;
            decimal cachedCost = (cachedTokens / 1000000m) * PriceCachedIn;
            
            return inputCost + outputCost + cachedCost;
        }

        /// <summary>
        /// 计算图片费用
        /// cost_m^{img} = (T_img / 1M) * p_img
        /// </summary>
        public decimal CalculateImageCost(int imageTokens)
        {
            if (!SupportsImage || imageTokens == 0)
                return 0m;
            
            return (imageTokens / 1000000m) * PriceImage;
        }

        /// <summary>
        /// 计算总费用
        /// </summary>
        public decimal CalculateTotalCost(int inputTokens, int outputTokens, int imageTokens = 0, int cachedTokens = 0)
        {
            decimal textCost = CalculateTextCost(inputTokens, outputTokens, cachedTokens);
            decimal imgCost = CalculateImageCost(imageTokens);
            
            return textCost + imgCost;
        }
    }
}

