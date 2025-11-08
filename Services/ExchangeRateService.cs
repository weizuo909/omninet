using System;
using System.Net.Http;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace AiCallPlatform.Services
{
    /// <summary>
    /// 汇率服务 - 实时获取USD->CNY汇率
    /// </summary>
    public class ExchangeRateService
    {
        private static readonly HttpClient _httpClient = new HttpClient();
        private static decimal _lastKnownRate = 7.2m; // 默认汇率备用值
        private static DateTime _lastUpdateTime = DateTime.MinValue;
        private static readonly TimeSpan _cacheExpiration = TimeSpan.FromHours(1); // 缓存1小时

        /// <summary>
        /// 获取USD->CNY汇率
        /// </summary>
        public static async Task<decimal> GetUSDToCNYRate()
        {
            // 如果缓存未过期，直接返回
            if (DateTime.Now - _lastUpdateTime < _cacheExpiration && _lastKnownRate > 0)
            {
                return _lastKnownRate;
            }

            try
            {
                // 方案1: 使用 exchangerate-api.com (免费、可靠)
                var rate = await TryExchangeRateAPI();
                if (rate > 0)
                {
                    _lastKnownRate = rate;
                    _lastUpdateTime = DateTime.Now;
                    System.Diagnostics.Debug.WriteLine($"✅ 汇率更新成功: 1 USD = {rate:F4} CNY");
                    return rate;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 方案1失败: {ex.Message}");
            }

            try
            {
                // 方案2: 使用 fixer.io 备用
                var rate = await TryFixerIO();
                if (rate > 0)
                {
                    _lastKnownRate = rate;
                    _lastUpdateTime = DateTime.Now;
                    System.Diagnostics.Debug.WriteLine($"✅ 汇率更新成功(备用): 1 USD = {rate:F4} CNY");
                    return rate;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 方案2失败: {ex.Message}");
            }

            // 所有方案失败，使用上次的汇率
            System.Diagnostics.Debug.WriteLine($"⚠️ 使用缓存汇率: 1 USD = {_lastKnownRate:F4} CNY");
            return _lastKnownRate;
        }

        /// <summary>
        /// 方案1: exchangerate-api.com
        /// </summary>
        private static async Task<decimal> TryExchangeRateAPI()
        {
            var url = "https://api.exchangerate-api.com/v4/latest/USD";
            var response = await _httpClient.GetStringAsync(url);
            var json = JObject.Parse(response);
            
            var rate = json["rates"]?["CNY"]?.Value<decimal>();
            return rate ?? 0m;
        }

        /// <summary>
        /// 方案2: fixer.io（备用）
        /// </summary>
        private static async Task<decimal> TryFixerIO()
        {
            // 使用免费的API端点
            var url = "https://api.frankfurter.app/latest?from=USD&to=CNY";
            var response = await _httpClient.GetStringAsync(url);
            var json = JObject.Parse(response);
            
            var rate = json["rates"]?["CNY"]?.Value<decimal>();
            return rate ?? 0m;
        }

        /// <summary>
        /// 将美元转换为人民币
        /// </summary>
        public static async Task<decimal> ConvertUSDToCNY(decimal usdAmount)
        {
            var rate = await GetUSDToCNYRate();
            return usdAmount * rate;
        }

        /// <summary>
        /// 获取格式化的人民币字符串（带千分号）
        /// </summary>
        public static async Task<string> FormatAsCNY(decimal usdAmount)
        {
            var cnyAmount = await ConvertUSDToCNY(usdAmount);
            return $"¥{cnyAmount:N2}元"; // N2 自动添加千分号和2位小数
        }

        /// <summary>
        /// 同步版本（用于UI绑定）
        /// </summary>
        public static string FormatAsCNYSync(decimal usdAmount)
        {
            var cnyAmount = usdAmount * _lastKnownRate;
            return $"¥{cnyAmount:N2}元  ·  汇率 {_lastKnownRate:F4}";
        }
    }
}

