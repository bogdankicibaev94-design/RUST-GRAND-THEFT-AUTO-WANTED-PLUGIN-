param([string]$OutputDirectory = "")

$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'src\BerriesStudio\BerriesStudio.csproj'
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) { $OutputDirectory = Join-Path $PSScriptRoot 'publish' }
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)

function Get-DotNetPath {
    $command = Get-Command dotnet.exe -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    $known = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'
    if (Test-Path -LiteralPath $known) { return $known }
    throw '.NET SDK 8 не найден. Ожидался dotnet.exe в PATH или C:\Program Files\dotnet\dotnet.exe.'
}

Write-Host ''
Write-Host '============================================' -ForegroundColor DarkCyan
Write-Host '               X ANIMA 0.2.0' -ForegroundColor White
Write-Host '        Windows x64 self-contained build' -ForegroundColor Gray
Write-Host '============================================' -ForegroundColor DarkCyan
Write-Host ''

if (-not (Test-Path -LiteralPath $project)) { throw "Не найден проект приложения: $project" }
$dotnet = Get-DotNetPath
$sdk = (& $dotnet --version).Trim()
if ($LASTEXITCODE -ne 0) { throw 'Не удалось определить версию .NET SDK.' }

Write-Host "SDK: $sdk"
Write-Host "Project: $project"
Write-Host "Output: $OutputDirectory"

if (Test-Path -LiteralPath $OutputDirectory) {
    $fullOutput = [IO.Path]::GetFullPath($OutputDirectory)
    $fullSource = [IO.Path]::GetFullPath($PSScriptRoot)
    if (-not $fullOutput.StartsWith($fullSource, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Для безопасности скрипт может очищать только каталог publish внутри исходного проекта.'
    }
    Remove-Item -LiteralPath $OutputDirectory -Recurse -Force
}
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null

& $dotnet publish $project -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:IncludeAllContentForSelfExtract=true -p:EnableWindowsTargeting=true -o $OutputDirectory
if ($LASTEXITCODE -ne 0) { throw "dotnet publish завершился с кодом $LASTEXITCODE." }

$exe = Join-Path $OutputDirectory 'XAnima.exe'
if (-not (Test-Path -LiteralPath $exe)) { throw "Сборка завершилась, но XAnima.exe не найден: $exe" }
$hash = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
$size = [math]::Round((Get-Item -LiteralPath $exe).Length / 1MB, 2)
@"
Product: X Anima
Version: 0.2.0
Runtime: win-x64
Framework: .NET 8
Executable: $exe
SizeMB: $size
SHA256: $hash
BuiltAt: $((Get-Date).ToString('yyyy-MM-dd HH:mm:ss'))
"@ | Set-Content -LiteralPath (Join-Path $OutputDirectory 'XANIMA_BUILD_REPORT.txt') -Encoding UTF8

Write-Host ''
Write-Host '[SUCCESS] X Anima built successfully.' -ForegroundColor Green
Write-Host "EXE: $exe"
Write-Host "Size: $size MB"
Write-Host "SHA256: $hash"
Write-Host "Report: $(Join-Path $OutputDirectory 'XANIMA_BUILD_REPORT.txt')"
