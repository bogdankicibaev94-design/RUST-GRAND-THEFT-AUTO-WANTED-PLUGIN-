# NoSteam 2.5.2 — vendored source and adaptation workspace

This directory contains the upstream C# source for Kaidoz/Rust-NoSteam tag `v2.5,2` (release v2.5.2, published 2025-10-04).

Upstream:
- https://github.com/Kaidoz/Rust-NoSteam
- Tag: https://github.com/Kaidoz/Rust-NoSteam/releases/tag/v2.5%2C2
- Release asset: `NoSteam.rar`
- The user's extracted `NoSteam.dll` was reported as 74,240 bytes. Upstream `Build/NoSteam.dll` is also 74,240 bytes. Equal size is consistent with the same binary but is not a cryptographic identity check.

The upstream binary is NOT included here. The repository currently stores source, project metadata and analysis only. Do not install an unverified DLL from this branch.

## Important compatibility findings

The 2.5.2 source is not safe to assume compatible with a current Rust dedicated server:
- It imports the legacy `Harmony` namespace rather than the newer `HarmonyLib` namespace used by the 2024 Lightweight fork.
- It writes `Connection.authStatus = "ok"`; later Rust builds changed this into separate auth-status fields (Steam/EAC/Nexus/CentralizedBans), as documented by the fork.
- It reads/writes `ConVar.Server.secure` and `ConVar.Server.encryption`; these must be checked against the exact local server assembly before building.
- It patches `Auth_Steam.ValidateConnecting` to skip the original validation and has custom EAC authentication handling. These are high-impact authentication changes.

The public Lightweight fork is useful as a compatibility reference, but its README says its Harmony/API migration was for the May 2024 Rust update and its repository includes a bundled old game assembly. It is not proof of compatibility with the user's December 2026 server.

## Next required input

Before changing patch signatures, collect the exact API surface from the user's local `RustDedicated_Data\\Managed\\Assembly-CSharp.dll` and Harmony/Oxide assemblies. No server files should be replaced until the edited extension builds against those exact references and passes a startup test with rollback available.
