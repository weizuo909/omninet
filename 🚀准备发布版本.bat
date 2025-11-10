@echo off
chcp 65001 > nul
title 准备发布版本 - OMNINET 万智天网

echo.
echo ╔════════════════════════════════════════════════════════════╗
echo ║                                                            ║
echo ║           🚀 准备发布版本 - OMNINET 万智天网                ║
echo ║                                                            ║
echo ╚════════════════════════════════════════════════════════════╝
echo.
echo 【准备工作】
echo   本脚本将：
echo   ✅ 编译 Release 版本
echo   ✅ 清理不必要的文件
echo   ✅ 删除缓存和临时文件
echo   ✅ 创建程序快捷方式
echo   ✅ 准备最终发布包
echo.
echo ═══════════════════════════════════════════════════════════
echo.

REM 检查是否有正在运行的程序实例
tasklist /FI "IMAGENAME eq AiCallPlatform.exe" 2>NUL | find /I /N "AiCallPlatform.exe">NUL
if "%ERRORLEVEL%"=="0" (
    echo [警告] 检测到程序正在运行，正在关闭...
    taskkill /F /IM AiCallPlatform.exe >NUL 2>&1
    timeout /t 2 /nobreak >nul
    echo [完成] 程序已关闭
    echo.
)

echo [步骤 1/6] 清理旧的编译文件...
echo.

REM 清理 bin 和 obj 目录
if exist "bin\Release" (
    echo [清理] bin\Release 目录
    rmdir /s /q "bin\Release" 2>nul
)
if exist "obj\Release" (
    echo [清理] obj\Release 目录
    rmdir /s /q "obj\Release" 2>nul
)
echo.

echo [步骤 2/6] 编译 Release 版本...
echo.

REM 尝试使用MSBuild编译
set BUILD_SUCCESS=0
if exist "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe" (
    "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe" AiCallPlatform.sln /t:Rebuild /p:Configuration=Release /v:minimal /nologo
    if errorlevel 1 (
        echo ❌ 编译失败！
        pause
        exit /b 1
    )
    set BUILD_SUCCESS=1
) else if exist "C:\Program Files (x86)\Microsoft Visual Studio\2019\Community\MSBuild\Current\Bin\MSBuild.exe" (
    "C:\Program Files (x86)\Microsoft Visual Studio\2019\Community\MSBuild\Current\Bin\MSBuild.exe" AiCallPlatform.sln /t:Rebuild /p:Configuration=Release /v:minimal /nologo
    if errorlevel 1 (
        echo ❌ 编译失败！
        pause
        exit /b 1
    )
    set BUILD_SUCCESS=1
) else (
    echo [警告] 未找到MSBuild，请手动编译 Release 版本
    echo.
    choice /C YN /M "是否已手动编译完成 Release 版本"
    if errorlevel 2 (
        echo [退出] 请先编译 Release 版本
        pause
        exit /b 1
    )
    set BUILD_SUCCESS=1
)

if %BUILD_SUCCESS%==0 (
    echo ❌ 编译失败或未找到编译器
    pause
    exit /b 1
)

echo.
echo ✅ 编译成功！
echo.

echo [步骤 3/6] 清理不必要的文件...
echo.

cd bin\Release

REM 删除不必要的文件
echo [删除] 删除 .pdb 调试文件...
del /q *.pdb 2>nul

echo [删除] 删除 .xml 文档文件...
del /q *.xml 2>nul

echo [删除] 删除 .config 配置文件...
del /q *.vshost.* 2>nul

echo [删除] 删除缓存文件...
if exist ".vs" rmdir /s /q ".vs" 2>nul
if exist "Temp" rmdir /s /q "Temp" 2>nul
if exist "Cache" rmdir /s /q "Cache" 2>nul

echo [删除] 删除日志文件...
del /q *.log 2>nul

REM 清理 Chrome 缓存（保留核心文件）
if exist "Chrome" (
    echo [清理] Chrome 缓存目录...
    if exist "Chrome\Cache" rmdir /s /q "Chrome\Cache" 2>nul
    if exist "Chrome\Code Cache" rmdir /s /q "Chrome\Code Cache" 2>nul
    if exist "Chrome\GPUCache" rmdir /s /q "Chrome\GPUCache" 2>nul
    if exist "Chrome\Service Worker" rmdir /s /q "Chrome\Service Worker" 2>nul
)

REM 清理 ChromeHeadlessShell 缓存
if exist "ChromeHeadlessShell" (
    echo [清理] ChromeHeadlessShell 缓存目录...
    if exist "ChromeHeadlessShell\Cache" rmdir /s /q "ChromeHeadlessShell\Cache" 2>nul
    if exist "ChromeHeadlessShell\Code Cache" rmdir /s /q "ChromeHeadlessShell\Code Cache" 2>nul
)

REM 清理本地 Chromium 下载缓存（PDF导出用）
if exist "%USERPROFILE%\.local-chromium" (
    echo [提示] 检测到本地 Chromium 缓存（约150MB）
    echo        这是 PDF 导出功能需要的，建议保留
    choice /C YN /M "是否删除本地 Chromium 缓存（用户首次使用PDF功能会重新下载）"
    if errorlevel 2 (
        echo [保留] 保留本地 Chromium 缓存
    ) else (
        echo [删除] 删除本地 Chromium 缓存...
        rmdir /s /q "%USERPROFILE%\.local-chromium" 2>nul
    )
)

echo.
echo ✅ 清理完成！
echo.

echo [步骤 4/6] 创建程序快捷方式...
echo.

REM 使用 PowerShell 创建快捷方式
powershell -Command "$WshShell = New-Object -ComObject WScript.Shell; $Shortcut = $WshShell.CreateShortcut('%cd%\启动 OMNINET.lnk'); $Shortcut.TargetPath = '%cd%\AiCallPlatform.exe'; $Shortcut.WorkingDirectory = '%cd%'; $Shortcut.Description = '启动 OMNINET - 万智天网'; $Shortcut.IconLocation = '%cd%\AiCallPlatform.exe,0'; $Shortcut.Save()" 2>nul

if exist "启动 OMNINET.lnk" (
    echo ✅ 快捷方式创建成功：启动 OMNINET.lnk
) else (
    echo ⚠️  快捷方式创建失败（可能需要管理员权限）
)

echo.

echo [步骤 5/6] 复制必要文件...
echo.

REM 确保 Tools 目录存在
if not exist "Tools\pandoc" (
    if exist "..\..\Tools\pandoc" (
        echo [复制] 复制 Tools 目录...
        xcopy "..\..\Tools" "Tools\" /E /I /Y /Q >nul
        echo ✅ Tools 目录已复制
    ) else (
        echo ⚠️  未找到 Tools 目录
    )
) else (
    echo ✅ Tools 目录已存在
)

echo.

echo [步骤 6/6] 生成文件清单...
echo.

REM 生成文件清单
echo OMNINET 万智天网 - 发布文件清单 > 文件清单.txt
echo 生成时间：%date% %time% >> 文件清单.txt
echo. >> 文件清单.txt
echo ═══════════════════════════════════════ >> 文件清单.txt
echo. >> 文件清单.txt
dir /b /s >> 文件清单.txt

echo ✅ 文件清单已生成：文件清单.txt
echo.

cd ..\..

echo ═══════════════════════════════════════════════════════════
echo.
echo 🎉 发布准备完成！
echo.
echo ═══════════════════════════════════════════════════════════
echo.
echo 【发布包位置】
echo   📁 bin\Release\
echo.
echo 【包含内容】
echo   ✅ AiCallPlatform.exe          - 主程序
echo   ✅ 启动 OMNINET.lnk            - 快捷方式
echo   ✅ *.dll                       - 依赖库
echo   ✅ app_icon.ico                - 图标文件
echo   ✅ app_logo.png / app_logo_small.png - Logo文件
echo   ✅ Data\                       - 数据目录
echo   ✅ Tools\pandoc\               - Pandoc工具（Word/PPT导出）
echo   ✅ Chrome\ / ChromeHeadlessShell\ - PDF导出引擎
echo.
echo 【首次运行功能】
echo   ✨ 自动创建桌面快捷方式
echo   ✨ 自动添加到开始菜单
echo   ✨ 显示欢迎提示
echo.
echo 【清理内容】
echo   ❌ .pdb 调试文件
echo   ❌ .xml 文档文件
echo   ❌ .config 配置文件
echo   ❌ 缓存和临时文件
echo   ❌ 日志文件
echo.
echo 【发布建议】
echo   1. 测试所有功能是否正常
echo   2. 压缩 bin\Release 目录
echo   3. 命名为：OMNINET-万智天网-v3.5.5.zip
echo   4. 上传到分发平台
echo.
echo ═══════════════════════════════════════════════════════════
echo.

REM 询问是否打开发布目录
choice /C YN /M "是否打开发布目录"
if errorlevel 2 goto end
explorer "bin\Release"

:end
echo.
echo 【下一步操作】
echo.
echo 1. 进入 bin\Release 目录
echo 2. 测试运行 AiCallPlatform.exe
echo 3. 验证所有功能正常
echo 4. 打包发布
echo.
pause


