# 🔧 如何获取并配置内置 Pandoc

## 📦 快速指南（3分钟）

### 步骤 1：下载 Pandoc

访问 Pandoc GitHub 发布页：
```
https://github.com/jgm/pandoc/releases/latest
```

或直接下载最新版本：
```
https://github.com/jgm/pandoc/releases/download/3.8.2.1/pandoc-3.8.2.1-windows-x86_64.zip
```

### 步骤 2：解压缩

下载 `pandoc-3.8.2.1-windows-x86_64.zip` 后：
1. 右键 → 解压到文件夹
2. 找到 `pandoc-3.8.2.1/` 目录
3. 在里面找到 `pandoc.exe`（约 89 MB）

### 步骤 3：复制到本目录

将 `pandoc.exe` 复制到：
```
Tools\pandoc\pandoc.exe
```

**重要**：文件名必须是 `pandoc.exe`，不能改名！

### 步骤 4：验证

重新启动程序，导出功能会自动使用内置的 Pandoc，无需用户安装！

---

## ✅ 目录结构确认

正确的目录结构应该是：
```
Aipt-v3.5\
├── AiCallPlatform.exe
├── Tools\
│   └── pandoc\
│       ├── pandoc.exe          ← 约 89 MB
│       ├── README.txt
│       └── 如何获取pandoc.exe.md
└── （其他文件）
```

---

## 🔍 替代方法

### 方法A：从已安装的 Pandoc 复制

如果您或用户已经安装了 Pandoc：

**Windows 默认安装位置**：
```
C:\Users\您的用户名\AppData\Local\Pandoc\pandoc.exe
```

**Chocolatey 安装位置**：
```
C:\ProgramData\chocolatey\lib\pandoc\tools\pandoc.exe
```

### 方法B：使用 PowerShell 下载（自动化）

创建一个 `download_pandoc.ps1` 脚本：

```powershell
# 下载 Pandoc
$url = "https://github.com/jgm/pandoc/releases/download/3.8.2.1/pandoc-3.8.2.1-windows-x86_64.zip"
$output = "pandoc.zip"

Write-Host "正在下载 Pandoc..."
Invoke-WebRequest -Uri $url -OutFile $output

Write-Host "正在解压..."
Expand-Archive -Path $output -DestinationPath "temp" -Force

Write-Host "正在复制 pandoc.exe..."
Copy-Item "temp\pandoc-3.8.2.1\pandoc.exe" -Destination "Tools\pandoc\pandoc.exe"

Write-Host "清理临时文件..."
Remove-Item $output
Remove-Item "temp" -Recurse

Write-Host "✅ 完成！pandoc.exe 已配置到 Tools\pandoc\"
```

---

## ⚙️ 工作原理

程序会按以下顺序查找 Pandoc：

1. **内置版本**（优先）  
   检查：`Tools\pandoc\pandoc.exe`  
   ✅ 找到 → 使用内置版本

2. **系统版本**（回退）  
   检查：系统 PATH 环境变量  
   ✅ 找到 → 使用系统版本  
   ❌ 未找到 → 提示用户安装

---

## 💡 优势

### 对开发者
- ✅ 提供更好的开箱即用体验
- ✅ 减少用户支持成本
- ✅ 避免"Pandoc 未安装"的错误

### 对用户
- ✅ 无需单独安装 Pandoc
- ✅ 不需要配置环境变量
- ✅ 程序自带所需工具

---

## 📋 版本信息

- **推荐版本**: Pandoc 3.8.2.1
- **最低版本**: Pandoc 2.0+
- **文件大小**: 约 89 MB
- **平台**: Windows x86_64

---

## 🚫 .gitignore 配置

为了避免将大文件提交到 Git，添加以下到 `.gitignore`：

```gitignore
# 忽略内置的 Pandoc 可执行文件
Tools/pandoc/pandoc.exe
Tools/pandoc/*.dll
```

但保留配置文件：
```gitignore
# 保留说明文档
!Tools/pandoc/*.md
!Tools/pandoc/*.txt
```

---

## ❓ 常见问题

### Q1: 文件太大，能压缩吗？
**A**: 可以使用 UPX 压缩（可减小到约 30 MB）：
```bash
upx --best pandoc.exe
```

但注意：某些杀毒软件可能误报。

### Q2: 需要添加其他文件吗？
**A**: 只需要 `pandoc.exe`，不需要其他 DLL 或配置文件。

### Q3: 支持 Linux/macOS 吗？
**A**: 需要分别准备对应平台的二进制文件：
- Linux: `pandoc`（ELF 可执行文件）
- macOS: `pandoc`（Mach-O 可执行文件）

---

## 📞 获取帮助

- Pandoc 官网: https://pandoc.org
- Pandoc GitHub: https://github.com/jgm/pandoc
- 发布页面: https://github.com/jgm/pandoc/releases

---

**最后更新**: 2025-11-10  
**适用版本**: OMNINET v3.5.3+

