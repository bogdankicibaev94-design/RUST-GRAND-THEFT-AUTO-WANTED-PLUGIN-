param(
    [string]$RustRoot = "C:\RustServer"
)

$ErrorActionPreference = "Stop"

$projectDir = Join-Path (Join-Path $PSScriptRoot "source") "Oxide.Ext.NoSteam"
$project = Join-Path $projectDir "Oxide.Ext.NoSteam.csproj"
$managed = Join-Path $RustRoot "RustDedicated_Data\Managed"
$output = Join-Path $projectDir "bin\Release\Oxide.Ext.NoSteam.dll"

Write-Host "========== NoSteam 2.5.3 — LOCAL BUILD =========="

if (!(Test-Path -LiteralPath $project)) {
    throw "Project file not found: $project"
}
if (!(Test-Path -LiteralPath $managed)) {
    throw "Rust Managed directory not found: $managed"
}

$missing = @(
    "0Harmony.dll",
    "Assembly-CSharp.dll",
    "Assembly-CSharp-firstpass.dll",
    "Facepunch.Network.dll",
    "Rust.Platform.Steam.dll",
    "Oxide.Core.dll",
    "Oxide.Rust.dll"
)

foreach ($name in $missing) {
    $path = Join-Path $managed $name
    if (!(Test-Path -LiteralPath $path)) {
        throw "Required Rust assembly is missing: $path"
    }
}

$msbuild = $null
$command = Get-Command "MSBuild.exe" -ErrorAction SilentlyContinue
if ($null -ne $command) {
    $msbuild = $command.Source
}

if ([string]::IsNullOrWhiteSpace($msbuild)) {
    $programFilesX86 = [Environment]::GetFolderPath("ProgramFilesX86")
    $vswhere = Join-Path $programFilesX86 "Microsoft Visual Studio\Installer\vswhere.exe"

    if (Test-Path -LiteralPath $vswhere) {
        $found = & $vswhere -latest -products "*" -requires Microsoft.Component.MSBuild -find "MSBuild\**\Bin\MSBuild.exe" 2>$null
        if ($found) {
            $msbuild = [string]($found | Select-Object -First 1)
        }
    }
}

if (![string]::IsNullOrWhiteSpace($msbuild)) {
    Write-Host "Compiler: $msbuild"
    & $msbuild $project /t:Rebuild /p:Configuration=Release "/p:RustManagedDir=$managed" /nologo /verbosity:minimal
    $buildExit = $LASTEXITCODE
}
else {
    $dotnet = Get-Command "dotnet.exe" -ErrorAction SilentlyContinue
    if ($null -eq $dotnet) {
        throw "MSBuild and dotnet were not found. Install status was not changed; no server files were modified."
    }

    Write-Host "Compiler: $($dotnet.Source) msbuild"
    & $dotnet.Source msbuild $project /t:Rebuild /p:Configuration=Release "/p:RustManagedDir=$managed" /nologo /verbosity:minimal
    $buildExit = $LASTEXITCODE
}

if ($buildExit -ne 0) {
    throw "Compiler failed with exit code $buildExit. Server files were not modified."
}
if (!(Test-Path -LiteralPath $output)) {
    throw "Build returned success but output DLL was not found: $output"
}

$file = Get-Item -LiteralPath $output
$hash = Get-FileHash -LiteralPath $output -Algorithm SHA256

Write-Host ""
Write-Host "BUILD SUCCESS" -ForegroundColor Green
Write-Host "DLL: $($file.FullName)"
Write-Host "SIZE: $($file.Length) bytes"
Write-Host "SHA256: $($hash.Hash)"
Write-Host "BUILD ONLY: server files were NOT changed."
