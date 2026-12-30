# BerriesWanted custom NPC visuals — experimental bridge

This folder contains a proof-of-concept client visual replacement layer for BerriesWanted.

## Current status

- Server-side marker/profile flags are added to BerriesWanted 39.1.0-beta30.
- The client script loads a local Unity AssetBundle and tries to remap the custom model's skinned-mesh bones onto the native scientist rig.
- The bridge is **not compiled or runtime-tested**. It requires a working Carbon.Client loader and a valid AssetBundle made with the Rust-compatible Unity editor.
- The public Carbon.Client repository has no published releases. Its latest commit is dated 2023-08-11, and its README lists AssetBundle loading as planned rather than implemented. The client loader also states that EAC will not allow Rust to run with it loaded. Do not install it on the main server/client before a separate test.
- Facepunch announced a separate in-house Rust engine branch in December 2026. This prototype targets the existing Unity-based Rust client only; it is not compatible with the new-engine branch. Verify the selected Rust client branch before testing.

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

## AssetBundle build

1. Create a Unity project using the exact Unity editor version reported by the normal Rust client's log. Do not guess the editor version.
2. Export the Blender model with its armature to FBX. The mesh must be skinned to the Rust scientist skeleton; matching bone names alone may not be sufficient if bind poses or bone orientation differ.
3. Import the FBX and textures into the Unity project. Create five prefabs with `SkinnedMeshRenderer` components at:
   - `Assets/BerriesWanted/Prefabs/BW_SpecialForces.prefab`
   - `Assets/BerriesWanted/Prefabs/BW_EnhancedPolice.prefab`
   - `Assets/BerriesWanted/Prefabs/BW_Sniper.prefab`
   - `Assets/BerriesWanted/Prefabs/BW_Arctic.prefab`
   - `Assets/BerriesWanted/Prefabs/BW_Heavy.prefab`
4. Copy `UnityEditor/BuildBerriesWantedBundle.cs` into the Unity project's `Assets/Editor/` folder.
5. In Unity, choose `Berries Wanted → Build Windows AssetBundle`.
6. The output will be `Build/AssetBundles/BerriesWantedModels.bundle`. Copy it to the client path shown above.

The editor script requires BW_SpecialForces and checks every included prefab for a SkinnedMeshRenderer. The other four profile prefabs are optional while those looks are still being developed; missing bundle assets fall back to the native Rust model. It does not create the models or rig them automatically.

## Important limits

- Every player who should see the replacement needs the client-side loader, script, and bundle.
- A normal Oxide/Carbon server plugin cannot distribute a new Unity model to an unmodified Rust client.
- This is a private-server experiment only. Carbon.Client is an unsupported client modification and is incompatible with EAC. Keep EAC and the existing server installation unchanged until the client prototype has been independently verified.
