﻿[CmdletBinding()]
param(
    [string]$RustPath,
    [string]$BlendPath,
    [string]$ServerRoot = 'C:\RustServer',
    [string]$WorkRoot = (Join-Path $env:LOCALAPPDATA 'BerriesWanted\ModelPrep')
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$RunId = Get-Date -Format 'yyyyMMdd_HHmmss'
$RunRoot = Join-Path $WorkRoot $RunId
$ToolsRoot = Join-Path $WorkRoot 'Tools'
$LogPath = Join-Path $RunRoot 'Prepare-BerriesWantedModel.log'
$ReportPath = Join-Path $RunRoot 'Prepare-BerriesWantedModel_Report.json'

$Repo = 'bogdankicibaev94-design/RUST-GRAND-THEFT-AUTO-WANTED-PLUGIN-'
$Branch = 'feature/berrieswanted-custom-visual-bridge'
$RawRoot = "https://raw.githubusercontent.com/$Repo/$Branch"

$AssetStudioUrl = 'https://github.com/CalvBot/Rust-Asset-Studio/releases/download/v1.0.0/RustAssetStudio.v1.0.0.net8.zip'
$AssetStudioSha256 = '49D1F96CF497C888219C2485E9674F41A230B92971FBD12EFB2D61B746B1ED9D'

$PythonExportPath = 'client/tools/Export-BerriesBlend.py'
$PythonExportBlob = '36ef1b899e9c1bdf54d726a6eb5cc68fb3bfb01f'
$UnityBuilderPath = 'client/UnityEditor/BuildBerriesWantedBundle.cs'
$UnityBuilderBlob = 'aa85856ca4da6bef8fc497617fa4387b2161ed31'
$ClientPluginPath = 'client/BerriesWantedClient.cs'
$ClientPluginBlob = '12820f054e0654c684c65544574a65675d25b0e9'
$ClientHookPath = 'client/carbonc.json'
$ClientHookBlob = 'dfff03fc492894e63368607d29548964b487cbb6'
$ServerPluginPath = 'BerriesWanted.cs'
$ServerPluginBlob = '06a61def4279921f69bba2b22815af8ee453b3e4'

$Result = [ordered]@{
    StartedAt = (Get-Date).ToString('s')
    Status = 'STARTED'
    RustPath = $null
    BundlesPath = $null
    BlendPath = $null
    RustUnityVersion = $null
    UnityEditorPath = $null
    BlenderPath = $null
    AssetStudioPath = $null
    ReferenceFbxCount = 0
    ReferenceFbx = $null
    CustomFbx = $null
    ModelReportPath = $null
    ModelRigged = $false
    RigMatchesRustScientist = $false
    UnityBundleBuilt = $false
    UnityBundleSHA256 = $null
    ClientLoaderFound = $false
    ClientBridgeInstalled = $false
    ServerPluginInstalled = $false
    BackupRoot = $null
    Warnings = @()
    Errors = @()
    NextAction = $null
}

New-Item -ItemType Directory -Path $RunRoot, $ToolsRoot -Force | Out-Null
$Result.BackupRoot = Join-Path $RunRoot 'Backups'
New-Item -ItemType Directory -Path $Result.BackupRoot -Force | Out-Null

function Write-Log {
    param([string]$Message, [string]$Level = 'INFO')
    $line = '[{0}] [{1}] {2}' -f (Get-Date -Format 'HH:mm:ss'), $Level, $Message
    Write-Host $line
    Add-Content -LiteralPath $LogPath -Value $line -Encoding UTF8
}

function Add-Warning {
    param([string]$Message)
    $Result.Warnings += $Message
    Write-Log $Message 'WARN'
}

function Get-GitBlobSha1 {
    param([string]$Path)
    $bytes = [System.IO.File]::ReadAllBytes($Path)
    $header = [System.Text.Encoding]::ASCII.GetBytes(('blob {0}' -f $bytes.Length) + [char]0)
    $buffer = New-Object byte[] ($header.Length + $bytes.Length)
    [Array]::Copy($header, 0, $buffer, 0, $header.Length)
    [Array]::Copy($bytes, 0, $buffer, $header.Length, $bytes.Length)
    $sha = [System.Security.Cryptography.SHA1]::Create()
    try {
        return ([BitConverter]::ToString($sha.ComputeHash($buffer))).Replace('-', '').ToLowerInvariant()
    }
    finally {
        $sha.Dispose()
    }
}

function Download-VerifiedGitBlob {
    param(
        [string]$RelativePath,
        [string]$ExpectedBlob,
        [string]$Destination
    )
    $url = "$RawRoot/$RelativePath"
    Write-Log "Downloading verified project file: $RelativePath"
    Invoke-WebRequest -Uri $url -OutFile $Destination -UseBasicParsing -Headers @{ 'User-Agent' = 'BerriesWanted-ModelPrep/1.0' }
    $actual = Get-GitBlobSha1 -Path $Destination
    if ($actual -ne $ExpectedBlob) {
        Remove-Item -LiteralPath $Destination -Force -ErrorAction SilentlyContinue
        throw "Git blob SHA mismatch for $RelativePath. Expected $ExpectedBlob; got $actual"
    }
}

function Get-SteamLibraryRoots {
    $roots = New-Object System.Collections.Generic.List[string]
    $registryPaths = @(
        'HKCU:\Software\Valve\Steam',
        'HKLM:\Software\WOW6432Node\Valve\Steam',
        'HKLM:\Software\Valve\Steam'
    )

    foreach ($key in $registryPaths) {
        try {
            $item = Get-ItemProperty -LiteralPath $key -ErrorAction Stop
            if ($item.InstallPath) { $roots.Add([string]$item.InstallPath) }
            elseif ($item.SteamPath) { $roots.Add([string]$item.SteamPath) }
        } catch { }
    }

    $programFilesX86 = [Environment]::GetEnvironmentVariable('ProgramFiles(x86)')
    $roots.Add((Join-Path $programFilesX86 'Steam'))
    $roots.Add((Join-Path $env:ProgramFiles 'Steam'))

    $libraries = New-Object System.Collections.Generic.List[string]
    foreach ($root in ($roots | Select-Object -Unique)) {
        if ([string]::IsNullOrWhiteSpace($root)) { continue }
        if (Test-Path -LiteralPath $root) { $libraries.Add($root) }

        $vdf = Join-Path $root 'steamapps\libraryfolders.vdf'
        if (Test-Path -LiteralPath $vdf) {
            $text = Get-Content -LiteralPath $vdf -Raw
            foreach ($match in [regex]::Matches($text, '"path"\s+"([^"]+)"')) {
                $path = $match.Groups[1].Value.Replace('\\', '\')
                if (Test-Path -LiteralPath $path) { $libraries.Add($path) }
            }
        }
    }

    return @($libraries | Select-Object -Unique)
}

function Find-RustInstall {
    param([string]$RequestedPath)

    $candidates = New-Object System.Collections.Generic.List[string]
    if ($RequestedPath) { $candidates.Add($RequestedPath) }

    foreach ($library in (Get-SteamLibraryRoots)) {
        $candidates.Add((Join-Path $library 'steamapps\common\Rust'))
        $candidates.Add((Join-Path $library 'steamapps\common\RustStaging'))
    }

    $candidates.Add('C:\Program Files (x86)\Steam\steamapps\common\Rust')
    $candidates.Add('C:\Steam\steamapps\common\Rust')

    foreach ($candidate in ($candidates | Select-Object -Unique)) {
        if (-not (Test-Path -LiteralPath $candidate)) { continue }

        $bundleCandidates = @(
            (Join-Path $candidate 'Bundles'),
            (Join-Path $candidate 'RustClient_Data\StreamingAssets\Bundles'),
            (Join-Path $candidate 'Rust_Data\StreamingAssets\Bundles')
        )
        foreach ($bundle in $bundleCandidates) {
            if (Test-Path -LiteralPath $bundle) {
                return [pscustomobject]@{
                    Root = (Resolve-Path -LiteralPath $candidate).Path
                    Bundles = (Resolve-Path -LiteralPath $bundle).Path
                }
            }
        }
    }

    return $null
}

function Find-BlenderExe {
    $command = Get-Command blender.exe -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }

    $programFilesX86 = [Environment]::GetEnvironmentVariable('ProgramFiles(x86)')
    $roots = @(
        (Join-Path $env:ProgramFiles 'Blender Foundation'),
        (Join-Path $programFilesX86 'Blender Foundation')
    )
    foreach ($root in $roots) {
        if (-not (Test-Path -LiteralPath $root)) { continue }
        $items = Get-ChildItem -LiteralPath $root -Directory -ErrorAction SilentlyContinue |
            Sort-Object Name -Descending
        foreach ($item in $items) {
            $exe = Join-Path $item.FullName 'blender.exe'
            if (Test-Path -LiteralPath $exe) { return $exe }
        }
    }
    return $null
}

function Find-BlendFile {
    param([string]$RequestedPath)

    if ($RequestedPath -and (Test-Path -LiteralPath $RequestedPath)) {
        return (Resolve-Path -LiteralPath $RequestedPath).Path
    }

    $documents = [Environment]::GetFolderPath('MyDocuments')
    $candidates = @(
        (Join-Path $env:USERPROFILE 'OneDrive\Документы\Синий ученый.blend'),
        (Join-Path $env:USERPROFILE 'OneDrive\Documents\Синий ученый.blend'),
        (Join-Path $documents 'Синий ученый.blend'),
        (Join-Path $env:USERPROFILE 'Documents\Синий ученый.blend')
    )
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate) {
            return (Resolve-Path -LiteralPath $candidate).Path
        }
    }
    return $null
}

function Find-RustUnityVersion {
    $logs = @(
        (Join-Path $env:USERPROFILE 'AppData\LocalLow\Facepunch Studios LTD\Rust\Player.log'),
        (Join-Path $env:USERPROFILE 'AppData\LocalLow\Facepunch Studios LTD\Rust\Player-prev.log')
    )
    foreach ($log in $logs) {
        if (-not (Test-Path -LiteralPath $log)) { continue }
        $match = Select-String -LiteralPath $log -Pattern 'Initialize engine version:\s*([0-9]+\.[0-9]+\.[0-9]+f[0-9]+)' |
            Select-Object -First 1
        if ($match -and $match.Matches.Count -gt 0) {
            return $match.Matches[0].Groups[1].Value
        }
    }
    return $null
}

function Find-UnityEditor {
    param([string]$Version)
    if (-not $Version) { return $null }

    $programFilesX86 = [Environment]::GetEnvironmentVariable('ProgramFiles(x86)')
    $roots = @(
        (Join-Path $env:ProgramFiles 'Unity\Hub\Editor'),
        (Join-Path $programFilesX86 'Unity\Hub\Editor'),
        (Join-Path $env:LOCALAPPDATA 'Programs\Unity Hub\Editor')
    )
    foreach ($root in $roots) {
        $exe = Join-Path $root "$Version\Editor\Unity.exe"
        if (Test-Path -LiteralPath $exe) { return $exe }
    }
    return $null
}

function Find-BlenderRigged {
    param($ModelReport)
    $arms = @($ModelReport.armature_objects)
    $skinned = @($ModelReport.skinned_meshes)
    return ($arms.Count -gt 0 -and $skinned.Count -gt 0)
}

try {
    Write-Log 'BerriesWanted model preparation started.'
    Write-Log 'The script keeps the source .blend unchanged and does not disable EAC.'

    $rust = Find-RustInstall -RequestedPath $RustPath
    if (-not $rust) {
        throw 'Rust client install with a readable Bundles folder was not found. Run again with -RustPath "FULL_PATH_TO_RUST".'
    }
    $Result.RustPath = $rust.Root
    $Result.BundlesPath = $rust.Bundles
    Write-Log "Rust found: $($rust.Root)"
    Write-Log "Rust bundles: $($rust.Bundles)"

    $blend = Find-BlendFile -RequestedPath $BlendPath
    if (-not $blend) {
        throw 'The Blender source file was not found. Run again with -BlendPath "C:\...\Синий ученый.blend".'
    }
    $Result.BlendPath = $blend
    Write-Log "Blender source found: $blend"

    $blenderExe = Find-BlenderExe
    if (-not $blenderExe) {
        throw 'blender.exe was not found. Install Blender or add it to PATH; the source .blend file will not be changed.'
    }
    $Result.BlenderPath = $blenderExe
    Write-Log "Blender found: $blenderExe"

    $assetStudioDir = Join-Path $ToolsRoot 'RustAssetStudio-1.0.0'
    $assetStudioZip = Join-Path $ToolsRoot 'RustAssetStudio.v1.0.0.net8.zip'
    $cliPath = $null

    if (Test-Path -LiteralPath $assetStudioDir) {
        $found = Get-ChildItem -LiteralPath $assetStudioDir -File -Recurse -ErrorAction SilentlyContinue |
            Where-Object { $_.Name -in @('AssetStudioCLI.exe', 'AssetStudio.CLI.exe') } |
            Select-Object -First 1
        if ($found) { $cliPath = $found.FullName }
    }

    if (-not $cliPath) {
        Write-Log 'Downloading Rust Asset Studio v1.0.0 (SHA256-verified).'
        if (-not (Test-Path -LiteralPath $assetStudioZip) -or
            (Get-FileHash -LiteralPath $assetStudioZip -Algorithm SHA256).Hash -ne $AssetStudioSha256) {
            Invoke-WebRequest -Uri $AssetStudioUrl -OutFile $assetStudioZip -UseBasicParsing -Headers @{ 'User-Agent' = 'BerriesWanted-ModelPrep/1.0' }
        }

        $zipHash = (Get-FileHash -LiteralPath $assetStudioZip -Algorithm SHA256).Hash
        if ($zipHash -ne $AssetStudioSha256) {
            throw "Rust Asset Studio ZIP SHA256 mismatch. Expected $AssetStudioSha256; got $zipHash"
        }

        if (Test-Path -LiteralPath $assetStudioDir) {
            Remove-Item -LiteralPath $assetStudioDir -Recurse -Force
        }
        New-Item -ItemType Directory -Path $assetStudioDir -Force | Out-Null
        Expand-Archive -LiteralPath $assetStudioZip -DestinationPath $assetStudioDir -Force

        $found = Get-ChildItem -LiteralPath $assetStudioDir -File -Recurse |
            Where-Object { $_.Name -in @('AssetStudioCLI.exe', 'AssetStudio.CLI.exe') } |
            Select-Object -First 1
        if (-not $found) {
            throw 'The verified Rust Asset Studio archive did not contain AssetStudioCLI.exe or AssetStudio.CLI.exe.'
        }
        $cliPath = $found.FullName
    }

    $Result.AssetStudioPath = $cliPath
    Write-Log "Rust Asset Studio CLI: $cliPath"

    $dotnetCommand = Get-Command dotnet.exe -ErrorAction SilentlyContinue
    if ($dotnetCommand) {
        $runtimeList = & $dotnetCommand.Source --list-runtimes 2>$null
        if (-not ($runtimeList -match '^Microsoft\.WindowsDesktop\.App 8\.')) {
            Add-Warning 'Microsoft.WindowsDesktop.App 8.x runtime was not detected. Rust Asset Studio may require the .NET 8 Desktop Runtime.'
        }
    }
    else {
        Add-Warning 'dotnet.exe was not found on PATH. Rust Asset Studio may fail if its .NET runtime is not installed.'
    }

    $referenceOut = Join-Path $RunRoot 'RustScientistReference'
    New-Item -ItemType Directory -Path $referenceOut -Force | Out-Null
    $assetScanLog = Join-Path $RunRoot 'RustAssetStudio-Scan.log'
    Write-Log 'Scanning Rust bundles for scientist prefab containers and exporting GameObject/Animator FBX assets.'
    & $cliPath $rust.Bundles $referenceOut --types GameObject Animator --containers scientist --group_assets ByContainer --logger_flags Info Warning Error 2>&1 |
        Tee-Object -FilePath $assetScanLog
    $assetStudioExit = $LASTEXITCODE

    $referenceFiles = @(Get-ChildItem -LiteralPath $referenceOut -Filter '*.fbx' -File -Recurse -ErrorAction SilentlyContinue)
    $Result.ReferenceFbxCount = $referenceFiles.Count
    if ($referenceFiles.Count -gt 0) {
        $best = $referenceFiles |
            Sort-Object @{ Expression = { if ($_.FullName -match 'scientist') { 1 } else { 0 } }; Descending = $true },
                        @{ Expression = { $_.Length }; Descending = $true } |
            Select-Object -First 1
        $referenceFbx = $best.FullName
        $Result.ReferenceFbx = $referenceFbx
        Write-Log "Exported $($referenceFiles.Count) FBX reference asset(s). Bone reference candidate: $referenceFbx"
    }
    else {
        Add-Warning "Rust Asset Studio exported no FBX files (exit code $assetStudioExit). The scan log is $assetScanLog"
        throw 'Could not extract a scientist reference FBX from the installed Rust bundles.'
    }

    $pythonPath = Join-Path $RunRoot 'Export-BerriesBlend.py'
    Download-VerifiedGitBlob -RelativePath $PythonExportPath -ExpectedBlob $PythonExportBlob -Destination $pythonPath

    $customFbx = Join-Path $RunRoot 'BW_SpecialForces.fbx'
    $modelReportPath = Join-Path $RunRoot 'BlenderModelReport.json'
    $blenderLog = Join-Path $RunRoot 'Blender-Export.log'

    Write-Log 'Exporting the user .blend to FBX and comparing its armature bones with the extracted Rust scientist rig.'
    & $blenderExe -b $blend --python $pythonPath -- --fbx $customFbx --report $modelReportPath --reference $referenceFbx 2>&1 |
        Tee-Object -FilePath $blenderLog
    $blenderExit = $LASTEXITCODE
    if ($blenderExit -ne 0 -or -not (Test-Path -LiteralPath $modelReportPath)) {
        throw "Blender FBX export failed (exit code $blenderExit). See $blenderLog"
    }

    $modelReport = Get-Content -LiteralPath $modelReportPath -Raw | ConvertFrom-Json
    $Result.CustomFbx = $customFbx
    $Result.ModelReportPath = $modelReportPath
    $meshCount = @($modelReport.mesh_objects).Count
    $skinnedCount = @($modelReport.skinned_meshes).Count
    $autoRigErrorCount = @($modelReport.auto_rig_errors).Count
    $Result.ModelRigged = ($meshCount -gt 0 -and $skinnedCount -eq $meshCount -and $autoRigErrorCount -eq 0)
    $Result.RigMatchesRustScientist = (
        $modelReport.reference_bone_count -gt 0 -and
        @($modelReport.missing_from_reference).Count -eq 0
    )

    Write-Log "Model meshes: $meshCount; armatures: $(@($modelReport.armature_objects).Count); skinned meshes: $skinnedCount; auto-rigged: $(@($modelReport.auto_rigged_meshes).Count); auto-rig errors: $autoRigErrorCount."
    Write-Log "Rig match: $($modelReport.matching_bone_count)/$($modelReport.custom_bone_count) final bone names found in the Rust scientist rig."

    if (-not $Result.ModelRigged) {
        Add-Warning 'The .blend does not contain a skinned mesh with an armature modifier. It cannot safely replace an animated Rust scientist yet.'
    }
    if (-not $Result.RigMatchesRustScientist) {
        Add-Warning 'The custom rig is not fully compatible with the extracted Rust scientist skeleton. The client bridge would keep the native model visible.'
    }

    $unityVersion = Find-RustUnityVersion
    $Result.RustUnityVersion = $unityVersion
    if (-not $unityVersion) {
        Add-Warning 'Could not read the exact Unity editor version from Rust Player.log. Unity AssetBundle build was skipped rather than guessing.'
    }
    else {
        Write-Log "Rust client Unity version: $unityVersion"
    }

    $unityExe = Find-UnityEditor -Version $unityVersion
    if ($unityVersion -and -not $unityExe) {
        Add-Warning "Unity Editor $unityVersion is not installed. No other editor version will be substituted."
    }
    if ($unityExe) { $Result.UnityEditorPath = $unityExe }

    if ($Result.ModelRigged -and $Result.RigMatchesRustScientist -and [bool]$modelReport.bundle_ready -and $unityExe) {
        $unityBuilder = Join-Path $RunRoot 'BuildBerriesWantedBundle.cs'
        Download-VerifiedGitBlob -RelativePath $UnityBuilderPath -ExpectedBlob $UnityBuilderBlob -Destination $unityBuilder

        $projectRoot = Join-Path $RunRoot 'UnityProject'
        if (-not (Test-Path -LiteralPath (Join-Path $projectRoot 'ProjectSettings\ProjectVersion.txt'))) {
            if (-not (Test-Path -LiteralPath $projectRoot)) {
                Write-Log "Creating a minimal Unity project for editor $unityVersion."
                & $unityExe -batchmode -quit -createProject $projectRoot -logFile (Join-Path $RunRoot 'Unity-CreateProject.log')
                if ($LASTEXITCODE -ne 0) {
                    throw "Unity project creation failed. See $(Join-Path $RunRoot 'Unity-CreateProject.log')"
                }
            }
        }

        $projectVersionPath = Join-Path $projectRoot 'ProjectSettings\ProjectVersion.txt'
        if (-not (Test-Path -LiteralPath $projectVersionPath)) {
            New-Item -ItemType Directory -Path (Split-Path $projectVersionPath) -Force | Out-Null
            Set-Content -LiteralPath $projectVersionPath -Value "m_EditorVersion: $unityVersion" -Encoding ASCII
        }

        $sourceFolder = Join-Path $projectRoot 'Assets\BerriesWanted\Source'
        $editorFolder = Join-Path $projectRoot 'Assets\Editor'
        New-Item -ItemType Directory -Path $sourceFolder, $editorFolder -Force | Out-Null
        Copy-Item -LiteralPath $customFbx -Destination (Join-Path $sourceFolder 'BW_SpecialForces.fbx') -Force
        Copy-Item -LiteralPath $unityBuilder -Destination (Join-Path $editorFolder 'BuildBerriesWantedBundle.cs') -Force

        $unityBuildLog = Join-Path $RunRoot 'Unity-AssetBundle-Build.log'
        Write-Log 'Building BerriesWantedModels.bundle with the exact Unity editor version used by Rust.'
        & $unityExe -batchmode -quit -projectPath $projectRoot -executeMethod BerriesWantedBundleBuilder.BuildWindows -logFile $unityBuildLog
        if ($LASTEXITCODE -ne 0) {
            throw "Unity AssetBundle build failed (exit code $LASTEXITCODE). See $unityBuildLog"
        }

        $builtBundle = Join-Path $projectRoot 'Build\AssetBundles\BerriesWantedModels.bundle'
        if (-not (Test-Path -LiteralPath $builtBundle)) {
            throw "Unity reported success but the AssetBundle was not found: $builtBundle"
        }

        $outputFolder = Join-Path $RunRoot 'Output'
        New-Item -ItemType Directory -Path $outputFolder -Force | Out-Null
        $outputBundle = Join-Path $outputFolder 'BerriesWantedModels.bundle'
        Copy-Item -LiteralPath $builtBundle -Destination $outputBundle -Force
        $Result.UnityBundleSHA256 = (Get-FileHash -LiteralPath $outputBundle -Algorithm SHA256).Hash
        $Result.UnityBundleBuilt = $true
        Write-Log "AssetBundle ready: $outputBundle"
        Write-Log "AssetBundle SHA256: $($Result.UnityBundleSHA256)"
    }
    else {
        Add-Warning 'AssetBundle generation was skipped because the rig comparison or exact Unity Editor prerequisite did not pass.'
    }

    $clientLoaderCandidates = @()
    $pluginsFolder = Join-Path $rust.Root 'BepInEx\plugins'
    if (Test-Path -LiteralPath $pluginsFolder) {
        $clientLoaderCandidates = @(Get-ChildItem -LiteralPath $pluginsFolder -Filter '*Carbon*Client*.dll' -File -Recurse -ErrorAction SilentlyContinue)
    }
    $winhttpPath = Join-Path $rust.Root 'winhttp.dll'
    $Result.ClientLoaderFound = ($clientLoaderCandidates.Count -gt 0 -and (Test-Path -LiteralPath $winhttpPath))

    if ($Result.UnityBundleBuilt -and $Result.ClientLoaderFound) {
        Add-Warning 'A Carbon.Client loader was detected. This client framework is obsolete, has no published release, and is incompatible with EAC. The script will only deploy the experimental bridge after a successful bundle build; use a private EAC-disabled test client only.'
    }
    elseif (-not $Result.ClientLoaderFound) {
        Add-Warning 'No Carbon.Client loader was detected in the Rust client. A normal Oxide/Carbon server plugin cannot distribute a new model to unmodified clients.'
    }

    $clientPackage = Join-Path $RunRoot 'ClientPackage-Staged'
    New-Item -ItemType Directory -Path $clientPackage -Force | Out-Null

    $clientScript = Join-Path $clientPackage 'BerriesWantedClient.cs'
    Download-VerifiedGitBlob -RelativePath $ClientPluginPath -ExpectedBlob $ClientPluginBlob -Destination $clientScript

    $hookManifest = Join-Path $clientPackage 'carbonc.json'
    Download-VerifiedGitBlob -RelativePath $ClientHookPath -ExpectedBlob $ClientHookBlob -Destination $hookManifest

    if ($Result.UnityBundleBuilt) {
        Copy-Item -LiteralPath (Join-Path $RunRoot 'Output\BerriesWantedModels.bundle') -Destination (Join-Path $clientPackage 'BerriesWantedModels.bundle') -Force
    }

    $serverPluginStaged = Join-Path $RunRoot 'BerriesWanted-beta30.cs'
    Download-VerifiedGitBlob -RelativePath $ServerPluginPath -ExpectedBlob $ServerPluginBlob -Destination $serverPluginStaged

    if ($Result.UnityBundleBuilt -and $Result.ClientLoaderFound) {
        $deploymentTargets = New-Object System.Collections.Generic.List[object]
        try {
            $clientScriptsRoot = Join-Path $rust.Root 'BepInEx\carbon\BerriesWanted'
            $clientModelsRoot = Join-Path $clientScriptsRoot 'models'
            $clientManifestPath = Join-Path $rust.Root 'BepInEx\plugins\carbonc.json'
            $serverPluginFolder = Join-Path $ServerRoot 'oxide\plugins'
            $liveServerPlugin = Join-Path $serverPluginFolder 'BerriesWanted.cs'

            if (-not (Test-Path -LiteralPath $clientManifestPath)) {
                throw "Carbon.Client loader was detected but carbonc.json is missing: $clientManifestPath"
            }

            $manifest = Get-Content -LiteralPath $clientManifestPath -Raw | ConvertFrom-Json
            if ($null -eq $manifest.Hooks) {
                Add-Member -InputObject $manifest -MemberType NoteProperty -Name Hooks -Value ([pscustomobject]@{}) -Force
            }
            if ($manifest.Hooks -is [System.Array] -or $manifest.Hooks -is [string]) {
                throw 'carbonc.json Hooks is not a category dictionary; refusing to overwrite the incompatible manifest.'
            }
            if ($null -eq $manifest.Hooks.PSObject.Properties['Rust']) {
                Add-Member -InputObject $manifest.Hooks -MemberType NoteProperty -Name Rust -Value @() -Force
            }

            $hookList = @($manifest.Hooks.Rust)
            $hookExists = $false
            foreach ($hook in $hookList) {
                if ($hook.HookName -eq 'OnEntitySpawned' -and
                    $hook.PatchType -eq 'BaseNetworkable' -and
                    $hook.PatchMethod -eq 'ClientSpawn') {
                    $hookExists = $true
                }
            }
            if (-not $hookExists) {
                $newHook = [pscustomobject]@{
                    HookName = 'OnEntitySpawned'
                    HookParameters = @('__instance')
                    ReturnNonNull = $false
                    PatchType = 'BaseNetworkable'
                    PatchMethod = 'ClientSpawn'
                    PatchReturnType = $null
                    PatchParameters = @()
                }
                $manifest.Hooks.Rust = @($hookList + $newHook)
            }

            $clientBackup = Join-Path $Result.BackupRoot 'RustClient'
            $serverBackup = Join-Path $Result.BackupRoot 'Server'
            New-Item -ItemType Directory -Path $clientBackup -Force | Out-Null
            New-Item -ItemType Directory -Path $serverBackup -Force | Out-Null

            $plannedTargets = @(
                [pscustomobject]@{ Path = (Join-Path $clientScriptsRoot 'BerriesWantedClient.cs'); Backup = (Join-Path $clientBackup 'BerriesWantedClient.cs') },
                [pscustomobject]@{ Path = (Join-Path $clientModelsRoot 'BerriesWantedModels.bundle'); Backup = (Join-Path $clientBackup 'BerriesWantedModels.bundle') },
                [pscustomobject]@{ Path = $clientManifestPath; Backup = (Join-Path $clientBackup 'carbonc.json') }
            )
            if (Test-Path -LiteralPath $serverPluginFolder) {
                $plannedTargets += [pscustomobject]@{ Path = $liveServerPlugin; Backup = (Join-Path $serverBackup 'BerriesWanted.cs') }
            }
            else {
                Add-Warning "Server plugin folder not found at $serverPluginFolder; client bundle will be staged without updating the server."
            }

            foreach ($item in $plannedTargets) {
                $existed = Test-Path -LiteralPath $item.Path
                if ($existed) {
                    New-Item -ItemType Directory -Path (Split-Path -Parent $item.Backup) -Force | Out-Null
                    Copy-Item -LiteralPath $item.Path -Destination $item.Backup -Force
                }
                $deploymentTargets.Add([pscustomobject]@{
                    Path = $item.Path
                    Backup = $item.Backup
                    Existed = $existed
                })
            }

            New-Item -ItemType Directory -Path $clientScriptsRoot, $clientModelsRoot -Force | Out-Null
            Copy-Item -LiteralPath $clientScript -Destination (Join-Path $clientScriptsRoot 'BerriesWantedClient.cs') -Force
            Copy-Item -LiteralPath (Join-Path $RunRoot 'Output\BerriesWantedModels.bundle') -Destination (Join-Path $clientModelsRoot 'BerriesWantedModels.bundle') -Force
            $manifest | ConvertTo-Json -Depth 30 | Set-Content -LiteralPath $clientManifestPath -Encoding UTF8
            $Result.ClientBridgeInstalled = $true
            Write-Log 'Installed the BerriesWanted client script and model bundle. Existing Carbon hooks were preserved.'

            if (Test-Path -LiteralPath $serverPluginFolder) {
                Copy-Item -LiteralPath $serverPluginStaged -Destination $liveServerPlugin -Force
                $Result.ServerPluginInstalled = $true
                Write-Log "Installed BerriesWanted beta30 to $liveServerPlugin. Reload it from the server console after reviewing the backup."
            }
        }
        catch {
            $deployError = $_.Exception.Message
            Write-Log 'Deployment failed; restoring every target from its pre-install state.' 'WARN'
            for ($i = $deploymentTargets.Count - 1; $i -ge 0; $i--) {
                $item = $deploymentTargets[$i]
                try {
                    if ($item.Existed -and (Test-Path -LiteralPath $item.Backup)) {
                        New-Item -ItemType Directory -Path (Split-Path -Parent $item.Path) -Force | Out-Null
                        Copy-Item -LiteralPath $item.Backup -Destination $item.Path -Force
                    }
                    elseif (-not $item.Existed -and (Test-Path -LiteralPath $item.Path)) {
                        Remove-Item -LiteralPath $item.Path -Force
                    }
                }
                catch {
                    Add-Warning ("Rollback failed for " + $item.Path + ": " + $_.Exception.Message)
                }
            }
            $Result.ClientBridgeInstalled = $false
            $Result.ServerPluginInstalled = $false
            Add-Warning ("Automatic deployment rolled back: " + $deployError)
        }
    }

    $Result.Status = if ($Result.ClientBridgeInstalled -and $Result.ServerPluginInstalled) {
        'EXPERIMENTAL_BRIDGE_STAGED_FOR_PRIVATE_TEST'
    } elseif ($Result.UnityBundleBuilt -and $Result.ClientLoaderFound) {
        'BUNDLE_READY_CLIENT_BRIDGE_UNVERIFIED'
    } elseif ($Result.UnityBundleBuilt) {
        'BUNDLE_READY_BUT_CLIENT_LOADER_MISSING'
    } elseif ($Result.ModelRigged -and -not $Result.RigMatchesRustScientist) {
        'MODEL_RIG_MISMATCH'
    } elseif (-not $Result.ModelRigged) {
        'MODEL_RIGGING_FAILED'
    } else {
        'PREPARATION_INCOMPLETE'
    }

    if ($Result.Status -eq 'EXPERIMENTAL_BRIDGE_STAGED_FOR_PRIVATE_TEST') {
        $Result.NextAction = 'The server plugin file was updated but not reloaded. Use oxide.reload BerriesWanted in the server console. Carbon.Client is experimental and incompatible with EAC; use only a private test setup.'
    } elseif ($Result.Status -eq 'BUNDLE_READY_CLIENT_BRIDGE_UNVERIFIED') {
        $Result.NextAction = 'Review the generated bundle and staged client files. Do not join EAC-protected servers with Carbon.Client loaded.'
    } elseif ($Result.Status -eq 'BUNDLE_READY_BUT_CLIENT_LOADER_MISSING') {
        $Result.NextAction = 'The model bundle is built, but Rust cannot load it yet. The required client loader is missing; do not install the abandoned Carbon.Client source blindly.'
    } elseif ($Result.Status -eq 'MODEL_RIG_MISMATCH') {
        $Result.NextAction = 'Open BlenderModelReport.json and fix the listed missing bone names before attempting an AssetBundle build.'
    } elseif ($Result.Status -eq 'MODEL_RIGGING_FAILED') {
        $Result.NextAction = 'Automatic armature weighting did not finish for every mesh. Open BlenderModelReport.json and inspect auto_rig_errors; the source .blend remains untouched.'
    } else {
        $Result.NextAction = 'Open the log and report JSON; resolve the listed missing prerequisite without changing the live Rust installation.'
    }

    $Result.FinishedAt = (Get-Date).ToString('s')
    $Result.ReportPath = $ReportPath
    $Result.LogPath = $LogPath

    $Result | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $ReportPath -Encoding UTF8
    Write-Log "Finished with status: $($Result.Status)"
    Write-Log "Report: $ReportPath"
    Write-Log "Run folder: $RunRoot"
    Write-Log "Next action: $($Result.NextAction)"
    Write-Host ''
    Write-Host ('=== BERRIES WANTED MODEL PREP: {0} ===' -f $Result.Status) -ForegroundColor Cyan
    Write-Host "Report: $ReportPath"
    Write-Host "Output folder: $RunRoot"
    Write-Host "Next: $($Result.NextAction)"
}
catch {
    $Result.Status = 'FAILED'
    $Result.Errors += $_.Exception.Message
    $Result.FinishedAt = (Get-Date).ToString('s')
    $Result.ReportPath = $ReportPath
    $Result.LogPath = $LogPath

    try { $Result | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $ReportPath -Encoding UTF8 } catch { }
    Write-Log $_.Exception.Message 'ERROR'
    Write-Log "Report: $ReportPath"
    Write-Host '=== MODEL PREP FAILED ===' -ForegroundColor Red
    Write-Host $_.Exception.Message
    Write-Host "Report: $ReportPath"
    exit 1
}
