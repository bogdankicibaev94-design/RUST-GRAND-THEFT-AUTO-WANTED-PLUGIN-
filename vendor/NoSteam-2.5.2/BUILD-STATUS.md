# NoSteam local adaptation — build status

## Target environment reported by the server owner

- Rust managed assemblies: `C:\RustServer\RustDedicated_Data\Managed`
- `0Harmony.dll`: 2.3.1.1
- Harmony runtime type: `HarmonyLib.Harmony`
- `Auth_Steam.ValidateConnecting(UInt64, UInt64, AuthResponse)`
- `EACServer.OnJoinGame(Network.Connection, SystemConfig)`
- EAC callbacks: `OnAuthenticatedLocal(Network.Connection)`, `OnAuthenticatedRemote(Network.Connection)`
- `Network.Connection` exposes `authStatusSteam`, `authStatusEAC`, `authStatusNexus`, `authStatusCentralizedBans`, and `authStatusPremiumServer`
- `ConVar.Server` exposes `encryption`, `strictauth_steam`, `strictauth_eac`; it does not expose `secure`.

## Source changes in this adaptation

- Migrated Harmony imports and initialization to Harmony 2 API (`HarmonyLib` / `new Harmony(...)`).
- Updated Steam authentication writes to the current per-provider status fields. The separate premium-server status is intentionally not forced to success.
- Removed all references to the deleted `ConVar.Server.secure` member.
- Kept the EAC callback bridge and added an explicit startup failure if the reflected callbacks are missing.
- Disabled the upstream self-updater path so a local build cannot silently be replaced by the upstream binary.
- Retargeted project references to the local Rust Managed directory via `RustManagedDir`.
- Added `Build-NoSteam.ps1`, which builds against the locally installed server assemblies and does not install or overwrite any server files.

## Verification boundary

This commit contains source adaptation only. It has not yet been compiled against the owner's actual local assemblies and has not been runtime-tested. Do not place the DLL into the live extension directory until the build succeeds and the server startup is checked. The Steam validation prefix is an authentication bypass by design; keep this extension limited to the owner's private server and retain EAC for normal Steam clients.
