# Berries plugin catalog — initial static audit

Audit date: 2026-12-27  
Source: repository baseline plus the BerriesWanted candidate branch `fix/wanted-npc-navrestore-v40`; other plugin rows retain the versions from the initial main-branch audit.  
Scope: all 14 C# plugin files currently present in the repository.

> This is a source-level inventory, not a successful compile or live-server test. Rust/uMod APIs and behavior must still be validated against the server's exact build.

## Inventory

| Plugin | Version | Main purpose / observed role | Chat commands |
|---|---:|---|---|
| `BerriesAdminOP` | 27.1.0-beta4 | Admin/OP interface, actions and server controls | `/op` |
| `BerriesBotsAndLoot` | 1.0.0 | Bot/entity and loot behavior hooks | — |
| `BerriesCore` | 4.1.1 (candidate) | Accurate live server information, welcome UI, PvE protection and x3 gather hooks | `/info` |
| `BerriesDungeonsAndQoL` | 6.0.0 | Backpack, home points and building removal workflow | `/bp`, `/sethome`, `/home`, `/remove` |
| `BerriesKits` | 1.0.1 (candidate) | Owner-only scientist outfit profile editor for Wanted divisions | `/bkits` (owner only) |
| `BerriesLoadouts` | 1.0.4 (candidate) | Owner-only outfit/armor presets; chat, middle-mouse and direct console actions restricted to owner | `/loadouts` (owner only; middle-mouse owner only) |
| `BerriesPurpleAmmo` | 2.0.1 (candidate) | Owner-only purple explosive-ammo test ability and HUD | `/purp` (owner only) |
| `BerriesRacingCars` | 3.1.0 (candidate) | Racing/super-car controls; owner-only grants; car owner/owner-only vehicle modifications | `/cam`, `/race` (owner only), `/carup`, `/carchair` (car owner or server owner), `/racecar` (owner only) |
| `BerriesRoadProbe` | 1.3.1 (candidate) | Owner-only road endpoint connectivity and monument diagnostics | `/roadprobe` (owner only) |
| `BerriesSkills` | 6.1.1 (candidate) | Player skill/progression; skill-point grant restricted to server owner | `/st`, `/stgive` (owner only) |
| `BerriesSkins` | 6.1.1 (candidate) | Public skin browser/apply; shared catalogue editing restricted to owner | `/skin`, `/skins`, `/addskin` (owner only) |
| `BerriesStacksX2` | 1.0.0 | Stack-size changes | — |
| `BerriesTestPlugins` | 1.3.1 (candidate) | Owner-only temporary scientist suit and road-scan tests | `/btest` (owner only) |
| `BerriesWanted` | 39.1.0-beta9 (candidate) | Wanted system, road-only vehicle spawning, native NPC navigation recovery, idle/teleport cleanup, owner-only manual wanted and low-tier wanted-NPC corpse loot | `/wanted` (owner only), `/nowanted`, `/togglewanted`, `/clearwanted` |

## Cross-plugin calls and relationships found

- **BerriesAdminOP → BerriesSkins:** the OP interface directly runs `oxide.load BerriesSkins` and `oxide.unload BerriesSkins`.
- **BerriesAdminOP → other command entry points:** it invokes `/skin`, `/carchair`, and `/clearwanted` through client chat commands. These correspond to the Skins, RacingCars, and Wanted workflows in this repository.
- The administrative identity used by the current owner-only candidate gates is SteamID `76561199705997204` (literal constant in source).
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
- **BerriesWanted:** repeating `0.25s`, `1s`, and `2s` timers for vehicle, wanted and diagnostic processing.
- **BerriesPurpleAmmo:** a repeating `0.5s` HUD update timer.

Any optimization must preserve the plugin's current UI, commands, gameplay behavior and cleanup semantics unless the owner explicitly approves a behavior change.

## Initial repository findings

- The repository currently contains 14 `.cs` files plus `ПРОВЕРКА.txt`.
- The source files are currently stored at the repository root; no source files were moved during this audit.
- No JSON configuration files were present in the inspected repository tree at audit time.
- No duplicate chat/console command names were found by the initial attribute scan.
- No obvious literal Discord webhook, API-key, or password pattern was detected by the limited secret-pattern scan. This is not a guarantee that every file is free of secrets; review manually before adding configs.
- No source file was modified during this audit.


## Additional compatibility findings

- **Stack-size overlap:** `BerriesBotsAndLoot` changes resource stacks to at least 5,000 (or five times their current stack size) and component stacks to 100. `BerriesStacksX2` independently doubles stack sizes and restores values captured at its own initialization when unloaded. These plugins can overwrite each other's values depending on load/unload order. Before changing either plugin, decide which one owns stack-size policy and test both load orders and unload behavior.
- **`/kit` command gap:** `BerriesCore` advertises `/kit` in its welcome messages, and `BerriesAdminOP` can invoke `/kit`. The in-repository `BerriesKits` plugin registers `/bkits`, not `/kit`. Therefore `/kit` appears to be supplied by an external plugin or is a stale command reference; verify the live server's plugin list before treating it as an internal BerriesKits dependency.
- **BerriesKits linkage:** its description says it stores scientist outfit profiles for Wanted divisions, but no direct Oxide plugin reference from `BerriesWanted` to `BerriesKits` was found in the current source snapshot. Do not assume the two are automatically integrated without checking the actual equip flow.
- **BerriesBotsAndLoot behavior:** beyond loot cleanup and loot quantity changes, it initializes spawned `NPCPlayer` health to 110. This can affect NPCs spawned by other plugins, including Wanted-related NPCs, depending on their entity type and spawn lifecycle.
- **Diagnostic plugins:** `BerriesRoadProbe` uses reflection to inspect road/monument internals. `BerriesTestPlugins` is a test utility that can spawn Arctic/Naval scientist suit tests and schedules cleanup. Keep these clearly identified as diagnostic/test tools when preparing a production deployment.

## BerriesWanted 39.1.0-beta8 — road-only vehicle spawns and NPC recovery watchdog

- Every ground vehicle spawn now requires a road-graph node connected to a usable approach within 65 m of the target. A breadth-first traversal from target-side road nodes verifies reachability before selecting a sidecar, modular-car or Bradley spawn location. Sidecars and modular cars are created on a connected road node 260–420 m from the target; Bradley uses the same connected-road check at 300–450 m. There is no random-ground fallback: if the graph, target-side access or a valid connected spawn node is unavailable, the vehicle is skipped and logged rather than created off-road or on an unreachable road segment.
- Vehicle spawn candidates are kept at least 260 m from the target (Bradley: 300 m). Foot scientists now spawn at approximately 130–170 m, and Arctic reinforcements at 150–190 m, instead of the previous 250–280 m range.
- Scientist brain, navigator and RustNav agent are re-enabled after dismount. The navigator receives a one-time destination toward the wanted player, target memory is refreshed, and home/roam movement limits are raised to 500 m to reduce native AI returning to its original spawn point. No repeated forced-navigation loop was reintroduced.
- A 2-second watchdog removes a wanted scientist only when it is unmounted/unparented, has remained stationary for 35 seconds, is at least 65 m from its target, and has passed the 20-second spawn grace period. Very large single-sample position jumps (70 m or more), and suspicious jumps back to the original spawn position, are logged and culled.
- A vehicle with no measured movement for 45 seconds after its initial 20-second grace period is removed, except during the short arrival/dismount cleanup states. Existing vehicle-death recovery is used to release and restore its crew.
- Scripted vehicle cleanup is identified separately from player-caused vehicle destruction, so plugin cleanup does not create an unrelated explosion effect. The established road-following chase and return routing behavior is otherwise retained.
- **Source-level candidate only.** The branch and source have been checked on GitHub, but this revision has not been compiled against the live Rust server assemblies or tested in-game. The server compiler and live NPC/vehicle behavior must confirm it before treating beta8 as stable.

## BerriesWanted 39.1.0-beta7 — native AI and server-load correction

- Removed the repeating 0.75-second routine that re-enabled every scientist and repeatedly forced a BaseNavigator destination toward the player. After dismount, the plugin now restores the native brain/navigator and sets target memory once; native prefab AI is left to choose movement, combat and cover behavior.
- NPC position-jump and return-to-spawn diagnostics remain, but run every 2 seconds and no longer issue navigation commands.
- Reinforcement interval increased from 8 to 25 seconds. Added a 32-wanted-entity per-player ceiling while retaining the existing 200-entity server-wide ceiling; pending crew are checked before a vehicle is allowed to create its passengers.
- Chase and return-route Dijkstra searches now stop once remaining nodes cannot improve the best known route. Nearest-road-node lookup avoids unnecessary square roots.
- Return routes include a controlled final approach toward the selected monument perimeter, with slower final movement and a closer arrival threshold.
- Wanted HUD and search-zone marker refreshes are throttled rather than destroying/recreating the full UI every second.
- Returned/deliberately cleared vehicles have their fuel and engine inventories cleared before removal to reduce leftover component bags. Scripted vehicle cleanup no longer triggers the rocket explosion effect.
- Vehicle return is now conditional on the driver actually staying mounted: that car returns to the selected RT with its driver. If the driver exits, the car stays at the dismount location and is removed after an 8-second delay; if the retained driver exits or dies during return, the return is stopped and the vehicle is removed after the same delay.
- Added driver-decision, driver-loss, crew-cap and route-selection diagnostics so the next test can distinguish driver retention, capacity skips and the selected monument route.
- **Source-level candidate only.** It has not been compiled against the live Rust server build. Check the server compiler before reloading; validate NPC response, RT approach and entity counts in-game.

## BerriesWanted 39.1.0-beta6 — NPC movement, Bradley and vehicle lifecycle candidate

- Tier-2 sidecar crew now requests two occupants: driver plus sidecar passenger.
- Driver retention no longer parks the vehicle indefinitely. If the driver remains seated after passenger dismount, the vehicle takes the normal road route back to a reachable monument; the driver is natively dismounted at arrival before cleanup.
- A legacy vehicle left in the previous parked state is moved onto the return route.
- Bradley creation is isolated in a helper, selects a separate roadside spawn point, disables saving before spawn, and logs create failure, spawn exception or a networked success with entity ID and position.
- On vehicle death, crew-release recovery captures the vehicle's Rigidbody velocity, retries native dismount, then clears a remaining parent and restores NPC Rigidbody gravity/physics before reinitializing navigation.
- After dismount, native brain target memory is refreshed and BaseNavigator receives the target position. The periodic NPC update keeps the target active within 500 m and records both large position jumps and a return to the recorded spawn position.
- The NPC's native prefab AI continues to control its own behavior; this candidate does not add custom weapon or firing code.
- **Not compiled against the live server build yet.** Confirm the Oxide compiler result and inspect `[BRADLEY_*]`, `[NPC_RETURNED_TO_SPAWN]`, and `[VEHICLE_CREW_FORCE_DETACH]` logs during the next test.
- Passenger 360-degree camera rotation is not changed here. Facepunch's public "Animate Vehicle Aim 360" change describes vehicle-aim animation, not proof of a server-side override for the player's camera.

## BerriesWanted 39.1.0-beta5 — BaseVehicle.Enumerable compatibility correction

- Removed null comparisons against `BaseVehicle.Enumerable` returned by `allMountPoints`. The Rust API exposes this as an enumerable value, not a nullable reference.
- Seat enumeration now uses direct `foreach` passes for selection, counting and diagnostic output.
- This addresses the beta4 compiler error on the server. It remains a candidate until it compiles and loads on the live server.

## BerriesWanted 39.1.0-beta4 — native seat enumeration correction

- Replaced direct `mountPoints` enumeration with `allMountPoints`, which includes native seat information from attached vehicle modules and is also applicable to bikes with child seat entities.
- Driver seat is selected before passenger seats; the chase remains held until every required native seat is occupied and a mounted driver is confirmed. Modular cars additionally verify `GetDriver()`.
- Added `[SEAT_SCAN]` / `[SEAT_POINT]` diagnostics reporting the all-mount-point count and child mountable count if a layout is incomplete.
- This is a source-level correction prompted by beta3 reporting 0/4 seats and by the bike's root-vs-child mount mismatch. It has not yet been compiled or run on the live server.

## BerriesWanted 39.1.0-beta3 — deterministic crew and lifecycle candidate

- Select native modular-car seat metadata with the driver seat first, then three passenger seats; the vehicle remains stopped until the full crew and native driver readback are verified.
- Tier-6 armored-car crew now uses one consistent Heavy Scientist prefab rather than cycling Arctic, Naval and Heavy prefabs.
- Crew mounting uses the native `AttemptMount` path and aborts the vehicle if the required crew cannot be mounted; no driverless chase launch is allowed.
- Vehicle road-side spawn position is selected before entity creation, removing the post-spawn transform snap.
- On vehicle death, still-mounted crew are natively dismounted and their brain/navigation recovery is scheduled so they are not left frozen with the destroyed vehicle.
- The wanted-entity limit is now 200 total entities across the server, counting pending crew NPCs already created.
- At six stars, each reinforcement wave can add all divisions up to the current tier, rather than only adding the highest tier.
- Added NPC position-jump and post-dismount displacement diagnostics to identify remaining teleport behavior.
- **Not yet compiled or tested against the live server build.** The server must confirm the API members and the actual in-game mount results before this candidate is considered stable.

## BerriesWanted 39.0.0 — vehicle route and driver lifecycle

- Vehicle approach now uses the road graph instead of steering in a straight line toward the player. It periodically rebuilds its route as the target moves.
- If the target disconnects during approach / pre-dismount, the vehicle pauses and can resume when the target reconnects.
- Once the crew dismounts, the route to the nearest reachable roadside monument can finish without requiring the target to remain connected.
- A modular-car driver is identified through the vehicle's native driver getter. After passengers dismount, the driver has a 60% chance to leave; otherwise the driver stays mounted and the vehicle remains parked. If the driver later leaves, the return route begins.
- The road graph is retried when it was unavailable during initial startup.
- Native mount/dismount and native scientist brain/navigation are preserved. No fake parent / transform-offset seat fallback was added.
- This remains a source-level patch. It has not been compiled against the live Rust server build or tested in-game.

## Next review priorities

1. Keep the **BerriesWanted** NPC/vehicle engine as a separate focused workstream; verify native seat occupancy, driver role, NPC navigation/AI, vehicle routing and monument arrival independently.
2. Review **BerriesSkins** performance under realistic player counts while preserving its existing UI, animations, filters, favorites and skin-application flow.
3. Measure the high-frequency vehicle timers in **BerriesRacingCars** and **BerriesWanted** before attempting optimizations.
4. Verify the exact external command dependencies used by **BerriesAdminOP** on the live server.
5. Add sanitized example configs and a server/API compatibility note when the relevant files/build information are available.

## BerriesWanted 39.1.0-beta2 — NPC dismount and native seat recovery candidate

- Based on the v39 source in `fix/wanted-route-lifecycle-v38`; this candidate is isolated in `fix/wanted-npc-navrestore-v40`.
- After native dismount, the plugin now re-enables the native scientist brain and navigator, reinitializes the navigator with its existing NavMeshAgent, restores the player target memory, and logs agent state immediately and after 0.75 seconds.
- Native seating is attempted after the NPC has had a short spawn-settle delay. The plugin verifies seat occupancy, retries a failed native mount up to three times, and logs NPC ID, seat ID, occupant and result.
- If the vehicle has no native mount points, it is cleaned up rather than left behind without an active vehicle controller.
- The return-to-monument route is held until every passenger has been confirmed dismounted. Failed dismounts are retried while the vehicle remains stopped.
- The existing road graph, chase route construction, waypoint steering, and destination selection were intentionally not rewritten in this candidate.
- **Not yet compiled or runtime-tested** against the live server. Treat as a test candidate only; do not replace the live plugin until Oxide compilation and in-game validation succeed.


## Berries server hardening — owner-only candidate set

The following changes are committed on `fix/wanted-npc-navrestore-v40` as a draft candidate. They are source-level changes and have **not** been compiled against the live server assemblies or tested in-game.

- **Owner-only control identity:** sensitive actions use the server owner's SteamID constant `76561199705997204`, not merely the generic admin flag. The existing `BerriesAdminOP` panel was already restricted to that ID on every visible UI and action command.
- **Wanted manual control:** `/wanted` is restricted to the owner. Normal Wanted progression from in-game NPC kill events remains automatic; `/nowanted`, `/togglewanted` and `/clearwanted` still manage only the caller's own Wanted state.
- **Wanted NPC corpse loot:** Wanted-created NPC IDs are tracked. Their corpse loot is sanitized after population: only a small low-tier weapon list is retained (`pistol.eoka`, `pistol.revolver`, `shotgun.waterpipe`, `bow.hunting`, `crossbow`, `knife.bone`, `machete`, `salvaged.sword`), along with low-tier ammo whitelist. High-tier weapons such as AK/LR/MP5 and other unapproved weapon-category items are removed from Wanted NPC corpses. Ordinary world NPCs and ordinary loot containers are not intentionally targeted. The hook/timing must be confirmed on the live Rust build.
- **Loadout duplication surface:** `BerriesLoadouts` middle-mouse shortcut (`BUTTON.FIRE_THIRD`), `/loadouts`, UI console actions, and internal save/load methods now all require the owner's SteamID. Non-owner players cannot access outfit save/restore through those plugin entry points.
- **Shared item/catalog grants:** `/purp`, `/race`, `/stgive` and `/addskin` are owner-only. Public skin browsing/application remains available. `/carup` and `/carchair` require either server owner or the modular-car owner; `/racecar` remains server-owner-only; `/cam` remains public.
- **Scientist profile editor and diagnostics:** `/bkits`, its profile UI/capture/apply commands, `/btest` and `/roadprobe` are restricted to the owner.
- **Welcome /info:** `BerriesCore /info` is rebuilt to show live hostname, online/max player count, world size, server game/query ports, the verified public Playit connect endpoint, and the actual repository commands/features. It no longer advertises a public `/kit` command or a six-slot / 18-slot loadout/backpack feature that is not present in the source.
- **Unchanged player features:** `/st`, `/skin`, `/skins`, `/home`, `/sethome`, `/bp`, `/remove` and `/cam` remain available to regular players subject to the existing ownership behavior in the source.

### Deployment and remaining verification

- The patch changes C# source only. No live `oxide/data` files, player data, server configuration, RCON settings, or Rust user/group files are changed by these commits.
- The live Rust `users.cfg` (`ownerid` / `moderatorid`) and uMod `oxide/users.json` / `oxide/groups.json` have **not** yet been audited from the running server. These must be checked separately before considering administrative access fully verified.
- Compile all changed plugins using the exact server's `o.reload PluginName` commands and inspect the server compiler output. Runtime tests must verify: owner allowed/non-owner denied for each protected command; non-owner cannot open loadout with middle mouse or direct console; a Wanted corpse does not retain AK/LR/MP5/other unapproved weapons; normal NPC and world container loot is unchanged; `/info` reflects current settings.
- This remains a draft candidate until these checks pass.

## Session password access update — candidate

- `BerriesOwnerAuth.cs` 1.0.1: shared in-memory session authentication for the OP panel and loadout manager; first-load password is generated randomly, stored as PBKDF2 hash + salt, and printed once to the server console. Five failed attempts trigger a two-minute per-player cooldown. Sessions are cleared on disconnect and plugin unload.
- `BerriesAdminOP.cs` 27.1.1: `/op` prompts for the shared password; all OP-panel UI console endpoints require an authenticated session. The separate `CanHackCrate` owner-ID hook and unrelated chat/admin commands are intentionally unchanged.
- `BerriesLoadouts.cs` 1.0.5: `/loadouts`, middle-mouse access, save/load UI actions, and private save/load methods require the same authenticated session. The session expires when the player disconnects.
- This is a source-level candidate only. It has not been compiled or run on the user's Rust server. Load the auth plugin before the two dependent plugins and confirm the generated password in the server console before testing.

- `BerriesCore.cs` 4.1.2: `/info` and welcome text now describe password-protected OP-panel/loadout access instead of SteamID-only access.
