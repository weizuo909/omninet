# ✅ 快速安装 PuppeteerSharp

## 🎯 目标

安装 PuppeteerSharp 库，实现真正的PDF导出功能。

---

## 📦 方法1：Visual Studio（最简单）

### 步骤（1分钟完成）

1. **打开项目**
   - 双击 `AiCallPlatform.sln`
   - 等待Visual Studio打开

2. **打开NuGet包管理器**
   - 方式A：右键项目名称 → "管理 NuGet 程序包"
   - 方式B：工具 → NuGet包管理器 → 管理解决方案的NuGet程序包

3. **搜索并安装**
   ```
   1. 点击"浏览"选项卡
   2. 在搜索框输入：PuppeteerSharp
   3. 选择 "PuppeteerSharp" by hardkoded
   4. 版本：18.0.1 或更高
   5. 点击"安装"按钮
   6. 在弹出的对话框中点击"我接受"
   7. 等待安装完成（约10秒）
   ```

4. **编译项目**
   - 按 `Ctrl + Shift + B`
   - 或：生成 → 生成解决方案

5. **完成！**
   - 看到"生成成功"提示即可

---

## 📦 方法2：Package Manager Console

### 步骤（30秒完成）

1. **打开控制台**
   - Visual Studio → 工具 → NuGet包管理器 → 程序包管理器控制台

2. **运行命令**
   ```powershell
   Install-Package PuppeteerSharp
   ```

3. **等待安装**
   - 看到"已成功安装..."提示

4. **编译项目**
   - 按 `Ctrl + Shift + B`

---

## 📦 方法3：.NET CLI（开发者）

### 步骤（20秒完成）

1. **打开终端**
   - 在项目目录打开PowerShell或CMD

2. **运行命令**
   ```bash
   dotnet add package PuppeteerSharp
   ```

3. **编译**
   ```bash
   dotnet build
   ```

---

## 📦 方法4：手动编辑（高级）

### 步骤

1. **编辑 packages.config**
   - 已自动添加（无需手动）：
   ```xml
   <package id="PuppeteerSharp" version="18.0.1" targetFramework="net472" />
   ```

2. **恢复包**
   ```bash
   nuget restore
   ```
   或
   ```bash
   dotnet restore
   ```

---

## 🚀 一键安装+编译

### 使用更新脚本

**双击运行**：
```
🚀真正的PDF导出-立即更新.bat
```

脚本会：
1. 提示安装 PuppeteerSharp
2. 等待确认
3. 自动编译
4. 提供测试选项

---

## ✅ 验证安装

### 检查1：查看引用

在Visual Studio中：
1. 展开项目 → 引用
2. 查找 `PuppeteerSharp`
3. 如果看到，说明已安装

### 检查2：编译测试

```
按 Ctrl + Shift + B
```

如果编译成功，说明安装正确！

### 检查3：运行程序

1. 按 `F5` 运行
2. 选择对话 → 导出 → PDF
3. 如果能导出，说明完美！

---

## ❓ 常见问题

### Q: 提示找不到包？

**A**: 检查NuGet源

1. 工具 → 选项 → NuGet包管理器 → 包源
2. 确保 `nuget.org` 已启用
3. 地址：`https://api.nuget.org/v3/index.json`

### Q: 安装很慢？

**A**: 网络问题

**解决方案**：
1. 使用VPN或代理
2. 或使用国内NuGet镜像
3. 或等待一段时间后重试

### Q: 安装失败？

**A**: 清理缓存

```powershell
# 清理NuGet缓存
dotnet nuget locals all --clear

# 重新安装
Install-Package PuppeteerSharp
```

### Q: 编译报错？

**A**: 检查依赖

确保安装了以下依赖：
- ✅ Markdig
- ✅ Newtonsoft.Json
- ✅ PuppeteerSharp

如果缺失，使用方法1重新安装。

---

## 📊 安装信息

### 包信息

- **名称**：PuppeteerSharp
- **作者**：hardkoded
- **许可证**：MIT
- **版本**：18.0.1+
- **大小**：约3 MB
- **依赖**：会自动安装

### 额外下载

**首次使用时**：
- 自动下载 Chromium
- 大小：约150 MB
- 位置：`%USERPROFILE%\.local-chromium`
- 仅下载一次

---

## 🎉 安装完成后

### 测试步骤

1. **运行程序**
   - 按 `F5` 或 `Ctrl + F5`

2. **导出PDF**
   - 选择任意对话
   - 点击"导出" → "PDF文档"
   - 选择保存位置

3. **首次使用**
   - 会看到"正在下载Chromium"提示
   - 等待约2-5分钟（取决于网速）
   - 下载完成后自动生成PDF

4. **后续使用**
   - 无需再次下载
   - 2-5秒即可生成PDF

### 预期效果

- ✅ 直接生成 `.pdf` 文件
- ✅ 可用任何PDF阅读器打开
- ✅ 精美的封面和目录
- ✅ 完整的格式保留

---

## 📞 需要帮助？

如果遇到问题：

1. **查看详细文档**：
   - `📘真正的PDF导出-PuppeteerSharp方案.md`

2. **运行更新脚本**：
   - `🚀真正的PDF导出-立即更新.bat`
   - 脚本会提供详细指引

3. **检查编译错误**：
   - 查看Visual Studio的错误列表
   - 根据提示修复

---

**祝安装顺利！** 🚀

安装完成后，您就可以享受真正的一键PDF导出功能了！


