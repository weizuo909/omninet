# 🚀 快速开始 - WebView2 聊天改造

## 📦 准备工作

### 1. 确保 WebView2 Runtime 已安装
大多数 Windows 10/11 系统已预装。如果没有：

**选项 A: 自动下载（推荐）**
- 首次运行程序时会自动提示安装

**选项 B: 手动安装**
- 下载地址: https://go.microsoft.com/fwlink/p/?LinkId=2124703
- 运行安装程序即可

### 2. 还原 NuGet 包
在 Visual Studio 中：
```
右键解决方案 -> 还原 NuGet 包
```

或使用命令行：
```powershell
# 如果已安装 nuget.exe
nuget restore AiCallPlatform.sln
```

---

## 🔨 编译项目

### Visual Studio
1. 打开 `AiCallPlatform.sln`
2. 选择 **生成 -> 生成解决方案** (Ctrl+Shift+B)
3. 确保编译成功，无错误

### 命令行
```powershell
cd "D:\gitdemo\Aipt-v3.5"
msbuild AiCallPlatform.sln /p:Configuration=Release
```

---

## ▶️ 运行程序

### 方式 1: Visual Studio
- 按 F5（调试运行）
- 或 Ctrl+F5（不调试运行）

### 方式 2: 直接运行
```
bin\Debug\AiCallPlatform.exe
或
bin\Release\AiCallPlatform.exe
```

---

## ✅ 验证改造成功

### 1. 彩色 Emoji 测试
在输入框输入并发送：
```
今天天气真好！😄🌞 让我们开始工作 🚀💡
```

**预期**: Emoji 显示为彩色

---

### 2. Markdown 渲染测试
发送以下内容：
```markdown
# 测试标题

## 代码高亮
\`\`\`csharp
public void HelloWorld()
{
    Console.WriteLine("Hello! 😄");
}
\`\`\`

## 列表
- 项目 1
- 项目 2

## 引用
> 这是引用文本

## 表格
| 列1 | 列2 |
|-----|-----|
| A   | B   |
```

**预期**:
- ✅ 标题有层级样式
- ✅ 代码块有语法高亮（深色背景）
- ✅ 列表正确显示
- ✅ 引用有左侧边框
- ✅ 表格边框清晰

---

### 3. 流式输出测试
1. 配置好 API Key
2. 发送任意问题给 AI（如："写一个快速排序算法"）
3. 观察 AI 回复

**预期**:
- ✅ 文字逐步显示（流式输出）
- ✅ 显示闪烁光标 ▋
- ✅ 完成后光标消失
- ✅ Markdown 实时渲染

---

### 4. 对话切换测试
1. 创建新对话
2. 发送几条消息
3. 切换到其他对话
4. 再切换回来

**预期**:
- ✅ 消息历史正确保存
- ✅ 切换时自动加载历史
- ✅ 无丢失或重复

---

## 🐛 常见问题

### 问题 1: 页面空白
**原因**: chat.html 未复制到输出目录

**解决**:
1. 检查 `bin\Debug\Assets\chat.html` 是否存在
2. 如果不存在，手动复制或重新生成项目
3. 确认 `.csproj` 中有：
```xml
<Content Include="Assets\chat.html">
  <CopyToOutputDirectory>Always</CopyToOutputDirectory>
</Content>
```

---

### 问题 2: WebView2 初始化失败
**原因**: WebView2 Runtime 未安装

**解决**:
1. 下载并安装: https://go.microsoft.com/fwlink/p/?LinkId=2124703
2. 重启程序

---

### 问题 3: Emoji 仍然是黑白
**原因**: 系统字体问题或 CSS 未生效

**解决**:
1. 确认 `chat.html` 中的 CSS 包含：
```css
body {
    font-family: system-ui, "Segoe UI Emoji", "Segoe UI Symbol", ...
}
```
2. 在 Windows 设置中启用"显示彩色 Emoji"

---

### 问题 4: 代码高亮不生效
**原因**: CDN 加载失败或网络问题

**解决**:
1. 检查是否连接互联网（Marked.js 和 Highlight.js 从 CDN 加载）
2. 如果经常离线使用，可下载库到本地：
   - 下载 `marked.min.js` 和 `highlight.min.js`
   - 放到 `Assets/` 目录
   - 修改 `chat.html` 的引用路径

---

### 问题 5: 消息不显示
**检查步骤**:
1. 打开 Visual Studio 的"输出"窗口
2. 查看调试信息：
   - `✅ WebView2 初始化成功`
   - `✅ WebView2 页面加载完成`
   - `✅ 已同步 X 条消息到 WebView2`
3. 如果看不到这些信息，说明初始化失败

---

## 🎯 性能优化建议

### 大量消息时
如果对话包含数百条消息，可以优化：

**方法 1: 虚拟滚动**
- 修改 `chat.html`，只渲染可见区域的消息
- 减少 DOM 节点数量

**方法 2: 分页加载**
- 首次只加载最近 50 条
- 滚动到顶部时加载更多

---

## 📊 对比测试

### 原 WPF vs WebView2

| 测试项 | 原 WPF | WebView2 | 改进 |
|--------|--------|----------|------|
| Emoji 显示 | 黑白 ⚫ | 彩色 🎨 | ✅ |
| 代码高亮 | 无 ❌ | 有 ✅ | ✅ |
| 表格渲染 | 简陋 | 完美 | ✅ |
| Markdown 支持 | 部分 | 完整 | ✅ |
| 流式输出 | 有 | 有 + 动画 | ✅ |
| 渲染性能 | 中等 | 优秀 | ✅ |

---

## 🔗 相关文档

- [WebView2 官方文档](https://learn.microsoft.com/en-us/microsoft-edge/webview2/)
- [Marked.js 文档](https://marked.js.org/)
- [Highlight.js 文档](https://highlightjs.org/)
- [详细改造说明](./WebView2聊天改造说明.md)

---

## 📞 技术支持

如果遇到其他问题：

1. 查看 `WebView2聊天改造说明.md` 的详细技术文档
2. 检查 Visual Studio 输出窗口的调试信息
3. 确认 WebView2 Runtime 版本 ≥ 1.0.2792

---

**🎉 恭喜！你已成功将 WPF 聊天界面升级为现代化的 WebView2 + Markdown + 彩色 Emoji 模式！**

享受全新的聊天体验吧！😄🚀

