@echo off
chcp 65001 >nul
title 修复UI卡顿问题 - 立即编译

echo.
echo ========================================
echo   🔥 修复UI卡顿问题
echo ========================================
echo.
echo 问题：点击导出PDF后界面卡住不动
echo.
echo 原因分析：
echo   ❌ 使用了 .Wait() 同步等待异步操作
echo   ❌ 阻塞了UI线程（WPF主线程）
echo   ❌ 导致界面无响应
echo.
echo 修复方案：
echo   ✅ 使用 Task.Run 在后台线程执行导出
echo   ✅ 显示进度提示窗口
echo   ✅ 使用 ContinueWith 处理完成回调
echo   ✅ 通过 Dispatcher.Invoke 更新UI
echo.
echo 新增特性：
echo   🚀 实时进度提示窗口
echo   🚀 首次使用特别提示（下载Chromium）
echo   🚀 后台执行，UI完全响应
echo   🚀 详细的错误提示
echo.

REM 检查程序是否在运行
tasklist /FI "IMAGENAME eq AiCallPlatform.exe" 2>NUL | find /I /N "AiCallPlatform.exe">NUL
if "%ERRORLEVEL%"=="0" (
    echo ⚠️  检测到程序正在运行！
    echo.
    echo 正在强制关闭...
    taskkill /F /IM AiCallPlatform.exe >nul 2>&1
    timeout /t 2 >nul
    echo ✅ 程序已关闭
    echo.
)

echo ========================================
echo   开始编译...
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
        echo   🎉 修复完成！
        echo ========================================
        echo.
        echo 📊 修复内容：
        echo.
        echo   【后台执行】
        echo   - PDF导出在后台线程执行
        echo   - UI线程完全响应
        echo   - 可以继续操作其他功能
        echo.
        echo   【进度提示】
        echo   - 显示"正在生成PDF文档..."
        echo   - 首次使用提示下载Chromium
        echo   - 进度条动画显示
        echo.
        echo   【错误处理】
        echo   - 捕获所有异常
        echo   - 显示详细错误信息
        echo   - 自动关闭进度窗口
        echo.
        echo   【用户体验】
        echo   - 界面永不卡顿
        echo   - 实时反馈进度
        echo   - 完成后自动提示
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
            echo.
            echo    1️⃣  选择任意对话
            echo    2️⃣  点击"导出" → 选择 PDF 文档
            echo    3️⃣  选择保存位置
            echo    4️⃣  观察进度提示窗口
            echo.
            echo 预期结果：
            echo.
            echo    ✅ 点击导出后立即显示进度窗口
            echo    ✅ 主界面仍可响应（不卡顿）
            echo    ✅ 进度条动画正常运行
            echo    ✅ 首次使用显示"正在下载Chrome引擎"
            echo    ✅ 后续使用显示"正在处理中"
            echo    ✅ 完成后自动关闭进度窗口
            echo    ✅ 显示成功提示并询问是否打开
            echo.
            echo 📝 首次使用提示：
            echo.
            echo    如果是第一次导出PDF，会看到：
            echo    "首次使用需要下载Chrome引擎（约150MB）"
            echo    "可能需要2-5分钟，请耐心等待..."
            echo.
            echo    下载期间：
            echo    • 进度窗口会一直显示
            echo    • 进度条持续动画
            echo    • 主界面可以响应
            echo    • 可以最小化窗口等待
            echo.
            echo    下载完成后：
            echo    • 自动开始生成PDF
            echo    • 2-5秒即可完成
            echo    • 显示成功提示
            echo.
            echo 🔍 测试要点：
            echo.
            echo    重点测试1：UI响应性
            echo    • 点击导出后，尝试移动主窗口
            echo    • 尝试点击其他按钮
            echo    • 主界面应该完全响应，不卡顿
            echo.
            echo    重点测试2：进度提示
            echo    • 进度窗口应该立即显示
            echo    • 进度条应该有动画效果
            echo    • 提示文字清晰易懂
            echo.
            echo    重点测试3：完成处理
            echo    • PDF生成完成后进度窗口自动关闭
            echo    • 显示成功提示对话框
            echo    • 可以选择立即打开PDF
            echo.
            echo ========================================
            echo.
        ) else (
            echo.
            echo 💡 后续手动测试时，注意观察：
            echo    - 界面是否卡顿（应该不会）
            echo    - 进度提示是否显示（应该显示）
            echo    - 导出是否成功（应该成功）
            echo.
        )
        
    ) else (
        echo.
        echo ========================================
        echo   ❌ 编译失败！
        echo ========================================
        echo.
        echo 请检查错误信息，或在 Visual Studio 中编译查看详细错误。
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


