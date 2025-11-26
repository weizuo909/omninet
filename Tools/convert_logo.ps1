# OMNINET Logo 替换脚本
# 使用方法：将新 logo 图片放在此脚本同目录，命名为 new_logo.png，然后运行此脚本

Add-Type -AssemblyName System.Drawing

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$projectDir = Split-Path -Parent $scriptDir
$sourcePath = Join-Path $scriptDir "new_logo.png"

if (-not (Test-Path $sourcePath)) {
    Write-Host "❌ 请将新 logo 图片放在 Tools 目录下，命名为 'new_logo.png'" -ForegroundColor Red
    Write-Host "   路径: $sourcePath" -ForegroundColor Yellow
    pause
    exit
}

Write-Host "🔄 开始转换 Logo..." -ForegroundColor Cyan

try {
    # 加载原图
    $originalImage = [System.Drawing.Image]::FromFile($sourcePath)
    
    # 1. 保存为 app_logo.png (256x256)
    $logoPath = Join-Path $projectDir "app_logo.png"
    $logo = New-Object System.Drawing.Bitmap(256, 256)
    $graphics = [System.Drawing.Graphics]::FromImage($logo)
    $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $graphics.DrawImage($originalImage, 0, 0, 256, 256)
    $logo.Save($logoPath, [System.Drawing.Imaging.ImageFormat]::Png)
    $graphics.Dispose()
    $logo.Dispose()
    Write-Host "✅ app_logo.png 已生成 (256x256)" -ForegroundColor Green
    
    # 2. 保存为 app_logo_small.png (32x32)
    $smallLogoPath = Join-Path $projectDir "app_logo_small.png"
    $smallLogo = New-Object System.Drawing.Bitmap(32, 32)
    $graphics = [System.Drawing.Graphics]::FromImage($smallLogo)
    $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $graphics.DrawImage($originalImage, 0, 0, 32, 32)
    $smallLogo.Save($smallLogoPath, [System.Drawing.Imaging.ImageFormat]::Png)
    $graphics.Dispose()
    $smallLogo.Dispose()
    Write-Host "✅ app_logo_small.png 已生成 (32x32)" -ForegroundColor Green
    
    # 3. 生成 ICO 文件 (包含多种尺寸)
    $icoPath = Join-Path $projectDir "app_icon.ico"
    
    # 创建不同尺寸的图标
    $sizes = @(16, 32, 48, 64, 128, 256)
    $icons = @()
    
    foreach ($size in $sizes) {
        $bmp = New-Object System.Drawing.Bitmap($size, $size)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
        $g.DrawImage($originalImage, 0, 0, $size, $size)
        $g.Dispose()
        $icons += $bmp
    }
    
    # 使用 256x256 尺寸创建图标
    $iconBmp = New-Object System.Drawing.Bitmap(256, 256)
    $g = [System.Drawing.Graphics]::FromImage($iconBmp)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $g.DrawImage($originalImage, 0, 0, 256, 256)
    $g.Dispose()
    
    $hIcon = $iconBmp.GetHicon()
    $icon = [System.Drawing.Icon]::FromHandle($hIcon)
    
    $fs = New-Object System.IO.FileStream($icoPath, [System.IO.FileMode]::Create)
    $icon.Save($fs)
    $fs.Close()
    $icon.Dispose()
    $iconBmp.Dispose()
    
    foreach ($i in $icons) { $i.Dispose() }
    
    Write-Host "✅ app_icon.ico 已生成" -ForegroundColor Green
    
    $originalImage.Dispose()
    
    Write-Host ""
    Write-Host "🎉 所有 Logo 文件已成功替换！" -ForegroundColor Green
    Write-Host "   请重新编译项目以应用更改。" -ForegroundColor Yellow
    
} catch {
    Write-Host "❌ 转换失败: $_" -ForegroundColor Red
}

pause



