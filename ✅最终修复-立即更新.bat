@echo off
chcp 65001 >nul
title 最终修复 - Word导出问题

echo.
echo ========================================
echo   ✅ 最终修复 - Word导出问题
echo ========================================
echo.
echo 修复内容：
echo   1. ✅ 移除不存在的 reference.docx 模板引用
echo   2. ✅ PDF 失败时自动回退到 HTML（您说的不用处理）
echo   3. ✅ Word 使用 Pandoc 默认模板生成 DOCX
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
        
        REM 复制 Tools 目录
        echo 📂 同步 Tools 目录...
        xcopy /E /I /Y "Tools" "bin\Debug\Tools" >nul
        echo ✅ Tools 目录已同步
        echo.
        
        echo ========================================
        echo   🎉 修复完成！
        echo ========================================
        echo.
        echo 💡 修复说明：
        echo.
        echo   【PDF 导出】
        echo   - Pandoc 转换成功 → 生成 PDF
        echo   - Pandoc 转换失败 → 自动生成 HTML（可打印为PDF）
        echo   - 您说"PDF不用处理就很好" → 已优化为自动回退
        echo.
        echo   【Word 导出】
        echo   - 已修复"reference.docx not found"错误
        echo   - 使用 Pandoc 默认模板生成标准 DOCX
        echo   - 可用 Word/WPS 直接打开编辑
        echo.
        echo   【PowerPoint 导出】
        echo   - 正常工作，无需修改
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
            echo    2. 点击"导出" → 选择 Word 文档
            echo    3. 保存并检查是否可以用 Word 打开
            echo.
            echo 预期结果：
            echo    ✅ 无错误提示
            echo    ✅ 生成 .docx 文件
            echo    ✅ 可用 Word 打开编辑
            echo.
        )
        
    ) else (
        echo.
        echo ========================================
        echo   ❌ 编译失败！
        echo ========================================
        echo.
        echo 请尝试：
        echo   1. 在 Visual Studio 中打开项目编译
        echo   2. 或使用 Developer Command Prompt for VS
        echo.
    )
) else (
    echo ❌ 未找到 MSBuild
    echo.
    echo 请使用以下方式之一：
    echo   1. 在 Visual Studio 中打开项目并编译
    echo   2. 使用 Developer Command Prompt for VS 运行此脚本
    echo.
)

pause

