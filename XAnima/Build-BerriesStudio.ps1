$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'src\BerriesStudio\BerriesStudio.csproj'
$publish = Join-Path $PSScriptRoot 'publish'
$desktop = [Environment]::GetFolderPath('Desktop')

Write-Host ''
Write-Host '========================================' -ForegroundColor DarkRed
Write-Host '          BERRIES STUDIO 0.1.1' -ForegroundColor White
Write-Host '        Windows x64 build tool' -ForegroundColor Gray
Write-Host '========================================' -ForegroundColor DarkRed
Write-Host ''

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    Write-Host 'ERROR: .NET SDK not found. Install .NET 8 SDK first.' -ForegroundColor Red
    exit 1
}
if (-not (Test-Path $project)) {
    Write-Host "ERROR: project not found: $project" -ForegroundColor Red
    exit 1
}

$version = (& dotnet --version 2>$null | Select-Object -First 1)
Write-Host "Detected .NET SDK: $version" -ForegroundColor Cyan
Write-Host 'Building a self-contained Windows x64 EXE...' -ForegroundColor Yellow

if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }
New-Item -ItemType Directory -Path $publish -Force | Out-Null

& dotnet publish $project -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:IncludeAllContentForSelfExtract=true `
    -p:EnableWindowsTargeting=true `
    -o $publish

$buildExit = $LASTEXITCODE
$exe = Join-Path $publish 'BerriesStudio.exe'

if ($buildExit -ne 0 -or -not (Test-Path $exe)) {
    Write-Host ''
    Write-Host 'Self-contained publish failed. Trying framework-dependent publish...' -ForegroundColor Yellow
    if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }
    New-Item -ItemType Directory -Path $publish -Force | Out-Null
    & dotnet publish $project -c Release -r win-x64 --self-contained false `
        -p:PublishSingleFile=true `
        -p:EnableWindowsTargeting=true `
        -o $publish
    $buildExit = $LASTEXITCODE
}

$exe = Join-Path $publish 'BerriesStudio.exe'
if ($buildExit -ne 0 -or -not (Test-Path $exe)) {
    Write-Host ''
    Write-Host 'BUILD FAILED. Copy the full PowerShell output and send it for repair.' -ForegroundColor Red
    exit 1
}

$desktopExe = Join-Path $desktop 'BerriesStudio.exe'
Copy-Item $exe $desktopExe -Force

Write-Host ''
Write-Host 'BUILD SUCCESSFUL' -ForegroundColor Green
Write-Host "EXE: $exe" -ForegroundColor Cyan
Write-Host "Desktop copy: $desktopExe" -ForegroundColor Cyan
Write-Host "Size: $([math]::Round((Get-Item $exe).Length / 1MB, 2)) MB" -ForegroundColor Gray
Write-Host ''
Write-Host 'Launch BerriesStudio.exe from your Desktop.' -ForegroundColor White
Write-Host 'If Windows reports a missing .NET Desktop Runtime, use the self-contained build output in the publish folder or send the build log.' -ForegroundColor Yellow
