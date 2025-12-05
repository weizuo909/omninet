using System;
using System.Collections.Generic;
using System.ComponentModel;
using Newtonsoft.Json;

namespace OMNINET.Models
{
    /// <summary>
    /// Metaso 专题配置
    /// </summary>
    public class MetasoTopic : INotifyPropertyChanged
    {
        private string _id;
        private string _name;
        private string _description;
        private string _topicId;
        private string _dirRootId;
        private int _fileCount;
        private DateTime _createdAt;
        private DateTime _updatedAt;
        private List<MetasoTopicFile> _files;

        /// <summary>
        /// 唯一标识（本地生成）
        /// </summary>
        public string Id
        {
            get => _id;
            set { _id = value; OnPropertyChanged(nameof(Id)); }
        }

        /// <summary>
        /// 专题名称
        /// </summary>
        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(nameof(Name)); OnPropertyChanged(nameof(DisplayName)); }
        }

        /// <summary>
        /// 专题描述
        /// </summary>
        public string Description
        {
            get => _description;
            set { _description = value; OnPropertyChanged(nameof(Description)); }
        }

        /// <summary>
        /// Metaso 专题 ID（用于搜索 searchTopicId）
        /// </summary>
        public string TopicId
        {
            get => _topicId;
            set { _topicId = value; OnPropertyChanged(nameof(TopicId)); }
        }

        /// <summary>
        /// Metaso 目录根 ID（用于文件上传 dirRootId）
        /// </summary>
        public string DirRootId
        {
            get => _dirRootId;
            set { _dirRootId = value; OnPropertyChanged(nameof(DirRootId)); }
        }

        /// <summary>
        /// 文件数量
        /// </summary>
        public int FileCount
        {
            get => _fileCount;
            set { _fileCount = value; OnPropertyChanged(nameof(FileCount)); OnPropertyChanged(nameof(FileCountText)); }
        }

        /// <summary>
        /// 创建时间
        /// </summary>
        public DateTime CreatedAt
        {
            get => _createdAt;
            set { _createdAt = value; OnPropertyChanged(nameof(CreatedAt)); }
        }

        /// <summary>
        /// 更新时间
        /// </summary>
        public DateTime UpdatedAt
        {
            get => _updatedAt;
            set { _updatedAt = value; OnPropertyChanged(nameof(UpdatedAt)); }
        }

        /// <summary>
        /// 排序顺序
        /// </summary>
        public int SortOrder { get; set; }

        /// <summary>
        /// 文件列表（本地缓存）
        /// </summary>
        public List<MetasoTopicFile> Files
        {
            get => _files ?? (_files = new List<MetasoTopicFile>());
            set { _files = value; OnPropertyChanged(nameof(Files)); }
        }

        /// <summary>
        /// 显示名称
        /// </summary>
        [JsonIgnore]
        public string DisplayName => string.IsNullOrEmpty(Name) ? "未命名专题" : Name;

        /// <summary>
        /// 文件数量显示文本
        /// </summary>
        [JsonIgnore]
        public string FileCountText => $"{FileCount} 个文件";

        /// <summary>
        /// 专题图标
        /// </summary>
        [JsonIgnore]
        public string Icon => "📚";

        public MetasoTopic()
        {
            Id = Guid.NewGuid().ToString();
            Name = "新专题";
            Description = "";
            TopicId = "";
            DirRootId = "";
            FileCount = 0;
            CreatedAt = DateTime.Now;
            UpdatedAt = DateTime.Now;
            SortOrder = 0;
            Files = new List<MetasoTopicFile>();
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    /// <summary>
    /// 专题库文件信息（用于显示）
    /// </summary>
    public class MetasoTopicFile : INotifyPropertyChanged
    {
        private string _id;
        private string _fileName;
        private string _contentType;
        private long _size;
        private int _progress;
        private DateTime? _createTime;

        public string Id
        {
            get => _id;
            set { _id = value; OnPropertyChanged(nameof(Id)); }
        }

        public string FileName
        {
            get => _fileName;
            set { _fileName = value; OnPropertyChanged(nameof(FileName)); OnPropertyChanged(nameof(FileIcon)); }
        }

        public string ContentType
        {
            get => _contentType;
            set { _contentType = value; OnPropertyChanged(nameof(ContentType)); }
        }

        public long Size
        {
            get => _size;
            set { _size = value; OnPropertyChanged(nameof(Size)); OnPropertyChanged(nameof(SizeText)); }
        }

        public int Progress
        {
            get => _progress;
            set
            {
                _progress = value;
                OnPropertyChanged(nameof(Progress));
                OnPropertyChanged(nameof(IsProcessing));
                OnPropertyChanged(nameof(IsComplete));
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(StatusColor));
            }
        }

        public DateTime? CreateTime
        {
            get => _createTime;
            set { _createTime = value; OnPropertyChanged(nameof(CreateTime)); }
        }

        /// <summary>
        /// 文件图标
        /// </summary>
        [JsonIgnore]
        public string FileIcon
        {
            get
            {
                if (string.IsNullOrEmpty(FileName)) return "📄";

                var ext = System.IO.Path.GetExtension(FileName)?.ToLower();
                switch (ext)
                {
                    case ".pdf": return "📕";
                    case ".doc":
                    case ".docx": return "📘";
                    case ".xls":
                    case ".xlsx": return "📗";
                    case ".ppt":
                    case ".pptx": return "📙";
                    case ".txt": return "📄";
                    case ".md": return "📝";
                    case ".jpg":
                    case ".jpeg":
                    case ".png":
                    case ".gif": return "🖼️";
                    case ".zip":
                    case ".rar":
                    case ".7z": return "📦";
                    default: return "📄";
                }
            }
        }

        /// <summary>
        /// 文件大小文本
        /// </summary>
        [JsonIgnore]
        public string SizeText
        {
            get
            {
                if (Size < 1024)
                    return $"{Size} B";
                else if (Size < 1024 * 1024)
                    return $"{Size / 1024.0:F1} KB";
                else
                    return $"{Size / (1024.0 * 1024):F1} MB";
            }
        }

        /// <summary>
        /// 是否正在处理
        /// </summary>
        [JsonIgnore]
        public bool IsProcessing => Progress > 0 && Progress < 100;

        /// <summary>
        /// 是否未在处理中（完成或等待）
        /// </summary>
        [JsonIgnore]
        public bool IsNotProcessing => !IsProcessing;

        /// <summary>
        /// 是否已完成
        /// </summary>
        [JsonIgnore]
        public bool IsComplete => Progress >= 100;

        /// <summary>
        /// 文件类型文本
        /// </summary>
        [JsonIgnore]
        public string FileTypeText
        {
            get
            {
                if (string.IsNullOrEmpty(FileName)) return "文件";
                var ext = System.IO.Path.GetExtension(FileName)?.ToUpper().TrimStart('.');
                return string.IsNullOrEmpty(ext) ? "文件" : ext;
            }
        }

        /// <summary>
        /// 进度文本
        /// </summary>
        [JsonIgnore]
        public string ProgressText => $"处理中 {Progress}%";

        /// <summary>
        /// 状态角标
        /// </summary>
        [JsonIgnore]
        public string StatusBadge
        {
            get
            {
                if (Progress >= 100) return "✓";
                if (Progress > 0) return $"{Progress}";
                return "…";
            }
        }

        /// <summary>
        /// 状态角标背景
        /// </summary>
        [JsonIgnore]
        public System.Windows.Media.Brush StatusBadgeBackground
        {
            get
            {
                if (Progress >= 100) return new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(16, 185, 129)); // 绿色
                if (Progress > 0) return new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(59, 130, 246)); // 蓝色
                return new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(156, 163, 175)); // 灰色
            }
        }

        /// <summary>
        /// 状态显示文本
        /// </summary>
        [JsonIgnore]
        public string StatusDisplayText
        {
            get
            {
                if (Progress >= 100) return "✅ 已就绪";
                return "⏳ 等待处理";
            }
        }

        /// <summary>
        /// 状态颜色
        /// </summary>
        [JsonIgnore]
        public System.Windows.Media.Brush StatusColor
        {
            get
            {
                if (Progress >= 100) return new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(16, 185, 129));
                return new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(156, 163, 175));
            }
        }

        /// <summary>
        /// 工具提示文本
        /// </summary>
        [JsonIgnore]
        public string TooltipText
        {
            get
            {
                var status = Progress >= 100 ? "已就绪" : (Progress > 0 ? $"处理中 {Progress}%" : "等待处理");
                return $"{FileName}\n类型: {FileTypeText}\n大小: {SizeText}\n状态: {status}\nID: {Id}";
            }
        }

        /// <summary>
        /// 状态文本（兼容旧代码）
        /// </summary>
        [JsonIgnore]
        public string StatusText
        {
            get
            {
                if (Progress >= 100) return "✅";
                if (Progress == 0) return "⏳";
                return $"{Progress}%";
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}



