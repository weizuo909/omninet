@echo off
chcp 65001 >nul
echo ========================================
echo   OMNINET 编译和测试脚本
echo   导出功能升级版 v3.5.3
echo ========================================
echo.

:: 检查MSBuild
echo [1/5] 检查编译环境...
where msbuild >nul 2>&1
if %errorlevel% neq 0 (
    echo ❌ 未找到MSBuild，正在尝试使用Visual Studio的MSBuild...
    
    :: 尝试VS 2022
    if exist "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe" (
        set "MSBUILD=C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe"
        goto :found
    )
    
    :: 尝试VS 2019
    if exist "C:\Program Files (x86)\Microsoft Visual Studio\2019\Community\MSBuild\Current\Bin\MSBuild.exe" (
        set "MSBUILD=C:\Program Files (x86)\Microsoft Visual Studio\2019\Community\MSBuild\Current\Bin\MSBuild.exe"
        goto :found
    )
    
    echo ❌ 未找到MSBuild，请先安装Visual Studio或.NET Framework SDK
    pause
    exit /b 1
) else (
    set "MSBUILD=msbuild"
)

:found
echo ✅ 找到MSBuild

:: 清理旧的编译文件
echo.
echo [2/5] 清理旧的编译文件...
if exist "bin\Debug" rmdir /s /q "bin\Debug" >nul 2>&1
if exist "obj\Debug" rmdir /s /q "obj\Debug" >nul 2>&1
echo ✅ 清理完成

:: 还原NuGet包
echo.
echo [3/5] 还原NuGet包...
echo ⚠️ 注意：首次编译需要下载NuGet包，可能需要几分钟...
"%MSBUILD%" AiCallPlatform.sln /t:Restore /p:Configuration=Debug /verbosity:minimal
if %errorlevel% neq 0 (
    echo ❌ NuGet包还原失败，尝试继续编译...
) else (
    echo ✅ NuGet包还原成功
)

:: 编译项目
echo.
echo [4/5] 编译项目...
"%MSBUILD%" AiCallPlatform.sln /p:Configuration=Debug /verbosity:minimal
if %errorlevel% neq 0 (
    echo.
    echo ❌ 编译失败！请检查错误信息。
    echo.
    pause
    exit /b 1
)
echo ✅ 编译成功！

:: 运行程序
echo.
echo [5/5] 启动程序...
echo.
echo ========================================
echo   🎉 编译成功！正在启动程序...
echo ========================================
echo.
echo 💡 测试导出功能的步骤：
echo   1. 创建一个新对话
echo   2. 发送几条消息（可以包含图片）
echo   3. 在左侧点击「📥 导出」按钮
echo   4. 选择导出格式并测试
echo.
echo 📄 支持的导出格式：
echo   ✅ PDF格式（专业文档）
echo   ✅ Word格式（可编辑文档）
echo   ✅ PowerPoint格式（精美演示）
echo   ✅ HTML格式（网页格式）
echo   ✅ Markdown格式（纯文本）
echo   ✅ 纯文本格式（简洁格式）
echo   ✅ 仅导出图片（批量保存）
echo.
pause
start "" "bin\Debug\AiCallPlatform.exe"

echo.
echo 程序已启动！
echo.
pause

