# Temperature 参数控制功能说明

## 问题背景

用户在使用 GPT-5.1 模型时遇到错误：

```
API调用失败 (HTTP 400): 
{"error":{"message":"Unsupported value: 'temperature' does not support 1.020...158 
with this model. Only the default (1) value is supported.","type":"invalid_request_error"}}
```

**原因：** GPT-5.1 模型不支持自定义 `temperature` 参数，只接受默认值 1。

## 解决方案

添加了一个复选框控制是否向 API 发送 `temperature` 参数。

### 🎯 功能特点

1. **灵活控制** - 用户可以选择是否发送 temperature 参数
2. **默认兼容** - 默认勾选，保持向后兼容性
3. **智能禁用** - 取消勾选后，滑块自动变灰不可用
4. **配置保存** - 设置会保存到配置文件，下次自动应用

### 📝 修改内容

#### 1. 数据模型 (`Models/ApiConfig.cs`)
```csharp
public bool SendTemperature { get; set; } // 是否发送 Temperature 参数

public ApiConfig()
{
    // ...
    SendTemperature = true; // 默认发送（向后兼容）
}
```

#### 2. API 服务 (`Services/ApiService.cs`)
```csharp
// 只有在启用时才发送 Temperature 参数
if (config.SendTemperature)
{
    requestDict["temperature"] = config.Temperature;
}
```

#### 3. UI 界面 (`Views/SettingsWindow.xaml`)
在 Temperature 滑块前添加复选框：
```xml
<CheckBox x:Name="ChkSendTemperature"
         IsChecked="True"
         ToolTip="某些模型（如 GPT-5.1）不支持自定义 temperature，取消勾选可避免错误"/>
```

- 滑块绑定到复选框状态：取消勾选后自动禁用
- 数值显示绑定到复选框状态：取消勾选后半透明

#### 4. 代码逻辑 (`Views/SettingsWindow.xaml.cs`)
```csharp
// 加载配置时
ChkSendTemperature.IsChecked = config.SendTemperature;

// 保存配置时
config.SendTemperature = ChkSendTemperature.IsChecked == true;
```

## 使用方法

### 对于 GPT-5.1 等不支持 temperature 的模型

1. 打开**设置窗口**
2. 选择或创建 GPT-5.1 配置
3. **取消勾选** Temperature 前的复选框 ☑ → ☐
4. 保存配置

**效果：**
- Temperature 滑块自动变灰禁用
- 数值显示半透明
- API 调用时**不会发送** `temperature` 参数
- 避免 400 错误

### 对于支持 temperature 的模型（默认）

1. **保持勾选** Temperature 前的复选框 ☑
2. 可以正常调整 temperature 值（0.0 - 2.0）
3. API 调用时会发送设置的 temperature 值

## UI 截图说明

### 勾选状态（默认）
```
☑ Temperature: ━━━━●━━━━ 0.7
```
- 复选框已勾选
- 滑块正常可用
- 数值正常显示
- **会发送** temperature 参数

### 取消勾选状态
```
☐ Temperature: ━━━━○━━━━ 0.7（灰色半透明）
```
- 复选框未勾选
- 滑块禁用变灰
- 数值半透明显示
- **不会发送** temperature 参数

## 技术实现细节

### 数据绑定
```xml
<!-- 滑块启用状态绑定到复选框 -->
<Slider IsEnabled="{Binding IsChecked, ElementName=ChkSendTemperature}"/>

<!-- 数值显示透明度绑定到复选框 -->
<TextBlock>
    <TextBlock.Style>
        <Style TargetType="TextBlock">
            <Style.Triggers>
                <DataTrigger Binding="{Binding IsChecked, ElementName=ChkSendTemperature}" 
                            Value="False">
                    <Setter Property="Opacity" Value="0.3"/>
                </DataTrigger>
            </Style.Triggers>
        </Style>
    </TextBlock.Style>
</TextBlock>
```

### API 请求构建
```csharp
var requestDict = new Dictionary<string, object>
{
    { "model", config.Model },
    { "messages", messagesArray },
    { "stream", true }
};

// 条件添加 temperature
if (config.SendTemperature)
{
    requestDict["temperature"] = config.Temperature;
}
```

## 兼容性说明

### 向后兼容
- 旧配置自动添加 `SendTemperature = true`
- 不影响现有配置的使用
- 默认行为保持不变

### 新配置默认值
```csharp
public ApiConfig()
{
    Temperature = 0.7;        // 默认温度
    SendTemperature = true;   // 默认发送
    // ...
}
```

## 适用模型

### 需要取消勾选的模型
- **GPT-5.1** - 不支持自定义 temperature
- **o1 系列**（o1, o1-mini, o1-preview）- 不支持 temperature
- 其他特定模型（根据 API 文档）

### 可以保持勾选的模型
- **GPT-4o** 系列
- **GPT-4** 系列
- **GPT-3.5** 系列
- **Claude** 系列
- **Gemini** 系列
- **DeepSeek** 系列
- **Grok** 系列

## 故障排除

### 问题：仍然收到 temperature 相关错误
**解决：**
1. 确认已取消勾选 Temperature 复选框
2. 保存配置后重新测试
3. 检查是否使用了正确的配置

### 问题：无法调整 temperature 值
**解决：**
1. 检查 Temperature 复选框是否被勾选
2. 勾选后滑块自动启用

### 问题：旧配置升级后的行为
**解决：**
- 旧配置自动设置 `SendTemperature = true`
- 如需禁用，手动取消勾选并保存

## 开发者注意事项

### 数据库迁移
现有 JSON 配置文件会自动兼容：
```json
{
  "Temperature": 0.7,
  "SendTemperature": true,  // 新字段，旧文件自动补全
  // ...
}
```

### API 文档参考
- OpenAI GPT-5.1: 不支持 temperature
- OpenAI o1: 不支持 temperature
- 其他模型: 查看对应 API 文档

## 相关文件

- `Models/ApiConfig.cs` - 添加 `SendTemperature` 属性
- `Services/ApiService.cs` - 条件发送 temperature
- `Views/SettingsWindow.xaml` - 添加复选框 UI
- `Views/SettingsWindow.xaml.cs` - 加载/保存逻辑

## 更新日志

**版本 3.9.3**
- ✨ 新增 Temperature 参数发送控制
- 🐛 修复 GPT-5.1 调用错误
- 🎨 优化 UI 交互体验
- 📝 添加 Tooltip 说明

## 参考资源

- [OpenAI API 文档 - Temperature](https://platform.openai.com/docs/api-reference/chat/create#chat-create-temperature)
- [GPT-5.1 模型限制](https://openai.com/index/gpt-5-1/)

