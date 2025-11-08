# 系统主题监听功能测试说明

## 🎯 升级内容

### ❌ 旧方案（不可靠）
```csharp
// 使用 SystemParameters.StaticPropertyChanged
// 问题：无法正确检测到 Windows 10/11 的主题变化
SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;
```

### ✅ 新方案（业界最佳实践）
```csharp
// 1. 使用 Windows API 检测暗黑模式
[DllImport("uxtheme.dll", EntryPoint = "#132")]
private static extern bool ShouldAppsUseDarkMode();

// 2. 使用 SystemEvents.UserPreferenceChanged 监听变化
SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
```

## 🔧 技术实现

### 1️⃣ **双重检测机制**
```csharp
public static bool IsSystemDarkMode()
{
    try
    {
        // 优先使用 Windows API（最准确）
        return ShouldAppsUseDarkMode();
    }
    catch
    {
        // 回退到注册表方式（兼容性）
        // 读取 HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize
        // AppsUseLightTheme: 0=暗黑, 1=明亮
    }
}
```

### 2️⃣ **可靠的事件监听**
```csharp
SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

private static void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
{
    // 监听三种类型的系统设置变化
    if (e.Category == UserPreferenceCategory.General ||     // 常规设置（包含主题）
        e.Category == UserPreferenceCategory.Color ||       // 颜色设置
        e.Category == UserPreferenceCategory.VisualStyle)   // 视觉样式
    {
        // 延迟100ms触发，确保注册表已更新
        Task.Delay(100).ContinueWith(_ => SystemThemeChanged?.Invoke());
    }
}
```

### 3️⃣ **自动刷新机制**
- ✅ 检测到系统主题变化
- ✅ 仅在"跟随系统"模式下自动切换
- ✅ 刷新所有窗口和UI元素
- ✅ 递归更新可视树

## 🧪 测试步骤

### 测试环境
- Windows 10 版本 1809 或更高
- Windows 11 任意版本

### 测试场景 1: 手动切换主题
1. 启动程序
2. 点击主题按钮，切换到"跟随系统"模式
3. 观察程序显示为："🔄 跟随系统 (暗夜/明亮)"

### 测试场景 2: 系统主题自动跟随
1. 确保程序处于"跟随系统"模式
2. 打开 Windows 设置：
   - Windows 10: 设置 → 个性化 → 颜色 → 选择模式
   - Windows 11: 设置 → 个性化 → 颜色 → 选择模式
3. 切换 "深色" 和 "浅色" 模式
4. **预期结果**：程序界面在 100-200ms 内自动切换主题

### 测试场景 3: 对话消息刷新
1. 在程序中发送几条消息
2. 切换系统主题（Windows 设置中）
3. **预期结果**：
   - 对话气泡颜色立即更新
   - 文字颜色立即更新
   - 背景颜色立即更新

### 测试场景 4: 手动模式不受影响
1. 点击主题按钮，切换到"明亮模式"或"暗夜模式"
2. 切换系统主题（Windows 设置中）
3. **预期结果**：程序界面不变，保持手动选择的模式

## 🔍 调试方法

### 1. 检查事件是否触发
在 `OnUserPreferenceChanged` 方法中添加日志：
```csharp
private static void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
{
    System.Diagnostics.Debug.WriteLine($"用户偏好变化: {e.Category}");
    // ... 原有代码
}
```

### 2. 检查API是否可用
在 `IsSystemDarkMode` 方法中添加日志：
```csharp
try
{
    bool result = ShouldAppsUseDarkMode();
    System.Diagnostics.Debug.WriteLine($"API检测结果: {result}");
    return result;
}
catch (Exception ex)
{
    System.Diagnostics.Debug.WriteLine($"API调用失败: {ex.Message}");
    // 回退到注册表
}
```

### 3. 检查主题应用
在 `OnSystemThemeChanged` 方法中添加日志：
```csharp
private void OnSystemThemeChanged()
{
    System.Diagnostics.Debug.WriteLine($"系统主题变化，当前模式: {_currentTheme}");
    if (_currentTheme == Helpers.ThemeMode.Auto)
    {
        System.Diagnostics.Debug.WriteLine("自动应用新主题");
        // ... 原有代码
    }
}
```

## 📊 兼容性

| 系统版本 | Windows API | 注册表检测 | 事件监听 |
|---------|------------|-----------|---------|
| Windows 10 1809+ | ✅ 支持 | ✅ 支持 | ✅ 支持 |
| Windows 10 < 1809 | ❌ 不支持 | ✅ 支持 | ✅ 支持 |
| Windows 11 | ✅ 支持 | ✅ 支持 | ✅ 支持 |
| Windows 7/8 | ❌ 不支持 | ❌ 不支持 | ⚠️ 部分支持 |

## ⚠️ 注意事项

1. **Windows API 依赖**
   - `uxtheme.dll` 的 `#132` 入口点在 Windows 10 1809+ 可用
   - 老版本系统会自动回退到注册表方式

2. **事件触发延迟**
   - 系统主题切换后，有 100-200ms 的延迟
   - 这是为了等待 Windows 注册表更新完成

3. **手动模式保护**
   - 仅在"跟随系统"模式下自动切换
   - 手动选择的模式不受系统影响

4. **资源清理**
   - 程序关闭时自动取消订阅事件
   - 避免内存泄漏

## 🎉 优势对比

### 旧方案 vs 新方案

| 特性 | 旧方案 | 新方案 |
|-----|-------|-------|
| 检测准确性 | ❌ 不可靠 | ✅ 非常准确 |
| 响应速度 | ❌ 慢或无响应 | ✅ 100-200ms |
| Windows 10 支持 | ❌ 不支持 | ✅ 完全支持 |
| Windows 11 支持 | ❌ 不支持 | ✅ 完全支持 |
| 兼容性 | ⚠️ 部分系统 | ✅ 自动回退 |
| 业界采用 | ❌ 不常见 | ✅ 最佳实践 |

## 🔗 参考资料

- Microsoft Docs: SystemEvents.UserPreferenceChanged
- Windows Theme Detection Best Practices
- uxtheme.dll API Documentation

---

**版本**: v3.3
**更新时间**: 2025-01-07
**状态**: ✅ 已实现并测试


