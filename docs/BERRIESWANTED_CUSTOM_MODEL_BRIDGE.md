# BerriesWanted client-side custom visual bridge

Date: 2026-12-30

## Goal

Replace only the client-side rendering of BerriesWanted NPCs with a locally installed Unity AssetBundle model. The real server NPC remains the authority for movement, damage, weapons, health, AI, and hitboxes.

## Implementation in beta30

1. BerriesWanted sets networked marker/profile flags on wanted HumanNPC entities before spawn and refreshes them after registration.
2. Profile ID is encoded into BaseEntity flags Reserved14-16; Reserved13 is the presence marker.
3. A Carbon.Client runtime script listens to BaseNetworkable.ClientSpawn, checks the marker, loads the named GameObject from a local AssetBundle, and attempts to rebind its SkinnedMeshRenderer bones to the live Rust NPC rig.
4. If any prerequisite fails, it leaves the original Rust model visible.
5. The replacement's own Animator components are disabled after bone rebinding so they do not compete with the original Rust NPC Animator.

## Automated model preparation

Tools/Prepare-BerriesWantedModels.ps1 downloads and verifies Rust Asset Studio v1.0.0, scans the locally installed Rust Unity Bundles for scientist/human GameObjects, exports matching FBX candidates, exports the local Blender model, and compares bone names.

The current script prepares FBX and rig-comparison reports. It does not yet create a verified in-game replacement. AssetBundle building requires a matching Unity Editor installation, and Carbon.Client remains an unsupported/outdated dependency.

## Why this is not yet a release

The upstream Carbon.Client GitHub project currently has no published Releases, and its latest commit shown by GitHub is 2023-08-11. Its README explicitly calls custom AssetBundle loading a planned feature, not an implemented one. Its installation notes also state that the client modification is not compatible with Rust anti-cheat.

Facepunch has opened a separate in-house engine branch. This bridge targets the existing Unity-based Rust client only and must not be assumed to work with the new-engine branch.

This code has not been compiled against the user's live Rust client/server assemblies and has not been tested in-game. It must be treated as an experimental branch only.

## Client file layout

- Carbon.Client scans top-level BepInEx/carbon/*.cs; install the plugin as BepInEx/carbon/BerriesWantedClient.cs.
- Bundle location: BepInEx/carbon/BerriesWanted/models/BerriesWantedModels.bundle.
- Hook manifest: BepInEx/plugins/carbonc.json.

## No impact when not installed

Without the Carbon.Client loader and local bundle, the flags are ignored by normal Rust clients and BerriesWanted continues to use the native Rust NPC model. The server-side gameplay logic is otherwise unchanged.
