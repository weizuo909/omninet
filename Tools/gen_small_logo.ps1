Add-Type -AssemblyName System.Drawing

$projectDir = "D:\gitdemo\OMNINET"
$sourcePath = Join-Path $projectDir "app_icon1.png"
$smallPath = Join-Path $projectDir "app_logo_small.png"
$logoPath = Join-Path $projectDir "app_logo.png"

$img = [System.Drawing.Image]::FromFile($sourcePath)

# 生成 32x32 小 logo
$bmp32 = New-Object System.Drawing.Bitmap(32, 32)
$g = [System.Drawing.Graphics]::FromImage($bmp32)
$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
$g.DrawImage($img, 0, 0, 32, 32)
$g.Dispose()
$bmp32.Save($smallPath, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp32.Dispose()
Write-Host "Small logo (32x32) generated!"

# 生成 256x256 logo
$bmp256 = New-Object System.Drawing.Bitmap(256, 256)
$g = [System.Drawing.Graphics]::FromImage($bmp256)
$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
$g.DrawImage($img, 0, 0, 256, 256)
$g.Dispose()
$bmp256.Save($logoPath, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp256.Dispose()
Write-Host "Logo (256x256) generated!"

$img.Dispose()
Write-Host "All logos updated!"

