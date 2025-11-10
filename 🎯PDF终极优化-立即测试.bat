@echo off
chcp 65001 > nul
title PDF终极优化 - 立即测试

echo.
echo ╔════════════════════════════════════════════════════════════╗
echo ║                                                            ║
echo ║           🎯 PDF导出终极优化 - 立即测试                    ║
echo ║                                                            ║
echo ╚════════════════════════════════════════════════════════════╝
echo.
echo 【优化内容】
echo   ✅ 页脚优化：每页都显示页脚 + 自动页码
echo   ✅ 图片优化：独立容器 + 清晰间隔 + 背景边框
echo   ✅ 布局优化：标准A4边距（上下20mm，左右15mm）
echo   ✅ 空白页优化：移除最后的多余空白页
echo   ✅ 表格优化：专业样式 + 斑马纹 + 彩色表头
echo   ✅ 分页控制：消息/图片/代码/表格不跨页断开
echo.
echo ═══════════════════════════════════════════════════════════
echo.

REM 检查是否有正在运行的程序实例
tasklist /FI "IMAGENAME eq AiCallPlatform.exe" 2>NUL | find /I /N "AiCallPlatform.exe">NUL
if "%ERRORLEVEL%"=="0" (
    echo [提示] 检测到程序正在运行，正在关闭...
    taskkill /F /IM AiCallPlatform.exe >NUL 2>&1
    timeout /t 2 /nobreak >nul
    echo [完成] 程序已关闭
    echo.
)

echo [步骤 1/3] 正在编译项目...
echo.

REM 尝试使用MSBuild编译（Release模式）
if exist "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe" (
    "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe" AiCallPlatform.sln /t:Rebuild /p:Configuration=Release /v:minimal /nologo
) else if exist "C:\Program Files (x86)\Microsoft Visual Studio\2019\Community\MSBuild\Current\Bin\MSBuild.exe" (
    "C:\Program Files (x86)\Microsoft Visual Studio\2019\Community\MSBuild\Current\Bin\MSBuild.exe" AiCallPlatform.sln /t:Rebuild /p:Configuration=Release /v:minimal /nologo
) else (
    echo [警告] 未找到MSBuild，尝试使用Visual Studio开发者命令提示符...
    call "%ProgramFiles(x86)%\Microsoft Visual Studio\2019\Community\Common7\Tools\VsDevCmd.bat" 2>nul
    if errorlevel 1 (
        call "%ProgramFiles%\Microsoft Visual Studio\2022\Community\Common7\Tools\VsDevCmd.bat" 2>nul
    )
    msbuild AiCallPlatform.sln /t:Rebuild /p:Configuration=Release /v:minimal /nologo
)

if errorlevel 1 (
    echo.
    echo ❌ 编译失败！
    echo.
    echo 【可能的原因】
    echo   1. Visual Studio未正确安装
    echo   2. 缺少必要的NuGet包
    echo   3. 代码存在错误
    echo.
    echo 【解决方案】
    echo   请在Visual Studio中打开项目并手动编译
    echo.
    pause
    exit /b 1
)

echo.
echo ✅ 编译成功！
echo.

echo [步骤 2/3] 检查PuppeteerSharp...
echo.

REM 检查PuppeteerSharp包
if exist "packages\PuppeteerSharp.*" (
    echo ✅ PuppeteerSharp已安装
) else (
    echo ⚠️  未检测到PuppeteerSharp包
    echo    首次使用PDF导出时会自动下载Chrome引擎
)
echo.

echo [步骤 3/3] 同步工具目录...
echo.

REM 同步Tools目录到Release
if exist "bin\Release\Tools" (
    echo [提示] 清理旧的Tools目录...
    rmdir /s /q "bin\Release\Tools" 2>nul
)

if exist "Tools" (
    echo [提示] 复制Tools目录到Release...
    xcopy "Tools" "bin\Release\Tools\" /E /I /Y /Q >nul
    echo ✅ Tools目录已同步
) else (
    echo [提示] 未找到Tools目录（可选）
)
echo.

echo ═══════════════════════════════════════════════════════════
echo.
echo 🎉 准备完成！可以开始测试了
echo.
echo ═══════════════════════════════════════════════════════════
echo.
echo 【测试步骤】
echo.
echo   1️⃣  运行程序
echo      └─ 即将自动启动...
echo.
echo   2️⃣  选择对话
echo      ├─ 建议选择包含图片的对话（测试图片布局）
echo      └─ 或选择包含表格的对话（测试表格样式）
echo.
echo   3️⃣  导出PDF
echo      ├─ 点击"导出"按钮
echo      ├─ 选择"PDF文档"
echo      └─ 选择保存位置
echo.
echo   4️⃣  首次使用提示
echo      ├─ 如果是首次使用PDF导出
echo      ├─ 会自动下载Chrome引擎（约150MB）
echo      └─ 可能需要2-5分钟，请耐心等待
echo.
echo   5️⃣  验证效果
echo      ├─ [✓] 封面显示正常
echo      ├─ [✓] 目录页有页脚
echo      ├─ [✓] 所有内容页都有页脚
echo      ├─ [✓] 页码正确且连续（2, 3, 4...）
echo      ├─ [✓] 图片有独立容器（浅灰背景+边框）
echo      ├─ [✓] 图片之间间隔清晰
echo      ├─ [✓] 页边距统一
echo      └─ [✓] 无空白页（最后一页是内容）
echo.
echo ═══════════════════════════════════════════════════════════
echo.

REM 询问是否立即运行
choice /C YN /M "是否立即运行程序进行测试"
if errorlevel 2 goto :end
if errorlevel 1 goto :run

:run
echo.
echo [启动] 正在启动程序...
echo.
start "" "bin\Release\AiCallPlatform.exe"
timeout /t 2 /nobreak >nul
echo.
echo ✅ 程序已启动！
echo.
echo 【提示】
echo   - 选择包含图片的对话进行测试
echo   - 导出为PDF后仔细查看效果
echo   - 验证所有优化项是否生效
echo.
goto :end

:end
echo.
echo 【需要帮助？】
echo   查看详细说明：📘PDF导出终极优化说明.md
echo.
pause

