@echo off
chcp 65001 >nul
title Pandoc 自动下载工具

echo.
echo ========================================
echo   Pandoc 自动下载和配置工具
echo ========================================
echo.

REM 检查是否有 PowerShell
where powershell >nul 2>&1
if %errorlevel% neq 0 (
    echo ❌ 错误：未找到 PowerShell！
    echo.
    echo 请手动下载 Pandoc：
    echo https://github.com/jgm/pandoc/releases/latest
    echo.
    pause
    exit /b 1
)

echo 正在启动 PowerShell 脚本...
echo.

REM 运行 PowerShell 脚本
powershell -ExecutionPolicy Bypass -File "%~dp0下载pandoc.ps1"

if %errorlevel% equ 0 (
    echo.
    echo ✅ 操作成功！
) else (
    echo.
    echo ❌ 操作失败！
    echo.
    echo 请查看上方的错误信息，或手动下载：
    echo https://github.com/jgm/pandoc/releases/latest
)

echo.
pause

