# BerriesWanted client-side custom visual bridge

Date: 2026-12-30

## Goal

Replace only the **client-side rendering** of BerriesWanted NPCs with a locally installed Unity AssetBundle model. The real server NPC remains the authority for movement, damage, weapons, health, AI, and hitboxes.

## Implementation added in beta30

1. BerriesWanted sets networked marker/profile flags on wanted HumanNPC entities before spawn and refreshes them after registration.
2. Profile ID is encoded into BaseEntity flags Reserved14-16; Reserved13 is the presence marker.
3. A Carbon.Client runtime script listens to BaseNetworkable.ClientSpawn, checks the marker, loads the named GameObject from a local AssetBundle, and attempts to rebind its SkinnedMeshRenderer bones to the live Rust NPC rig.
4. If any prerequisite fails, it leaves the original Rust model visible.

## Why this is not yet a release

The upstream Carbon.Client GitHub project currently has no published Releases, and its latest commit shown by GitHub is 2023-08-11. Its README explicitly calls custom AssetBundle loading a planned feature, not an implemented one. Its installation notes also state that the client modification is not compatible with Rust anti-cheat. The prototype therefore uses Unity's AssetBundle API directly, but it still depends on the Carbon.Client dynamic script host and its hook mechanism being operational.

This code has **not** been compiled against the user's live Rust client/server assemblies and has **not** been tested in-game. It must be treated as an experimental branch only.

## Required next validation

- Confirm the current Rust Unity/client API exposes BaseNetworkable.ClientSpawn and the reserved flags used by this branch.
- Build or obtain a working Carbon.Client loader for the exact current Rust client version.
- Build a matching AssetBundle with the exact Rust Unity editor version.
- Verify that the Blender export preserves the scientist rig's bone names and orientation.
- Test on a disposable local Rust server with EAC disabled; do not modify the live server until all checks pass.
- Test spawn, movement, weapon pose, reload, death/ragdoll, despawn, plugin unload, disconnect/reconnect, and multiple clients.

## No impact when not installed

Without the Carbon.Client loader and local bundle, the flags are ignored by normal Rust clients and BerriesWanted continues to use the native Rust NPC model. The server-side gameplay logic is otherwise unchanged.
