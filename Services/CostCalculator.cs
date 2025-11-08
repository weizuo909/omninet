using System;
using System.Collections.Generic;
using System.Linq;
using AiCallPlatform.Models;

namespace AiCallPlatform.Services
{
    /// <summary>
    /// 统一的计费引擎 - 实现多平台通用计费公式
    /// 
    /// 核心公式：
    /// cost_total = cost_text_in + cost_text_out + cost_img + cost_other
    /// 
    /// 其中：
    /// cost_text_in  = (T_in / 1M) × p_in
    /// cost_text_out = (T_out / 1M) × p_out
    /// cost_img      = (T_img / 1M) × p_img
    /// </summary>
    public class CostCalculator
    {
        private readonly ModelConfig _modelConfig;
        private readonly ITokenizer _tokenizer;

        public CostCalculator(ModelConfig modelConfig)
        {
            _modelConfig = modelConfig ?? throw new ArgumentNullException(nameof(modelConfig));
            _tokenizer = TokenizerFactory.GetTokenizer(modelConfig.TokenizerType);
        }

        /// <summary>
        /// 计算单次请求的完整费用
        /// </summary>
        public RequestCostResult CalculateRequestCost(
            List<Message> messages, 
            string responseText,
            List<MessageAttachment> imageAttachments = null)
        {
            var result = new RequestCostResult
            {
                ModelName = _modelConfig.ModelName,
                Timestamp = DateTime.Now
            };

            try
            {
                // 1. 计算文本输入tokens (T_in)
                result.InputTokens = _tokenizer.CountChatPromptTokens(messages);

                // 2. 计算文本输出tokens (T_out)
                result.OutputTokens = _tokenizer.CountTokens(responseText ?? string.Empty);

                // 3. 计算图片tokens (T_img)
                if (_modelConfig.SupportsImage && imageAttachments != null && imageAttachments.Count > 0)
                {
                    result.ImageTokens = CalculateImageTokens(imageAttachments);
                }

                // 4. 计算各部分费用
                result.InputCost = (result.InputTokens / 1000000m) * _modelConfig.PriceTextIn;
                result.OutputCost = (result.OutputTokens / 1000000m) * _modelConfig.PriceTextOut;
                result.ImageCost = (result.ImageTokens / 1000000m) * _modelConfig.PriceImage;

                // 5. 总费用
                result.TotalCost = result.InputCost + result.OutputCost + result.ImageCost;

                result.Success = true;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = ex.Message;
            }

            return result;
        }

        /// <summary>
        /// 计算累计费用（多次请求）
        /// </summary>
        public CumulativeCostResult CalculateCumulativeCost(List<RequestCostResult> requestResults)
        {
            var result = new CumulativeCostResult
            {
                ModelName = _modelConfig.ModelName,
                RequestCount = requestResults.Count
            };

            foreach (var req in requestResults.Where(r => r.Success))
            {
                result.TotalInputTokens += req.InputTokens;
                result.TotalOutputTokens += req.OutputTokens;
                result.TotalImageTokens += req.ImageTokens;
                
                result.TotalInputCost += req.InputCost;
                result.TotalOutputCost += req.OutputCost;
                result.TotalImageCost += req.ImageCost;
            }

            result.TotalCost = result.TotalInputCost + result.TotalOutputCost + result.TotalImageCost;
            return result;
        }

        /// <summary>
        /// 计算图片tokens总和
        /// T_img = Σ T_{i,k}^img
        /// </summary>
        private int CalculateImageTokens(List<MessageAttachment> attachments)
        {
            if (attachments == null || attachments.Count == 0)
                return 0;

            int totalTokens = 0;

            switch (_modelConfig.ImageMode)
            {
                case ImageProcessingMode.TileBased:
                    // 基于切块计算
                    foreach (var attachment in attachments)
                    {
                        if (attachment.Type == ContentType.Image)
                        {
                            // 实际应该获取图片的真实尺寸
                            // 这里简化为假设1024x1024
                            totalTokens += _tokenizer.CountImageTokens(1024, 1024, "high");
                        }
                    }
                    break;

                case ImageProcessingMode.Base64AsText:
                    // base64当作文本token计算
                    foreach (var attachment in attachments)
                    {
                        if (attachment.Type == ContentType.Image)
                        {
                            // base64字符串长度估算: fileSize * 4/3
                            long base64Length = attachment.FileSize * 4 / 3;
                            totalTokens += _tokenizer.CountTokens(new string('A', (int)base64Length));
                        }
                    }
                    break;

                case ImageProcessingMode.FlatPerImage:
                    // 固定每张图的tokens
                    totalTokens = attachments.Count(a => a.Type == ContentType.Image) * 1000; // 示例：每张1000 tokens
                    break;

                case ImageProcessingMode.NotSupported:
                default:
                    totalTokens = 0;
                    break;
            }

            return totalTokens;
        }
    }

    /// <summary>
    /// 单次请求的费用计算结果
    /// </summary>
    public class RequestCostResult
    {
        public string ModelName { get; set; }
        public DateTime Timestamp { get; set; }
        
        // Token数量
        public int InputTokens { get; set; }
        public int OutputTokens { get; set; }
        public int ImageTokens { get; set; }
        public int CachedTokens { get; set; }
        
        // 费用（美元）
        public decimal InputCost { get; set; }
        public decimal OutputCost { get; set; }
        public decimal ImageCost { get; set; }
        public decimal TotalCost { get; set; }
        
        // 状态
        public bool Success { get; set; }
        public string ErrorMessage { get; set; }

        /// <summary>
        /// 获取费用显示字符串
        /// </summary>
        public string GetDisplayString()
        {
            return $"📤 {InputTokens:N0}t  ·  📥 {OutputTokens:N0}t  ·  🚀 ${TotalCost:F8}".TrimEnd('0').TrimEnd('.');
        }
    }

    /// <summary>
    /// 累计费用计算结果
    /// </summary>
    public class CumulativeCostResult
    {
        public string ModelName { get; set; }
        public int RequestCount { get; set; }
        
        // 累计Token数量
        public int TotalInputTokens { get; set; }
        public int TotalOutputTokens { get; set; }
        public int TotalImageTokens { get; set; }
        
        // 累计费用（美元）
        public decimal TotalInputCost { get; set; }
        public decimal TotalOutputCost { get; set; }
        public decimal TotalImageCost { get; set; }
        public decimal TotalCost { get; set; }

        /// <summary>
        /// 获取详细显示字符串
        /// </summary>
        public string GetDetailString()
        {
            return $"共{RequestCount}次请求  ·  " +
                   $"输入{TotalInputTokens:N0}t(${TotalInputCost:F6})  ·  " +
                   $"输出{TotalOutputTokens:N0}t(${TotalOutputCost:F6})  ·  " +
                   $"总计${TotalCost:F6}";
        }
    }
}

