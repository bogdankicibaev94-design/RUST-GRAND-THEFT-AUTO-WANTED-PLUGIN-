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

# Read project references as XML. Do not expand MSBuild macros in PowerShell.
[xml]$projectXml = Get-Content -LiteralPath $project -Raw
$referenceNodes = $projectXml.SelectNodes("//*[local-name()='Reference']")
$missing = @()

foreach ($reference in $referenceNodes) {
    $hintNode = $reference.SelectSingleNode("./*[local-name()='HintPath']")
    if ($null -eq $hintNode) {
        continue
    }

    $includeName = $reference.GetAttribute("Include")
    if ([string]::IsNullOrWhiteSpace($includeName)) {
        continue
    }

    $assemblyName = ($includeName -split ',')[0].Trim()
    $hintValue = $hintNode.InnerText.Trim()

    if ($hintValue.Contains("RustManagedDir")) {
        $candidate = Join-Path $managed ($assemblyName + ".dll")
    }
    elseif ([System.IO.Path]::IsPathRooted($hintValue)) {
        $candidate = $hintValue
    }
    else {
        $candidate = [System.IO.Path]::GetFullPath((Join-Path $projectDir $hintValue))
    }

    if (!(Test-Path -LiteralPath $candidate)) {
        $missing += $candidate
    }
}

if ($missing.Count -gt 0) {
    Write-Host "Missing referenced assemblies:" -ForegroundColor Red
    $missing | ForEach-Object { Write-Host " - $_" }
    throw "Some project references are missing. Build was not started; server files were not changed."
}

# Catch legacy API references before compilation.
$legacy = Get-ChildItem -LiteralPath $projectDir -Filter "*.cs" -Recurse |
    Select-String -Pattern 'using Harmony;|HarmonyInstance\.Create|Server\.secure|\.authStatus\s*='
if ($legacy) {
    $legacy | ForEach-Object { Write-Host $_.ToString() }
    throw "Legacy API references remain in the source tree."
}

$msbuild = $null
$msbuildCommand = Get-Command "MSBuild.exe" -ErrorAction SilentlyContinue
if ($msbuildCommand) {
    $msbuild = $msbuildCommand.Source
}

if (!$msbuild) {
    $programFilesX86 = [Environment]::GetFolderPath([Environment+SpecialFolder]::ProgramFilesX86)
    $vswhere = Join-Path $programFilesX86 "Microsoft Visual Studio\Installer\vswhere.exe"
    if (Test-Path -LiteralPath $vswhere) {
        $found = & $vswhere -latest -products "*" -requires Microsoft.Component.MSBuild -find "MSBuild\**\Bin\MSBuild.exe" 2>$null |
            Select-Object -First 1
        if ($found) { $msbuild = $found }
    }
}

if ($msbuild) {
    & $msbuild $project /t:Rebuild /p:Configuration=Release "/p:RustManagedDir=$managed" /nologo /verbosity:minimal
    $buildExit = $LASTEXITCODE
}
else {
    $dotnetCommand = Get-Command "dotnet.exe" -ErrorAction SilentlyContinue
    if (!$dotnetCommand) {
        throw "MSBuild/.NET SDK was not found. No downloads were attempted."
    }
    & $dotnetCommand.Source msbuild $project /t:Rebuild /p:Configuration=Release "/p:RustManagedDir=$managed" /nologo /verbosity:minimal
    $buildExit = $LASTEXITCODE
}

if ($buildExit -ne 0) {
    throw "Build failed with exit code $buildExit. The server files were not changed."
}
if (!(Test-Path -LiteralPath $output)) {
    throw "MSBuild returned success but the expected DLL was not produced: $output"
}

$file = Get-Item -LiteralPath $output
$hash = (Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash

Write-Host ""
Write-Host "BUILD SUCCESS" -ForegroundColor Green
Write-Host "File: $($file.FullName)"
Write-Host "Size: $($file.Length) bytes"
Write-Host "SHA256: $hash"
Write-Host "STATUS: BUILD ONLY — the server extension directory was NOT modified."
