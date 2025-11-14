# 🚀 一键测试脚本 - 自动登录功能
# 版本: v3.6.1 最终版
# 日期: 2024-11-14

Write-Host ""
Write-Host "════════════════════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host "   🚀 自动登录功能 - 一键测试" -ForegroundColor Cyan
Write-Host "════════════════════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host ""

$projectRoot = $PSScriptRoot
$appDataDir = Join-Path $projectRoot "AppData"
$dataFile = Join-Path $appDataDir "data.json"
$debugExe = Join-Path $projectRoot "bin\Debug\AiCallPlatform.exe"
$releaseExe = Join-Path $projectRoot "bin\Release\AiCallPlatform.exe"

Write-Host "📋 测试说明:" -ForegroundColor Yellow
Write-Host "   本脚本将自动完成以下测试：" -ForegroundColor White
Write-Host "   1️⃣ 清理旧数据（重新开始）" -ForegroundColor Gray
Write-Host "   2️⃣ 启动程序（首次激活）" -ForegroundColor Gray
Write-Host "   3️⃣ 等待你完成激活" -ForegroundColor Gray
Write-Host "   4️⃣ 验证数据文件" -ForegroundColor Gray
Write-Host "   5️⃣ 再次启动测试自动登录" -ForegroundColor Gray
Write-Host ""

$confirm = Read-Host "是否开始测试？ (Y/N)"

if ($confirm -ne "Y" -and $confirm -ne "y") {
    Write-Host "❌ 已取消" -ForegroundColor Red
    Read-Host "按 Enter 键退出"
    exit
}

Write-Host ""
Write-Host "════════════════════════════════════════════════════════════" -ForegroundColor Green
Write-Host "   步骤 1/5: 清理旧数据" -ForegroundColor Green
Write-Host "════════════════════════════════════════════════════════════" -ForegroundColor Green
Write-Host ""

# 清理所有旧数据
$oldDirs = @(
    ".\bin\Debug\Data",
    ".\bin\Release\Data",
    ".\AppData"
)

foreach ($dir in $oldDirs) {
    if (Test-Path $dir) {
        Remove-Item $dir -Recurse -Force -ErrorAction SilentlyContinue
        Write-Host "✅ 已删除: $dir" -ForegroundColor Green
    }
}

Write-Host "✅ 旧数据已清理" -ForegroundColor Green
Start-Sleep -Seconds 1

Write-Host ""
Write-Host "════════════════════════════════════════════════════════════" -ForegroundColor Green
Write-Host "   步骤 2/5: 启动程序（首次激活）" -ForegroundColor Green
Write-Host "════════════════════════════════════════════════════════════" -ForegroundColor Green
Write-Host ""

# 检查可执行文件
if (Test-Path $debugExe) {
    $exePath = $debugExe
    Write-Host "✅ 使用 Debug 版本" -ForegroundColor Green
} elseif (Test-Path $releaseExe) {
    $exePath = $releaseExe
    Write-Host "✅ 使用 Release 版本" -ForegroundColor Green
} else {
    Write-Host "❌ 找不到可执行文件！" -ForegroundColor Red
    Write-Host "   请先编译项目（按 F5 或 Ctrl+Shift+B）" -ForegroundColor Yellow
    Read-Host "按 Enter 键退出"
    exit
}

Write-Host ""
Write-Host "⚠️⚠️⚠️ 重要提示 ⚠️⚠️⚠️" -ForegroundColor Yellow -BackgroundColor DarkYellow
Write-Host ""
Write-Host "程序启动后，请执行以下操作：" -ForegroundColor Yellow
Write-Host ""
Write-Host "  1. 输入有效的 API 密钥" -ForegroundColor White
Write-Host "  2. ✅✅✅ 勾选【记住密钥（下次自动登录）】" -ForegroundColor Green -BackgroundColor DarkGreen
Write-Host "  3. 点击【激活程序】按钮" -ForegroundColor White
Write-Host "  4. 验证成功后，进入主界面" -ForegroundColor White
Write-Host "  5. 关闭程序" -ForegroundColor White
Write-Host ""

Read-Host "按 Enter 键启动程序"

Start-Process $exePath

Write-Host ""
Write-Host "════════════════════════════════════════════════════════════" -ForegroundColor Green
Write-Host "   步骤 3/5: 等待激活完成" -ForegroundColor Green
Write-Host "════════════════════════════════════════════════════════════" -ForegroundColor Green
Write-Host ""
Write-Host "请在程序中完成激活操作..." -ForegroundColor Yellow
Write-Host ""

Read-Host "✅ 激活完成并关闭程序后，按 Enter 键继续"

Write-Host ""
Write-Host "════════════════════════════════════════════════════════════" -ForegroundColor Green
Write-Host "   步骤 4/5: 验证数据文件" -ForegroundColor Green
Write-Host "════════════════════════════════════════════════════════════" -ForegroundColor Green
Write-Host ""

Start-Sleep -Seconds 1

if (-not (Test-Path $dataFile)) {
    Write-Host "❌❌❌ 数据文件不存在！" -ForegroundColor Red -BackgroundColor DarkRed
    Write-Host ""
    Write-Host "预期路径: $dataFile" -ForegroundColor Yellow
    Write-Host ""
    Write-Host "可能原因:" -ForegroundColor Yellow
    Write-Host "  1. 激活失败" -ForegroundColor White
    Write-Host "  2. 程序没有创建数据的权限" -ForegroundColor White
    Write-Host "  3. 数据保存到了其他位置" -ForegroundColor White
    Write-Host ""
    Write-Host "建议操作:" -ForegroundColor Cyan
    Write-Host "  1. 运行诊断工具: 🔧 诊断工具-查看数据.ps1" -ForegroundColor White
    Write-Host "  2. 查看完整的调试日志" -ForegroundColor White
    Write-Host ""
    Read-Host "按 Enter 键退出"
    exit
}

Write-Host "✅ 数据文件存在: $dataFile" -ForegroundColor Green
Write-Host ""

try {
    $data = Get-Content $dataFile -Raw | ConvertFrom-Json
    
    Write-Host "📊 数据内容分析:" -ForegroundColor Cyan
    Write-Host "─────────────────────────────────────────────────────────" -ForegroundColor Gray
    
    $isActivated = $data.TraySettings.IsActivated
    $hasKey = ![string]::IsNullOrWhiteSpace($data.TraySettings.ActivationApiKey)
    
    Write-Host "  IsActivated: $isActivated" -ForegroundColor $(if ($isActivated) { "Green" } else { "Red" })
    
    if ($hasKey) {
        $keyLength = $data.TraySettings.ActivationApiKey.Length
        $keyPreview = $data.TraySettings.ActivationApiKey.Substring(0, [Math]::Min(10, $keyLength))
        Write-Host "  ActivationApiKey: $keyPreview... ($keyLength 字符)" -ForegroundColor Green
    } else {
        Write-Host "  ActivationApiKey: (空)" -ForegroundColor Red
    }
    
    Write-Host "  ActivationDate: $($data.TraySettings.ActivationDate)" -ForegroundColor $(if ($data.TraySettings.ActivationDate) { "Green" } else { "Gray" })
    Write-Host "─────────────────────────────────────────────────────────" -ForegroundColor Gray
    Write-Host ""
    
    if ($isActivated -and $hasKey) {
        Write-Host "✅✅✅ 数据验证通过！应该能自动登录！" -ForegroundColor Green -BackgroundColor DarkGreen
        Write-Host ""
        
        Write-Host "════════════════════════════════════════════════════════════" -ForegroundColor Green
        Write-Host "   步骤 5/5: 测试自动登录" -ForegroundColor Green
        Write-Host "════════════════════════════════════════════════════════════" -ForegroundColor Green
        Write-Host ""
        
        Write-Host "⚠️ 注意观察：" -ForegroundColor Yellow
        Write-Host "  1. 启动后应直接显示【正在验证密钥...】" -ForegroundColor White
        Write-Host "  2. ❌ 不应该再显示 API 密钥输入框" -ForegroundColor White
        Write-Host "  3. 验证成功后直接进入主界面" -ForegroundColor White
        Write-Host ""
        
        Read-Host "按 Enter 键启动程序测试自动登录"
        
        Start-Process $exePath
        
        Write-Host ""
        Write-Host "════════════════════════════════════════════════════════════" -ForegroundColor Cyan
        Write-Host "   🎉 测试完成" -ForegroundColor Cyan
        Write-Host "════════════════════════════════════════════════════════════" -ForegroundColor Cyan
        Write-Host ""
        
        $result = Read-Host "程序是否自动登录成功（不显示输入框）？ (Y/N)"
        
        Write-Host ""
        if ($result -eq "Y" -or $result -eq "y") {
            Write-Host "🎉🎉🎉 恭喜！自动登录功能正常！" -ForegroundColor Green -BackgroundColor DarkGreen
            Write-Host ""
            Write-Host "测试总结:" -ForegroundColor Cyan
            Write-Host "  ✅ 数据文件路径: $dataFile" -ForegroundColor Green
            Write-Host "  ✅ 密钥保存成功" -ForegroundColor Green
            Write-Host "  ✅ 自动登录正常" -ForegroundColor Green
            Write-Host ""
            Write-Host "可以交付给用户了！✅" -ForegroundColor Green
        } else {
            Write-Host "❌ 自动登录失败" -ForegroundColor Red
            Write-Host ""
            Write-Host "下一步排查:" -ForegroundColor Yellow
            Write-Host "  1. 运行: 🔧 诊断工具-查看数据.ps1" -ForegroundColor White
            Write-Host "  2. 用 Visual Studio 按 F5 调试" -ForegroundColor White
            Write-Host "  3. 查看【输出】窗口的完整日志" -ForegroundColor White
            Write-Host "  4. 搜索关键词: WelcomeScreen_Loaded" -ForegroundColor White
            Write-Host ""
        }
        
    } else {
        Write-Host "❌❌❌ 数据验证失败！不会自动登录！" -ForegroundColor Red -BackgroundColor DarkRed
        Write-Host ""
        Write-Host "问题分析:" -ForegroundColor Yellow
        
        if (-not $isActivated) {
            Write-Host "  ❌ IsActivated = false（未激活状态）" -ForegroundColor Red
            Write-Host "     → 说明首次激活时没有勾选【记住密钥】" -ForegroundColor Yellow
        }
        
        if (-not $hasKey) {
            Write-Host "  ❌ ActivationApiKey 为空（密钥未保存）" -ForegroundColor Red
            Write-Host "     → 说明密钥没有成功保存到文件" -ForegroundColor Yellow
        }
        
        Write-Host ""
        Write-Host "建议操作:" -ForegroundColor Cyan
        Write-Host "  1. 重新运行此脚本，重新测试" -ForegroundColor White
        Write-Host "  2. 激活时务必勾选【记住密钥】" -ForegroundColor White
        Write-Host "  3. 用 Visual Studio 按 F5 调试，查看日志" -ForegroundColor White
        Write-Host ""
    }
}
catch {
    Write-Host "❌ 解析数据文件失败: $($_.Exception.Message)" -ForegroundColor Red
}

Write-Host ""
Write-Host "════════════════════════════════════════════════════════════" -ForegroundColor Cyan
Read-Host "按 Enter 键退出"

