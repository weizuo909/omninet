# 🧪 自动登录功能快速测试脚本
# 版本: v3.6.1
# 日期: 2024-11-14

Write-Host "=====================================================" -ForegroundColor Cyan
Write-Host "   🧪 自动登录功能测试脚本 v3.6.1" -ForegroundColor Cyan
Write-Host "=====================================================" -ForegroundColor Cyan
Write-Host ""

# 获取软件目录
$SoftwareDir = $PSScriptRoot
$DataDir = Join-Path $SoftwareDir "Data"
$DataFile = Join-Path $DataDir "data.json"
$ExePath = Join-Path $SoftwareDir "bin\Debug\AiCallPlatform.exe"
$ReleaseExePath = Join-Path $SoftwareDir "bin\Release\AiCallPlatform.exe"

# 检查可执行文件
if (Test-Path $ExePath) {
    $AppExe = $ExePath
    Write-Host "✅ 找到Debug版本: $AppExe" -ForegroundColor Green
} elseif (Test-Path $ReleaseExePath) {
    $AppExe = $ReleaseExePath
    Write-Host "✅ 找到Release版本: $AppExe" -ForegroundColor Green
} else {
    Write-Host "❌ 错误: 找不到可执行文件!" -ForegroundColor Red
    Write-Host "   请先编译项目。" -ForegroundColor Yellow
    Read-Host "按Enter键退出"
    exit
}

Write-Host ""
Write-Host "=====================================================" -ForegroundColor Cyan
Write-Host "   测试选项" -ForegroundColor Cyan
Write-Host "=====================================================" -ForegroundColor Cyan
Write-Host ""
Write-Host "1. 查看当前数据文件" -ForegroundColor White
Write-Host "2. 清理测试数据（重新开始）" -ForegroundColor Yellow
Write-Host "3. 启动程序进行测试" -ForegroundColor Green
Write-Host "4. 验证数据文件内容" -ForegroundColor White
Write-Host "5. 打开数据文件夹" -ForegroundColor White
Write-Host "6. 完整测试流程（推荐）" -ForegroundColor Cyan
Write-Host "0. 退出" -ForegroundColor Red
Write-Host ""

$choice = Read-Host "请选择操作 (0-6)"

switch ($choice) {
    "1" {
        Write-Host ""
        Write-Host "=====================================================" -ForegroundColor Cyan
        Write-Host "   查看当前数据文件" -ForegroundColor Cyan
        Write-Host "=====================================================" -ForegroundColor Cyan
        Write-Host ""
        
        if (Test-Path $DataFile) {
            Write-Host "📁 数据文件位置: $DataFile" -ForegroundColor Green
            Write-Host "📊 文件大小: $((Get-Item $DataFile).Length) 字节" -ForegroundColor Green
            Write-Host ""
            Write-Host "📄 文件内容预览:" -ForegroundColor Yellow
            Write-Host "---------------------------------------------------" -ForegroundColor Gray
            
            try {
                $data = Get-Content $DataFile | ConvertFrom-Json
                
                Write-Host "✅ IsActivated: $($data.TraySettings.IsActivated)" -ForegroundColor $(if ($data.TraySettings.IsActivated) { "Green" } else { "Red" })
                
                if ($data.TraySettings.ActivationApiKey) {
                    $keyLength = $data.TraySettings.ActivationApiKey.Length
                    $keyPreview = $data.TraySettings.ActivationApiKey.Substring(0, [Math]::Min(10, $keyLength))
                    Write-Host "🔑 ActivationApiKey: $keyPreview... (共 $keyLength 字符)" -ForegroundColor Green
                } else {
                    Write-Host "🔑 ActivationApiKey: (空)" -ForegroundColor Red
                }
                
                Write-Host "📅 ActivationDate: $($data.TraySettings.ActivationDate)" -ForegroundColor Green
                Write-Host "📦 API配置数量: $($data.ApiConfigs.Count)" -ForegroundColor Cyan
                Write-Host "💬 聊天记录数量: $($data.Conversations.Count)" -ForegroundColor Cyan
            }
            catch {
                Write-Host "❌ 解析JSON失败: $($_.Exception.Message)" -ForegroundColor Red
            }
            
            Write-Host "---------------------------------------------------" -ForegroundColor Gray
        } else {
            Write-Host "⚠️ 数据文件不存在: $DataFile" -ForegroundColor Yellow
            Write-Host "   程序首次运行时会自动创建。" -ForegroundColor Gray
        }
    }
    
    "2" {
        Write-Host ""
        Write-Host "=====================================================" -ForegroundColor Cyan
        Write-Host "   清理测试数据" -ForegroundColor Cyan
        Write-Host "=====================================================" -ForegroundColor Cyan
        Write-Host ""
        Write-Host "⚠️ 警告: 此操作将删除所有本地数据！" -ForegroundColor Red
        Write-Host "   包括: API配置、聊天记录、设置等" -ForegroundColor Yellow
        Write-Host ""
        $confirm = Read-Host "确认要清理吗? (输入 YES 确认)"
        
        if ($confirm -eq "YES") {
            if (Test-Path $DataDir) {
                Remove-Item $DataDir -Recurse -Force
                Write-Host "✅ 数据已清理: $DataDir" -ForegroundColor Green
            } else {
                Write-Host "⚠️ 数据文件夹不存在，无需清理。" -ForegroundColor Yellow
            }
            
            # 同时清理旧的AppData数据
            $oldDataDir = Join-Path $env:APPDATA "OMNINET"
            if (Test-Path $oldDataDir) {
                Remove-Item $oldDataDir -Recurse -Force
                Write-Host "✅ 旧版本数据已清理: $oldDataDir" -ForegroundColor Green
            }
        } else {
            Write-Host "❌ 取消操作。" -ForegroundColor Yellow
        }
    }
    
    "3" {
        Write-Host ""
        Write-Host "=====================================================" -ForegroundColor Cyan
        Write-Host "   启动程序进行测试" -ForegroundColor Cyan
        Write-Host "=====================================================" -ForegroundColor Cyan
        Write-Host ""
        Write-Host "🚀 正在启动程序..." -ForegroundColor Green
        Write-Host "   路径: $AppExe" -ForegroundColor Gray
        Write-Host ""
        Write-Host "测试要点:" -ForegroundColor Yellow
        Write-Host "  1. 首次启动应显示API密钥输入框" -ForegroundColor White
        Write-Host "  2. 输入有效密钥并勾选【记住密钥】" -ForegroundColor White
        Write-Host "  3. 验证成功后关闭程序" -ForegroundColor White
        Write-Host "  4. 再次运行此脚本，选择选项4验证数据" -ForegroundColor White
        Write-Host "  5. 再次启动程序，应自动登录" -ForegroundColor White
        Write-Host ""
        
        Start-Process $AppExe
        Start-Sleep -Seconds 1
        Write-Host "✅ 程序已启动！" -ForegroundColor Green
    }
    
    "4" {
        Write-Host ""
        Write-Host "=====================================================" -ForegroundColor Cyan
        Write-Host "   验证数据文件内容" -ForegroundColor Cyan
        Write-Host "=====================================================" -ForegroundColor Cyan
        Write-Host ""
        
        if (-not (Test-Path $DataFile)) {
            Write-Host "❌ 数据文件不存在！" -ForegroundColor Red
            Write-Host "   可能原因:" -ForegroundColor Yellow
            Write-Host "   1. 程序还未运行过" -ForegroundColor White
            Write-Host "   2. 数据已被清理" -ForegroundColor White
            Write-Host ""
            Write-Host "💡 建议: 先选择选项3启动程序并完成激活" -ForegroundColor Cyan
        } else {
            try {
                $data = Get-Content $DataFile | ConvertFrom-Json
                
                Write-Host "=====================================================" -ForegroundColor Green
                Write-Host "   ✅ 数据文件验证结果" -ForegroundColor Green
                Write-Host "=====================================================" -ForegroundColor Green
                Write-Host ""
                
                # 检查自动登录设置
                Write-Host "🔐 自动登录设置:" -ForegroundColor Cyan
                Write-Host "---------------------------------------------------" -ForegroundColor Gray
                
                if ($data.TraySettings.IsActivated -eq $true) {
                    Write-Host "  ✅ IsActivated = True (已激活)" -ForegroundColor Green
                } else {
                    Write-Host "  ❌ IsActivated = False (未激活)" -ForegroundColor Red
                    Write-Host "     → 这意味着未勾选【记住密钥】" -ForegroundColor Yellow
                }
                
                if ($data.TraySettings.ActivationApiKey) {
                    $keyLength = $data.TraySettings.ActivationApiKey.Length
                    $keyPreview = $data.TraySettings.ActivationApiKey.Substring(0, [Math]::Min(15, $keyLength))
                    Write-Host "  ✅ ActivationApiKey = $keyPreview... (共$keyLength字符)" -ForegroundColor Green
                } else {
                    Write-Host "  ❌ ActivationApiKey = (空)" -ForegroundColor Red
                    Write-Host "     → 这意味着未勾选【记住密钥】" -ForegroundColor Yellow
                }
                
                if ($data.TraySettings.ActivationDate) {
                    Write-Host "  ✅ ActivationDate = $($data.TraySettings.ActivationDate)" -ForegroundColor Green
                } else {
                    Write-Host "  ⚠️ ActivationDate = (空)" -ForegroundColor Yellow
                }
                
                Write-Host ""
                
                # 自动登录判断
                if ($data.TraySettings.IsActivated -eq $true -and $data.TraySettings.ActivationApiKey) {
                    Write-Host "🎉 自动登录功能: 已启用 ✅" -ForegroundColor Green
                    Write-Host "   → 下次启动将自动验证密钥，无需手动输入" -ForegroundColor Green
                } else {
                    Write-Host "⚠️ 自动登录功能: 未启用 ❌" -ForegroundColor Yellow
                    Write-Host "   → 下次启动仍需手动输入密钥" -ForegroundColor Yellow
                }
                
                Write-Host ""
                Write-Host "---------------------------------------------------" -ForegroundColor Gray
                
                # 其他数据统计
                Write-Host ""
                Write-Host "📊 其他数据统计:" -ForegroundColor Cyan
                Write-Host "---------------------------------------------------" -ForegroundColor Gray
                Write-Host "  📦 API配置数量: $($data.ApiConfigs.Count)" -ForegroundColor White
                Write-Host "  💬 聊天记录数量: $($data.Conversations.Count)" -ForegroundColor White
                Write-Host "  📁 对话分组数量: $($data.Groups.Count)" -ForegroundColor White
                Write-Host "  ⚡ 快捷短语数量: $($data.QuickPhrases.Count)" -ForegroundColor White
                Write-Host "---------------------------------------------------" -ForegroundColor Gray
                Write-Host ""
                
            }
            catch {
                Write-Host "❌ 验证失败: $($_.Exception.Message)" -ForegroundColor Red
            }
        }
    }
    
    "5" {
        Write-Host ""
        Write-Host "=====================================================" -ForegroundColor Cyan
        Write-Host "   打开数据文件夹" -ForegroundColor Cyan
        Write-Host "=====================================================" -ForegroundColor Cyan
        Write-Host ""
        
        if (Test-Path $DataDir) {
            Write-Host "📁 打开文件夹: $DataDir" -ForegroundColor Green
            explorer $DataDir
        } else {
            Write-Host "⚠️ 数据文件夹不存在: $DataDir" -ForegroundColor Yellow
            Write-Host "   程序首次运行时会自动创建。" -ForegroundColor Gray
        }
    }
    
    "6" {
        Write-Host ""
        Write-Host "=====================================================" -ForegroundColor Cyan
        Write-Host "   🧪 完整测试流程（推荐）" -ForegroundColor Cyan
        Write-Host "=====================================================" -ForegroundColor Cyan
        Write-Host ""
        
        Write-Host "此流程将执行以下步骤:" -ForegroundColor Yellow
        Write-Host "  1️⃣ 清理旧数据（重新开始）" -ForegroundColor White
        Write-Host "  2️⃣ 启动程序（首次激活测试）" -ForegroundColor White
        Write-Host "  3️⃣ 等待用户完成激活并关闭程序" -ForegroundColor White
        Write-Host "  4️⃣ 验证数据文件" -ForegroundColor White
        Write-Host "  5️⃣ 再次启动程序（自动登录测试）" -ForegroundColor White
        Write-Host ""
        
        $confirm = Read-Host "是否开始完整测试? (Y/N)"
        
        if ($confirm -eq "Y" -or $confirm -eq "y") {
            # 步骤1: 清理数据
            Write-Host ""
            Write-Host "📌 步骤 1/5: 清理旧数据..." -ForegroundColor Cyan
            if (Test-Path $DataDir) {
                Remove-Item $DataDir -Recurse -Force
                Write-Host "   ✅ 数据已清理" -ForegroundColor Green
            } else {
                Write-Host "   ✅ 无旧数据，跳过清理" -ForegroundColor Green
            }
            Start-Sleep -Seconds 1
            
            # 步骤2: 首次启动
            Write-Host ""
            Write-Host "📌 步骤 2/5: 启动程序（首次激活）..." -ForegroundColor Cyan
            Write-Host ""
            Write-Host "   ⚠️ 重要提示:" -ForegroundColor Yellow
            Write-Host "   1. 输入有效的API密钥" -ForegroundColor White
            Write-Host "   2. ✅ 勾选【记住密钥（下次自动登录）】" -ForegroundColor White
            Write-Host "   3. 点击【激活程序】" -ForegroundColor White
            Write-Host "   4. 验证成功后，进入主界面" -ForegroundColor White
            Write-Host "   5. 关闭程序" -ForegroundColor White
            Write-Host ""
            
            Read-Host "按Enter键启动程序"
            Start-Process $AppExe
            
            # 步骤3: 等待用户操作
            Write-Host ""
            Write-Host "📌 步骤 3/5: 等待激活完成..." -ForegroundColor Cyan
            Write-Host "   请在程序中完成激活，然后关闭程序。" -ForegroundColor Yellow
            Write-Host ""
            Read-Host "完成后按Enter键继续"
            
            # 步骤4: 验证数据
            Write-Host ""
            Write-Host "📌 步骤 4/5: 验证数据文件..." -ForegroundColor Cyan
            Start-Sleep -Seconds 1
            
            if (Test-Path $DataFile) {
                try {
                    $data = Get-Content $DataFile | ConvertFrom-Json
                    
                    if ($data.TraySettings.IsActivated -eq $true -and $data.TraySettings.ActivationApiKey) {
                        Write-Host "   ✅ 验证通过！自动登录已启用" -ForegroundColor Green
                        Write-Host "   ✅ IsActivated = True" -ForegroundColor Green
                        Write-Host "   ✅ ActivationApiKey 已保存 ($($data.TraySettings.ActivationApiKey.Length)字符)" -ForegroundColor Green
                        
                        # 步骤5: 自动登录测试
                        Write-Host ""
                        Write-Host "📌 步骤 5/5: 测试自动登录..." -ForegroundColor Cyan
                        Write-Host ""
                        Write-Host "   ⚠️ 注意观察:" -ForegroundColor Yellow
                        Write-Host "   1. 启动后应直接显示【正在验证密钥...】" -ForegroundColor White
                        Write-Host "   2. 不应该再显示API密钥输入框" -ForegroundColor White
                        Write-Host "   3. 验证成功后直接进入主界面" -ForegroundColor White
                        Write-Host ""
                        
                        Read-Host "按Enter键启动程序测试自动登录"
                        Start-Process $AppExe
                        
                        Write-Host ""
                        Write-Host "=====================================================" -ForegroundColor Green
                        Write-Host "   🎉 完整测试流程结束" -ForegroundColor Green
                        Write-Host "=====================================================" -ForegroundColor Green
                        Write-Host ""
                        Write-Host "如果程序自动登录成功，说明功能正常！✅" -ForegroundColor Green
                        
                    } else {
                        Write-Host "   ❌ 验证失败！自动登录未启用" -ForegroundColor Red
                        Write-Host "   可能原因:" -ForegroundColor Yellow
                        Write-Host "   1. 未勾选【记住密钥】" -ForegroundColor White
                        Write-Host "   2. 激活失败" -ForegroundColor White
                        Write-Host "   3. 数据保存失败" -ForegroundColor White
                    }
                }
                catch {
                    Write-Host "   ❌ 数据验证失败: $($_.Exception.Message)" -ForegroundColor Red
                }
            } else {
                Write-Host "   ❌ 数据文件不存在！激活可能失败。" -ForegroundColor Red
            }
            
        } else {
            Write-Host "❌ 取消测试。" -ForegroundColor Yellow
        }
    }
    
    "0" {
        Write-Host ""
        Write-Host "👋 再见！" -ForegroundColor Cyan
        exit
    }
    
    default {
        Write-Host ""
        Write-Host "❌ 无效的选择！" -ForegroundColor Red
    }
}

Write-Host ""
Write-Host "=====================================================" -ForegroundColor Cyan
Read-Host "按Enter键退出"

