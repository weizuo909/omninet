# 安装 WebView2 NuGet 包

## 方法 1: Visual Studio Package Manager（推荐）

### 步骤 1: 打开 NuGet 包管理器
1. 在 Visual Studio 中右键点击项目 `AiCallPlatform`
2. 选择 **"管理 NuGet 程序包"**

### 步骤 2: 搜索并安装
1. 点击 **"浏览"** 标签
2. 在搜索框输入: `Microsoft.Web.WebView2`
3. 选择 `Microsoft.Web.WebView2` 包
4. 点击右侧的 **"安装"** 按钮
5. 在弹出的预览窗口点击 **"确定"**
6. 接受许可协议

### 步骤 3: 验证安装
安装完成后，在 "已安装" 标签中应该能看到：
- ✅ Microsoft.Web.WebView2 (版本 1.0.xxxx)

---

## 方法 2: Package Manager Console

### 步骤 1: 打开控制台
在 Visual Studio 中：
- 菜单栏: **工具 -> NuGet 包管理器 -> 程序包管理器控制台**

### 步骤 2: 运行安装命令
在控制台中输入：
```powershell
Install-Package Microsoft.Web.WebView2
```

等待安装完成。

---

## 方法 3: 手动编辑并还原

### 步骤 1: 确认 packages.config
确认文件 `packages.config` 已包含：
```xml
<package id="Microsoft.Web.WebView2" version="1.0.2792.45" targetFramework="net472" />
```

### 步骤 2: 还原包
在 Visual Studio 中：
1. 右键点击**解决方案**（不是项目）
2. 选择 **"还原 NuGet 程序包"**
3. 等待还原完成

---

## 验证安装成功

### 检查引用
在解决方案资源管理器中展开 **"引用"** 节点，应该看到：
- ✅ Microsoft.Web.WebView2.Core
- ✅ Microsoft.Web.WebView2.WinForms  
- ✅ Microsoft.Web.WebView2.Wpf

### 检查 packages 目录
项目根目录下的 `packages` 文件夹中应该有：
```
packages/
  └── Microsoft.Web.WebView2.1.0.2792.45/
      ├── lib/
      │   └── net462/
      │       ├── Microsoft.Web.WebView2.Core.dll
      │       ├── Microsoft.Web.WebView2.WinForms.dll
      │       └── Microsoft.Web.WebView2.Wpf.dll
      └── ... (其他文件)
```

---

## 编译项目

安装完成后：
1. **生成 -> 清理解决方案**
2. **生成 -> 生成解决方案** (Ctrl+Shift+B)
3. 应该能成功编译，没有错误

---

## 常见问题

### Q: 提示"无法连接到远程服务器"
**A**: 检查网络连接，或更换 NuGet 源：
1. 工具 -> 选项 -> NuGet 包管理器 -> 程序包源
2. 添加国内镜像源（如阿里云）：
   - 名称: `Aliyun`
   - 源: `https://mirrors.aliyun.com/nuget/v3/index.json`

### Q: 提示"包不兼容"
**A**: 确认项目目标框架：
1. 右键项目 -> 属性
2. 目标框架应为 **.NET Framework 4.7.2** 或更高

### Q: 安装后仍然报错
**A**: 清理并重新生成：
```
生成 -> 清理解决方案
关闭 Visual Studio
删除 bin 和 obj 文件夹
重新打开项目
生成 -> 生成解决方案
```

---

## 下一步

安装成功后，继续参考 **快速开始-WebView2改造.md** 运行和测试程序。

