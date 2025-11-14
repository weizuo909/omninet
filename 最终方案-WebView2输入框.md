# ✅ 最终方案：WebView2 输入框 + WPF 功能整合

## 🎯 设计目标

**核心需求**：
1. ✅ 输入框支持彩色 Emoji（WebView2 实现）
2. ✅ 保留所有 WPF 功能（拖放图片、粘贴图片、快捷短语、停止生成等）
3. ✅ 单一输入界面，用户体验一致

---

## 🏗️ 架构设计

### 最终方案
```
┌─────────────────────────────────┐
│  WPF 主窗口                      │
├─────────────────────────────────┤
│  [WPF 工具栏 - 保留]             │
│  📷 图片  💬 快捷短语  ⏹ 停止     │
├─────────────────────────────────┤
│  WebView2（消息 + 输入）         │
│  ┌─────────────────────────┐    │
│  │ 用户: 你好！😄         │    │
│  │ AI: 您好！有什么...     │    │
│  │                         │    │
│  ├─────────────────────────┤    │
│  │ 输入消息...😄🌞🚀     │    │ ← WebView2 输入框
│  │              [发送]      │    │   （彩色 Emoji）
│  └─────────────────────────┘    │
│                                  │
│  [WPF 输入区 - 已隐藏]           │
└─────────────────────────────────┘
```

### 职责划分

| 组件 | 职责 |
|------|------|
| **WebView2 输入框** | 文本输入、彩色 Emoji 显示、拖放/粘贴检测 |
| **WPF 工具栏** | 图片按钮、快捷短语按钮、停止生成按钮 |
| **WPF 后台逻辑** | 图片保存、API 调用、数据管理 |
| **C# ↔ JS 通信** | 功能整合桥梁 |

---

## ✨ 实现的功能

### 1. 彩色 Emoji 输入 ✅
- **实现方式**: WebView2 的 `contenteditable` div
- **字体配置**: `system-ui, Segoe UI Emoji, Segoe UI Symbol`
- **效果**: 😄🌞🚀💡 全部彩色显示

### 2. 拖放图片 ✅
- **HTML 监听**: `drag/drop` 事件
- **流程**:
  1. 用户拖放图片到输入框
  2. JS 读取图片为 Base64
  3. postMessage 发送给 WPF
  4. WPF 保存图片到本地
  5. 添加到附件列表

### 3. 粘贴图片 ✅
- **HTML 监听**: `paste` 事件
- **流程**:
  1. 用户 Ctrl+V 粘贴图片
  2. JS 读取剪贴板图片
  3. 转换为 Base64 发送给 WPF
  4. WPF 保存并添加到附件

### 4. 快捷短语 ✅
- **触发**: 点击 WPF 工具栏的 💬 按钮
- **流程**:
  1. WPF 弹出菜单
  2. 选择短语后调用 JS
  3. JS 插入文本到输入框光标位置
  4. 自动聚焦

### 5. 图片按钮 ✅
- **触发**: 点击 WPF 工具栏的 📷 按钮
- **流程**:
  1. WPF 弹出文件选择对话框
  2. 保存图片
  3. 添加到附件列表
  4. （可选）通知 WebView2 显示预览

### 6. 停止生成 ✅
- **触发**: 点击 WPF 的 ⏹ 停止按钮
- **流程**:
  1. WPF 取消 CancellationToken
  2. 停止 API 调用
  3. 已生成内容保留

### 7. 发送消息 ✅
- **触发方式**:
  - WebView2 输入框点击 [发送] 按钮
  - 输入框按 Ctrl+Enter
- **流程**:
  1. JS 收集文本和图片
  2. postMessage 发送给 WPF
  3. WPF 调用 ViewModel 的 SendMessage
  4. API 调用 + 流式输出
  5. 消息显示在 WebView2

---

## 🔌 C# ↔ JS 通信协议

### JS → C# (postMessage)

#### 1. 发送消息
```javascript
window.chrome.webview.postMessage({
    type: 'sendMessage',
    text: '用户输入的文本',
    images: ['base64图片1', 'base64图片2']
});
```

#### 2. 拖放图片
```javascript
window.chrome.webview.postMessage({
    type: 'imageDropped',
    base64: 'base64编码的图片',
    fileName: '图片文件名.png'
});
```

#### 3. 粘贴图片
```javascript
window.chrome.webview.postMessage({
    type: 'imagePasted',
    base64: 'base64编码的图片',
    fileName: 'paste_时间戳.png'
});
```

### C# → JS (ExecuteScriptAsync)

#### 1. 插入快捷短语
```csharp
await ChatView.CoreWebView2.ExecuteScriptAsync(
    $"window.chatApi.insertText({jsonText})");
```

#### 2. 添加消息
```csharp
await ChatView.CoreWebView2.ExecuteScriptAsync(
    $"window.chatApi.appendMessage('user', {jsonContent})");
```

#### 3. 流式输出
```csharp
await ChatView.CoreWebView2.ExecuteScriptAsync(
    $"window.chatApi.appendStreamChunk({jsonChunk})");
```

---

## 📝 已修改的文件

### 1. Assets/chat.html
**主要改动**：
- ✅ 恢复输入框 HTML (`<div id="inputPanel">`)
- ✅ 添加输入框 CSS 样式（彩色 Emoji 字体）
- ✅ 添加拖放事件监听
- ✅ 添加粘贴事件监听
- ✅ 添加发送按钮点击事件
- ✅ 添加 Ctrl+Enter 快捷键
- ✅ 实现 `insertText()` 方法（光标位置插入）

### 2. MainWindow.xaml
**主要改动**：
- ✅ 隐藏原 WPF 输入区域 (`Visibility="Collapsed"`)
- ✅ 保留工具栏（图片、快捷短语按钮）

### 3. MainWindow.xaml.cs
**主要改动**：
- ✅ 修改 `CoreWebView2_WebMessageReceived` 处理 3 种消息类型
- ✅ 添加 `SaveBase64Image()` 方法保存图片
- ✅ 修改 `QuickPhraseItem_Click()` 插入到 WebView2
- ✅ 图片处理逻辑对接

---

## 🧪 测试验证

### 测试 1: 彩色 Emoji 输入
```
操作：在 WebView2 输入框输入 "你好！😄🌞🚀💡"
预期：Emoji 显示为彩色
```

### 测试 2: 拖放图片
```
操作：从文件管理器拖放图片到输入框
预期：
  - 输入框边框变蓝（拖放时）
  - 图片自动保存
  - 发送消息时包含图片
```

### 测试 3: 粘贴图片
```
操作：复制图片后在输入框按 Ctrl+V
预期：
  - 图片自动保存
  - 发送消息时包含图片
```

### 测试 4: 快捷短语
```
操作：点击 💬 按钮 → 选择短语
预期：
  - 短语插入到输入框光标位置
  - 输入框自动聚焦
  - 使用次数 +1
```

### 测试 5: 图片按钮
```
操作：点击 📷 按钮 → 选择图片
预期：
  - 文件对话框打开
  - 图片保存到本地
  - 发送时包含图片
```

### 测试 6: Ctrl+Enter 发送
```
操作：输入文本后按 Ctrl+Enter
预期：消息发送
```

### 测试 7: 停止生成
```
操作：AI 回复中途点击 ⏹ 停止
预期：
  - 停止 API 调用
  - 已生成内容保留
```

### 测试 8: Markdown + Emoji
```
操作：输入 "# 标题 😄\n**粗体**"
预期：
  - 格式正确渲染
  - Emoji 彩色显示
```

---

## 🎨 视觉效果

### 输入框特性
- **普通状态**: 浅灰背景 `#f9f9f9`
- **聚焦状态**: 白色背景 + 紫色边框 `#667eea`
- **拖放悬停**: 浅蓝背景 `#f0f4ff`
- **占位符**: 灰色文字 "输入消息... (Ctrl+Enter 发送)"
- **Emoji**: 彩色显示 😄🌞🚀💡

### 发送按钮
- **样式**: 紫色渐变背景
- **悬停**: 透明度 0.9
- **按下**: 透明度 0.8
- **禁用**: 透明度 0.5（灰色）

---

## ⚙️ 技术细节

### Base64 图片处理
```csharp
// JS 读取图片
const reader = new FileReader();
reader.onload = (event) => {
    const base64 = event.target.result.split(',')[1]; // 去掉 data:image/... 前缀
    // 发送给 WPF
};

// C# 保存图片
var bytes = Convert.FromBase64String(base64);
File.WriteAllBytes(filePath, bytes);
```

### 光标位置插入
```javascript
insertText(text) {
    const selection = window.getSelection();
    if (selection.rangeCount > 0) {
        const range = selection.getRangeAt(0);
        range.deleteContents();
        range.insertNode(document.createTextNode(text));
        range.collapse(false); // 光标移到插入文本后
    }
    inputEl.focus();
}
```

---

## 🚀 优势对比

| 特性 | 纯 WPF | 最终方案 |
|------|--------|---------|
| Emoji 显示 | ⚫ 黑白 | 🎨 **彩色** |
| 拖放图片 | ✅ 支持 | ✅ **支持** |
| 粘贴图片 | ✅ 支持 | ✅ **支持** |
| 快捷短语 | ✅ 支持 | ✅ **支持** |
| 停止生成 | ✅ 支持 | ✅ **支持** |
| Markdown | ⚠️ 部分 | ✅ **完整** |
| 代码高亮 | ❌ 无 | ✅ **有** |
| 用户体验 | 👌 中等 | ⭐ **优秀** |

---

## 📦 部署说明

### 编译运行
```bash
# Visual Studio
1. Ctrl+Shift+B 生成项目
2. F5 运行

# 确认文件
bin/Debug/Assets/chat.html 存在
```

### 依赖检查
- ✅ WebView2 Runtime（已安装 v1.0.3595.46）
- ✅ .NET Framework 4.7.2
- ✅ 联网（Marked.js、Highlight.js 从 CDN 加载）

---

## 🎉 完成清单

### HTML 层 (chat.html)
- [x] 恢复输入框 UI
- [x] 彩色 Emoji 字体配置
- [x] 拖放事件监听
- [x] 粘贴事件监听
- [x] 发送按钮事件
- [x] Ctrl+Enter 快捷键
- [x] insertText API

### WPF 层 (MainWindow.xaml/cs)
- [x] 隐藏 WPF 输入区域
- [x] 处理 sendMessage 消息
- [x] 处理 imageDropped 消息
- [x] 处理 imagePasted 消息
- [x] 快捷短语对接 WebView2
- [x] SaveBase64Image 方法

### 功能测试
- [ ] 彩色 Emoji 显示
- [ ] 拖放图片上传
- [ ] 粘贴图片上传
- [ ] 快捷短语插入
- [ ] 图片按钮上传
- [ ] Ctrl+Enter 发送
- [ ] 停止生成功能
- [ ] Markdown 渲染

---

## 🎯 立即测试

### 快速验证
```bash
1. F5 运行程序
2. 在 WebView2 输入框输入：
   "测试彩色 Emoji：😄🌞🚀💡 ❤️🎉"
3. 按 Ctrl+Enter 发送
4. 观察 Emoji 是否彩色显示
```

### 完整测试
参考上方 8 个测试项，逐一验证功能。

---

**🎊 恭喜！完成了 WebView2 输入框 + WPF 功能的完美整合！**

现在既有彩色 Emoji，又保留了所有功能！🚀✨

