@echo off
chcp 65001 >nul
echo.
echo ╔═══════════════════════════════════════╗
echo ║   正在编译 AiCallPlatform v2.9.2     ║
echo ╚═══════════════════════════════════════╝
echo.

echo [1/2] 清理缓存...
if exist bin (
    rmdir /s /q bin
    echo ✓ bin 已删除
)
if exist obj (
    rmdir /s /q obj
    echo ✓ obj 已删除
)
echo.

echo [2/2] 编译项目...
"C:\Program Files\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\MSBuild.exe" AiCallPlatform.sln /t:Rebuild /p:Configuration=Release /v:minimal

if %errorlevel% equ 0 (
    echo.
    echo ╔═══════════════════════════════════════╗
    echo ║   ✅ 编译成功！                      ║
    echo ╚═══════════════════════════════════════╝
    echo.
    echo 可执行文件: bin\Release\AiCallPlatform.exe
    echo.
) else (
    echo.
    echo ╔═══════════════════════════════════════╗
    echo ║   ❌ 编译失败！                      ║
    echo ╚═══════════════════════════════════════╝
    echo.
)

pause

