using System;
using System.Collections.Generic;
using System.ComponentModel;
using OMNINET.Helpers;

namespace OMNINET.Models
{
    /// <summary>
    /// 对话
    /// 
    /// ⭐⭐⭐ 核心设计原则（永不丢失 + 逐步摘要累积）：
    /// 
    /// 1. Messages 列表是 APPEND-ONLY 的，不允许删除历史消息
    ///    - 任何时刻，历史要么以「原文消息」保留，要么以「摘要」保留
    ///    - 二者之和覆盖从第 0 条到最新一条，中间不能有空洞
    /// 
    /// 2. GlobalSummary + GlobalSummaryUpToIndex 表示：
    ///    - [0..GlobalSummaryUpToIndex] 的所有消息已被压缩进 GlobalSummary
    ///    - [GlobalSummaryUpToIndex+1..最新] 的消息保持原文
    /// 
    /// 3. 发给 API 的上下文 = [系统提示词] + [GlobalSummary] + [尾部原文消息]
    ///    - 不会把已摘要的消息原文再次发送
    ///    - 保证语义完整，没有 Data Gap
    /// 
    /// 4. 磁盘存储与 API 发送分离：
    ///    - 磁盘上永远保存所有原始消息 + 摘要
    ///    - 发给 API 的只是压缩后的上下文
    /// </summary>
    public class Conversation : ViewModelBase
    {
        public string Id { get; set; }
        
        private string _title;
        /// <summary>
        /// 对话标题（支持属性通知，修改后UI会自动更新）
        /// </summary>
        public string Title
        {
            get => _title;
            set => SetProperty(ref _title, value);
        }
        
        public string GroupId { get; set; }
        
        /// <summary>
        /// 消息列表（APPEND-ONLY，不允许删除历史消息）
        /// 
        /// ⚠️ 重要：只能使用 Add() 方法追加消息，禁止使用：
        /// - RemoveRange() / RemoveAt() / Remove() 删除历史
        /// - Clear() 清空消息
        /// 
        /// 如需节省磁盘空间，应使用归档机制而非直接删除。
        /// </summary>
        public List<Message> Messages { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string ApiConfigId { get; set; }

        /// <summary>
        /// 累计输入 tokens（从 API 返回的真实数据）
        /// </summary>
        public int TotalPromptTokens { get; set; }

        /// <summary>
        /// 累计输出 tokens（从 API 返回的真实数据）
        /// </summary>
        public int TotalCompletionTokens { get; set; }

        /// <summary>
        /// 排序顺序（用于自定义拖拽排序）
        /// </summary>
        public int SortOrder { get; set; }

        private bool _isSelected;
        /// <summary>
        /// 是否被选中（用于多选导出）
        /// </summary>
        public bool IsSelected
        {
            get => _isSelected;
            set => SetProperty(ref _isSelected, value);
        }

        /// <summary>
        /// 待发送的输入内容（切换对话时保存，不持久化到文件）
        /// </summary>
        [Newtonsoft.Json.JsonIgnore]
        public string PendingInput { get; set; }

        #region 对话记忆与摘要系统字段

        /// <summary>
        /// 对话全局摘要，使用 gpt-5-nano 维护
        /// 表示：从开头到 GlobalSummaryUpToIndex 的所有内容的压缩摘要
        /// 
        /// 不变式：GlobalSummary 覆盖 [0..GlobalSummaryUpToIndex]
        /// </summary>
        public string GlobalSummary { get; set; }

        /// <summary>
        /// GlobalSummary 已覆盖的最后一条消息索引（Messages 的下标）
        /// 
        /// 取值范围：
        /// - -1：尚未有摘要，所有消息都是原文
        /// - 0..Messages.Count-1：已摘要到该索引
        /// 
        /// 不变式：GlobalSummaryUpToIndex < Messages.Count
        /// </summary>
        public int GlobalSummaryUpToIndex { get; set; }

        /// <summary>
        /// 是否启用对话摘要功能（可单独为每个对话设置）
        /// </summary>
        public bool EnableSummary { get; set; }

        /// <summary>
        /// 摘要最后更新时间
        /// </summary>
        public DateTime? SummaryUpdatedAt { get; set; }

        #endregion
        
        #region 数据完整性验证
        
        /// <summary>
        /// 验证对话数据的完整性（无 Data Gap）
        /// 
        /// 完整性定义：
        /// 1. 如果有摘要：[0..GlobalSummaryUpToIndex] 被摘要覆盖 + [GlobalSummaryUpToIndex+1..最新] 有原文
        /// 2. 如果无摘要：GlobalSummaryUpToIndex == -1，所有消息都是原文
        /// </summary>
        /// <returns>是否完整</returns>
        public bool ValidateDataIntegrity()
        {
            if (Messages == null || Messages.Count == 0)
            {
                // 空对话，认为完整
                return GlobalSummaryUpToIndex == -1;
            }
            
            int lastIndex = Messages.Count - 1;
            
            // 验证 GlobalSummaryUpToIndex 不越界
            if (GlobalSummaryUpToIndex >= Messages.Count)
            {
                System.Diagnostics.Debug.WriteLine($"❌ [Integrity] GlobalSummaryUpToIndex ({GlobalSummaryUpToIndex}) >= Messages.Count ({Messages.Count})");
                return false;
            }
            
            // 如果有摘要，必须有摘要文本
            if (GlobalSummaryUpToIndex >= 0 && string.IsNullOrWhiteSpace(GlobalSummary))
            {
                System.Diagnostics.Debug.WriteLine($"❌ [Integrity] GlobalSummaryUpToIndex ({GlobalSummaryUpToIndex}) >= 0 但 GlobalSummary 为空");
                return false;
            }
            
            // 验证尾部消息存在（摘要之后的消息）
            int tailStart = GlobalSummaryUpToIndex + 1;
            if (tailStart < Messages.Count)
            {
                // 检查尾部消息是否有内容（至少有一条非空）
                bool hasValidTailMessage = false;
                for (int i = tailStart; i < Messages.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(Messages[i]?.Content))
                    {
                        hasValidTailMessage = true;
                        break;
                    }
                }
                
                if (!hasValidTailMessage && Messages.Count > 0)
                {
                    System.Diagnostics.Debug.WriteLine($"⚠️ [Integrity] 尾部消息区间 [{tailStart}..{lastIndex}] 全为空消息");
                    // 这种情况可能发生在消息正在发送中，不算错误
                }
            }
            
            System.Diagnostics.Debug.WriteLine($"✅ [Integrity] 数据完整性验证通过: 消息数={Messages.Count}, 摘要覆盖到={GlobalSummaryUpToIndex}");
            return true;
        }
        
        /// <summary>
        /// 获取当前对话的记忆状态摘要（用于调试）
        /// </summary>
        public string GetMemoryStatusSummary()
        {
            int total = Messages?.Count ?? 0;
            int summarizedCount = GlobalSummaryUpToIndex + 1;
            int tailCount = total - summarizedCount;
            
            return $"总消息: {total}, 已摘要: {summarizedCount}, 尾部原文: {tailCount}, " +
                   $"摘要长度: {GlobalSummary?.Length ?? 0}";
        }
        
        #endregion

        public Conversation()
        {
            Id = Guid.NewGuid().ToString();
            Messages = new List<Message>();
            CreatedAt = DateTime.Now;
            UpdatedAt = DateTime.Now;
            Title = "新对话";
            TotalPromptTokens = 0;
            TotalCompletionTokens = 0;
            IsSelected = false;
            PendingInput = string.Empty;
            
            // 摘要系统初始化
            GlobalSummary = null;
            GlobalSummaryUpToIndex = -1;
            EnableSummary = true;
            SummaryUpdatedAt = null;
        }
    }

    /// <summary>
    /// 对话分组（支持属性通知和拖动排序）
    /// </summary>
    public class ConversationGroup : ViewModelBase
    {
        public string Id { get; set; }
        
        private string _name;
        /// <summary>
        /// 分组名称（支持属性通知，修改后UI会自动更新）
        /// </summary>
        public string Name
        {
            get => _name;
            set => SetProperty(ref _name, value);
        }
        
        public string Description { get; set; }
        public DateTime CreatedAt { get; set; }
        
        /// <summary>
        /// 排序顺序（用于拖拽排序）
        /// </summary>
        public int SortOrder { get; set; }

        public ConversationGroup()
        {
            Id = Guid.NewGuid().ToString();
            CreatedAt = DateTime.Now;
            SortOrder = 0;
        }
    }
}



