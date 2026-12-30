param([string]$Commit = '')

$ErrorActionPreference = 'Stop'
$Repo = 'bogdankicibaev94-design/RUST-GRAND-THEFT-AUTO-WANTED-PLUGIN-'
$Branch = 'studio/x-anima'
$SourceRef = if ([string]::IsNullOrWhiteSpace($Commit)) { $Branch } else { $Commit }
$Desktop = [Environment]::GetFolderPath('Desktop')
$InstallDir = Join-Path $env:LOCALAPPDATA 'Programs\XAnima'
$BackupRoot = Join-Path $env:LOCALAPPDATA 'XAnima\Backups'
$WorkRoot = Join-Path $env:TEMP ('XAnima-Install-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
$LogPath = Join-Path $Desktop ('XAnima_Install_Report_' + (Get-Date -Format 'yyyyMMdd_HHmmss') + '.txt')

function Write-Log([string]$Message) {
    Write-Host $Message
    Add-Content -LiteralPath $LogPath -Value $Message -Encoding UTF8
}

try {
    New-Item -ItemType Directory -Path $WorkRoot -Force | Out-Null
    "X Anima installer started: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')" | Set-Content -LiteralPath $LogPath -Encoding UTF8

    Write-Log "[1/6] Downloading X Anima source snapshot: $SourceRef ..."
    $zip = Join-Path $WorkRoot 'source.zip'
    $uri = "https://api.github.com/repos/$Repo/zipball/$SourceRef"
    Invoke-WebRequest -Uri $uri -OutFile $zip -UseBasicParsing -Headers @{ 'User-Agent' = 'XAnima-Installer' }

    Write-Log '[2/6] Extracting branch snapshot...'
    $extract = Join-Path $WorkRoot 'source'
    Expand-Archive -LiteralPath $zip -DestinationPath $extract -Force
    $repoRoot = Get-ChildItem -LiteralPath $extract -Directory | Select-Object -First 1
    if (-not $repoRoot) { throw 'GitHub archive is empty or has an invalid structure.' }
    $appRoot = Join-Path $repoRoot.FullName 'XAnima'
    $project = Join-Path $appRoot 'src\BerriesStudio\BerriesStudio.csproj'
    $buildScript = Join-Path $appRoot 'Build-XAnima.ps1'
    if (-not (Test-Path -LiteralPath $project) -or -not (Test-Path -LiteralPath $buildScript)) {
        throw 'Downloaded branch does not contain the X Anima project and build script.'
    }

    Write-Log '[3/6] Building the self-contained Windows x64 application...'
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $buildScript
    if ($LASTEXITCODE -ne 0) { throw "Build script failed with exit code $LASTEXITCODE." }
    $publish = Join-Path $appRoot 'publish'
    $exe = Join-Path $publish 'XAnima.exe'
    if (-not (Test-Path -LiteralPath $exe)) { throw 'Build did not create XAnima.exe.' }
    $exeHash = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash

    Write-Log '[4/6] Backing up the previous installation and installing X Anima...'
    New-Item -ItemType Directory -Path $BackupRoot -Force | Out-Null
    $backup = $null
    if (Test-Path -LiteralPath $InstallDir) {
        $backup = Join-Path $BackupRoot ('XAnima_' + (Get-Date -Format 'yyyyMMdd_HHmmss'))
        Move-Item -LiteralPath $InstallDir -Destination $backup
        Write-Log "Previous installation backup: $backup"
    }
    New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
    try {
        Copy-Item -Path (Join-Path $publish '*') -Destination $InstallDir -Recurse -Force
    } catch {
        if (Test-Path -LiteralPath $InstallDir) { Remove-Item -LiteralPath $InstallDir -Recurse -Force }
        if ($backup -and (Test-Path -LiteralPath $backup)) { Move-Item -LiteralPath $backup -Destination $InstallDir }
        throw
    }

    Write-Log '[5/6] Creating shortcut and registering .xanima projects...'
    $installedExe = Join-Path $InstallDir 'XAnima.exe'
    $shortcutPath = Join-Path $Desktop 'X Anima.lnk'
    $shell = New-Object -ComObject WScript.Shell
    $shortcut = $shell.CreateShortcut($shortcutPath)
    $shortcut.TargetPath = $installedExe
    $shortcut.WorkingDirectory = $InstallDir
    $shortcut.IconLocation = "$installedExe,0"
    $shortcut.Description = 'X Anima — 3D Character & Animation Studio'
    $shortcut.Save()

    $projectKey = 'HKCU:\Software\Classes\.xanima'
    $progIdKey = 'HKCU:\Software\Classes\XAnima.Project'
    New-Item -Path $projectKey -Force | Out-Null
    Set-Item -Path $projectKey -Value 'XAnima.Project'
    New-Item -Path (Join-Path $progIdKey 'DefaultIcon') -Force | Out-Null
    New-Item -Path (Join-Path $progIdKey 'shell\open\command') -Force | Out-Null
    Set-Item -Path (Join-Path $progIdKey 'DefaultIcon') -Value ('"' + $installedExe + '",0')
    Set-Item -Path (Join-Path $progIdKey 'shell\open\command') -Value ('"' + $installedExe + '" "%1"')

    Write-Log '[6/6] Installation completed.'
    Write-Log "Installed EXE: $installedExe"
    Write-Log "SHA256: $exeHash"
    Write-Log "Desktop shortcut: $shortcutPath"
    Write-Log "Backup: $(if ($backup) { $backup } else { 'No previous X Anima installation found.' })"
    Write-Log "Report: $LogPath"

    Start-Process -FilePath $installedExe -WorkingDirectory $InstallDir
    Write-Host ''
    Write-Host 'X ANIMA INSTALLED SUCCESSFULLY' -ForegroundColor Green
    Write-Host $installedExe
} catch {
    Write-Log ('ERROR: ' + $_.Exception.Message)
    Write-Host "Installation failed. Full report: $LogPath" -ForegroundColor Red
    throw
} finally {
    try { if (Test-Path -LiteralPath $WorkRoot) { Remove-Item -LiteralPath $WorkRoot -Recurse -Force } } catch { }
}
