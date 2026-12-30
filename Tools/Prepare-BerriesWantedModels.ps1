[CmdletBinding()]
param(
    [string]$BlendPath = "",
    [string]$OutputRoot = ""
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version 2

function Say([string]$Text, [string]$Kind = "INFO") {
    $color = "White"
    if ($Kind -eq "OK") { $color = "Green" }
    if ($Kind -eq "WARN") { $color = "Yellow" }
    if ($Kind -eq "ERROR") { $color = "Red" }
    Write-Host ("[" + $Kind + "] " + $Text) -ForegroundColor $color
}

function Get-SteamLibraries {
    $roots = New-Object System.Collections.Generic.List[string]

    foreach ($key in @(
        "HKCU:\Software\Valve\Steam",
        "HKLM:\SOFTWARE\WOW6432Node\Valve\Steam",
        "HKLM:\SOFTWARE\Valve\Steam"
    )) {
        try {
            $entry = Get-ItemProperty -Path $key -ErrorAction Stop
            foreach ($name in @("SteamPath", "InstallPath")) {
                $value = [string]$entry.$name
                if ($value) {
                    $value = $value -replace '/', '\'
                    if (Test-Path -LiteralPath $value) {
                        $roots.Add((Get-Item -LiteralPath $value).FullName)
                    }
                }
            }
        } catch { }
    }

    $pf86 = [Environment]::GetFolderPath("ProgramFilesX86")
    $pf = [Environment]::GetFolderPath("ProgramFiles")
    $local = [Environment]::GetFolderPath("LocalApplicationData")
    foreach ($path in @(
        (Join-Path $pf86 "Steam"),
        (Join-Path $pf "Steam"),
        (Join-Path $local "Steam"),
        "C:\Steam",
        "D:\Steam",
        "C:\SteamLibrary",
        "D:\SteamLibrary",
        "E:\SteamLibrary"
    )) {
        if ($path -and (Test-Path -LiteralPath $path)) {
            $roots.Add((Get-Item -LiteralPath $path).FullName)
        }
    }

    $all = New-Object System.Collections.Generic.List[string]
    foreach ($root in ($roots | Select-Object -Unique)) {
        $all.Add($root)
        $vdf = Join-Path $root "steamapps\libraryfolders.vdf"
        if (Test-Path -LiteralPath $vdf) {
            $raw = Get-Content -LiteralPath $vdf -Raw

            foreach ($m in [regex]::Matches($raw, '"path"\s+"([^"]+)"')) {
                $library = $m.Groups[1].Value -replace '\\{2}', '\'
                if (Test-Path -LiteralPath $library) {
                    $all.Add((Get-Item -LiteralPath $library).FullName)
                }
            }

            # Legacy libraryfolders.vdf format: "1" "D:\\SteamLibrary"
            foreach ($line in ($raw -split '\r?\n')) {
                if ($line -match '^\s*"\d+"\s+"([^"]+)"') {
                    $library = $Matches[1] -replace '\\{2}', '\'
                    if (Test-Path -LiteralPath $library) {
                        $all.Add((Get-Item -LiteralPath $library).FullName)
                    }
                }
            }
        }
    }

    return @($all | Select-Object -Unique)
}

function Find-RustBundles {
    $installs = New-Object System.Collections.Generic.List[object]
    $steamLibraries = @(Get-SteamLibraries)

    # A running Unity client provides the most reliable path when Steam uses a custom library.
    try {
        $processes = Get-CimInstance Win32_Process -Filter "Name='RustClient.exe'" -ErrorAction Stop
        foreach ($process in $processes) {
            if ($process.ExecutablePath -and (Test-Path -LiteralPath $process.ExecutablePath)) {
                $gameRoot = Split-Path -Parent $process.ExecutablePath
                $installs.Add([pscustomobject]@{
                    Library = "(running client)"
                    Root = $gameRoot
                    Manifest = ""
                })
            }
        }
    } catch { }

    foreach ($library in $steamLibraries) {
        $manifestPath = Join-Path $library "steamapps\appmanifest_252490.acf"
        $installDir = "Rust"
        if (Test-Path -LiteralPath $manifestPath) {
            $manifestText = Get-Content -LiteralPath $manifestPath -Raw
            if ($manifestText -match '"installdir"\s+"([^"]+)"') {
                $installDir = $Matches[1]
            }
        }

        $root = Join-Path $library (Join-Path "steamapps\common" $installDir)
        if (Test-Path -LiteralPath $root) {
            $installs.Add([pscustomobject]@{
                Library = $library
                Root = $root
                Manifest = $manifestPath
            })
        }
    }

    $candidates = New-Object System.Collections.Generic.List[object]
    $seenRoots = @{}
    foreach ($install in $installs) {
        $root = [IO.Path]::GetFullPath($install.Root)
        if ($seenRoots.ContainsKey($root)) { continue }
        $seenRoots[$root] = $true

        $bundlePaths = @(
            (Join-Path $root "Bundles"),
            (Join-Path $root "RustClient_Data\StreamingAssets\Bundles"),
            (Join-Path $root "RustClient_Data\Bundles"),
            (Join-Path $root "RustDedicated_Data\StreamingAssets\Bundles")
        )

        foreach ($bundles in $bundlePaths) {
            if (Test-Path -LiteralPath $bundles) {
                $manifest = Join-Path $bundles "AssetSceneManifest.json"
                $bundleFiles = @(Get-ChildItem -LiteralPath $bundles -File -Recurse -ErrorAction SilentlyContinue)
                if ($bundleFiles.Count -gt 0) {
                    $candidates.Add([pscustomobject]@{
                        Root = $root
                        Bundles = $bundles
                        FileCount = $bundleFiles.Count
                        TotalBytes = ($bundleFiles | Measure-Object -Property Length -Sum).Sum
                        HasAssetManifest = (Test-Path -LiteralPath $manifest)
                        InstallLibrary = $install.Library
                    })
                }
            }
        }
    }

    if ($candidates.Count -eq 0) {
        $diagnostic = Join-Path $OutputRoot "Steam_Rust_Path_Diagnostic.txt"
        $lines = New-Object System.Collections.Generic.List[string]
        $lines.Add("Steam library roots discovered:")
        foreach ($library in $steamLibraries) { $lines.Add("  " + $library) }
        $lines.Add("")
        $lines.Add("Rust install roots discovered:")
        foreach ($install in $installs) {
            $lines.Add("  " + $install.Root)
            $lines.Add("    manifest: " + $install.Manifest)
            foreach ($name in @(
                "Bundles",
                "RustClient_Data\StreamingAssets\Bundles",
                "RustClient_Data\Bundles",
                "RustDedicated_Data\StreamingAssets\Bundles"
            )) {
                $probe = Join-Path $install.Root $name
                $lines.Add("    " + $probe + " -> " + (Test-Path -LiteralPath $probe))
            }
        }
        $lines.Add("")
        $lines.Add("No Unity Bundles folder found. If Steam is on another drive, make sure Steam libraryfolders.vdf is readable.")
        Set-Content -LiteralPath $diagnostic -Value $lines -Encoding UTF8
        throw "Rust install was searched, but its Unity Bundles folder was not found. Diagnostic: $diagnostic. If you selected Steam beta 'new-engine', switch back to the normal public branch for Unity asset extraction."
    }

    return ($candidates | Sort-Object TotalBytes -Descending | Select-Object -First 1)
}
function Find-Blender {
    $cmd = Get-Command blender.exe -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    $pf = [Environment]::GetFolderPath("ProgramFiles")
    foreach ($root in @((Join-Path $pf "Blender Foundation"), (Join-Path $env:LOCALAPPDATA "Programs\Blender Foundation"))) {
        if (Test-Path $root) {
            $item = Get-ChildItem -LiteralPath $root -Filter "blender.exe" -File -Recurse -ErrorAction SilentlyContinue |
                Sort-Object FullName -Descending | Select-Object -First 1
            if ($item) { return $item.FullName }
        }
    }
    return $null
}

function Get-GitBlobSha1([byte[]]$Bytes) {
    $prefix = [Text.Encoding]::ASCII.GetBytes("blob " + $Bytes.Length + [char]0)
    $payload = New-Object byte[] ($prefix.Length + $Bytes.Length)
    [Buffer]::BlockCopy($prefix, 0, $payload, 0, $prefix.Length)
    [Buffer]::BlockCopy($Bytes, 0, $payload, $prefix.Length, $Bytes.Length)
    $sha = [Security.Cryptography.SHA1]::Create()
    try { return ([BitConverter]::ToString($sha.ComputeHash($payload))).Replace("-", "").ToLowerInvariant() }
    finally { $sha.Dispose() }
}

$started = Get-Date
if ([string]::IsNullOrWhiteSpace($OutputRoot)) {
    $OutputRoot = Join-Path ([Environment]::GetFolderPath("Desktop")) ("BerriesWanted_ModelPrep_" + $started.ToString("yyyyMMdd_HHmmss"))
}
New-Item -ItemType Directory -Path $OutputRoot -Force | Out-Null

$summary = [ordered]@{
    Started = $started.ToString("s")
    OutputRoot = $OutputRoot
    RustRoot = ""
    BundlesPath = ""
    BundleFiles = 0
    ToolVersion = ""
    ExportedFbx = 0
    BlendPath = ""
    CustomFbx = ""
    CustomArmature = $false
    CustomBoneCount = 0
    BestNativeRig = ""
    BoneCoverage = 0
    ServerPluginVersion = ""
    State = "FAILED"
    Error = ""
}

try {
    Say "Finding Rust installation and the shared Unity Bundles depot"
    $rust = Find-RustBundles
    $rustRoot = $rust.Root
    $bundlesRoot = $rust.Bundles
    $summary.RustRoot = $rustRoot
    $summary.BundlesPath = $bundlesRoot
    $summary.BundleFiles = $rust.FileCount
    Say ("Rust install: " + $rustRoot) "OK"
    Say ("Unity Bundles found: " + $rust.FileCount + " files; AssetSceneManifest=" + $rust.HasAssetManifest) "OK"

    Say "Checking .NET 8"
    $dotnet = Get-Command dotnet.exe -ErrorAction SilentlyContinue
    if (-not $dotnet) { throw "dotnet.exe was not found. Rust Asset Studio requires .NET 8." }
    $runtimeList = & $dotnet.Source --list-runtimes 2>$null
    if (-not ($runtimeList -match "Microsoft\.NETCore\.App 8\.")) {
        throw ".NET 8 runtime is missing. Install .NET 8 Desktop Runtime, then rerun."
    }

    Say "Downloading and verifying Rust Asset Studio v1.0.0"
    $work = Join-Path $env:LOCALAPPDATA "BerriesWantedTools"
    $toolFolder = Join-Path $work "RustAssetStudio_1.0.0"
    $zip = Join-Path $work "RustAssetStudio.v1.0.0.net8.zip"
    New-Item -ItemType Directory -Path $work -Force | Out-Null
    $url = "https://github.com/CalvBot/Rust-Asset-Studio/releases/download/v1.0.0/RustAssetStudio.v1.0.0.net8.zip"
    $expectedHash = "49D1F96CF497C888219C2485E9674F41A230B92971FBD12EFB2D61B746B1ED9D"
    if ((Test-Path $zip) -and ((Get-FileHash $zip -Algorithm SHA256).Hash -ne $expectedHash)) {
        Remove-Item -LiteralPath $zip -Force
    }
    if (-not (Test-Path $zip)) { Invoke-WebRequest -Uri $url -OutFile $zip -UseBasicParsing }
    $actualHash = (Get-FileHash $zip -Algorithm SHA256).Hash
    if ($actualHash -ne $expectedHash) { throw "Rust Asset Studio SHA256 mismatch: $actualHash" }
    if (Test-Path $toolFolder) { Remove-Item -LiteralPath $toolFolder -Recurse -Force }
    New-Item -ItemType Directory -Path $toolFolder -Force | Out-Null
    Expand-Archive -LiteralPath $zip -DestinationPath $toolFolder -Force

    $cliExe = Get-ChildItem -LiteralPath $toolFolder -Filter "*CLI*.exe" -File -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
    $cliDll = $null
    if (-not $cliExe) { $cliDll = Get-ChildItem -LiteralPath $toolFolder -Filter "*CLI*.dll" -File -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1 }
    if (-not $cliExe -and -not $cliDll) { throw "Rust Asset Studio CLI was not found inside the verified archive." }
    $summary.ToolVersion = "1.0.0 / SHA256 verified"
    Say "Rust Asset Studio ready" "OK"

    Say "Scanning all Bundles for scientist/human GameObjects and exporting FBX"
    $exportFolder = Join-Path $OutputRoot "RustScientistCandidates"
    New-Item -ItemType Directory -Path $exportFolder -Force | Out-Null
    $log = Join-Path $OutputRoot "RustAssetStudio.log"
    $pattern = "scientist|human|hazmat|arctic|oilrig|heavy"
    $cliArgs = @("--game", "Rust", "--types", "GameObject", "--names", $pattern, $bundlesRoot, $exportFolder)

    if ($cliExe) {
        & $cliExe.FullName @cliArgs *> $log
    } else {
        & $dotnet.Source $cliDll.FullName @cliArgs *> $log
    }
    $cliExit = $LASTEXITCODE
    $fbxFiles = @(Get-ChildItem -LiteralPath $exportFolder -Filter "*.fbx" -File -Recurse -ErrorAction SilentlyContinue)

    if ($fbxFiles.Count -eq 0) {
        Say "Name search returned no FBX; trying prefab container paths" "WARN"
        $containerFolder = Join-Path $OutputRoot "RustScientistCandidates_ByContainer"
        New-Item -ItemType Directory -Path $containerFolder -Force | Out-Null
        $containerLog = Join-Path $OutputRoot "RustAssetStudio_Container.log"
        $containerArgs = @("--game", "Rust", "--types", "GameObject", "--containers", $pattern, $bundlesRoot, $containerFolder)
        if ($cliExe) { & $cliExe.FullName @containerArgs *> $containerLog }
        else { & $dotnet.Source $cliDll.FullName @containerArgs *> $containerLog }
        $fbxFiles = @(Get-ChildItem -LiteralPath $containerFolder -Filter "*.fbx" -File -Recurse -ErrorAction SilentlyContinue)
    }
    $summary.ExportedFbx = $fbxFiles.Count
    if ($fbxFiles.Count -eq 0) { throw "No scientist/human FBX candidates were exported. Review RustAssetStudio.log in the output folder." }
    Say ("Candidate FBX models exported: " + $fbxFiles.Count) "OK"

    $candidateList = Join-Path $OutputRoot "RustScientistFbxCandidates.txt"
    $fbxFiles | ForEach-Object { $_.FullName } | Set-Content -LiteralPath $candidateList -Encoding UTF8

    Say "Locating the Blue Scientist Blender project"
    if ([string]::IsNullOrWhiteSpace($BlendPath)) {
        $ruDocs = -join [char[]]@(0x0414,0x043E,0x043A,0x0443,0x043C,0x0435,0x043D,0x0442,0x044B)
        $ruName = -join [char[]]@(0x0421,0x0438,0x043D,0x0438,0x0439,0x0020,0x0443,0x0447,0x0435,0x043D,0x044B,0x0439)
        $oneDrive = if ($env:OneDrive) { $env:OneDrive } else { Join-Path $env:USERPROFILE "OneDrive" }
        $possible = @(
            (Join-Path $oneDrive (Join-Path $ruDocs ($ruName + ".blend"))),
            (Join-Path $env:USERPROFILE (Join-Path "Documents" ($ruName + ".blend")))
        )
        $BlendPath = $possible | Where-Object { Test-Path $_ } | Select-Object -First 1
    }
    if (-not $BlendPath -or -not (Test-Path $BlendPath)) {
        throw "The known Blue Scientist .blend file was not found. Pass -BlendPath to this script."
    }
    $summary.BlendPath = $BlendPath

    $blender = Find-Blender
    if (-not $blender) { throw "Blender executable was not found. Add blender.exe to PATH or install Blender in Program Files." }

    Say "Exporting the custom Blender model and comparing its armature with Rust candidates"
    $customFbx = Join-Path $OutputRoot "BW_SpecialForces_Source.fbx"
    $rigReportPath = Join-Path $OutputRoot "RigComparison.json"
    $pyPath = Join-Path $OutputRoot "PrepareBerriesWantedModel.py"
    $blenderLog = Join-Path $OutputRoot "Blender_Export.log"

    $python = @'
import bpy
import sys
import os
import json
import traceback

def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    custom_fbx, report_path, candidate_list_path = args
    meshes = [obj for obj in bpy.data.objects if obj.type == "MESH"]
    armatures = [obj for obj in bpy.data.objects if obj.type == "ARMATURE"]
    if not meshes:
        raise RuntimeError("The Blender file contains no mesh objects.")

    custom_arm = sorted(armatures, key=lambda obj: len(obj.data.bones), reverse=True)[0] if armatures else None
    custom_names = set(bone.name for bone in custom_arm.data.bones) if custom_arm else set()

    for obj in bpy.context.selected_objects:
        obj.select_set(False)
    for obj in meshes + armatures:
        obj.select_set(True)
    if custom_arm:
        bpy.context.view_layer.objects.active = custom_arm

    os.makedirs(os.path.dirname(custom_fbx), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=custom_fbx,
        use_selection=True,
        object_types={'MESH', 'ARMATURE'},
        add_leaf_bones=False,
        bake_anim=False,
        path_mode='COPY',
        embed_textures=True,
        axis_forward='-Z',
        axis_up='Y'
    )

    report = {
        "blend": bpy.data.filepath,
        "customFbx": custom_fbx,
        "hasArmature": custom_arm is not None,
        "armatureName": custom_arm.name if custom_arm else "",
        "customBoneCount": len(custom_names),
        "customBoneNames": sorted(custom_names),
        "candidateResults": [],
        "bestCandidate": None
    }

    with open(candidate_list_path, "r", encoding="utf-8-sig") as file:
        candidates = [line.strip() for line in file if line.strip()]

    if custom_arm and custom_names:
        for path in candidates[:100]:
            if not os.path.isfile(path):
                continue
            before = set(bpy.data.objects)
            try:
                bpy.ops.import_scene.fbx(filepath=path, use_anim=False)
                imported = [obj for obj in bpy.data.objects if obj not in before]
                for reference_arm in [obj for obj in imported if obj.type == "ARMATURE"]:
                    reference_names = set(bone.name for bone in reference_arm.data.bones)
                    if not reference_names:
                        continue
                    overlap = custom_names.intersection(reference_names)
                    report["candidateResults"].append({
                        "file": path,
                        "armature": reference_arm.name,
                        "referenceBoneCount": len(reference_names),
                        "matchingBoneCount": len(overlap),
                        "customCoverage": round(len(overlap) / max(1, len(custom_names)), 5),
                        "referenceCoverage": round(len(overlap) / max(1, len(reference_names)), 5),
                        "matchingBones": sorted(overlap)
                    })
                for obj in imported:
                    data = obj.data
                    kind = obj.type
                    bpy.data.objects.remove(obj, do_unlink=True)
                    if data is not None and data.users == 0:
                        if kind == "ARMATURE":
                            bpy.data.armatures.remove(data)
                        elif kind == "MESH":
                            bpy.data.meshes.remove(data)
            except Exception:
                for obj in [item for item in bpy.data.objects if item not in before]:
                    bpy.data.objects.remove(obj, do_unlink=True)

        report["candidateResults"].sort(
            key=lambda item: (item["customCoverage"], item["referenceCoverage"]),
            reverse=True
        )
        if report["candidateResults"]:
            report["bestCandidate"] = report["candidateResults"][0]

    with open(report_path, "w", encoding="utf-8") as file:
        json.dump(report, file, indent=2)

    print("BERRIES_MODEL_EXPORT_OK")
    print("CUSTOM_ARMATURE=" + str(report["hasArmature"]))
    print("CUSTOM_BONES=" + str(report["customBoneCount"]))
    if report["bestCandidate"]:
        print("BEST_RIG=" + report["bestCandidate"]["file"])
        print("CUSTOM_BONE_COVERAGE=" + str(report["bestCandidate"]["customCoverage"]))

if __name__ == "__main__":
    try:
        main()
    except Exception as exc:
        print("BERRIES_MODEL_EXPORT_FAILED: " + str(exc))
        traceback.print_exc()
        raise
'@

    Set-Content -LiteralPath $pyPath -Value $python -Encoding UTF8
    & $blender --background $BlendPath --python $pyPath -- $customFbx $rigReportPath $candidateList *> $blenderLog
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path $customFbx) -or -not (Test-Path $rigReportPath)) {
        throw "Blender export or rig comparison failed. Review Blender_Export.log."
    }

    $rig = Get-Content -LiteralPath $rigReportPath -Raw | ConvertFrom-Json
    $summary.CustomFbx = $customFbx
    $summary.CustomArmature = [bool]$rig.hasArmature
    $summary.CustomBoneCount = [int]$rig.customBoneCount
    if ($rig.bestCandidate) {
        $summary.BestNativeRig = [string]$rig.bestCandidate.file
        $summary.BoneCoverage = [double]$rig.bestCandidate.customCoverage
    }
    Say ("Custom FBX exported: " + $customFbx) "OK"
    if ($rig.bestCandidate) {
        Say ("Best native rig match: " + [math]::Round($summary.BoneCoverage * 100, 1) + "% of custom bone names") "OK"
    } else {
        Say "No native scientist skeleton could be compared with the Blender armature." "WARN"
    }

    Say "Checking server-side visual marker version"
    $serverPlugin = "C:\RustServer\oxide\plugins\BerriesWanted.cs"
    if (Test-Path $serverPlugin) {
        $serverText = Get-Content -LiteralPath $serverPlugin -Raw
        $ver = [regex]::Match($serverText, '\[Info\("BerriesWanted",\s*"[^"]+",\s*"([^"]+)"\)\]')
        if ($ver.Success) {
            $summary.ServerPluginVersion = $ver.Groups[1].Value
            if ($summary.ServerPluginVersion -eq "39.1.0-beta30") {
                Say "Server plugin has beta30 visual marker protocol." "OK"
            } else {
                Say ("Server plugin is " + $summary.ServerPluginVersion + "; it is not the beta30 marker build yet.") "WARN"
            }
        }
    }

    $summary.State = "MODELS_EXPORTED_AND_RIG_REPORT_READY"
}
catch {
    $summary.State = "FAILED"
    $summary.Error = $_.Exception.Message
    Say $_.Exception.Message "ERROR"
}
finally {
    $summary.Finished = (Get-Date).ToString("s")
    $reportPath = Join-Path $OutputRoot "BerriesWanted_AutoPrepare_Report.json"
    $summary | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $reportPath -Encoding UTF8

    Write-Host ""
    Write-Host "========== BERRIESWANTED MODEL PREP ==========" -ForegroundColor White
    Write-Host ("State: " + $summary.State)
    Write-Host ("Output: " + $OutputRoot)
    Write-Host ("Rust Bundle files: " + $summary.BundleFiles)
    Write-Host ("Exported candidate FBX: " + $summary.ExportedFbx)
    Write-Host ("Custom FBX: " + $summary.CustomFbx)
    Write-Host ("Custom armature: " + $summary.CustomArmature + " / bones: " + $summary.CustomBoneCount)
    if ($summary.BestNativeRig) {
        Write-Host ("Best rig coverage: " + [math]::Round($summary.BoneCoverage * 100, 1) + "%")
        Write-Host ("Native reference: " + $summary.BestNativeRig)
    }
    if ($summary.ServerPluginVersion) { Write-Host ("Server plugin: " + $summary.ServerPluginVersion) }
    Write-Host ("Report: " + $reportPath)
    Write-Host "===============================================" -ForegroundColor White
    Write-Host "This preparation script does not change the live server plugin, install Carbon.Client, or disable anti-cheat."
    Start-Process explorer.exe -ArgumentList $OutputRoot
}
