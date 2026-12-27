param(
    [string]$ServerRoot = 'C:\RustServer'
)

$ErrorActionPreference = 'Stop'
$pluginDir = Join-Path $ServerRoot 'oxide\plugins'
$reportDir = 'C:\BerriesControl\Reports'
New-Item -ItemType Directory -Path $reportDir -Force | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd_HHmmss'
$reportPath = Join-Path $reportDir "BerriesWanted_SourceProbe_$stamp.txt"
$report = New-Object System.Collections.Generic.List[string]

function Add-Line([string]$Text) {
    $report.Add($Text)
}

Add-Line 'BERRIES WANTED — SOURCE PROBE (READ ONLY)'
Add-Line ('Дата: ' + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'))
Add-Line ('Сервер: ' + $ServerRoot)

$wantedPath = Join-Path $pluginDir 'BerriesWanted.cs'
if (!(Test-Path -LiteralPath $wantedPath)) {
    throw ('Не найден файл: ' + $wantedPath)
}

$wantedItem = Get-Item -LiteralPath $wantedPath
$wantedHash = (Get-FileHash -LiteralPath $wantedPath -Algorithm SHA256).Hash
$wantedLines = [System.IO.File]::ReadAllLines($wantedPath, [System.Text.Encoding]::UTF8)

Add-Line ''
Add-Line '============================================================================'
Add-Line '1. УСТАНОВЛЕННЫЙ BERRIESWANTED'
Add-Line '============================================================================'
Add-Line ('Файл: ' + $wantedPath)
Add-Line ('Размер: ' + $wantedItem.Length + ' байт')
Add-Line ('Строк: ' + $wantedLines.Length)
Add-Line ('SHA256: ' + $wantedHash)
$infoLines = @($wantedLines | Select-Object -First 35)
foreach ($sourceLine in $infoLines) {
    if ($sourceLine -match '\[Info\(' -or $sourceLine -match 'namespace Oxide' -or $sourceLine -match 'class BerriesWanted') {
        Add-Line $sourceLine
    }
}

$groups = @(
    @{ Name = '2. ПОСАДКА И ВЫСАДКА NPC'; Pattern = 'MountPlayer|DismountPlayer|GetMounted|BaseMountable|Mountable|IsMounted|mounted|Dismount' },
    @{ Name = '3. BRAIN / NAVMESH / NAVIGATOR'; Pattern = 'Brain|brain|NavMesh|navMesh|NavAgent|Navigator|BaseNavigator|NavMeshAgent|EnableAI|DisableAI' },
    @{ Name = '4. ДВИЖЕНИЕ МАШИН И NPC'; Pattern = 'SpawnCar|DriveCars|SetDestination|MoveTo|destination|Path\(|Roads|RoadNodes|Vehicle|steer|throttle|brake|MoveTowards' },
    @{ Name = '5. ОЧИСТКА / ТАЙМЕРЫ / ПРИНУДИТЕЛЬНЫЕ ПЕРЕМЕЩЕНИЯ'; Pattern = 'SetParent|Teleport|ForcePosition|transform\.position|\.Kill\(|Destroy\(|OnEntityKill|timer\.(Once|Every)|Invoke\(' }
)

foreach ($group in $groups) {
    Add-Line ''
    Add-Line '============================================================================'
    Add-Line $group.Name
    Add-Line '============================================================================'

    $hitIndexes = New-Object System.Collections.Generic.List[int]
    for ($i = 0; $i -lt $wantedLines.Length; $i++) {
        if ($wantedLines[$i] -match $group.Pattern) {
            $hitIndexes.Add($i)
        }
    }

    if ($hitIndexes.Count -eq 0) {
        Add-Line '[INFO] Совпадений нет.'
        continue
    }

    Add-Line ('Совпадений: ' + $hitIndexes.Count + '; показаны первые 16 с контекстом.')
    $shown = 0
    $printed = New-Object 'System.Collections.Generic.HashSet[int]'
    foreach ($index in $hitIndexes) {
        if ($shown -ge 16) { break }
        $start = [Math]::Max(0, $index - 3)
        $end = [Math]::Min($wantedLines.Length - 1, $index + 5)
        for ($j = $start; $j -le $end; $j++) {
            if ($printed.Add($j)) {
                Add-Line ('{0,5}: {1}' -f ($j + 1), $wantedLines[$j])
            }
        }
        Add-Line '-----'
        $shown++
    }
}

Add-Line ''
Add-Line '============================================================================'
Add-Line '6. ДИАГНОСТИЧЕСКИЕ ПЛАГИНЫ В OXIDE\PLUGINS'
Add-Line '============================================================================'
$diagFiles = @(Get-ChildItem -LiteralPath $pluginDir -File -Filter '*Wanted*Diag*.cs' -ErrorAction SilentlyContinue)
if ($diagFiles.Count -eq 0) {
    Add-Line '[INFO] Файлы с именем *Wanted*Diag*.cs не найдены в папке plugins.'
} else {
    foreach ($diagFile in $diagFiles) {
        $diagHash = (Get-FileHash -LiteralPath $diagFile.FullName -Algorithm SHA256).Hash
        Add-Line ''
        Add-Line ('ФАЙЛ: ' + $diagFile.FullName)
        Add-Line ('РАЗМЕР: ' + $diagFile.Length + ' байт | SHA256: ' + $diagHash)
        if ($diagFile.Length -le 24000) {
            $diagSource = [System.IO.File]::ReadAllLines($diagFile.FullName, [System.Text.Encoding]::UTF8)
            for ($k = 0; $k -lt $diagSource.Length; $k++) {
                Add-Line ('{0,5}: {1}' -f ($k + 1), $diagSource[$k])
            }
        } else {
            Add-Line '[INFO] Файл больше 24 КБ; выводятся только диагностические совпадения.'
            $diagSource = [System.IO.File]::ReadAllLines($diagFile.FullName, [System.Text.Encoding]::UTF8)
            for ($k = 0; $k -lt $diagSource.Length; $k++) {
                if ($diagSource[$k] -match 'Mount|Dismount|Brain|NavMesh|Teleport|Spawn|Position|timer|Log|Print') {
                    Add-Line ('{0,5}: {1}' -f ($k + 1), $diagSource[$k])
                }
            }
        }
    }
}

Add-Line ''
Add-Line '============================================================================'
Add-Line '7. ИТОГ'
Add-Line '============================================================================'
Add-Line 'Режим: ТОЛЬКО ЧТЕНИЕ. Плагины, сервер и настройки не изменялись.'
Add-Line ('Отчёт: ' + $reportPath)

$report | Set-Content -LiteralPath $reportPath -Encoding UTF8
Write-Host ''
Write-Host '========== BERRIES WANTED SOURCE PROBE ==========' -ForegroundColor Cyan
foreach ($reportLine in $report) {
    if ($reportLine -match '^ФАЙЛ:|^Размер:|^SHA256:|^Совпадений:') {
        Write-Host $reportLine -ForegroundColor Yellow
    } else {
        Write-Host $reportLine
    }
}
Write-Host '=================================================' -ForegroundColor Cyan
Write-Host ('ОТЧЁТ СОХРАНЁН: ' + $reportPath) -ForegroundColor Green
