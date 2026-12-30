param(
    [Parameter(Mandatory=$true)][string]$PackagePath,
    [Parameter(Mandatory=$true)][string]$InstallDir,
    [Parameter(Mandatory=$true)][int]$ParentPid,
    [Parameter(Mandatory=$true)][string]$ExpectedSha256
)
$ErrorActionPreference = 'Stop'
$root = Join-Path $env:LOCALAPPDATA 'XAnima'
$backupRoot = Join-Path $root 'Backups'
$workRoot = Join-Path $root 'Updates'
$logPath = Join-Path $workRoot ('update-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.log')
$backup = Join-Path $backupRoot ('XAnima_' + (Get-Date -Format 'yyyyMMdd_HHmmss'))
$staging = Join-Path $workRoot ('staging-' + [guid]::NewGuid().ToString('N'))
function Write-Log([string]$message) {
    Add-Content -LiteralPath $logPath -Value ('[' + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + '] ' + $message) -Encoding UTF8
}
try {
    New-Item -ItemType Directory -Path $workRoot -Force | Out-Null
    New-Item -ItemType Directory -Path $backupRoot -Force | Out-Null
    Write-Log 'Waiting for X Anima to close.'
    try {
        $parent = Get-Process -Id $ParentPid -ErrorAction SilentlyContinue
        if ($parent) { Wait-Process -Id $ParentPid -Timeout 120 -ErrorAction Stop }
    } catch {
        if (Get-Process -Id $ParentPid -ErrorAction SilentlyContinue) { throw 'X Anima did not close in time. No files were changed.' }
    }
    if (-not (Test-Path -LiteralPath $PackagePath -PathType Leaf)) { throw 'Update package is missing.' }
    $actualHash = (Get-FileHash -LiteralPath $PackagePath -Algorithm SHA256).Hash
    if ($actualHash -ne $ExpectedSha256.ToUpperInvariant()) { throw 'Update package SHA256 verification failed.' }
    New-Item -ItemType Directory -Path $staging -Force | Out-Null
    Expand-Archive -LiteralPath $PackagePath -DestinationPath $staging -Force
    if (-not (Test-Path -LiteralPath (Join-Path $staging 'XAnima.exe'))) { throw 'Update package does not contain XAnima.exe.' }
    Write-Log 'Creating rollback backup.'
    if (Test-Path -LiteralPath $InstallDir) { Move-Item -LiteralPath $InstallDir -Destination $backup }
    try {
        Move-Item -LiteralPath $staging -Destination $InstallDir
    } catch {
        if (Test-Path -LiteralPath $InstallDir) { Remove-Item -LiteralPath $InstallDir -Recurse -Force }
        if (Test-Path -LiteralPath $backup) { Move-Item -LiteralPath $backup -Destination $InstallDir }
        throw
    }
    $exe = Join-Path $InstallDir 'XAnima.exe'
    if (-not (Test-Path -LiteralPath $exe)) { throw 'Updated executable is missing after extraction.' }
    Write-Log 'Update installed successfully. Starting X Anima.'
    Start-Process -FilePath $exe -WorkingDirectory $InstallDir
    Write-Log ('Rollback backup: ' + $backup)
} catch {
    Write-Log ('ERROR: ' + $_.Exception.Message)
    if (-not (Test-Path -LiteralPath (Join-Path $InstallDir 'XAnima.exe')) -and (Test-Path -LiteralPath $backup)) {
        try {
            if (Test-Path -LiteralPath $InstallDir) { Remove-Item -LiteralPath $InstallDir -Recurse -Force }
            Move-Item -LiteralPath $backup -Destination $InstallDir
            Write-Log 'Previous installation restored.'
        } catch { Write-Log ('ROLLBACK ERROR: ' + $_.Exception.Message) }
    }
    Add-Type -AssemblyName System.Windows.Forms
    $message = 'X Anima could not be updated.' + [Environment]::NewLine + [Environment]::NewLine + $_.Exception.Message + [Environment]::NewLine + [Environment]::NewLine + 'Log: ' + $logPath
    [System.Windows.Forms.MessageBox]::Show($message, 'X Anima Update', [System.Windows.Forms.MessageBoxButtons]::OK, [System.Windows.Forms.MessageBoxIcon]::Error) | Out-Null
    exit 1
} finally {
    if (Test-Path -LiteralPath $staging) {
        try { Remove-Item -LiteralPath $staging -Recurse -Force } catch { }
    }
}
