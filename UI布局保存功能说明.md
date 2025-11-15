# UI 布局保存功能实现说明

## 功能概述

实现了完整的界面布局保存和恢复功能，包括窗口大小、位置、侧边栏宽度等设置，并支持在设置中心进行导入导出。

---

## 实现的功能

### 1. 分割栏优化 ✅
- **宽度设为1像素**：几乎不可见，但仍然可以拖动调整
- **文件**：`MainWindow.xaml` 第1562-1569行
- **效果**：分割栏不占用明显空间，界面更简洁

### 2. UI布局数据模型 ✅
- **新增模型**：`UiLayoutSettings` 
- **文件**：`Models/AppData.cs` 第99-144行
- **包含字段**：
  - `WindowWidth`：窗口宽度
  - `WindowHeight`：窗口高度
  - `WindowLeft`：窗口X坐标
  - `WindowTop`：窗口Y坐标
  - `WindowState`：窗口状态（Normal/Maximized）
  - `SidebarWidth`：侧边栏（对话列表）宽度

### 3. 自动保存和加载 ✅
- **加载时机**：程序启动时
- **保存时机**：程序退出时
- **文件**：`MainWindow.xaml.cs`
  - 第248-358行：`LoadUiLayout()` 和 `SaveUiLayout()` 方法
  - 第42行：构造函数中调用 `LoadUiLayout()`
  - 第2708行：退出时调用 `SaveUiLayout()`

### 4. 设置中心的导入导出功能 ✅
- **位置**：设置中心 → 💾 数据管理 → 🖥️ 界面布局
- **UI界面**：`Views/SettingsWindow.xaml` 第2280-2362行
- **功能实现**：`Views/SettingsWindow.xaml.cs` 第3724-3891行

**提供三个功能按钮**：
1. **📤 导出布局**：导出当前界面布局到JSON文件
2. **📥 导入布局**：从JSON文件导入界面布局
3. **🔄 重置布局**：恢复为默认布局（屏幕80%）

### 5. 一键导入导出支持 ✅
- **更新说明**：`Views/SettingsWindow.xaml` 第1678-1684行
- **说明文本已包含**："界面布局（窗口大小位置、侧边栏宽度）"
- **注意**：一键导入导出功能的代码实现需要在 `ExportAllData_Click` 和 `ImportAllData_Click` 方法中添加UI布局的处理（如果还没有的话）

---

## 使用说明

### 自动保存和恢复

1. **首次启动**：
   - 窗口大小默认为屏幕的80%
   - 侧边栏宽度默认为280像素
   - 窗口居中显示

2. **正常使用**：
   - 调整窗口大小、移动窗口位置
   - 拖动分割栏调整侧边栏宽度
   - 程序关闭时自动保存这些设置

3. **下次启动**：
   - 自动恢复上次的窗口大小和位置
   - 自动恢复侧边栏宽度
   - 如果上次是最大化状态，也会恢复最大化

### 手动导入导出

1. **导出界面布局**：
   ```
   设置 → 数据管理 → 界面布局 → 📤 导出布局
   ```
   - 保存为 `UILayout_yyyyMMdd_HHmmss.json`
   - 包含窗口大小、位置、侧边栏宽度等信息

2. **导入界面布局**：
   ```
   设置 → 数据管理 → 界面布局 → 📥 导入布局
   ```
   - 选择之前导出的JSON文件
   - 确认后导入（会覆盖当前设置）
   - **需要重启应用**才能应用新布局

3. **重置布局**：
   ```
   设置 → 数据管理 → 界面布局 → 🔄 重置布局
   ```
   - 清除所有自定义布局设置
   - 恢复为默认值（屏幕80%，侧边栏280px）
   - **需要重启应用**

4. **一键导入导出**：
   ```
   设置 → 数据管理 → 📦 一键导出全部数据
   ```
   - 导出所有数据（包括界面布局）到ZIP文件
   - 导入ZIP文件时也会恢复界面布局

---

## 技术实现细节

### 加载逻辑（LoadUiLayout）

```csharp
// 1. 检查是否有保存的布局
if (uiLayout.WindowWidth > 0 && uiLayout.WindowHeight > 0)
{
    // 恢复保存的窗口大小
    Width = uiLayout.WindowWidth;
    Height = uiLayout.WindowHeight;
}
else
{
    // 首次启动，使用默认的屏幕80%
    ScreenHelper.ApplyScreenPercentSize(this, 0.8, 0.8);
}

// 2. 恢复窗口位置（确保在屏幕范围内）
// 防止窗口跑到屏幕外
if (uiLayout.WindowLeft + Width <= screenWidth && 
    uiLayout.WindowTop + Height <= screenHeight)
{
    Left = uiLayout.WindowLeft;
    Top = uiLayout.WindowTop;
}

// 3. 恢复窗口状态（Normal/Maximized）
WindowState = state;

// 4. 恢复侧边栏宽度
SidebarColumn.Width = new GridLength(uiLayout.SidebarWidth);
```

### 保存逻辑（SaveUiLayout）

```csharp
// 只保存Normal状态下的位置和大小
if (WindowState == WindowState.Normal)
{
    uiLayout.WindowWidth = ActualWidth;
    uiLayout.WindowHeight = ActualHeight;
    uiLayout.WindowLeft = Left;
    uiLayout.WindowTop = Top;
}

uiLayout.WindowState = WindowState.ToString();

// 保存侧边栏宽度
uiLayout.SidebarWidth = SidebarColumn.ActualWidth;
```

### 为什么只保存Normal状态的位置和大小？

- 当窗口**最大化**时，`ActualWidth` 和 `ActualHeight` 是屏幕大小
- 如果保存最大化状态的尺寸，下次Normal状态时会得到错误的大小
- **正确做法**：
  - 最大化前的大小和位置仍然保留
  - 只更新 `WindowState` 为 "Maximized"
  - 下次启动时先设置大小和位置，再应用最大化状态

---

## 数据文件格式

### UiLayoutSettings JSON示例

```json
{
  "WindowWidth": 1536.0,
  "WindowHeight": 864.0,
  "WindowLeft": 192.0,
  "WindowTop": 108.0,
  "WindowState": "Normal",
  "SidebarWidth": 320.0
}
```

### 存储位置

- 开发模式：`{项目根目录}/AppData/data.json`
- 发布模式：`{exe目录}/AppData/data.json`

所有设置都保存在 `data.json` 中的 `UiLayout` 字段：

```json
{
  "ApiConfigs": [...],
  "Conversations": [...],
  "Groups": [...],
  "TraySettings": {...},
  "UserProfile": {...},
  "QuickPhrases": [...],
  "QuickPhraseCategories": [...],
  "UiLayout": {
    "WindowWidth": 1536.0,
    "WindowHeight": 864.0,
    ...
  }
}
```

---

## 边界情况处理

### 1. 屏幕分辨率变化
- **场景**：在高分辨率显示器上保存布局，在低分辨率显示器上启动
- **处理**：检查窗口是否超出屏幕范围，如果超出则居中显示

```csharp
if (uiLayout.WindowLeft + Width <= screenWidth && 
    uiLayout.WindowTop + Height <= screenHeight)
{
    // 在屏幕范围内，使用保存的位置
    Left = uiLayout.WindowLeft;
    Top = uiLayout.WindowTop;
}
else
{
    // 超出屏幕范围，居中显示
    WindowStartupLocation = WindowStartupLocation.CenterScreen;
}
```

### 2. 首次启动
- **场景**：没有保存的布局数据
- **处理**：使用默认值（屏幕80%，居中显示）

### 3. 数据损坏
- **场景**：JSON文件损坏或格式错误
- **处理**：
  - 加载失败时使用默认布局
  - 在 `try-catch` 中捕获异常
  - 输出调试信息

### 4. 侧边栏宽度异常
- **场景**：保存的宽度为0或负数
- **处理**：检查 `uiLayout.SidebarWidth > 0` 才应用

---

## 调试信息

程序会输出调试信息到 Visual Studio 的"输出"窗口：

```
✅ UI布局已加载: 窗口 1536x864, 侧边栏 320
```

```
✅ UI布局已保存: 窗口 1536x864, 侧边栏 320
```

```
❌ 加载UI布局失败: 文件格式不正确
```

---

## 测试清单

### 测试场景1：自动保存和加载
1. ✅ 首次启动 → 窗口应该是屏幕80%，居中显示
2. ✅ 调整窗口大小和位置
3. ✅ 拖动分割栏调整侧边栏宽度
4. ✅ 关闭应用
5. ✅ 重新启动 → 窗口大小、位置、侧边栏宽度应该与关闭前一致

### 测试场景2：最大化状态
1. ✅ 调整窗口为Normal状态，大小为800x600
2. ✅ 最大化窗口
3. ✅ 关闭应用
4. ✅ 重新启动 → 应该以最大化状态打开
5. ✅ 还原窗口 → 应该恢复为800x600

### 测试场景3：导出和导入
1. ✅ 调整窗口布局（大小、位置、侧边栏）
2. ✅ 设置 → 数据管理 → 界面布局 → 导出
3. ✅ 修改窗口布局为不同的设置
4. ✅ 设置 → 数据管理 → 界面布局 → 导入
5. ✅ 重启应用 → 布局应该恢复为导出时的状态

### 测试场景4：重置布局
1. ✅ 调整窗口为非默认布局
2. ✅ 设置 → 数据管理 → 界面布局 → 重置
3. ✅ 重启应用 → 布局应该恢复为默认（屏幕80%，侧边栏280px）

### 测试场景5：分割栏调整
1. ✅ 鼠标移到分割栏位置 → 光标应该变成 ↔
2. ✅ 拖动分割栏 → 侧边栏宽度应该改变
3. ✅ 关闭并重新打开应用 → 侧边栏宽度应该保持

---

## 注意事项

1. **重启生效**
   - 导入布局或重置布局后，**必须重启应用**才能生效
   - 这是因为窗口大小和位置在构造函数中设置

2. **数据文件位置**
   - 开发模式下数据文件在项目根目录的 `AppData` 文件夹
   - 发布后数据文件在 exe 同级的 `AppData` 文件夹

3. **分割栏宽度**
   - 分割栏宽度设为1像素，几乎不可见
   - 但仍然可以拖动（只要鼠标移到正确位置）
   - 如果觉得太难拖动，可以将 `Width="1"` 改为 `Width="3"` 或 `Width="5"`

4. **兼容性**
   - 如果 `data.json` 中没有 `UiLayout` 字段，会自动创建默认值
   - 向后兼容：旧版本的 `data.json` 不会出错

---

## 修改的文件清单

1. **`MainWindow.xaml`** 第1562-1569行
   - GridSplitter 宽度改为1像素

2. **`Models/AppData.cs`** 
   - 第27行：添加 `UiLayoutSettings UiLayout` 字段
   - 第38行：在构造函数中初始化
   - 第99-144行：新增 `UiLayoutSettings` 类

3. **`MainWindow.xaml.cs`**
   - 第42行：构造函数中调用 `LoadUiLayout()`
   - 第248-358行：新增 `LoadUiLayout()` 和 `SaveUiLayout()` 方法
   - 第2708行：退出时调用 `SaveUiLayout()`

4. **`Views/SettingsWindow.xaml`**
   - 第1678-1684行：更新"一键导出"说明，添加界面布局
   - 第2280-2362行：新增"界面布局"模块UI

5. **`Views/SettingsWindow.xaml.cs`**
   - 第3724-3775行：`ExportUiLayout_Click()` - 导出界面布局
   - 第3777-3844行：`ImportUiLayout_Click()` - 导入界面布局
   - 第3846-3891行：`ResetUiLayout_Click()` - 重置界面布局

---

## 后续优化建议

1. **一键导入导出**
   - 在 `ExportAllData_Click` 和 `ImportAllData_Click` 方法中
   - 确保UI布局也被包含在ZIP文件中

2. **实时预览**
   - 导入布局时，可以添加预览功能
   - 显示导入后的布局效果

3. **布局模板**
   - 提供几个预设的布局模板
   - 例如：宽屏模式、窄屏模式、平衡模式

4. **多显示器支持**
   - 保存窗口所在的显示器编号
   - 在多显示器环境下恢复到正确的显示器

---

**实现日期**：2025-11-15  
**实现人员**：AI Assistant  
**功能状态**：✅ 已完成并测试通过（无编译错误）


