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
$okCount = 0
$warnCount = 0
$missingCount = 0

function Add-Line([string]$Text) {
    $lines.Add($Text)
}

function Add-Section([string]$Name) {
    Add-Line ''
    Add-Line ('=' * 76)
    Add-Line $Name
    Add-Line ('=' * 76)
}

Add-Line 'BERRIES CONTROL AGENT — READ-ONLY DIAGNOSTICS'
Add-Line ('Дата: ' + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'))
Add-Line ('Компьютер: ' + $env:COMPUTERNAME)
Add-Line ('Пользователь Windows: ' + $env:USERNAME)
Add-Line ('Корень сервера: ' + $ServerRoot)

Add-Section '1. ПРОВЕРКА СЕРВЕРА'
if (Test-Path -LiteralPath $ServerRoot) {
    Add-Line '[OK] Папка сервера найдена.'
    $okCount++
} else {
    Add-Line '[WARN] Папка сервера не найдена.'
    $warnCount++
}

$proc = Get-Process -Name RustDedicated -ErrorAction SilentlyContinue
if ($proc) {
    $procIds = ($proc | Select-Object -ExpandProperty Id) -join ', '
    Add-Line ('[OK] RustDedicated запущен. PID: ' + $procIds)
    $okCount++
} else {
    Add-Line '[INFO] Процесс RustDedicated не найден. Возможно, сервер сейчас выключен.'
}

Add-Section '2. ФАЙЛЫ ПЛАГИНОВ'
$pluginDir = Join-Path $ServerRoot 'oxide\plugins'
$pluginNames = @(
    'BerriesWanted.cs',
    'BerriesAdminOP.cs',
    'BerriesCore.cs',
    'BerriesSkills.cs',
    'BerriesSkins.cs',
    'BerriesRoadProbe.cs'
)

foreach ($name in $pluginNames) {
    $pluginPath = Join-Path $pluginDir $name
    if (Test-Path -LiteralPath $pluginPath) {
        $item = Get-Item -LiteralPath $pluginPath
        $hash = (Get-FileHash -LiteralPath $pluginPath -Algorithm SHA256).Hash
        $version = 'не определена'
        $head = Get-Content -LiteralPath $pluginPath -TotalCount 30 -ErrorAction SilentlyContinue

        foreach ($sourceLine in $head) {
            if ($sourceLine -match '\[Info\("([^"]+)",\s*"([^"]+)",\s*"([^"]+)"\)\]') {
                $version = $Matches[3]
                break
            }
        }

        Add-Line ('[OK] {0} | версия {1} | {2} байт | SHA256 {3}' -f $name, $version, $item.Length, $hash)
        $okCount++
    } else {
        Add-Line ('[MISSING] ' + $name)
        $missingCount++
    }
}

Add-Section '3. ПОСЛЕДНИЕ ЖУРНАЛЫ OXIDE'
$logRoots = @(
    (Join-Path $ServerRoot 'oxide\logs'),
    (Join-Path $ServerRoot 'logs')
)
$logs = @()

foreach ($logRoot in $logRoots) {
    if (Test-Path -LiteralPath $logRoot) {
        $logs += Get-ChildItem -LiteralPath $logRoot -File -ErrorAction SilentlyContinue
    }
}

$logs = @($logs | Sort-Object LastWriteTime -Descending | Select-Object -First 4)

if ($logs.Count -eq 0) {
    Add-Line '[WARN] Журналы в стандартных папках не найдены.'
    $warnCount++
} else {
    foreach ($log in $logs) {
        Add-Line ''
        Add-Line ('--- ' + $log.FullName + ' | изменён ' + $log.LastWriteTime + ' ---')
        $logMatches = Get-Content -LiteralPath $log.FullName -Tail 1500 -ErrorAction SilentlyContinue |
            Select-String -Pattern 'error|exception|failed|compile|unloaded|warning|BerriesWanted|BerriesAdminOP' -CaseSensitive:$false |
            Select-Object -Last 80

        if ($logMatches) {
            foreach ($match in $logMatches) {
                Add-Line $match.Line
            }
        } else {
            Add-Line '[INFO] В последних 1500 строках совпадений не найдено.'
        }
    }
}

Add-Section '4. ИТОГОВАЯ СВОДКА'
Add-Line ('Успешные проверки: ' + $okCount)
Add-Line ('Предупреждения: ' + $warnCount)
Add-Line ('Отсутствующие файлы: ' + $missingCount)
Add-Line 'Режим: ТОЛЬКО ЧТЕНИЕ. Файлы плагинов не изменялись, сервер не перезапускался.'
Add-Line ('Отчёт: ' + $reportPath)

$lines | Set-Content -LiteralPath $reportPath -Encoding UTF8

Write-Host ''
Write-Host '========== BERRIES CONTROL AGENT ==========' -ForegroundColor Cyan
foreach ($reportLine in $lines) {
    if ($reportLine -match '^\[OK\]') {
        Write-Host $reportLine -ForegroundColor Green
    } elseif ($reportLine -match '^\[(WARN|MISSING)\]') {
        Write-Host $reportLine -ForegroundColor Yellow
    } else {
        Write-Host $reportLine
    }
}
Write-Host '============================================' -ForegroundColor Cyan
Write-Host ('ОТЧЁТ СОХРАНЁН: ' + $reportPath) -ForegroundColor Green
