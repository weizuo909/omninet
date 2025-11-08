@echo off
chcp 65001 >nul
echo ===============================================
echo    ⚡ 快速编译脚本 - v2.7.0
echo ===============================================
echo.

echo 【步骤1】清理缓存...
if exist bin (
    rmdir /s /q bin
    echo ✅ bin 文件夹已删除
) else (
    echo ℹ️  bin 文件夹不存在
)

if exist obj (
    rmdir /s /q obj
    echo ✅ obj 文件夹已删除
) else (
    echo ℹ️  obj 文件夹不存在
)

echo.
echo 【步骤2】开始编译...
echo.

REM 尝试使用 msbuild
where msbuild >nul 2>&1
if %ERRORLEVEL% EQU 0 (
    echo 使用 MSBuild 编译...
    msbuild "AiCallPlatform.sln" /p:Configuration=Debug /t:Rebuild
    if %ERRORLEVEL% EQU 0 (
        echo.
        echo ===============================================
        echo    ✅ 编译成功！
        echo ===============================================
        echo.
        echo 程序位置：bin\Debug\AiCallPlatform.exe
        echo.
        pause
        exit /b 0
    ) else (
        echo.
        echo ❌ 编译失败！
        echo.
        echo 请使用 Visual Studio 打开项目手动编译
        pause
        exit /b 1
    )
) else (
    echo ⚠️  未找到 MSBuild
    echo.
    echo 请使用以下方法之一：
    echo.
    echo 方法1：使用 Visual Studio
    echo   1. 双击打开 AiCallPlatform.sln
    echo   2. 点击菜单：生成 → 清理解决方案
    echo   3. 点击菜单：生成 → 重新生成解决方案
    echo   4. 按 F5 运行
    echo.
    echo 方法2：安装 .NET SDK 后使用命令行
    echo   dotnet build --configuration Debug
    echo.
    pause
    exit /b 1
)






