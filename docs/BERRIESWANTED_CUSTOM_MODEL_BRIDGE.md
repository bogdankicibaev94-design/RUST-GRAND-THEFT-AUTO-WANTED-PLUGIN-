# BerriesWanted client-side custom visual bridge

Date: 2026-12-30

## Goal

Replace only the **client-side rendering** of BerriesWanted NPCs with a locally installed Unity AssetBundle model. The real server NPC remains the authority for movement, damage, weapons, health, AI, and hitboxes.

## Implementation added in beta30

1. BerriesWanted sets networked marker/profile flags on wanted HumanNPC entities before spawn and refreshes them after registration.
2. Profile ID is encoded into BaseEntity flags Reserved14-16; Reserved13 is the presence marker.
3. A Carbon.Client runtime script listens to BaseNetworkable.ClientSpawn, checks the marker, loads the named GameObject from a local AssetBundle, and attempts to rebind its SkinnedMeshRenderer bones to the live Rust NPC rig.
4. If any prerequisite fails, it leaves the original Rust model visible.
5. A Unity Editor build script imports the prepared FBX, creates a prefab, validates its skinned renderers and builds a Windows AssetBundle.
6. A PowerShell preparation script finds Rust/Blender, extracts a Rust scientist FBX reference with Rust Asset Studio, exports the user's .blend without overwriting it, attempts automatic weighting if needed, and builds the bundle only when the exact Rust Unity Editor is installed.

## Why this is not yet a release

The upstream Carbon.Client GitHub project currently has no published Releases, and its latest commit shown by GitHub is 2023-08-11. Its README explicitly calls custom AssetBundle loading a planned feature, not an implemented one. Its installation notes also state that the client modification is not compatible with Rust anti-cheat. The prototype therefore uses Unity's AssetBundle API directly, but it still depends on the Carbon.Client dynamic script host and its hook mechanism being operational.

Facepunch announced a separate in-house engine branch in December 2026. This bridge targets the existing Unity-based Rust client only. It must not be assumed to work with the new-engine branch.

This code has **not** been compiled against the user's live Rust client/server assemblies and has **not** been tested in-game. It must be treated as an experimental branch only.

## Model preparation

The PowerShell script is `client/tools/Prepare-BerriesWantedModel.ps1`. Its working files and reports are written under `%LOCALAPPDATA%\BerriesWanted\ModelPrep\`.

It uses Rust Asset Studio v1.0.0 (SHA256 verified) to scan the local Rust bundle folder, export scientist GameObject/Animator FBX assets, and choose a reference candidate. Blender runs headlessly to export the user model into a separate FBX. If the user mesh has no armature binding or has bone names that do not match the Rust scientist skeleton, the Blender helper attempts automatic vertex weighting against the extracted Rust armature. This is best-effort and must be inspected; it cannot guarantee clean deformation for every topology.

The helper never saves over the source .blend. The output is considered ready only when every custom mesh has a valid Armature modifier and the final bone names exist in the Rust scientist reference.

## Bundle build

The script reads the exact Unity Editor version from Rust's Player.log. It builds the bundle only if that exact editor version is already installed. It does not silently substitute another Unity version.

The first profile `BW_SpecialForces` is mandatory. The other profile assets may be added later:

- BW_EnhancedPolice
- BW_Sniper
- BW_Arctic
- BW_Heavy

The resulting AssetBundle is named `BerriesWantedModels.bundle`.

## Deployment safety

The script only attempts client/server deployment if a Carbon.Client loader is already detected and the model bundle build succeeded. It backs up existing target files and rolls back a partially completed deployment. It does not install Carbon.Client, change EAC, or disable anti-cheat. Server plugin deployment is not runtime-tested; after a successful copy it still requires a manual `oxide.reload BerriesWanted` and review of the compilation log.

## Required next validation

- Confirm the current Rust Unity/client API exposes BaseNetworkable.ClientSpawn and the reserved flags used by this branch.
- Build or obtain a working Carbon.Client loader for the exact current Rust client version.
- Build a matching AssetBundle with the exact Unity editor version used by Rust.
- Verify that Blender's automatic weights produce good deformation and that all custom mesh materials/textures are present.
- Test on a disposable private server/client setup; do not modify the live server until all checks pass.
- Test spawn, movement, weapon pose, reload, death/ragdoll, despawn, plugin unload, disconnect/reconnect, and multiple clients.

## No impact when not installed

Without the Carbon.Client loader and local bundle, the flags are ignored by normal Rust clients and BerriesWanted continues to use the native Rust NPC model. The server-side gameplay logic is otherwise unchanged.
