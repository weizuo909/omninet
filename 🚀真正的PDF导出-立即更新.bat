@echo off
chcp 65001 >nul
title 真正的PDF导出 - PuppeteerSharp方案

echo.
echo ========================================
echo   🚀 真正的PDF导出升级
echo ========================================
echo.
echo 重大升级：
echo   ✅ 生成真正的PDF文件（不再是HTML）
echo   ✅ 基于Chrome引擎（PuppeteerSharp）
echo   ✅ 一键导出，无需用户手动操作
echo   ✅ 完美保留所有格式和样式
echo   ✅ 100%%开源免费（MIT许可）
echo.
echo 技术架构：
echo   • PuppeteerSharp：Chrome Headless的.NET实现
echo   • Chromium引擎：生成高质量PDF
echo   • 自动下载：首次使用自动下载Chromium（约150MB）
echo   • 零配置：无需安装LaTeX或Pandoc PDF功能
echo.

REM 检查程序是否在运行
tasklist /FI "IMAGENAME eq AiCallPlatform.exe" 2>NUL | find /I /N "AiCallPlatform.exe">NUL
if "%ERRORLEVEL%"=="0" (
    echo ⚠️  检测到程序正在运行！
    echo.
    choice /C YN /M "是否强制关闭程序？(Y=是, N=否，手动关闭后继续)"
    if errorlevel 2 (
        echo.
        echo 请手动关闭程序后按任意键继续...
        pause >nul
    ) else (
        echo.
        echo 正在关闭程序...
        taskkill /F /IM AiCallPlatform.exe >nul 2>&1
        timeout /t 2 >nul
        echo ✅ 程序已关闭
    )
)

echo.
echo ========================================
echo   步骤 1：安装 PuppeteerSharp
echo ========================================
echo.

REM 检查是否有 Visual Studio
where devenv >nul 2>&1
if %errorlevel% equ 0 (
    echo ✅ 检测到 Visual Studio
    echo.
    echo 请执行以下操作：
    echo   1. 在 Visual Studio 中打开项目
    echo   2. 右键点击项目 → 管理 NuGet 程序包
    echo   3. 搜索 "PuppeteerSharp"
    echo   4. 安装 PuppeteerSharp（版本 18.0.1 或更高）
    echo   5. 然后重新运行此脚本继续
    echo.
    choice /C YN /M "已安装 PuppeteerSharp？(Y=是继续, N=否等待)"
    if errorlevel 2 (
        echo.
        echo 请安装完成后重新运行此脚本！
        pause
        exit /b 0
    )
) else (
    echo ℹ️  未检测到 Visual Studio
    echo.
    echo 请手动安装 PuppeteerSharp：
    echo   方法 1：使用 Visual Studio
    echo     1. 打开项目
    echo     2. 工具 → NuGet 包管理器 → 管理解决方案的 NuGet 程序包
    echo     3. 搜索并安装 "PuppeteerSharp"
    echo.
    echo   方法 2：使用命令行（如果有 dotnet CLI）
    echo     dotnet add package PuppeteerSharp
    echo.
    choice /C YN /M "已安装 PuppeteerSharp？(Y=是继续, N=否等待)"
    if errorlevel 2 (
        echo.
        echo 请安装完成后重新运行此脚本！
        pause
        exit /b 0
    )
)

echo.
echo ========================================
echo   步骤 2：编译项目
echo ========================================
echo.

where msbuild >nul 2>&1
if %errorlevel% equ 0 (
    echo 🔨 使用 MSBuild 编译...
    echo.
    msbuild AiCallPlatform.csproj /t:Build /p:Configuration=Debug /v:minimal /nologo
    
    if %errorlevel% equ 0 (
        echo.
        echo ========================================
        echo   ✅ 编译成功！
        echo ========================================
        echo.
        
        echo ========================================
        echo   🎉 升级完成！
        echo ========================================
        echo.
        echo 📊 真正的PDF导出新特性：
        echo.
        echo   【一键生成真正的PDF】
        echo   - 点击导出 → 选择PDF
        echo   - 直接保存为 .pdf 文件
        echo   - 无需任何后续操作
        echo   - 立即得到专业PDF文档
        echo.
        echo   【高质量输出】
        echo   - 基于Chrome引擎
        echo   - 完美渲染HTML/CSS
        echo   - 保留所有格式
        echo   - 支持代码高亮和图片
        echo.
        echo   【首次使用提示】
        echo   - 首次使用会自动下载Chromium
        echo   - 大小约150MB，请耐心等待
        echo   - 下载完成后永久可用
        echo   - 后续使用无需下载
        echo.
        echo   【零配置零依赖】
        echo   - 不需要LaTeX
        echo   - 不需要Pandoc PDF功能
        echo   - 不需要安装任何额外软件
        echo   - 开箱即用
        echo.
        echo ========================================
        echo   🧪 立即测试
        echo ========================================
        echo.
        
        choice /C YN /M "是否立即运行程序测试？(Y=是, N=否)"
        if not errorlevel 2 (
            echo.
            echo 🚀 启动程序...
            start "" "bin\Debug\AiCallPlatform.exe"
            echo.
            echo ✅ 程序已启动！
            echo.
            echo 📋 测试步骤：
            echo    1. 选择任意对话
            echo    2. 点击"导出" → 选择 PDF 文档
            echo    3. 选择保存位置（会保存为 .pdf）
            echo    4. 等待生成（首次使用会下载Chromium，约150MB）
            echo    5. 用PDF阅读器打开查看结果
            echo.
            echo 预期结果：
            echo    ✅ 直接得到 .pdf 文件
            echo    ✅ 可以用Adobe、Edge、Chrome等任何PDF阅读器打开
            echo    ✅ 精美的封面、目录、内容
            echo    ✅ 完整保留所有格式
            echo.
            echo ⏰ 首次使用提示：
            echo    如果看到"正在下载Chromium"提示，请耐心等待
            echo    下载完成后，以后就不需要再次下载了
            echo.
        )
        
    ) else (
        echo.
        echo ========================================
        echo   ❌ 编译失败！
        echo ========================================
        echo.
        echo 可能原因：
        echo   1. PuppeteerSharp 未正确安装
        echo   2. packages.config 未更新
        echo.
        echo 解决方案：
        echo   1. 在 Visual Studio 中打开项目
        echo   2. 管理 NuGet 程序包 → 搜索 PuppeteerSharp
        echo   3. 安装后重新编译
        echo.
    )
) else (
    echo ❌ 未找到 MSBuild
    echo.
    echo 请使用以下方式：
    echo   1. 在 Visual Studio 中打开项目并编译
    echo   2. 或使用 Developer Command Prompt for VS 运行此脚本
    echo.
)

pause


