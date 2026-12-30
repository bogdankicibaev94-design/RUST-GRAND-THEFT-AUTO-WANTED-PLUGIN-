$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$Repo = 'bogdankicibaev94-design/RUST-GRAND-THEFT-AUTO-WANTED-PLUGIN-'
$Branch = 'berries-studio'
$ProgramRoot = Join-Path $env:LOCALAPPDATA 'Programs'
$InstallRoot = Join-Path $ProgramRoot 'BerriesStudio'
$BackupRoot = Join-Path $ProgramRoot '_Backups'
$Desktop = [Environment]::GetFolderPath('Desktop')
$LogFile = Join-Path $Desktop 'BerriesStudio_Install.log'
$BuildLog = Join-Path $Desktop 'BerriesStudio_Build_0.1.1.log'
$WorkRoot = Join-Path $env:TEMP ('BerriesStudio_' + [guid]::NewGuid().ToString('N'))
$BackupPath = $null
$OldMoved = $false
$NewInstalled = $false
$Success = $false

try {
    Start-Transcript -Path $LogFile -Force | Out-Null
    Write-Host '=== BERRIES STUDIO 0.1.1 INSTALLER ===' -ForegroundColor Cyan
    New-Item -ItemType Directory -Path $WorkRoot, $ProgramRoot, $BackupRoot -Force | Out-Null

    Write-Host '[1/7] Resolving pinned GitHub commit...' -ForegroundColor Cyan
    $Headers = @{ 'User-Agent' = 'BerriesStudio-Installer'; 'Accept' = 'application/vnd.github+json' }
    $RefUrl = "https://api.github.com/repos/$Repo/git/ref/heads/$Branch"
    $Ref = Invoke-RestMethod -Uri $RefUrl -Headers $Headers -Method Get
    $Commit = [string]$Ref.object.sha
    if ($Commit -notmatch '^[0-9a-f]{40}$') { throw 'GitHub returned an invalid commit SHA.' }
    $Raw = "https://raw.githubusercontent.com/$Repo/$Commit"
    Write-Host "Commit: $Commit"

    Write-Host '[2/7] Downloading version manifest...' -ForegroundColor Cyan
    $ManifestPath = Join-Path $WorkRoot 'InstallManifest.json'
    Invoke-WebRequest -Uri "$Raw/InstallManifest.json" -OutFile $ManifestPath -UseBasicParsing
    $Manifest = Get-Content -LiteralPath $ManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($Manifest.schema -ne 1 -or $Manifest.product -ne 'Berries Studio' -or $Manifest.version -ne '0.1.1') {
        throw 'Unexpected product or version in manifest.'
    }

    Write-Host '[3/7] Downloading source fragments and verifying SHA256...' -ForegroundColor Cyan
    $Fragments = [System.Collections.Generic.List[string]]::new()
    foreach ($Part in $Manifest.parts) {
        if ([string]$Part -notmatch '^source_archive/part-[0-9]{2}\.b64$') { throw "Invalid source part path: $Part" }
        $PartPath = Join-Path $WorkRoot ([IO.Path]::GetFileName([string]$Part))
        Invoke-WebRequest -Uri "$Raw/$Part" -OutFile $PartPath -UseBasicParsing
        $Fragments.Add((Get-Content -LiteralPath $PartPath -Raw -Encoding ASCII).Trim())
    }
    $ArchivePath = Join-Path $WorkRoot ([string]$Manifest.archive)
    [IO.File]::WriteAllBytes($ArchivePath, [Convert]::FromBase64String(($Fragments -join '')))
    $SourceHash = (Get-FileHash -LiteralPath $ArchivePath -Algorithm SHA256).Hash.ToUpperInvariant()
    if ($SourceHash -ne ([string]$Manifest.sha256).ToUpperInvariant()) {
        throw "SOURCE SHA256 MISMATCH. Expected $($Manifest.sha256); got $SourceHash"
    }
    Write-Host "Source SHA256 verified: $SourceHash" -ForegroundColor Green

    Write-Host '[4/7] Checking .NET 8 SDK...' -ForegroundColor Cyan
    $DotNetCommand = Get-Command dotnet.exe -ErrorAction SilentlyContinue
    if ($DotNetCommand) { $DotNet = $DotNetCommand.Source } else { $DotNet = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe' }
    if (!(Test-Path -LiteralPath $DotNet)) { throw '.NET 8 SDK not found. Install .NET 8 SDK and rerun.' }
    $SdkList = @(& $DotNet --list-sdks 2>&1)
    $SdkList | ForEach-Object { Write-Host $_ }
    if (!($SdkList | Where-Object { [string]$_ -match '^\s*8\.' })) { throw '.NET 8 SDK is required.' }

    $ExtractRoot = Join-Path $WorkRoot 'Extracted'
    Expand-Archive -LiteralPath $ArchivePath -DestinationPath $ExtractRoot -Force
    $SourceRoot = Join-Path $ExtractRoot 'BerriesStudio'
    $Project = Join-Path $SourceRoot 'src\BerriesStudio\BerriesStudio.csproj'
    if (!(Test-Path -LiteralPath $Project)) { throw 'BerriesStudio.csproj not found in verified archive.' }

    Write-Host '[5/7] Building self-contained Windows x64 EXE...' -ForegroundColor Cyan
    $PublishRoot = Join-Path $WorkRoot 'publish'
    New-Item -ItemType Directory -Path $PublishRoot -Force | Out-Null
    $BuildArgs = @('publish', $Project, '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true',
        '-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true',
        '-p:IncludeAllContentForSelfExtract=true', '-p:EnableWindowsTargeting=true', '-o', $PublishRoot)
    & $DotNet @BuildArgs 2>&1 | Tee-Object -FilePath $BuildLog
    $BuildExit = $LASTEXITCODE
    $BuiltExe = Join-Path $PublishRoot 'BerriesStudio.exe'
    if ($BuildExit -ne 0 -or !(Test-Path -LiteralPath $BuiltExe)) { throw "Build failed with exit code $BuildExit. See $BuildLog" }
    if ((Get-Item -LiteralPath $BuiltExe).Length -lt 1000000) { throw 'Built EXE is unexpectedly small.' }

    $Stage = Join-Path $WorkRoot 'Install'
    New-Item -ItemType Directory -Path $Stage -Force | Out-Null
    Copy-Item -Path (Join-Path $PublishRoot '*') -Destination $Stage -Recurse -Force
    New-Item -ItemType Directory -Path (Join-Path $Stage 'source') -Force | Out-Null
    Copy-Item -Path (Join-Path $SourceRoot '*') -Destination (Join-Path $Stage 'source') -Recurse -Force

    Write-Host '[6/7] Backing up previous version and installing...' -ForegroundColor Cyan
    Get-Process -Name 'BerriesStudio' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    if (Test-Path -LiteralPath $InstallRoot) {
        $BackupPath = Join-Path $BackupRoot ('BerriesStudio_' + (Get-Date -Format 'yyyyMMdd_HHmmss'))
        Move-Item -LiteralPath $InstallRoot -Destination $BackupPath
        $OldMoved = $true
        Write-Host "Backup: $BackupPath" -ForegroundColor Yellow
    }
    Move-Item -LiteralPath $Stage -Destination $InstallRoot
    $NewInstalled = $true
    $InstalledExe = Join-Path $InstallRoot 'BerriesStudio.exe'

    $Shell = New-Object -ComObject WScript.Shell
    $Shortcut = $Shell.CreateShortcut((Join-Path $Desktop 'Berries Studio.lnk'))
    $Shortcut.TargetPath = $InstalledExe
    $Shortcut.WorkingDirectory = $InstallRoot
    $Shortcut.IconLocation = $InstalledExe + ',0'
    $Shortcut.Description = 'Berries Studio 3D Editor'
    $Shortcut.Save()
    [void][Runtime.InteropServices.Marshal]::ReleaseComObject($Shell)

    $Classes = 'HKCU:\Software\Classes'
    New-Item (Join-Path $Classes '.berries3d') -Force | Out-Null
    Set-Item (Join-Path $Classes '.berries3d') 'BerriesStudio.Project'
    New-Item (Join-Path $Classes 'BerriesStudio.Project\DefaultIcon') -Force | Out-Null
    Set-Item (Join-Path $Classes 'BerriesStudio.Project\DefaultIcon') ('"' + $InstalledExe + '",0')
    New-Item (Join-Path $Classes 'BerriesStudio.Project\shell\open\command') -Force | Out-Null
    Set-Item (Join-Path $Classes 'BerriesStudio.Project\shell\open\command') ('"' + $InstalledExe + '" "%1"')

    Write-Host '[7/7] Running startup smoke test...' -ForegroundColor Cyan
    $CrashLog = Join-Path $env:LOCALAPPDATA 'BerriesStudio\Logs\crash.log'
    $CrashLogBefore = if (Test-Path -LiteralPath $CrashLog) { (Get-Item -LiteralPath $CrashLog).LastWriteTimeUtc } else { [datetime]::MinValue }
    $App = Start-Process -FilePath $InstalledExe -WorkingDirectory $InstallRoot -PassThru
    Start-Sleep -Seconds 7
    $App.Refresh()
    if ($App.HasExited) { throw "Application exited during startup test. Exit code: $($App.ExitCode)" }
    if ((Test-Path -LiteralPath $CrashLog) -and (Get-Item -LiteralPath $CrashLog).LastWriteTimeUtc -gt $CrashLogBefore) {
        Stop-Process -Id $App.Id -Force -ErrorAction SilentlyContinue
        throw "Application logged a startup exception. See $CrashLog"
    }

    $InstalledHash = (Get-FileHash -LiteralPath $InstalledExe -Algorithm SHA256).Hash.ToUpperInvariant()
    $DesktopExe = Join-Path $Desktop 'BerriesStudio.exe'
    if (Test-Path -LiteralPath $DesktopExe) {
        $DesktopBackup = Join-Path $BackupRoot ('BerriesStudio_DesktopExe_' + (Get-Date -Format 'yyyyMMdd_HHmmss') + '.exe')
        Copy-Item -LiteralPath $DesktopExe -Destination $DesktopBackup -Force
        Write-Host "Previous desktop EXE backup: $DesktopBackup" -ForegroundColor Yellow
    }
    Copy-Item -LiteralPath $InstalledExe -Destination $DesktopExe -Force
    $DesktopHash = (Get-FileHash -LiteralPath $DesktopExe -Algorithm SHA256).Hash.ToUpperInvariant()
    if ($DesktopHash -ne $InstalledHash) { throw 'Desktop EXE SHA256 mismatch.' }

    Write-Host ''
    Write-Host 'BERRIES STUDIO 0.1.1 INSTALLED AND RUNNING' -ForegroundColor Green
    Write-Host "Git commit: $Commit"
    Write-Host "Source SHA256: $SourceHash"
    Write-Host "Installed EXE: $InstalledExe"
    Write-Host "Installed EXE SHA256: $InstalledHash"
    Write-Host "Desktop EXE: $DesktopExe"
    Write-Host "Desktop EXE SHA256 verified: $DesktopHash"
    Write-Host "Shortcut: $(Join-Path $Desktop 'Berries Studio.lnk')"
    Write-Host "Build log: $BuildLog"
    Write-Host "Install log: $LogFile"
    $Success = $true
}
catch {
    Write-Host "INSTALLATION FAILED: $($_.Exception.Message)" -ForegroundColor Red
    if ($NewInstalled -and (Test-Path -LiteralPath $InstallRoot)) {
        $Failed = Join-Path $BackupRoot ('BerriesStudio_FAILED_' + (Get-Date -Format 'yyyyMMdd_HHmmss'))
        try { Move-Item -LiteralPath $InstallRoot -Destination $Failed; Write-Host "Failed install preserved: $Failed" -ForegroundColor Yellow } catch {}
    }
    if ($OldMoved -and $BackupPath -and (Test-Path -LiteralPath $BackupPath) -and !(Test-Path -LiteralPath $InstallRoot)) {
        try { Move-Item -LiteralPath $BackupPath -Destination $InstallRoot; Write-Host 'Previous installation restored.' -ForegroundColor Green } catch { Write-Host "ROLLBACK FAILED: $($_.Exception.Message)" -ForegroundColor Red }
    }
    Write-Host "Work files kept: $WorkRoot" -ForegroundColor Yellow
    Write-Host "Install log: $LogFile" -ForegroundColor Yellow
}
finally {
    try { Stop-Transcript | Out-Null } catch {}
    if ($Success -and (Test-Path -LiteralPath $WorkRoot)) { Remove-Item -LiteralPath $WorkRoot -Recurse -Force -ErrorAction SilentlyContinue }
}
