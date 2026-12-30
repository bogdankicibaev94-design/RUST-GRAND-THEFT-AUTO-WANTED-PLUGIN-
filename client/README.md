# BerriesWanted custom NPC visuals — experimental bridge

This folder contains a proof-of-concept client visual replacement layer for BerriesWanted.

## Current status

- Server-side marker/profile flags are added to BerriesWanted 39.1.0-beta30.
- The client script loads a local Unity AssetBundle and tries to remap the custom model's skinned-mesh bones onto the native scientist rig.
- The bridge is **not compiled or runtime-tested**. It requires a working Carbon.Client loader and a valid AssetBundle made with the Rust-compatible Unity editor.
- The public Carbon.Client repository has no published releases. Its latest commit is dated 2023-08-11, and its README lists AssetBundle loading as planned rather than implemented. The client loader also states that EAC will not allow Rust to run with it loaded. Do not install it on the main server/client before a separate test.
- Facepunch announced a separate in-house Rust engine branch in December 2026. This prototype targets the existing Unity-based Rust client only; it is not compatible with the new-engine branch. Verify the selected Rust client branch before testing.

## Automated model preparation

Run `tools/Prepare-BerriesWantedModel.ps1` from Windows PowerShell, or download it from this branch. It:

1. Finds the Rust client install and its Unity asset bundles through Steam libraries.
2. Downloads Rust Asset Studio v1.0.0 and verifies its published SHA256 before scanning scientist containers and exporting FBX reference models.
3. Finds Blender and the local `Синий ученый.blend`, then exports a separate FBX without saving over the source file.
4. Compares the model rig against the extracted Rust scientist skeleton. If the Blender model has no usable rig or its bone names differ, the helper attempts automatic weights against the extracted Rust armature. Automatic rigging is best-effort; it can fail on unsuitable geometry.
5. Reads the exact Unity Editor version from Rust's Player.log. If that exact editor version is already installed, it creates a small Unity project and builds `BerriesWantedModels.bundle`.
6. Stages the client files. It deploys to the Rust client and updates the server plugin only if a Carbon.Client loader is already detected and a valid bundle was built. Existing files are backed up and a failed deployment is rolled back.

The script does **not** install Unity, install Carbon.Client, disable EAC, or bypass anti-cheat. It will not claim the model is ready if the rig or Unity prerequisite fails. It writes a JSON report and logs to:

`%LOCALAPPDATA%\BerriesWanted\ModelPrep\<run timestamp>\`

Use `-RustPath` or `-BlendPath` only if automatic discovery does not find the correct installation or project.

## Server/client protocol

BerriesWanted writes these networked entity flags before NPC spawn and refreshes them after registration:

- Reserved13: this is a BerriesWanted custom-visual NPC.
- Reserved14-16: a 3-bit profile ID.

Profile IDs:

| ID | Asset name | Intended look |
|---:|---|---|
| 1 | BW_SpecialForces | Special Forces |
| 2 | BW_EnhancedPolice | Enhanced Police |
| 3 | BW_Sniper | Sniper |
| 4 | BW_Arctic | Arctic variant |
| 5 | BW_Heavy | Heavy unit |

The client falls back to the native Rust model when the marker is absent, the bundle is missing, an asset is missing, or bone names do not match. The bridge does not change server-side AI, hitboxes, weapons, health, or navigation.

## Client layout

The client plugin expects:

`BepInEx/carbon/BerriesWanted/BerriesWantedClient.cs`

and the AssetBundle at:

`BepInEx/carbon/BerriesWanted/models/BerriesWantedModels.bundle`

The hook manifest addition in `carbonc.json` is supplied in this folder. It must be merged into the installed Carbon.Client hook manifest rather than replacing unrelated hooks.

## Manual AssetBundle preparation

The Unity Editor builder reads FBX files from `Assets/BerriesWanted/Source`, creates prefabs under `Assets/BerriesWanted/Prefabs`, validates each included `SkinnedMeshRenderer`, then writes `Build/AssetBundles/BerriesWantedModels.bundle`.

Only `BW_SpecialForces.fbx` is required initially. These are optional until their looks are ready:

- BW_EnhancedPolice
- BW_Sniper
- BW_Arctic
- BW_Heavy

The builder does not create character geometry or textures; those must come from the Blender export.

## Important limits

- Every player who should see the replacement needs the client-side loader, script, and bundle.
- A normal Oxide/Carbon server plugin cannot distribute a new Unity model to an unmodified Rust client.
- This is a private-server experiment only. Carbon.Client is an unsupported client modification and is incompatible with EAC. Keep EAC and the existing server installation unchanged until the client prototype has been independently verified.
