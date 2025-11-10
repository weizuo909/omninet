@echo off
chcp 65001 >nul
title 测试 Pandoc 修复

echo.
echo ========================================
echo   测试 Pandoc 参数修复
echo ========================================
echo.

REM 检查 pandoc.exe 是否存在
if not exist "Tools\pandoc\pandoc.exe" (
    echo ❌ 错误：找不到 Tools\pandoc\pandoc.exe
    echo.
    echo 请确保已复制 pandoc.exe 到 Tools\pandoc\ 目录
    echo.
    pause
    exit /b 1
)

echo ✅ 找到 pandoc.exe
echo.

REM 创建测试 Markdown 文件
echo 📝 创建测试 Markdown 文件...
(
echo # 测试文档
echo.
echo 这是一个测试文档，用于验证 Pandoc 参数。
echo.
echo ## GitHub Flavored Markdown 特性测试
echo.
echo ### 表格
echo ^| 列1 ^| 列2 ^| 列3 ^|
echo ^|---^|---^|---^|
echo ^| A1 ^| B1 ^| C1 ^|
echo ^| A2 ^| B2 ^| C2 ^|
echo.
echo ### 删除线
echo ~~这是删除线文本~~
echo.
echo ### 任务列表
echo - [x] 已完成任务
echo - [ ] 未完成任务
echo.
echo ### 代码块
echo ```python
echo def hello^(^):
echo     print^("Hello World"^)
echo ```
echo.
echo ### Emoji
echo :smile: :rocket: :tada:
echo.
echo **测试完成**
) > test_markdown.md

echo ✅ 测试文件已创建：test_markdown.md
echo.

REM 测试 Pandoc 转换
echo 🧪 测试 1：Markdown 转 HTML
echo.
Tools\pandoc\pandoc.exe test_markdown.md -o test_output.html --from gfm --standalone 2>&1

if %errorlevel% equ 0 (
    echo ✅ HTML 转换成功！
) else (
    echo ❌ HTML 转换失败！
    echo.
    goto :cleanup
)
echo.

echo 🧪 测试 2：Markdown 转 PDF（需要 LaTeX）
echo.
Tools\pandoc\pandoc.exe test_markdown.md -o test_output.pdf --from gfm --pdf-engine=xelatex -V CJKmainfont="Microsoft YaHei" 2>&1

if %errorlevel% equ 0 (
    echo ✅ PDF 转换成功！
) else (
    echo ⚠️  PDF 转换失败（可能需要安装 LaTeX）
    echo    如果不需要 PDF，可以忽略此错误
)
echo.

echo 🧪 测试 3：Markdown 转 DOCX
echo.
Tools\pandoc\pandoc.exe test_markdown.md -o test_output.docx --from gfm --standalone 2>&1

if %errorlevel% equ 0 (
    echo ✅ DOCX 转换成功！
) else (
    echo ❌ DOCX 转换失败！
    goto :cleanup
)
echo.

echo 🧪 测试 4：Markdown 转 PPTX
echo.
Tools\pandoc\pandoc.exe test_markdown.md -o test_output.pptx --from gfm --standalone --slide-level=2 2>&1

if %errorlevel% equ 0 (
    echo ✅ PPTX 转换成功！
) else (
    echo ❌ PPTX 转换失败！
    goto :cleanup
)
echo.

echo ========================================
echo   ✅ 测试完成！
echo ========================================
echo.
echo 📂 生成的测试文件：
if exist test_output.html echo    ✅ test_output.html
if exist test_output.pdf echo    ✅ test_output.pdf
if exist test_output.docx echo    ✅ test_output.docx
if exist test_output.pptx echo    ✅ test_output.pptx
echo.
echo 💡 下一步：
echo    1. 检查生成的文件是否可以正常打开
echo    2. 运行「快速修复并编译.bat」重新编译程序
echo    3. 测试程序的导出功能
echo.

set /p openFiles="是否打开生成的文件查看？(Y/N): "
if /i "%openFiles%"=="Y" (
    if exist test_output.html start test_output.html
    if exist test_output.docx start test_output.docx
    if exist test_output.pptx start test_output.pptx
)

:cleanup
echo.
set /p cleanup="是否删除测试文件？(Y/N): "
if /i "%cleanup%"=="Y" (
    del test_markdown.md 2>nul
    del test_output.* 2>nul
    echo ✅ 测试文件已删除
)

echo.
pause

