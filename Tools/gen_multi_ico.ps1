# 生成多尺寸 ICO 文件（任务栏图标更清晰）
Add-Type -AssemblyName System.Drawing

$projectDir = "D:\gitdemo\OMNINET"
$sourcePath = Join-Path $projectDir "app_icon1.png"
$icoPath = Join-Path $projectDir "app_icon.ico"

Write-Host "Loading source image..." -ForegroundColor Cyan
$sourceImg = [System.Drawing.Image]::FromFile($sourcePath)

# 需要的尺寸列表
$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)

Write-Host "Creating multi-size ICO file..." -ForegroundColor Cyan

# 创建内存流来存储 ICO 数据
$ms = New-Object System.IO.MemoryStream

# ICO 文件头
$writer = New-Object System.IO.BinaryWriter($ms)
$writer.Write([UInt16]0)        # Reserved
$writer.Write([UInt16]1)        # Type: 1 = ICO
$writer.Write([UInt16]$sizes.Count)  # Number of images

# 计算每个图像的偏移量
$headerSize = 6 + ($sizes.Count * 16)  # ICO header + directory entries
$currentOffset = $headerSize

# 存储每个尺寸的 PNG 数据
$imageDataList = @()

foreach ($size in $sizes) {
    # 创建该尺寸的位图
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $g.DrawImage($sourceImg, 0, 0, $size, $size)
    $g.Dispose()
    
    # 将位图保存为 PNG 格式到内存流
    $imgMs = New-Object System.IO.MemoryStream
    $bmp.Save($imgMs, [System.Drawing.Imaging.ImageFormat]::Png)
    $imgData = $imgMs.ToArray()
    $imgMs.Dispose()
    $bmp.Dispose()
    
    $imageDataList += ,@{
        Size = $size
        Data = $imgData
        Offset = $currentOffset
    }
    
    $currentOffset += $imgData.Length
    Write-Host "  Created ${size}x${size} image ($($imgData.Length) bytes)" -ForegroundColor Gray
}

# 写入目录条目
foreach ($imgInfo in $imageDataList) {
    $size = $imgInfo.Size
    $data = $imgInfo.Data
    $offset = $imgInfo.Offset
    
    $writer.Write([byte]$(if ($size -ge 256) { 0 } else { $size }))  # Width
    $writer.Write([byte]$(if ($size -ge 256) { 0 } else { $size }))  # Height
    $writer.Write([byte]0)        # Color palette
    $writer.Write([byte]0)        # Reserved
    $writer.Write([UInt16]1)      # Color planes
    $writer.Write([UInt16]32)     # Bits per pixel
    $writer.Write([UInt32]$data.Length)  # Image data size
    $writer.Write([UInt32]$offset)       # Image data offset
}

# 写入所有图像数据
foreach ($imgInfo in $imageDataList) {
    $writer.Write($imgInfo.Data)
}

$writer.Flush()

# 保存到文件
$fileBytes = $ms.ToArray()
[System.IO.File]::WriteAllBytes($icoPath, $fileBytes)

$writer.Dispose()
$ms.Dispose()
$sourceImg.Dispose()

Write-Host ""
Write-Host "Multi-size ICO generated successfully!" -ForegroundColor Green
Write-Host "  File: $icoPath" -ForegroundColor Yellow
Write-Host "  Sizes: $($sizes -join ', ')" -ForegroundColor Yellow
Write-Host "  Total size: $($fileBytes.Length) bytes" -ForegroundColor Yellow

