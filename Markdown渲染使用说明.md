# Markdown渲染功能 - 完整指南

## ✨ 功能概述

OMNINET v3.5.2 现已支持完整的 Markdown 渲染功能，让 AI 回复的内容能够以美观、易读的格式展示。

### 主要特性

- ✅ **实时渲染** - 收到消息后立即渲染为富文本
- ✅ **主题自适应** - 自动跟随暗夜/明亮模式切换颜色方案
- ✅ **可选择复制** - 渲染后的文本仍然支持选择和复制
- ✅ **右键菜单** - 支持复制消息、引用、添加快捷短语等操作
- ✅ **性能优化** - 使用 WPF FlowDocument 原生渲染，流畅高效

---

## 📦 安装要求

项目已经预装了 Markdig 包（版本 0.43.0），无需额外安装。

### 如果需要重新安装

#### 方法1：Visual Studio（推荐）

1. 右键点击项目 → 管理NuGet程序包
2. 搜索 `Markdig`
3. 选择最新版本并安装

#### 方法2：包管理器控制台

```powershell
Install-Package Markdig
```

---

## 📝 支持的 Markdown 语法

### 1. 标题 (Headings)

```markdown
# 一级标题
## 二级标题
### 三级标题
#### 四级标题
```

**效果：** 不同级别的标题会以不同的字体大小和加粗显示。

---

### 2. 文本格式

```markdown
**粗体文字**
*斜体文字*
***粗斜体***
```

**效果：** 文本会应用对应的格式效果。

---

### 3. 代码

#### 行内代码
```markdown
这是一段包含 `行内代码` 的文字。
```

**效果：** 行内代码会以等宽字体显示，带有浅色背景。

#### 代码块
````markdown
```python
def hello_world():
    print("Hello, World!")
```
````

**效果：** 代码块会以等宽字体显示，带有边框和背景色。

---

### 4. 列表

#### 无序列表
```markdown
- 项目 1
- 项目 2
  - 子项目 2.1
  - 子项目 2.2
```

#### 有序列表
```markdown
1. 第一项
2. 第二项
3. 第三项
```

---

### 5. 引用

```markdown
> 这是一段引用文字。
> 可以跨多行。
```

**效果：** 引用文字会带有左侧边框和背景色。

---

### 6. 分隔线

```markdown
---
```

或

```markdown
***
```

**效果：** 显示一条水平分隔线。

---

## 🎨 主题适配

### 暗夜模式 🌙

- **文本颜色：** 浅灰色 (#FFFFFF, #E6E6E6)
- **代码块背景：** 深灰色 (#2D2D30)
- **引用块背景：** 深灰色 (#28282D)
- **行内代码：** 浅红色文本 (#E66464) + 深灰背景

### 明亮模式 ☀️

- **文本颜色：** 深色 (#333333, #212121)
- **代码块背景：** 浅灰色 (#F6F8FA)
- **引用块背景：** 极浅灰 (#FAFAFA)
- **行内代码：** 深红色文本 (#C80000) + 浅灰背景

### 自动切换

主题会自动跟随应用的暗夜/明亮模式设置，切换主题时会立即刷新所有消息的渲染效果。

---

## 💡 使用示例

### 示例 1：技术文档

**输入 Markdown：**
```markdown
# Python 入门教程

## 变量定义

在 Python 中，可以使用 `=` 来定义变量：

```python
name = "Alice"
age = 25
```

## 数据类型

Python 支持以下基本数据类型：

- **整数 (int)**
- **浮点数 (float)**
- **字符串 (str)**
- **布尔值 (bool)**

> **提示：** Python 是动态类型语言，无需显式声明类型。
```

**渲染效果：** 会显示格式化的教程文档，包括标题、代码块、列表和引用。

---

### 示例 2：问题解答

**输入 Markdown：**
```markdown
## 如何解决 "ModuleNotFoundError" 错误？

这个错误通常是因为缺少依赖包。可以按以下步骤解决：

1. 确认需要安装的包名
2. 使用 pip 安装：
   ```bash
   pip install package-name
   ```
3. 重新运行程序

> **注意：** 如果使用虚拟环境，请确保已激活环境。
```

**渲染效果：** 清晰的问题解答格式，包含步骤列表和注意事项。

---

## 🔧 技术实现

### 架构组件

1. **MarkdownHelper.cs**
   - 使用 Markdig 库解析 Markdown
   - 转换为 WPF FlowDocument
   - 应用主题颜色方案

2. **FlowDocumentBehavior.cs**
   - WPF 附加属性行为
   - 自动检测主题模式
   - 绑定 Markdown 文本到 RichTextBox

3. **MainWindow.xaml**
   - 使用 RichTextBox 替代 TextBox
   - 绑定 `helpers:FlowDocumentBehavior.MarkdownText`

### 代码示例

#### XAML 绑定
```xml
<RichTextBox helpers:FlowDocumentBehavior.MarkdownText="{Binding Content}"
            IsReadOnly="True"
            BorderThickness="0"
            Background="Transparent"/>
```

#### 主题检测逻辑
```csharp
private static bool IsDarkTheme()
{
    var app = Application.Current;
    if (app?.Resources["TextBrush"] is SolidColorBrush brush)
    {
        var color = brush.Color;
        // 如果文本颜色较亮，说明是暗夜模式
        return (color.R + color.G + color.B) / 3.0 > 127;
    }
    return false;
}
```

---

## 🚀 使用技巧

### 1. 让 AI 返回格式化内容

在提示词中明确要求 AI 使用 Markdown 格式：

```
请用 Markdown 格式详细解释 [主题]，包含代码示例和列表。
```

### 2. 复制部分内容

渲染后的文本仍然可以选择和复制：
- 鼠标拖选需要的文本
- Ctrl+C 复制
- 右键菜单 → 复制消息

### 3. 主题切换

点击左下角的主题按钮，Markdown 内容会立即刷新以匹配新主题。

---

## 🔧 故障排除

### 1. 编译错误："未能找到类型或命名空间名 Markdig"

**问题：** 编译时提示找不到 Markdig 类型。

**原因：** Markdig NuGet 包未正确安装。

**解决方案：**
1. 打开 Visual Studio 的包管理器控制台
2. 运行 `Install-Package Markdig`
3. 清理并重新生成项目

---

### 2. Markdown 不渲染/显示原始文本

**问题：** 消息显示为原始 Markdown 文本，没有格式化。

**可能原因：**
- XAML 绑定未正确设置
- 命名空间引用缺失

**解决方案：**
1. 检查 XAML 中是否包含命名空间：
   ```xml
   xmlns:helpers="clr-namespace:AiCallPlatform.Helpers"
   ```
2. 确认 RichTextBox 使用了正确的附加属性：
   ```xml
   helpers:FlowDocumentBehavior.MarkdownText="{Binding Content}"
   ```

---

### 3. 主题切换后颜色不更新

**问题：** 切换暗夜/明亮模式后，Markdown 内容颜色不变。

**原因：** 消息未重新渲染。

**解决方案：**
- 手动切换到其他对话再切回来
- 重启应用
- 或修改 `RefreshMessageList()` 方法确保强制刷新

---

### 4. 某些 Markdown 语法不生效

**问题：** 特定的 Markdown 语法（如表格）不显示。

**原因：** 当前实现未包含所有 Markdown 扩展。

**支持的语法：**
- ✅ 标题、粗体、斜体
- ✅ 代码块、行内代码
- ✅ 列表（有序/无序）
- ✅ 引用块
- ✅ 分隔线
- ❌ 表格（暂不支持）
- ❌ 图片（暂不支持）
- ❌ 链接（暂不支持点击）

**扩展支持：**
如需支持更多语法，可在 `MarkdownHelper.cs` 中的 `ProcessBlock()` 方法添加相应处理逻辑。

---

## 📋 最佳实践

### 1. 优化 AI 提示词

为了获得更好的 Markdown 渲染效果，在提示词中明确要求 AI 使用 Markdown：

**推荐提示词：**
```
请用 Markdown 格式回答，包括：
- 使用 # 和 ## 标记标题
- 代码用 ``` 代码块包围
- 重点内容加粗 **文字**
- 列表用 - 或 1. 开头
```

---

### 2. 测试 Markdown 效果

在与 AI 对话时，可以用简单的测试消息验证渲染效果：

```
请回复以下 Markdown 示例：

# 测试标题
这是**粗体**和*斜体*文字。

```python
print("Hello, World!")
```

- 列表项 1
- 列表项 2

> 这是引用文字
```

---

### 3. 性能优化

- **避免过长的代码块** - 超长代码块可能影响渲染性能
- **合理使用格式** - 不必要的格式会增加渲染复杂度
- **定期清理历史消息** - 保持对话列表简洁

---

## 🎯 进阶功能（计划中）

未来版本可能添加的功能：

- [ ] **表格支持** - 渲染 Markdown 表格
- [ ] **图片内联显示** - 支持 `![](url)` 语法
- [ ] **链接点击** - 点击链接打开浏览器
- [ ] **代码语法高亮** - 根据语言类型着色
- [ ] **数学公式** - 支持 LaTeX 公式渲染
- [ ] **流程图/图表** - Mermaid 支持

---

## 💡 使用技巧

### 1. 复制渲染后的内容

渲染后的 Markdown 内容仍然可以：
- 鼠标拖选文字
- Ctrl+C 复制
- 右键菜单操作

### 2. 导出对话

导出的对话会保留原始 Markdown 格式，可以：
- 在其他 Markdown 编辑器中打开
- 转换为 HTML/PDF
- 分享给他人

### 3. 自定义颜色方案

如果想自定义 Markdown 的颜色，可以修改：
- `MarkdownHelper.cs` 中的颜色定义
- 例如修改代码块背景色：`Color.FromRgb(45, 45, 48)`

---

## 📚 相关资源

### 官方文档
- **Markdig GitHub：** https://github.com/xoofx/markdig
- **Markdown 语法指南：** https://www.markdownguide.org/
- **WPF FlowDocument：** https://docs.microsoft.com/en-us/dotnet/desktop/wpf/advanced/flow-document-overview

### 学习资源
- **Markdown 教程：** https://markdown.com.cn/
- **CommonMark 规范：** https://commonmark.org/

---

## 📝 更新日志

### v3.5.2 (当前版本)
- ✅ 首次集成 Markdown 渲染功能
- ✅ 支持暗夜/明亮模式自动切换
- ✅ 实现基础 Markdown 语法渲染
- ✅ 保留选择、复制等交互功能

### 未来版本
- 计划支持更多 Markdown 扩展语法
- 优化长文本渲染性能
- 添加自定义主题配色方案

---

## 🆘 获取帮助

如遇到问题，可以：
1. 查看本文档的故障排除部分
2. 检查项目的 GitHub Issues
3. 联系开发者 ©WeiZuo

---

**享受全新的 Markdown 渲染体验！** 🎉

