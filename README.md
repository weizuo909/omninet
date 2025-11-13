# OMNINET（万智天网） v3.5.5

一个功能强大、界面美观的现代化 AI 对话平台，支持 80+ AI 模型。

![Version](https://img.shields.io/badge/version-3.5.5-blue)
![.NET](https://img.shields.io/badge/.NET-4.7.2-purple)
![License](https://img.shields.io/badge/license-MIT-green)

## ✨ 主要特性

### 🤖 多模型支持
- **GPT系列**：GPT-4o, GPT-4o-mini, GPT-5等
- **Claude系列**：Claude 4, Claude 3.7 Sonnet等
- **Gemini系列**：Gemini 2.5 Pro等
- **其他模型**：DeepSeek, Grok等
- 支持80+个主流AI模型

### 💬 智能对话
- 流式响应显示（ChatGPT级体验）
- 多轮对话上下文支持
- 实时费用计算
- 自动滚动跟随

### 📷 多模态支持
- 图片上传和分析
- 支持JPG、PNG、GIF、WebP
- 拖放和粘贴支持
- 图片预览功能

### 📄 专业导出
- **PDF**：精美封面、自动目录、页眉页脚
- **Word**：可编辑docx格式
- **PowerPoint**：演示文稿pptx格式
- **Markdown/HTML**：多种格式支持

### 🎨 现代化界面
- 无边框窗口设计
- 明亮/暗夜主题切换
- 可折叠侧边栏
- 响应式布局

### ⌨️ 便捷功能
- 全局热键（Alt+Space）
- 系统托盘支持
- 快捷短语
- 对话分组管理

## 🚀 快速开始

### 1. 启动程序
双击 `AiCallPlatform.exe` 或使用快捷方式启动

### 2. 配置API
1. 点击右上角 ⚙️ 设置
2. 选择一个API配置
3. 填入你的API密钥
4. 点击"保存配置"

推荐配置：
```
Base URL: https://api.gptsapi.net/v1
模型: gpt-4o
```

### 3. 开始对话
在输入框输入问题，按 `Ctrl+Enter` 发送

## 📖 使用说明

详细使用说明请查看：`OMNINET使用说明.txt`

### 常用快捷键
- `Ctrl+Enter` - 发送消息
- `Ctrl+N` - 新建对话
- `Alt+Space` - 全局唤起窗口
- `Ctrl+/` - 显示快捷键列表

### PDF导出
首次使用PDF导出会自动下载Chrome引擎（约150MB），只需下载一次。

## 🛠️ 技术栈

- **框架**: WPF (.NET Framework 4.7.2)
- **语言**: C# 8.0
- **核心依赖**:
  - Newtonsoft.Json 13.0.4
  - Markdig 0.43.0
  - PuppeteerSharp 20.2.4

## 📂 项目结构

```
AiCallPlatform/
├── Models/              # 数据模型
├── ViewModels/          # 视图模型
├── Views/               # 视图窗口
├── Services/            # 服务层
├── Helpers/             # 辅助类
├── Converters/          # 值转换器
└── Tools/               # 工具（Pandoc等）
```

## 💾 数据存储

所有数据存储在程序目录：
```
程序目录\bin\Debug\Data\
├── data.json           # 配置和对话
└── Attachments/        # 上传的图片
```

## ⚙️ 系统要求

**最低要求**:
- Windows 7 SP1 / 10 / 11
- .NET Framework 4.7.2 或更高
- 2 GB RAM
- 500 MB 磁盘空间

**推荐配置**:
- Windows 10/11 (64位)
- 4 GB RAM
- 1 GB 磁盘空间

## 📝 更新日志

查看 `CHANGELOG.md` 了解完整更新历史

### v3.5.5 (2025-11-13) - 项目精简优化版
- ✅ 清理所有测试数据和敏感信息
- ✅ 移除未使用的依赖包
- ✅ 精简文档结构
- ✅ 优化项目体积

详细说明请查看：`更新说明-v3.5.5.txt`

## ❓ 常见问题

**Q: 如何获取API密钥？**  
A: 从API服务提供商（如GPTsAPI、OpenAI等）获取

**Q: 为什么没有回复？**  
A: 检查API密钥、网络连接、Base URL和模型名称是否正确

**Q: 数据存储在哪？**  
A: 程序目录\bin\Debug\Data（或Release\Data）

更多问题请查看：`OMNINET使用说明.txt`

## 📄 许可证

本项目仅供学习和个人使用。

## 👤 作者

**Wei Zuo**  
版权所有 © 2025

---

**版本**: v3.5.5  
**发布日期**: 2025-11-13  
**代号**: 项目精简优化版
