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
    throw '.NET SDK 8 was not found. Expected dotnet.exe in PATH or C:\Program Files\dotnet\dotnet.exe.'
}

Write-Host ''
Write-Host '============================================' -ForegroundColor DarkCyan
Write-Host '               X ANIMA 0.5.0 ALPHA' -ForegroundColor White
Write-Host '        Windows x64 self-contained build' -ForegroundColor Gray
Write-Host '============================================' -ForegroundColor DarkCyan
Write-Host ''

if (-not (Test-Path -LiteralPath $project)) { throw "Application project was not found: $project" }
$dotnet = Get-DotNetPath
$sdk = (& $dotnet --version).Trim()
if ($LASTEXITCODE -ne 0) { throw 'Could not determine the .NET SDK version.' }

Write-Host "SDK: $sdk"
Write-Host "Project: $project"
Write-Host "Output: $OutputDirectory"

if (Test-Path -LiteralPath $OutputDirectory) {
    $fullOutput = [IO.Path]::GetFullPath($OutputDirectory)
    $fullSource = [IO.Path]::GetFullPath($PSScriptRoot)
    if (-not $fullOutput.StartsWith($fullSource, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'For safety, this script can only clean the publish directory inside the source project.'
    }
    Remove-Item -LiteralPath $OutputDirectory -Recurse -Force
}
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null

& $dotnet publish $project -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:IncludeAllContentForSelfExtract=true -p:EnableWindowsTargeting=true -o $OutputDirectory
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE." }

$exe = Join-Path $OutputDirectory 'XAnima.exe'
if (-not (Test-Path -LiteralPath $exe)) { throw "Build completed, but XAnima.exe was not found: $exe" }
$hash = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
$size = [math]::Round((Get-Item -LiteralPath $exe).Length / 1MB, 2)
@"
Product: X Anima
Version: 0.5.0-alpha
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
