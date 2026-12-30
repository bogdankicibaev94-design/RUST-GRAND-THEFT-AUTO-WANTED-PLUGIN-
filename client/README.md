# BerriesWanted custom NPC visuals - experimental bridge

This folder contains a proof-of-concept client visual replacement layer for BerriesWanted.

## Current status

- Server-side marker/profile flags are added to BerriesWanted 39.1.0-beta30.
- The client script loads a local Unity AssetBundle and tries to remap the custom model's skinned-mesh bones onto the native scientist rig.
- The bridge is **not compiled or runtime-tested**. It requires a working Carbon.Client loader and a valid AssetBundle made with the Rust-compatible Unity editor.
- The public Carbon.Client repository has no published releases. Its latest commit is dated 2023-08-11, and its README lists AssetBundle loading as planned rather than implemented. The client loader also states that EAC will not allow Rust to run with it loaded.
- Carbon.Client scans only the top-level BepInEx/carbon directory for .cs files. Install the plugin as BepInEx/carbon/BerriesWantedClient.cs, not in a subfolder.
- This prototype targets the existing Unity-based Rust client, not the new in-house engine branch.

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

- Client script: BepInEx/carbon/BerriesWantedClient.cs
- AssetBundle: BepInEx/carbon/BerriesWanted/models/BerriesWantedModels.bundle
- Hook manifest: BepInEx/plugins/carbonc.json

The hook entry must be merged into the installed manifest, not used to overwrite unrelated hooks.

## Automated model preparation

Tools/Prepare-BerriesWantedModels.ps1 downloads and verifies Rust Asset Studio v1.0.0, scans Rust Bundles for scientist/human GameObjects, exports matching FBX candidates, exports the local Blender model, and compares bone names.

The current script prepares FBX and rig reports. It does not yet create a verified in-game replacement: AssetBundle building requires a matching Unity Editor installation, and Carbon.Client remains an unsupported/outdated dependency.

## Important limits

- Every player who should see the replacement needs the client-side loader, script, and bundle.
- A normal Oxide/Carbon server plugin cannot distribute a new Unity model to an unmodified Rust client.
- Carbon.Client is an unsupported client modification and is incompatible with EAC.
- A successful asset export does not prove that the client hook or rig deformation works in-game.
