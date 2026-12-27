param(
    [string]$ServerRoot = 'C:\RustServer'
)
$ErrorActionPreference = 'Stop'
$agentRoot = 'C:\BerriesControl'
$reportDir = Join-Path $agentRoot 'Reports'
New-Item -ItemType Directory -Path $reportDir -Force | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
$reportPath = Join-Path $reportDir "BerriesControl_$stamp.txt"
$lines = New-Object System.Collections.Generic.List[string]
function Add-Line([string]$Text) { $lines.Add($Text) }
function Add-Section([string]$Name) { Add-Line ''; Add-Line ('=' * 76); Add-Line $Name; Add-Line ('=' * 76) }

Add-Line 'BERRIES CONTROL AGENT — READ-ONLY DIAGNOSTICS'
Add-Line ('Дата: ' + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'))
Add-Line ('Компьютер: ' + $env:COMPUTERNAME)
Add-Line ('Пользователь Windows: ' + $env:USERNAME)
Add-Line ('Корень сервера: ' + $ServerRoot)

Add-Section '1. ПРОВЕРКА СЕРВЕРА'
if (Test-Path $ServerRoot) { Add-Line '[OK] Папка сервера найдена.' } else { Add-Line '[WARN] Папка сервера не найдена.' }
$proc = Get-Process -Name RustDedicated -ErrorAction SilentlyContinue
if ($proc) { Add-Line ('[OK] RustDedicated запущен. PID: ' + (($proc | Select-Object -ExpandProperty Id) -join ', ')) } else { Add-Line '[INFO] Процесс RustDedicated не найден.' }

Add-Section '2. ФАЙЛЫ ПЛАГИНОВ'
$pluginDir = Join-Path $ServerRoot 'oxide\plugins'
$pluginNames = @('BerriesWanted.cs','BerriesAdminOP.cs','BerriesCore.cs','BerriesSkills.cs','BerriesSkins.cs','BerriesRoadProbe.cs')
foreach ($name in $pluginNames) {
    $path = Join-Path $pluginDir $name
    if (Test-Path $path) {
        $item = Get-Item $path
        $hash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
        $version = 'не определена'
        $head = Get-Content -LiteralPath $path -TotalCount 20
        foreach ($line in $head) { if ($line -match '\[Info\("([^"]+)",\s*"([^"]+)",\s*"([^"]+)"\)\]') { $version = $Matches[3]; break } }
        Add-Line ('[OK] {0} | версия {1} | {2} байт | SHA256 {3}' -f $name,$version,$item.Length,$hash)
    } else { Add-Line ('[MISSING] ' + $name) }
}

Add-Section '3. ПОСЛЕДНИЕ ЖУРНАЛЫ OXIDE'
$logRoots = @((Join-Path $ServerRoot 'oxide\logs'),(Join-Path $ServerRoot 'logs'))
$logs = @()
foreach ($root in $logRoots) { if (Test-Path $root) { $logs += Get-ChildItem -LiteralPath $root -File -ErrorAction SilentlyContinue } }
$logs = $logs | Sort-Object LastWriteTime -Descending | Select-Object -First 4
if (!$logs) { Add-Line '[WARN] Журналы в стандартных папках не найдены.' }
foreach ($log in $logs) {
    Add-Line ''
    Add-Line ('--- ' + $log.FullName + ' | изменён ' + $log.LastWriteTime + ' ---')
    $matches = Get-Content -LiteralPath $log.FullName -Tail 1500 -ErrorAction SilentlyContinue | Select-String -Pattern 'error|exception|failed|compile|unloaded|warning|BerriesWanted|BerriesAdminOP' -CaseSensitive:$false | Select-Object -Last 80
    if ($matches) { foreach ($m in $matches) { Add-Line $m.Line } } else { Add-Line '[INFO] В последних 1500 строках совпадений не найдено.' }
}

Add-Section '4. СВОДКА'
Add-Line 'Режим: ТОЛЬКО ЧТЕНИЕ. Файлы плагинов не изменялись, сервер не перезапускался.'
Add-Line ('Отчёт: ' + $reportPath)
$lines | Set-Content -LiteralPath $reportPath -Encoding UTF8
Write-Host ''
Write-Host '========== BERRIES CONTROL AGENT ==========' -ForegroundColor Cyan
foreach ($line in $lines) { if ($line -match '^\[OK\]') { Write-Host $line -ForegroundColor Green } elseif ($line -match '^\[(WARN|MISSING)\]') { Write-Host $line -ForegroundColor Yellow } else { Write-Host $line } }
Write-Host '============================================' -ForegroundColor Cyan
Write-Host ('ОТЧЁТ СОХРАНЁН: ' + $reportPath) -ForegroundColor Green
