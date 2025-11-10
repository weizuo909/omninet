# 📚 Pandoc 高级导出功能使用说明

## 🎯 概述

OMNINET（万智天网）v3.5.3 版本引入了基于 **Pandoc** 的专业文档导出功能，支持将对话导出为真正的 **PDF、Word、PowerPoint** 原生格式文件，无需手动转换！

---

## ⚡ 快速开始

### 1️⃣ 安装 Pandoc（一次性设置）

#### Windows 用户（推荐）

**方法一：使用安装包（推荐）**

1. 访问 [Pandoc 官网](https://pandoc.org/installing.html)
2. 下载 Windows `.msi` 安装包
3. 双击安装，按默认选项即可
4. **重启本程序**，Pandoc 即可生效

**方法二：使用 Chocolatey**

```bash
choco install pandoc
```

**方法三：使用 Scoop**

```bash
scoop install pandoc
```

#### macOS 用户

```bash
brew install pandoc
```

#### Linux 用户

```bash
# Debian/Ubuntu
sudo apt-get install pandoc

# Fedora
sudo dnf install pandoc

# Arch Linux
sudo pacman -S pandoc
```

### 2️⃣ 验证安装

打开命令行（CMD 或 PowerShell），输入：

```bash
pandoc --version
```

如果显示版本信息，说明安装成功！

---

## 🎨 功能特性

### ✅ 支持的导出格式

| 格式 | 扩展名 | Pandoc 状态 | 说明 |
|------|--------|-------------|------|
| **PDF** | `.pdf` | ✨ **推荐** | 生成标准 PDF 文档，支持中文、代码高亮 |
| **Word** | `.docx` | ✨ **推荐** | 生成标准 DOCX 文档，可用 Word/WPS 编辑 |
| **PowerPoint** | `.pptx` | ✨ **推荐** | 生成标准 PPTX 演示文稿，可用 PPT/WPS 演示编辑 |
| **Markdown** | `.md` | ✅ 原生支持 | 保留原始 Markdown 格式 |
| **纯文本** | `.txt` | ✅ 原生支持 | 简洁的纯文本格式 |
| **HTML** | `.html` | ✅ 原生支持 | 精美的 HTML 网页格式 |

### 🆚 有 Pandoc vs 无 Pandoc

#### 安装 Pandoc 后

- ✅ 导出 **真正的 PDF** 文件（无需浏览器转换）
- ✅ 导出 **标准 DOCX** 文件（可直接在 Word 中编辑）
- ✅ 导出 **标准 PPTX** 文件（可直接在 PowerPoint 中编辑）
- ✅ 自动处理中文字体
- ✅ 代码块语法高亮
- ✅ 图片自动嵌入

#### 未安装 Pandoc

- ⚠️ 导出 HTML 文件，需手动转换为 PDF/Word/PPT
- ⚠️ 需要额外步骤（浏览器打印或 Word 打开后另存）
- ⚠️ 格式可能不完美

---

## 📖 使用指南

### 导出 PDF 文档

1. 选中要导出的对话（支持多选）
2. 点击"📥 导出"按钮
3. 选择"PDF 文档"
4. 点击确定
5. **如果已安装 Pandoc**：
   - ✨ 直接保存为 `.pdf` 文件
   - 可立即用 PDF 阅读器打开
6. **如果未安装 Pandoc**：
   - ⚠️ 程序会提示安装 Pandoc
   - 可选择"是"跳转到官网下载
   - 或选择"否"继续使用 HTML 回退方案

### 导出 Word 文档

1. 选中要导出的对话
2. 点击"📥 导出"按钮
3. 选择"Word 文档"
4. 点击确定
5. **如果已安装 Pandoc**：
   - ✨ 直接保存为 `.docx` 文件
   - 可用 Microsoft Word、WPS Office 等打开编辑
6. **如果未安装 Pandoc**：
   - ⚠️ 生成 HTML 文件
   - 需用 Word 打开后另存为 DOCX

### 导出 PowerPoint 演示文稿

1. 选中要导出的对话
2. 点击"📥 导出"按钮
3. 选择"PowerPoint 演示"
4. 点击确定
5. **如果已安装 Pandoc**：
   - ✨ 直接保存为 `.pptx` 文件
   - 可用 Microsoft PowerPoint、WPS 演示等打开编辑
6. **如果未安装 Pandoc**：
   - ⚠️ 生成 HTML 交互式演示
   - 在浏览器中打开，用方向键切换幻灯片

---

## 🔧 高级功能

### 自定义导出选项

在导出对话框中，您可以选择：

- **导出内容**：
  - ✅ AI 的回答
  - ✅ 我的问题
  - ✅ 对话中的图片

### 批量导出

支持 **Ctrl 多选** 或 **Shift 范围选择** 多个对话，一次性导出为单个文件。

### 图片处理

- **有 Pandoc**：图片自动嵌入到 PDF/Word/PPT 文档中
- **无 Pandoc**：图片转换为 Base64 嵌入 HTML

---

## ❓ 常见问题

### Q1: 为什么推荐安装 Pandoc？

**A**: Pandoc 是业界标准的文档转换工具，由专业团队维护：
- ✅ 开源免费
- ✅ 支持100+ 种文档格式
- ✅ 被全球数百万用户使用
- ✅ 导出质量远超其他方案

### Q2: Pandoc 安装后需要重启电脑吗？

**A**: 不需要！只需：
1. 安装 Pandoc
2. **重启本程序（OMNINET）**
3. 即可使用

### Q3: 导出 PDF 需要安装 LaTeX 吗？

**A**: 对于中文 PDF，Pandoc 需要 **XeLaTeX** 引擎（支持中文）。

**推荐安装 TeX Live（包含 XeLaTeX）：**

- **Windows**: 下载 [TeX Live](https://www.tug.org/texlive/) 或 [MiKTeX](https://miktex.org/)
- **macOS**: 下载 [MacTeX](https://www.tug.org/mactex/)
- **Linux**: `sudo apt-get install texlive-xetex`

**如果不想安装 LaTeX**：
- 可以导出为 HTML，然后用浏览器打印为 PDF
- 或者导出为 Word，然后用 Word 另存为 PDF

### Q4: 导出的 Word 文档可以编辑吗？

**A**: 完全可以！使用 Pandoc 导出的 DOCX 是标准的 Word 格式：
- ✅ 可用 Microsoft Word 编辑
- ✅ 可用 WPS Office 编辑
- ✅ 可用 LibreOffice 编辑
- ✅ 支持样式、表格、图片

### Q5: 导出失败怎么办？

**可能原因及解决方案：**

1. **Pandoc 未正确安装**
   - 解决：重新安装 Pandoc，确保添加到系统 PATH

2. **LaTeX 未安装（仅 PDF 导出需要）**
   - 解决：安装 TeX Live 或 MiKTeX
   - 或者导出为 Word/HTML 格式

3. **文件路径包含特殊字符**
   - 解决：保存到简单的路径（如桌面）

4. **对话内容过大**
   - 解决：分批导出，或导出为 Markdown/HTML

### Q6: 如何卸载 Pandoc？

**Windows**:
- 控制面板 → 程序和功能 → 找到 Pandoc → 卸载

**macOS**:
```bash
brew uninstall pandoc
```

**Linux**:
```bash
sudo apt-get remove pandoc  # Debian/Ubuntu
```

---

## 🎯 最佳实践

### 推荐导出流程

1. **日常记录**：导出为 **Markdown** 格式（纯文本，易于版本控制）
2. **分享阅读**：导出为 **PDF** 格式（通用性最好）
3. **进一步编辑**：导出为 **Word** 格式（可继续编辑）
4. **演示汇报**：导出为 **PowerPoint** 格式（专业演示）
5. **网页发布**：导出为 **HTML** 格式（精美网页）

### 文件管理建议

- 📁 **按项目分类**：为不同项目创建不同文件夹
- 📅 **日期命名**：文件名包含日期（如 `项目讨论_20251110.pdf`）
- 💾 **定期备份**：重要对话定期导出备份
- 🔗 **版本控制**：Markdown 格式可用 Git 管理

---

## 🚀 未来计划

我们正在开发以下功能：

- [ ] 自定义 PDF 样式模板
- [ ] 自定义 Word 样式模板
- [ ] 自定义 PowerPoint 主题
- [ ] 批量导出到文件夹
- [ ] 导出时自动压缩图片
- [ ] 支持更多格式（如 EPUB、RTF）

---

## 📞 技术支持

如果您在使用过程中遇到问题：

1. 查看本文档的"常见问题"部分
2. 检查 Pandoc 是否正确安装（运行 `pandoc --version`）
3. 尝试导出为不同格式（如改为导出 Markdown）
4. 查看程序错误提示信息

---

## 📄 许可与致谢

- **OMNINET（万智天网）**: © 2025, 版权所有
- **Pandoc**: © 2006-2023 John MacFarlane, GPL 许可
- **Markdown**: © 2004 John Gruber

---

**最后更新**: 2025-11-10  
**版本**: v3.5.3

