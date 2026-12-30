param(
    [string]$ExePath = (Join-Path ([Environment]::GetFolderPath('Desktop')) 'BerriesStudio.exe')
)

$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $ExePath)) {
    Write-Host "EXE not found: $ExePath" -ForegroundColor Red
    exit 1
}

$classes = 'HKCU:\Software\Classes'
$extensionKey = Join-Path $classes '.berries3d'
$programKey = Join-Path $classes 'BerriesStudio.Project'
$iconKey = Join-Path $programKey 'DefaultIcon'
$commandKey = Join-Path $programKey 'shell\open\command'

New-Item -Path $extensionKey -Force | Out-Null
Set-Item -Path $extensionKey -Value 'BerriesStudio.Project'
New-Item -Path $programKey -Force | Out-Null
Set-Item -Path $programKey -Value 'Berries Studio Project'
New-Item -Path $iconKey -Force | Out-Null
Set-Item -Path $iconKey -Value "`"$ExePath`",0"
New-Item -Path $commandKey -Force | Out-Null
Set-Item -Path $commandKey -Value "`"$ExePath`" `"%1`""

Write-Host 'Registered .berries3d for the current Windows user.' -ForegroundColor Green
Write-Host "Application: $ExePath" -ForegroundColor Cyan
Write-Host 'Double-click a .berries3d project to open it in Berries Studio.' -ForegroundColor White
