# BerriesWanted custom NPC visuals — experimental bridge

This folder contains a proof-of-concept client visual replacement layer for BerriesWanted.

## Current status

- Server-side marker/profile flags are added to BerriesWanted 39.1.0-beta30.
- The client script loads a local Unity AssetBundle and tries to remap the custom model's skinned-mesh bones onto the native scientist rig.
- The bridge is **not compiled or runtime-tested**. It requires a working Carbon.Client loader and a valid AssetBundle made with the Rust-compatible Unity editor.
- The public Carbon.Client repository has no published releases. Its latest commit is dated 2023-08-11, and its README lists AssetBundle loading as planned rather than implemented. The client loader also states that EAC will not allow Rust to run with it loaded. Do not install it on the main server/client before a separate test.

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

## AssetBundle requirements

Create a Unity prefab for each listed asset name and build them into `BerriesWantedModels.bundle`.

Each prefab must contain one or more `SkinnedMeshRenderer` components. Every referenced bone name must match a corresponding bone in the Rust scientist skeleton. The script rebinds the mesh bones to the live NPC skeleton; it intentionally refuses to hide the original model if it cannot complete the rebind.

The source `.blend` file is not an AssetBundle. Export the model and its rig from Blender (FBX is a suitable interchange format), import it into a Unity project that matches the Unity version used by the installed Rust client, create prefabs with the exact asset names above, and build the bundle. This repository does not yet contain that bundle because the original model is on the user's PC and the target Unity editor version/rig have not been verified.

## Important limits

- Every player who should see the replacement needs the client-side loader, script, and bundle.
- A normal Oxide/Carbon server plugin cannot distribute a new Unity model to an unmodified Rust client.
- This is a private-server experiment only. Carbon.Client is an unsupported client modification and is incompatible with EAC. Keep EAC and the existing server installation unchanged until the client prototype has been independently verified.
