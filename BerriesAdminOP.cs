using System.Collections.Generic;
using System.Reflection;
using Oxide.Core;
using Oxide.Core.Plugins;
using Oxide.Game.Rust.Cui;
using UnityEngine;
using Random = UnityEngine.Random;
namespace Oxide.Plugins
{
    [Info("BerriesAdminOP", "HyperX", "27.3.0-beta1")]
    public class BerriesAdminOP : RustPlugin
    {
        private const string OpUI = "Berries_OP_UI";
        [PluginReference] private Plugin CopyPaste;
        private const string SavedBuildingsFile = "BerriesAdminOP_SavedBuildings";
        private Dictionary<ulong, List<string>> _savedBuildings = new Dictionary<ulong, List<string>>();
        private const ulong OwnerSteamId = 76561199705997204UL;
        private const string OpAccessDataFile = "BerriesAdminOP_Access";
        private HashSet<ulong> _opAccess = new HashSet<ulong>();

        private bool HasOpAccess(ulong userId)
        {
            return userId == OwnerSteamId || _opAccess.Contains(userId);
        }

        private void LoadOpAccess()
        {
            try
            {
                var saved = Interface.Oxide.DataFileSystem.ReadObject<HashSet<ulong>>(OpAccessDataFile);
                _opAccess = saved ?? new HashSet<ulong>();
                _opAccess.Remove(OwnerSteamId);
            }
            catch (System.Exception ex)
            {
                _opAccess = new HashSet<ulong>();
                PrintWarning("Не удалось загрузить список доступа OP: " + ex.Message);
            }
        }

        private void SaveOpAccess()
        {
            try
            {
                Interface.Oxide.DataFileSystem.WriteObject(OpAccessDataFile, _opAccess);
            }
            catch (System.Exception ex)
            {
                PrintError("Не удалось сохранить список доступа OP: " + ex.Message);
            }
        }

        [ChatCommand("opgrant")]
        private void CmdOpGrant(BasePlayer p, string command, string[] args)
        {
            if (p == null || p.userID != OwnerSteamId)
                return;

            ulong targetId;
            if (args == null || args.Length != 1 || !ulong.TryParse(args[0], out targetId) || args[0].Length != 17)
            {
                SendReply(p, "Использование: /opgrant <SteamID64>");
                return;
            }

            if (targetId == OwnerSteamId || !_opAccess.Add(targetId))
            {
                SendReply(p, "Этот игрок уже имеет доступ OP либо это владелец сервера.");
                return;
            }

            SaveOpAccess();
            SendReply(p, "Доступ к Berries OP выдан SteamID " + targetId + ". Игроку нужно написать /op.");
            var target = BasePlayer.FindByID(targetId);
            if (target != null && target.IsConnected)
                SendReply(target, "Вам выдан доступ к Berries OP. Напишите /op.");
        }

        [ChatCommand("oprevoke")]
        private void CmdOpRevoke(BasePlayer p, string command, string[] args)
        {
            if (p == null || p.userID != OwnerSteamId)
                return;

            ulong targetId;
            if (args == null || args.Length != 1 || !ulong.TryParse(args[0], out targetId) || args[0].Length != 17)
            {
                SendReply(p, "Использование: /oprevoke <SteamID64>");
                return;
            }

            if (!_opAccess.Remove(targetId))
            {
                SendReply(p, "У этого SteamID нет отдельного доступа OP.");
                return;
            }

            SaveOpAccess();
            var target = BasePlayer.FindByID(targetId);
            if (target != null && target.IsConnected)
                CuiHelper.DestroyUi(target, OpUI);
            SendReply(p, "Доступ к Berries OP отозван у SteamID " + targetId + ".");
        }
        private class ActCfg
        {
            public int Count = 1, Duration = 8, Power = 1, Speed = 45, ModeA = 0, ModeB = 0;
            public float Radius = 25f, Interval = 0.15f;
        }
        private Dictionary<string, ActCfg> _customCfg = new Dictionary<string, ActCfg>();
        private Dictionary<ulong, string> _editKey = new Dictionary<ulong, string>();
        private Dictionary<ulong, int> _tab = new Dictionary<ulong, int>(), _cfgAir = new Dictionary<ulong, int>(), _cfgHp = new Dictionary<ulong, int>(), _cfgRain = new Dictionary<ulong, int>(), _cfgRad = new Dictionary<ulong, int>();
        private List<BaseEntity> _spawned = new List<BaseEntity>();
        private HashSet<BaseEntity> _apocalypseSpawned = new HashSet<BaseEntity>();
        private int _activeSpawnTab = -1;
        private Dictionary<ulong, float> _lastActionTime = new Dictionary<ulong, float>();
        private const string SettingsDataFile = "BerriesAdminOP_Settings";

        private void Init()
        {
            LoadOpAccess();
            LoadSavedBuildings();
            try
            {
                var saved = Interface.Oxide.DataFileSystem.ReadObject<Dictionary<string, ActCfg>>(SettingsDataFile);
                if (saved != null)
                {
                    _customCfg = saved;
                    foreach (var key in new List<string>(_customCfg.Keys))
                        if (key.StartsWith("5_"))
                            _customCfg.Remove(key);
                }
            }
            catch (System.Exception ex)
            {
                PrintWarning("Не удалось загрузить настройки OP-панели: " + ex.Message);
            }
        }

        private void SaveActCfg()
        {
            try
            {
                var persistent = new Dictionary<string, ActCfg>();
                foreach (var entry in _customCfg)
                    if (!entry.Key.StartsWith("5_"))
                        persistent[entry.Key] = entry.Value;

                Interface.Oxide.DataFileSystem.WriteObject(SettingsDataFile, persistent);
            }
            catch (System.Exception ex)
            {
                PrintError("Не удалось сохранить настройки OP-панели: " + ex.Message);
            }
        }

        private void OnServerSave() { SaveActCfg(); SaveOpAccess(); SaveSavedBuildings(); }
        private void LoadSavedBuildings()
        {
            try
            {
                var saved = Interface.Oxide.DataFileSystem.ReadObject<Dictionary<ulong, List<string>>>(SavedBuildingsFile);
                _savedBuildings = saved ?? new Dictionary<ulong, List<string>>();
            }
            catch (System.Exception ex)
            {
                _savedBuildings = new Dictionary<ulong, List<string>>();
                PrintWarning("Не удалось загрузить сохранённые постройки: " + ex.Message);
            }
        }
        private void SaveSavedBuildings()
        {
            try { Interface.Oxide.DataFileSystem.WriteObject(SavedBuildingsFile, _savedBuildings); }
            catch (System.Exception ex) { PrintError("Не удалось сохранить постройки: " + ex.Message); }
        }
        private List<string> GetSavedBuildings(ulong userId)
        {
            List<string> list;
            if (!_savedBuildings.TryGetValue(userId, out list) || list == null)
                _savedBuildings[userId] = list = new List<string>();
            return list;
        }
        [ConsoleCommand("berries.house.save")]
        private void CmdHouseSave(ConsoleSystem.Arg arg)
        {
            var p = arg.Player();
            if (p == null || !HasOpAccess(p.userID)) return;
            if (CopyPaste == null)
            {
                SendReply(p, "<color=#ff6464>CopyPaste не установлен. Установите его, затем перезагрузите BerriesAdminOP.</color>");
                return;
            }
            var list = GetSavedBuildings(p.userID);
            if (list.Count >= 6)
            {
                SendReply(p, "<color=#ffcc66>Достигнут лимит: 6 сохранённых построек на игрока. Удали одну, чтобы сохранить новую.</color>");
                return;
            }
            string id = "berries_" + p.userID + "_" + (list.Count + 1);
            while (list.Contains(id)) id = "berries_" + p.userID + "_" + (list.Count + 2);
            object result = CopyPaste.Call("TryCopyFromSteamId", p.userID, id,
                new string[] { "method", "building", "radius", "3", "share", "false" },
                new System.Action(() =>
                {
                    if (!list.Contains(id)) list.Add(id);
                    SaveSavedBuildings();
                    if (p != null && p.IsConnected)
                    {
                        SendReply(p, "<color=#8ee6a5>Постройка сохранена!</color>");
                        DrawOp(p);
                    }
                }));
            if (result is string)
            {
                SendReply(p, "<color=#ff6464>Не удалось сохранить: " + result.ToString() + "</color>");
                return;
            }
            SendReply(p, "<color=#8ee6a5>Копирование началось. Подожди завершения.</color>");
        }
        [ConsoleCommand("berries.house.place")]
        private void CmdHousePlace(ConsoleSystem.Arg arg)
        {
            var p = arg.Player();
            if (p == null || !HasOpAccess(p.userID) || arg.Args == null || arg.Args.Length != 1 || CopyPaste == null) return;
            int index;
            if (!int.TryParse(arg.Args[0], out index)) return;
            var list = GetSavedBuildings(p.userID);
            if (index < 0 || index >= list.Count) return;
            Vector3 position = p.transform.position + p.eyes.HeadForward() * 5f;
            position.y = TerrainMeta.HeightMap.GetHeight(position);
            object result = CopyPaste.Call("TryPasteFromVector3", position, p.eyes.rotation.eulerAngles.y * Mathf.Deg2Rad,
                list[index], new string[] { "blockcollision", "3", "autoheight", "true", "stability", "true", "inventories", "false", "auth", "true" });
            if (result is string) SendReply(p, "<color=#ff6464>Не удалось установить: " + result.ToString() + "</color>");
            else SendReply(p, "<color=#8ee6a5>Запрос на установку отправлен.</color>");
        }
        [ConsoleCommand("berries.house.delete")]
        private void CmdHouseDelete(ConsoleSystem.Arg arg)
        {
            var p = arg.Player();
            if (p == null || !HasOpAccess(p.userID) || arg.Args == null || arg.Args.Length != 1) return;
            int index;
            if (!int.TryParse(arg.Args[0], out index)) return;
            var list = GetSavedBuildings(p.userID);
            if (index < 0 || index >= list.Count) return;
            list.RemoveAt(index);
            SaveSavedBuildings();
            DrawOp(p);
        }
        private HashSet<ulong> _noclipEnabled = new HashSet<ulong>();
        private HashSet<ulong> _cAmmo = new HashSet<ulong>(), _cBreak = new HashSet<ulong>(), _cSpeed = new HashSet<ulong>(), _cDmg5 = new HashSet<ulong>(), _cDmg50 = new HashSet<ulong>(), _cFarm = new HashSet<ulong>(), _cGhost = new HashSet<ulong>(), _cStats = new HashSet<ulong>(), _cJump = new HashSet<ulong>();
        private ActCfg GetActCfg(int t, int b)
        {
            string k = $"{t}_{b}";
            if (!_customCfg.ContainsKey(k))
            {
                int defCnt = 1;
                if (t == 0) { int[] c0 = { 1, 3, 5, 10, 1, 3, 1, 3, 1, 3, 1, 1, 1, 1, 6, 1, 1 }; defCnt = b < c0.Length ? c0[b] : 1; }
                else if (t == 1) { int[] c1 = { 1, 3, 5, 10, 1, 5, 15, 30, 50, 1, 1, 5, 15, 10, 12, 1, 1 }; defCnt = b < c1.Length ? c1[b] : 1; }
                else if (t == 2) { int[] c2 = { 12, 24, 36, 12, 24, 12, 12, 24, 36, 1, 5, 15, 30, 10, 20, 15, 15 }; defCnt = b < c2.Length ? c2[b] : 12; }
                else if (t == 3) { int[] c3 = { 1, 3, 5, 10, 1, 3, 1, 1, 3, 1, 1, 3, 1, 1, 1, 1, 1 }; defCnt = b < c3.Length ? c3[b] : 1; }
                else if (t == 4) { int[] c4 = { 5, 15, 30, 5, 15, 5, 20, 40, 5, 15, 30, 10, 25, 15, 15, 10, 1 }; defCnt = b < c4.Length ? c4[b] : 5; }
                else if (t == 5) { defCnt = b == 2 ? 150 : ((b == 1 || b == 4) ? 60 : (b == 5 || b == 14 ? 40 : 30)); }
                else if (t == 9) { defCnt = b == 1 ? 8 : (b == 2 ? 2 : 4); }
                int defSpd = (t == 0 || t == 1) ? 40 : (t == 5 ? 45 : 1);
                _customCfg[k] = new ActCfg { Count = defCnt, Speed = defSpd, Radius = t == 5 ? 45f : 15f };
            }
            if (_customCfg[k] == null)
                _customCfg[k] = new ActCfg();

            var cfg = _customCfg[k];
            cfg.Count = Mathf.Clamp(cfg.Count, 1, 300);
            cfg.Duration = Mathf.Clamp(cfg.Duration, 2, 60);
            cfg.Power = Mathf.Clamp(cfg.Power, 1, 15);
            cfg.Speed = Mathf.Clamp(cfg.Speed, 1, 150);
            cfg.Radius = Mathf.Clamp(cfg.Radius, 5f, 250f);
            cfg.Interval = Mathf.Clamp(cfg.Interval, 0.05f, 1.5f);
            cfg.ModeA = ((cfg.ModeA % 6) + 6) % 6;
            cfg.ModeB = ((cfg.ModeB % 3) + 3) % 3;
            return cfg;
        }
        private void OnServerInitialized() { timer.Every(0.25f, () => TickCheats()); }
        private void Unload()
        {
            SaveActCfg();
            SaveSavedBuildings();
            foreach (var p in BasePlayer.activePlayerList)
                CuiHelper.DestroyUi(p, OpUI);
            ClearTrackedEntities();
        }
        private int GetC(Dictionary<ulong, int> d, ulong id) => d.ContainsKey(id) ? d[id] : 0;
        private void TickCheats()
        {
            if (_cStats.Count == 0 && _cBreak.Count == 0 && _cSpeed.Count == 0 && _cJump.Count == 0)
                return;

            foreach (var p in BasePlayer.activePlayerList)
            {
                if (_cStats.Contains(p.userID) && p.metabolism != null) { p.health = 100f; p.metabolism.calories.value = 500f; p.metabolism.hydration.value = 500f; p.metabolism.radiation_poison.value = 0f; }
                if (_cBreak.Contains(p.userID) && p.inventory != null && p.inventory.containerBelt != null && p.inventory.containerWear != null) { foreach (var it in p.inventory.containerBelt.itemList) if (it.hasCondition) it.condition = it.maxCondition; foreach (var it in p.inventory.containerWear.itemList) if (it.hasCondition) it.condition = it.maxCondition; }
                if (_cSpeed.Contains(p.userID) && p.IsRunning()) { var rb = p.GetComponent<Rigidbody>(); if (rb != null) rb.AddForce(p.eyes.HeadForward() * 550f, ForceMode.Force); }
                if (_cJump.Contains(p.userID) && p.serverInput.WasJustPressed(BUTTON.JUMP)) { var rb = p.GetComponent<Rigidbody>(); if (rb != null) rb.AddForce(Vector3.up * 650f + p.eyes.HeadForward() * 250f, ForceMode.Impulse); }
            }
        }
        private void OnWeaponFired(BaseProjectile proj, BasePlayer p) { if (p != null && _cAmmo.Contains(p.userID)) { proj.primaryMagazine.contents = proj.primaryMagazine.capacity; proj.SendNetworkUpdateImmediate(); } }
        private void OnEntityTakeDamage(BaseCombatEntity e, HitInfo info) { if (info?.InitiatorPlayer == null) return; if (_cDmg50.Contains(info.InitiatorPlayer.userID)) info.damageTypes.ScaleAll(50f); else if (_cDmg5.Contains(info.InitiatorPlayer.userID)) info.damageTypes.ScaleAll(5f); }
        private void OnDispenserGather(ResourceDispenser d, BaseEntity e, Item item) { var p = e as BasePlayer; if (p != null && _cFarm.Contains(p.userID)) item.amount *= 10; }
        private object OnNpcTarget(BaseNpc npc, BaseEntity target) { var p = target as BasePlayer; if (p != null && _cGhost.Contains(p.userID)) return true; return null; }
        private object CanHelicopterTarget(PatrolHelicopterAI heli, BasePlayer p) { if (p != null && _cGhost.Contains(p.userID)) return false; return null; }
        private object CanBradleyApcTarget(BradleyAPC apc, BaseEntity target) { var p = target as BasePlayer; if (p != null && _cGhost.Contains(p.userID)) return false; return null; }
        private object CanHackCrate(BasePlayer p, HackableLockedCrate crate) { if (p != null && HasOpAccess(p.userID)) { crate.hackSeconds = HackableLockedCrate.requiredHackSeconds; crate.SendNetworkUpdateImmediate(); } return null; }
        private void TrackSpawned(BaseEntity entity, bool apocalypse = false)
        {
            if (entity == null)
                return;

            _spawned.Add(entity);
            if (apocalypse || _activeSpawnTab == 5)
                _apocalypseSpawned.Add(entity);
        }

        private void ClearOwnedEntities()
        {
            for (int i = _spawned.Count - 1; i >= 0; i--)
            {
                var entity = _spawned[i];
                if (_apocalypseSpawned.Contains(entity))
                    continue;

                if (entity != null && !entity.IsDestroyed)
                    entity.Kill();

                _spawned.RemoveAt(i);
            }
        }

        // При выгрузке удаляем только сущности, созданные этой панелью.
        // Это не затрагивает посторонние ящики, обломки и эффекты на сервере.
        private void ClearTrackedEntities()
        {
            for (int i = _spawned.Count - 1; i >= 0; i--)
            {
                var entity = _spawned[i];
                if (entity != null && !entity.IsDestroyed)
                    entity.Kill();
            }
            _spawned.Clear();
            _apocalypseSpawned.Clear();
        }

        // Удаляем только сущности, созданные этой панелью. Чужие объекты сервера не затрагиваются.
        private void ClearAll()
        {
            ClearTrackedEntities();
        }
        [ChatCommand("op")] private void CmdOp(BasePlayer p, string c, string[] a) { if (p != null && HasOpAccess(p.userID)) DrawOp(p); }
        [ConsoleCommand("berries.optab")]
        private void CmdTab(ConsoleSystem.Arg arg)
        {
            var p = arg.Player();
            int tab;
            if (p == null || !HasOpAccess(p.userID) || arg.Args == null ||
                arg.Args.Length != 1 || !int.TryParse(arg.Args[0], out tab) || tab < 0 || tab >= 14)
                return;

            _tab[p.userID] = tab;
            _editKey[p.userID] = "";
            DrawOp(p);
        }
        [ConsoleCommand("berries.opcfg")]
        private void CmdCfg(ConsoleSystem.Arg arg)
        {
            var p = arg.Player(); if (p == null || !HasOpAccess(p.userID) || arg.Args == null || arg.Args.Length != 2) return;
            int k, v;
            if (!int.TryParse(arg.Args[0], out k) || !int.TryParse(arg.Args[1], out v) || k < 0 || k > 3)
                return;
            if (k == 0) _cfgAir[p.userID] = v;
            else if (k == 1) _cfgHp[p.userID] = v;
            else if (k == 2) _cfgRain[p.userID] = v;
            else if (k == 3) _cfgRad[p.userID] = v;
            DrawOp(p);
        }
        // Видимые действия: повторяющиеся варианты количества объединены в одну кнопку.
        // Индексы команд остаются прежними, поэтому существующая логика действий сохраняется.
        private int[] GetVisibleButtons(int tab)
        {
            switch (tab)
            {
                case 0: return new[] { 0, 4, 6, 8, 10, 11, 12, 13, 14, 15, 16, 17 };
                case 1: return new[] { 0, 4, 9, 10, 13, 14, 15, 16, 17 };
                case 2: return new[] { 0, 3, 5, 6, 7, 8, 9, 10, 13, 14, 15, 16, 17 };
                case 3: return new[] { 0, 4, 6, 7, 9, 10, 12, 13, 14, 15, 16, 17 };
                case 4: return new[] { 0, 3, 5, 8, 11, 13, 14, 15, 16, 17 };
                case 5: return new[] { 0, 3, 5, 6, 7, 8, 9, 10, 12, 13, 14, 15, 16, 17 };
                case 9: return new[] { 0, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17 };
                default: return new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17 };
            }
        }

        [ConsoleCommand("berries.opdiag")]
        private void CmdOpDiag(ConsoleSystem.Arg arg)
        {
            var p = arg.Player();
            if (p == null || !HasOpAccess(p.userID) || arg.Args == null || arg.Args.Length != 1) return;
            int mode;
            if (!int.TryParse(arg.Args[0], out mode) || mode < 0 || mode > 2) return;
            int loaded = 0;
            string[] names = { "BerriesAdminOP", "BerriesWanted", "BerriesCore", "BerriesSkills", "BerriesSkins", "BerriesRacingCars", "BerriesKits", "BerriesRoadProbe" };
            var report = new System.Text.StringBuilder();
            report.AppendLine("[Berries Control] Диагностика");
            if (mode == 0 || mode == 2)
            {
                foreach (var name in names)
                {
                    bool ok = plugins.Find(name) != null;
                    if (ok) loaded++;
                    report.AppendLine((ok ? "[OK] " : "[--] ") + name);
                }
            }
            if (mode == 1)
            {
                report.AppendLine("Активных игроков: " + BasePlayer.activePlayerList.Count);
                report.AppendLine("Сущностей сервера: " + BaseNetworkable.serverEntities.Count);
                report.AppendLine("Память CLR: " + (System.GC.GetTotalMemory(false) / 1048576L) + " MB");
                report.AppendLine("Время сервера: " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            }
            if (mode == 2)
                report.AppendLine(plugins.Find("BerriesWanted") != null ? "BerriesWanted загружен; игровая логика требует отдельного теста." : "BerriesWanted НЕ загружен.");
            PrintWarning(report.ToString());
            SendReply(p, "Диагностика отправлена в консоль сервера. Загружено проверяемых плагинов: " + loaded + "/" + names.Length + ".");
            DrawOp(p);
        }
        private void DrawOp(BasePlayer p)
        {
            CuiHelper.DestroyUi(p, OpUI);
            int curTab = GetC(_tab, p.userID);
            string edit = _editKey.ContainsKey(p.userID) ? _editKey[p.userID] : "";
            bool settingsOpen = !string.IsNullOrEmpty(edit);
            var ui = new CuiElementContainer();

            ui.Add(new CuiPanel { Image = { Color = "0.025 0.027 0.032 0.99" }, RectTransform = { AnchorMin = "0.025 0.035", AnchorMax = "0.975 0.965" }, CursorEnabled = true }, "Overlay", OpUI);
            ui.Add(new CuiPanel { Image = { Color = "0.62 0.035 0.075 1" }, RectTransform = { AnchorMin = "0 0.925", AnchorMax = "1 1" } }, OpUI);
            ui.Add(new CuiLabel { Text = { Text = "BERRIES  /  ADMIN CONTROL", FontSize = 21, Align = TextAnchor.MiddleLeft, Color = "1 1 1 1" }, RectTransform = { AnchorMin = "0.025 0.925", AnchorMax = "0.70 1" } }, OpUI);
            ui.Add(new CuiLabel { Text = { Text = "CONTROL CENTER  •  27.2", FontSize = 11, Align = TextAnchor.MiddleRight, Color = "1 0.78 0.80 1" }, RectTransform = { AnchorMin = "0.70 0.925", AnchorMax = "0.94 1" } }, OpUI);
            ui.Add(new CuiButton { Button = { Close = OpUI, Color = "0.13 0.13 0.16 1" }, RectTransform = { AnchorMin = "0.95 0.938", AnchorMax = "0.985 0.985" }, Text = { Text = "×", FontSize = 21, Align = TextAnchor.MiddleCenter } }, OpUI);

            string[] tabs = { "АВИАЦИЯ", "ЧИНУКИ", "ЯЩИКИ", "ТЕХНИКА", "БОТЫ", "АПОКАЛИПСИС", "ЧИТЫ СЕБЕ", "ОРУЖИЕ", "РЕСУРСЫ", "ТУРЕЛИ / МИНЫ", "ПОГОДА / МИР", "ТЕЛЕПОРТ", "ТЕСТЫ АГЕНТА", "СОХР. ПОСТРОЙКИ" };
            string[] tabSub = { "AIR", "CHINOOK", "CRATES", "VEHICLES", "NPC", "CHAOS", "PLAYER", "WEAPONS", "ITEMS", "DEFENSE", "WORLD", "TELEPORT", "DIAGNOSTICS", "BUILDINGS" };

            // Left navigation rail
            ui.Add(new CuiPanel { Image = { Color = "0.055 0.058 0.066 1" }, RectTransform = { AnchorMin = "0.012 0.025", AnchorMax = "0.222 0.91" } }, OpUI, OpUI + "_Nav");
            ui.Add(new CuiLabel { Text = { Text = "РАЗДЕЛЫ", FontSize = 14, Align = TextAnchor.MiddleLeft, Color = "0.88 0.88 0.90 1" }, RectTransform = { AnchorMin = "0.08 0.94", AnchorMax = "0.92 0.995" } }, OpUI + "_Nav");
            for (int i = 0; i < 14; i++)
            {
                float top = 0.925f - i * 0.0615f;
                string col = i == curTab ? "0.58 0.035 0.075 1" : "0.085 0.088 0.10 1";
                ui.Add(new CuiButton { Button = { Command = $"berries.optab {i}", Color = col }, RectTransform = { AnchorMin = $"0.055 {top - 0.066f}", AnchorMax = $"0.945 {top}" }, Text = { Text = $"{i + 1:00}   {tabs[i]}\n      {tabSub[i]}", FontSize = 13, Align = TextAnchor.MiddleLeft, Color = i == curTab ? "1 1 1 1" : "0.78 0.79 0.82 1" } }, OpUI + "_Nav");
            }

            if (curTab == 13)
            {
                ui.Add(new CuiPanel { Image = { Color = "0.055 0.058 0.066 1" }, RectTransform = { AnchorMin = "0.245 0.055", AnchorMax = "0.98 0.815" } }, OpUI, OpUI + "_SavedBuildings");
                ui.Add(new CuiLabel { Text = { Text = "СОХРАНЁННЫЕ ПОСТРОЙКИ", FontSize = 20, Align = TextAnchor.MiddleLeft, Color = "1 1 1 1" }, RectTransform = { AnchorMin = "0.03 0.84", AnchorMax = "0.97 0.96" } }, OpUI + "_SavedBuildings");
                ui.Add(new CuiLabel { Text = { Text = "Наведи прицел на здание и нажми «СОХРАНИТЬ». Установка появится перед тобой. Нужен плагин CopyPaste.", FontSize = 11, Align = TextAnchor.MiddleLeft, Color = "0.75 0.78 0.82 1" }, RectTransform = { AnchorMin = "0.03 0.75", AnchorMax = "0.97 0.84" } }, OpUI + "_SavedBuildings");
                ui.Add(new CuiButton { Button = { Command = "berries.house.save", Color = "0.16 0.42 0.27 1" }, RectTransform = { AnchorMin = "0.03 0.62", AnchorMax = "0.43 0.72" }, Text = { Text = "СОХРАНИТЬ ПОСТРОЙКУ ПЕРЕД СОБОЙ", FontSize = 12, Align = TextAnchor.MiddleCenter } }, OpUI + "_SavedBuildings");
                ui.Add(new CuiLabel { Text = { Text = CopyPaste == null ? "СТАТУС: CopyPaste НЕ УСТАНОВЛЕН" : "СТАТУС: CopyPaste ПОДКЛЮЧЁН", FontSize = 12, Align = TextAnchor.MiddleLeft, Color = CopyPaste == null ? "1 0.45 0.45 1" : "0.55 0.9 0.65 1" }, RectTransform = { AnchorMin = "0.47 0.62", AnchorMax = "0.97 0.72" } }, OpUI + "_SavedBuildings");
                var houses = GetSavedBuildings(p.userID);
                ui.Add(new CuiLabel { Text = { Text = "МОИ СОХРАНЕНИЯ (" + houses.Count + ")", FontSize = 14, Align = TextAnchor.MiddleLeft, Color = "0.9 0.9 0.92 1" }, RectTransform = { AnchorMin = "0.03 0.52", AnchorMax = "0.97 0.60" } }, OpUI + "_SavedBuildings");
                int shown = Mathf.Min(houses.Count, 6);
                for (int i = 0; i < shown; i++)
                {
                    float y = 0.49f - i * 0.075f;
                    ui.Add(new CuiLabel { Text = { Text = "ПОСТРОЙКА №" + (i + 1), FontSize = 12, Align = TextAnchor.MiddleLeft, Color = "0.88 0.89 0.92 1" }, RectTransform = { AnchorMin = "0.04 " + (y - 0.01f), AnchorMax = "0.40 " + (y + 0.055f) } }, OpUI + "_SavedBuildings");
                    ui.Add(new CuiButton { Button = { Command = "berries.house.place " + i, Color = "0.13 0.38 0.24 1" }, RectTransform = { AnchorMin = "0.43 " + (y - 0.005f), AnchorMax = "0.68 " + (y + 0.055f) }, Text = { Text = "УСТАНОВИТЬ", FontSize = 11, Align = TextAnchor.MiddleCenter } }, OpUI + "_SavedBuildings");
                    ui.Add(new CuiButton { Button = { Command = "berries.house.delete " + i, Color = "0.38 0.13 0.16 1" }, RectTransform = { AnchorMin = "0.70 " + (y - 0.005f), AnchorMax = "0.92 " + (y + 0.055f) }, Text = { Text = "УДАЛИТЬ", FontSize = 11, Align = TextAnchor.MiddleCenter } }, OpUI + "_SavedBuildings");
                }
                if (houses.Count == 0)
                    ui.Add(new CuiLabel { Text = { Text = "Пока нет сохранённых построек.", FontSize = 13, Align = TextAnchor.MiddleCenter, Color = "0.58 0.60 0.64 1" }, RectTransform = { AnchorMin = "0.05 0.22", AnchorMax = "0.95 0.45" } }, OpUI + "_SavedBuildings");
                else if (houses.Count > 6)
                    ui.Add(new CuiLabel { Text = { Text = "Показаны первые 6 сохранений.", FontSize = 10, Align = TextAnchor.MiddleLeft, Color = "0.6 0.62 0.66 1" }, RectTransform = { AnchorMin = "0.04 0.06", AnchorMax = "0.9 0.14" } }, OpUI + "_SavedBuildings");
                CuiHelper.AddUi(p, ui);
                return;
            }
            if (curTab == 12)
            {
                ui.Add(new CuiPanel { Image = { Color = "0.055 0.058 0.066 1" }, RectTransform = { AnchorMin = "0.245 0.055", AnchorMax = "0.98 0.815" } }, OpUI, OpUI + "_AgentDiag");
                ui.Add(new CuiLabel { Text = { Text = "BERRIES CONTROL  /  ДИАГНОСТИКА", FontSize = 19, Align = TextAnchor.MiddleLeft, Color = "1 1 1 1" }, RectTransform = { AnchorMin = "0.03 0.84", AnchorMax = "0.97 0.96" } }, OpUI + "_AgentDiag");
                ui.Add(new CuiLabel { Text = { Text = "Локальный агент Windows не подключён к серверу автоматически. Этот раздел проверяет серверную часть и плагины.", FontSize = 11, Align = TextAnchor.MiddleLeft, Color = "0.72 0.74 0.78 1" }, RectTransform = { AnchorMin = "0.03 0.73", AnchorMax = "0.97 0.84" } }, OpUI + "_AgentDiag");
                ui.Add(new CuiButton { Button = { Command = "berries.opdiag 0", Color = "0.16 0.20 0.24 1" }, RectTransform = { AnchorMin = "0.04 0.56", AnchorMax = "0.48 0.69" }, Text = { Text = "ПРОВЕРИТЬ ПЛАГИНЫ", FontSize = 14, Align = TextAnchor.MiddleCenter } }, OpUI + "_AgentDiag");
                ui.Add(new CuiButton { Button = { Command = "berries.opdiag 1", Color = "0.16 0.20 0.24 1" }, RectTransform = { AnchorMin = "0.52 0.56", AnchorMax = "0.96 0.69" }, Text = { Text = "СВОДКА СЕРВЕРА", FontSize = 14, Align = TextAnchor.MiddleCenter } }, OpUI + "_AgentDiag");
                ui.Add(new CuiButton { Button = { Command = "berries.opdiag 2", Color = "0.58 0.035 0.075 1" }, RectTransform = { AnchorMin = "0.04 0.37", AnchorMax = "0.96 0.50" }, Text = { Text = "ПРОВЕРИТЬ BERRIES WANTED", FontSize = 14, Align = TextAnchor.MiddleCenter } }, OpUI + "_AgentDiag");
                ui.Add(new CuiLabel { Text = { Text = "Результаты проверок выводятся в игровой чат и серверную консоль. Проверки не создают и не удаляют игровые сущности.", FontSize = 12, Align = TextAnchor.UpperLeft, Color = "0.78 0.80 0.83 1" }, RectTransform = { AnchorMin = "0.04 0.12", AnchorMax = "0.96 0.31" } }, OpUI + "_AgentDiag");
                CuiHelper.AddUi(p, ui);
                return;
            }
            string[][] btns = {
                new[] { "ПАТРУЛЬНЫЙ ВЕРТОЛЁТ", "ПАТРУЛЬНЫЙ ВЕРТОЛЁТ", "ПАТРУЛЬНЫЙ ВЕРТОЛЁТ", "ПАТРУЛЬНЫЙ ВЕРТОЛЁТ", "МИНИКОПТЕР", "МИНИКОПТЕР", "БОЕВОЙ ВЕРТОЛЁТ", "БОЕВОЙ ВЕРТОЛЁТ", "ВОЗДУШНЫЙ ШАР", "ВОЗДУШНЫЙ ШАР", "УРОНИТЬ ВСЕ ВЕРТОЛЁТЫ", "УДАЛИТЬ ВСЕ МИНИКИ", "ВЗОРВАТЬ ВСЕ ВЕРТОЛЁТЫ", "ВЕРТОЛЁТ НАД ГОЛОВОЙ", "ЭСКАДРИЛЬЯ В НЕБЕ", "ПОДЖЕЧЬ ВСЕ ВЕРТОЛЁТЫ", "УДАЛИТЬ ОБЛОМКИ", "ОЧИСТИТЬ ВСЁ" },
                new[] { "ЧИНУК CH47", "ЧИНУК CH47", "ЧИНУК CH47", "ЧИНУК CH47", "КРЕЙТ ЧИНУКА", "КРЕЙТ ЧИНУКА", "КРЕЙТ ЧИНУКА", "КРЕЙТ ЧИНУКА", "КРЕЙТ ЧИНУКА", "ВЗЛОМАТЬ ВСЕ КРЕЙТЫ", "ЯЩИК С НЕФТЯНКИ", "ЯЩИК С НЕФТЯНКИ", "ЯЩИК С НЕФТЯНКИ", "ДОЖДЬ ИЗ КРЕЙТОВ", "КРУГ ИЗ КРЕЙТОВ", "УРОНИТЬ ВСЕ ЧИНУКИ", "УДАЛИТЬ ВСЕ КРЕЙТЫ", "ОЧИСТИТЬ ВСЁ" },
                new[] { "КРУГ ЭЛИТНЫХ ЯЩИКОВ", "КРУГ ЭЛИТНЫХ ЯЩИКОВ", "КРУГ ЭЛИТНЫХ ЯЩИКОВ", "КРУГ ВОЕННЫХ ЯЩИКОВ", "КРУГ ВОЕННЫХ ЯЩИКОВ", "КРУГ 12 МЕДИЦИНСКИХ", "КРУГ 12 ПОДВОДНЫХ", "КРУГ 24 БОЧЕК", "КРУГ 36 НЕФТЕБОЧЕК", "АИРДРОП", "АИРДРОП", "АИРДРОП", "АИРДРОП", "ЭЛИТНЫЕ ЯЩИКИ", "ВОЕННЫЕ ЯЩИКИ", "ЯЩИКИ ИНСТРУМЕНТОВ", "ЯЩИКИ ЕДЫ", "ОЧИСТИТЬ ВСЁ" },
                new[] { "ТАНК БРЭДЛИ", "ТАНК БРЭДЛИ", "ТАНК БРЭДЛИ", "ТАНК БРЭДЛИ", "ГОНОЧНЫЙ ПИКАП X2.5", "3 ГОНОЧНЫХ ПИКАПА", "БРОНЕВИК СПЕЦНАЗА", "МОТОЦИКЛ С КОЛЯСКОЙ", "МОТОЦИКЛ С КОЛЯСКОЙ", "ВЕЛОСИПЕД", "СНЕГОХОД", "СНЕГОХОД", "МОТОРНАЯ ЛОДКА", "РИБ-КАТЕР", "ПОДВОДНАЯ ЛОДКА", "ЛОШАДЬ", "ВЗОРВАТЬ ВСЕ БРЭДЛИ", "ОЧИСТИТЬ ВСЁ" },
                new[] { "УЧЁНЫЕ ДОРОГИ", "УЧЁНЫЕ ДОРОГИ", "УЧЁНЫЕ ДОРОГИ", "УЧЁНЫЕ НЕФТЯНКИ", "УЧЁНЫЕ НЕФТЯНКИ", "ПУГАЛА-УБИЙЦЫ", "ПУГАЛА-УБИЙЦЫ", "ПУГАЛА-УБИЙЦЫ", "МЕДВЕДИ", "МЕДВЕДИ", "МЕДВЕДИ", "ВОЛКИ", "ВОЛКИ", "КАБАНЫ", "ОЛЕНИ", "БЕЛЫЕ МЕДВЕДИ", "УБИТЬ ВСЕХ БОТОВ", "ОЧИСТИТЬ ВСЁ" },
                new[] { "СПАВН ДОЖДЯ РАКЕТ", "СПАВН ДОЖДЯ РАКЕТ", "СПАВН ДОЖДЯ РАКЕТ", "ДОЖДЬ ИЗ C4", "ДОЖДЬ ИЗ C4", "ГРАНАТНЫЙ ДОЖДЬ F1", "БОМБАРДИРОВКА ЗАЖИГАТЕЛЯМИ", "ДОЖДЬ ИЗ БОЧЕК", "МИННОЕ ПОЛЕ", "ПОЛЕ КАПКАНОВ", "ВЗРЫВ ВОКРУГ СЕБЯ", "МЕГА-ВЗРЫВ", "ДЫМОВАЯ ЗАВЕСА", "ФЕЙЕРВЕРК В НЕБЕ", "СНЕЖНЫЙ БУРАН", "ВЗОРВАТЬ ВСЕ МАШИНЫ", "ОГНЕННЫЙ КРУГ", "ОЧИСТИТЬ СОЗДАННОЕ" },
                new[] { "БЕСКОНЕЧНЫЕ ПАТРОНЫ", "НЕЛОМАЕМОЕ ОРУЖИЕ", "СУПЕР-СКОРОСТЬ БЕГА", "МЕГА-ПРЫЖОК В НЕБО", "УРОН ОРУЖИЯ X5", "УРОН ОРУЖИЯ X50 (ВАНШОТ)", "МГНОВЕННЫЙ ФАРМ X10", "НЕВИДИМОСТЬ ОТ БОТОВ", "БЕСКОНЕЧНЫЕ ХП/ЕДА", "ВЫЛЕЧИТЬ СЕБЯ НА 100%", "СНЯТЬ ВСЮ РАДИАЦИЮ", "ВКЛЮЧИТЬ GOD MODE", "ВЫКЛЮЧИТЬ GOD MODE", "ВКЛЮЧИТЬ NOCLIP", "ВЫКЛЮЧИТЬ NOCLIP", "СНЯТЬ СВОЙ РОЗЫСК", "ВЫДАТЬ 6★ РОЗЫСКА", "ОТКЛЮЧИТЬ/ВКЛЮЧИТЬ РОЗЫСК" },
                new[] { "ФИОЛЕТОВЫЕ ПАТРОНЫ x1000", "ПУЛЕМЁТ M249 + 1000", "СНАЙПЕРКА L96 + 8X", "АК-47 + ОБВЕСЫ + 1000", "LR-300 + ОБВЕСЫ + 1000", "HMLMG + 1000 ПАТРОНОВ", "SPAS-12 + 500 ПАТРОНОВ", "C4 x100 ШТУК", "РАКЕТНИЦА + 100 РАКЕТ", "СКОРОСТНЫЕ РАКЕТЫ x100", "ЗАЖИГАТЕЛЬНЫЕ РАКЕТЫ x100", "ГРАНАТОМЁТ + 100 ГРАНАТ", "ОГНЕМЁТ + 5000 ТОПЛИВА", "САЧЕЛИ x100 ШТУК", "ГРАНАТЫ F1 x100", "БОЕВОЙ НОЖ + БЛОЧНЫЙ ЛУК", "ВСЕ ОБВЕСЫ НА ОРУЖИЕ", "ОЧИСТИТЬ ИНВЕНТАРЬ" },
                new[] { "БРОНЯ ДЖАГГЕРНАУТА", "МВК БРОНЯ + ОДЕЖДА", "ДОРОЖНАЯ БРОНЯ + ОДЕЖДА", "ХАЗМАТ + АПТЕЧКИ x30", "100 000 ДЕРЕВА", "100 000 КАМНЯ", "100 000 МЕТАЛЛА", "25 000 МВК", "50 000 СКРАПА", "10 000 ТОПЛИВА", "5 000 ПОРОХА", "5 000 ВЗРЫВЧАТКИ", "ВСЕ КОМПОНЕНТЫ x200", "ВСЕ КАРТОЧКИ ДОСТУПА", "50 БОЛЬШИХ АПТЕЧЕК", "100 МЕД. ШПРИЦОВ", "ГОНОЧНЫЕ ДЕТАЛИ X2.5", "СИГНАЛЬНАЯ РАКЕТА" },
                new[] { "АВТО-ТУРЕЛИ С ПОЛНЫМ БК", "АВТО-ТУРЕЛИ С ПОЛНЫМ БК", "ПВО (SAM SITE)", "ОГНЕННЫЕ ТУРЕЛИ", "ГАНТРАПЫ", "КРУГ ИЗ КАМЕННЫХ СТЕН", "КРУГ ИЗ ВНЕШНИХ СТЕН", "ШКАФ С РЕСУРСАМИ", "ВЕРСТАК 3 УРОВНЯ", "ПЕРЕРАБОТЧИК ПЕРЕД СОБОЙ", "НЕФТЕПЕРЕГОННЫЙ ЗАВОД", "БОЛЬШАЯ ПЕЧЬ", "СПАЛЬНИК", "РЕМОНТНЫЙ ВЕРСТАК", "МИНИКОПТЕР", "УДАЛИТЬ ВСЕ ТУРЕЛИ", "ЗАПРАВИТЬ ВСЕ ПВО", "ОЧИСТИТЬ ВСЁ" },
                new[] { "УТРО (08:00)", "ПОЛДЕНЬ (12:00)", "ЗАКАТ (19:30)", "ПОЛНОЧЬ (00:00)", "ЯСНОЕ НЕБО", "ГУСТОЙ ТУМАН", "СИЛЬНЫЙ ЛИВЕНЬ", "ГРОЗА И ШТОРМ", "УБРАТЬ ВЕСЬ ТУМАН", "УБРАТЬ ВЕСЬ ДОЖДЬ", "ОБЫЧНАЯ ГРАВИТАЦИЯ", "ЛУННАЯ ГРАВИТАЦИЯ (0.3)", "НЕВЕСОМОСТЬ (0.1)", "ТЯЖЁЛАЯ ГРАВИТАЦИЯ (2.0)", "СОХРАНИТЬ МИР (SAVE)", "ПЕРЕЗАГРУЗИТЬ ПЛАГИНЫ", "ОТКЛЮЧИТЬ АНТИЧИТ", "ОЧИСТИТЬ ОБЛОМКИ" },
                new[] { "ТП: БОЛЬШАЯ НЕФТЯНКА", "ТП: МАЛАЯ НЕФТЯНКА", "ТП: КОСМОДРОМ", "ТП: ВОЕННЫЕ ТУННЕЛИ", "ТП: АЭРОПОРТ", "ТП: ЭЛЕКТРОСТАНЦИЯ", "ТП: ОЧИСТНЫЕ", "ТП: ЦЕНТР КАРТЫ (0,0)", "ТП: НА ВЫСОТУ 300М", "ТП: НА 100М ВПЕРЁД", "ВЫЛЕЧИТЬ ВСЕХ ИГРОКОВ", "ВКЛЮЧИТЬ СКИНЫ (LOAD)", "ВЫКЛЮЧИТЬ СКИНЫ (UNLOAD)", "ОТКРЫТЬ МЕНЮ /KIT", "ОТКРЫТЬ МЕНЮ /SKIN", "УСТАНОВИТЬ СТУЛ В ПИКАП", "СНЯТЬ РОЗЫСК ВСЕМ", "ОЧИСТИТЬ ВСЁ" }
            };

            bool[] cVals = { _cAmmo.Contains(p.userID), _cBreak.Contains(p.userID), _cSpeed.Contains(p.userID), _cJump.Contains(p.userID), _cDmg5.Contains(p.userID), _cDmg50.Contains(p.userID), _cFarm.Contains(p.userID), _cGhost.Contains(p.userID), _cStats.Contains(p.userID) };
            int[] visibleButtons = GetVisibleButtons(curTab);
            float contentLeft = 0.245f;
            float contentRight = 0.975f;
            float contentWidth = contentRight - contentLeft;
            int cols = 2;
            int rows = (visibleButtons.Length + cols - 1) / cols;
            float gapY = rows > 8 ? 0.006f : 0.012f;
            float cardH = Mathf.Min(0.087f, (0.735f - (rows - 1) * gapY) / rows);
            float stepY = cardH + gapY;

            ui.Add(new CuiLabel { Text = { Text = tabs[curTab], FontSize = 20, Align = TextAnchor.MiddleLeft, Color = "1 1 1 1" }, RectTransform = { AnchorMin = "0.245 0.86", AnchorMax = "0.97 0.915" } }, OpUI);
            ui.Add(new CuiLabel { Text = { Text = "Выбери действие. Параметры находятся рядом с кнопкой.", FontSize = 12, Align = TextAnchor.MiddleLeft, Color = "0.62 0.63 0.67 1" }, RectTransform = { AnchorMin = "0.245 0.825", AnchorMax = "0.97 0.865" } }, OpUI);

            if (!settingsOpen)
            for (int n = 0; n < visibleButtons.Length; n++)
            {
                int b = visibleButtons[n];
                int col = n % cols, row = n / cols;
                float cellW = (contentWidth - (cols - 1) * 0.012f) / cols;
                float x0 = contentLeft + col * (cellW + 0.012f);
                float yTop = 0.805f - row * stepY;
                float yBottom = yTop - cardH;
                string label = btns[curTab][b];
                bool enabled = curTab == 6 && b < 9 && cVals[b];
                string cardColor = enabled ? "0.20 0.055 0.075 1" : "0.085 0.088 0.098 1";
                if (b == 17 && curTab != 6 && curTab != 7 && curTab != 8 && curTab != 10) cardColor = "0.25 0.035 0.055 1";
                ui.Add(new CuiPanel { Image = { Color = cardColor }, RectTransform = { AnchorMin = $"{x0} {yBottom}", AnchorMax = $"{x0 + cellW} {yTop}" } }, OpUI, $"{OpUI}_Card_{n}");
                float gearW = (curTab == 6 || curTab == 10 || curTab == 11 || b == 17) ? 0f : 0.105f;
                float actionRight = 0.97f - gearW;
                ui.Add(new CuiButton { Button = { Command = $"berries.opact {curTab} {b}", Color = "0.12 0.12 0.14 1" }, RectTransform = { AnchorMin = "0.018 0.10", AnchorMax = $"{actionRight:F3} 0.90" }, Text = { Text = (curTab == 6 && b < 9 ? label + (enabled ? "  •  ВКЛЮЧЕНО" : "  •  ВЫКЛЮЧЕНО") : label), FontSize = 14, Align = TextAnchor.MiddleLeft, Color = "0.97 0.97 0.98 1" } }, $"{OpUI}_Card_{n}");
                if (gearW > 0f)
                    ui.Add(new CuiButton { Button = { Command = $"berries.opgear {curTab} {b}", Color = "0.58 0.035 0.075 1" }, RectTransform = { AnchorMin = "0.875 0.10", AnchorMax = "0.975 0.90" }, Text = { Text = "⚙", FontSize = 19, Align = TextAnchor.MiddleCenter } }, $"{OpUI}_Card_{n}");
            }

            if (settingsOpen)
            {
                string[] pts = edit.Split('_');
                int et, eb;
                if (pts.Length == 2 && int.TryParse(pts[0], out et) && int.TryParse(pts[1], out eb) && et >= 0 && et < 12 && eb >= 0 && eb < 18)
                {
                    var ac = GetActCfg(et, eb);
                    ui.Add(new CuiPanel { Image = { Color = "0.055 0.058 0.066 1" }, RectTransform = { AnchorMin = "0.245 0.055", AnchorMax = "0.98 0.815" } }, OpUI, OpUI + "_Gear");
                    ui.Add(new CuiPanel { Image = { Color = "0.58 0.035 0.075 1" }, RectTransform = { AnchorMin = "0 0.91", AnchorMax = "1 1" } }, OpUI + "_Gear");
                    ui.Add(new CuiLabel { Text = { Text = "НАСТРОЙКИ ДЕЙСТВИЯ", FontSize = 15, Align = TextAnchor.MiddleLeft, Color = "1 1 1 1" }, RectTransform = { AnchorMin = "0.05 0.91", AnchorMax = "0.88 1" } }, OpUI + "_Gear");
                    ui.Add(new CuiLabel { Text = { Text = btns[et][eb], FontSize = 12, Align = TextAnchor.MiddleLeft, Color = "0.90 0.90 0.92 1" }, RectTransform = { AnchorMin = "0.05 0.84", AnchorMax = "0.95 0.91" } }, OpUI + "_Gear");
                    ui.Add(new CuiButton { Button = { Command = "berries.opgearclose", Color = "0.16 0.16 0.18 1" }, RectTransform = { AnchorMin = "0.87 0.925", AnchorMax = "0.97 0.985" }, Text = { Text = "×", FontSize = 18, Align = TextAnchor.MiddleCenter } }, OpUI + "_Gear");

                    int[] settingRows = GetSettingRows(et);
                    for (int r = 0; r < settingRows.Length; r++)
                    {
                        int rowId = settingRows[r];
                        string[] options = GetSettingOptions(et, rowId);
                        int selected = GetSettingOptionIndex(et, rowId, ac);
                        string rowLabel = GetSettingLabel(et, rowId, ac);
                        float rowTop = 0.81f - r * 0.103f;
                        float rowBottom = rowTop - 0.091f;
                        ui.Add(new CuiPanel { Image = { Color = "0.075 0.078 0.088 1" }, RectTransform = { AnchorMin = $"0.025 {rowBottom}", AnchorMax = $"0.975 {rowTop}" } }, OpUI + "_Gear");
                        ui.Add(new CuiLabel { Text = { Text = rowLabel, FontSize = 11, Align = TextAnchor.MiddleLeft, Color = "0.95 0.95 0.96 1" }, RectTransform = { AnchorMin = $"0.04 {rowBottom + 0.025f}", AnchorMax = $"0.30 {rowTop - 0.025f}" } }, OpUI + "_Gear");
                        float optionsLeft = 0.305f;
                        float optionsWidth = 0.665f;
                        float optionGap = 0.004f;
                        float optionW = (optionsWidth - (options.Length - 1) * optionGap) / options.Length;
                        for (int oi = 0; oi < options.Length; oi++)
                        {
                            float x0 = optionsLeft + oi * (optionW + optionGap);
                            string optionColor = oi == selected ? "0.62 0.035 0.075 1" : "0.16 0.17 0.19 1";
                            ui.Add(new CuiButton { Button = { Command = $"berries.opgearpick {rowId} {oi}", Color = optionColor }, RectTransform = { AnchorMin = $"{x0:F4} {rowBottom + 0.015f}", AnchorMax = $"{x0 + optionW:F4} {rowTop - 0.015f}" }, Text = { Text = options[oi], FontSize = options.Length > 8 ? 8 : 9, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" } }, OpUI + "_Gear");
                        }
                    }
                    ui.Add(new CuiButton { Button = { Command = $"berries.opact {et} {eb}", Color = "0.66 0.035 0.085 1" }, RectTransform = { AnchorMin = "0.06 0.025", AnchorMax = "0.94 0.095" }, Text = { Text = "ВЫПОЛНИТЬ ДЕЙСТВИЕ  ▶", FontSize = 14, Align = TextAnchor.MiddleCenter } }, OpUI + "_Gear");
                }
            }
            CuiHelper.AddUi(p, ui);
        }
        [ConsoleCommand("berries.opgear")]
        private void CmdGear(ConsoleSystem.Arg arg)
        {
            var p = arg.Player();
            int tab, btn;
            if (p == null || !HasOpAccess(p.userID) || arg.Args == null ||
                arg.Args.Length != 2 || !int.TryParse(arg.Args[0], out tab) ||
                !int.TryParse(arg.Args[1], out btn) || tab < 0 || tab >= 12 ||
                btn < 0 || btn >= 18)
                return;

            _editKey[p.userID] = $"{tab}_{btn}";
            DrawOp(p);
        }
        [ConsoleCommand("berries.opgearclose")] private void CmdGearClose(ConsoleSystem.Arg arg) { var p = arg.Player(); if (p != null && HasOpAccess(p.userID)) { _editKey[p.userID] = ""; DrawOp(p); } }
        private int[] GetSettingRows(int tab)
        {
            if (tab == 5) return new[] { 6, 0, 1, 2, 3, 4, 5 };
            if (tab == 3) return new[] { 0, 2, 6, 7, 5 };
            if (tab == 0) return new[] { 0, 2, 6, 4, 5 };
            if (tab == 1 || tab == 2) return new[] { 0, 6, 4, 5 };
            if (tab == 4) return new[] { 0, 2, 6, 7, 5 };
            if (tab == 9) return new[] { 0, 6, 2, 5 };
            return new[] { 2 };
        }

        private string[] GetSettingOptions(int tab, int row)
        {
            if (row == 0) return tab == 5 ? new[] { "10", "20", "30", "50", "75", "100", "150", "300" } : new[] { "1", "5", "10", "20", "30", "50", "100", "300" };
            if (row == 1) return new[] { "2с", "5с", "8с", "10с", "15с", "20с", "30с", "45с", "60с" };
            if (row == 2) return new[] { "x1", "x2", "x3", "x4", "x5", "x8", "x10", "x15" };
            if (row == 3) return new[] { "0.05", "0.1", "0.15", "0.2", "0.3", "0.5", "0.75", "1.0", "1.5" };
            if (row == 4) return new[] { "10", "20", "30", "40", "45", "50", "60", "80", "100", "120", "150" };
            if (row == 5) return new[] { "5м", "10м", "15м", "25м", "35м", "45м", "50м", "75м", "100м", "150м", "200м", "250м" };
            if (row == 6)
            {
                if (tab == 5) return new[] { "РАКЕТЫ", "HV", "ЗАЖИГ.", "C4", "F1", "БОЧКИ" };
                if (tab == 1 || tab == 2) return new[] { "ОБЫЧНЫЙ", "БЫСТРЫЙ", "МИГ" };
                if (tab == 4 || tab == 9) return new[] { "УЧЁНЫЙ", "MP5", "M249" };
                return new[] { "ПЕРЕД", "ОКЕАН", "СЛУЧАЙНО" };
            }
            if (row == 7) return tab == 3 ? new[] { "СТАНДАРТ", "УСКОРЕННЫЙ", "ШКВАЛ" } : new[] { "ПЕРЕД", "ОКЕАН", "СЛУЧАЙНО" };
            return new[] { "1" };
        }

        private string GetSettingLabel(int tab, int row, ActCfg ac)
        {
            if (row == 0) return "КОЛИЧЕСТВО  •  " + ac.Count;
            if (row == 1) return "ДЛИТЕЛЬНОСТЬ  •  " + ac.Duration + " сек";
            if (row == 2) return "МОЩНОСТЬ  •  x" + ac.Power;
            if (row == 3) return "ИНТЕРВАЛ  •  " + ac.Interval.ToString("0.00") + " сек";
            if (row == 4) return "СКОРОСТЬ / ВЫСОТА  •  " + ac.Speed;
            if (row == 5) return "РАДИУС  •  " + ac.Radius.ToString("0") + " м";
            if (row == 6)
            {
                if (tab == 5) return "ТИП СНАРЯДА";
                if (tab == 1 || tab == 2) return "РЕЖИМ ВЗЛОМА";
                if (tab == 4 || tab == 9) return "ВООРУЖЕНИЕ";
                return "ТОЧКА СПАВНА";
            }
            return tab == 3 ? "РЕЖИМ ОГНЯ" : "РЕЖИМ СПАВНА";
        }

        private int GetSettingOptionIndex(int tab, int row, ActCfg ac)
        {
            string[] opts = GetSettingOptions(tab, row);
            float value = row == 0 ? ac.Count : row == 1 ? ac.Duration : row == 2 ? ac.Power : row == 3 ? ac.Interval : row == 4 ? ac.Speed : row == 5 ? ac.Radius : row == 6 ? ac.ModeA : ac.ModeB;
            float best = float.MaxValue;
            int bestIndex = 0;
            for (int i = 0; i < opts.Length; i++)
            {
                string raw = opts[i].Replace("с", "").Replace("м", "").Replace("x", "").Replace(",", ".");
                float candidate;
                if (!float.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out candidate)) candidate = i;
                float distance = System.Math.Abs(candidate - value);
                if (distance < best) { best = distance; bestIndex = i; }
            }
            if (row == 6) return Mathf.Clamp(ac.ModeA, 0, opts.Length - 1);
            if (row == 7) return Mathf.Clamp(ac.ModeB, 0, opts.Length - 1);
            return bestIndex;
        }

        private void ApplySettingOption(int tab, int row, int option, ActCfg ac)
        {
            string[] opts = GetSettingOptions(tab, row);
            option = Mathf.Clamp(option, 0, opts.Length - 1);
            string raw = opts[option].Replace("с", "").Replace("м", "").Replace("x", "").Replace(",", ".");
            float number;
            if (row == 6) { ac.ModeA = option; return; }
            if (row == 7) { ac.ModeB = option; return; }
            if (!float.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out number)) return;
            if (row == 0) ac.Count = (int)number;
            else if (row == 1) ac.Duration = (int)number;
            else if (row == 2) ac.Power = (int)number;
            else if (row == 3) ac.Interval = number;
            else if (row == 4) ac.Speed = (int)number;
            else if (row == 5) ac.Radius = number;
        }

        [ConsoleCommand("berries.opgearpick")]
        private void CmdGearPick(ConsoleSystem.Arg arg)
        {
            var p = arg.Player();
            if (p == null || !HasOpAccess(p.userID) || arg.Args == null || arg.Args.Length != 2 || !_editKey.ContainsKey(p.userID)) return;
            string[] parts = _editKey[p.userID].Split('_');
            int tab, btn, row, option;
            if (parts.Length != 2 || !int.TryParse(parts[0], out tab) || !int.TryParse(parts[1], out btn) ||
                !int.TryParse(arg.Args[0], out row) || !int.TryParse(arg.Args[1], out option) || tab < 0 || tab >= 12 || btn < 0 || btn >= 18 || System.Array.IndexOf(GetSettingRows(tab), row) < 0) return;
            var ac = GetActCfg(tab, btn);
            ApplySettingOption(tab, row, option, ac);
            if (tab != 5) SaveActCfg();
            DrawOp(p);
        }

        private HashSet<string> _missingItemWarnings = new HashSet<string>();

        private void GiveItemSafe(BasePlayer player, string shortname, int amount)
        {
            if (player == null || string.IsNullOrEmpty(shortname) || amount <= 0)
                return;

            var item = ItemManager.CreateByName(shortname, amount);
            if (item == null)
            {
                if (_missingItemWarnings.Add(shortname))
                    PrintWarning("Не удалось выдать предмет: " + shortname + ". Проверьте shortname для текущей версии Rust.");
                return;
            }

            player.GiveItem(item);
        }

        private Vector3 GetPosByMode(BasePlayer p, int mode, float up) { float h = World.Size * 0.48f; if (mode == 1) { float a = Random.Range(0f, 360f) * Mathf.Deg2Rad; Vector3 v = new Vector3(Mathf.Cos(a) * h, 0, Mathf.Sin(a) * h); v.y = TerrainMeta.HeightMap.GetHeight(v) + up; return v; } if (mode == 2) { Vector3 r = new Vector3(Random.Range(-h * 0.7f, h * 0.7f), 0, Random.Range(-h * 0.7f, h * 0.7f)); r.y = TerrainMeta.HeightMap.GetHeight(r) + up; return r; } Vector3 f = p.transform.position + p.eyes.HeadForward() * 14f; f.y = TerrainMeta.HeightMap.GetHeight(f) + up; return f; }
        private void SpawnCustom(BasePlayer p, string pf, ActCfg ac, float up, int mode = 0)
        {
            if (p == null || ac == null || string.IsNullOrEmpty(pf)) return;
            int total = Mathf.Clamp(ac.Count, 1, 300);
            bool apocalypse = _activeSpawnTab == 5;
            SpawnCustomBatch(p, pf, ac, up, mode, 0, total, apocalypse);
        }

        private void SpawnCustomBatch(BasePlayer p, string pf, ActCfg ac, float up, int mode, int created, int total, bool apocalypse)
        {
            if (p == null || p.IsDestroyed || GameManager.server == null) return;
            int batch = Mathf.Min(5, total - created);
            for (int i = 0; i < batch; i++)
            {
                Vector3 pos = GetPosByMode(p, mode % 3, up) + new Vector3(Random.Range(-ac.Radius, ac.Radius), 0, Random.Range(-ac.Radius, ac.Radius));
                pos.y = TerrainMeta.HeightMap.GetHeight(pos) + up;
                var entity = GameManager.server.CreateEntity(pf, pos, Quaternion.identity);
                if (entity == null) continue;
                entity.Spawn();
                var combat = entity as BaseCombatEntity;
                if (combat != null && ac.Power > 1)
                {
                    float hp = combat.MaxHealth() * ac.Power;
                    combat.InitializeHealth(hp, hp);
                }
                var crate = entity as HackableLockedCrate;
                if (crate != null)
                    crate.hackSeconds = ac.ModeA % 3 == 0 ? HackableLockedCrate.requiredHackSeconds : (ac.ModeA % 3 == 1 ? HackableLockedCrate.requiredHackSeconds - 15f : 0f);
                var npc = entity as HumanNPC;
                if (npc != null && npc.inventory != null && npc.inventory.containerBelt != null && ac.ModeA % 3 > 0)
                {
                    var weapon = ItemManager.CreateByName(ac.ModeA % 3 == 1 ? "smg.mp5" : "lmg.m249");
                    if (weapon != null)
                    {
                        npc.inventory.containerBelt.Clear();
                        weapon.MoveToContainer(npc.inventory.containerBelt, 0);
                        npc.UpdateActiveItem(weapon.uid);
                    }
                }
                TrackSpawned(entity, apocalypse);
            }
            int next = created + batch;
            if (next < total)
                timer.Once(0.05f, () => SpawnCustomBatch(p, pf, ac, up, mode, next, total, apocalypse));
        }

        private void SpawnRainProjectile(BasePlayer p, string prefab, int index, int total, float radius, float speed, int power, float interval, Vector3 origin)
        {
            if (index >= total || GameManager.server == null) return;
            var projectile = GameManager.server.CreateEntity(prefab, origin + new Vector3(Random.Range(-radius, radius), 55f, Random.Range(-radius, radius)), Quaternion.Euler(90f, 0, 0));
            if (projectile != null)
            {
                projectile.Spawn();
                TrackSpawned(projectile, true);
                var serverProjectile = projectile.GetComponent<ServerProjectile>();
                if (serverProjectile != null) serverProjectile.InitializeVelocity(Vector3.down * speed);
                var explosive = projectile as TimedExplosive;
                if (explosive != null && power > 1)
                {
                    explosive.explosionRadius *= Mathf.Min(3f, 1f + power * 0.2f);
                    foreach (var damage in explosive.damageTypes) damage.amount *= power;
                }
            }
            if (index + 1 < total)
                timer.Once(Mathf.Max(0.05f, interval), () => SpawnRainProjectile(p, prefab, index + 1, total, radius, speed, power, interval, origin));
        }
        [ConsoleCommand("berries.opact")]
        private void CmdOpAct(ConsoleSystem.Arg arg)
        {
            var p = arg.Player(); if (p == null || !HasOpAccess(p.userID) || arg.Args == null || arg.Args.Length != 2) return;
            int tab, btn;
            if (!int.TryParse(arg.Args[0], out tab) || !int.TryParse(arg.Args[1], out btn) ||
                tab < 0 || tab >= 12 || btn < 0 || btn >= 18)
                return;

            var ac = GetActCfg(tab, btn);

            float now = Time.realtimeSinceStartup;
            float last;
            if (_lastActionTime.TryGetValue(p.userID, out last) && now - last < 0.25f)
                return;
            _lastActionTime[p.userID] = now;

            _activeSpawnTab = tab;
            if (btn == 17 && tab != 6 && tab != 7 && tab != 8 && tab != 10)
            {
                if (tab == 5) ClearAll();
                else ClearOwnedEntities();
                return;
            }
            if (tab == 0) { if (btn == 10) { foreach (var h in BaseNetworkable.serverEntities) (h as PatrolHelicopter)?.Hurt(99999f); return; } if (btn == 11) { foreach (var m in BaseNetworkable.serverEntities) if (m is Minicopter && !m.IsDestroyed) m.Kill(); return; } if (btn == 12) { foreach (var h in BaseNetworkable.serverEntities) if (h is PatrolHelicopter && !h.IsDestroyed) h.Kill(); return; } if (btn == 16) { ClearOwnedEntities(); return; } if (btn == 13) { var heli = GameManager.server.CreateEntity("assets/prefabs/npc/patrol helicopter/patrolhelicopter.prefab", p.transform.position + Vector3.up * 45f, Quaternion.identity); if (heli != null) { heli.Spawn(); TrackSpawned(heli); } return; } if (btn == 14) { SpawnCustom(p, "assets/prefabs/npc/patrol helicopter/patrolhelicopter.prefab", ac, Mathf.Max(45f, ac.Speed), 2); return; } if (btn == 15) { foreach (var h in BaseNetworkable.serverEntities) { var heli = h as PatrolHelicopter; if (heli != null && !heli.IsDestroyed) Effect.server.Run("assets/bundled/prefabs/fireball.prefab", heli.transform.position); } return; } string pf = (btn == 4 || btn == 5) ? "assets/content/vehicles/minicopter/minicopter.entity.prefab" : ((btn == 6 || btn == 7) ? "assets/content/vehicles/attackhelicopter/attackhelicopter.entity.prefab" : ((btn == 8 || btn == 9) ? "assets/prefabs/deployable/hot air balloon/hotairballoon.prefab" : "assets/prefabs/npc/patrol helicopter/patrolhelicopter.prefab")); SpawnCustom(p, pf, ac, (btn == 4 || btn == 5) ? 1.5f : ac.Speed, ac.ModeA); }
            else if (tab == 1) { if (btn == 9) { foreach (var c in BaseNetworkable.serverEntities) { var hc = c as HackableLockedCrate; if (hc != null) { hc.hackSeconds = HackableLockedCrate.requiredHackSeconds; hc.SendNetworkUpdateImmediate(); } } return; } if (btn == 15) { foreach (var c in BaseNetworkable.serverEntities) (c as CH47Helicopter)?.Hurt(99999f); return; } if (btn == 16) { foreach (var ent in BaseNetworkable.serverEntities) { var crate = ent as HackableLockedCrate; if (crate != null && !crate.IsDestroyed) crate.Kill(); } return; } string pf = !(btn >= 4) ? "assets/prefabs/npc/ch47/ch47scientists.entity.prefab" : (btn >= 10 && !(btn >= 13) ? "assets/bundled/prefabs/radtown/crate_elite.prefab" : "assets/prefabs/deployable/chinooklockedcrate/codelockedhackablecrate.prefab"); SpawnCustom(p, pf, ac, !(btn >= 4) ? ac.Speed : (btn == 13 ? ac.Speed : 1f), 0); }
            else if (tab == 2) { string[] pfs = { "crate_elite", "crate_elite", "crate_elite", "crate_normal", "crate_normal", "crate_medical", "crate_underwater_advanced", "loot_barrel_1", "oil_barrel", "supply_drop", "supply_drop", "supply_drop", "supply_drop", "crate_elite", "crate_normal", "crate_tools", "crate_food_1" }; SpawnCustom(p, pfs[btn] == "supply_drop" ? "assets/prefabs/misc/supply drop/supply_drop.prefab" : $"assets/bundled/prefabs/radtown/{pfs[btn]}.prefab", ac, pfs[btn] == "supply_drop" ? ac.Speed : 0.4f, 0); }
            else if (tab == 3) { if (btn == 4 || btn == 5) { for (int i = 0; i != ac.Count; i++) rust.RunClientCommand(p, "chat.say", "/racecar"); return; } if (btn == 16) { foreach (var b in BaseNetworkable.serverEntities) (b as BradleyAPC)?.Hurt(99999f); return; } string[] pfs = { "assets/prefabs/npc/m2bradley/bradleyapc.prefab", "assets/prefabs/npc/m2bradley/bradleyapc.prefab", "assets/prefabs/npc/m2bradley/bradleyapc.prefab", "assets/prefabs/npc/m2bradley/bradleyapc.prefab", "", "", "assets/content/vehicles/modularcar/car_chassis_3module.entity.prefab", "assets/content/vehicles/bikes/motorbike_sidecar.prefab", "assets/content/vehicles/bikes/motorbike_sidecar.prefab", "assets/content/vehicles/bikes/pedalbike.prefab", "assets/content/vehicles/snowmobiles/snowmobile.prefab", "assets/content/vehicles/snowmobiles/snowmobile.prefab", "assets/content/vehicles/boats/rowboat/rowboat.prefab", "assets/content/vehicles/boats/rhib/rhib.prefab", "assets/content/vehicles/submarine/submarineduo.entity.prefab", "assets/rust.ai/nextai/testridablehorse.prefab", "" }; if (!string.IsNullOrEmpty(pfs[btn])) SpawnCustom(p, pfs[btn], ac, 1f, ac.ModeA); }
            else if (tab == 4) { if (btn == 16) { foreach (var n in BaseNetworkable.serverEntities) if (n is BaseNpc && !n.IsDestroyed) n.Kill(); return; } string[] pfs = { "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_roam.prefab", "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_roam.prefab", "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_roam.prefab", "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_oilrig.prefab", "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_oilrig.prefab", "assets/prefabs/npc/scarecrow/scarecrow.prefab", "assets/prefabs/npc/scarecrow/scarecrow.prefab", "assets/prefabs/npc/scarecrow/scarecrow.prefab", "assets/rust.ai/agents/bear/bear.prefab", "assets/rust.ai/agents/bear/bear.prefab", "assets/rust.ai/agents/bear/bear.prefab", "assets/rust.ai/agents/wolf/wolf.prefab", "assets/rust.ai/agents/wolf/wolf.prefab", "assets/rust.ai/agents/boar/boar.prefab", "assets/rust.ai/agents/stag/stag.prefab", "assets/rust.ai/agents/bear/polarbear.prefab", "" }; if (!string.IsNullOrEmpty(pfs[btn])) SpawnCustom(p, pfs[btn], ac, 0.3f, ac.ModeB); }
            else if (tab == 5) { string[] rp = { "assets/prefabs/ammo/rocket/rocket_basic.prefab", "assets/prefabs/ammo/rocket/rocket_hv.prefab", "assets/prefabs/ammo/rocket/rocket_fire.prefab", "assets/prefabs/tools/c4/explosive.timed.deployed.prefab", "assets/prefabs/weapons/f1 grenade/grenade.f1.deployed.prefab", "assets/bundled/prefabs/radtown/oil_barrel.prefab" }; if (!(btn >= 8)) { string rpf = rp[btn <= 2 ? (ac.ModeA % 6) : (btn <= 4 ? 3 : (btn == 5 ? 4 : (btn == 6 ? 2 : 5)))]; float st = Mathf.Max(0.05f, Mathf.Min(ac.Interval, ac.Duration / (float)Mathf.Max(1, ac.Count))); SpawnRainProjectile(p, rpf, 0, Mathf.Clamp(ac.Count, 1, 300), ac.Radius, ac.Speed, ac.Power, st, p.transform.position); } else if (btn == 8) SpawnCustom(p, "assets/prefabs/deployable/landmine/landmine.prefab", ac, 0.2f, 0); else if (btn == 9) SpawnCustom(p, "assets/prefabs/deployable/bear trap/beartrap.prefab", ac, 0.2f, 0); else if (btn == 10 || btn == 11) { int blastCount = Mathf.Clamp(ac.Count, 1, 25); for (int i = 0; i < blastCount; i++) { Vector3 blastPos = p.transform.position + new Vector3(Random.Range(-ac.Radius, ac.Radius), 1f, Random.Range(-ac.Radius, ac.Radius)); Effect.server.Run("assets/prefabs/ammo/rocket/rocket_explosion.prefab", blastPos); } } else if (btn == 12) SpawnCustom(p, "assets/bundled/prefabs/fx/smoke_signal_full.prefab", ac, 0.5f, 0); else if (btn == 13) SpawnCustom(p, "assets/prefabs/deployable/fireworks/mortarchampagne.prefab", ac, 0.5f, 0); else if (btn == 14) SpawnCustom(p, "assets/prefabs/misc/xmas/snowball/snowball.projectile.prefab", ac, 15f, 0); else if (btn == 15) { foreach (var v in BaseNetworkable.serverEntities) (v as BaseVehicle)?.Hurt(99999f); } else if (btn == 16) SpawnCustom(p, "assets/bundled/prefabs/fireball.prefab", ac, 0.5f, 0); }
            else if (tab == 6) { HashSet<ulong>[] sets = { _cAmmo, _cBreak, _cSpeed, _cJump, _cDmg5, _cDmg50, _cFarm, _cGhost, _cStats }; if (!(btn >= 9)) { if (sets[btn].Contains(p.userID)) sets[btn].Remove(p.userID); else sets[btn].Add(p.userID); DrawOp(p); } else if (btn == 9) { p.health = 100f; p.metabolism.calories.value = 500f; p.metabolism.hydration.value = 500f; } else if (btn == 10) p.metabolism.radiation_poison.value = 0f; else if (btn == 11) rust.RunClientCommand(p, "god 1"); else if (btn == 12) rust.RunClientCommand(p, "god 0"); else if (btn == 13) { if (_noclipEnabled.Add(p.userID)) rust.RunClientCommand(p, "noclip"); } else if (btn == 14) { if (_noclipEnabled.Remove(p.userID)) rust.RunClientCommand(p, "noclip"); } else if (btn == 15) rust.RunClientCommand(p, "chat.say", "/clearwanted"); else if (btn == 16) rust.RunClientCommand(p, "chat.say", "/wanted 6"); else if (btn == 17) rust.RunClientCommand(p, "chat.say", "/nowanted"); }
            else if (tab == 7) { for (int m = 0; m != ac.Power; m++) { if (btn == 0) { var am = ItemManager.CreateByName("ammo.rifle.explosive", 1000); if (am != null) { am.name = "ФИОЛЕТОВЫЕ РАКЕТНЫЕ ПАТРОНЫ 5.56"; am.skin = 3037282680; p.GiveItem(am); } } else if (btn == 1) { GiveItemSafe(p, "lmg.m249", 1); GiveItemSafe(p, "ammo.rifle", 1000); } else if (btn == 2) { GiveItemSafe(p, "rifle.l96", 1); GiveItemSafe(p, "weapon.mod.8x.scope", 1); GiveItemSafe(p, "ammo.rifle.hv", 200); } else if (btn == 3) { GiveItemSafe(p, "rifle.ak", 1); GiveItemSafe(p, "weapon.mod.holosight", 1); GiveItemSafe(p, "ammo.rifle", 1000); } else if (btn == 4) { GiveItemSafe(p, "rifle.lr300", 1); GiveItemSafe(p, "weapon.mod.holosight", 1); GiveItemSafe(p, "ammo.rifle", 1000); } else if (btn == 5) { GiveItemSafe(p, "hmlmg", 1); GiveItemSafe(p, "ammo.rifle", 1000); } else if (btn == 6) { GiveItemSafe(p, "shotgun.spas12", 1); GiveItemSafe(p, "ammo.shotgun.slug", 500); } else if (btn == 7) GiveItemSafe(p, "explosive.timed", 100); else if (btn == 8) { GiveItemSafe(p, "rocket.launcher", 1); GiveItemSafe(p, "ammo.rocket.basic", 100); } else if (btn == 9) GiveItemSafe(p, "ammo.rocket.hv", 100); else if (btn == 10) GiveItemSafe(p, "ammo.rocket.fire", 100); else if (btn == 11) { GiveItemSafe(p, "multiplegrenadelauncher", 1); GiveItemSafe(p, "ammo.grenadelauncher.he", 100); } else if (btn == 12) { GiveItemSafe(p, "flamethrower", 1); GiveItemSafe(p, "lowgradefuel", 5000); } else if (btn == 13) GiveItemSafe(p, "explosive.satchel", 100); else if (btn == 14) GiveItemSafe(p, "grenade.f1", 100); else if (btn == 15) { GiveItemSafe(p, "knife.combat", 1); GiveItemSafe(p, "bow.compound", 1); GiveItemSafe(p, "arrow.hv", 200); } else if (btn == 16) { GiveItemSafe(p, "weapon.mod.holosight", 2); GiveItemSafe(p, "weapon.mod.lasersight", 2); GiveItemSafe(p, "weapon.mod.silencer", 2); GiveItemSafe(p, "weapon.mod.8x.scope", 2); } else if (btn == 17) { p.inventory.Strip(); break; } } }
            else if (tab == 8) { for (int m = 0; m != ac.Power; m++) { if (btn == 0) { GiveItemSafe(p, "heavy.plate.helmet", 1); GiveItemSafe(p, "heavy.plate.jacket", 1); GiveItemSafe(p, "heavy.plate.pants", 1); } else if (btn == 1) { GiveItemSafe(p, "metal.facemask", 1); GiveItemSafe(p, "metal.plate.torso", 1); GiveItemSafe(p, "roadsign.kilt", 1); GiveItemSafe(p, "hoodie", 1); GiveItemSafe(p, "pants", 1); GiveItemSafe(p, "shoes.boots", 1); } else if (btn == 2) { GiveItemSafe(p, "coffeecan.helmet", 1); GiveItemSafe(p, "roadsign.jacket", 1); GiveItemSafe(p, "roadsign.kilt", 1); GiveItemSafe(p, "hoodie", 1); GiveItemSafe(p, "pants", 1); } else if (btn == 3) { GiveItemSafe(p, "hazmatsuit", 1); GiveItemSafe(p, "largemedkit", 30); } else if (btn == 4) GiveItemSafe(p, "wood", 100000); else if (btn == 5) GiveItemSafe(p, "stones", 100000); else if (btn == 6) GiveItemSafe(p, "metal.fragments", 100000); else if (btn == 7) GiveItemSafe(p, "metal.refined", 25000); else if (btn == 8) GiveItemSafe(p, "scrap", 50000); else if (btn == 9) GiveItemSafe(p, "lowgradefuel", 10000); else if (btn == 10) GiveItemSafe(p, "gunpowder", 5000); else if (btn == 11) GiveItemSafe(p, "explosives", 5000); else if (btn == 12) { GiveItemSafe(p, "techparts", 200); GiveItemSafe(p, "gears", 200); GiveItemSafe(p, "metalspring", 200); GiveItemSafe(p, "metalpipe", 200); } else if (btn == 13) { GiveItemSafe(p, "keycard_green", 5); GiveItemSafe(p, "keycard_blue", 5); GiveItemSafe(p, "keycard_red", 5); } else if (btn == 14) GiveItemSafe(p, "largemedkit", 50); else if (btn == 15) GiveItemSafe(p, "syringe.medical", 100); else if (btn == 16) { rust.RunClientCommand(p, "chat.say", "/race"); break; } else if (btn == 17) GiveItemSafe(p, "supply.signal", 1); } }
            else if (tab == 9) { if (btn == 0 || btn == 1) { string[] tw = { "rifle.ak", "lmg.m249", "rifle.l96" }; string wn = tw[ac.ModeA % 3]; for (int i = 0; i != ac.Count; i++) { float a = i * (360f / Mathf.Max(1, ac.Count)) * Mathf.Deg2Rad; Vector3 tp = p.transform.position + new Vector3(Mathf.Cos(a) * ac.Radius, 0, Mathf.Sin(a) * ac.Radius); tp.y = TerrainMeta.HeightMap.GetHeight(tp); var t = GameManager.server.CreateEntity("assets/prefabs/npc/autoturret/autoturret_deployed.prefab", tp, Quaternion.identity) as AutoTurret; if (t != null) { t.Spawn(); t.authorizedPlayers.Add(p.userID); t.inventory.AddItem(ItemManager.FindItemDefinition(wn), 1); t.inventory.AddItem(ItemManager.FindItemDefinition("ammo.rifle"), ac.Power * 500); t.InitiateStartup(); TrackSpawned(t); } } } else if (btn == 2) SpawnCustom(p, "assets/prefabs/npc/sam_site_turret/sam_site_turret_deployed.prefab", ac, 0.3f, 0); else if (btn == 3) SpawnCustom(p, "assets/prefabs/npc/flame turret/flameturret.deployed.prefab", ac, 0.3f, 0); else if (btn == 4) SpawnCustom(p, "assets/prefabs/deployable/single shot trap/guntrap.deployed.prefab", ac, 0.3f, 0); else if (btn == 5) { for (int i = 0; i != 12; i++) { float a = i * 30f * Mathf.Deg2Rad; Vector3 wp = p.transform.position + new Vector3(Mathf.Cos(a) * ac.Radius, 0, Mathf.Sin(a) * ac.Radius); wp.y = TerrainMeta.HeightMap.GetHeight(wp); var w = GameManager.server.CreateEntity("assets/prefabs/building/wall.external.high.stone/wall.external.high.stone.prefab", wp, Quaternion.LookRotation(wp - p.transform.position)); if (w != null) { w.Spawn(); TrackSpawned(w); } } } else if (btn == 6) { for (int i = 0; i != 12; i++) { float a = i * 30f * Mathf.Deg2Rad; Vector3 wp = p.transform.position + new Vector3(Mathf.Cos(a) * ac.Radius, 0, Mathf.Sin(a) * ac.Radius); wp.y = TerrainMeta.HeightMap.GetHeight(wp); var w = GameManager.server.CreateEntity("assets/prefabs/building/wall.external.high/wall.external.high.prefab", wp, Quaternion.LookRotation(wp - p.transform.position)); if (w != null) { w.Spawn(); TrackSpawned(w); } } } else if (btn == 7) SpawnCustom(p, "assets/prefabs/deployable/tool cupboard/cupboard.tool.deployed.prefab", ac, 0.2f, 0); else if (btn == 8) SpawnCustom(p, "assets/prefabs/deployable/tier 3 workbench/workbench3.deployed.prefab", ac, 0.2f, 0); else if (btn == 9) SpawnCustom(p, "assets/bundled/prefabs/static/recycler_static.prefab", ac, 0.2f, 0); else if (btn == 10) SpawnCustom(p, "assets/prefabs/deployable/oil refinery/refinery_small_deployed.prefab", ac, 0.2f, 0); else if (btn == 11) SpawnCustom(p, "assets/prefabs/deployable/furnace.large/furnace.large.prefab", ac, 0.2f, 0); else if (btn == 12) SpawnCustom(p, "assets/prefabs/deployable/sleepingbag/sleepingbag_leather_deployed.prefab", ac, 0.2f, 0); else if (btn == 13) SpawnCustom(p, "assets/prefabs/deployable/repair bench/repairbench_deployed.prefab", ac, 0.2f, 0); else if (btn == 14) SpawnCustom(p, "assets/content/vehicles/minicopter/minicopter.entity.prefab", ac, 1.5f, 0); else if (btn == 15) { foreach (var t in BaseNetworkable.serverEntities) if (t is AutoTurret && !t.IsDestroyed) t.Kill(); } else if (btn == 16) { var ammoDef = ItemManager.FindItemDefinition("ammo.rocket.sam"); if (ammoDef != null) foreach (var ent in BaseNetworkable.serverEntities) { var sam = ent as BaseEntity; if (sam == null || sam.IsDestroyed || !sam.ShortPrefabName.Contains("sam_site")) continue; var field = sam.GetType().GetField("inventory", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic); var container = field == null ? null : field.GetValue(sam) as ItemContainer; if (container != null) { container.AddItem(ammoDef, 24); sam.SendNetworkUpdateImmediate(); } } } }
            else if (tab == 10) { string[] cmds = { "env.time 8", "env.time 12", "env.time 19.5", "env.time 0", "weather.clear_chance 1", "weather.fog 1", "weather.rain 1", "weather.storm 1", "weather.fog 0", "weather.rain 0", "physics.gravity -9.81", "physics.gravity -3.0", "physics.gravity -1.0", "physics.gravity -20.0", "server.save", "oxide.reload *", "antihack.enabled false", "" }; if (btn == 17) ClearOwnedEntities(); else ConsoleSystem.Run(ConsoleSystem.Option.Server, cmds[btn]); }
            else if (tab == 11) { if (btn == 7) { Vector3 c = Vector3.zero; c.y = TerrainMeta.HeightMap.GetHeight(c) + 2f; p.Teleport(c); } else if (btn == 8) p.Teleport(p.transform.position + Vector3.up * 300f); else if (btn == 9) { Vector3 fwd = p.transform.position + p.eyes.HeadForward() * 100f; fwd.y = TerrainMeta.HeightMap.GetHeight(fwd) + 2f; p.Teleport(fwd); } else if (btn == 10) { foreach (var pl in BasePlayer.activePlayerList) pl.health = 100f; } else if (btn == 11) { ConsoleSystem.Run(ConsoleSystem.Option.Server, "oxide.load BerriesSkins"); SendReply(p, "<color=#FF2A42>[OP]</color> Плагин скинов ВКЛЮЧЁН!"); } else if (btn == 12) { ConsoleSystem.Run(ConsoleSystem.Option.Server, "oxide.unload BerriesSkins"); SendReply(p, "<color=#FF2A42>[OP]</color> Плагин скинов ВЫКЛЮЧЕН!"); } else if (btn == 13) { CuiHelper.DestroyUi(p, OpUI); rust.RunClientCommand(p, "chat.say", "/kit"); } else if (btn == 14) { CuiHelper.DestroyUi(p, OpUI); rust.RunClientCommand(p, "chat.say", "/skin"); } else if (btn == 15) rust.RunClientCommand(p, "chat.say", "/carchair"); else if (btn == 16) rust.RunClientCommand(p, "chat.say", "/clearwanted"); else if (!(btn >= 7)) { string[] keys = { "oilrig_2", "oilrig_1", "launch_site", "military_tunnel", "airfield", "powerplant", "water_treatment" }; foreach (var m in TerrainMeta.Path.Monuments) if (m != null && !string.IsNullOrEmpty(m.name) && m.name.ToLower().Contains(keys[btn])) { p.Teleport(m.transform.position + Vector3.up * 25f); break; } } }
        }
    }
}


