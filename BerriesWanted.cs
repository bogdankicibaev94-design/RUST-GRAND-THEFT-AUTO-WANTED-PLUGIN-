using System;
using System.Collections.Generic;
using System.Reflection;
using Oxide.Game.Rust.Cui;
using UnityEngine;
namespace Oxide.Plugins
{
    [Info("BerriesWanted", "HyperX", "39.1.0-beta30")]
    public class BerriesWanted : RustPlugin
    {
        private const ulong OwnerUserId = 76561199705997204UL;
        private const string WantedUI = "Berries_Wanted_UI";
        private const int MaxWantedEntities = 200;
        private const int MaxWantedEntitiesPerPlayer = 56;
        private const float WantedWaveInterval = 25f;
        private const float NpcIdleCleanupSeconds = 35f;
        private const float NpcSpawnGraceSeconds = 20f;
        private const float NpcIdleDistanceFromTarget = 65f;
        private const float VehicleIdleCleanupSeconds = 45f;
        // Use explicit game prefabs. Do not infer NPC roles from whichever scientists happen to exist at server startup.
        private const string RoadScientistPrefab = "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_roam.prefab";
        private const string OilRigScientistPrefab = "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_oilrig.prefab";
        private const string HeavyScientistPrefab = "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_heavy.prefab";
        private const string ArcticScientistPrefab = "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_patrol_arctic.prefab";
        private string _roadSci = RoadScientistPrefab;
        private const string AttackHeliPrefab = "assets/content/vehicles/attackhelicopter/attackhelicopter.entity.prefab";
        private const string CargoHeliPrefab = "assets/content/vehicles/scrap heli carrier/scraptransporthelicopter.prefab";
        private const string RocketHvPrefab = "assets/prefabs/ammo/rocket/rocket_hv.prefab";
        private const string RocketFirePrefab = "assets/prefabs/ammo/rocket/rocket_fire.prefab";
        private string _rigSci = OilRigScientistPrefab;
        private string _heavySci = HeavyScientistPrefab;
        private class ChaseVeh { public BaseVehicle Veh; public BasePlayer Target; public List<HumanNPC> Crew = new List<HumanNPC>(); public HumanNPC Driver; public HumanNPC LastDriver; public bool DriverKilled; public bool DriverStays; public bool ChaseFinalApproach; public bool MountingComplete; public int State; public float StateTimer; public float NextChaseRouteTime; public int Tier; public Vector3 FleeDir; public List<Vector3> Route; public int RouteIndex; public string RouteDestination; public int PendingMounts; public int MountSuccesses; public int MountFailures; public int WantedCrew; public Vector3 LastPosition; public float SpawnedAt; public float LastMovementAt; public HashSet<HumanNPC> PendingDismounts = new HashSet<HumanNPC>(); }
        private class WantedCrewSeat { public BaseMountable Mount; public bool IsDriver; }
        private class WantedSniper
        {
            public HumanNPC Npc;
            public Item WeaponItem;
            public BasePlayer Target;
            public float NextShotAt;
            public string WeaponName;
        }
        private class WantedAttackHeli
        {
            public BaseEntity Entity;
            public BaseVehicle Vehicle;
            public BasePlayer Target;
            public HumanNPC Pilot;
            public HumanNPC Gunner;
            public List<HumanNPC> Crew = new List<HumanNPC>();
            public float NextRocketAt;
            public Vector3 LastTargetPosition;
            public float LastTargetSampleAt;
            public Vector3 TargetVelocity; public bool CrewVerified; public bool Crashing; public float CrashStartedAt;
        }
        private class WantedCargoHeli
        {
            public BaseEntity Controller; public ScrapTransportHelicopter Vehicle;
            public BasePlayer Target;
            public List<HumanNPC> Crew = new List<HumanNPC>();
            public List<HumanNPC> DeckCrew = new List<HumanNPC>();
            public HumanNPC Pilot;
            public HumanNPC Gunner;
            public int State;
            public float StoppedTimer;
            public float StateTimer;
            public Vector3 LastTargetPosition;
            public float LastTargetSampleAt;
            public Vector3 TargetVelocity;
            public bool CrewVerified;
            public Vector3 OilRigPosition; public bool Crashing; public float CrashStartedAt; public bool DropHoverStarted;
        }
        private class WantedParachutist
        {
            public HumanNPC Npc;
            public BasePlayer Target;
            public Item StoredSuit;
            public string StoredSuitShortName;
            public ulong StoredSuitSkin;
            public Item ParachuteItem;
            public float DeployAt;
            public bool Deployed;
        }
        private class RoadNode { public Vector3 Pos; public int Road; public List<int> Links = new List<int>(); }
        private class RouteQueue : IComparable<RouteQueue> { public int Node; public float Distance; public int Serial; public int CompareTo(RouteQueue other) { int c = Distance.CompareTo(other.Distance); return c != 0 ? c : Serial.CompareTo(other.Serial); } }
        private readonly List<RoadNode> _roadNodes = new List<RoadNode>();
        private readonly Dictionary<string, Vector3> _wantedNpcLastPositions = new Dictionary<string, Vector3>();
        private readonly Dictionary<string, Vector3> _wantedNpcSpawnPositions = new Dictionary<string, Vector3>();
        private readonly HashSet<string> _wantedNpcLeftSpawn = new HashSet<string>();
        private readonly Dictionary<string, float> _wantedNpcSpawnTimes = new Dictionary<string, float>();
        private readonly Dictionary<string, float> _wantedNpcLastMoveTimes = new Dictionary<string, float>();
        private readonly Dictionary<string, float> _wantedNpcLastWakeTimes = new Dictionary<string, float>();
        private readonly Dictionary<string, int> _wantedNpcWakeAttempts = new Dictionary<string, int>();
        private readonly Dictionary<string, float> _wantedNpcForcedTargetTimes = new Dictionary<string, float>();
        private readonly Dictionary<string, Vector3> _wantedNpcForcedTargetPositions = new Dictionary<string, Vector3>();
        private readonly HashSet<string> _scriptedVehicleCleanupIds = new HashSet<string>();
        private readonly HashSet<ulong> _wantedNpcUserIds = new HashSet<ulong>();
        private readonly HashSet<ulong> _wantedSniperUserIds = new HashSet<ulong>();
        private readonly HashSet<string> _allowedWantedLootWeapons = new HashSet<string> { "pistol.eoka", "pistol.revolver", "shotgun.waterpipe", "bow.hunting", "crossbow", "knife.bone", "machete", "salvaged.sword" };
        private readonly HashSet<string> _allowedWantedLootAmmo = new HashSet<string> { "ammo.pistol", "ammo.shotgun", "arrow.wooden" };
        private bool _roadGraphReady;
        private float _nextRoadGraphRetry;
        private class WantedState
        {
            public int Stars = 0, Kills = 0;
            public float HideTimer = 0f, NextWave = 0f, NextUiUpdate = 0f, NextZoneUpdate = 0f, NextAttackHeliSpawnAt = 0f;
            public Vector3 SearchPos;
            public ulong TargetId;
            public MapMarkerGenericRadius Zone;
            public VendingMachineMapMarker NameMarker;
            public List<BaseEntity> Squad = new List<BaseEntity>();
            public List<ChaseVeh> Cars = new List<ChaseVeh>();
            public List<WantedSniper> Snipers = new List<WantedSniper>();
            public List<WantedAttackHeli> AttackHelis = new List<WantedAttackHeli>();
            public List<WantedCargoHeli> CargoHelis = new List<WantedCargoHeli>();
            public List<WantedParachutist> Parachutists = new List<WantedParachutist>();
        }
        private Dictionary<ulong, WantedState> _st = new Dictionary<ulong, WantedState>(); private HashSet<ulong> _disabled = new HashSet<ulong>();
        private WantedState GetSt(ulong id) { if (!_st.ContainsKey(id)) _st[id] = new WantedState(); return _st[id]; }
        private int GetTotalWantedEntityCount()
        {
            int total = 0;
            foreach (var state in _st.Values)
            {
                state.Squad.RemoveAll(x => x == null || x.IsDestroyed);
                total += state.Squad.Count;
                if (total >= MaxWantedEntities) return total;
            }
            return total;
        }
        private void OnServerInitialized()
        {
            Puts($"[BerriesWanted v39] Дорога: {_roadSci} | Нефтянка: {_rigSci} | Тяжёлые: {_heavySci}");
            timer.Every(1f, () => TickWanted());
            timer.Every(0.25f, () => DriveCars());
            timer.Every(2f, () => TrackWantedNpcPositions());
            timer.Every(0.25f, () => RefreshWantedNpcTargets());
            timer.Every(0.5f, () => TickWantedSnipers());
            timer.Every(0.25f, () => TickWantedAircraft());
            timer.Every(0.1f, () => TickWantedParachutists());
            timer.Once(3f, () => BuildRoadGraph());
        }
        private void DestroyWantedUI(BasePlayer p)
        {
            if (p == null) return;
            CuiHelper.DestroyUi(p, WantedUI + ".Status");
            CuiHelper.DestroyUi(p, WantedUI);
        }
        private void Unload() { foreach (var p in BasePlayer.activePlayerList) DestroyWantedUI(p); foreach (var kv in _st) ClearAll(kv.Value); _wantedNpcUserIds.Clear(); _wantedSniperUserIds.Clear(); }
        private void AbandonWantedVehicle(WantedState state, ChaseVeh cv, string reason)
        {
            if (cv == null || cv.Veh == null || cv.Veh.IsDestroyed) return;
            BaseVehicle vehicle = cv.Veh;
            BasePlayer target = cv.Target;
            Rigidbody body = vehicle.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.velocity = new Vector3(0f, body.velocity.y, 0f);
                body.angularVelocity = Vector3.zero;
            }

            if (state != null)
            {
                state.Squad.Remove(vehicle);
                if (cv.LastDriver != null) state.Squad.Remove(cv.LastDriver);
            }

            foreach (HumanNPC bot in cv.Crew.ToArray())
            {
                if (bot == null || bot.IsDestroyed || bot.IsDead()) continue;
                BaseMountable mount = bot.GetMounted();
                if (mount != null) mount.DismountPlayer(bot);
                cv.PendingDismounts.Add(bot);
                timer.Once(0.15f, () => CompleteCrewDismount(cv, bot, target, 0));
            }

            cv.Crew.Clear();
            cv.Route = null;
            cv.RouteIndex = 0;
            cv.Target = null;
            cv.Driver = null;
            cv.DriverStays = false;
            cv.State = 8;
            Puts($"[BerriesWanted v39.1][VEHICLE_ABANDONED] reason={reason}; tier={cv.Tier}; id={(vehicle.net == null ? "?" : vehicle.net.ID.ToString())}; vehicle remains in the world and will decay naturally.");
        }

        private void KillWantedVehicle(BaseVehicle vehicle)
        {
            if (vehicle == null || vehicle.IsDestroyed) return;
            if (vehicle.net != null) _scriptedVehicleCleanupIds.Add(vehicle.net.ID.ToString());
            ClearWantedVehicleContents(vehicle);
            vehicle.Kill();
        }
        private void ClearWantedVehicleContents(BaseVehicle vehicle)
        {
            if (vehicle == null || vehicle.IsDestroyed) return;
            var fuelSystem = vehicle.GetFuelSystem() as EntityFuelSystem;
            var fuelContainer = fuelSystem == null ? null : fuelSystem.GetFuelContainer();
            if (fuelContainer != null && fuelContainer.inventory != null) fuelContainer.inventory.Clear();
            var car = vehicle as ModularCar;
            if (car != null)
            {
                var engine = car.GetComponentInChildren<VehicleModuleEngine>();
                var storage = engine == null ? null : engine.GetContainer();
                if (storage != null && storage.inventory != null) storage.inventory.Clear();
            }
        }
        private void ClearAll(WantedState s)
        {
            foreach (var sniper in s.Snipers)
            {
                if (sniper != null && sniper.Npc != null && sniper.Npc.userID != 0UL)
                {
                    _wantedSniperUserIds.Remove(sniper.Npc.userID);
                    _wantedNpcUserIds.Remove(sniper.Npc.userID);
                }
            }
            // Aircraft are managed response units and are removed with the wanted state.
            foreach (WantedAttackHeli air in s.AttackHelis.ToArray())
            {
                if (air == null) continue;
                foreach (HumanNPC bot in air.Crew.ToArray())
                {
                    if (bot != null && !bot.IsDestroyed) bot.Kill();
                    if (bot != null) s.Squad.Remove(bot);
                }
                if (air.Entity != null && !air.Entity.IsDestroyed)
                {
                    s.Squad.Remove(air.Entity);
                    air.Entity.Kill();
                }
            }
            foreach (WantedCargoHeli air in s.CargoHelis.ToArray())
            {
                if (air == null) continue;
                foreach (HumanNPC bot in air.Crew.ToArray())
                {
                    if (bot != null && !bot.IsDestroyed) bot.Kill();
                    if (bot != null) s.Squad.Remove(bot);
                }
                if (air.Controller != null && !air.Controller.IsDestroyed)
                {
                    s.Squad.Remove(air.Controller);
                    air.Controller.Kill();
                }
            }
            foreach (var e in s.Squad.ToArray())
            {
                if (e == null || e.IsDestroyed) continue;
                var vehicle = e as BaseVehicle;
                string prefabName = (e.ShortPrefabName ?? string.Empty).ToLowerInvariant();
                bool wantedAircraft = prefabName.Contains("attackhelicopter") || prefabName.Contains("ch47") || prefabName.Contains("scraptransporthelicopter");
                if (vehicle != null && !wantedAircraft)
                {
                    // Wanted cars are world vehicles, not temporary NPC entities.
                    // Clearing wanted must not erase them or their contents.
                    Puts($"[BerriesWanted v39.1][VEHICLE_PRESERVED] id={(vehicle.net == null ? "?" : vehicle.net.ID.ToString())}; left in world for natural decay.");
                    continue;
                }
                e.Kill();
            }
            s.Squad.Clear();
            s.Cars.Clear();
            s.Snipers.Clear();
            s.AttackHelis.Clear();
            s.CargoHelis.Clear();
            s.Parachutists.Clear();
            if (s.Zone != null && !s.Zone.IsDestroyed) s.Zone.Kill();
            if (s.NameMarker != null && !s.NameMarker.IsDestroyed) s.NameMarker.Kill();
        }
        [ChatCommand("wanted")]
        private void CmdW(BasePlayer p, string c, string[] a)
        {
            if (p == null) return;
            if (p.userID != OwnerUserId)
            {
                SendReply(p, "<color=#FF2A42>[Berries Wanted]</color> Ручное управление розыском доступно только владельцу сервера. Ваш розыск по игровым событиям работает автоматически.");
                return;
            }
            int lvl = (a.Length > 0 && int.TryParse(a[0], out int v)) ? Mathf.Clamp(v, 1, 6) : 1;
            SetStars(p, lvl, "УРОВЕНЬ ТРЕВОГИ GTA");
        }
        [ChatCommand("nowanted")]
        private void CmdNoW(BasePlayer p, string c, string[] a)
        {
            if (p == null) return;
            if (_disabled.Contains(p.userID)) { _disabled.Remove(p.userID); SendReply(p, "<color=#FF2A42>[Berries Wanted]</color> Система розыска <b>ВКЛЮЧЕНА</b> для вас!"); }
            else { _disabled.Add(p.userID); var s = GetSt(p.userID); s.Stars = 0; s.Kills = 0; s.HideTimer = 0f; ClearAll(s); DestroyWantedUI(p); SendReply(p, "<color=#FF2A42>[Berries Wanted]</color> Система розыска <b>ОТКЛЮЧЕНА</b> для вас! (Включить: /nowanted)"); }
        }
        [ChatCommand("togglewanted")] private void CmdTogW(BasePlayer p, string c, string[] a) => CmdNoW(p, c, a);
        [ChatCommand("clearwanted")] private void CmdCW(BasePlayer p, string c, string[] a) { if (p == null) return; var s = GetSt(p.userID); s.Stars = 0; s.Kills = 0; s.HideTimer = 0f; ClearAll(s); DestroyWantedUI(p); SendReply(p, "<color=#FF2A42>[Berries Wanted]</color> Розыск снят!"); }
        private void DrawStars(BasePlayer p, int stars, string status, float hidePct)
        {
            if (p == null || !p.IsConnected) return;
            DestroyWantedUI(p);
            if (stars == 0) return;

            string txt = $"РОЗЫСК  {stars}/6  ";
            for (int i = 1; i <= 6; i++)
                txt += i <= stars ? "★ " : "☆ ";

            var ui = new CuiElementContainer();
            // Compact wanted level directly above the hotbar, centered.
            ui.Add(new CuiPanel
            {
                Image = { Color = "0.035 0.04 0.055 0.88" },
                RectTransform = { AnchorMin = "0.385 0.115", AnchorMax = "0.615 0.158" }
            }, "Overlay", WantedUI);
            ui.Add(new CuiLabel
            {
                Text = { Text = txt, FontSize = 14, Align = TextAnchor.MiddleCenter, Color = "1 0.82 0.25 1" },
                RectTransform = { AnchorMin = "0.02 0.05", AnchorMax = "0.98 0.95" }
            }, WantedUI);

            // Separate live wanted-status tile near the vanilla survival HUD.
            ui.Add(new CuiPanel
            {
                Image = { Color = "0.035 0.04 0.055 0.88" },
                RectTransform = { AnchorMin = "0.17 0.018", AnchorMax = "0.365 0.082" }
            }, "Overlay", WantedUI + ".Status");
            ui.Add(new CuiPanel
            {
                Image = { Color = "0.85 0.12 0.18 1" },
                RectTransform = { AnchorMin = "0 0", AnchorMax = "0.025 1" }
            }, WantedUI + ".Status");
            ui.Add(new CuiLabel
            {
                Text = { Text = "!  ПОГОНЯ ЗА " + p.displayName.ToUpperInvariant(), FontSize = 10, Align = TextAnchor.MiddleLeft, Color = "1 0.35 0.38 1" },
                RectTransform = { AnchorMin = "0.06 0.53", AnchorMax = "0.98 0.98" }
            }, WantedUI + ".Status");
            ui.Add(new CuiLabel
            {
                Text = { Text = status, FontSize = 9, Align = TextAnchor.MiddleLeft, Color = "0.94 0.94 0.96 1" },
                RectTransform = { AnchorMin = "0.06 0.05", AnchorMax = "0.98 0.56" }
            }, WantedUI + ".Status");
            if (hidePct > 0.01f)
                ui.Add(new CuiPanel
                {
                    Image = { Color = "0.18 0.78 0.35 1" },
                    RectTransform = { AnchorMin = "0 0", AnchorMax = $"{Mathf.Clamp01(hidePct)} 0.07" }
                }, WantedUI);
            CuiHelper.AddUi(p, ui);
        }
        private Vector3 GetGroundPos(Vector3 pos)
        {
            RaycastHit hit;
            if (Physics.Raycast(pos + Vector3.up * 15f, Vector3.down, out hit, 35f, LayerMask.GetMask("Terrain", "World", "Construction"))) return hit.point;
            pos.y = TerrainMeta.HeightMap.GetHeight(pos);
            return pos;
        }
        private void DriveCars()
        {
            foreach (var kv in _st)
            {
                for (int cIdx = kv.Value.Cars.Count - 1; cIdx >= 0; cIdx--)
                {
                    var cv = kv.Value.Cars[cIdx];
                    if (cv.Veh == null || cv.Veh.IsDestroyed) { kv.Value.Cars.RemoveAt(cIdx); continue; }

                    if (cv.DriverKilled || (cv.LastDriver != null && !cv.LastDriver.IsDestroyed && cv.LastDriver.IsDead()))
                    {
                        AbandonWantedVehicle(kv.Value, cv, "DRIVER_KILLED");
                        kv.Value.Cars.RemoveAt(cIdx);
                        continue;
                    }

                    float vehicleNow = Time.realtimeSinceStartup;
                    Vector3 vehiclePosition = cv.Veh.transform.position;
                    if (cv.SpawnedAt <= 0f)
                    {
                        cv.SpawnedAt = vehicleNow;
                        cv.LastMovementAt = vehicleNow;
                        cv.LastPosition = vehiclePosition;
                    }
                    if (GetHorizontalDistance(cv.LastPosition, vehiclePosition) >= 2.5f)
                    {
                        cv.LastPosition = vehiclePosition;
                        cv.LastMovementAt = vehicleNow;
                    }
                    if (cv.State != 1 && cv.State != 5 && vehicleNow - cv.SpawnedAt >= 20f && vehicleNow - cv.LastMovementAt >= VehicleIdleCleanupSeconds)
                    {
                        Puts($"[BerriesWanted v39.1][VEHICLE_IDLE_ABANDON] tier={cv.Tier} id={(cv.Veh.net == null ? "?" : cv.Veh.net.ID.ToString())} state={cv.State} idle={vehicleNow - cv.LastMovementAt:0.0}s pos={vehiclePosition}; car is preserved for natural decay.");
                        AbandonWantedVehicle(kv.Value, cv, "IDLE_TIMEOUT");
                        kv.Value.Cars.RemoveAt(cIdx);
                        continue;
                    }

                    var rb = cv.Veh.GetComponent<Rigidbody>();
                    bool needsLiveTarget = cv.State == 0 || cv.State == 1 || cv.State == 2;
                    if (needsLiveTarget && (cv.Target == null || !cv.Target.IsConnected))
                    {
                        if (rb != null) rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
                        cv.State = 7;
                        cv.Route = null;
                        cv.RouteIndex = 0;
                        cv.ChaseFinalApproach = false;
                        continue;
                    }

                    if (cv.State == 0)
                    {
                        // Hold the vehicle until every required native seat is filled and the real driver is verified.
                        if (!cv.MountingComplete)
                        {
                            if (rb != null) rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
                            continue;
                        }
                        // Every vehicle must have its intended native driver mounted before scripted movement starts.
                        if (!HasVerifiedVehicleDriver(cv))
                        {
                            if (rb != null) rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
                            continue;
                        }
                        if (!_roadGraphReady && Time.realtimeSinceStartup >= _nextRoadGraphRetry)
                        {
                            _nextRoadGraphRetry = Time.realtimeSinceStartup + 15f;
                            BuildRoadGraph();
                        }
                        if (!_roadGraphReady)
                        {
                            if (rb != null) rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
                            continue;
                        }

                        (cv.Veh as ModularCar)?.engineController?.FinishStartingEngine();
                        float targetDistance = GetHorizontalDistance(cv.Veh.transform.position, cv.Target.transform.position);
                        if (targetDistance <= 18f)
                        {
                            cv.State = 1;
                            cv.StateTimer = 3f;
                            cv.Route = null;
                            cv.ChaseFinalApproach = false;
                            if (rb != null) rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
                            continue;
                        }

                        if (cv.ChaseFinalApproach)
                        {
                            if (targetDistance > 65f)
                            {
                                cv.ChaseFinalApproach = false;
                                cv.Route = null;
                                cv.NextChaseRouteTime = 0f;
                            }
                            else
                            {
                                Vector3 finalDir = cv.Target.transform.position - cv.Veh.transform.position;
                                finalDir.y = 0f;
                                if (finalDir.sqrMagnitude > 0.1f && rb != null)
                                {
                                    finalDir.Normalize();
                                    Quaternion finalRotation = Quaternion.LookRotation(finalDir);
                                    rb.MoveRotation(Quaternion.Slerp(rb.rotation, finalRotation, 0.08f));
                                    rb.velocity = new Vector3(finalDir.x * 7f, rb.velocity.y, finalDir.z * 7f);
                                }
                                continue;
                            }
                        }

                        if (cv.Route == null || Time.realtimeSinceStartup >= cv.NextChaseRouteTime)
                        {
                            cv.NextChaseRouteTime = Time.realtimeSinceStartup + 6f;
                            if (!TryBuildChaseRoute(cv))
                            {
                                cv.Route = null;
                                if (rb != null) rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
                                continue;
                            }
                        }
                        if (cv.Route == null || cv.Route.Count == 0) continue;

                        while (cv.RouteIndex < cv.Route.Count - 1 &&
                               GetHorizontalDistance(cv.Veh.transform.position, cv.Route[cv.RouteIndex]) < 8f)
                            cv.RouteIndex++;

                        Vector3 waypoint = cv.Route[Mathf.Clamp(cv.RouteIndex, 0, cv.Route.Count - 1)];
                        Vector3 dir = waypoint - cv.Veh.transform.position;
                        dir.y = 0f;
                        float distance = dir.magnitude;

                        if (cv.RouteIndex >= cv.Route.Count - 1 && distance < 10f)
                        {
                            float remainingToTarget = GetHorizontalDistance(cv.Veh.transform.position, cv.Target.transform.position);
                            cv.Route = null;
                            if (remainingToTarget <= 65f)
                            {
                                cv.ChaseFinalApproach = true;
                                cv.NextChaseRouteTime = Time.realtimeSinceStartup;
                            }
                            else
                            {
                                cv.ChaseFinalApproach = false;
                                cv.NextChaseRouteTime = Time.realtimeSinceStartup + 3f;
                            }
                            if (rb != null) rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
                            continue;
                        }
                        if (distance > 0.1f && rb != null)
                        {
                            dir /= distance;
                            Quaternion desiredRotation = Quaternion.LookRotation(dir);
                            rb.MoveRotation(Quaternion.Slerp(rb.rotation, desiredRotation, 0.10f));
                            float speed = cv.Tier == 2 ? 10f : 12f;
                            rb.velocity = new Vector3(dir.x * speed, rb.velocity.y, dir.z * speed);
                        }
                    }
                    else if (cv.State == 1)
                    {
                        if (rb != null) rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
                        cv.StateTimer -= 0.25f;
                        if (cv.StateTimer > 0f) continue;

                        var modularCar = cv.Veh as ModularCar;
                        if (modularCar != null)
                        {
                            var actualDriver = modularCar.GetDriver() as HumanNPC;
                            if (actualDriver != null)
                {
                    cv.Driver = actualDriver;
                    cv.LastDriver = actualDriver;
                }
                        }

                        // 60% of arrivals leave with the verified driver still behind the wheel and return to the nearest RT.
                        bool driverStays = HasVerifiedVehicleDriver(cv) && UnityEngine.Random.Range(0f, 1f) < 0.60f;
                        cv.DriverStays = driverStays;
                        Puts($"[BerriesWanted v39.1][DRIVER_DECISION] stays={driverStays} mounted={(cv.Driver != null && cv.Driver.GetMounted() != null)} id={(cv.Driver == null || cv.Driver.net == null ? "none" : cv.Driver.net.ID.ToString())}");

                        for (int i = 0; i < cv.Crew.Count; i++)
                        {
                            var bot = cv.Crew[i];
                            if (bot == null || bot.IsDestroyed) continue;
                            if (driverStays && bot == cv.Driver) continue;

                            var currentMount = bot.GetMounted();
                            if (currentMount != null) currentMount.DismountPlayer(bot);
                            // Let the native mount release finish before rebuilding the scientist navigator.
                            cv.PendingDismounts.Add(bot);
                            timer.Once(0.15f, () => CompleteCrewDismount(cv, bot, cv.Target, 0));
                        }

                        cv.Crew.Clear();
                        cv.Route = null;
                        cv.RouteIndex = 0;
                        cv.StateTimer = 0f;
                        if (driverStays)
                        {
                            cv.State = 4;
                            cv.StateTimer = 0.5f;
                            Puts("[BerriesWanted v39.1][DRIVER_REMAINS] Водитель остаётся в кабине; машина с водителем отправляется к ближайшему РТ.");
                        }
                        else
                        {
                            cv.Driver = null;
                            cv.DriverStays = false;
                            cv.State = 5;
                            cv.StateTimer = 8f;
                            Puts("[BerriesWanted v39.1][DRIVER_LEFT] Водитель высадился; машина остаётся на месте и удалится после задержки.");
                        }
                    }
                    else if (cv.State == 2)
                    {
                        if (!HasVerifiedVehicleDriver(cv))
                        {
                            if (rb != null) rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
                            cv.Route = null;
                            cv.State = 5;
                            cv.StateTimer = 8f;
                            continue;
                        }
                        (cv.Veh as ModularCar)?.engineController?.FinishStartingEngine();
                        if (cv.Target != null && Vector3.Distance(cv.Veh.transform.position, cv.Target.transform.position) > 150f)
                        {
                            KillWantedVehicle(cv.Veh);
                            kv.Value.Cars.RemoveAt(cIdx);
                            continue;
                        }
                        if (cv.FleeDir.sqrMagnitude > 0.001f)
                        {
                            Quaternion desiredRotation = Quaternion.LookRotation(cv.FleeDir);
                            if (rb != null) rb.MoveRotation(Quaternion.Slerp(rb.rotation, desiredRotation, 0.12f));
                            if (rb != null) rb.velocity = new Vector3(cv.FleeDir.x * 16f, rb.velocity.y, cv.FleeDir.z * 16f);
                        }
                    }
                    else if (cv.State == 4)
                    {
                        if (!HasVerifiedVehicleDriver(cv))
                        {
                            var lostDriver = cv.Driver;
                            cv.Driver = null;
                            cv.DriverStays = false;
                            cv.Route = null;
                            cv.RouteIndex = 0;
                            cv.State = 5;
                            cv.StateTimer = 8f;
                            if (rb != null) rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
                            if (lostDriver != null && !lostDriver.IsDestroyed && !lostDriver.IsDead())
                            {
                                cv.PendingDismounts.Add(lostDriver);
                                timer.Once(0.15f, () => CompleteCrewDismount(cv, lostDriver, cv.Target, 0));
                            }
                            Puts("[BerriesWanted v39.1][DRIVER_LEFT_DURING_RETURN] Возврат остановлен: водитель покинул кабину или погиб.");
                            continue;
                        }
                        if (cv.PendingDismounts.Count > 0)
                        {
                            if (rb != null) rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
                            continue;
                        }
                        if (cv.Route == null)
                        {
                            if (!_roadGraphReady && Time.realtimeSinceStartup >= _nextRoadGraphRetry)
                            {
                                _nextRoadGraphRetry = Time.realtimeSinceStartup + 15f;
                                BuildRoadGraph();
                            }
                            if (cv.StateTimer > 0f) { cv.StateTimer -= 0.25f; continue; }
                            if (!TryBuildVehicleRoute(cv))
                            {
                                cv.StateTimer = 5f;
                                Puts("[BerriesWanted v39] Маршрут до РТ пока не найден; машина остаётся на месте и повторит поиск.");
                                continue;
                            }
                            Puts($"[BerriesWanted v39.1][RT_ROUTE_READY] точек={cv.Route.Count} -> {cv.RouteDestination}.");
                        }

                        (cv.Veh as ModularCar)?.engineController?.FinishStartingEngine();
                        while (cv.RouteIndex < cv.Route.Count - 1 &&
                               GetHorizontalDistance(cv.Veh.transform.position, cv.Route[cv.RouteIndex]) < 5f)
                            cv.RouteIndex++;

                        Vector3 waypoint = cv.Route[Mathf.Clamp(cv.RouteIndex, 0, cv.Route.Count - 1)];
                        Vector3 dir = waypoint - cv.Veh.transform.position;
                        dir.y = 0f;
                        float distance = dir.magnitude;
                        if (cv.RouteIndex >= cv.Route.Count - 1 && distance < 6f)
                        {
                            cv.State = 5;
                            cv.StateTimer = 8f;
                            if (rb != null) rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
                            Puts($"[BerriesWanted v39] Машина прибыла к дорожной точке рядом с {cv.RouteDestination}; парковка.");
                            continue;
                        }
                        if (distance > 0.1f && rb != null)
                        {
                            dir /= distance;
                            Quaternion desiredRotation = Quaternion.LookRotation(dir);
                            rb.MoveRotation(Quaternion.Slerp(rb.rotation, desiredRotation, 0.055f));
                            float speed = cv.RouteIndex >= cv.Route.Count - 1 ? 6.5f : (distance < 18f ? 7.5f : 10.5f);
                            rb.velocity = new Vector3(dir.x * speed, rb.velocity.y, dir.z * speed);
                        }
                    }
                    else if (cv.State == 5)
                    {
                        if (rb != null) rb.velocity = Vector3.Lerp(rb.velocity, new Vector3(0f, rb.velocity.y, 0f), 0.35f);
                        cv.StateTimer -= 0.25f;
                        if (cv.StateTimer <= 0f)
                        {
                            if (cv.Driver != null && !cv.Driver.IsDestroyed && !cv.Driver.IsDead() && cv.Driver.GetMounted() != null)
                            {
                                var exitingDriver = cv.Driver;
                                var driverMount = exitingDriver.GetMounted();
                                cv.Driver = null;
                                cv.PendingDismounts.Add(exitingDriver);
                                if (driverMount != null && !driverMount.IsDestroyed) driverMount.DismountPlayer(exitingDriver);
                                timer.Once(0.15f, () => CompleteCrewDismount(cv, exitingDriver, cv.Target, 0));
                                cv.StateTimer = 1f;
                                Puts("[BerriesWanted v39.1][DRIVER_DISEMBARK_AT_RT] Водитель высаживается перед удалением машины.");
                                continue;
                            }
                            if (cv.PendingDismounts.Count > 0)
                            {
                                cv.StateTimer = 0.5f;
                                continue;
                            }
                            KillWantedVehicle(cv.Veh);
                            kv.Value.Cars.RemoveAt(cIdx);
                        }
                    }
                    else if (cv.State == 6)
                    {
                        // Backward-compatible recovery for any vehicle already in the old parked state.
                        cv.State = 4;
                        cv.Route = null;
                        cv.RouteIndex = 0;
                        cv.StateTimer = 0f;
                        Puts("[BerriesWanted v39.1][LEGACY_PARK_RECOVERY] Машина продолжает маршрут к РТ.");
                    }
                    else if (cv.State == 7)
                    {
                        if (rb != null) rb.velocity = Vector3.Lerp(rb.velocity, new Vector3(0f, rb.velocity.y, 0f), 0.35f);
                        if (cv.Target != null && cv.Target.IsConnected)
                        {
                            cv.State = 0;
                            cv.Route = null;
                            cv.RouteIndex = 0;
                            cv.NextChaseRouteTime = 0f;
                        }
                    }
                }
            }
        }

        private long RoadCellKey(int x, int z) { return ((long)x << 32) ^ (uint)z; }
        private void AddRoadLink(int a, int b)
        {
            if (a == b) return;
            if (!_roadNodes[a].Links.Contains(b)) _roadNodes[a].Links.Add(b);
            if (!_roadNodes[b].Links.Contains(a)) _roadNodes[b].Links.Add(a);
        }
        private void BuildRoadGraph()
        {
            _roadNodes.Clear();
            _roadGraphReady = false;
            try
            {
                if (TerrainMeta.Path == null || TerrainMeta.Path.Roads == null) { PrintWarning("[BerriesWanted v39] TerrainMeta.Path/Roads ещё не готовы."); return; }
                int roadId = 0;
                foreach (var road in TerrainMeta.Path.Roads)
                {
                    var spline = road == null ? null : road.Path;
                    if (spline == null || spline.Points == null || spline.Points.Length < 2) { roadId++; continue; }
                    Vector3[] points = spline.Points;
                    int min = Mathf.Clamp(spline.MinIndex, 0, points.Length - 1);
                    int max = Mathf.Clamp(spline.MaxIndex, min, points.Length - 1);
                    int first = _roadNodes.Count;
                    for (int i = min; i <= max; i++)
                    {
                        if (i > min && Vector3.Distance(points[i], points[i - 1]) < 0.5f) continue;
                        _roadNodes.Add(new RoadNode { Pos = points[i], Road = roadId });
                    }
                    int count = _roadNodes.Count - first;
                    for (int i = 0; i < count - 1; i++) AddRoadLink(first + i, first + i + 1);
                    if (spline.Circular && count > 2) AddRoadLink(first, first + count - 1);
                    roadId++;
                }

                const float cellSize = 20f;
                var cells = new Dictionary<long, List<int>>();
                for (int i = 0; i < _roadNodes.Count; i++)
                {
                    int cx = Mathf.FloorToInt(_roadNodes[i].Pos.x / cellSize);
                    int cz = Mathf.FloorToInt(_roadNodes[i].Pos.z / cellSize);
                    long key = RoadCellKey(cx, cz);
                    if (!cells.ContainsKey(key)) cells[key] = new List<int>();
                    cells[key].Add(i);
                }
                const float joinDistance = 8f;
                float joinSqr = joinDistance * joinDistance;
                for (int i = 0; i < _roadNodes.Count; i++)
                {
                    Vector3 p = _roadNodes[i].Pos;
                    int cx = Mathf.FloorToInt(p.x / cellSize);
                    int cz = Mathf.FloorToInt(p.z / cellSize);
                    for (int x = cx - 1; x <= cx + 1; x++)
                    for (int z = cz - 1; z <= cz + 1; z++)
                    {
                        List<int> bucket;
                        if (!cells.TryGetValue(RoadCellKey(x, z), out bucket)) continue;
                        for (int j = 0; j < bucket.Count; j++)
                        {
                            int other = bucket[j];
                            if (other <= i || _roadNodes[other].Road == _roadNodes[i].Road) continue;
                            if ((p - _roadNodes[other].Pos).sqrMagnitude <= joinSqr) AddRoadLink(i, other);
                        }
                    }
                }
                _roadGraphReady = _roadNodes.Count > 0;
                Puts($"[BerriesWanted v39] Дорожный граф готов: дорог={roadId}, узлов={_roadNodes.Count}, готовность={_roadGraphReady}.");
            }
            catch (Exception ex) { PrintError("[BerriesWanted v39] Ошибка построения дорожного графа: " + ex); }
        }
        private float GetHorizontalDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private int FindNearestRoadNode(Vector3 pos, float maxDistance)
        {
            int best = -1;
            float bestSqr = maxDistance * maxDistance;
            for (int i = 0; i < _roadNodes.Count; i++)
            {
                float dx = _roadNodes[i].Pos.x - pos.x;
                float dz = _roadNodes[i].Pos.z - pos.z;
                float sqr = dx * dx + dz * dz;
                if (sqr < bestSqr) { bestSqr = sqr; best = i; }
            }
            return best;
        }
        private bool IsWantedSpawnPointCrowded(WantedState state, Vector3 position, float minSpacing)
        {
            if (state == null) return false;
            float minSqr = minSpacing * minSpacing;
            foreach (BaseEntity entity in state.Squad)
            {
                if (entity == null || entity.IsDestroyed) continue;
                Vector3 existing = entity.transform.position;
                float dx = existing.x - position.x;
                float dz = existing.z - position.z;
                if ((dx * dx) + (dz * dz) < minSqr) return true;
            }
            return false;
        }

        private bool TryGetSpacedRoadSpawnPoint(WantedState state, BasePlayer target, float minDistance, float maxDistance,
            out Vector3 spawnPosition, out Quaternion spawnRotation, string vehicleType, float spacing)
        {
            spawnPosition = Vector3.zero;
            spawnRotation = Quaternion.identity;
            for (int attempt = 0; attempt < 12; attempt++)
            {
                Vector3 candidate;
                Quaternion rotation;
                if (!TryGetRoadSpawnPoint(target, minDistance, maxDistance, out candidate, out rotation, vehicleType))
                    return false;
                if (IsWantedSpawnPointCrowded(state, candidate, spacing)) continue;
                spawnPosition = candidate;
                spawnRotation = rotation;
                return true;
            }
            Puts("[BerriesWanted v39.1][SPAWN_SPACING_SKIP] type=" + vehicleType + "; no non-crowded road position found after 12 attempts.");
            return false;
        }

        private bool TryGetRoadSpawnPoint(BasePlayer target, float minDistance, float maxDistance, out Vector3 spawnPosition, out Quaternion spawnRotation, string vehicleType)
        {
            spawnPosition = Vector3.zero;
            spawnRotation = Quaternion.identity;
            if (target == null || !target.IsConnected) return false;
            if (!_roadGraphReady && Time.realtimeSinceStartup >= _nextRoadGraphRetry)
            {
                _nextRoadGraphRetry = Time.realtimeSinceStartup + 15f;
                BuildRoadGraph();
            }
            if (!_roadGraphReady || _roadNodes.Count == 0)
            {
                Puts($"[BerriesWanted v39.1][ROAD_SPAWN_WAIT] type={vehicleType}; road graph is not ready, off-road fallback is disabled.");
                return false;
            }

            Vector3 targetPosition = target.transform.position;
            const float maxTargetRoadGap = 65f;
            float targetGapSqr = maxTargetRoadGap * maxTargetRoadGap;
            var reachableNodes = new HashSet<int>();
            var queue = new Queue<int>();

            // Seed a breadth-first traversal with road nodes that the chase route can use as its final approach.
            for (int i = 0; i < _roadNodes.Count; i++)
            {
                RoadNode node = _roadNodes[i];
                if (node.Links == null || node.Links.Count == 0) continue;
                float dx = node.Pos.x - targetPosition.x;
                float dz = node.Pos.z - targetPosition.z;
                if (dx * dx + dz * dz > targetGapSqr) continue;
                if (reachableNodes.Add(i)) queue.Enqueue(i);
            }

            if (queue.Count == 0)
            {
                Puts($"[BerriesWanted v39.1][ROAD_SPAWN_NO_TARGET_ACCESS] type={vehicleType}; no connected road node exists within {maxTargetRoadGap:0}m of the target.");
                return false;
            }

            // Only choose spawn nodes in a component connected to a usable road approach near the target.
            while (queue.Count > 0)
            {
                int current = queue.Dequeue();
                List<int> links = _roadNodes[current].Links;
                for (int i = 0; i < links.Count; i++)
                {
                    int next = links[i];
                    if (next < 0 || next >= _roadNodes.Count) continue;
                    if (reachableNodes.Add(next)) queue.Enqueue(next);
                }
            }

            float minSqr = minDistance * minDistance;
            float maxSqr = maxDistance * maxDistance;
            var candidates = new List<int>();
            foreach (int nodeIndex in reachableNodes)
            {
                RoadNode node = _roadNodes[nodeIndex];
                if (node.Links == null || node.Links.Count == 0) continue;
                float dx = node.Pos.x - targetPosition.x;
                float dz = node.Pos.z - targetPosition.z;
                float distanceSqr = dx * dx + dz * dz;
                if (distanceSqr >= minSqr && distanceSqr <= maxSqr) candidates.Add(nodeIndex);
            }

            if (candidates.Count == 0)
            {
                Puts($"[BerriesWanted v39.1][ROAD_SPAWN_NOT_FOUND] type={vehicleType} min={minDistance:0} max={maxDistance:0}m; no connected road spawn candidate found, vehicle was not created.");
                return false;
            }

            int selected = candidates[UnityEngine.Random.Range(0, candidates.Count)];
            RoadNode selectedNode = _roadNodes[selected];
            int nextIndex = selectedNode.Links[UnityEngine.Random.Range(0, selectedNode.Links.Count)];
            Vector3 forward = _roadNodes[nextIndex].Pos - selectedNode.Pos;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.01f)
            {
                Puts($"[BerriesWanted v39.1][ROAD_SPAWN_INVALID] type={vehicleType} node={selected}; connected road direction is invalid.");
                return false;
            }

            spawnPosition = selectedNode.Pos + Vector3.up * 0.65f;
            spawnRotation = Quaternion.LookRotation(forward.normalized);
            float actualDistance = GetHorizontalDistance(spawnPosition, targetPosition);
            if (actualDistance < minDistance)
            {
                Puts($"[BerriesWanted v39.1][ROAD_SPAWN_REJECTED] type={vehicleType} distance={actualDistance:0.0}m; minimum={minDistance:0.0}m.");
                return false;
            }
            Puts($"[BerriesWanted v39.1][ROAD_SPAWN_SELECTED] type={vehicleType} node={selected} connectedRoadNodes={reachableNodes.Count} distance={actualDistance:0.0}m pos={spawnPosition}.");
            return true;
        }

        private bool TryBuildChaseRoute(ChaseVeh cv)
        {
            if (!_roadGraphReady || cv == null || cv.Veh == null || cv.Target == null || !cv.Target.IsConnected) return false;
            int start = FindNearestRoadNode(cv.Veh.transform.position, 150f);
            if (start < 0) return false;
            int n = _roadNodes.Count;
            float[] dist = new float[n];
            int[] previous = new int[n];
            for (int i = 0; i < n; i++) { dist[i] = float.PositiveInfinity; previous[i] = -1; }
            Vector3 targetPos = cv.Target.transform.position;
            int bestNode = -1;
            float bestCost = float.PositiveInfinity;
            const float maxTargetRoadGap = 65f;
            var queue = new SortedSet<RouteQueue>();
            int serial = 0;
            dist[start] = 0f;
            queue.Add(new RouteQueue { Node = start, Distance = 0f, Serial = serial++ });
            while (queue.Count > 0)
            {
                RouteQueue item = queue.Min;
                queue.Remove(item);
                if (item.Distance > dist[item.Node] + 0.01f) continue;
                if (item.Distance >= bestCost) break;
                float gap = GetHorizontalDistance(_roadNodes[item.Node].Pos, targetPos);
                if (gap <= maxTargetRoadGap)
                {
                    float cost = item.Distance + gap * 1.8f;
                    if (cost < bestCost) { bestCost = cost; bestNode = item.Node; }
                }
                List<int> links = _roadNodes[item.Node].Links;
                for (int i = 0; i < links.Count; i++)
                {
                    int next = links[i];
                    float alt = dist[item.Node] + GetHorizontalDistance(_roadNodes[item.Node].Pos, _roadNodes[next].Pos);
                    if (alt + 0.01f >= dist[next]) continue;
                    dist[next] = alt;
                    previous[next] = item.Node;
                    queue.Add(new RouteQueue { Node = next, Distance = alt, Serial = serial++ });
                }
            }
            if (bestNode < 0) return false;
            var reverse = new List<Vector3>();
            int cursor = bestNode;
            int guard = 0;
            while (cursor >= 0 && guard++ <= n)
            {
                reverse.Add(_roadNodes[cursor].Pos);
                if (cursor == start) break;
                cursor = previous[cursor];
            }
            if (reverse.Count == 0 || cursor != start) return false;
            reverse.Reverse();
            cv.Route = reverse;
            cv.RouteIndex = reverse.Count > 1 ? 1 : 0;
            cv.RouteDestination = "цель по дорожной сети";
            return true;
        }

        private bool TryBuildVehicleRoute(ChaseVeh cv)
        {
            if (!_roadGraphReady || cv == null || cv.Veh == null) return false;
            int start = FindNearestRoadNode(cv.Veh.transform.position, 100f);
            if (start < 0) return false;
            int n = _roadNodes.Count;
            float[] dist = new float[n];
            int[] previous = new int[n];
            for (int i = 0; i < n; i++) { dist[i] = float.PositiveInfinity; previous[i] = -1; }
            MonumentInfo[] monuments = UnityEngine.Object.FindObjectsOfType<MonumentInfo>();
            var destinationAccess = new Dictionary<int, float>();
            var destinationNames = new Dictionary<int, string>();
            var destinationPositions = new Dictionary<int, Vector3>();
            for (int i = 0; monuments != null && i < monuments.Length; i++)
            {
                MonumentInfo monument = monuments[i];
                if (monument == null || monument.transform.position.y < -2f) continue;
                string name = monument.name.ToLowerInvariant();
                if (name.Contains("oilrig") || name.Contains("offshore") || name.Contains("underwater") || name.Contains("cargo") || name.Contains("ferry")) continue;
                int node = FindNearestRoadNode(monument.transform.position, 95f);
                if (node < 0) continue;
                float access = GetHorizontalDistance(monument.transform.position, _roadNodes[node].Pos);
                float oldAccess;
                if (!destinationAccess.TryGetValue(node, out oldAccess) || access < oldAccess)
                {
                    destinationAccess[node] = access;
                    destinationNames[node] = monument.name;
                    destinationPositions[node] = monument.transform.position;
                }
            }
            if (destinationAccess.Count == 0) return false;
            var queue = new SortedSet<RouteQueue>();
            int serial = 0;
            dist[start] = 0f;
            queue.Add(new RouteQueue { Node = start, Distance = 0f, Serial = serial++ });
            int bestNode = -1;
            float bestCost = float.PositiveInfinity;
            string bestName = "ближайший доступный РТ";
            while (queue.Count > 0)
            {
                RouteQueue item = queue.Min;
                queue.Remove(item);
                if (item.Distance > dist[item.Node] + 0.01f) continue;
                if (item.Distance >= bestCost) break;
                float access;
                if (destinationAccess.TryGetValue(item.Node, out access))
                {
                    float cost = item.Distance + access;
                    if (cost < bestCost)
                    {
                        bestCost = cost;
                        bestNode = item.Node;
                        bestName = destinationNames[item.Node];
                    }
                }
                List<int> links = _roadNodes[item.Node].Links;
                for (int i = 0; i < links.Count; i++)
                {
                    int next = links[i];
                    float alt = dist[item.Node] + GetHorizontalDistance(_roadNodes[item.Node].Pos, _roadNodes[next].Pos);
                    if (alt + 0.01f >= dist[next]) continue;
                    dist[next] = alt;
                    previous[next] = item.Node;
                    queue.Add(new RouteQueue { Node = next, Distance = alt, Serial = serial++ });
                }
            }
            if (bestNode < 0) return false;
            var reverse = new List<Vector3>();
            int cursor = bestNode;
            int guard = 0;
            while (cursor >= 0 && guard++ <= n)
            {
                reverse.Add(_roadNodes[cursor].Pos);
                if (cursor == start) break;
                cursor = previous[cursor];
            }
            if (reverse.Count < 2 || cursor != start) return false;
            reverse.Reverse();
            // The final waypoint stays on the connected road graph.
            // Never append a free-position waypoint inside a monument or across open terrain.
            cv.Route = reverse;
            cv.RouteIndex = reverse.Count > 1 ? 1 : 0;
            cv.RouteDestination = bestName + " (ближайший дорожный въезд)";
            return true;
        }

        private void CompleteCrewDismount(ChaseVeh cv, HumanNPC bot, BasePlayer target, int retry)
        {
            if (cv == null) return;
            if (bot == null || bot.IsDestroyed || bot.IsDead())
            {
                cv.PendingDismounts.Remove(bot);
                return;
            }

            BaseMountable mounted = bot.GetMounted();
            bool stillParented = bot.HasParent();
            if (mounted != null || stillParented)
            {
                if (mounted != null && retry < 2)
                    mounted.DismountPlayer(bot);

                if (retry < 2)
                {
                    timer.Once(0.20f, () => CompleteCrewDismount(cv, bot, target, retry + 1));
                    return;
                }

                Puts($"[BerriesWanted v39.1][DISMOUNT_WAIT_NATIVE_RELEASE] npc={bot.ShortPrefabName} id={(bot.net == null ? "?" : bot.net.ID.ToString())} mounted={mounted != null} parented={bot.HasParent()}; AI activation is postponed until native vehicle parenting is cleared.");
                timer.Once(0.50f, () => CompleteCrewDismount(cv, bot, target, 0));
                return;
            }

            RestoreCrewBrainAndNavigation(cv, bot, target, "RESTORED");
        }

        // Reserved13 marks a BerriesWanted NPC for the optional client-side visual replacement.
        // Reserved14-16 encode a 3-bit appearance profile. These are networked flags, not gameplay state.
        private void SetWantedVisualProfile(HumanNPC bot, int profileId)
        {
            if (bot == null || bot.IsDestroyed) return;

            profileId = Mathf.Clamp(profileId, 1, 7);
            BaseEntity.Flags profileMask = BaseEntity.Flags.Reserved13 |
                                            BaseEntity.Flags.Reserved14 |
                                            BaseEntity.Flags.Reserved15 |
                                            BaseEntity.Flags.Reserved16;

            bot.flags &= ~profileMask;
            bot.flags |= BaseEntity.Flags.Reserved13;
            if ((profileId & 1) != 0) bot.flags |= BaseEntity.Flags.Reserved14;
            if ((profileId & 2) != 0) bot.flags |= BaseEntity.Flags.Reserved15;
            if ((profileId & 4) != 0) bot.flags |= BaseEntity.Flags.Reserved16;
        }

        // 1=SpecialForces, 2=EnhancedPolice, 3=Sniper, 4=Arctic, 5=Heavy.
        private int ResolveWantedVisualProfile(HumanNPC bot)
        {
            if (bot == null) return 1;
            string prefab = (bot.ShortPrefabName ?? string.Empty).ToLowerInvariant();
            if (prefab.Contains("arctic")) return 4;
            if (prefab.Contains("heavy")) return 5;

            // The first published custom model is the Special Forces scientist.
            // Four-star OilRig responders must use profile 1 until the Police
            // profile is actually built and shipped in the AssetBundle.
            if (prefab.Contains("oilrig")) return 1;
            return 1;
        }

        private void RegisterWantedNpc(HumanNPC bot)
        {
            if (bot == null || bot.IsDestroyed || bot.net == null) return;
            SetWantedVisualProfile(bot, ResolveWantedVisualProfile(bot));
            bot.SendNetworkUpdateImmediate();
            string key = bot.net.ID.ToString();
            float now = Time.realtimeSinceStartup;
            Vector3 position = bot.transform.position;
            if (bot.userID != 0UL) _wantedNpcUserIds.Add(bot.userID);
            _wantedNpcLastPositions[key] = position;
            _wantedNpcSpawnPositions[key] = position;
            _wantedNpcSpawnTimes[key] = now;
            _wantedNpcLastMoveTimes[key] = now;
            _wantedNpcLeftSpawn.Remove(key);
        }
        private void ForgetWantedNpc(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            _wantedNpcForcedTargetTimes.Remove(key);
            _wantedNpcForcedTargetPositions.Remove(key);
            _wantedNpcLastPositions.Remove(key);
            _wantedNpcSpawnPositions.Remove(key);
            _wantedNpcLeftSpawn.Remove(key);
            _wantedNpcSpawnTimes.Remove(key);
            _wantedNpcLastMoveTimes.Remove(key);
            _wantedNpcLastWakeTimes.Remove(key);
            _wantedNpcWakeAttempts.Remove(key);
        }
        private void SetWantedTargetMemory(HumanNPC bot, BasePlayer target)
        {
            if (bot == null || bot.IsDestroyed || bot.IsDead() || target == null || !target.IsConnected) return;
            var memory = bot.Brain == null || bot.Brain.Events == null ? null : bot.Brain.Events.Memory;
            if (memory != null) memory.Entity.Set(target, 0);
        }

        private Vector3 GetWantedNpcChasePoint(HumanNPC bot, BasePlayer target)
        {
            Vector3 targetPosition = target.transform.position;
            // Each scientist gets a stable approach lane instead of sharing one exact destination.
            float angle = (bot.userID % 360UL) * Mathf.Deg2Rad;
            float radius = 5f + (float)(bot.userID % 9UL);
            targetPosition += new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            Vector3 sameLevelPosition = new Vector3(targetPosition.x, bot.transform.position.y, targetPosition.z);
            UnityEngine.AI.NavMeshHit hit;

            if (UnityEngine.AI.NavMesh.SamplePosition(sameLevelPosition, out hit, 14f, UnityEngine.AI.NavMesh.AllAreas))
                return hit.position;
            if (UnityEngine.AI.NavMesh.SamplePosition(targetPosition, out hit, 28f, UnityEngine.AI.NavMesh.AllAreas))
                return hit.position;
            return sameLevelPosition;
        }

        private void RefreshWantedNpcTargets()
        {
            float now = Time.realtimeSinceStartup;
            foreach (KeyValuePair<ulong, WantedState> entry in _st)
            {
                WantedState state = entry.Value;
                if (state == null || state.Stars <= 0) continue;
                BasePlayer target = BasePlayer.FindByID(entry.Key);
                if (target == null || !target.IsConnected) continue;

                foreach (BaseEntity entity in state.Squad)
                {
                    HumanNPC bot = entity as HumanNPC;
                    if (bot == null || bot.IsDestroyed || bot.IsDead() || bot.net == null) continue;
                    if (_wantedSniperUserIds.Contains(bot.userID) || bot.HasParent() || bot.GetMounted() != null) continue;
                    if (GetHorizontalDistance(bot.transform.position, target.transform.position) > 250f) continue;

                    if (bot.Brain != null)
                    {
                        bot.Brain.enabled = true;
                        bot.Brain.AllowedToSleep = false;
                        bot.Brain.sleeping = false;
                    }

                    // Reassert target memory four times per second. When the player is visible,
                    // leave the navigator alone so chase-path updates cannot keep interrupting combat.
                    SetWantedTargetMemory(bot, target);
                    if (HasWantedLineOfSight(bot, target)) continue;

                    string key = bot.net.ID.ToString();
                    float lastRefresh;
                    Vector3 lastDestination;
                    Vector3 destination = GetWantedNpcChasePoint(bot, target);
                    bool hasTime = _wantedNpcForcedTargetTimes.TryGetValue(key, out lastRefresh);
                    bool hasDestination = _wantedNpcForcedTargetPositions.TryGetValue(key, out lastDestination);
                    if (!hasTime || now - lastRefresh >= 2.0f ||
                        !hasDestination || GetHorizontalDistance(lastDestination, destination) >= 5f)
                    {
                        BaseNavigator nav = bot.Brain != null ? bot.Brain.Navigator : bot.GetComponent<BaseNavigator>();
                        if (nav != null && nav.enabled)
                            nav.SetDestination(destination, BaseNavigator.NavigationSpeed.Fast);
                        _wantedNpcForcedTargetTimes[key] = now;
                        _wantedNpcForcedTargetPositions[key] = destination;
                    }
                }
            }
        }

        private void ActivateWantedNpcNavigation(HumanNPC bot, BasePlayer target, string stage, int retry = 0)
        {
            if (bot == null || bot.IsDestroyed || bot.IsDead()) return;
            if (bot.HasParent() || bot.GetMounted() != null)
            {
                Puts($"[BerriesWanted v39.1][NPC_AI_WAKE_DEFERRED] id={(bot.net == null ? "?" : bot.net.ID.ToString())}; native vehicle parenting is still active.");
                return;
            }

            // A mounted NPC may retain kinematic physics after the native dismount completes.
            var body = bot.GetComponent<Rigidbody>();
            if (body != null)
            {
                // Rust's Gen2 navigator owns NPC movement after dismount.
                // Keep Unity physics from competing with the Rust navmesh step.
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
                body.useGravity = false;
            }

            var brain = bot.Brain;
            var nav = brain != null ? brain.Navigator : null;
            if (nav == null) nav = bot.GetComponent<BaseNavigator>();

            if (brain != null)
            {
                brain.enabled = true;
                brain.AllowedToSleep = false;
                brain.sleeping = false;
            }

            // Rust Gen2 navigation requires its paired internal Unity NavMeshAgent to be enabled as well.
            bool unityAgentFound = SetUnityNavMeshAgentEnabled(bot, true);
            if (nav != null)
            {
                nav.enabled = true;
                nav.CanUseNavMesh = true;
                var rustAgent = nav.Agent;
                if (rustAgent != null) rustAgent.enabled = true;

                // Default home-roam limits can pull a dismounted crew member back toward its spawn point.
                nav.MaxRoamDistanceFromHome = 2500f;
                nav.BestMovementPointMaxDistance = 2500f;
                nav.BestRoamPointMaxDistance = 2500f;

                if (target != null && target.IsConnected)
                    nav.SetDestination(GetWantedNpcChasePoint(bot, target), BaseNavigator.NavigationSpeed.Fast);
            }

            SetWantedTargetMemory(bot, target);
            bot.SendNetworkUpdateImmediate();
            if (bot.net != null)
            {
                string key = bot.net.ID.ToString();
                _wantedNpcLastPositions[key] = bot.transform.position;
                _wantedNpcLastMoveTimes[key] = Time.realtimeSinceStartup;
                _wantedNpcLastWakeTimes[key] = Time.realtimeSinceStartup;
            }

            Puts($"[BerriesWanted v39.1][NPC_AI_WAKE] stage={stage} id={(bot.net == null ? "?" : bot.net.ID.ToString())} target={(target == null || target.net == null ? "none" : target.net.ID.ToString())} nav={(nav == null ? "null" : nav.enabled.ToString())} roamLimit={(nav == null ? "null" : nav.MaxRoamDistanceFromHome.ToString("0"))} unityAgentFound={unityAgentFound} {GetUnityNavMeshAgentState(bot)}.");

            // Re-issue the target after both navigation components have completed their enable cycle.
            if (retry < 2)
                timer.Once(0.35f, () =>
                {
                    if (bot == null || bot.IsDestroyed || bot.IsDead() || bot.HasParent() || bot.GetMounted() != null) return;
                    var currentBrain = bot.Brain;
                    var currentNav = currentBrain != null ? currentBrain.Navigator : bot.GetComponent<BaseNavigator>();
                    if (currentNav != null && target != null && target.IsConnected)
                    {
                        currentNav.SetDestination(GetWantedNpcChasePoint(bot, target), BaseNavigator.NavigationSpeed.Fast);
                        SetWantedTargetMemory(bot, target);
                        bot.SendNetworkUpdateImmediate();
                    }
                });
        }

        private void RestoreCrewBrainAndNavigation(ChaseVeh cv, HumanNPC bot, BasePlayer target, string stage)
        {
            if (bot == null || bot.IsDestroyed || bot.IsDead()) return;
            Vector3 referencePosition = bot.transform.position;

            var body = bot.GetComponent<Rigidbody>();
            if (body != null)
            {
                // Rust's Gen2 navigator owns NPC movement after dismount.
                // Keep Unity physics from competing with the Rust navmesh step.
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
                body.useGravity = false;
            }

            ActivateWantedNpcNavigation(bot, target, stage, 0);
            if (cv != null) cv.PendingDismounts.Remove(bot);
            LogCrewNavigation(bot, stage, referencePosition);
            timer.Once(0.75f, () => LogCrewNavigation(bot, "AFTER_0.75S", referencePosition));
            timer.Once(1.25f, () => ActivateWantedNpcNavigation(bot, target, stage + "_RETRY", 1));
        }

        private void LogCrewNavigation(HumanNPC bot, string stage, Vector3 referencePosition)
        {
            if (bot == null || bot.IsDestroyed) return;

            var brain = bot.Brain;
            var nav = brain != null ? brain.Navigator : bot.GetComponent<BaseNavigator>();
            var agent = nav == null ? null : nav.Agent;
            // RustNavMeshAgent is not Unity NavMeshAgent; only inspect members shared by the Rust component.
            string agentState = agent == null ? "rustAgent=null" : $"rustAgentEnabled={agent.enabled}";
            float displacement = Vector3.Distance(referencePosition, bot.transform.position);

            Puts($"[BerriesWanted v39.1][NAV_{stage}] id={(bot.net == null ? "?" : bot.net.ID.ToString())} npc={bot.ShortPrefabName} pos={bot.transform.position} deltaFromDismount={displacement:0.0} mounted={bot.GetMounted() != null} parented={bot.HasParent()} brain={(brain == null ? "null" : brain.enabled.ToString())} nav={(nav == null ? "null" : nav.enabled.ToString())} canUseNavMesh={(nav == null ? "null" : nav.CanUseNavMesh.ToString())} {agentState} {GetUnityNavMeshAgentState(bot)}");
        }

        private void TrackWantedNpcPositions()
        {
            float now = Time.realtimeSinceStartup;
            foreach (var kv in _st)
            {
                BasePlayer target = null;
                foreach (var activePlayer in BasePlayer.activePlayerList)
                {
                    if (activePlayer != null && activePlayer.userID == kv.Key && activePlayer.IsConnected)
                    {
                        target = activePlayer;
                        break;
                    }
                }

                foreach (var ent in kv.Value.Squad.ToArray())
                {
                    var npc = ent as HumanNPC;
                    if (npc == null || npc.IsDestroyed || npc.IsDead()) continue;
                    if (_wantedSniperUserIds.Contains(npc.userID)) continue;
                    string npcKey = npc.net == null ? npc.GetInstanceID().ToString() : npc.net.ID.ToString();
                    Vector3 npcPosition = npc.transform.position;
                    if (!_wantedNpcSpawnTimes.ContainsKey(npcKey))
                    {
                        _wantedNpcSpawnTimes[npcKey] = now;
                        _wantedNpcLastMoveTimes[npcKey] = now;
                        _wantedNpcLastPositions[npcKey] = npcPosition;
                        if (!_wantedNpcSpawnPositions.ContainsKey(npcKey)) _wantedNpcSpawnPositions[npcKey] = npcPosition;
                    }

                    // Movement while mounted belongs to the vehicle, not to the scientist. Reset the baseline on every mounted sample.
                    if (npc.GetMounted() != null || npc.HasParent())
                    {
                        _wantedNpcLastPositions[npcKey] = npcPosition;
                        _wantedNpcLastMoveTimes[npcKey] = now;
                        continue;
                    }

                    Vector3 previousPosition;
                    float jumpDistance = _wantedNpcLastPositions.TryGetValue(npcKey, out previousPosition)
                        ? Vector3.Distance(previousPosition, npcPosition) : 0f;
                    if (jumpDistance >= 1.0f) _wantedNpcLastMoveTimes[npcKey] = now;
                    if (jumpDistance >= 25f)
                        Puts($"[BerriesWanted v39.1][NPC_POSITION_JUMP] id={npcKey} npc={npc.ShortPrefabName} from={previousPosition} to={npcPosition} distance={jumpDistance:0.0}");
                    _wantedNpcLastPositions[npcKey] = npcPosition;
                    if (jumpDistance >= 70f && target != null)
                    {
                        Puts($"[BerriesWanted v39.1][NPC_TELEPORT_SPIKE_CLEANUP] id={npcKey} npc={npc.ShortPrefabName} jump={jumpDistance:0.0}m in one sample; abnormal position jump removed.");
                        kv.Value.Squad.Remove(npc);
                        npc.Kill();
                        ForgetWantedNpc(npcKey);
                        continue;
                    }

                    Vector3 originalSpawn;
                    if (_wantedNpcSpawnPositions.TryGetValue(npcKey, out originalSpawn))
                    {
                        float spawnDistance = Vector3.Distance(originalSpawn, npcPosition);
                        if (spawnDistance > 35f) _wantedNpcLeftSpawn.Add(npcKey);
                        else if (_wantedNpcLeftSpawn.Contains(npcKey) && jumpDistance >= 50f && target != null)
                        {
                            Puts($"[BerriesWanted v39.1][NPC_TELEPORT_BACK_TO_SPAWN] id={npcKey} npc={npc.ShortPrefabName} jump={jumpDistance:0.0}m; suspicious return-to-spawn entity removed.");
                            kv.Value.Squad.Remove(npc);
                            npc.Kill();
                            ForgetWantedNpc(npcKey);
                            continue;
                        }
                    }

                    float targetDistance = target == null ? 0f : GetHorizontalDistance(npcPosition, target.transform.position);
                    float idleSeconds = now - _wantedNpcLastMoveTimes[npcKey];
                    if (target != null && targetDistance >= NpcIdleDistanceFromTarget &&
                        now - _wantedNpcSpawnTimes[npcKey] >= NpcSpawnGraceSeconds &&
                        idleSeconds >= 7f && idleSeconds < NpcIdleCleanupSeconds)
                    {
                        float lastWake;
                        int wakeAttempts;
                        _wantedNpcLastWakeTimes.TryGetValue(npcKey, out lastWake);
                        _wantedNpcWakeAttempts.TryGetValue(npcKey, out wakeAttempts);
                        if (wakeAttempts < 4 && now - lastWake >= 6f)
                        {
                            _wantedNpcLastWakeTimes[npcKey] = now;
                            _wantedNpcWakeAttempts[npcKey] = wakeAttempts + 1;
                            Puts($"[BerriesWanted v39.1][NPC_IDLE_RECOVERY] id={npcKey} npc={npc.ShortPrefabName} idle={idleSeconds:0.0}s targetDistance={targetDistance:0.0}m attempt={wakeAttempts + 1}/4; reactivating both required navigation components.");
                            ActivateWantedNpcNavigation(npc, target, "IDLE_RECOVERY", 0);
                        }
                    }

                    if (target != null && now - _wantedNpcSpawnTimes[npcKey] >= NpcSpawnGraceSeconds &&
                        idleSeconds >= NpcIdleCleanupSeconds &&
                        targetDistance >= NpcIdleDistanceFromTarget)
                    {
                        Puts($"[BerriesWanted v39.1][NPC_IDLE_CLEANUP] id={npcKey} npc={npc.ShortPrefabName} idle={now - _wantedNpcLastMoveTimes[npcKey]:0.0}s targetDistance={targetDistance:0.0}m; inactive distant scientist removed.");
                        kv.Value.Squad.Remove(npc);
                        npc.Kill();
                        ForgetWantedNpc(npcKey);
                    }
                }
            }
        }

        private float GetZoneMeters(int stars) { return 90f + stars * 35f; }
        private bool HasNearbyWantedResponders(WantedState state, BasePlayer target, float radius)
        {
            if (state == null || target == null) return false;
            Vector3 targetPos = target.transform.position;
            float maxSqr = radius * radius;
            foreach (BaseEntity entity in state.Squad)
            {
                if (entity == null || entity.IsDestroyed) continue;
                HumanNPC npc = entity as HumanNPC;
                if (npc != null && (npc.IsDead() || _wantedSniperUserIds.Contains(npc.userID)))
                    continue; // Stationary LEP snipers provide overwatch but do not prevent an escape timer.
                Vector3 pos = entity.transform.position;
                float dx = pos.x - targetPos.x;
                float dz = pos.z - targetPos.z;
                if ((dx * dx) + (dz * dz) <= maxSqr) return true;
            }
            return false;
        }
        private void SetSearchZone(Vector3 pos, WantedState s)
        {
            if (s == null) return;
            s.SearchPos = pos;
            float meters = GetZoneMeters(s.Stars);
            float worldScale = Mathf.Max(1f, World.Size / 1000f);
            float mapRadiusFor75m = (Mathf.Sqrt(100f / 6f) * 0.5f) / worldScale;
            float mapRad = Mathf.Clamp(mapRadiusFor75m * (meters / 75f), 0.01f, 5f);
            if (s.Zone == null || s.Zone.IsDestroyed)
            {
                s.Zone = GameManager.server.CreateEntity("assets/prefabs/tools/map/genericradiusmarker.prefab", s.SearchPos, Quaternion.identity) as MapMarkerGenericRadius;
                if (s.Zone != null)
                {
                    s.Zone.enableSaving = false;
                    s.Zone.alpha = 0.75f;
                    s.Zone.color1 = Color.red;
                    s.Zone.color2 = Color.black;
                    s.Zone.radius = mapRad;
                    s.Zone.Spawn();
                }
            }
            if (s.Zone != null)
            {
                s.Zone.radius = mapRad;
                s.Zone.transform.position = s.SearchPos;
                s.Zone.SendUpdate();
            }

            BasePlayer target = s.TargetId == 0UL ? null : BasePlayer.FindByID(s.TargetId);
            if (s.NameMarker == null || s.NameMarker.IsDestroyed)
            {
                s.NameMarker = GameManager.server.CreateEntity("assets/prefabs/deployable/vendingmachine/vending_mapmarker.prefab",
                    s.SearchPos, Quaternion.identity) as VendingMachineMapMarker;
                if (s.NameMarker != null)
                {
                    s.NameMarker.enableSaving = false;
                    s.NameMarker.Spawn();
                }
            }
            if (s.NameMarker != null)
            {
                s.NameMarker.markerShopName = "GTA ПОГОНЯ: РОЗЫСК ИГРОКА " +
                    (target == null ? "ИГРОК" : target.displayName.ToUpperInvariant());
                s.NameMarker.transform.position = s.SearchPos;
                s.NameMarker.SendNetworkUpdate();
            }
        }
        private void RestoreDestroyedVehicleCrewPhysics(HumanNPC bot, Vector3 inheritedVelocity)
        {
            if (bot == null || bot.IsDestroyed || bot.IsDead()) return;

            if (bot.GetMounted() != null || bot.HasParent())
                bot.SetParent(null);

            var body = bot.GetComponent<Rigidbody>();
            if (body != null)
            {
                // Keep the NPC stable and let Rust Gen2 navigation own the transform after release.
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
                body.useGravity = false;
            }
            bot.SendNetworkUpdateImmediate();
        }

        private void FinishDestroyedVehicleCrewRelease(ChaseVeh cv, HumanNPC bot, BasePlayer target, Vector3 inheritedVelocity, int retry)
        {
            if (cv == null || bot == null || bot.IsDestroyed || bot.IsDead())
            {
                if (cv != null) cv.PendingDismounts.Remove(bot);
                return;
            }

            var mounted = bot.GetMounted();
            if (mounted != null && retry < 3)
            {
                if (!mounted.IsDestroyed) mounted.DismountPlayer(bot);
                timer.Once(0.25f, () => FinishDestroyedVehicleCrewRelease(cv, bot, target, inheritedVelocity, retry + 1));
                return;
            }

            if (mounted != null || bot.HasParent())
            {
                Puts($"[BerriesWanted v39.1][VEHICLE_CREW_FORCE_DETACH] npc={bot.ShortPrefabName} id={(bot.net == null ? "?" : bot.net.ID.ToString())} retry={retry}; restoring world physics.");
                bot.SetParent(null);
            }

            RestoreDestroyedVehicleCrewPhysics(bot, inheritedVelocity);
            RestoreCrewBrainAndNavigation(cv, bot, target, "VEHICLE_DESTROYED");
        }

        private void ReleaseCrewFromDestroyedVehicle(BaseVehicle vehicle, Vector3 inheritedVelocity)
        {
            if (vehicle == null) return;
            foreach (var state in _st.Values)
            {
                for (int i = 0; i < state.Cars.Count; i++)
                {
                    var cv = state.Cars[i];
                    if (cv == null || cv.Veh != vehicle) continue;

                    var crewToRelease = new HashSet<HumanNPC>();
                    foreach (var bot in cv.Crew) if (bot != null) crewToRelease.Add(bot);
                    foreach (var bot in cv.PendingDismounts) if (bot != null) crewToRelease.Add(bot);
                    if (cv.Driver != null) crewToRelease.Add(cv.Driver);

                    cv.Crew.Clear();
                    cv.Driver = null;
                    cv.Route = null;
                    cv.State = 7;

                    foreach (var bot in crewToRelease)
                    {
                        if (bot == null || bot.IsDestroyed || bot.IsDead()) continue;
                        cv.PendingDismounts.Add(bot);
                        var mount = bot.GetMounted();
                        if (mount != null && !mount.IsDestroyed) mount.DismountPlayer(bot);
                        timer.Once(0.25f, () => FinishDestroyedVehicleCrewRelease(cv, bot, cv.Target, inheritedVelocity, 0));
                    }

                    Puts($"[BerriesWanted v39.1][VEHICLE_DESTROYED_CREW_RELEASE] tier={cv.Tier} releasedOrQueued={crewToRelease.Count}; native dismount and NPC recovery scheduled.");
                }
            }
        }

        // Filter loot only for NPCs spawned by this Wanted plugin.
        private BaseCorpse OnCorpsePopulate(BasePlayer npcPlayer, BaseCorpse corpse)
        {
            if (npcPlayer == null || corpse == null || !_wantedNpcUserIds.Contains(npcPlayer.userID))
                return null;

            ulong wantedNpcUserId = npcPlayer.userID;
            timer.Once(0.15f, () => SanitizeWantedNpcCorpse(corpse, wantedNpcUserId, "post-populate"));
            timer.Once(0.75f, () => SanitizeWantedNpcCorpse(corpse, wantedNpcUserId, "late-check"));
            timer.Once(3f, () => _wantedNpcUserIds.Remove(wantedNpcUserId));
            return null;
        }

        private void SanitizeWantedNpcCorpse(BaseCorpse corpse, ulong wantedNpcUserId, string stage)
        {
            // OnCorpsePopulate is typed as BaseCorpse, but NPCPlayer.CreateCorpse supplies NPCPlayerCorpse.
            // The containers array belongs to NPCPlayerCorpse, not the BaseCorpse base type.
            NPCPlayerCorpse npcCorpse = corpse as NPCPlayerCorpse;
            if (npcCorpse == null || npcCorpse.IsDestroyed || npcCorpse.containers == null)
                return;

            int removedWeapons = 0;
            int removedAmmo = 0;
            foreach (ItemContainer container in npcCorpse.containers)
            {
                if (container == null || container.itemList == null)
                    continue;

                for (int i = container.itemList.Count - 1; i >= 0; i--)
                {
                    Item item = container.itemList[i];
                    if (item == null || item.info == null)
                        continue;

                    string shortName = item.info.shortname ?? string.Empty;
                    bool isWeapon = item.info.category == ItemCategory.Weapon;
                    bool isAmmo = shortName.StartsWith("ammo.", StringComparison.OrdinalIgnoreCase) ||
                                  shortName.StartsWith("arrow.", StringComparison.OrdinalIgnoreCase);

                    if (isWeapon && !_allowedWantedLootWeapons.Contains(shortName))
                    {
                        item.Remove();
                        removedWeapons++;
                    }
                    else if (isAmmo && !_allowedWantedLootAmmo.Contains(shortName))
                    {
                        item.Remove();
                        removedAmmo++;
                    }
                }
            }

            if (removedWeapons > 0 || removedAmmo > 0)
                Puts($"[BerriesWanted v39.1][LOOT_SANITIZE] npc={wantedNpcUserId} stage={stage} removedWeapons={removedWeapons} removedAmmo={removedAmmo}; allowed low-tier drops retained.");
        }

        private void OnEntityDeath(BaseCombatEntity e, HitInfo info)
        {
            if (e == null) return;
            var deadNpc = e as HumanNPC;
            if (deadNpc != null)
            {
                if (deadNpc.net != null) ForgetWantedNpc(deadNpc.net.ID.ToString());
                foreach (WantedState state in _st.Values)
                {
                    foreach (ChaseVeh chase in state.Cars)
                    {
                        if (chase != null && (chase.LastDriver == deadNpc || chase.Driver == deadNpc))
                            chase.DriverKilled = true;
                    }
                }
                ulong deadNpcUserId = deadNpc.userID;
                timer.Once(5f, () => _wantedNpcUserIds.Remove(deadNpcUserId));
            }
            if (e is BaseVehicle)
            {
                var destroyedVehicle = e as BaseVehicle;
                var vehicleBody = destroyedVehicle == null ? null : destroyedVehicle.GetComponent<Rigidbody>();
                Vector3 inheritedVelocity = vehicleBody == null ? Vector3.zero : vehicleBody.velocity;
                bool scriptedCleanup = destroyedVehicle != null && destroyedVehicle.net != null &&
                    _scriptedVehicleCleanupIds.Remove(destroyedVehicle.net.ID.ToString());
                ReleaseCrewFromDestroyedVehicle(destroyedVehicle, inheritedVelocity);
                if (info != null && !scriptedCleanup)
                    Effect.server.Run("assets/prefabs/ammo/rocket/rocket_explosion.prefab", e.transform.position + Vector3.up);
            }
            if (info == null) return; var p = info.InitiatorPlayer; if (p == null || !p.userID.IsSteamId()) return; var s = GetSt(p.userID);
            if (e is PatrolHelicopter || e is ScrapTransportHelicopter || e is AttackHelicopter)
            {
                s.Kills += 5;
                ApplyKillWanted(p, s);
                return;
            }
            if (e is NPCPlayer || e is BaseNpc)
            {
                s.Kills++;
                ApplyKillWanted(p, s);
            }
        }
        private void ApplyKillWanted(BasePlayer p, WantedState s)
        {
            int nextStars = s.Kills >= 40 ? 6
                : s.Kills >= 25 ? 5
                : s.Kills >= 15 ? 4
                : s.Kills >= 7 ? 3
                : s.Kills >= 3 ? 2
                : s.Kills >= 1 ? 1 : 0;

            if (nextStars <= s.Stars) return;

            string status = nextStars == 6 ? "ВОЕННОЕ ПОЛОЖЕНИЕ НА ОСТРОВЕ"
                : nextStars == 5 ? "ПОЛНЫЙ БЕСПРЕДЕЛ"
                : nextStars == 4 ? "СПЕЦИАЛЬНАЯ ОПЕРАЦИЯ"
                : nextStars == 3 ? "СЕРИЯ НАРУШЕНИЙ"
                : nextStars == 2 ? "УБИЙСТВО ОХРАНЫ"
                : "НАПАДЕНИЕ";

            SetStars(p, nextStars, status);
        }

        private void TickWanted()
        {
            foreach (var p in BasePlayer.activePlayerList)
            {
                var s = GetSt(p.userID);
                if (s.Stars == 0) continue;
                float now = Time.realtimeSinceStartup;
                float escapeRadius = GetZoneMeters(s.Stars);
                float distFromLastSearch = GetHorizontalDistance(p.transform.position, s.SearchPos);
                bool inBase = p.GetBuildingPrivilege() != null && p.GetBuildingPrivilege().IsAuthed(p);
                bool respondersNearby = HasNearbyWantedResponders(s, p, 220f);
                bool respondersDetected = HasVisibleWantedResponders(s, p, 220f);

                // Do not drag the red circle behind the player continuously.
                // If a wanted responder actually sees the player outside the old search circle,
                // move the one existing marker to the newly discovered position.
                if (respondersDetected && distFromLastSearch > escapeRadius && now >= s.NextZoneUpdate)
                {
                    SetSearchZone(p.transform.position, s);
                    distFromLastSearch = 0f;
                    s.HideTimer = 0f;
                    s.NextZoneUpdate = now + 2f;
                    Puts("[BerriesWanted][SEARCH_ZONE_RELOCATED] player=" + p.userID +
                        " newPos=" + p.transform.position);
                }

                bool outsideSearchZone = distFromLastSearch > escapeRadius;
                bool escapeReady = inBase || (outsideSearchZone && !respondersNearby);
                if (escapeReady)
                {
                    s.HideTimer += 1f;
                    float need = inBase ? 12f : 16f;
                    if (now >= s.NextUiUpdate)
                    {
                        string hideStatus = inBase ? "УКРЫТИЕ В БАЗЕ..." :
                            "ПРЕСЛЕДОВАТЕЛЕЙ НЕТ • ВНЕ ЗОНЫ (" +
                            Mathf.RoundToInt(distFromLastSearch) + "/" + Mathf.RoundToInt(escapeRadius) + "м) • " +
                            Mathf.CeilToInt(Mathf.Max(0f, need - s.HideTimer)) + "с";
                        DrawStars(p, s.Stars, hideStatus, s.HideTimer / need);
                        s.NextUiUpdate = now + 2f;
                    }
                    if (s.HideTimer >= need)
                    {
                        s.Stars--;
                        s.HideTimer = 0f;
                        if (s.Stars == 0)
                        {
                            s.Kills = 0;
                            ClearAll(s);
                            DestroyWantedUI(p);
                            SendReply(p, "<color=#FF2A42>[Berries Wanted]</color> Розыск снят!");
                        }
                        else
                        {
                            SetSearchZone(s.SearchPos, s);
                            DrawStars(p, s.Stars, "ПОГОНЯ ОСЛАБЕВАЕТ...", 0f);
                            s.NextZoneUpdate = now + 3f;
                            s.NextUiUpdate = now + 2f;
                        }
                    }
                }
                else
                {
                    s.HideTimer = 0f;
                    if (now >= s.NextUiUpdate)
                    {
                        string chaseStatus = respondersNearby
                            ? "ПРЕСЛЕДОВАТЕЛИ ОБНАРУЖЕНЫ • " + Mathf.RoundToInt(escapeRadius) + "м"
                            : "ВЫЙДИТЕ ИЗ ЗОНЫ ПОИСКА (" + Mathf.RoundToInt(distFromLastSearch) +
                                "/" + Mathf.RoundToInt(escapeRadius) + "м)";
                        DrawStars(p, s.Stars, chaseStatus, 0f);
                        s.NextUiUpdate = now + 2f;
                    }
                    if (respondersNearby && now >= s.NextWave)
                    {
                        s.NextWave = now + WantedWaveInterval;
                        SpawnAllTiers(p, s, true);
                    }
                }
            }
        }

        private void SetStars(BasePlayer p, int stars, string reason) { if (p == null || _disabled.Contains(p.userID)) return;
            var s = GetSt(p.userID); s.Stars = Mathf.Clamp(stars, 1, 6); s.TargetId = p.userID; s.HideTimer = 0f; s.NextWave = Time.realtimeSinceStartup + WantedWaveInterval; s.NextUiUpdate = 0f; s.NextZoneUpdate = 0f; s.NextAttackHeliSpawnAt = s.Stars >= 5 ? Time.realtimeSinceStartup + 300f : 0f;
            SetSearchZone(p.transform.position, s);
            DrawStars(p, s.Stars, reason, 0f);
            SendReply(p, $"<color=#FF2A42>[РОЗЫСК {s.Stars}★]</color> {reason}!");
            SpawnAllTiers(p, s, false);
        }
        private bool HasVerifiedVehicleDriver(ChaseVeh cv)
        {
            if (cv == null || cv.Veh == null || cv.Veh.IsDestroyed ||
                cv.Driver == null || cv.Driver.IsDestroyed || cv.Driver.IsDead()) return false;
            BaseMountable mount = cv.Driver.GetMounted();
            if (mount == null || mount.IsDestroyed || mount.GetMounted() != cv.Driver) return false;
            bool driverSeat = false;
            foreach (var point in cv.Veh.allMountPoints)
            {
                if (point == null || point.mountable == null || point.mountable.IsDestroyed) continue;
                if (point.isDriver && point.mountable == mount) { driverSeat = true; break; }
            }
            if (!driverSeat) return false;
            ModularCar modular = cv.Veh as ModularCar;
            return modular == null || modular.GetDriver() == cv.Driver;
        }

        private bool HasActiveSquadEntity<T>(WantedState s) where T : BaseEntity
        {
            for (int i = 0; i < s.Squad.Count; i++)
            {
                var entity = s.Squad[i];
                if (entity is T && !entity.IsDestroyed) return true;
            }
            return false;
        }

        private bool HasWantedAttackHeli(WantedState state)
        {
            if (state == null) return false;
            state.AttackHelis.RemoveAll(x => x == null || x.Entity == null || x.Entity.IsDestroyed);
            return state.AttackHelis.Count > 0;
        }

        private bool HasWantedCargoHeli(WantedState state)
        {
            if (state == null) return false;
            state.CargoHelis.RemoveAll(x => x == null || x.Controller == null || x.Controller.IsDestroyed);
            return state.CargoHelis.Count > 0;
        }

        private Vector3 GetAirSpawnPosition(BasePlayer target, float altitude, float horizontalOffset)
        {
            Vector3 center = target == null ? Vector3.zero : target.transform.position;
            float halfMap = TerrainMeta.Size.x * 0.5f - 80f;

            // Prefer a dry island position close to the target instead of placing air units offshore.
            for (int attempt = 0; attempt < 28; attempt++)
            {
                Vector3 direction = UnityEngine.Random.insideUnitSphere;
                direction.y = 0f;
                if (direction.sqrMagnitude < 0.01f) direction = Vector3.forward;
                direction.Normalize();

                float distance = horizontalOffset * UnityEngine.Random.Range(0.75f, 1.20f);
                Vector3 candidate = center + direction * distance;
                candidate.x = Mathf.Clamp(candidate.x, -halfMap, halfMap);
                candidate.z = Mathf.Clamp(candidate.z, -halfMap, halfMap);

                float terrain = TerrainMeta.HeightMap.GetHeight(candidate);
                float water = TerrainMeta.WaterMap.GetHeight(candidate);
                if (water > terrain + 1.0f) continue;

                candidate.y = Mathf.Max(center.y + altitude, terrain + altitude);
                return candidate;
            }

            // If the player is offshore, look for the nearest dry point around the island edge.
            for (float distance = 90f; distance <= 520f; distance += 20f)
            {
                for (int angle = 0; angle < 360; angle += 30)
                {
                    Vector3 direction = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                    Vector3 candidate = center + direction * distance;
                    candidate.x = Mathf.Clamp(candidate.x, -halfMap, halfMap);
                    candidate.z = Mathf.Clamp(candidate.z, -halfMap, halfMap);

                    float terrain = TerrainMeta.HeightMap.GetHeight(candidate);
                    float water = TerrainMeta.WaterMap.GetHeight(candidate);
                    if (water > terrain + 1.0f) continue;

                    candidate.y = Mathf.Max(center.y + altitude, terrain + altitude);
                    Puts("[BerriesWanted][AIR_SPAWN_DRY_LAND] selected land offset=" +
                        distance.ToString("0") + "m from target.");
                    return candidate;
                }
            }

            // Ocean-only fallback: keep the response close to the player rather than failing to spawn.
            Vector3 fallback = center;
            fallback.y = Mathf.Max(center.y + altitude, TerrainMeta.HeightMap.GetHeight(center) + altitude);
            PrintWarning("[BerriesWanted][AIR_SPAWN_NO_DRY_LAND] no island surface within 520m; aircraft will spawn above target.");
            return fallback;
        }

        private HumanNPC CreateAirScientist(WantedState state, BasePlayer target, Vector3 position, float health, bool heavy)
        {
            string prefab = heavy ? HeavyScientistPrefab : _rigSci;
            HumanNPC bot = GameManager.server.CreateEntity(prefab, position, Quaternion.identity) as HumanNPC;
            if (bot == null) return null;
            bot.enableSaving = false;
            SetWantedVisualProfile(bot, heavy ? 5 : 2);
            bot.Spawn();
            bot.CancelInvoke("CheckStuck");
            RegisterWantedNpc(bot);
            bot.InitializeHealth(health, health);
            DressSci(bot, heavy ? 6 : 4, false, !heavy);
            ScheduleWantedWeaponMods(bot, heavy ? 6 : 4);
            SetWantedTargetMemory(bot, target);
            state.Squad.Add(bot);
            return bot;
        }

        private void DisableAirNpcNavigation(HumanNPC bot, bool disableBrain)
        {
            if (bot == null || bot.IsDestroyed) return;
            BaseNavigator nav = bot.Brain != null ? bot.Brain.Navigator : bot.GetComponent<BaseNavigator>();
            if (nav != null)
            {
                nav.CanUseNavMesh = false;
                if (nav.Agent != null) nav.Agent.enabled = false;
                nav.enabled = false;
            }
            SetUnityNavMeshAgentEnabled(bot, false);
            if (disableBrain && bot.Brain != null) bot.Brain.enabled = false;
            Rigidbody body = bot.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
                body.useGravity = false;
            }
            bot.SendNetworkUpdateImmediate();
        }

        private void FinishAttackCrewMount(WantedAttackHeli heli, WantedState state, BaseMountable seat,
            HumanNPC bot, bool pilot, int retry)
        {
            if (heli == null || state == null) return;
            if (bot == null || bot.IsDestroyed || heli.Vehicle == null || heli.Vehicle.IsDestroyed ||
                seat == null || seat.IsDestroyed)
            {
                if (bot != null)
                {
                    state.Squad.Remove(bot);
                    if (!bot.IsDestroyed) bot.Kill();
                }
                return;
            }

            if (bot.GetMounted() == seat)
            {
                DisableAirNpcNavigation(bot, pilot);
                if (!heli.Crew.Contains(bot)) heli.Crew.Add(bot);
                if (pilot) Puts("[BerriesWanted][ATTACK_HELI_PILOT_MOUNTED] scientist=" + bot.userID);
                else Puts("[BerriesWanted][ATTACK_HELI_GUNNER_MOUNTED] scientist=" + bot.userID);
                return;
            }

            if (bot.GetMounted() == null && seat.GetMounted() == null && retry < 5)
            {
                seat.AttemptMount(bot);
                timer.Once(0.25f, () => FinishAttackCrewMount(heli, state, seat, bot, pilot, retry + 1));
                return;
            }

            state.Squad.Remove(bot);
            if (!bot.IsDestroyed) bot.Kill();
            PrintWarning("[BerriesWanted][ATTACK_HELI_CREW_MOUNT_FAILED] role=" + (pilot ? "PILOT" : "GUNNER"));
        }

        private object GetWantedAircraftEngineController(BaseVehicle vehicle)
        {
            if (vehicle == null || vehicle.IsDestroyed) return null;
            Type vehicleType = vehicle.GetType();
            while (vehicleType != null)
            {
                FieldInfo engineField = vehicleType.GetField("engineController",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (engineField != null)
                {
                    try { object value = engineField.GetValue(vehicle); if (value != null) return value; }
                    catch { }
                }
                PropertyInfo engineProperty = vehicleType.GetProperty("engineController",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (engineProperty != null && engineProperty.CanRead)
                {
                    try { object value = engineProperty.GetValue(vehicle, null); if (value != null) return value; }
                    catch { }
                }
                vehicleType = vehicleType.BaseType;
            }
            return null;
        }

        private StorageContainer GetWantedAircraftFuelContainer(BaseVehicle vehicle)
        {
            if (vehicle == null || vehicle.IsDestroyed) return null;
            IFuelSystem fuelSystem = null;
            AttackHelicopter attackVehicle = vehicle as AttackHelicopter;
            if (attackVehicle != null)
                fuelSystem = attackVehicle.GetFuelSystem();
            else
            {
                ScrapTransportHelicopter cargo = vehicle as ScrapTransportHelicopter;
                if (cargo != null) fuelSystem = cargo.GetFuelSystem();
            }

            EntityFuelSystem fullFuelSystem = fuelSystem as EntityFuelSystem;
            return fullFuelSystem == null ? null : fullFuelSystem.GetFuelContainer();
        }

        private void StartWantedAircraftEngine(BaseVehicle vehicle, string aircraftName, int retry)
        {
            if (vehicle == null || vehicle.IsDestroyed) return;
            StorageContainer fuelContainer = GetWantedAircraftFuelContainer(vehicle);
            if (fuelContainer == null || fuelContainer.inventory == null)
            {
                if (retry < 8) { timer.Once(0.5f, () => StartWantedAircraftEngine(vehicle, aircraftName, retry + 1)); return; }
                PrintWarning("[BerriesWanted][" + aircraftName + "_ENGINE_FUEL_NOT_READY] fuel container did not initialize.");
                return;
            }

            int fuelAmount = 0;
            if (fuelContainer.inventory.itemList != null)
                foreach (Item item in fuelContainer.inventory.itemList)
                    if (item != null && item.info != null && item.info.shortname == "lowgradefuel") fuelAmount += item.amount;
            if (fuelAmount < 100)
            {
                Item fuel = ItemManager.CreateByName("lowgradefuel", 250 - fuelAmount);
                if (fuel != null && !fuel.MoveToContainer(fuelContainer.inventory)) fuel.Remove();
                fuelContainer.inventory.MarkDirty();
            }

            object engineController = GetWantedAircraftEngineController(vehicle);
            if (engineController == null)
            {
                if (retry < 8) { timer.Once(0.5f, () => StartWantedAircraftEngine(vehicle, aircraftName, retry + 1)); return; }
                PrintWarning("[BerriesWanted][" + aircraftName + "_ENGINE_CONTROLLER_MISSING] engineController did not initialize.");
                return;
            }

            bool invoked = false;
            MethodInfo startMethod = engineController.GetType().GetMethod("StartEngine",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
            if (startMethod != null)
            {
                try { startMethod.Invoke(engineController, null); invoked = true; }
                catch (Exception ex) { PrintWarning("[BerriesWanted][" + aircraftName + "_ENGINE_START_METHOD] " + ex.GetType().Name); }
            }
            MethodInfo finishMethod = engineController.GetType().GetMethod("FinishStartingEngine",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
            if (finishMethod != null)
            {
                try { finishMethod.Invoke(engineController, null); invoked = true; }
                catch (Exception ex) { PrintWarning("[BerriesWanted][" + aircraftName + "_ENGINE_FINISH_METHOD] " + ex.GetType().Name); }
            }
            if (!invoked)
            {
                if (retry < 8) { timer.Once(0.5f, () => StartWantedAircraftEngine(vehicle, aircraftName, retry + 1)); return; }
                PrintWarning("[BerriesWanted][" + aircraftName + "_ENGINE_METHOD_MISSING] no compatible start method found.");
                return;
            }

            vehicle.SendNetworkUpdateImmediate();
            Puts("[BerriesWanted][" + aircraftName + "_ENGINE_START_REQUEST] controller=" +
                engineController.GetType().Name + " fuel=" + fuelAmount.ToString());
            if (retry == 0)
            {
                timer.Once(1.0f, () =>
                {
                    if (vehicle == null || vehicle.IsDestroyed) return;
                    object lateController = GetWantedAircraftEngineController(vehicle);
                    if (lateController == null) return;
                    MethodInfo lateFinish = lateController.GetType().GetMethod("FinishStartingEngine",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                    if (lateFinish != null)
                    {
                        try { lateFinish.Invoke(lateController, null); vehicle.SendNetworkUpdateImmediate(); }
                        catch { }
                    }
                });
            }
        }

        private void SpawnWantedAttackHeli(WantedState state, BasePlayer target, bool allowReinforcement = false)
        {
            if (state == null || target == null || !target.IsConnected ||
                state.Stars < 4 || (HasWantedAttackHeli(state) && (!allowReinforcement || state.AttackHelis.Count >= 2)) ||
                GetTotalWantedEntityCount() + 3 > MaxWantedEntities ||
                state.Squad.Count + 3 > MaxWantedEntitiesPerPlayer) return;

            Vector3 spawn = GetAirSpawnPosition(target, 68f, UnityEngine.Random.Range(115f, 165f));
            Quaternion rotation = Quaternion.LookRotation(
                new Vector3(target.transform.position.x - spawn.x, 0f, target.transform.position.z - spawn.z).normalized);
            BaseEntity created = GameManager.server.CreateEntity(AttackHeliPrefab, spawn, rotation, true);
            AttackHelicopter attackVehicle = created as AttackHelicopter;
            BaseVehicle vehicle = attackVehicle as BaseVehicle;
            if (attackVehicle == null || vehicle == null)
            {
                if (created != null && !created.IsDestroyed) created.Kill();
                PrintError("[BerriesWanted][ATTACK_HELI_CREATE_FAILED] The attack helicopter prefab did not create an AttackHelicopter.");
                return;
            }

            attackVehicle.enableSaving = false;
            attackVehicle.Spawn();
            attackVehicle.InitializeHealth(1800f, 1800f);
            attackVehicle.liftFraction = 1f;
            attackVehicle.SendNetworkUpdateImmediate();
            timer.Once(0.25f, () => StartWantedAircraftEngine(attackVehicle, "ATTACK_HELI", 0));
            state.Squad.Add(vehicle);

            WantedAttackHeli record = new WantedAttackHeli
            {
                Entity = vehicle,
                Vehicle = vehicle,
                Target = target,
                NextRocketAt = Time.realtimeSinceStartup + 20f,
                LastTargetPosition = target.transform.position,
                LastTargetSampleAt = Time.realtimeSinceStartup
            };
            state.AttackHelis.Add(record);

            timer.Once(1.25f, () =>
            {
                if (vehicle == null || vehicle.IsDestroyed || target == null || !target.IsConnected) return;
                List<WantedCrewSeat> seats = GetWantedCrewSeats(vehicle, 2);
                if (seats.Count < 2)
                {
                    PrintError("[BerriesWanted][ATTACK_HELI_SEATS_FAILED] Need one driver and one passenger seat; heli removed.");
                    state.AttackHelis.Remove(record);
                    state.Squad.Remove(vehicle);
                    vehicle.Kill();
                    return;
                }

                for (int i = 0; i < 2; i++)
                {
                    WantedCrewSeat seatInfo = seats[i];
                    Vector3 seatPosition = seatInfo.Mount.transform.position + Vector3.up * 0.15f;
                    HumanNPC bot = CreateAirScientist(state, target, seatPosition, 250f, false);
                    if (bot == null)
                    {
                        PrintError("[BerriesWanted][ATTACK_HELI_CREW_CREATE_FAILED] role=" + (seatInfo.IsDriver ? "PILOT" : "GUNNER"));
                        continue;
                    }
                    if (seatInfo.IsDriver) record.Pilot = bot;
                    else record.Gunner = bot;
                    seatInfo.Mount.AttemptMount(bot);
                    timer.Once(0.2f, () => FinishAttackCrewMount(record, state, seatInfo.Mount, bot, seatInfo.IsDriver, 0));
                }

                timer.Once(1.7f, () =>
                {
                    if (vehicle == null || vehicle.IsDestroyed || !state.AttackHelis.Contains(record)) return;
                    int mountedCrew = 0;
                    foreach (HumanNPC crewBot in record.Crew)
                        if (crewBot != null && !crewBot.IsDestroyed && !crewBot.IsDead() && crewBot.GetMounted() != null)
                            mountedCrew++;

                    if (mountedCrew == 2)
                    {
                        record.CrewVerified = true;
                        Puts("[BerriesWanted][ATTACK_HELI_CREW_VERIFIED] crew=2/2 pilot=mounted gunner=mounted");
                        return;
                    }

                    PrintError("[BerriesWanted][ATTACK_HELI_CREW_INCOMPLETE] mounted=" + mountedCrew +
                        "/2; cancelling aircraft instead of leaving an incomplete crew.");
                    foreach (HumanNPC crewBot in record.Crew.ToArray())
                    {
                        if (crewBot != null)
                        {
                            state.Squad.Remove(crewBot);
                            if (!crewBot.IsDestroyed) crewBot.Kill();
                        }
                    }
                    state.Squad.Remove(vehicle);
                    state.AttackHelis.Remove(record);
                    if (!vehicle.IsDestroyed) vehicle.Kill();
                });

                Puts("[BerriesWanted][ATTACK_HELI_SPAWNED] id=" + (vehicle.net == null ? "?" : vehicle.net.ID.ToString()) +
                    " spawn=" + vehicle.transform.position + " heightAboveTarget=" +
                    (vehicle.transform.position.y - target.transform.position.y).ToString("0"));
            });
        }

        

        

        

        private bool TryGetNearestOilRig(Vector3 from, out Vector3 position, out string monumentName)
        {
            position = Vector3.zero;
            monumentName = string.Empty;
            float best = float.MaxValue;
            MonumentInfo[] monuments = UnityEngine.Object.FindObjectsOfType<MonumentInfo>();
            for (int i = 0; monuments != null && i < monuments.Length; i++)
            {
                MonumentInfo monument = monuments[i];
                if (monument == null) continue;
                string name = (monument.name ?? string.Empty).ToLowerInvariant();
                if (!name.Contains("oilrig") && !name.Contains("oil_rig") && !name.Contains("offshore")) continue;
                float distance = GetHorizontalDistance(from, monument.transform.position);
                if (distance >= best) continue;
                best = distance;
                position = monument.transform.position;
                monumentName = monument.name;
            }
            return best < float.MaxValue;
        }

        private void SpawnWantedCargoHeli(WantedState state, BasePlayer target)
        {
            if (state == null || target == null || !target.IsConnected ||
                state.Stars < 6 || HasWantedCargoHeli(state) ||
                GetTotalWantedEntityCount() + 9 > MaxWantedEntities ||
                state.Squad.Count + 9 > MaxWantedEntitiesPerPlayer) return;

            Vector3 spawn = GetAirSpawnPosition(target, 76f, UnityEngine.Random.Range(145f, 190f));
            Vector3 towardTarget = target.transform.position - spawn;
            towardTarget.y = 0f;
            if (towardTarget.sqrMagnitude < 0.01f) towardTarget = Vector3.forward;
            Quaternion rotation = Quaternion.LookRotation(towardTarget.normalized);

            BaseEntity created = GameManager.server.CreateEntity(CargoHeliPrefab, spawn, rotation, true);
            ScrapTransportHelicopter cargo = created as ScrapTransportHelicopter;
            if (cargo == null)
            {
                if (created != null && !created.IsDestroyed) created.Kill();
                PrintError("[BerriesWanted][COW_CREATE_FAILED] ScrapTransportHelicopter prefab did not create the expected entity.");
                return;
            }

            cargo.enableSaving = false;
            cargo.Spawn();
            cargo.InitializeHealth(2200f, 2200f);
            cargo.liftFraction = 1f;
            cargo.torqueScale = new Vector3(8000f, 8000f, 4000f);
            timer.Once(0.25f, () => StartWantedAircraftEngine(cargo, "COW", 0));

            Rigidbody body = cargo.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.isKinematic = false;
                body.useGravity = false;
                body.drag = 0.45f;
                body.angularDrag = 1.4f;
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }

            WantedCargoHeli record = new WantedCargoHeli
            {
                Controller = cargo,
                Vehicle = cargo,
                Target = target,
                State = 0,
                LastTargetPosition = target.transform.position,
                LastTargetSampleAt = Time.realtimeSinceStartup,
            };
            state.CargoHelis.Add(record);
            state.Squad.Add(cargo);

            timer.Once(1.0f, () =>
            {
                if (cargo == null || cargo.IsDestroyed || target == null || !target.IsConnected) return;

                List<WantedCrewSeat> seats = GetWantedCrewSeats(cargo, 2);
                WantedCrewSeat pilotSeat = null;
                WantedCrewSeat gunnerSeat = null;
                foreach (WantedCrewSeat seatInfo in seats)
                {
                    if (seatInfo == null || seatInfo.Mount == null) continue;
                    if (seatInfo.IsDriver && pilotSeat == null) pilotSeat = seatInfo;
                    else if (!seatInfo.IsDriver && gunnerSeat == null) gunnerSeat = seatInfo;
                }

                if (pilotSeat == null || gunnerSeat == null)
                {
                    PrintError("[BerriesWanted][COW_SEATS_FAILED] Need one native driver seat and one passenger seat; removing incomplete Cow.");
                    state.CargoHelis.Remove(record);
                    state.Squad.Remove(cargo);
                    cargo.Kill();
                    return;
                }

                record.Pilot = CreateAirScientist(state, target, pilotSeat.Mount.transform.position, 300f, false);
                record.Gunner = CreateAirScientist(state, target, gunnerSeat.Mount.transform.position, 260f, false);

                if (record.Pilot != null)
                {
                    record.Crew.Add(record.Pilot);
                    pilotSeat.Mount.AttemptMount(record.Pilot);
                    timer.Once(0.2f, () => FinishCargoHeliSeatMount(record, pilotSeat.Mount, record.Pilot, true, 0));
                }
                if (record.Gunner != null)
                {
                    record.Crew.Add(record.Gunner);
                    gunnerSeat.Mount.AttemptMount(record.Gunner);
                    timer.Once(0.2f, () => FinishCargoHeliSeatMount(record, gunnerSeat.Mount, record.Gunner, false, 0));
                }

                // Scrap Transport Helicopter has an open cargo bay behind the two cockpit seats.
                // Six soldiers are parented to stable floor positions so they cannot fall through it.
                Vector3[] deckOffsets =
                {
                    new Vector3(-1.0f, 0.45f, -1.8f), new Vector3(1.0f, 0.45f, -1.8f),
                    new Vector3(-1.0f, 0.45f, -3.2f), new Vector3(1.0f, 0.45f, -3.2f),
                    new Vector3(-1.0f, 0.45f, -4.6f), new Vector3(1.0f, 0.45f, -4.6f)
                };

                for (int i = 0; i < deckOffsets.Length; i++)
                {
                    Vector3 deckPosition = cargo.transform.TransformPoint(deckOffsets[i]);
                    HumanNPC bot = CreateAirScientist(state, target, deckPosition, 240f, false);
                    if (bot == null) continue;

                    DisableAirNpcNavigation(bot, true);
                    foreach (Renderer part in bot.GetComponentsInChildren<Renderer>(true))
                        if (part != null) part.enabled = false;
                    bot.SetParent(cargo);
                    bot.transform.localPosition = deckOffsets[i];
                    bot.transform.localRotation = Quaternion.identity;
                    bot.SendNetworkUpdateImmediate();
                    record.DeckCrew.Add(bot);
                    record.Crew.Add(bot);
                }

                if (record.DeckCrew.Count != 6 || record.Pilot == null || record.Gunner == null)
                {
                    PrintError("[BerriesWanted][COW_CREW_SPAWN_INCOMPLETE] pilot=" +
                        (record.Pilot != null) + " gunner=" + (record.Gunner != null) +
                        " deck=" + record.DeckCrew.Count + "/6; cancelling incomplete Cow.");
                    foreach (HumanNPC bot in record.Crew.ToArray())
                    {
                        if (bot != null)
                        {
                            state.Squad.Remove(bot);
                            if (!bot.IsDestroyed) bot.Kill();
                        }
                    }
                    state.CargoHelis.Remove(record);
                    state.Squad.Remove(cargo);
                    if (!cargo.IsDestroyed) cargo.Kill();
                    return;
                }
                Puts("[BerriesWanted][COW_SPAWNED] id=" +
                    (cargo.net == null ? "?" : cargo.net.ID.ToString()) +
                    " spawn=" + cargo.transform.position +
                    " crewSeats=2/2 deck=" + record.DeckCrew.Count + "/6");

                timer.Once(1.8f, () =>
                {
                    if (cargo == null || cargo.IsDestroyed || !state.CargoHelis.Contains(record)) return;
                    bool pilotMounted = record.Pilot != null && !record.Pilot.IsDestroyed && record.Pilot.GetMounted() == pilotSeat.Mount;
                    bool gunnerMounted = record.Gunner != null && !record.Gunner.IsDestroyed && record.Gunner.GetMounted() == gunnerSeat.Mount;
                    if (pilotMounted && gunnerMounted)
                        record.CrewVerified = true;
                    if (!pilotMounted || !gunnerMounted)
                    {
                        PrintError("[BerriesWanted][COW_CREW_INCOMPLETE] pilot=" + pilotMounted + " gunner=" + gunnerMounted +
                            "; Cow removed rather than flying with an invalid crew.");
                        foreach (HumanNPC bot in record.Crew.ToArray())
                        {
                            if (bot != null)
                            {
                                state.Squad.Remove(bot);
                                if (!bot.IsDestroyed) bot.Kill();
                            }
                        }
                        state.CargoHelis.Remove(record);
                        state.Squad.Remove(cargo);
                        if (!cargo.IsDestroyed) cargo.Kill();
                    }
                });
            });
        }

        private void FinishCargoHeliSeatMount(WantedCargoHeli record, BaseMountable seat, HumanNPC bot, bool pilot, int retry)
        {
            if (record == null || seat == null || bot == null || bot.IsDestroyed) return;
            if (bot.GetMounted() == seat)
            {
                DisableAirNpcNavigation(bot, pilot);
                if (!record.Crew.Contains(bot)) record.Crew.Add(bot);
                Puts("[BerriesWanted][COW_SEAT_OK] role=" + (pilot ? "PILOT" : "GUNNER"));
                return;
            }
            if (bot.GetMounted() == null && seat.GetMounted() == null && retry < 5)
            {
                seat.AttemptMount(bot);
                timer.Once(0.25f, () => FinishCargoHeliSeatMount(record, seat, bot, pilot, retry + 1));
                return;
            }
            if (!bot.IsDestroyed) bot.Kill();
            PrintWarning("[BerriesWanted][COW_SEAT_FAILED] role=" + (pilot ? "PILOT" : "GUNNER"));
        }

        private void LaunchAttackHeliRocket(WantedAttackHeli heli, int salvoIndex)
        {
            if (heli == null || heli.Vehicle == null || heli.Vehicle.IsDestroyed ||
                heli.Target == null || !heli.Target.IsConnected) return;

            HumanNPC gunner = heli.Gunner;
            if (gunner == null || gunner.IsDestroyed || gunner.IsDead()) return;

            bool incendiary = UnityEngine.Random.Range(0, 100) < 10;
            string prefab = incendiary ? RocketFirePrefab : RocketHvPrefab;

            Vector3 sideOffset = heli.Vehicle.transform.right * (salvoIndex % 2 == 0 ? -1.45f : 1.45f);
            Vector3 source = heli.Vehicle.transform.position + heli.Vehicle.transform.up * 1.2f + sideOffset;
            Vector3 predicted = heli.Target.transform.position + Vector3.up * 1.0f +
                Vector3.ClampMagnitude(heli.TargetVelocity, 32f) * 1.65f;
            Vector3 delta = predicted - source;
            if (delta.sqrMagnitude < 0.01f) delta = heli.Vehicle.transform.forward * 100f;
            Vector3 direction = delta.normalized;

            BaseEntity rocket = GameManager.server.CreateEntity(prefab, source, Quaternion.LookRotation(direction), true);
            if (rocket == null)
            {
                Puts("[BerriesWanted][ATTACK_HELI_ROCKET_CREATE_FAILED] prefab=" + prefab);
                return;
            }

            ServerProjectile projectile = rocket.GetComponent<ServerProjectile>();
            if (projectile == null)
            {
                rocket.Kill();
                PrintWarning("[BerriesWanted][ATTACK_HELI_ROCKET_NO_SERVER_PROJECTILE] prefab=" + prefab);
                return;
            }

            projectile.gravityModifier = 0.035f;
            projectile.speed = Mathf.Max(projectile.speed, 34f);
            Rigidbody body = heli.Vehicle.GetComponent<Rigidbody>();
            Vector3 inheritedVelocity = body == null ? Vector3.zero : body.velocity;
            rocket.OwnerID = 1337UL;
            projectile.InitializeVelocity(direction * projectile.speed + inheritedVelocity);
            rocket.Spawn();

            Puts("[BerriesWanted][ATTACK_HELI_ROCKET] type=" + (incendiary ? "INCENDIARY" : "HV") +
                " chance=10/90 salvo=" + (salvoIndex + 1) +
                " direction=" + direction + " speed=" + projectile.speed.ToString("0"));
        }

        private bool HasWantedLineOfSight(HumanNPC bot, BasePlayer target)
        {
            if (bot == null || bot.IsDestroyed || bot.IsDead() || target == null || !target.IsConnected) return false;
            Vector3 source = bot.eyes.position + Vector3.up * 0.05f;
            Vector3 destination = target.eyes.position;
            Vector3 delta = destination - source;
            float distance = delta.magnitude;
            if (distance <= 0.1f) return true;

            int mask = LayerMask.GetMask("Player (Server)", "World", "Terrain", "Construction", "Deployed");
            RaycastHit hit;
            if (!Physics.Raycast(source, delta / distance, out hit, distance + 0.15f, mask, QueryTriggerInteraction.Ignore))
                return true;

            BasePlayer hitPlayer = hit.collider == null ? null : hit.collider.GetComponentInParent<BasePlayer>();
            return hitPlayer == target;
        }

        private bool HasVisibleWantedResponders(WantedState state, BasePlayer target, float radius)
        {
            if (state == null || target == null || !target.IsConnected) return false;
            foreach (BaseEntity entity in state.Squad)
            {
                HumanNPC bot = entity as HumanNPC;
                if (bot == null || bot.IsDestroyed || bot.IsDead() ||
                    _wantedSniperUserIds.Contains(bot.userID) || bot.HasParent() || bot.GetMounted() != null)
                    continue;
                if (GetHorizontalDistance(bot.transform.position, target.transform.position) > radius) continue;
                if (HasWantedLineOfSight(bot, target)) return true;
            }
            return false;
        }

        private void SteerWantedHelicopter(BaseEntity helicopter, Vector3 desiredPosition, float desiredAltitude, float maxSpeed)
        {
            if (helicopter == null || helicopter.IsDestroyed) return;
            Rigidbody body = helicopter.GetComponent<Rigidbody>();
            if (body == null) return;

            body.isKinematic = false;
            // The plugin supplies a controlled rotor lift/altitude loop while the engine controller
            // keeps the vehicle's native rotor and engine audio running.
            body.useGravity = false;
            body.drag = 0.45f;
            body.angularDrag = 1.35f;

            Vector3 horizontalOffset = desiredPosition - helicopter.transform.position;
            horizontalOffset.y = 0f;
            float distance = horizontalOffset.magnitude;
            Vector3 direction = distance > 1f
                ? horizontalOffset / distance
                : new Vector3(helicopter.transform.forward.x, 0f, helicopter.transform.forward.z).normalized;
            if (direction.sqrMagnitude < 0.001f) direction = Vector3.forward;

            float horizontalSpeed = Mathf.Clamp(distance * 0.42f, 0f, Mathf.Max(0f, maxSpeed));
            Vector3 horizontalVelocity = direction * horizontalSpeed;

            float altitudeError = desiredAltitude - helicopter.transform.position.y;
            float verticalSpeed = Mathf.Clamp(altitudeError * 0.42f, -7.5f, 7.5f);
            if (Mathf.Abs(altitudeError) < 0.45f) verticalSpeed = 0f;

            // Hold vertical velocity directly so native lift/drag cannot gradually pull the heli down.
            // Horizontal velocity stays smoothed to avoid robotic side-to-side corrections.
            body.velocity = new Vector3(
                Mathf.Lerp(body.velocity.x, horizontalVelocity.x, 0.16f),
                verticalSpeed,
                Mathf.Lerp(body.velocity.z, horizontalVelocity.z, 0.16f));

            Vector3 currentForward = new Vector3(helicopter.transform.forward.x, 0f, helicopter.transform.forward.z).normalized;
            float turnAngle = currentForward.sqrMagnitude < 0.001f ? 0f : Vector3.SignedAngle(currentForward, direction, Vector3.up);
            float bankAngle = Mathf.Clamp(-turnAngle * 0.22f, -18f, 18f);
            Vector3 bankedUp = Quaternion.AngleAxis(bankAngle, direction) * Vector3.up;
            Vector3 pitchForward = (direction + Vector3.up * Mathf.Clamp(verticalSpeed * 0.025f, -0.16f, 0.16f)).normalized;
            Quaternion desiredRotation = Quaternion.LookRotation(pitchForward, bankedUp);
            body.MoveRotation(Quaternion.Slerp(body.rotation, desiredRotation, 0.075f));
            helicopter.SendNetworkUpdate();
        }

        private void BeginWantedAircraftCrash(BaseEntity aircraft, string reason)
        {
            if (aircraft == null || aircraft.IsDestroyed) return;
            BaseVehicle vehicle = aircraft as BaseVehicle;
            object engineController = null;
            if (vehicle != null)
            {
                // BaseVehicle does not expose engineController in every Rust build.
                // Read it from the concrete runtime vehicle type to keep this shared crash
                // handler compatible with AttackHelicopter and ScrapTransportHelicopter.
                Type vehicleType = vehicle.GetType();
                while (vehicleType != null && engineController == null)
                {
                    FieldInfo engineField = vehicleType.GetField("engineController",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    if (engineField != null)
                    {
                        try { engineController = engineField.GetValue(vehicle); } catch { }
                    }

                    if (engineController == null)
                    {
                        PropertyInfo engineProperty = vehicleType.GetProperty("engineController",
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                        if (engineProperty != null && engineProperty.CanRead)
                        {
                            try { engineController = engineProperty.GetValue(vehicle, null); } catch { }
                        }
                    }

                    vehicleType = vehicleType.BaseType;
                }
            }

            if (engineController != null)
            {
                string[] stopNames = { "StopEngine", "FinishStoppingEngine", "Shutdown", "Stop" };
                foreach (string methodName in stopNames)
                {
                    MethodInfo method = engineController.GetType().GetMethod(methodName,
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                        null, Type.EmptyTypes, null);
                    if (method == null) continue;
                    try { method.Invoke(engineController, null); } catch { }
                    break;
                }
            }

            Rigidbody body = aircraft.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.isKinematic = false;
                body.useGravity = true;
                body.drag = 0.025f;
                body.angularDrag = 0.25f;
                body.velocity += Vector3.down * 2.5f;
                body.angularVelocity += new Vector3(0.55f, 0.1f, -0.4f);
            }
            Puts("[BerriesWanted][" + reason + "] pilot lost; aircraft is falling toward the ground.");
        }

        private bool WantedAircraftCrashImpact(BaseEntity aircraft, float crashStartedAt, float now)
        {
            if (aircraft == null || aircraft.IsDestroyed) return true;
            Rigidbody body = aircraft.GetComponent<Rigidbody>();
            if (body == null) return now - crashStartedAt >= 2f;

            Vector3 position = aircraft.transform.position;
            float terrain = TerrainMeta.HeightMap.GetHeight(position);
            float water = TerrainMeta.WaterMap.GetHeight(position);
            float surface = water > terrain + 0.5f ? water : terrain;
            int mask = LayerMask.GetMask("World", "Terrain", "Construction", "Deployed", "Water");
            RaycastHit hit;
            bool surfaceHit = Physics.Raycast(position + Vector3.up * 1.5f, Vector3.down,
                out hit, 10f, mask, QueryTriggerInteraction.Ignore);
            bool closeToSurface = surfaceHit && hit.distance <= 3.1f;
            closeToSurface = closeToSurface || position.y <= surface + 2.1f;
            bool falling = body.velocity.y <= -1.2f;
            return (closeToSurface && falling) || now - crashStartedAt >= 18f;
        }

        private void ExplodeWantedAircraft(WantedState state, BaseEntity aircraft, List<HumanNPC> crew, string reason)
        {
            if (aircraft == null || aircraft.IsDestroyed) return;
            Vector3 position = aircraft.transform.position + Vector3.up * 2f;
            Effect.server.Run("assets/prefabs/ammo/rocket/rocket_explosion.prefab", position);

            if (crew != null)
            {
                foreach (HumanNPC bot in crew.ToArray())
                {
                    if (bot != null)
                    {
                        if (state != null) state.Squad.Remove(bot);
                        if (!bot.IsDestroyed) bot.Kill();
                    }
                }
                crew.Clear();
            }

            if (state != null) state.Squad.Remove(aircraft);
            BaseVehicle vehicle = aircraft as BaseVehicle;
            if (vehicle != null) ClearWantedVehicleContents(vehicle);
            aircraft.Kill();
            Puts("[BerriesWanted][" + reason + "] explosion=done crew=eliminated");
        }

        private void FireCargoDeckShot(HumanNPC bot, BasePlayer target, float damage)
        {
            if (bot == null || bot.IsDestroyed || bot.IsDead() ||
                target == null || !target.IsConnected || !HasWantedLineOfSight(bot, target))
                return;

            Item heldItem = bot.GetActiveItem();
            BaseProjectile weapon = heldItem == null ? null : heldItem.GetHeldEntity() as BaseProjectile;
            if (weapon == null || weapon.primaryMagazine == null || weapon.primaryMagazine.ammoType == null)
                return;

            ItemModProjectile projectileMod = weapon.primaryMagazine.ammoType.GetComponent<ItemModProjectile>();
            if (projectileMod == null || projectileMod.projectileObject == null) return;
            if (weapon.primaryMagazine.contents <= 0)
                weapon.primaryMagazine.contents = weapon.primaryMagazine.capacity;

            Vector3 source = weapon.MuzzlePoint != null
                ? weapon.MuzzlePoint.position
                : bot.eyes.position + Vector3.up * 0.05f;
            Vector3 targetPoint = target.eyes.position;
            Vector3 direction = (targetPoint - source).normalized;
            if (direction.sqrMagnitude < 0.001f) return;
            direction = Quaternion.Euler(UnityEngine.Random.Range(-1.2f, 1.2f),
                UnityEngine.Random.Range(-1.2f, 1.2f), 0f) * direction;

            int mask = LayerMask.GetMask("Player (Server)", "World", "Terrain", "Construction", "Deployed");
            RaycastHit hit;
            bool collided = Physics.SphereCast(source, 0.015f, direction, out hit,
                180f, mask, QueryTriggerInteraction.Ignore);
            BaseCombatEntity hitEntity = collided && hit.collider != null
                ? hit.collider.GetComponentInParent<BaseCombatEntity>()
                : null;
            bool hitTarget = hitEntity == target;

            weapon.primaryMagazine.contents = Mathf.Max(0, weapon.primaryMagazine.contents - 1);
            weapon.SendNetworkUpdateImmediate();

            if (weapon.attackFX != null && !string.IsNullOrEmpty(weapon.attackFX.resourcePath))
                Effect.server.Run(weapon.attackFX.resourcePath, weapon, StringPool.Get(weapon.handBone),
                    Vector3.zero, Vector3.forward, null, false);

            Vector3 velocity = direction * (projectileMod.projectileVelocity * weapon.projectileVelocityScale);
            Effect tracer = new Effect();
            tracer.Init(Effect.Type.Projectile, source, velocity.normalized);
            tracer.scale = velocity.magnitude;
            tracer.pooledString = projectileMod.projectileObject.resourcePath;
            tracer.number = UnityEngine.Random.Range(0, int.MaxValue);
            EffectNetwork.Send(tracer);

            if (!hitTarget) return;
            GameObject weaponPrefabObject = GameManager.server.FindPrefab(StringPool.Get(weapon.prefabID));
            AttackEntity weaponPrefab = weaponPrefabObject == null
                ? (AttackEntity)weapon
                : weaponPrefabObject.GetComponent<AttackEntity>();
            HitInfo hitInfo = new HitInfo(bot, target, Rust.DamageType.Bullet, damage, hit.point)
            {
                DidHit = true,
                HitEntity = target,
                PointStart = source,
                PointEnd = hit.point,
                HitPositionWorld = hit.point,
                HitNormalWorld = hit.normal,
                WeaponPrefab = weaponPrefab,
                Weapon = weapon,
                HitMaterial = StringPool.Get("Flesh")
            };
            target.OnAttacked(hitInfo);
            Effect.server.ImpactEffect(hitInfo);
            Puts("[BerriesWanted][COW_DECK_SHOT] npc=" +
                (bot.net == null ? "?" : bot.net.ID.ToString()) +
                " hit=" + target.userID + " damage=" + damage.ToString("0"));
        }

        private void LaunchAttackHeliRocketSalvo(WantedAttackHeli heli, int rocketCount, int rocketIndex)
        {
            if (heli == null || heli.Vehicle == null || heli.Vehicle.IsDestroyed ||
                heli.Target == null || !heli.Target.IsConnected || rocketIndex >= rocketCount) return;
            LaunchAttackHeliRocket(heli, rocketIndex);
            int nextIndex = rocketIndex + 1;
            if (nextIndex < rocketCount)
                timer.Once(0.35f, () => LaunchAttackHeliRocketSalvo(heli, rocketCount, nextIndex));
        }

        private void FaceWantedAttackHeliTarget(BaseVehicle vehicle, Vector3 targetPosition)
        {
            if (vehicle == null || vehicle.IsDestroyed) return;
            Vector3 towardTarget = targetPosition - vehicle.transform.position;
            towardTarget.y = 0f;
            if (towardTarget.sqrMagnitude < 0.01f) return;
            float targetYaw = Quaternion.LookRotation(towardTarget.normalized, Vector3.up).eulerAngles.y;
            Vector3 currentEuler = vehicle.transform.rotation.eulerAngles;
            Quaternion desired = Quaternion.Euler(currentEuler.x, targetYaw, currentEuler.z);
            Rigidbody body = vehicle.GetComponent<Rigidbody>();
            if (body != null) body.MoveRotation(Quaternion.Slerp(body.rotation, desired, 0.28f));
            else vehicle.transform.rotation = Quaternion.Slerp(vehicle.transform.rotation, desired, 0.28f);
            vehicle.SendNetworkUpdate();
        }

                private void TickAttackHelicopter(WantedAttackHeli heli, float now)
        {
            if (heli == null || heli.Entity == null || heli.Entity.IsDestroyed ||
                heli.Vehicle == null || heli.Vehicle.IsDestroyed) return;
            if (heli.CrewVerified && !heli.Crashing && (heli.Pilot == null || heli.Pilot.IsDestroyed || heli.Pilot.IsDead()))
            {
                heli.Crashing = true;
                heli.CrashStartedAt = now;
                BeginWantedAircraftCrash(heli.Entity, "ATTACK_HELI_PILOT_DEAD");
            }
            if (heli.Crashing)
            {
                if (WantedAircraftCrashImpact(heli.Entity, heli.CrashStartedAt, now))
                {
                    WantedState state = heli.Target == null ? null : GetSt(heli.Target.userID);
                    ExplodeWantedAircraft(state, heli.Entity, heli.Crew, "ATTACK_HELI_CRASH_IMPACT");
                    if (state != null) state.AttackHelis.Remove(heli);
                }
                return;
            }
            if (heli.Target == null || !heli.Target.IsConnected) return;

            Vector3 targetPosition = heli.Target.transform.position;
            float sampleDelta = Mathf.Max(0.1f, now - heli.LastTargetSampleAt);
            if (heli.LastTargetSampleAt > 0f)
                heli.TargetVelocity = Vector3.ClampMagnitude((targetPosition - heli.LastTargetPosition) / sampleDelta, 42f);
            heli.LastTargetPosition = targetPosition;
            heli.LastTargetSampleAt = now;

            Vector3 travelDirection = heli.TargetVelocity.sqrMagnitude > 4f
                ? new Vector3(heli.TargetVelocity.x, 0f, heli.TargetVelocity.z).normalized
                : new Vector3(heli.Target.transform.forward.x, 0f, heli.Target.transform.forward.z).normalized;
            if (travelDirection.sqrMagnitude < 0.01f) travelDirection = Vector3.forward;
            Vector3 followPoint = targetPosition - travelDirection * 72f;
            float terrain = TerrainMeta.HeightMap.GetHeight(followPoint);
            float water = TerrainMeta.WaterMap.GetHeight(followPoint);
            float surface = water > terrain + 1f ? water : terrain;
            float altitude = Mathf.Max(targetPosition.y + 66f, surface + 70f);

            SteerWantedHelicopter(heli.Vehicle, followPoint, altitude, 30f);
            FaceWantedAttackHeliTarget(heli.Vehicle, targetPosition);
            if (now >= heli.NextRocketAt)
            {
                heli.NextRocketAt = now + 20f;
                int rocketCount = UnityEngine.Random.Range(7, 10);
                LaunchAttackHeliRocketSalvo(heli, rocketCount, 0);
                Puts("[BerriesWanted][ATTACK_HELI_SALVO_START] rockets=" + rocketCount);
            }
        }

                private void ReleaseCargoHeliDeckCrew(WantedState state, WantedCargoHeli record)
        {
            if (state == null || record == null || record.Controller == null || record.Controller.IsDestroyed) return;
            BaseEntity heli = record.Controller;
            Rigidbody heliBody = heli.GetComponent<Rigidbody>();
            Vector3 inheritedVelocity = heliBody == null ? Vector3.zero : heliBody.velocity;
            int released = 0;
            for (int i = 0; i < record.DeckCrew.Count; i++)
            {
                HumanNPC bot = record.DeckCrew[i];
                if (bot == null || bot.IsDestroyed || bot.IsDead()) continue;
                record.Crew.Remove(bot);
                bot.SetParent(null);

                float side = i % 2 == 0 ? -1f : 1f;
                float row = i / 2;
                Vector3 dropPosition = heli.transform.position
                    - heli.transform.forward * (2.0f + row * 1.25f)
                    + heli.transform.right * side * 1.2f
                    + Vector3.up * 0.25f;
                bot.transform.position = dropPosition;
                bot.transform.rotation = Quaternion.LookRotation(-heli.transform.forward, Vector3.up);
                foreach (Renderer part in bot.GetComponentsInChildren<Renderer>(true))
                    if (part != null) part.enabled = true;

                Rigidbody body = bot.GetComponent<Rigidbody>();
                if (body != null)
                {
                    body.isKinematic = false;
                    body.useGravity = true;
                    body.drag = 0.15f;
                    body.angularDrag = 1.5f;
                    body.velocity = new Vector3(inheritedVelocity.x * 0.25f, -1.25f, inheritedVelocity.z * 0.25f);
                    body.angularVelocity = Vector3.zero;
                }

                WantedParachutist jumper = PrepareWantedParachutist(state, bot, record.Target);
                if (jumper != null)
                {
                    jumper.DeployAt = Time.realtimeSinceStartup + 1f;
                    released++;
                }
                bot.SendNetworkUpdateImmediate();
            }
            record.DeckCrew.Clear();
            Puts("[BerriesWanted][COW_DECK_JUMP] released=" + released + "/6 deployDelay=1s");
        }

        private void FinishCargoHeliAtOilRig(WantedState state, WantedCargoHeli record)
        {
            if (state == null || record == null || record.Controller == null || record.Controller.IsDestroyed) return;
            BaseEntity heli = record.Controller;
            Vector3 position = heli.transform.position + Vector3.up * 2f;
            Effect.server.Run("assets/prefabs/ammo/rocket/rocket_explosion.prefab", position);

            foreach (HumanNPC bot in record.Crew.ToArray())
            {
                if (bot != null)
                {
                    state.Squad.Remove(bot);
                    if (!bot.IsDestroyed) bot.Kill();
                }
            }

            state.Squad.Remove(heli);
            state.CargoHelis.Remove(record);
            BaseVehicle vehicle = heli as BaseVehicle;
            if (vehicle != null) ClearWantedVehicleContents(vehicle);
            heli.Kill();
            Puts("[BerriesWanted][COW_OILRIG_EXPLOSION] aircraft exploded at nearest oil rig; seated crew eliminated.");
        }

                private WantedParachutist PrepareWantedParachutist(WantedState state, HumanNPC bot, BasePlayer target)
        {
            if (state == null || bot == null || bot.IsDestroyed || bot.inventory == null) return null;
            ItemContainer wear = bot.inventory.containerWear;
            ItemContainer main = bot.inventory.containerMain;
            if (wear == null) return null;

            WantedParachutist jumper = new WantedParachutist
            {
                Npc = bot,
                Target = target,
                DeployAt = Time.realtimeSinceStartup + 1f,
                Deployed = false
            };

            if (wear.itemList != null)
            {
                for (int i = wear.itemList.Count - 1; i >= 0; i--)
                {
                    Item item = wear.itemList[i];
                    if (item == null || item.info == null || string.IsNullOrEmpty(item.info.shortname)) continue;
                    if (!item.info.shortname.StartsWith("hazmatsuit_scientist", StringComparison.OrdinalIgnoreCase)) continue;
                    jumper.StoredSuitShortName = item.info.shortname;
                    jumper.StoredSuitSkin = item.skin;
                    if (main == null || !item.MoveToContainer(main)) item.Remove();
                    else jumper.StoredSuit = item;
                    break;
                }
            }

            Item parachute = ItemManager.CreateByName("parachute", 1);
            if (parachute != null && parachute.MoveToContainer(wear)) jumper.ParachuteItem = parachute;
            else if (parachute != null) parachute.Remove();

            wear.MarkDirty();
            state.Parachutists.Add(jumper);
            bot.SendNetworkUpdateImmediate();
            return jumper;
        }

        private void DeployWantedParachute(WantedParachutist jumper)
        {
            if (jumper == null || jumper.Npc == null || jumper.Npc.IsDestroyed || jumper.Npc.IsDead()) return;
            HumanNPC bot = jumper.Npc;
            ItemContainer wear = bot.inventory == null ? null : bot.inventory.containerWear;
            if (jumper.ParachuteItem != null)
            {
                jumper.ParachuteItem.Remove();
                jumper.ParachuteItem = null;
            }

            Item deployed = ItemManager.CreateByName("parachute.deployed", 1);
            if (deployed != null && wear != null && deployed.MoveToContainer(wear)) jumper.ParachuteItem = deployed;
            else
            {
                if (deployed != null) deployed.Remove();
                PrintWarning("[BerriesWanted][COW_PARACHUTE_VISUAL_FALLBACK] deployed parachute item could not be equipped; keeping controlled descent.");
            }

            jumper.Deployed = true;
            Rigidbody body = bot.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.isKinematic = false;
                body.useGravity = false;
                body.drag = 1.15f;
                body.angularDrag = 1.5f;
                body.velocity = new Vector3(body.velocity.x * 0.2f, -4.2f, body.velocity.z * 0.2f);
                body.angularVelocity = Vector3.zero;
            }
            if (wear != null) wear.MarkDirty();
            bot.SendNetworkUpdateImmediate();
            Puts("[BerriesWanted][COW_PARACHUTE_DEPLOYED] npc=" +
                (bot.net == null ? "?" : bot.net.ID.ToString()) + " delay=1s descent=4.2m/s");
        }

        private float GetWantedLandingSurface(Vector3 position)
        {
            float terrain = TerrainMeta.HeightMap.GetHeight(position);
            float water = TerrainMeta.WaterMap.GetHeight(position);
            return water > terrain + 0.75f ? water : terrain;
        }

        private void RestoreWantedParachutistSuit(WantedParachutist jumper)
        {
            if (jumper == null || jumper.Npc == null || jumper.Npc.IsDestroyed || jumper.Npc.inventory == null) return;
            ItemContainer wear = jumper.Npc.inventory.containerWear;
            if (wear == null) return;
            bool restored = false;
            if (jumper.StoredSuit != null) restored = jumper.StoredSuit.MoveToContainer(wear);
            if (!restored && !string.IsNullOrEmpty(jumper.StoredSuitShortName))
            {
                Item suit = ItemManager.CreateByName(jumper.StoredSuitShortName, 1);
                if (suit != null)
                {
                    suit.skin = jumper.StoredSuitSkin;
                    if (!suit.MoveToContainer(wear)) suit.Remove();
                    else restored = true;
                }
            }
            if (!restored)
                PrintWarning("[BerriesWanted][COW_SUIT_RESTORE_FAILED] npc=" +
                    (jumper.Npc.net == null ? "?" : jumper.Npc.net.ID.ToString()));
            wear.MarkDirty();
        }

        private void LandWantedParachutist(WantedState state, WantedParachutist jumper)
        {
            if (state == null || jumper == null || jumper.Npc == null || jumper.Npc.IsDestroyed || jumper.Npc.IsDead()) return;
            HumanNPC bot = jumper.Npc;
            Vector3 landing = bot.transform.position;
            landing.y = GetWantedLandingSurface(landing) + 0.35f;
            bot.transform.position = landing;

            if (jumper.ParachuteItem != null)
            {
                jumper.ParachuteItem.Remove();
                jumper.ParachuteItem = null;
            }
            RestoreWantedParachutistSuit(jumper);

            Rigidbody body = bot.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.isKinematic = false;
                body.useGravity = true;
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.drag = 0.5f;
                body.angularDrag = 1.5f;
            }

            SetUnityNavMeshAgentEnabled(bot, true);
            BaseNavigator nav = bot.Brain != null ? bot.Brain.Navigator : bot.GetComponent<BaseNavigator>();
            if (nav != null)
            {
                nav.CanUseNavMesh = true;
                nav.enabled = true;
                if (nav.Agent != null) nav.Agent.enabled = true;
            }
            if (bot.Brain != null) bot.Brain.enabled = true;
            if (jumper.Target != null && jumper.Target.IsConnected)
                ActivateWantedNpcNavigation(bot, jumper.Target, "COW_PARACHUTE_LANDED", 0);

            bot.SendNetworkUpdateImmediate();
            state.Parachutists.Remove(jumper);
            Puts("[BerriesWanted][COW_PARACHUTE_LANDED] npc=" +
                (bot.net == null ? "?" : bot.net.ID.ToString()) + " ai=restored");
        }

        private void TickWantedParachutists()
        {
            float now = Time.realtimeSinceStartup;
            foreach (KeyValuePair<ulong, WantedState> entry in _st)
            {
                WantedState state = entry.Value;
                if (state == null) continue;
                for (int i = state.Parachutists.Count - 1; i >= 0; i--)
                {
                    WantedParachutist jumper = state.Parachutists[i];
                    if (jumper == null || jumper.Npc == null || jumper.Npc.IsDestroyed || jumper.Npc.IsDead())
                    {
                        state.Parachutists.RemoveAt(i);
                        continue;
                    }
                    if (!jumper.Deployed && now >= jumper.DeployAt) DeployWantedParachute(jumper);
                    if (!jumper.Deployed) continue;

                    HumanNPC bot = jumper.Npc;
                    Vector3 position = bot.transform.position;
                    float surface = GetWantedLandingSurface(position);
                    if (position.y <= surface + 1.8f)
                    {
                        LandWantedParachutist(state, jumper);
                        continue;
                    }

                    Rigidbody body = bot.GetComponent<Rigidbody>();
                    if (body != null)
                    {
                        body.isKinematic = false;
                        body.useGravity = false;
                        Vector3 velocity = body.velocity;
                        velocity.x = Mathf.Lerp(velocity.x, 0f, 0.12f);
                        velocity.z = Mathf.Lerp(velocity.z, 0f, 0.12f);
                        velocity.y = -4.2f;
                        body.velocity = velocity;
                    }
                    else
                    {
                        position.y -= 0.42f;
                        bot.transform.position = position;
                    }
                }
            }
        }

        private void TickCargoHeli(WantedState state, WantedCargoHeli record, float now)
        {
            if (state == null || record == null || record.Controller == null || record.Controller.IsDestroyed) return;
            BaseEntity heli = record.Controller;
            ScrapTransportHelicopter cargo = record.Vehicle;
            if (cargo == null || cargo.IsDestroyed) return;
            if (record.CrewVerified && !record.Crashing && (record.Pilot == null || record.Pilot.IsDestroyed || record.Pilot.IsDead()))
            {
                record.Crashing = true;
                record.CrashStartedAt = now;
                BeginWantedAircraftCrash(heli, "COW_PILOT_DEAD");
            }
            if (record.Crashing)
            {
                if (WantedAircraftCrashImpact(heli, record.CrashStartedAt, now))
                {
                    ExplodeWantedAircraft(state, heli, record.Crew, "COW_CRASH_IMPACT");
                    state.CargoHelis.Remove(record);
                }
                return;
            }

            BasePlayer target = record.Target;
            if (target != null && target.IsConnected && now - record.LastTargetSampleAt >= 0.75f)
            {
                float dt = Mathf.Max(0.1f, now - record.LastTargetSampleAt);
                record.TargetVelocity = Vector3.ClampMagnitude((target.transform.position - record.LastTargetPosition) / dt, 40f);
                record.LastTargetPosition = target.transform.position;
                record.LastTargetSampleAt = now;
            }

            if (record.State < 2 && (target == null || !target.IsConnected))
            {
                Vector3 rig;
                string rigName;
                if (TryGetNearestOilRig(heli.transform.position, out rig, out rigName))
                {
                    record.OilRigPosition = rig;
                    record.State = 2;
                    record.StateTimer = 0f;
                    record.DropHoverStarted = false;
                    Puts("[BerriesWanted][COW_RETURN_NO_TARGET] destination=" + rigName);
                }
                else
                {
                    record.State = 3;
                    PrintWarning("[BerriesWanted][COW_NO_OILRIG] target disconnected and no oil rig was found.");
                }
            }

            if (record.State == 0 && target != null && target.IsConnected)
            {
                Vector3 travelDirection = record.TargetVelocity.sqrMagnitude > 4f
                    ? new Vector3(record.TargetVelocity.x, 0f, record.TargetVelocity.z).normalized
                    : new Vector3(target.transform.forward.x, 0f, target.transform.forward.z).normalized;
                if (travelDirection.sqrMagnitude < 0.01f) travelDirection = Vector3.forward;
                Vector3 followPoint = target.transform.position - travelDirection * 88f;
                float terrain = TerrainMeta.HeightMap.GetHeight(followPoint);
                float water = TerrainMeta.WaterMap.GetHeight(followPoint);
                float surface = water > terrain + 1f ? water : terrain;
                float altitude = Mathf.Max(target.transform.position.y + 68f, surface + 72f);
                SteerWantedHelicopter(heli, followPoint, altitude, 25f);

                if (record.TargetVelocity.magnitude < 1.25f) record.StoppedTimer += 0.25f;
                else record.StoppedTimer = 0f;
                if (record.StoppedTimer >= 5f)
                {
                    record.State = 1;
                    record.DropHoverStarted = false;
                    record.StateTimer = 0f;
                    Puts("[BerriesWanted][COW_DROP_APPROACH] target=" + target.transform.position);
                }
            }
            else if (record.State == 1 && target != null && target.IsConnected)
            {
                Vector3 ground = GetGroundPos(target.transform.position);
                float terrain = TerrainMeta.HeightMap.GetHeight(ground);
                float water = TerrainMeta.WaterMap.GetHeight(ground);
                float surface = water > terrain + 1f ? water : terrain;
                float dropAltitude = Mathf.Max(target.transform.position.y + 70f, surface + 72f);
                Rigidbody body = heli.GetComponent<Rigidbody>();
                SteerWantedHelicopter(heli, target.transform.position, dropAltitude, 11f);

                float horizontal = GetHorizontalDistance(heli.transform.position, target.transform.position);
                float heightError = Mathf.Abs(heli.transform.position.y - dropAltitude);
                float speed = body == null ? 0f : body.velocity.magnitude;
                if (!record.DropHoverStarted)
                {
                    if (horizontal <= 16f && heightError <= 8f && speed <= 7.5f)
                    {
                        record.DropHoverStarted = true;
                        record.StateTimer = now + 1.25f;
                        Puts("[BerriesWanted][COW_DROP_HOVER] altitude=" +
                            (heli.transform.position.y - surface).ToString("0") + "m deckCrew=" + record.DeckCrew.Count);
                    }
                }
                else if (now >= record.StateTimer)
                {
                    int droppedCount = record.DeckCrew.Count;
                    ReleaseCargoHeliDeckCrew(state, record);
                    Vector3 rig;
                    string rigName;
                    if (TryGetNearestOilRig(heli.transform.position, out rig, out rigName))
                    {
                        record.OilRigPosition = rig;
                        record.State = 2;
                        record.DropHoverStarted = false;
                        Puts("[BerriesWanted][COW_PARACHUTE_DROP] deployed=" + droppedCount +
                            " destination=" + rigName);
                    }
                    else
                    {
                        record.State = 3;
                        PrintWarning("[BerriesWanted][COW_NO_OILRIG] no oil rig monument found; Cow holding position after troop drop.");
                    }
                }
            }
            else if (record.State == 2)
            {
                Vector3 destination = record.OilRigPosition;
                float terrain = TerrainMeta.HeightMap.GetHeight(destination);
                float water = TerrainMeta.WaterMap.GetHeight(destination);
                float surface = water > terrain + 1f ? water : terrain;
                float altitude = Mathf.Max(destination.y + 38f, surface + 38f);
                SteerWantedHelicopter(heli, destination, altitude, 27f);
                float horizontal = GetHorizontalDistance(heli.transform.position, destination);
                float heightError = Mathf.Abs(heli.transform.position.y - altitude);
                if (horizontal <= 28f && heightError <= 24f)
                {
                    FinishCargoHeliAtOilRig(state, record);
                    return;
                }
            }
            else if (record.State == 3)
            {
                SteerWantedHelicopter(heli, heli.transform.position, heli.transform.position.y, 0f);
            }

            if (record.State == 0 || record.State == 1)
            {
                Vector3[] offsets =
                {
                    new Vector3(-1.0f, 0.45f, -1.8f), new Vector3(1.0f, 0.45f, -1.8f),
                    new Vector3(-1.0f, 0.45f, -3.2f), new Vector3(1.0f, 0.45f, -3.2f),
                    new Vector3(-1.0f, 0.45f, -4.6f), new Vector3(1.0f, 0.45f, -4.6f)
                };
                for (int i = 0; i < record.DeckCrew.Count && i < offsets.Length; i++)
                {
                    HumanNPC bot = record.DeckCrew[i];
                    if (bot == null || bot.IsDestroyed || bot.IsDead()) continue;
                    if (!bot.HasParent()) bot.SetParent(heli);
                    bot.transform.localPosition = offsets[i];
                    bot.transform.localRotation = Quaternion.identity;
                }
            }
        }

                private void TickWantedAircraft()
        {
            float now = Time.realtimeSinceStartup;
            foreach (KeyValuePair<ulong, WantedState> entry in _st)
            {
                WantedState state = entry.Value;
                if (state == null) continue;
                for (int i = state.AttackHelis.Count - 1; i >= 0; i--)
                {
                    WantedAttackHeli heli = state.AttackHelis[i];
                    if (heli == null || heli.Entity == null || heli.Entity.IsDestroyed)
                    {
                        state.AttackHelis.RemoveAt(i);
                        continue;
                    }
                    if (state.Stars < 4)
                    {
                        if (!heli.Entity.IsDestroyed) heli.Entity.Kill();
                        foreach (HumanNPC bot in heli.Crew)
                            if (bot != null && !bot.IsDestroyed) bot.Kill();
                        state.Squad.Remove(heli.Entity);
                        state.AttackHelis.RemoveAt(i);
                        continue;
                    }
                    TickAttackHelicopter(heli, now);
                }

                if (state.Stars >= 5)
                {
                    if (state.NextAttackHeliSpawnAt <= 0f)
                        state.NextAttackHeliSpawnAt = now + 300f;
                    if (now >= state.NextAttackHeliSpawnAt)
                    {
                        state.NextAttackHeliSpawnAt = now + 300f;
                        BasePlayer target = null;
                        foreach (BasePlayer active in BasePlayer.activePlayerList)
                        {
                            if (active != null && active.userID == entry.Key)
                            {
                                target = active;
                                break;
                            }
                        }
                        if (target != null && target.IsConnected && state.AttackHelis.Count < 2)
                            SpawnWantedAttackHeli(state, target, true);
                        Puts("[BerriesWanted][AIR_REINFORCEMENT_TIMER] player=" + entry.Key +
                            " activeAttackHelis=" + state.AttackHelis.Count + " nextIn=300s");
                    }
                }
                else state.NextAttackHeliSpawnAt = 0f;

                for (int i = state.CargoHelis.Count - 1; i >= 0; i--)
                {
                    WantedCargoHeli cargoHeli = state.CargoHelis[i];
                    if (cargoHeli == null || cargoHeli.Controller == null || cargoHeli.Controller.IsDestroyed)
                    {
                        state.CargoHelis.RemoveAt(i);
                        continue;
                    }
                    TickCargoHeli(state, cargoHeli, now);
                }
            }
        }

        private void SpawnWantedBradley(WantedState s, BasePlayer target, Vector3 referencePosition)
        {
            if (s == null || GetTotalWantedEntityCount() >= MaxWantedEntities) return;
            if (HasActiveSquadEntity<BradleyAPC>(s))
            {
                Puts("[BerriesWanted v39.1][BRADLEY_SKIP] Уже существует активный Bradley в этой группе.");
                return;
            }

            Vector3 spawnPosition;
            Quaternion spawnRotation;
            if (!TryGetRoadSpawnPoint(target, 300f, 450f, out spawnPosition, out spawnRotation, "BRADLEY")) return;
            const string prefab = "assets/prefabs/npc/m2bradley/bradleyapc.prefab";
            Puts($"[BerriesWanted v39.1][BRADLEY_SPAWN_ATTEMPT] pos={spawnPosition} roadGraph={_roadGraphReady}");
            try
            {
                var entity = GameManager.server.CreateEntity(prefab, spawnPosition, spawnRotation, false);
                var bradley = entity as BradleyAPC;
                if (bradley == null)
                {
                    if (entity != null && !entity.IsDestroyed) entity.Kill();
                    PrintError("[BerriesWanted v39.1][BRADLEY_CREATE_FAILED] CreateEntity returned null or an unexpected entity type.");
                    return;
                }

                bradley.enableSaving = false;
                bradley.Spawn();
                bradley.InitializeHealth(1000f, 1000f);
                bradley.SendNetworkUpdateImmediate();
                s.Squad.Add(bradley);
                Puts($"[BerriesWanted v39.1][BRADLEY_SPAWN_OK] id={(bradley.net == null ? "?" : bradley.net.ID.ToString())} pos={bradley.transform.position}");
            }
            catch (Exception ex)
            {
                PrintError("[BerriesWanted v39.1][BRADLEY_SPAWN_EXCEPTION] " + ex);
            }
        }

        private void SpawnAllTiers(BasePlayer p, WantedState s, bool wave)
        {
            s.Squad.RemoveAll(x => x == null || x.IsDestroyed);
            if (GetTotalWantedEntityCount() >= MaxWantedEntities || s.Squad.Count >= MaxWantedEntitiesPerPlayer) return;

            // Reinforce every division up to the current wanted level on each wave.
            int firstTier = 1;
            int lastTier = s.Stars;
            for (int lvl = firstTier; lvl <= lastTier; lvl++)
            {
                if (GetTotalWantedEntityCount() >= MaxWantedEntities || s.Squad.Count >= MaxWantedEntitiesPerPlayer) break;
                Vector3 dir = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward;
                Vector3 farPos = GetGroundPos(p.transform.position + dir * UnityEngine.Random.Range(260f, 320f));
                Vector3 nearPos = GetGroundPos(p.transform.position + dir * UnityEngine.Random.Range(130f, 170f));

                if (lvl == 1) SpawnSci(s, p, nearPos, 100f, 1, false);
                else if (lvl == 2) SpawnCar(s, p, farPos, 2);
                else if (lvl == 3) SpawnCar(s, p, farPos, 3);
                else if (lvl == 4)
                {
                    SpawnCar(s, p, farPos, 4);
                    SpawnWantedAttackHeli(s, p);
                    // Arctic patrol scientists reinforce only the tier-4 special squad.
                    if (UnityEngine.Random.Range(0f, 1f) < 0.35f && GetTotalWantedEntityCount() < MaxWantedEntities && s.Squad.Count < MaxWantedEntitiesPerPlayer)
                    {
                        // Special foot responders use the same connected-road spawn validation.
                        SpawnSci(s, p, farPos, 150f, 4, false, ArcticScientistPrefab);
                    }
                }
                else if (lvl == 5)
                {
                    // Five stars adds heavy ground responders and an attack-helicopter squad.
                    for (int heavy = 0; heavy < 3; heavy++)
                    {
                        if (GetTotalWantedEntityCount() >= MaxWantedEntities ||
                            s.Squad.Count >= MaxWantedEntitiesPerPlayer) break;
                        SpawnSci(s, p, farPos, 300f, 5, false, HeavyScientistPrefab);
                    }
                    SpawnWantedAttackHeli(s, p);
                }
                else if (lvl == 6)
                {
                    SpawnWantedBradley(s, p, farPos);
                    SpawnCar(s, p, farPos, 6);

                    SpawnWantedAttackHeli(s, p);
                    SpawnWantedCargoHeli(s, p);

                    if (s.Snipers.Count == 0)
                        SpawnWantedSniper(s, p);
                    else if (s.Snipers.Count == 1 && UnityEngine.Random.Range(0, 100) < 30)
                        SpawnWantedSniper(s, p);
                }
            }
        }
        private bool TryFindPowerLineSniperPosition(BasePlayer target, out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            if (target == null || !target.IsConnected) return false;

            int mask = LayerMask.GetMask("Terrain", "World", "Construction", "Deployed", "Tree");
            Collider[] nearby = Physics.OverlapSphere(target.transform.position, 270f, mask, QueryTriggerInteraction.Ignore);
            bool found = false;
            float bestScore = float.MinValue;
            Vector3 bestPoint = Vector3.zero;

            foreach (Collider collider in nearby)
            {
                if (collider == null || !collider.enabled) continue;
                string objectName = (collider.name + " " + collider.transform.root.name).ToLowerInvariant();
                bool powerLine = objectName.Contains("power") || objectName.Contains("powerline") ||
                    objectName.Contains("power_line") || objectName.Contains("electric") ||
                    objectName.Contains("pylon") || objectName.Contains("pole") ||
                    objectName.Contains("tower");
                if (!powerLine) continue;

                Bounds bounds = collider.bounds;
                Vector3 candidate = new Vector3(bounds.center.x, bounds.max.y + 0.25f, bounds.center.z);
                float distance = GetHorizontalDistance(candidate, target.transform.position);
                if (distance < 175f || distance > 225f) continue;

                float terrainY = TerrainMeta.HeightMap.GetHeight(candidate);
                float heightAboveTerrain = candidate.y - terrainY;
                if (heightAboveTerrain < 4f) continue;

                float score = heightAboveTerrain * 10f - Mathf.Abs(distance - 200f);
                if (score <= bestScore) continue;
                bestScore = score;
                bestPoint = candidate;
                found = true;
            }

            if (!found) return false;
            position = bestPoint;
            Vector3 look = target.transform.position - position;
            look.y = 0f;
            rotation = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look.normalized) : Quaternion.identity;
            return true;
        }

        private bool TryGetWantedSniperPosition(BasePlayer target, out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;
            if (target == null || !target.IsConnected) return false;

            if (TryFindPowerLineSniperPosition(target, out position, out rotation))
                return true;

            int mask = LayerMask.GetMask("Terrain", "World", "Construction", "Deployed", "Tree");
            float bestScore = float.MinValue;
            bool found = false;
            Vector3 bestPoint = Vector3.zero;

            for (int attempt = 0; attempt < 220; attempt++)
            {
                float angle = UnityEngine.Random.Range(0f, 360f);
                float radius = UnityEngine.Random.Range(175f, 260f);
                Vector3 candidate = target.transform.position +
                    Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;

                float terrainY = TerrainMeta.HeightMap.GetHeight(candidate);
                Vector3 rayStart = new Vector3(candidate.x, Mathf.Max(terrainY + 140f, target.transform.position.y + 120f), candidate.z);

                RaycastHit hit;
                if (!Physics.Raycast(rayStart, Vector3.down, out hit, 420f, mask, QueryTriggerInteraction.Ignore))
                    continue;

                if (hit.normal.y < 0.62f) continue;

                float distance = GetHorizontalDistance(hit.point, target.transform.position);
                if (distance < 175f || distance > 225f) continue;

                string colliderName = hit.collider == null ? string.Empty : hit.collider.name.ToLowerInvariant();
                string rootName = hit.collider == null ? string.Empty : hit.collider.transform.root.name.ToLowerInvariant();
                string combinedName = colliderName + " " + rootName;
                bool powerLine = combinedName.Contains("power") || combinedName.Contains("powerline") ||
                    combinedName.Contains("power_line") || combinedName.Contains("pole") ||
                    combinedName.Contains("tower") || combinedName.Contains("electric");
                bool tree = combinedName.Contains("tree") || combinedName.Contains("jungle") ||
                            combinedName.Contains("forest") || combinedName.Contains("pine") ||
                            combinedName.Contains("birch");
                bool rock = combinedName.Contains("rock") || combinedName.Contains("boulder") ||
                            combinedName.Contains("cliff") || combinedName.Contains("stone");
                float heightAboveTerrain = hit.point.y - terrainY;
                float heightAboveTarget = hit.point.y - target.transform.position.y;

                if (powerLine && heightAboveTerrain < 4f) continue;
                if (!powerLine && tree && heightAboveTerrain < 1.4f) continue;
                if (!powerLine && !tree && !rock && heightAboveTarget < 5f) continue;
                if (!powerLine && rock && heightAboveTerrain < 1.5f && heightAboveTarget < 5f) continue;

                float score = heightAboveTarget + (powerLine ? 1500f : 0f) + (tree ? 30f : 0f) + (rock ? 12f : 0f);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestPoint = hit.point + Vector3.up * 0.18f;
                    found = true;
                }
            }

            if (!found) return false;
            position = bestPoint;
            Vector3 look = target.transform.position - position;
            look.y = 0f;
            rotation = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look.normalized) : Quaternion.identity;
            return true;
        }

        private void SpawnWantedSniper(WantedState state, BasePlayer target)
        {
            if (state == null || target == null || !target.IsConnected || state.Snipers.Count >= 2 ||
                state.Squad.Count >= MaxWantedEntitiesPerPlayer || GetTotalWantedEntityCount() >= MaxWantedEntities)
                return;

            Vector3 spawnPosition;
            Quaternion spawnRotation;
            if (!TryGetWantedSniperPosition(target, out spawnPosition, out spawnRotation))
            {
                Puts("[BerriesWanted][SNIPER_SPAWN_SKIPPED] No safe power-line pylon or elevated fallback position in the 175-225m ring.");
                return;
            }

            const string prefab = HeavyScientistPrefab;
            HumanNPC npc = GameManager.server.CreateEntity(prefab, spawnPosition, spawnRotation) as HumanNPC;
            if (npc == null)
            {
                PrintWarning("[BerriesWanted][SNIPER_CREATE_FAILED] Heavy scientist prefab did not create a HumanNPC.");
                return;
            }

            npc.enableSaving = false;
            SetWantedVisualProfile(npc, 3);
            npc.Spawn();
            npc.CancelInvoke("CheckStuck");
            npc.SendNetworkUpdateImmediate();
            npc.InitializeHealth(300f, 300f);

            var record = new WantedSniper
            {
                Npc = npc,
                Target = target,
                NextShotAt = Time.realtimeSinceStartup + 10f
            };

            state.Squad.Add(npc);
            state.Snipers.Add(record);
            if (npc.userID != 0UL)
            {
                _wantedNpcUserIds.Add(npc.userID);
                _wantedSniperUserIds.Add(npc.userID);
            }

            // Snipers are intentionally excluded from RegisterWantedNpc/TrackWantedNpcPositions:
            // they are fixed-position manual marksmen, not roaming/navmesh responders.
            timer.Once(0.6f, () => EquipWantedSniper(record, 0));
            Puts($"[BerriesWanted][SNIPER_SPAWNED_LEP_PRIORITY] id={(npc.net == null ? "?" : npc.net.ID.ToString())} pos={spawnPosition} distance={GetHorizontalDistance(spawnPosition, target.transform.position):0.0}m.");
        }

        private void EquipWantedSniper(WantedSniper sniper, int retry)
        {
            if (sniper == null || sniper.Npc == null || sniper.Npc.IsDestroyed || sniper.Npc.IsDead())
                return;

            HumanNPC npc = sniper.Npc;
            if (npc.inventory == null || npc.inventory.containerBelt == null ||
                npc.inventory.containerWear == null)
            {
                if (retry < 8) timer.Once(0.35f, () => EquipWantedSniper(sniper, retry + 1));
                else PrintWarning("[BerriesWanted][SNIPER_EQUIP_FAILED] NPC inventory did not initialize.");
                return;
            }

            ItemContainer belt = npc.inventory.containerBelt;
            ItemContainer main = npc.inventory.containerMain;
            ItemContainer wear = npc.inventory.containerWear;

            if (belt.itemList != null)
            {
                for (int i = belt.itemList.Count - 1; i >= 0; i--)
                {
                    Item item = belt.itemList[i];
                    if (item != null && item.info != null && item.info.category == ItemCategory.Weapon)
                        item.Remove();
                }
            }
            if (main != null && main.itemList != null)
            {
                for (int i = main.itemList.Count - 1; i >= 0; i--)
                {
                    Item item = main.itemList[i];
                    if (item != null && item.info != null && item.info.category == ItemCategory.Weapon)
                        item.Remove();
                }
            }

            wear.Clear();
            // Frontiersman Pack / Frontier Suit ("Меховой костюм"), not Arctic Suit.
            Item suit = ItemManager.CreateByName("hazmatsuit.frontier", 1);
            if (suit == null || !suit.MoveToContainer(wear))
            {
                if (suit != null) suit.Remove();
                PrintWarning("[BerriesWanted][SNIPER_SUIT_FAILED] Could not equip Frontier Suit (hazmatsuit.frontier).");
            }

            // Bolt is selected 75% of the time; L96 is selected 25%.
            bool bolt = UnityEngine.Random.Range(0, 100) < 75;
            string weaponName = bolt ? "rifle.bolt" : "rifle.l96";
            Item weaponItem = ItemManager.CreateByName(weaponName, 1);
            if (weaponItem == null)
            {
                PrintWarning($"[BerriesWanted][SNIPER_WEAPON_FAILED] Could not create {weaponName}.");
                return;
            }
            if (!weaponItem.MoveToContainer(belt))
            {
                weaponItem.Remove();
                PrintWarning($"[BerriesWanted][SNIPER_WEAPON_FAILED] No belt slot for {weaponName}.");
                return;
            }

            int applied = 0;
            if (bolt)
            {
                // A fixed 8x scope is the common option. The variable scope is the 16x option.
                string scope = UnityEngine.Random.Range(0, 100) < 75
                    ? "weapon.mod.small.scope"
                    : "weapon.mod.8x.scope";
                AddWantedWeaponMod(weaponItem, scope, ref applied);
            }
            else
            {
                AddWantedWeaponMod(weaponItem, "weapon.mod.8x.scope", ref applied);
            }

            if (UnityEngine.Random.Range(0, 100) < 40)
                AddWantedWeaponMod(weaponItem, "weapon.mod.lasersight", ref applied);
            if (UnityEngine.Random.Range(0, 100) < 5)
                AddWantedWeaponMod(weaponItem, "weapon.mod.silencer", ref applied);

            BaseProjectile held = weaponItem.GetHeldEntity() as BaseProjectile;
            if (held != null && held.primaryMagazine != null)
            {
                held.primaryMagazine.contents = held.primaryMagazine.capacity;
                held.SendNetworkUpdateImmediate();
            }

            if (main != null)
            {
                Item ammo = ItemManager.CreateByName("ammo.rifle", 128);
                if (ammo != null && !ammo.MoveToContainer(main))
                    ammo.Remove();
            }

            weaponItem.MarkDirty();
            npc.UpdateActiveItem(weaponItem.uid);
            npc.SendNetworkUpdateImmediate();
            sniper.WeaponItem = weaponItem;
            sniper.WeaponName = weaponName;

            // Disable both autonomous navigation and brain logic; the sniper is driven by TickWantedSnipers.
            if (npc.Brain != null) npc.Brain.enabled = false;
            BaseNavigator nav = npc.GetComponent<BaseNavigator>();
            if (nav != null)
            {
                nav.enabled = false;
                nav.CanUseNavMesh = false;
                if (nav.Agent != null) nav.Agent.enabled = false;
            }
            SetUnityNavMeshAgentEnabled(npc, false);
            var body = npc.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
                body.useGravity = false;
            }
            SetWantedSniperPosture(npc, true);
            sniper.NextShotAt = Time.realtimeSinceStartup + 10f;

            Puts($"[BerriesWanted][SNIPER_EQUIPPED] weapon={weaponName} scope={(bolt ? "small.scope 75% / variable 16x 25%" : "variable scope 16x 100%")} laser=40% militarySilencer=5% suit=hazmatsuit.frontier.");
        }

        private void SetWantedSniperPosture(HumanNPC npc, bool aiming)
        {
            if (npc == null || npc.IsDestroyed) return;
            try
            {
                FieldInfo modelField = typeof(BasePlayer).GetField("modelState", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                object modelState = modelField == null ? null : modelField.GetValue(npc);
                if (modelState != null)
                {
                    SetReflectedBool(modelState, "ducked", true);
                    SetReflectedBool(modelState, "aiming", aiming);
                }
            }
            catch (Exception ex)
            {
                Puts("[BerriesWanted][SNIPER_POSTURE_WARNING] " + ex.Message);
            }
            npc.SendNetworkUpdateImmediate();
        }

        private void SetReflectedBool(object instance, string name, bool value)
        {
            if (instance == null) return;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            Type type = instance.GetType();
            FieldInfo field = type.GetField(name, flags);
            if (field != null && field.FieldType == typeof(bool))
            {
                field.SetValue(instance, value);
                return;
            }
            PropertyInfo property = type.GetProperty(name, flags);
            if (property != null && property.CanWrite && property.PropertyType == typeof(bool))
                property.SetValue(instance, value, null);
        }

        private void TickWantedSnipers()
        {
            float now = Time.realtimeSinceStartup;
            foreach (var kv in _st)
            {
                WantedState state = kv.Value;
                for (int i = state.Snipers.Count - 1; i >= 0; i--)
                {
                    WantedSniper sniper = state.Snipers[i];
                    if (sniper == null || sniper.Npc == null || sniper.Npc.IsDestroyed || sniper.Npc.IsDead())
                    {
                        if (sniper != null && sniper.Npc != null && sniper.Npc.userID != 0UL)
                            _wantedSniperUserIds.Remove(sniper.Npc.userID);
                        state.Snipers.RemoveAt(i);
                        continue;
                    }
                    if (sniper.Target == null || !sniper.Target.IsConnected || state.Stars < 6 ||
                        sniper.WeaponItem == null || sniper.WeaponItem.parent == null)
                    {
                        state.Snipers.RemoveAt(i);
                        if (sniper.Npc != null)
                        {
                            if (sniper.Npc.userID != 0UL)
                            {
                                _wantedSniperUserIds.Remove(sniper.Npc.userID);
                                _wantedNpcUserIds.Remove(sniper.Npc.userID);
                            }
                            if (!sniper.Npc.IsDestroyed)
                            {
                                state.Squad.Remove(sniper.Npc);
                                sniper.Npc.Kill();
                            }
                        }
                        continue;
                    }

                    Vector3 targetPoint = sniper.Target.transform.position + Vector3.up * 1.0f;
                    Vector3 aim = targetPoint - sniper.Npc.transform.position;
                    if (aim.sqrMagnitude > 0.01f)
                    {
                        sniper.Npc.transform.rotation = Quaternion.LookRotation(new Vector3(aim.x, 0f, aim.z).normalized);
                        SetWantedSniperPosture(sniper.Npc, true);
                    }

                    float distance = GetHorizontalDistance(sniper.Npc.transform.position, sniper.Target.transform.position);
                    if (distance > 360f || now < sniper.NextShotAt) continue;

                    sniper.NextShotAt = now + 10f;
                    FireWantedSniperShot(sniper);
                }
            }
        }

        private void FireWantedSniperShot(WantedSniper sniper)
        {
            if (sniper == null || sniper.Npc == null || sniper.Npc.IsDestroyed ||
                sniper.Target == null || !sniper.Target.IsConnected || sniper.WeaponItem == null)
                return;

            BaseProjectile projectile = sniper.WeaponItem.GetHeldEntity() as BaseProjectile;
            if (projectile == null || projectile.primaryMagazine == null || projectile.primaryMagazine.ammoType == null)
            {
                Puts("[BerriesWanted][SNIPER_SHOT_SKIPPED] Projectile weapon did not initialize.");
                return;
            }

            ItemModProjectile projectileMod = projectile.primaryMagazine.ammoType.GetComponent<ItemModProjectile>();
            if (projectileMod == null || projectileMod.projectileObject == null)
            {
                Puts("[BerriesWanted][SNIPER_SHOT_SKIPPED] Projectile ammo definition is missing its projectile prefab.");
                return;
            }

            if (projectile.primaryMagazine.contents <= 0)
                projectile.primaryMagazine.contents = projectile.primaryMagazine.capacity;

            Vector3 source = projectile.MuzzlePoint != null
                ? projectile.MuzzlePoint.position
                : sniper.Npc.transform.position + Vector3.up * 1.45f;
            Vector3 targetPoint = sniper.Target.transform.position + Vector3.up * 1.0f;
            Vector3 direction = (targetPoint - source).normalized;
            if (direction.sqrMagnitude < 0.001f) return;

            bool intentionalMiss = UnityEngine.Random.Range(0, 100) < 25;
            if (intentionalMiss)
                direction = Quaternion.Euler(UnityEngine.Random.Range(-1.7f, 1.7f),
                    UnityEngine.Random.Range(-1.7f, 1.7f), 0f) * direction;

            int mask = LayerMask.GetMask("Player (Server)", "World", "Terrain", "Construction", "Deployed");
            RaycastHit hit;
            bool collided = Physics.SphereCast(source, 0.01f, direction, out hit, 420f, mask, QueryTriggerInteraction.Ignore);
            BaseCombatEntity hitEntity = collided && hit.collider != null
                ? hit.collider.GetComponentInParent<BaseCombatEntity>()
                : null;
            bool hitTarget = !intentionalMiss && hitEntity == sniper.Target;

            projectile.primaryMagazine.contents = Mathf.Max(0, projectile.primaryMagazine.contents - 1);
            projectile.SendNetworkUpdateImmediate();

            Effect.server.Run(projectile.attackFX.resourcePath, projectile,
                StringPool.Get(projectile.handBone), Vector3.zero, Vector3.forward, null, false);

            Vector3 velocity = direction * (projectileMod.projectileVelocity * projectile.projectileVelocityScale);
            Effect effect = new Effect();
            effect.Init(Effect.Type.Projectile, source, velocity.normalized);
            effect.scale = velocity.magnitude;
            effect.pooledString = projectileMod.projectileObject.resourcePath;
            effect.number = UnityEngine.Random.Range(0, int.MaxValue);
            EffectNetwork.Send(effect);

            if (!collided || hitEntity == null) return;

            BaseCombatEntity damageEntity = hitEntity;
            float damage = hitTarget ? (sniper.WeaponName == "rifle.l96" ? 85f : 80f) : 0f;
            if (intentionalMiss) damage = 0f;

            GameObject weaponPrefabObject = GameManager.server.FindPrefab(StringPool.Get(projectile.prefabID));
            AttackEntity weaponPrefab = weaponPrefabObject == null
                ? (AttackEntity)projectile
                : weaponPrefabObject.GetComponent<AttackEntity>();

            HitInfo hitInfo = new HitInfo(sniper.Npc, damageEntity, Rust.DamageType.Bullet, damage,
                damageEntity.transform.position)
            {
                DidHit = damage > 0f,
                HitEntity = damageEntity,
                PointStart = source,
                PointEnd = hit.point,
                HitPositionWorld = hit.point,
                HitNormalWorld = hit.normal,
                WeaponPrefab = weaponPrefab,
                Weapon = projectile,
                HitMaterial = StringPool.Get("Flesh")
            };

            if (damage > 0f)
                damageEntity.OnAttacked(hitInfo);
            Effect.server.ImpactEffect(hitInfo);

            Puts($"[BerriesWanted][SNIPER_SHOT] weapon={sniper.WeaponName} target={sniper.Target.userID} distance={GetHorizontalDistance(source, targetPoint):0.0}m hit={hitTarget} intentionalMiss={intentionalMiss}.");
        }

        private void DressSci(HumanNPC npc, int tier, bool isDriver, bool naval = false)
        {
            if (npc == null || npc.IsDestroyed || !naval) return;
            timer.Once(0.25f, () => ApplyNavalScientistSuit(npc, 0));
        }

        private void ApplyNavalScientistSuit(HumanNPC npc, int retry)
        {
            if (npc == null || npc.IsDestroyed || npc.IsDead()) return;
            if (npc.inventory == null || npc.inventory.containerWear == null)
            {
                if (retry < 8)
                    timer.Once(0.25f, () => ApplyNavalScientistSuit(npc, retry + 1));
                else
                    PrintWarning("[BerriesWanted][NAVAL_SUIT_FAILED] NPC wear inventory did not initialize.");
                return;
            }

            ItemContainer wear = npc.inventory.containerWear;
            if (wear.itemList != null)
            {
                for (int i = wear.itemList.Count - 1; i >= 0; i--)
                {
                    Item old = wear.itemList[i];
                    if (old != null) old.Remove();
                }
            }

            Item suit = ItemManager.CreateByName("hazmatsuit_scientist_naval", 1);
            if (suit == null)
            {
                PrintError("[BerriesWanted][NAVAL_SUIT_FAILED] Could not create hazmatsuit_scientist_naval.");
                return;
            }

            if (!suit.MoveToContainer(wear))
            {
                suit.Remove();
                PrintError("[BerriesWanted][NAVAL_SUIT_FAILED] Naval Scientist Suit could not be moved into NPC wear inventory.");
                return;
            }

            npc.SendNetworkUpdateImmediate();
            Puts("[BerriesWanted][NAVAL_SUIT_APPLIED] npc=" +
                (npc.net == null ? "?" : npc.net.ID.ToString()) + " suit=hazmatsuit_scientist_naval");
        }

        private void ScheduleWantedWeaponMods(HumanNPC npc, int tier)
        {
            if (npc == null || npc.IsDestroyed || npc.IsDead() || tier < 2) return;

            int weaponRoll = UnityEngine.Random.Range(0, 100);
            int modRoll = UnityEngine.Random.Range(0, 100);
            timer.Once(0.2f, () => ApplyStarWeaponLoadout(npc, tier, weaponRoll, modRoll, 0));
        }

        private void ApplyStarWeaponLoadout(HumanNPC npc, int tier, int weaponRoll, int modRoll, int retry)
        {
            if (npc == null || npc.IsDestroyed || npc.IsDead() || tier < 2) return;
            if (npc.inventory == null || npc.inventory.containerBelt == null)
            {
                if (retry < 8) timer.Once(0.35f, () => ApplyStarWeaponLoadout(npc, tier, weaponRoll, modRoll, retry + 1));
                else Puts($"[BerriesWanted][WEAPON_LOADOUT_FAILED] tier={tier}; belt inventory did not initialize.");
                return;
            }

            string[] pool;
            if (tier == 2 || tier == 3)
                pool = new[] { "smg.mp5" };
            else if (tier == 4)
                pool = new[] { "smg.mp5", "rifle.lr300", "rifle.sks" };
            else
                pool = new[] { "rifle.ak", "shotgun.m4", "lmg.m249" };

            string weaponName = pool[weaponRoll % pool.Length];
            ItemContainer belt = npc.inventory.containerBelt;
            ItemContainer main = npc.inventory.containerMain;

            if (belt.itemList != null)
            {
                for (int i = belt.itemList.Count - 1; i >= 0; i--)
                {
                    Item existing = belt.itemList[i];
                    if (existing != null && existing.info != null && existing.info.category == ItemCategory.Weapon)
                        existing.Remove();
                }
            }

            if (main != null && main.itemList != null)
            {
                for (int i = main.itemList.Count - 1; i >= 0; i--)
                {
                    Item existing = main.itemList[i];
                    if (existing != null && existing.info != null && existing.info.category == ItemCategory.Weapon)
                        existing.Remove();
                }
            }

            Item weaponItem = ItemManager.CreateByName(weaponName, 1);
            if (weaponItem == null)
            {
                Puts($"[BerriesWanted][WEAPON_LOADOUT_FAILED] tier={tier}; could not create {weaponName}.");
                return;
            }

            if (!weaponItem.MoveToContainer(belt))
            {
                weaponItem.Remove();
                Puts($"[BerriesWanted][WEAPON_LOADOUT_FAILED] tier={tier}; no belt slot for {weaponName}.");
                return;
            }

            string ammoName = weaponName == "smg.mp5" ? "ammo.pistol" :
                (weaponName == "shotgun.m4" ? "ammo.shotgun" : "ammo.rifle");
            int ammoAmount = weaponName == "shotgun.m4" ? 64 : 128;
            if (main != null)
            {
                Item ammo = ItemManager.CreateByName(ammoName, ammoAmount);
                if (ammo != null && !ammo.MoveToContainer(main))
                    ammo.Remove();
            }

            npc.UpdateActiveItem(weaponItem.uid);
            npc.SendNetworkUpdateImmediate();

            Puts($"[BerriesWanted][STAR_WEAPON_LOCKED] tier={tier} weapon={weaponName}.");
            timer.Once(0.35f, () => ApplyStarWeaponAttachments(npc, weaponItem, tier, modRoll, 0));
        }

        private void ApplyStarWeaponAttachments(HumanNPC npc, Item weaponItem, int tier, int modRoll, int retry)
        {
            if (npc == null || npc.IsDestroyed || npc.IsDead() ||
                weaponItem == null || weaponItem.info == null || weaponItem.parent == null) return;

            if (weaponItem.contents == null)
            {
                if (retry < 5) timer.Once(0.35f, () => ApplyStarWeaponAttachments(npc, weaponItem, tier, modRoll, retry + 1));
                else Puts($"[BerriesWanted][WEAPON_MODS_FAILED] tier={tier} weapon={weaponItem.info.shortname}; attachment container missing.");
                return;
            }

            if (weaponItem.contents.itemList != null)
            {
                for (int i = weaponItem.contents.itemList.Count - 1; i >= 0; i--)
                    weaponItem.contents.itemList[i].Remove();
            }

            int applied = 0;
            string weaponName = weaponItem.info.shortname;

            if (tier == 2)
            {
                AddWantedWeaponMod(weaponItem,
                    (modRoll < 50 ? "weapon.mod.lasersight" : "weapon.mod.flashlight"), ref applied);
            }
            else if (tier == 3)
            {
                AddWantedWeaponMod(weaponItem, "weapon.mod.holosight", ref applied);
                AddWantedWeaponMod(weaponItem,
                    (modRoll < 50 ? "weapon.mod.lasersight" : "weapon.mod.flashlight"), ref applied);
            }
            else
            {
                AddWantedWeaponMod(weaponItem, "weapon.mod.holosight", ref applied);
                AddWantedWeaponMod(weaponItem,
                    (modRoll < 50 ? "weapon.mod.lasersight" : "weapon.mod.flashlight"), ref applied);

                if (UnityEngine.Random.Range(0, 100) < 30)
                    AddWantedWeaponMod(weaponItem, "weapon.mod.extendedmags", ref applied);
                if (UnityEngine.Random.Range(0, 100) < 40)
                    AddWantedWeaponMod(weaponItem, "weapon.mod.silencer", ref applied);
            }

            BaseProjectile held = weaponItem.GetHeldEntity() as BaseProjectile;
            if (held != null && held.primaryMagazine != null)
            {
                held.primaryMagazine.contents = held.primaryMagazine.capacity;
                held.SendNetworkUpdateImmediate();
            }

            weaponItem.MarkDirty();
            npc.UpdateActiveItem(weaponItem.uid);
            npc.SendNetworkUpdateImmediate();

            Puts($"[BerriesWanted][WEAPON_MODS_APPLIED] tier={tier} weapon={weaponName} mods={applied}; allowedModTable=STAR_{tier}.");
        }

        private void AddWantedWeaponMod(Item weaponItem, string shortname, ref int applied)
        {
            if (weaponItem == null || weaponItem.contents == null || string.IsNullOrEmpty(shortname)) return;
            foreach (Item existing in weaponItem.contents.itemList)
                if (existing != null && existing.info != null && existing.info.shortname == shortname)
                    return;

            Item attachment = ItemManager.CreateByName(shortname, 1);
            if (attachment == null) return;
            if (attachment.MoveToContainer(weaponItem.contents))
            {
                applied++;
                return;
            }

            attachment.Remove();
        }

        private void EquipCar(BaseVehicle veh, int tier)
        {
            if (veh == null || veh.IsDestroyed) return;
            var fuelSys = veh.GetFuelSystem() as EntityFuelSystem;
            if (fuelSys != null) { var fCont = fuelSys.GetFuelContainer(); if (fCont != null && fCont.inventory != null) { fCont.inventory.Clear(); var f = ItemManager.CreateByName("lowgradefuel", 100); if (f != null) f.MoveToContainer(fCont.inventory); } }
            var car = veh as ModularCar; if (car == null) return;
            var eng = car.GetComponentInChildren<VehicleModuleEngine>();
            var st = eng?.GetContainer();
            if (st != null && st.inventory != null)
            {
                st.inventory.Clear();
                string lvl = (tier == 5 || tier == 6) ? "3" : "2";
                string[] parts = { "carburetor" + lvl, "crankshaft" + lvl, "sparkplug" + lvl, "piston" + lvl, "valve" + lvl };
                for (int i = 0; i != parts.Length; i++)
                {
                    int amt = parts[i].StartsWith("sparkplug") ? 2 : 1;
                    var it = ItemManager.CreateByName(parts[i], amt);
                    if (it != null && !it.MoveToContainer(st.inventory, i)) it.MoveToContainer(st.inventory);
                }
                car.engineController?.FinishStartingEngine();
            }
        }
        private List<WantedCrewSeat> GetWantedCrewSeats(BaseVehicle vehicle, int wantedCrew)
        {
            var result = new List<WantedCrewSeat>();
            if (vehicle == null || vehicle.IsDestroyed) return result;

            // allMountPoints includes seats contributed by attached vehicle modules.
            // mountPoints alone can be empty/incomplete for modular cars and bikes with child seats.
            var points = vehicle.allMountPoints;

            var drivers = new List<WantedCrewSeat>();
            var passengers = new List<WantedCrewSeat>();
            foreach (var point in points)
            {
                if (point == null || point.mountable == null || point.mountable.IsDestroyed) continue;
                var entry = new WantedCrewSeat { Mount = point.mountable, IsDriver = point.isDriver };
                if (point.isDriver) drivers.Add(entry);
                else passengers.Add(entry);
            }

            // Exactly one native driver seat must be selected first.
            if (drivers.Count > 0) result.Add(drivers[0]);
            for (int i = 0; i < passengers.Count && result.Count < wantedCrew; i++)
            {
                if (result.Exists(x => x.Mount == passengers[i].Mount)) continue;
                result.Add(passengers[i]);
            }
            return result;
        }

        private bool SetUnityNavMeshAgentEnabled(HumanNPC bot, bool enabled)
        {
            if (bot == null || bot.IsDestroyed) return false;
            bool found = false;
            Component[] components = bot.GetComponentsInChildren<Component>(true);
            foreach (Component component in components)
            {
                if (component == null || component.GetType().FullName != "UnityEngine.AI.NavMeshAgent") continue;
                Behaviour unityAgent = component as Behaviour;
                if (unityAgent == null) continue;
                unityAgent.enabled = enabled;
                found = true;
            }
            return found;
        }

        private string GetUnityNavMeshAgentState(HumanNPC bot)
        {
            if (bot == null || bot.IsDestroyed) return "unityNav=missing";
            Component[] components = bot.GetComponentsInChildren<Component>(true);
            foreach (Component component in components)
            {
                if (component == null || component.GetType().FullName != "UnityEngine.AI.NavMeshAgent") continue;
                Behaviour unityAgent = component as Behaviour;
                if (unityAgent == null) continue;
                var onMeshProperty = component.GetType().GetProperty("isOnNavMesh");
                string onMesh = "unknown";
                if (onMeshProperty != null)
                {
                    try { onMesh = Convert.ToString(onMeshProperty.GetValue(component, null)); }
                    catch { onMesh = "read-error"; }
                }
                return "unityNavEnabled=" + unityAgent.enabled + " onMesh=" + onMesh;
            }
            return "unityNav=missing";
        }

        private void FinishCrewMount(ChaseVeh cv, WantedState state, BaseVehicle veh, BaseMountable mount, HumanNPC bot, bool isDriverSeat, int retry)
        {
            if (cv == null) return;

            if (bot == null || bot.IsDestroyed || veh == null || veh.IsDestroyed || mount == null || mount.IsDestroyed)
            {
                cv.MountFailures++;
                if (bot != null) state.Squad.Remove(bot);
                FinishCrewMountCounter(cv, state);
                if (bot != null && !bot.IsDestroyed) bot.Kill();
                return;
            }

            var currentMount = bot.GetMounted();
            if (currentMount == mount)
            {
                var nav = bot.Brain != null ? bot.Brain.Navigator : null;
                if (nav == null) nav = bot.GetComponent<BaseNavigator>();
                if (nav != null)
                {
                    nav.CanUseNavMesh = false;
                    var rustAgent = nav.Agent;
                    if (rustAgent != null) rustAgent.enabled = false;
                    SetUnityNavMeshAgentEnabled(bot, false);
                    nav.enabled = false;
                }
                if (bot.Brain != null) bot.Brain.enabled = false;

                bot.SendNetworkUpdateImmediate();
                cv.Crew.Add(bot);
                if (isDriverSeat)
                {
                    cv.Driver = bot;
                    cv.LastDriver = bot;
                }

                cv.MountSuccesses++;
                var modularCar = veh as ModularCar;
                bool driverReadback = modularCar == null || modularCar.GetDriver() == bot;
                Puts($"[BerriesWanted v39.1][MOUNT_OK] npc={bot.ShortPrefabName} id={(bot.net == null ? "?" : bot.net.ID.ToString())} seat={mount.ShortPrefabName} seatId={(mount.net == null ? "?" : mount.net.ID.ToString())} role={(isDriverSeat ? "DRIVER" : "PASSENGER")} driverReadback={driverReadback}");
                FinishCrewMountCounter(cv, state);
                return;
            }

            var occupant = mount.GetMounted();
            if (currentMount == null && occupant == null && retry < 3)
            {
                mount.AttemptMount(bot);
                timer.Once(0.15f, () => FinishCrewMount(cv, state, veh, mount, bot, isDriverSeat, retry + 1));
                return;
            }

            cv.MountFailures++;
            string currentSeat = currentMount == null ? "none" : currentMount.ShortPrefabName;
            string occupantId = occupant == null || occupant.net == null ? "none" : occupant.net.ID.ToString();
            Puts($"[BerriesWanted v39.1][MOUNT_FAILED] npc={bot.ShortPrefabName} id={(bot.net == null ? "?" : bot.net.ID.ToString())} seat={mount.ShortPrefabName} seatId={(mount.net == null ? "?" : mount.net.ID.ToString())} occupant={occupantId} npcMountedOn={currentSeat} attempt={retry + 1}; NPC removed, no SetParent fallback.");
            state.Squad.Remove(bot);
            bot.Kill();
            FinishCrewMountCounter(cv, state);
        }

        private void FinishCrewMountCounter(ChaseVeh cv, WantedState state)
        {
            if (cv == null) return;
            cv.PendingMounts = Mathf.Max(0, cv.PendingMounts - 1);
            if (cv.PendingMounts == 0) FinalizeCrewMount(cv, state);
        }

        private void FinalizeCrewMount(ChaseVeh cv, WantedState state)
        {
            if (cv == null || cv.MountingComplete || cv.PendingMounts > 0) return;

            bool driverVerified = cv.Driver != null && !cv.Driver.IsDestroyed && !cv.Driver.IsDead() && cv.Driver.GetMounted() != null;
            var modularCar = cv.Veh as ModularCar;
            if (modularCar != null)
                driverVerified = driverVerified && modularCar.GetDriver() == cv.Driver;

            if (cv.MountSuccesses != cv.WantedCrew || !driverVerified)
            {
                Puts($"[BerriesWanted v39.1][CREW_ABORT] tier={cv.Tier} mounted={cv.MountSuccesses}/{cv.WantedCrew} driverVerified={driverVerified}; vehicle will not move.");
                foreach (var bot in cv.Crew.ToArray())
                {
                    if (bot == null) continue;
                    state.Squad.Remove(bot);
                    if (!bot.IsDestroyed) bot.Kill();
                }
                cv.Crew.Clear();
                if (cv.Veh != null && !cv.Veh.IsDestroyed)
                {
                    state.Squad.Remove(cv.Veh);
                    KillWantedVehicle(cv.Veh);
                }
                cv.MountingComplete = true;
                return;
            }

            cv.MountingComplete = true;
            Puts($"[BerriesWanted v39.1][CREW_READY] tier={cv.Tier} mounted={cv.MountSuccesses}/{cv.WantedCrew} driver={(cv.Driver == null || cv.Driver.net == null ? "none" : cv.Driver.net.ID.ToString())}; chase released.");
        }

        private void SpawnCar(WantedState s, BasePlayer target, Vector3 pos, int tier)
        {
            if (tier == 5 || GetTotalWantedEntityCount() >= MaxWantedEntities) return;
            Vector3 roadSpawnPosition;
            Quaternion roadSpawnRotation;
            if (!TryGetSpacedRoadSpawnPoint(s, target, 260f, 420f, out roadSpawnPosition, out roadSpawnRotation, tier == 2 ? "SIDECAR" : "MODULAR_CAR", 42f)) return;
            pos = roadSpawnPosition;
            BaseVehicle veh = null;
            if (tier == 2)
            {
                veh = GameManager.server.CreateEntity("assets/content/vehicles/bikes/motorbike_sidecar.prefab", pos, roadSpawnRotation) as BaseVehicle;
                if (veh != null) veh.Spawn();
            }
            else
            {
                var car = GameManager.server.CreateEntity("assets/content/vehicles/modularcar/car_chassis_3module.entity.prefab", pos, roadSpawnRotation) as ModularCar;
                if (car != null)
                {
                    car.Spawn();
                    if (tier == 3)
                    {
                        var cockpit = ItemManager.CreateByName("vehicle.1mod.cockpit.with.engine");
                        var passengers = ItemManager.CreateByName("vehicle.2mod.passengers");
                        if (cockpit != null) car.TryAddModule(cockpit, 0);
                        if (passengers != null) car.TryAddModule(passengers, 1);
                    }
                    else if (tier == 4)
                    {
                        var cockpit = ItemManager.CreateByName("vehicle.1mod.cockpit.with.engine");
                        var camper = ItemManager.CreateByName("vehicle.2mod.passengers");
                        if (cockpit != null) car.TryAddModule(cockpit, 0);
                        if (camper != null) car.TryAddModule(camper, 1);
                    }
                    else if (tier == 6)
                    {
                        var cockpit = ItemManager.CreateByName("vehicle.1mod.cockpit.armored");
                        var engine = ItemManager.CreateByName("vehicle.1mod.engine");
                        var passengers = ItemManager.CreateByName("vehicle.1mod.passengers.armored");
                        // Required chassis order: engine at the front, armored cockpit in the middle,
                        // armored passenger module at the rear.
                        if (engine != null) car.TryAddModule(engine, 0);
                        if (cockpit != null) car.TryAddModule(cockpit, 1);
                        if (passengers != null) car.TryAddModule(passengers, 2);
                    }
                    veh = car;
                }
            }
            if (veh == null) return;
            s.Squad.Add(veh);
            var cv = new ChaseVeh { Veh = veh, Target = target, Tier = tier, State = 0, LastPosition = veh.transform.position, SpawnedAt = Time.realtimeSinceStartup, LastMovementAt = Time.realtimeSinceStartup };
            string pref = tier == 6 ? _heavySci : (s.Stars >= 4 || tier == 4 ? _rigSci : _roadSci);

            timer.Once(1.5f, () =>
            {
                if (veh == null || veh.IsDestroyed) return;
                EquipCar(veh, tier);
                int wantedCrew = tier == 2 ? 2 : 4;
                cv.WantedCrew = wantedCrew;
                var selectedSeats = GetWantedCrewSeats(veh, wantedCrew);
                var allSeatPoints = veh.allMountPoints;
                int totalSeatPoints = 0;
                foreach (var point in allSeatPoints) totalSeatPoints++;
                var childMounts = veh.GetComponentsInChildren<BaseMountable>();
                int childMountCount = childMounts == null ? 0 : childMounts.Length;
                Puts($"[BerriesWanted v39.1][SEAT_SCAN] tier={tier} vehicle={veh.ShortPrefabName} allMountPoints={totalSeatPoints} childMountables={childMountCount} selected={selectedSeats.Count}/{wantedCrew}");
                if (selectedSeats.Count < wantedCrew)
                {
                    foreach (var point in allSeatPoints)
                    {
                        if (point == null || point.mountable == null) continue;
                        Puts($"[BerriesWanted v39.1][SEAT_POINT] tier={tier} name={point.mountable.ShortPrefabName} driver={point.isDriver} id={(point.mountable.net == null ? "?" : point.mountable.net.ID.ToString())}");
                    }
                    Puts($"[BerriesWanted v39.1][SEAT_LAYOUT_FAILED] tier={tier} seatsFound={selectedSeats.Count}/{wantedCrew} allMountPoints={totalSeatPoints} childMountables={childMountCount}; vehicle removed instead of driving with an incomplete crew.");
                    s.Squad.Remove(veh);
                    KillWantedVehicle(veh);
                    return;
                }

                if (s.Squad.Count + selectedSeats.Count > MaxWantedEntitiesPerPlayer ||
                    GetTotalWantedEntityCount() + selectedSeats.Count > MaxWantedEntities)
                {
                    Puts($"[BerriesWanted v39.1][CREW_CAP_SKIP] tier={tier} playerEntities={s.Squad.Count} crew={selectedSeats.Count}; vehicle removed to protect server load.");
                    s.Squad.Remove(veh);
                    s.Cars.Remove(cv);
                    KillWantedVehicle(veh);
                    return;
                }

                for (int i = 0; i < selectedSeats.Count; i++)
                {
                    if (GetTotalWantedEntityCount() >= MaxWantedEntities || s.Squad.Count >= MaxWantedEntitiesPerPlayer) break;
                    var seat = selectedSeats[i];
                    var mount = seat.Mount;
                    if (mount == null || mount.IsDestroyed || mount.GetMounted() != null) continue;

                    // Wanted car crews at four stars and above use native Oil Rig scientists.
                    // Heavy scientists are kept for explicitly spawned heavy foot squads and sniper units.
                    string actualPrefab = pref;
                    Vector3 seatSpawn = mount.transform.position + Vector3.up * 0.15f;
                    var bot = GameManager.server.CreateEntity(actualPrefab, seatSpawn, mount.transform.rotation) as HumanNPC;
                    if (bot == null) continue;

                    SetWantedVisualProfile(bot, ResolveWantedVisualProfile(bot));
                    bot.Spawn();
                    // Disable vanilla stuck recovery: it can warp mounted/dismounted crew back to prefab spawn.
                    bot.CancelInvoke("CheckStuck");
                    RegisterWantedNpc(bot);
                    s.Squad.Add(bot); // Pending mounting bots count toward the global 200-entity limit.
                    float hp = tier == 6 ? 300f : (tier == 4 ? 150f : 120f);
                    bot.InitializeHealth(hp, hp);
                    DressSci(bot, tier, seat.IsDriver, string.Equals(actualPrefab, OilRigScientistPrefab, StringComparison.OrdinalIgnoreCase));
                    // Weapon attachments are independent from clothing, so 6-star heavy scientists also receive them.
                    ScheduleWantedWeaponMods(bot, tier);

                    cv.PendingMounts++;
                    timer.Once(0.1f, () => FinishCrewMount(cv, s, veh, mount, bot, seat.IsDriver, 0));
                }

                if (cv.PendingMounts == 0) FinalizeCrewMount(cv, s);
            });
            s.Cars.Add(cv);
        }
        private void SpawnSci(WantedState s, BasePlayer target, Vector3 ignoredPosition, float hp, int tier, bool isDriver, string prefabOverride = null)
        {
            if (s == null || target == null || !target.IsConnected ||
                s.Squad.Count >= MaxWantedEntitiesPerPlayer || GetTotalWantedEntityCount() >= MaxWantedEntities) return;
            Vector3 roadPosition;
            Quaternion roadRotation;
            if (!TryGetSpacedRoadSpawnPoint(s, target, 250f, 370f, out roadPosition, out roadRotation, "FOOT_SCIENTIST", 24f))
            {
                Puts("[BerriesWanted v39.1][FOOT_SPAWN_SKIPPED] No connected road point in the 250-370m ring; no scientist spawned in a field.");
                return;
            }
            Vector3 spawnPosition = GetGroundPos(roadPosition);
            string prefab = !string.IsNullOrEmpty(prefabOverride) ? prefabOverride :
                (tier == 6 ? _heavySci : (s.Stars >= 4 || tier == 4 ? _rigSci : _roadSci));
            var npc = GameManager.server.CreateEntity(prefab, spawnPosition, roadRotation) as HumanNPC;
            if (npc == null) return;
            SetWantedVisualProfile(npc, ResolveWantedVisualProfile(npc));
            npc.Spawn();
            // The plugin owns navigation for wanted scientists; vanilla CheckStuck can teleport them to spawn.
            npc.CancelInvoke("CheckStuck");
            RegisterWantedNpc(npc);
            npc.InitializeHealth(hp, hp);
            DressSci(npc, tier, isDriver, string.Equals(prefab, OilRigScientistPrefab, StringComparison.OrdinalIgnoreCase));
            ScheduleWantedWeaponMods(npc, tier);

            s.Squad.Add(npc);
            timer.Once(0.35f, () => ActivateWantedNpcNavigation(npc, target, "FOOT_SPAWN"));
            timer.Once(1.1f, () => ActivateWantedNpcNavigation(npc, target, "FOOT_SPAWN_RETRY"));
            Puts($"[BerriesWanted v39.1][FOOT_SPAWN_ROAD_OK] prefab={prefab} pos={spawnPosition} distance={GetHorizontalDistance(spawnPosition, target.transform.position):0.0}m.");
        }
        private void OnEntityTakeDamage(BaseCombatEntity e, HitInfo info)
        {
            BasePlayer victim = e as BasePlayer;
            if (victim == null || info == null) return;

            HumanNPC npcVictim = victim as HumanNPC;
            if (npcVictim != null && info.damageTypes != null)
            {
                foreach (KeyValuePair<ulong, WantedState> entry in _st)
                {
                    WantedState state = entry.Value;
                    if (state == null) continue;
                    bool parachuting = false;
                    foreach (WantedParachutist jumper in state.Parachutists)
                    {
                        if (jumper != null && jumper.Npc == npcVictim && jumper.Deployed)
                        {
                            parachuting = true;
                            break;
                        }
                    }
                    if (parachuting)
                    {
                        info.damageTypes.Scale(Rust.DamageType.Fall, 0f);
                        break;
                    }
                }
            }

            if (!victim.userID.IsSteamId()) return;
            bool fromPatrol = info.Initiator is PatrolHelicopter;
            bool fromAttackHeli = info.Initiator != null &&
                (info.Initiator.ShortPrefabName ?? string.Empty).ToLowerInvariant().Contains("attackhelicopter");
            if ((fromPatrol || fromAttackHeli) && GetSt(victim.userID).Stars >= 5)
                info.damageTypes.ScaleAll(0.45f);
        }
    }
}



