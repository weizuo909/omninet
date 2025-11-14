# ============================================
# OMNINET 私密数据清理脚本
# ============================================

param(
    [switch]$FullClean = $false
)

Write-Host ""
Write-Host "═══════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host "  OMNINET 私密数据清理工具 v1.0" -ForegroundColor Cyan
Write-Host "═══════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host ""

# 切换到脚本所在目录
$scriptPath = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $scriptPath

Write-Host "📂 工作目录: $scriptPath" -ForegroundColor Gray
Write-Host ""

# 定义要清理的文件和文件夹
$itemsToClean = @(
    @{Path = "bin\Debug\AppData.json"; Description = "API 配置文件（包含 API Key）"},
    @{Path = "bin\Release\AppData.json"; Description = "API 配置文件（Release）"},
    @{Path = "bin\Debug\Conversations"; Description = "对话历史记录"},
    @{Path = "bin\Debug\Attachments"; Description = "图片附件"},
    @{Path = "bin\Debug\.cache"; Description = "缓存文件"},
    @{Path = "bin\Debug\Cache"; Description = "缓存目录"},
    @{Path = "bin\Debug\uploads"; Description = "上传文件"},
    @{Path = "bin\Debug\temp"; Description = "临时文件"}
)

$cleanedCount = 0
$skippedCount = 0

Write-Host "🧹 开始清理..." -ForegroundColor Yellow
Write-Host ""

foreach ($item in $itemsToClean) {
    $path = Join-Path $scriptPath $item.Path
    
    if (Test-Path $path) {
        try {
            Remove-Item -Path $path -Recurse -Force -ErrorAction Stop
            Write-Host "  ✓ " -ForegroundColor Green -NoNewline
            Write-Host "已删除: $($item.Description)" -ForegroundColor White
            Write-Host "    路径: $($item.Path)" -ForegroundColor Gray
            $cleanedCount++
        }
        catch {
            Write-Host "  ✗ " -ForegroundColor Red -NoNewline
            Write-Host "删除失败: $($item.Description)" -ForegroundColor White
            Write-Host "    错误: $($_.Exception.Message)" -ForegroundColor Red
        }
    }
    else {
        Write-Host "  - " -ForegroundColor Gray -NoNewline
        Write-Host "不存在: $($item.Description)" -ForegroundColor Gray
        $skippedCount++
    }
}

Write-Host ""

# 清理日志文件
Write-Host "🗑️  清理日志和临时文件..." -ForegroundColor Yellow
$logFiles = Get-ChildItem -Path "bin\Debug" -Filter "*.log" -Recurse -ErrorAction SilentlyContinue
$tmpFiles = Get-ChildItem -Path "bin\Debug" -Filter "*.tmp" -Recurse -ErrorAction SilentlyContinue

$logCount = 0
foreach ($file in $logFiles) {
    Remove-Item -Path $file.FullName -Force -ErrorAction SilentlyContinue
    $logCount++
}

$tmpCount = 0
foreach ($file in $tmpFiles) {
    Remove-Item -Path $file.FullName -Force -ErrorAction SilentlyContinue
    $tmpCount++
}

if ($logCount -gt 0) {
    Write-Host "  ✓ 已删除 $logCount 个日志文件" -ForegroundColor Green
}
if ($tmpCount -gt 0) {
    Write-Host "  ✓ 已删除 $tmpCount 个临时文件" -ForegroundColor Green
}

Write-Host ""

# 如果是完整清理模式，清理编译文件
if ($FullClean) {
    Write-Host "🔨 完整清理模式：清理编译文件..." -ForegroundColor Yellow
    
    $buildDirs = @("bin", "obj", ".vs")
    foreach ($dir in $buildDirs) {
        $path = Join-Path $scriptPath $dir
        if (Test-Path $path) {
            try {
                Remove-Item -Path $path -Recurse -Force -ErrorAction Stop
                Write-Host "  ✓ 已删除: $dir\" -ForegroundColor Green
            }
            catch {
                Write-Host "  ✗ 删除失败: $dir\" -ForegroundColor Red
            }
        }
    }
    
    Write-Host ""
    Write-Host "  ⚠️  编译文件已清理，需要重新生成项目！" -ForegroundColor Yellow
    Write-Host ""
}

# 检查源代码中的硬编码密钥
Write-Host "🔍 检查源代码中的潜在密钥..." -ForegroundColor Yellow
$suspiciousPatterns = @("sk-", "AIza", "api_key", "apikey")
$foundSecrets = $false

foreach ($pattern in $suspiciousPatterns) {
    $results = Get-ChildItem -Recurse -Include *.cs,*.xaml -ErrorAction SilentlyContinue | 
               Select-String -Pattern $pattern -CaseSensitive -ErrorAction SilentlyContinue
    
    if ($results) {
        if (-not $foundSecrets) {
            Write-Host ""
            Write-Host "  ⚠️  发现可疑的硬编码密钥！" -ForegroundColor Red
            $foundSecrets = $true
        }
        
        foreach ($result in $results) {
            Write-Host "    文件: $($result.Path)" -ForegroundColor Red
            Write-Host "    行号: $($result.LineNumber) | $($result.Line.Trim())" -ForegroundColor Gray
        }
    }
}

if (-not $foundSecrets) {
    Write-Host "  ✓ 未发现硬编码密钥" -ForegroundColor Green
}

Write-Host ""
Write-Host "═══════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host "  清理完成！" -ForegroundColor Green
Write-Host "═══════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host ""
Write-Host "📊 清理统计:" -ForegroundColor White
Write-Host "  • 已清理项: $cleanedCount" -ForegroundColor Green
Write-Host "  • 不存在项: $skippedCount" -ForegroundColor Gray
Write-Host "  • 日志文件: $logCount" -ForegroundColor Green
Write-Host "  • 临时文件: $tmpCount" -ForegroundColor Green
Write-Host ""

if ($foundSecrets) {
    Write-Host "⚠️  警告: 请手动检查上述文件，移除硬编码的密钥！" -ForegroundColor Red
    Write-Host ""
}

Write-Host "✅ 项目现在可以安全交付了！" -ForegroundColor Green
Write-Host ""
Write-Host "💡 提示:" -ForegroundColor Cyan
Write-Host "  • 运行程序前，请先阅读 README.md" -ForegroundColor Gray
Write-Host "  • 首次启动需要配置 API Key" -ForegroundColor Gray
Write-Host "  • 使用 '启动 OMNINET.bat' 快速启动程序" -ForegroundColor Gray
Write-Host ""
Write-Host "完整清理模式（包括编译文件）：" -ForegroundColor Cyan
Write-Host "  .\清理私密数据.ps1 -FullClean" -ForegroundColor Gray
Write-Host ""

pause


