# 🔧 自动登录问题诊断工具
# 版本: v3.6.1
# 用途: 查看数据文件和启动状态

Write-Host "════════════════════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host "   🔧 自动登录问题诊断工具" -ForegroundColor Cyan
Write-Host "════════════════════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host ""

# 获取路径
$SoftwareDir = $PSScriptRoot
$DataDir = Join-Path $SoftwareDir "Data"
$DataFile = Join-Path $DataDir "data.json"
$DebugDataDir = Join-Path $SoftwareDir "bin\Debug\Data"
$DebugDataFile = Join-Path $DebugDataDir "data.json"
$ReleaseDataDir = Join-Path $SoftwareDir "bin\Release\Data"
$ReleaseDataFile = Join-Path $ReleaseDataDir "data.json"

# 旧版本路径
$OldDataDir = Join-Path $env:APPDATA "OMNINET"
$OldDataFile = Join-Path $OldDataDir "data.json"

Write-Host "📁 检查数据文件位置..." -ForegroundColor Yellow
Write-Host ""

# 检查所有可能的位置
$locations = @(
    @{Name="软件根目录"; Path=$DataFile},
    @{Name="Debug目录"; Path=$DebugDataFile},
    @{Name="Release目录"; Path=$ReleaseDataFile},
    @{Name="旧版AppData"; Path=$OldDataFile}
)

$foundFiles = @()

foreach ($loc in $locations) {
    Write-Host "检查: $($loc.Name)" -ForegroundColor Cyan
    Write-Host "  路径: $($loc.Path)" -ForegroundColor Gray
    
    if (Test-Path $loc.Path) {
        Write-Host "  ✅ 文件存在" -ForegroundColor Green
        $fileInfo = Get-Item $loc.Path
        Write-Host "  📊 大小: $($fileInfo.Length) 字节" -ForegroundColor Green
        Write-Host "  📅 修改时间: $($fileInfo.LastWriteTime)" -ForegroundColor Green
        $foundFiles += $loc
        
        # 读取并分析内容
        try {
            $content = Get-Content $loc.Path -Raw
            $data = $content | ConvertFrom-Json
            
            Write-Host ""
            Write-Host "  📋 数据内容分析:" -ForegroundColor Yellow
            Write-Host "  ─────────────────────────────────────────" -ForegroundColor Gray
            
            if ($data.TraySettings) {
                $isActivated = $data.TraySettings.IsActivated
                $hasKey = ![string]::IsNullOrWhiteSpace($data.TraySettings.ActivationApiKey)
                
                Write-Host "  🔐 IsActivated: $isActivated" -ForegroundColor $(if ($isActivated) { "Green" } else { "Red" })
                
                if ($hasKey) {
                    $keyLength = $data.TraySettings.ActivationApiKey.Length
                    $keyPreview = $data.TraySettings.ActivationApiKey.Substring(0, [Math]::Min(10, $keyLength))
                    Write-Host "  🔑 ActivationApiKey: $keyPreview... ($keyLength 字符)" -ForegroundColor Green
                } else {
                    Write-Host "  🔑 ActivationApiKey: (空)" -ForegroundColor Red
                }
                
                Write-Host "  📅 ActivationDate: $($data.TraySettings.ActivationDate)" -ForegroundColor $(if ($data.TraySettings.ActivationDate) { "Green" } else { "Gray" })
                
                Write-Host ""
                if ($isActivated -and $hasKey) {
                    Write-Host "  ✅✅✅ 应该能自动登录！" -ForegroundColor Green -BackgroundColor DarkGreen
                } else {
                    Write-Host "  ❌❌❌ 不会自动登录（数据不完整）" -ForegroundColor Red -BackgroundColor DarkRed
                    
                    if (-not $isActivated) {
                        Write-Host "     原因: IsActivated = false（未激活）" -ForegroundColor Yellow
                    }
                    if (-not $hasKey) {
                        Write-Host "     原因: ActivationApiKey 为空（没有保存密钥）" -ForegroundColor Yellow
                    }
                }
            } else {
                Write-Host "  ❌ TraySettings 为 null 或不存在" -ForegroundColor Red
            }
            
            Write-Host "  ─────────────────────────────────────────" -ForegroundColor Gray
            Write-Host ""
            Write-Host "  📦 其他数据:" -ForegroundColor Cyan
            Write-Host "     API配置: $($data.ApiConfigs.Count) 个" -ForegroundColor White
            Write-Host "     聊天记录: $($data.Conversations.Count) 个" -ForegroundColor White
            Write-Host "     对话分组: $($data.Groups.Count) 个" -ForegroundColor White
        }
        catch {
            Write-Host "  ❌ 解析JSON失败: $($_.Exception.Message)" -ForegroundColor Red
        }
    } else {
        Write-Host "  ❌ 文件不存在" -ForegroundColor Red
    }
    
    Write-Host ""
}

Write-Host "════════════════════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host "   📊 诊断总结" -ForegroundColor Cyan
Write-Host "════════════════════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host ""

if ($foundFiles.Count -eq 0) {
    Write-Host "❌ 未找到任何数据文件！" -ForegroundColor Red
    Write-Host ""
    Write-Host "可能原因:" -ForegroundColor Yellow
    Write-Host "  1. 程序从未运行过" -ForegroundColor White
    Write-Host "  2. 数据被清理了" -ForegroundColor White
    Write-Host "  3. 程序没有创建数据的权限" -ForegroundColor White
    Write-Host ""
    Write-Host "建议操作:" -ForegroundColor Cyan
    Write-Host "  → 以管理员身份运行程序" -ForegroundColor White
    Write-Host "  → 完成首次激活（勾选【记住密钥】）" -ForegroundColor White
    Write-Host "  → 再次运行此诊断工具" -ForegroundColor White
} else {
    Write-Host "✅ 找到 $($foundFiles.Count) 个数据文件" -ForegroundColor Green
    Write-Host ""
    
    if ($foundFiles.Count -gt 1) {
        Write-Host "⚠️ 警告: 发现多个数据文件！" -ForegroundColor Yellow
        Write-Host ""
        Write-Host "程序会按以下优先级读取数据:" -ForegroundColor Cyan
        Write-Host "  1️⃣ Debug目录 (调试时使用)" -ForegroundColor White
        Write-Host "  2️⃣ Release目录 (发布版本使用)" -ForegroundColor White
        Write-Host "  3️⃣ 软件根目录 (应该使用这个)" -ForegroundColor White
        Write-Host ""
        Write-Host "建议:" -ForegroundColor Yellow
        Write-Host "  → 确保在正确的数据文件中设置了自动登录" -ForegroundColor White
        Write-Host "  → 如果是调试，检查 bin\Debug\Data\data.json" -ForegroundColor White
        Write-Host "  → 如果是发布版本，检查 bin\Release\Data\data.json" -ForegroundColor White
    }
}

Write-Host ""
Write-Host "════════════════════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host "   🔍 详细调试" -ForegroundColor Cyan
Write-Host "════════════════════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host ""
Write-Host "如果上面显示数据文件存在且完整，但自动登录仍然不工作：" -ForegroundColor Yellow
Write-Host ""
Write-Host "1️⃣ 查看程序调试日志" -ForegroundColor Cyan
Write-Host "   → 用 Visual Studio 打开项目" -ForegroundColor White
Write-Host "   → 按 F5 启动调试" -ForegroundColor White
Write-Host "   → 查看【输出】窗口的调试信息" -ForegroundColor White
Write-Host "   → 应该看到：🚀 WelcomeScreen_Loaded 开始执行" -ForegroundColor White
Write-Host ""

Write-Host "2️⃣ 关键调试信息" -ForegroundColor Cyan
Write-Host "   应该看到以下日志（如果看不到说明有问题）：" -ForegroundColor Gray
Write-Host ""
Write-Host "   ═══════════════════════════════════════════════════════════" -ForegroundColor Gray
Write-Host "   🚀 WelcomeScreen_Loaded 开始执行" -ForegroundColor Gray
Write-Host "   ═══════════════════════════════════════════════════════════" -ForegroundColor Gray
Write-Host "   ✓ _appData: 已加载" -ForegroundColor Gray
Write-Host "   ✓ _appData.TraySettings: 已加载" -ForegroundColor Gray
Write-Host "   ✓ IsActivated: True" -ForegroundColor Gray
Write-Host "   ✓ ActivationApiKey: 已保存(XX字符)" -ForegroundColor Gray
Write-Host "   🔍 判断结果: _isActivated = True" -ForegroundColor Gray
Write-Host "   🔍 密钥存在: True" -ForegroundColor Gray
Write-Host "   ✓ 检测到已保存密钥，开始自动验证登录..." -ForegroundColor Gray
Write-Host ""

Write-Host "3️⃣ 如果看到以下日志说明有问题" -ForegroundColor Cyan
Write-Host "   ❌ _appData 为 null" -ForegroundColor Red
Write-Host "   ❌ _appData.TraySettings 为 null" -ForegroundColor Red
Write-Host "   ❌ IsActivated: False" -ForegroundColor Red
Write-Host "   ❌ ActivationApiKey: 空或null" -ForegroundColor Red
Write-Host ""

Write-Host "════════════════════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host ""

$choice = Read-Host "是否打开找到的数据文件（用记事本查看）？ (Y/N)"

if ($choice -eq "Y" -or $choice -eq "y") {
    foreach ($loc in $foundFiles) {
        Write-Host "打开: $($loc.Name)" -ForegroundColor Green
        notepad $loc.Path
        Start-Sleep -Milliseconds 500
    }
}

Write-Host ""
Write-Host "════════════════════════════════════════════════════════════" -ForegroundColor Cyan
Read-Host "按 Enter 键退出"

