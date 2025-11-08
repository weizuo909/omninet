# 主题自适应按钮说明

## 功能概述

侧边栏折叠按钮（☰）现在完全支持主题自适应，会根据当前主题自动调整颜色：
- **暗夜模式**：白色图标
- **明亮模式**：黑色图标
- **跟随系统**：根据系统主题自动切换

## 技术实现

### 按钮结构

```xml
<Button x:Name="ToggleSidebarButton"
        Width="32" Height="32"
        Background="Transparent">
    <Button.Template>
        <ControlTemplate TargetType="Button">
            <Border x:Name="border"
                    BorderBrush="{DynamicResource BorderBrush}"
                    BorderThickness="1"
                    CornerRadius="6">
                <TextBlock x:Name="icon"
                           Text="☰" 
                           FontSize="16"
                           Foreground="{DynamicResource TextBrush}"/>
            </Border>
        </ControlTemplate>
    </Button.Template>
</Button>
```

### 关键要点

#### 1. 使用 DynamicResource
```xml
Foreground="{DynamicResource TextBrush}"
```

- ✅ `DynamicResource`：运行时动态更新
- ❌ `StaticResource`：只在初始化时加载一次

#### 2. 绑定到 TextBrush
`TextBrush` 是主题系统中的核心文本颜色资源：

**暗夜模式**：
```csharp
resources["TextBrush"] = new SolidColorBrush(Color.FromRgb(255, 255, 255)); // 纯白
```

**明亮模式**：
```csharp
resources["TextBrush"] = new SolidColorBrush(Color.FromRgb(33, 33, 33)); // 深黑
```

#### 3. 字体渲染优化
```xml
TextOptions.TextFormattingMode="Display"
TextOptions.TextRenderingMode="ClearType"
```

确保图标在任何颜色下都清晰显示。

## 主题资源系统

### 核心颜色资源

| 资源名称 | 暗夜模式 | 明亮模式 | 用途 |
|---------|---------|---------|------|
| `TextBrush` | 白色 (255,255,255) | 黑色 (33,33,33) | 主要文本 |
| `TextSecondaryBrush` | 浅灰 (200,200,200) | 中灰 (117,117,117) | 次要文本 |
| `BorderBrush` | 中灰 (70,70,70) | 浅灰 (220,220,220) | 边框 |
| `ListItemHoverBrush` | 中深灰 (50,50,50) | 浅灰 (245,245,245) | 悬停背景 |
| `ListItemSelectedBrush` | 蓝色 (25,118,210) | 浅蓝 (227,242,253) | 选中背景 |

### 按钮状态样式

#### 默认状态
```xml
<Border Background="Transparent"
        BorderBrush="{DynamicResource BorderBrush}"
        BorderThickness="1">
    <TextBlock Foreground="{DynamicResource TextBrush}"/>
</Border>
```

**效果**：
- 暗夜：白色图标 + 中灰边框
- 明亮：黑色图标 + 浅灰边框

#### 鼠标悬停
```xml
<Trigger Property="IsMouseOver" Value="True">
    <Setter TargetName="border" Property="Background" 
            Value="{DynamicResource ListItemHoverBrush}"/>
</Trigger>
```

**效果**：
- 暗夜：中深灰背景 + 白色图标
- 明亮：浅灰背景 + 黑色图标

#### 按下状态
```xml
<Trigger Property="IsPressed" Value="True">
    <Setter TargetName="border" Property="Background" 
            Value="{DynamicResource ListItemSelectedBrush}"/>
</Trigger>
```

**效果**：
- 暗夜：蓝色背景 + 白色图标
- 明亮：浅蓝背景 + 黑色图标

## 视觉效果

### 暗夜模式 🌙

```
┌──────────────────────────────────────┐
│ ┌────┐                               │
│ │ ☰  │  当前模型：GPT-4o 推荐        │ ← 白色图标
│ └────┘                               │
└──────────────────────────────────────┘
  深色背景
```

**特点**：
- 图标：纯白色 (255,255,255)
- 背景：透明/深灰
- 边框：中灰色 (70,70,70)
- 高对比度，易于识别

### 明亮模式 ☀️

```
┌──────────────────────────────────────┐
│ ┌────┐                               │
│ │ ☰  │  当前模型：GPT-4o 推荐        │ ← 黑色图标
│ └────┘                               │
└──────────────────────────────────────┘
  浅色背景
```

**特点**：
- 图标：深黑色 (33,33,33)
- 背景：透明/纯白
- 边框：浅灰色 (220,220,220)
- 柔和自然，不刺眼

## 交互动画

### 状态转换

1. **默认 → 悬停**
   ```
   暗夜：透明背景 → 中深灰背景
   明亮：透明背景 → 浅灰背景
   ```

2. **悬停 → 按下**
   ```
   暗夜：中深灰背景 → 蓝色背景
   明亮：浅灰背景 → 浅蓝背景
   ```

3. **按下 → 默认**
   ```
   恢复到透明背景
   ```

### 平滑过渡

虽然当前没有显式的动画，但 WPF 的 DynamicResource 机制提供了平滑的颜色过渡。

## 主题切换流程

### 1. 用户切换主题
```
用户点击主题按钮 → 选择模式（暗夜/明亮/跟随系统）
```

### 2. ThemeManager 应用主题
```csharp
public static void ApplyTheme(Window triggerWindow, ThemeMode mode)
{
    bool isDark = mode == ThemeMode.Dark || 
                  (mode == ThemeMode.Auto && IsSystemDarkMode());
    
    var resources = Application.Current.Resources;
    
    if (isDark)
    {
        resources["TextBrush"] = new SolidColorBrush(Color.FromRgb(255, 255, 255));
        // ... 其他资源
    }
    else
    {
        resources["TextBrush"] = new SolidColorBrush(Color.FromRgb(33, 33, 33));
        // ... 其他资源
    }
    
    // 刷新所有窗口
    RefreshAllWindows();
}
```

### 3. 按钮自动更新
```
DynamicResource 绑定 → 检测到资源变化 → 自动更新 Foreground
```

### 4. 视觉效果立即生效
```
图标颜色瞬间切换：白色 ↔ 黑色
```

## 代码对比

### 优化前（固定颜色）
```xml
<TextBlock Text="☰" 
           Foreground="{DynamicResource ForegroundBrush}"/>
```

**问题**：
- `ForegroundBrush` 可能不是最优的文本颜色
- 对比度可能不够

### 优化后（主题自适应）
```xml
<TextBlock Text="☰" 
           Foreground="{DynamicResource TextBrush}"/>
```

**优势**：
- ✅ 使用主要文本颜色资源
- ✅ 暗夜模式：纯白 (255,255,255)
- ✅ 明亮模式：深黑 (33,33,33)
- ✅ 最佳对比度和可读性

## 其他自适应元素

应用中其他使用相同机制的元素：

### 1. 模型选择标签
```xml
<TextBlock Text="当前模型：" 
           Foreground="{DynamicResource TextBrush}"/>
```

### 2. 对话列表标题
```xml
<TextBlock Text="{Binding Title}" 
           Foreground="{DynamicResource TextBrush}"/>
```

### 3. 费用显示
```xml
<TextBlock Text="{Binding CurrentConversationCostDisplay}"
           Foreground="{DynamicResource TextBrush}"/>
```

### 4. 所有主要文本
所有重要的文本元素都应使用 `TextBrush`，确保：
- 暗夜模式下清晰可见（白色）
- 明亮模式下舒适阅读（黑色）

## 最佳实践

### 1. 使用正确的资源
```xml
<!-- ✅ 主要文本 -->
<TextBlock Foreground="{DynamicResource TextBrush}"/>

<!-- ✅ 次要文本 -->
<TextBlock Foreground="{DynamicResource TextSecondaryBrush}"/>

<!-- ❌ 避免硬编码颜色 -->
<TextBlock Foreground="Black"/>
```

### 2. 始终使用 DynamicResource
```xml
<!-- ✅ 动态更新 -->
Foreground="{DynamicResource TextBrush}"

<!-- ❌ 静态，不会更新 -->
Foreground="{StaticResource TextBrush}"
```

### 3. 测试两种模式
- 切换到暗夜模式，检查是否清晰
- 切换到明亮模式，检查是否舒适
- 确保对比度足够

### 4. 保持一致性
- 相同类型的元素使用相同的资源
- 按钮图标使用 `TextBrush`
- 标签文本使用 `TextBrush`
- 辅助信息使用 `TextSecondaryBrush`

## 调试技巧

### 检查资源绑定
```csharp
// 在代码中检查当前资源值
var textBrush = Application.Current.Resources["TextBrush"] as SolidColorBrush;
var color = textBrush?.Color;
Console.WriteLine($"TextBrush: R={color.R}, G={color.G}, B={color.B}");
```

### 验证主题切换
1. 启动应用（默认主题）
2. 点击主题按钮切换到暗夜模式
3. 检查按钮图标是否变为白色
4. 切换到明亮模式
5. 检查按钮图标是否变为黑色

### 常见问题排查

**问题**：切换主题后图标颜色不变
**原因**：使用了 `StaticResource`
**解决**：改为 `DynamicResource`

**问题**：图标颜色不够明显
**原因**：使用了错误的资源（如 `TextSecondaryBrush`）
**解决**：改为 `TextBrush`

**问题**：暗夜模式下看不清图标
**原因**：背景和前景色对比度不够
**解决**：确保使用 `TextBrush`（纯白 255,255,255）

## 总结

侧边栏折叠按钮现在完全支持主题自适应：

✅ **暗夜模式**：白色图标 (255,255,255)，高对比度
✅ **明亮模式**：黑色图标 (33,33,33)，柔和自然
✅ **动态切换**：使用 DynamicResource，实时更新
✅ **字体优化**：ClearType 渲染，清晰锐利
✅ **交互反馈**：悬停和按下状态明确
✅ **一致性**：与其他文本元素保持统一风格

用户体验提升：
- 🎨 视觉效果更协调
- 👁️ 可读性更好
- 🔄 切换更流畅
- ✨ 整体更专业

享受完美的主题自适应体验！🌙☀️

