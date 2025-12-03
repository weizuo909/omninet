using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using OMNINET.Models;

namespace OMNINET.Services
{
    /// <summary>
    /// 对话存储服务 - 每个对话单独保存为JSON文件
    /// </summary>
    public class ConversationStorageService
    {
        private static readonly string ConversationsFolder;
        
        static ConversationStorageService()
        {
            // 获取对话存储目录
            ConversationsFolder = Path.Combine(DataService.GetDataFolderPath(), "Conversations");
            
            // 确保目录存在
            if (!Directory.Exists(ConversationsFolder))
            {
                Directory.CreateDirectory(ConversationsFolder);
                System.Diagnostics.Debug.WriteLine($"📁 创建对话存储目录: {ConversationsFolder}");
            }
        }
        
        /// <summary>
        /// 获取对话存储文件夹路径
        /// </summary>
        public static string GetConversationsFolder() => ConversationsFolder;
        
        /// <summary>
        /// 保存单个对话到JSON文件
        /// </summary>
        public static void SaveConversation(Conversation conversation)
        {
            if (conversation == null) return;
            
            try
            {
                var fileName = GetSafeFileName(conversation.Title, conversation.Id);
                var filePath = Path.Combine(ConversationsFolder, fileName + ".json");
                
                // 创建保存数据对象
                var saveData = new ConversationSaveData
                {
                    Id = conversation.Id,
                    Title = conversation.Title,
                    CreatedAt = conversation.CreatedAt,
                    UpdatedAt = DateTime.Now,
                    GroupId = conversation.GroupId,
                    SortOrder = conversation.SortOrder,  // ⭐ 保存排序顺序
                    Messages = conversation.Messages?.ToList() ?? new List<Message>()
                };
                
                var json = JsonConvert.SerializeObject(saveData, Formatting.Indented);
                File.WriteAllText(filePath, json);
                
                System.Diagnostics.Debug.WriteLine($"💾 对话已保存: {fileName}.json ({conversation.Messages.Count} 条消息)");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 保存对话失败: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 加载单个对话
        /// </summary>
        public static Conversation LoadConversation(string conversationId)
        {
            try
            {
                // 查找匹配ID的文件
                var files = Directory.GetFiles(ConversationsFolder, "*.json");
                foreach (var file in files)
                {
                    var json = File.ReadAllText(file);
                    var saveData = JsonConvert.DeserializeObject<ConversationSaveData>(json);
                    
                    if (saveData?.Id == conversationId)
                    {
                        return new Conversation
                        {
                            Id = saveData.Id,
                            Title = saveData.Title,
                            CreatedAt = saveData.CreatedAt,
                            GroupId = saveData.GroupId,
                            Messages = saveData.Messages ?? new List<Message>()
                        };
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 加载对话失败: {ex.Message}");
            }
            
            return null;
        }
        
        /// <summary>
        /// 删除对话文件
        /// </summary>
        public static void DeleteConversation(string conversationId, string title)
        {
            try
            {
                var fileName = GetSafeFileName(title, conversationId);
                var filePath = Path.Combine(ConversationsFolder, fileName + ".json");
                
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                    System.Diagnostics.Debug.WriteLine($"🗑️ 对话文件已删除: {fileName}.json");
                }
                else
                {
                    // 尝试按ID查找并删除
                    var files = Directory.GetFiles(ConversationsFolder, "*.json");
                    foreach (var file in files)
                    {
                        var json = File.ReadAllText(file);
                        var saveData = JsonConvert.DeserializeObject<ConversationSaveData>(json);
                        
                        if (saveData?.Id == conversationId)
                        {
                            File.Delete(file);
                            System.Diagnostics.Debug.WriteLine($"🗑️ 对话文件已删除: {Path.GetFileName(file)}");
                            break;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 删除对话文件失败: {ex.Message}");
            }
        }
        
        /// <summary>
        /// 获取安全的文件名（移除非法字符）
        /// </summary>
        private static string GetSafeFileName(string title, string id)
        {
            if (string.IsNullOrWhiteSpace(title))
            {
                title = "新对话";
            }
            
            // 移除文件名中的非法字符
            var invalidChars = Path.GetInvalidFileNameChars();
            var safeName = new string(title.Where(c => !invalidChars.Contains(c)).ToArray());
            
            // 限制文件名长度（保留空间给ID后缀）
            if (safeName.Length > 50)
            {
                safeName = safeName.Substring(0, 50);
            }
            
            // 添加ID后缀确保唯一性（取ID前8位）
            var idSuffix = id.Length > 8 ? id.Substring(0, 8) : id;
            
            return $"{safeName}_{idSuffix}";
        }
        
        /// <summary>
        /// 重命名对话文件（当标题改变时）
        /// </summary>
        public static void RenameConversation(string conversationId, string oldTitle, string newTitle)
        {
            try
            {
                var oldFileName = GetSafeFileName(oldTitle, conversationId);
                var newFileName = GetSafeFileName(newTitle, conversationId);
                
                var oldPath = Path.Combine(ConversationsFolder, oldFileName + ".json");
                var newPath = Path.Combine(ConversationsFolder, newFileName + ".json");
                
                if (File.Exists(oldPath) && oldPath != newPath)
                {
                    // 读取内容，更新标题，保存到新文件
                    var json = File.ReadAllText(oldPath);
                    var saveData = JsonConvert.DeserializeObject<ConversationSaveData>(json);
                    if (saveData != null)
                    {
                        saveData.Title = newTitle;
                        saveData.UpdatedAt = DateTime.Now;
                        
                        var newJson = JsonConvert.SerializeObject(saveData, Formatting.Indented);
                        File.WriteAllText(newPath, newJson);
                        
                        // 删除旧文件
                        File.Delete(oldPath);
                        
                        System.Diagnostics.Debug.WriteLine($"📝 对话文件已重命名: {oldFileName}.json -> {newFileName}.json");
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 重命名对话文件失败: {ex.Message}");
            }
        }
    }
    
    /// <summary>
    /// 对话保存数据结构
    /// </summary>
    public class ConversationSaveData
    {
        public string Id { get; set; }
        public string Title { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string GroupId { get; set; }
        public int SortOrder { get; set; }  // ⭐ 排序顺序
        public List<Message> Messages { get; set; }
    }
}

