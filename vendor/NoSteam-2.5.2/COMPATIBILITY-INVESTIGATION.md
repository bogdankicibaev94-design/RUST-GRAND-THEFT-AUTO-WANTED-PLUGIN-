# Compatibility investigation — 2026-12-28

## Source identity

- Upstream project: `Kaidoz/Rust-NoSteam`
- Release tag: `v2.5,2` (v2.5.2)
- Release commit: `5bb0377`
- Upstream build DLL: `Build/NoSteam.dll`, 74,240 bytes
- User's extracted DLL: `NoSteam.dll`, 74,240 bytes
- Matching file size is not a SHA-256 comparison.

## Confirmed legacy API touchpoints in v2.5.2

1. `Oxide.Ext.NoSteam/Patches/SteamPatch.cs` writes `connection.authStatus = "ok"`.
2. `Oxide.Ext.NoSteam/Loader/NoSteam.cs` writes `Server.encryption = 0` and `Server.secure = true`.
3. `Oxide.Ext.NoSteam/Patches/CommandLinePatch.cs` repeats the same server property writes.
4. `Oxide.Ext.NoSteam/Patches/EacPatch.cs` reflects private `EACServer.OnAuthenticatedLocal` and `OnAuthenticatedRemote`.
5. `Oxide.Ext.NoSteam/Patches/SteamPatch.cs` skips original `Auth_Steam.ValidateConnecting` validation, then adds a custom Steam ticket check in `SteamPlatform.BeginPlayerSession`.

## Comparison fork

`DeadFinder/Lightweight-Rust-NoSteam` uses `HarmonyLib` and sets `authStatusSteam`, `authStatusEAC`, `authStatusNexus`, and `authStatusCentralizedBans`. Its README explicitly attributes its Harmony migration to the May 2024 Rust update. Treat this as a historical migration reference, not a current-build compatibility guarantee.

## Do not install yet

No patch has been adapted to the user's exact local Rust build. The current build's method signatures, fields, Harmony version and Oxide API need to be read from local assemblies first. The original extension modifies core Steam/EAC authentication and must remain isolated until compilation and startup checks pass.
