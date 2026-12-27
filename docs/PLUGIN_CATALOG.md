# Berries plugin catalog — initial static audit

Audit date: 2026-12-27  
Source: files on the repository `main` branch at the time of review.  
Scope: all 14 C# plugin files currently present in the repository.

> This is a source-level inventory, not a successful compile or live-server test. Rust/uMod APIs and behavior must still be validated against the server's exact build.

## Inventory

| Plugin | Version | Main purpose / observed role | Chat commands |
|---|---:|---|---|
| `BerriesAdminOP` | 27.1.0-beta4 | Admin/OP interface, actions and server controls | `/op` |
| `BerriesBotsAndLoot` | 1.0.0 | Bot/entity and loot behavior hooks | — |
| `BerriesCore` | 4.0.0 | Core player welcome/info behavior and gather-related hooks | `/info` |
| `BerriesDungeonsAndQoL` | 6.0.0 | Backpack, home points and building removal workflow | `/bp`, `/sethome`, `/home`, `/remove` |
| `BerriesKits` | 1.0.0 | Scientist outfit/kit profiles used for Wanted divisions | `/bkits` |
| `BerriesLoadouts` | 1.0.3 | Player outfit and armor preset manager | `/loadouts` |
| `BerriesPurpleAmmo` | 2.0.0 | Purple-ammo behavior and HUD updates | `/purp` |
| `BerriesRacingCars` | 3.0.0 | Racing/super-car controls and vehicle behavior | `/cam`, `/race`, `/carup`, `/carchair`, `/racecar` |
| `BerriesRoadProbe` | 1.3.0 | Road endpoint connectivity and monument diagnostics | `/roadprobe` |
| `BerriesSkills` | 6.1.0 | Independent player skill/progression system | `/st`, `/stgive` |
| `BerriesSkins` | 6.1.0 | Skin browser, search, filters, favorites and application | `/skin`, `/skins`, `/addskin` |
| `BerriesStacksX2` | 1.0.0 | Stack-size changes | — |
| `BerriesTestPlugins` | 1.3.0 | Temporary scientist suit and road-scan tests | `/btest` |
| `BerriesWanted` | 37.0.0 | Wanted-level system, squads, vehicles, road routing and UI | `/wanted`, `/nowanted`, `/togglewanted`, `/clearwanted` |

## Cross-plugin calls and relationships found

- **BerriesAdminOP → BerriesSkins:** the OP interface directly runs `oxide.load BerriesSkins` and `oxide.unload BerriesSkins`.
- **BerriesAdminOP → other command entry points:** it invokes `/skin`, `/carchair`, and `/clearwanted` through client chat commands. These correspond to the Skins, RacingCars, and Wanted workflows in this repository.
- No explicit Oxide `[PluginReference]` declarations were found in the current source set.
- **BerriesSkills is separate from BerriesSkins.** It is its own progression/skill system.

## Persistent data observed in source

These plugins read or write Oxide data files:

- **BerriesAdminOP:** an OP settings/persistent configuration data file.
- **BerriesDungeonsAndQoL:** `BerriesHomes`.
- **BerriesKits:** a kit/profile store (the exact data-file constant is defined in source).
- **BerriesLoadouts:** player loadout data and a backup file.
- **BerriesSkills:** `BerriesSkills`.
- **BerriesSkins:** `BerriesSkins_Workshop` and `BerriesSkins_Favs`.

The live contents of `oxide/data` are not part of this source inventory and should only be added as sanitized examples if they are needed. Do not commit live player data.

## Timers and performance-review candidates

These are not automatically bugs; they are places to measure if server performance becomes an issue:

- **BerriesRacingCars:** a repeating `0.05s` timer for its vehicle tick.
- **BerriesAdminOP:** a repeating `0.25s` timer for its admin/cheat tick.
- **BerriesWanted:** repeating `0.25s`, `0.75s`, and `1s` timers for vehicle, NPC and wanted processing.
- **BerriesPurpleAmmo:** a repeating `0.5s` HUD update timer.

Any optimization must preserve the plugin's current UI, commands, gameplay behavior and cleanup semantics unless the owner explicitly approves a behavior change.

## Initial repository findings

- The repository currently contains 14 `.cs` files plus `ПРОВЕРКА.txt`.
- The source files are currently stored at the repository root; no source files were moved during this audit.
- No JSON configuration files were present in the inspected repository tree at audit time.
- No duplicate chat/console command names were found by the initial attribute scan.
- No obvious literal Discord webhook, API-key, or password pattern was detected by the limited secret-pattern scan. This is not a guarantee that every file is free of secrets; review manually before adding configs.
- No source file was modified during this audit.

## Next review priorities

1. Keep the **BerriesWanted** NPC/vehicle engine as a separate focused workstream; verify native seat occupancy, driver role, NPC navigation/AI, vehicle routing and monument arrival independently.
2. Review **BerriesSkins** performance under realistic player counts while preserving its existing UI, animations, filters, favorites and skin-application flow.
3. Measure the high-frequency vehicle timers in **BerriesRacingCars** and **BerriesWanted** before attempting optimizations.
4. Verify the exact external command dependencies used by **BerriesAdminOP** on the live server.
5. Add sanitized example configs and a server/API compatibility note when the relevant files/build information are available.
