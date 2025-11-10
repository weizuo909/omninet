@echo off
chcp 65001 >nul
title 修复 Pandoc 参数并重新编译

echo.
echo ========================================
echo   修复 Pandoc 参数错误
echo ========================================
echo.

REM 检查程序是否在运行
tasklist /FI "IMAGENAME eq AiCallPlatform.exe" 2>NUL | find /I /N "AiCallPlatform.exe">NUL
if "%ERRORLEVEL%"=="0" (
    echo ⚠️  检测到程序正在运行
    echo.
    echo 请先关闭 AiCallPlatform.exe 程序，然后按任意键继续...
    pause >nul
    
    REM 再次检查
    tasklist /FI "IMAGENAME eq AiCallPlatform.exe" 2>NUL | find /I /N "AiCallPlatform.exe">NUL
    if "%ERRORLEVEL%"=="0" (
        echo ❌ 程序仍在运行，无法编译！
        echo.
        pause
        exit /b 1
    )
)

echo ✅ 程序未运行，可以编译
echo.

REM 复制修复后的文件
echo 📋 复制修复后的文件...
xcopy /Y "Services\PandocService.cs" "obj\Debug\" >nul 2>&1

REM 尝试使用 MSBuild 编译
echo 🔨 正在编译项目...
echo.

where msbuild >nul 2>&1
if %errorlevel% equ 0 (
    echo 使用 MSBuild 编译...
    msbuild AiCallPlatform.csproj /t:Build /p:Configuration=Debug /v:minimal /nologo
    
    if %errorlevel% equ 0 (
        echo.
        echo ========================================
        echo   ✅ 编译成功！
        echo ========================================
        echo.
        
        REM 复制 Tools 目录
        echo 📂 复制 Tools 目录到输出...
        xcopy /E /I /Y "Tools" "bin\Debug\Tools" >nul
        
        echo.
        echo ✨ 修复已完成！现在可以重新测试导出功能。
        echo.
        echo 💡 下一步：
        echo    1. 运行程序：bin\Debug\AiCallPlatform.exe
        echo    2. 测试导出：PDF / Word / PowerPoint
        echo    3. 验证文件可正常打开
        echo.
    ) else (
        echo.
        echo ❌ 编译失败！
        echo.
        echo 请检查错误信息或使用 Visual Studio 编译。
        echo.
    )
) else (
    echo ⚠️  未找到 MSBuild
    echo.
    echo 请使用以下方式之一：
    echo   1. 在 Visual Studio 中打开项目并编译
    echo   2. 使用 Developer Command Prompt for VS
    echo.
)

pause

