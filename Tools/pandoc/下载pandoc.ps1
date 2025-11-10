# ========================================
# Pandoc 自动下载脚本
# OMNINET v3.5.3
# ========================================

$ErrorActionPreference = "Stop"

Write-Host ""
Write-Host "========================================" -ForegroundColor Cyan
Write-Host "  Pandoc 自动下载和配置工具" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
Write-Host ""

# 配置
$pandocVersion = "3.8.2.1"
$downloadUrl = "https://github.com/jgm/pandoc/releases/download/$pandocVersion/pandoc-$pandocVersion-windows-x86_64.zip"
$zipFile = "pandoc.zip"
$tempDir = "temp_pandoc"
$targetDir = "."
$targetFile = Join-Path $targetDir "pandoc.exe"

# 检查是否已存在
if (Test-Path $targetFile) {
    Write-Host "⚠️  检测到 pandoc.exe 已存在！" -ForegroundColor Yellow
    $overwrite = Read-Host "是否覆盖？(Y/N)"
    if ($overwrite -ne "Y" -and $overwrite -ne "y") {
        Write-Host "✅ 已取消操作" -ForegroundColor Green
        exit 0
    }
}

try {
    # 1. 下载
    Write-Host "📥 正在下载 Pandoc v$pandocVersion..." -ForegroundColor Yellow
    Write-Host "   下载地址: $downloadUrl"
    Write-Host "   文件大小: 约 35 MB，请耐心等待..."
    Invoke-WebRequest -Uri $downloadUrl -OutFile $zipFile -UseBasicParsing
    Write-Host "✅ 下载完成！" -ForegroundColor Green
    Write-Host ""

    # 2. 解压
    Write-Host "📦 正在解压文件..." -ForegroundColor Yellow
    if (Test-Path $tempDir) {
        Remove-Item $tempDir -Recurse -Force
    }
    Expand-Archive -Path $zipFile -DestinationPath $tempDir -Force
    Write-Host "✅ 解压完成！" -ForegroundColor Green
    Write-Host ""

    # 3. 复制
    Write-Host "📋 正在复制 pandoc.exe..." -ForegroundColor Yellow
    $sourceFile = Join-Path $tempDir "pandoc-$pandocVersion\pandoc.exe"
    
    if (-not (Test-Path $sourceFile)) {
        Write-Host "❌ 错误：找不到 pandoc.exe！" -ForegroundColor Red
        Write-Host "   预期位置: $sourceFile" -ForegroundColor Red
        exit 1
    }

    Copy-Item $sourceFile -Destination $targetFile -Force
    
    # 验证文件大小（约 89 MB）
    $fileSize = (Get-Item $targetFile).Length / 1MB
    Write-Host "✅ 复制完成！文件大小: $([math]::Round($fileSize, 2)) MB" -ForegroundColor Green
    Write-Host ""

    # 4. 清理
    Write-Host "🧹 正在清理临时文件..." -ForegroundColor Yellow
    Remove-Item $zipFile -Force -ErrorAction SilentlyContinue
    Remove-Item $tempDir -Recurse -Force -ErrorAction SilentlyContinue
    Write-Host "✅ 清理完成！" -ForegroundColor Green
    Write-Host ""

    # 5. 验证
    Write-Host "🔍 正在验证安装..." -ForegroundColor Yellow
    $version = & $targetFile --version 2>&1 | Select-Object -First 1
    Write-Host "✅ Pandoc 版本: $version" -ForegroundColor Green
    Write-Host ""

    Write-Host "========================================" -ForegroundColor Green
    Write-Host "  ✨ 配置成功！" -ForegroundColor Green
    Write-Host "========================================" -ForegroundColor Green
    Write-Host ""
    Write-Host "pandoc.exe 已安装到:" -ForegroundColor Cyan
    Write-Host "  $targetFile" -ForegroundColor White
    Write-Host ""
    Write-Host "💡 下一步：" -ForegroundColor Cyan
    Write-Host "  1. 重新启动 OMNINET 程序"
    Write-Host "  2. 导出功能会自动使用内置的 Pandoc"
    Write-Host "  3. 用户无需单独安装！"
    Write-Host ""

} catch {
    Write-Host ""
    Write-Host "========================================" -ForegroundColor Red
    Write-Host "  ❌ 出现错误！" -ForegroundColor Red
    Write-Host "========================================" -ForegroundColor Red
    Write-Host ""
    Write-Host "错误详情: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host ""
    Write-Host "💡 可能的解决方案：" -ForegroundColor Yellow
    Write-Host "  1. 检查网络连接"
    Write-Host "  2. 手动下载: $downloadUrl"
    Write-Host "  3. 解压后将 pandoc.exe 复制到本目录"
    Write-Host ""
    exit 1
}

