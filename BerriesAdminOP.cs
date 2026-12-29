using System.Collections.Generic;
using System;
using System.Collections;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using Facepunch;
using Newtonsoft.Json;
using Oxide.Core.Libraries.Covalence;
using Oxide.Game.Rust.Libraries.Covalence;
using ProtoBuf;
using Graphics = System.Drawing.Graphics;
using WrapMode = System.Drawing.Drawing2D.WrapMode;
#if DEBUG
using System.Diagnostics;
#endif
using System.Reflection;
using Oxide.Core;
using Oxide.Core.Libraries;
using Oxide.Core.Plugins;
using Oxide.Game.Rust.Cui;
using UnityEngine;
using Random = UnityEngine.Random;
namespace Oxide.Plugins
{
/*
 * Embedded CopyPaste engine attribution and MIT license.
 * Original source: https://github.com/MONaH-Rasta/CopyPaste
 * Copyright (c) 2019-2021 misticos
 *
 * MIT License
 * 
 * Copyright (c) 2019-2021 misticos
 * 
 * Permission is hereby granted, free of charge, to any person obtaining a copy
 * of this software and associated documentation files (the "Software"), to deal
 * in the Software without restriction, including without limitation the rights
 * to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
 * copies of the Software, and to permit persons to whom the Software is
 * furnished to do so, subject to the following conditions:
 * 
 * The above copyright notice and this permission notice shall be included in all
 * copies or substantial portions of the Software.
 * 
 * THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
 * IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
 * FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
 * AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
 * LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
 * OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
 * SOFTWARE.
 * 
 */

    [Info("BerriesAdminOP", "HyperX", "27.5.0-beta4")]
    public class BerriesAdminOP : RustPlugin
    {
        private const string OpUI = "Berries_OP_UI";
        private readonly Oxide.Core.Libraries.Permission _embeddedPermission = Interface.Oxide.GetLibrary<Oxide.Core.Libraries.Permission>();
        private readonly Oxide.Core.Libraries.Lang _embeddedLang = Interface.Oxide.GetLibrary<Oxide.Core.Libraries.Lang>();
        private const string SavedBuildingsFile = "BerriesAdminOP_SavedBuildings";
        private const string SavedBuildingNamesFile = "BerriesAdminOP_SavedBuildingNames";
        private Dictionary<ulong, List<string>> _savedBuildings = new Dictionary<ulong, List<string>>();
        private Dictionary<ulong, Dictionary<string, string>> _savedBuildingNames = new Dictionary<ulong, Dictionary<string, string>>();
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
        private const string ChaosChoiceDataFile = "BerriesAdminOP_ChaosSelection";
        private Dictionary<ulong, int> _chaosChoice = new Dictionary<ulong, int>();

        private void Init()
        {
            LoadOpAccess();
            InitEmbeddedCopyPaste();
            LoadSavedBuildings();
            LoadSavedBuildingNames();
            try
            {
                var savedChoices = Interface.Oxide.DataFileSystem.ReadObject<Dictionary<ulong, int>>(ChaosChoiceDataFile);
                if (savedChoices != null) _chaosChoice = savedChoices;
                foreach (var id in new List<ulong>(_chaosChoice.Keys))
                    _chaosChoice[id] = Mathf.Clamp(_chaosChoice[id], 0, 26);
            }
            catch (System.Exception ex)
            {
                _chaosChoice = new Dictionary<ulong, int>();
                PrintWarning("Не удалось загрузить выбор сценария апокалипсиса: " + ex.Message);
            }
            try
            {
                var saved = Interface.Oxide.DataFileSystem.ReadObject<Dictionary<string, ActCfg>>(SettingsDataFile);
                if (saved != null)
                    _customCfg = saved;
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
                Interface.Oxide.DataFileSystem.WriteObject(SettingsDataFile, _customCfg);
            }
            catch (System.Exception ex)
            {
                PrintError("Не удалось сохранить настройки OP-панели: " + ex.Message);
            }
        }

        private void SaveChaosChoices()
        {
            try { Interface.Oxide.DataFileSystem.WriteObject(ChaosChoiceDataFile, _chaosChoice); }
            catch (System.Exception ex) { PrintError("Не удалось сохранить выбранные сценарии: " + ex.Message); }
        }

        private void OnServerSave() { SaveActCfg(); SaveOpAccess(); SaveSavedBuildings(); SaveSavedBuildingNames(); SaveChaosChoices(); }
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
        private void LoadSavedBuildingNames()
        {
            try
            {
                var saved = Interface.Oxide.DataFileSystem.ReadObject<Dictionary<ulong, Dictionary<string, string>>>(SavedBuildingNamesFile);
                _savedBuildingNames = saved ?? new Dictionary<ulong, Dictionary<string, string>>();
            }
            catch (System.Exception ex)
            {
                _savedBuildingNames = new Dictionary<ulong, Dictionary<string, string>>();
                PrintWarning("Не удалось загрузить имена сохранённых построек: " + ex.Message);
            }
        }
        private void SaveSavedBuildingNames()
        {
            try { Interface.Oxide.DataFileSystem.WriteObject(SavedBuildingNamesFile, _savedBuildingNames); }
            catch (System.Exception ex) { PrintError("Не удалось сохранить имена построек: " + ex.Message); }
        }
        private Dictionary<string, string> GetSavedBuildingNameMap(ulong userId)
        {
            Dictionary<string, string> names;
            if (!_savedBuildingNames.TryGetValue(userId, out names) || names == null)
                _savedBuildingNames[userId] = names = new Dictionary<string, string>();
            return names;
        }
        private string GetSavedBuildingName(ulong userId, string snapshotId, int index)
        {
            string name;
            Dictionary<string, string> names = GetSavedBuildingNameMap(userId);
            if (names.TryGetValue(snapshotId, out name) && !string.IsNullOrEmpty(name))
                return name;
            return "Постройка " + (index + 1);
        }
        [ChatCommand("house")]
        private void CmdHouseName(BasePlayer player, string command, string[] args)
        {
            if (player == null || !HasOpAccess(player.userID)) return;
            if (args == null || args.Length < 3 || !string.Equals(args[0], "name", System.StringComparison.OrdinalIgnoreCase))
            {
                SendReply(player, "Использование: /house name <номер> <название>");
                return;
            }
            int index;
            if (!int.TryParse(args[1], out index)) { SendReply(player, "Укажи номер сохранения из списка."); return; }
            List<string> houses = GetSavedBuildings(player.userID);
            index--;
            if (index < 0 || index >= houses.Count) { SendReply(player, "Сохранение с таким номером не найдено."); return; }
            string name = string.Join(" ", args.Skip(2).ToArray()).Replace("<", "").Replace(">", "").Trim();
            if (string.IsNullOrWhiteSpace(name)) { SendReply(player, "Название не должно быть пустым."); return; }
            if (name.Length > 28) name = name.Substring(0, 28);
            GetSavedBuildingNameMap(player.userID)[houses[index]] = name;
            SaveSavedBuildingNames();
            SendReply(player, "Название сохранения изменено: «" + name + "».");
            DrawOp(player);
        }
        [ConsoleCommand("berries.house.save")]
        private void CmdHouseSave(ConsoleSystem.Arg arg)
        {
            var p = arg.Player();
            if (p == null || !HasOpAccess(p.userID)) return;
            var list = GetSavedBuildings(p.userID);
            if (list.Count >= 6)
            {
                SendReply(p, "<color=#ffcc66>Достигнут лимит: 6 сохранённых построек на игрока. Удали одну, чтобы сохранить новую.</color>");
                return;
            }
            string id = "berries_" + p.userID + "_" + Guid.NewGuid().ToString("N");
            object result = TryCopyFromSteamId(p.userID, id,
                new string[] { "method", "building", "radius", "3", "share", "false" },
                new System.Action(() =>
                {
                    if (!list.Contains(id)) list.Add(id);
                    GetSavedBuildingNameMap(p.userID)[id] = "Постройка " + list.Count;
                    SaveSavedBuildings();
                    SaveSavedBuildingNames();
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
            if (p == null || !HasOpAccess(p.userID) || arg.Args == null || arg.Args.Length != 1) return;
            int index;
            if (!int.TryParse(arg.Args[0], out index)) return;
            var list = GetSavedBuildings(p.userID);
            if (index < 0 || index >= list.Count) return;
            Vector3 position = p.transform.position + p.eyes.HeadForward() * 5f;
            position.y = TerrainMeta.HeightMap.GetHeight(position);
            object result = TryPasteFromPlayerVector3(p, position, p.eyes.rotation.eulerAngles.y * Mathf.Deg2Rad,
                list[index], new string[] { "blockcollision", "3", "autoheight", "true", "stability", "true", "inventories", "true", "auth", "true" });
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
            string removedId = list[index];
            list.RemoveAt(index);
            GetSavedBuildingNameMap(p.userID).Remove(removedId);
            SaveSavedBuildings();
            SaveSavedBuildingNames();
            DrawOp(p);
        }
        private string[] GetChaosActionNames()
        {
            return new[] {
                "РАКЕТНЫЙ ДОЖДЬ", "ДОЖДЬ ИЗ HV-РАКЕТ", "ЗАЖИГАТЕЛЬНЫЙ ДОЖДЬ", "ДОЖДЬ ИЗ C4",
                "ГРАНАТНЫЙ ДОЖДЬ F1", "БОМБАРДИРОВКА ЗАЖИГАТЕЛЯМИ", "РАЗБРОС НЕФТЕБОЧЕК",
                "МИННОЕ ПОЛЕ", "ПОЛЕ КАПКАНОВ", "ВЗРЫВЫ ПО КРУГУ", "МЕГА-ВЗРЫВЫ",
                "ДЫМОВАЯ ЗАВЕСА", "ФЕЙЕРВЕРКОВЫЙ ШТОРМ", "СНЕЖНЫЙ БУРАН", "ВЗОРВАТЬ МАШИНЫ РЯДОМ",
                "ОГНЕННОЕ КОЛЬЦО", "МИННАЯ СЕТКА", "КАПКАНЫ ПО КРУГУ", "ДЫМОВОЙ ПЕРИМЕТР",
                "КОЛЬЦО ИЗ НЕФТЕБОЧЕК", "ЭЛИТНЫЙ КРЕЙТ-КРУГ", "ДОЖДЬ ИЗ КРЕЙТОВ",
                "ЭСКАДРИЛЬЯ ВЕРТОЛЁТОВ", "БРЭДЛИ-ПАТРУЛЬ", "РАКЕТНЫЙ ЗАЛП", "ОГНЕННАЯ СТЕНА",
                "ВЗРЫВЫ ВОКРУГ ИГРОКА"
            };
        }

        private int GetChaosChoice(ulong userId)
        {
            int value;
            if (!_chaosChoice.TryGetValue(userId, out value)) return 0;
            return Mathf.Clamp(value, 0, 26);
        }

        [ConsoleCommand("berries.chaossettings")]
        private void CmdChaosSettings(ConsoleSystem.Arg arg)
        {
            var p = arg.Player();
            if (p == null || !HasOpAccess(p.userID)) return;
            _editKey[p.userID] = "chaoslist";
            DrawOp(p);
        }

        [ConsoleCommand("berries.chaospick")]
        private void CmdChaosPick(ConsoleSystem.Arg arg)
        {
            var p = arg.Player();
            int choice;
            if (p == null || !HasOpAccess(p.userID) || arg.Args == null || arg.Args.Length != 1 ||
                !int.TryParse(arg.Args[0], out choice) || choice < 0 || choice > 26) return;
            _chaosChoice[p.userID] = choice;
            SaveChaosChoices();
            _editKey[p.userID] = "";
            DrawOp(p);
        }

        [ConsoleCommand("berries.chaosgear")]
        private void CmdChaosGear(ConsoleSystem.Arg arg)
        {
            var p = arg.Player();
            int choice;
            if (p == null || !HasOpAccess(p.userID) || arg.Args == null || arg.Args.Length != 1 ||
                !int.TryParse(arg.Args[0], out choice) || choice < 0 || choice > 26) return;
            _chaosChoice[p.userID] = choice;
            SaveChaosChoices();
            _editKey[p.userID] = "5_" + choice;
            DrawOp(p);
        }

        [ConsoleCommand("berries.chaosspawn")]
        private void CmdChaosSpawn(ConsoleSystem.Arg arg)
        {
            var p = arg.Player();
            if (p == null || !HasOpAccess(p.userID)) return;
            float now = UnityEngine.Time.realtimeSinceStartup;
            float last;
            if (_lastActionTime.TryGetValue(p.userID, out last) && now - last < 0.5f) return;
            _lastActionTime[p.userID] = now;
            int choice = GetChaosChoice(p.userID);
            _activeSpawnTab = 5;
            RunChaosAction(p, choice, GetActCfg(5, choice));
            SendReply(p, "Запущен сценарий: " + GetChaosActionNames()[choice] + ".");
        }

        private void SpawnChaosFormation(BasePlayer p, string prefab, ActCfg ac, int forcedMode = -1, float height = 0f, int maxCount = 50)
        {
            if (p == null || p.IsDestroyed || string.IsNullOrEmpty(prefab) || GameManager.server == null) return;
            int count = Mathf.Clamp(ac.Count, 1, Mathf.Clamp(maxCount, 1, 100));
            float radius = Mathf.Clamp(ac.Radius, 5f, 250f);
            int mode = forcedMode >= 0 ? forcedMode : Mathf.Clamp(ac.ModeA, 0, 5);
            int width = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(count)));
            float spacing = Mathf.Max(3f, (radius * 2f) / Mathf.Max(1, width - 1));
            for (int i = 0; i < count; i++)
            {
                Vector3 offset;
                if (mode == 1)
                {
                    int x = i % width;
                    int z = i / width;
                    offset = new Vector3(Random.Range(-radius, radius) + (x - (width - 1) * 0.5f) * 2f, 0f,
                                         Random.Range(-radius, radius) + (z - (width - 1) * 0.5f) * 2f);
                }
                else if (mode == 2 || mode == 4)
                {
                    float angle = (i * 360f / Mathf.Max(1, count)) * Mathf.Deg2Rad;
                    offset = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                }
                else if (mode == 3)
                {
                    int x = i % width;
                    int z = i / width;
                    offset = new Vector3((x - (width - 1) * 0.5f) * spacing, 0f, (z - (width - 1) * 0.5f) * spacing);
                }
                else if (mode == 5)
                {
                    offset = new Vector3((i - (count - 1) * 0.5f) * Mathf.Max(3f, radius / Mathf.Max(1, count)), 0f, 12f);
                }
                else
                {
                    offset = new Vector3(Random.Range(-radius, radius), 0f, Random.Range(-radius, radius));
                }

                Vector3 pos = p.transform.position + offset;
                pos.y = TerrainMeta.HeightMap.GetHeight(pos) + height;
                var entity = GameManager.server.CreateEntity(prefab, pos, Quaternion.identity);
                if (entity == null) continue;
                entity.Spawn();
                TrackSpawned(entity, true);
            }
        }

        private void RunChaosAction(BasePlayer p, int btn, ActCfg ac)
        {
            if (p == null || ac == null) return;
            int count = Mathf.Clamp(ac.Count, 1, 100);
            float interval = Mathf.Clamp(ac.Interval, 0.05f, 1.5f);
            float durationStep = Mathf.Max(0.05f, Mathf.Min(interval, ac.Duration / (float)Mathf.Max(1, count)));
            string rocket = "assets/prefabs/ammo/rocket/rocket_basic.prefab";
            string hv = "assets/prefabs/ammo/rocket/rocket_hv.prefab";
            string fireRocket = "assets/prefabs/ammo/rocket/rocket_fire.prefab";
            string c4 = "assets/prefabs/tools/c4/explosive.timed.deployed.prefab";
            string f1 = "assets/prefabs/weapons/f1 grenade/grenade.f1.deployed.prefab";

            if (btn == 0 || btn == 1 || btn == 2 || btn == 3 || btn == 4 || btn == 5 || btn == 24)
            {
                string prefab = btn == 1 ? hv : (btn == 2 || btn == 5 ? fireRocket : (btn == 3 ? c4 : (btn == 4 ? f1 : rocket)));
                int projectiles = (btn == 24 || btn == 5) ? Mathf.Min(60, count * 2) : count;
                float step = (btn == 24 || btn == 5) ? Mathf.Max(0.05f, durationStep * 0.5f) : durationStep;
                SpawnRainProjectile(p, prefab, 0, projectiles, ac.Radius, ac.Speed, ac.Power, step, p.transform.position);
                return;
            }
            if (btn == 6 || btn == 19)
            {
                SpawnChaosFormation(p, "assets/bundled/prefabs/radtown/oil_barrel.prefab", ac, btn == 19 ? 2 : -1, 0.25f);
                return;
            }
            if (btn == 7 || btn == 16)
            {
                SpawnChaosFormation(p, "assets/prefabs/deployable/landmine/landmine.prefab", ac, btn == 16 ? 3 : -1, 0.2f);
                return;
            }
            if (btn == 8 || btn == 17)
            {
                SpawnChaosFormation(p, "assets/prefabs/deployable/bear trap/beartrap.prefab", ac, btn == 17 ? 2 : -1, 0.2f);
                return;
            }
            if (btn == 9 || btn == 10 || btn == 26)
            {
                int blasts = Mathf.Clamp(btn == 10 ? count : (btn == 26 ? Mathf.Min(count, 20) : count), 1, 30);
                for (int i = 0; i < blasts; i++)
                {
                    Vector3 offset;
                    if (btn == 9)
                    {
                        float angle = (i * 360f / Mathf.Max(1, blasts)) * Mathf.Deg2Rad;
                        offset = new Vector3(Mathf.Cos(angle) * ac.Radius, 1f, Mathf.Sin(angle) * ac.Radius);
                    }
                    else
                    {
                        offset = new Vector3(Random.Range(-ac.Radius, ac.Radius), 1f, Random.Range(-ac.Radius, ac.Radius));
                    }
                    Vector3 pos = p.transform.position + offset;
                    Effect.server.Run("assets/prefabs/ammo/rocket/rocket_explosion.prefab", pos);
                }
                return;
            }
            if (btn == 11 || btn == 18)
            {
                SpawnChaosFormation(p, "assets/bundled/prefabs/fx/smoke_signal_full.prefab", ac, btn == 18 ? 4 : -1, 0.4f);
                return;
            }
            if (btn == 12)
            {
                SpawnChaosFormation(p, "assets/prefabs/deployable/fireworks/mortarchampagne.prefab", ac, -1, 0.5f);
                return;
            }
            if (btn == 13)
            {
                SpawnRainProjectile(p, "assets/prefabs/misc/xmas/snowball/snowball.projectile.prefab", 0, count, ac.Radius, Mathf.Max(10f, ac.Speed), 1, durationStep, p.transform.position);
                return;
            }
            if (btn == 14)
            {
                int damaged = 0;
                foreach (var net in BaseNetworkable.serverEntities)
                {
                    var vehicle = net as BaseVehicle;
                    if (vehicle == null || vehicle.IsDestroyed || Vector3.Distance(vehicle.transform.position, p.transform.position) > ac.Radius) continue;
                    vehicle.Hurt(99999f);
                    damaged++;
                }
                SendReply(p, "Повреждено машин в радиусе " + ac.Radius.ToString("0") + " м: " + damaged + ".");
                return;
            }
            if (btn == 15 || btn == 25)
            {
                SpawnChaosFormation(p, "assets/bundled/prefabs/fireball.prefab", ac, btn == 15 ? 2 : 5, 0.4f);
                return;
            }
            if (btn == 20)
            {
                SpawnChaosFormation(p, "assets/bundled/prefabs/radtown/crate_elite.prefab", ac, 2, 0.4f);
                return;
            }
            if (btn == 21)
            {
                SpawnChaosFormation(p, "assets/prefabs/misc/supply drop/supply_drop.prefab", ac, -1, 55f);
                return;
            }
            if (btn == 22)
            {
                SpawnChaosFormation(p, "assets/prefabs/npc/patrol helicopter/patrolhelicopter.prefab", ac, -1, 45f, 3);
                return;
            }
            if (btn == 23)
            {
                SpawnChaosFormation(p, "assets/prefabs/npc/m2bradley/bradleyapc.prefab", ac, -1, 0.5f, 2);
                return;
            }
        }

        private void CollectNearbyCrateLoot(BasePlayer p, ActCfg ac)
        {
            if (p == null || GameManager.server == null) return;
            float radius = Mathf.Clamp(ac.Radius, 5f, 150f);
            var clonedItems = new List<Item>();
            int sourceCount = 0;
            int readCount = 0;

            foreach (var net in BaseNetworkable.serverEntities)
            {
                var source = net as LootContainer;
                if (source == null || source.IsDestroyed) continue;
                if (Vector3.Distance(source.transform.position, p.transform.position) > radius) continue;
                if (sourceCount >= Mathf.Clamp(ac.Count, 1, 60)) break;

                try
                {
                    if (source.inventory == null)
                        source.SpawnLoot();
                }
                catch (System.Exception ex)
                {
                    PrintWarning("Не удалось открыть контейнер " + source.ShortPrefabName + ": " + ex.Message);
                    continue;
                }

                if (source.inventory == null) continue;
                sourceCount++;
                foreach (var item in source.inventory.itemList.ToArray())
                {
                    if (clonedItems.Count >= 72) break;
                    if (item == null || item.info == null || item.amount <= 0) continue;
                    var copy = ItemManager.CreateByItemID(item.info.itemid, item.amount, item.skin);
                    if (copy == null) continue;
                    if (item.hasCondition && copy.hasCondition)
                        copy.condition = item.condition;
                    clonedItems.Add(copy);
                    readCount++;
                }
                if (clonedItems.Count >= 72) break;
            }

            if (sourceCount == 0 || clonedItems.Count == 0)
            {
                SendReply(p, "В радиусе " + radius.ToString("0") + " м не найдено ящиков с доступным лутом.");
                foreach (var item in clonedItems) item.Remove();
                return;
            }

            Vector3 position = p.transform.position + p.eyes.HeadForward() * 3f;
            position.y = Mathf.Max(position.y - 0.8f, TerrainMeta.HeightMap.GetHeight(position) + 0.25f);
            var output = GameManager.server.CreateEntity("assets/bundled/prefabs/radtown/crate_elite.prefab", position, p.eyes.rotation) as StorageContainer;
            if (output == null)
            {
                foreach (var item in clonedItems) item.Remove();
                SendReply(p, "Не удалось создать общий элитный ящик.");
                return;
            }

            output.Spawn();
            if (output.inventory == null) output.CreateInventory(true);
            if (output.inventory == null)
            {
                output.Kill();
                foreach (var item in clonedItems) item.Remove();
                SendReply(p, "Ящик создан, но инвентарь не инициализировался.");
                return;
            }

            output.inventory.Clear();
            output.inventory.capacity = 72;
            int moved = 0;
            foreach (var item in clonedItems)
            {
                if (item.MoveToContainer(output.inventory)) moved++;
                else item.Remove();
            }
            output.SendNetworkUpdateImmediate();
            TrackSpawned(output);
            SendReply(p, "Общий ящик создан. Найдено контейнеров: " + sourceCount + ", скопировано предметов: " + readCount + ", перенесено в новый ящик: " + moved + ". Оригинальные ящики и их лут не изменены.");
        }

        private void RunServerAdminAction(BasePlayer p, int btn)
        {
            if (p == null) return;
            if (btn == 0)
            {
                ConsoleSystem.Run(ConsoleSystem.Option.Server, "server.save");
                SendReply(p, "Сохранение мира запущено.");
            }
            else if (btn == 1)
            {
                string report = "Онлайн: " + BasePlayer.activePlayerList.Count +
                    " | сущностей: " + BaseNetworkable.serverEntities.Count +
                    " | CLR: " + (System.GC.GetTotalMemory(false) / 1048576L) + " MB";
                PrintWarning("[Berries OP] " + report);
                SendReply(p, report);
            }
            else if (btn == 2)
            {
                var report = new System.Text.StringBuilder("[Berries OP] Игроки онлайн:\n");
                foreach (var player in BasePlayer.activePlayerList)
                    report.AppendLine(player.displayName + " | " + player.userID + " | " + player.transform.position.ToString("F0"));
                PrintWarning(report.ToString());
                SendReply(p, "Список игроков выведен в консоль сервера. Онлайн: " + BasePlayer.activePlayerList.Count + ".");
            }
            else if (btn >= 3 && btn <= 5)
            {
                int changed = 0;
                foreach (var player in BasePlayer.activePlayerList)
                {
                    if (btn == 3 || btn == 4) player.health = player.MaxHealth();
                    if ((btn == 4 || btn == 5) && player.metabolism != null)
                    {
                        if (btn == 4)
                        {
                            player.metabolism.calories.value = 500f;
                            player.metabolism.hydration.value = 500f;
                        }
                        player.metabolism.radiation_poison.value = 0f;
                    }
                    changed++;
                }
                SendReply(p, "Игроков обработано: " + changed + ".");
            }
            else if (btn == 6) ConsoleSystem.Run(ConsoleSystem.Option.Server, "env.time 12");
            else if (btn == 7) ConsoleSystem.Run(ConsoleSystem.Option.Server, "weather.load Clear");
            else if (btn == 8) ConsoleSystem.Run(ConsoleSystem.Option.Server, "physics.gravity -9.81");
            else
            {
                string[] pluginNames = {
                    "BerriesWanted", "BerriesSkins", "BerriesCore", "BerriesSkills",
                    "BerriesKits", "BerriesLoadouts", "BerriesRacingCars"
                };
                if (btn >= 9 && btn <= 15)
                {
                    string name = pluginNames[btn - 9];
                    ConsoleSystem.Run(ConsoleSystem.Option.Server, "oxide.reload " + name);
                    SendReply(p, "Команда перезагрузки отправлена: " + name + ".");
                }
                else if (btn == 16)
                {
                    ClearOwnedEntities();
                    SendReply(p, "Удалены отслеживаемые объекты OP, созданные вне апокалипсиса.");
                }
            }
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
                else if (t == 5)
                {
                    if (b == 7 || b == 16) defCnt = 16;
                    else if (b == 8 || b == 17) defCnt = 12;
                    else if (b == 20 || b == 21) defCnt = 6;
                    else if (b == 22 || b == 23) defCnt = 2;
                    else defCnt = b == 2 ? 40 : 20;
                }
                else if (t == 9) { defCnt = b == 1 ? 8 : (b == 2 ? 2 : 4); }
                int defSpd = (t == 0 || t == 1) ? 40 : (t == 5 ? 45 : 1);
                _customCfg[k] = new ActCfg { Count = defCnt, Speed = defSpd, Radius = t == 5 ? 35f : (t == 2 && b == 12 ? 40f : 15f) };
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
            SaveSavedBuildingNames();
            SaveChaosChoices();
            foreach (var p in BasePlayer.activePlayerList)
                CuiHelper.DestroyUi(p, OpUI);

            // oxide.reload не должен удалять созданную технику, постройки и события.
            // Объекты остаются в мире; после выгрузки очищаем только ссылки трекинга.
            _spawned.Clear();
            _apocalypseSpawned.Clear();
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

        // Вызывается только явной кнопкой очистки; сторонние объекты не затрагивает.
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
                arg.Args.Length != 1 || !int.TryParse(arg.Args[0], out tab) || tab < 0 || tab >= 15)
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
                case 2: return new[] { 0, 3, 5, 6, 7, 8, 9, 10, 12, 13, 14, 15, 16, 17 };
                case 3: return new[] { 0, 4, 6, 7, 9, 10, 12, 13, 14, 15, 16, 17 };
                case 4: return new[] { 0, 3, 5, 8, 11, 13, 14, 15, 16, 17 };
                case 5: return new[] { 0, 27 };
                case 9: return new[] { 0, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17 };
                case 14: return new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17 };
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
            string[] names = { "BerriesAdminOP", "BerriesWanted", "BerriesCore", "BerriesSkills", "BerriesSkins", "BerriesRacingCars", "BerriesKits", "BerriesPlayerKits", "BerriesRoadProbe" };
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
            ui.Add(new CuiLabel { Text = { Text = "CONTROL CENTER  •  27.5", FontSize = 11, Align = TextAnchor.MiddleRight, Color = "1 0.78 0.80 1" }, RectTransform = { AnchorMin = "0.70 0.925", AnchorMax = "0.94 1" } }, OpUI);
            ui.Add(new CuiButton { Button = { Close = OpUI, Color = "0.13 0.13 0.16 1" }, RectTransform = { AnchorMin = "0.95 0.938", AnchorMax = "0.985 0.985" }, Text = { Text = "×", FontSize = 21, Align = TextAnchor.MiddleCenter } }, OpUI);

            string[] tabs = { "АВИАЦИЯ", "ЧИНУКИ", "ЯЩИКИ", "ТЕХНИКА", "БОТЫ", "АПОКАЛИПСИС", "ЧИТЫ СЕБЕ", "ОРУЖИЕ", "РЕСУРСЫ", "ТУРЕЛИ / МИНЫ", "ПОГОДА / МИР", "ТЕЛЕПОРТ", "ТЕСТЫ АГЕНТА", "СОХР. ПОСТРОЙКИ", "УПРАВЛЕНИЕ" };

            // Компактная навигация: один аккуратный ряд на раздел.
            ui.Add(new CuiPanel { Image = { Color = "0.045 0.048 0.056 1" }, RectTransform = { AnchorMin = "0.012 0.025", AnchorMax = "0.222 0.91" } }, OpUI, OpUI + "_Nav");
            ui.Add(new CuiLabel { Text = { Text = "РАЗДЕЛЫ  /  15", FontSize = 12, Align = TextAnchor.MiddleLeft, Color = "0.78 0.80 0.84 1" }, RectTransform = { AnchorMin = "0.09 0.94", AnchorMax = "0.94 0.995" } }, OpUI + "_Nav");
            for (int i = 0; i < 15; i++)
            {
                float top = 0.925f - i * 0.058f;
                float bottom = top - 0.051f;
                bool selected = i == curTab;
                string id = OpUI + "_NavItem_" + i;
                string col = selected ? "0.22 0.055 0.075 1" : "0.075 0.078 0.088 1";
                ui.Add(new CuiPanel { Image = { Color = col }, RectTransform = { AnchorMin = $"0.045 {bottom:F3}", AnchorMax = $"0.955 {top:F3}" } }, OpUI + "_Nav", id);
                if (selected)
                    ui.Add(new CuiPanel { Image = { Color = "0.85 0.055 0.10 1" }, RectTransform = { AnchorMin = "0 0.08", AnchorMax = "0.018 0.92" } }, id);
                ui.Add(new CuiButton { Button = { Command = $"berries.optab {i}", Color = "0 0 0 0" }, RectTransform = { AnchorMin = "0 0", AnchorMax = "1 1" }, Text = { Text = $"{i + 1:00}   {tabs[i]}", FontSize = 12, Align = TextAnchor.MiddleLeft, Color = selected ? "1 1 1 1" : "0.78 0.80 0.83 1" } }, id);
            }

            if (curTab == 13)
            {
                ui.Add(new CuiPanel { Image = { Color = "0.055 0.058 0.066 1" }, RectTransform = { AnchorMin = "0.245 0.055", AnchorMax = "0.98 0.815" } }, OpUI, OpUI + "_SavedBuildings");
                ui.Add(new CuiLabel { Text = { Text = "СОХРАНЁННЫЕ ПОСТРОЙКИ", FontSize = 20, Align = TextAnchor.MiddleLeft, Color = "1 1 1 1" }, RectTransform = { AnchorMin = "0.03 0.84", AnchorMax = "0.97 0.96" } }, OpUI + "_SavedBuildings");
                ui.Add(new CuiLabel { Text = { Text = "Наведи прицел и нажми «СОХРАНИТЬ». Имя: /house name 1 Название. Движок встроен в BerriesAdminOP.", FontSize = 11, Align = TextAnchor.MiddleLeft, Color = "0.75 0.78 0.82 1" }, RectTransform = { AnchorMin = "0.03 0.75", AnchorMax = "0.97 0.84" } }, OpUI + "_SavedBuildings");
                ui.Add(new CuiButton { Button = { Command = "berries.house.save", Color = "0.16 0.42 0.27 1" }, RectTransform = { AnchorMin = "0.03 0.62", AnchorMax = "0.43 0.72" }, Text = { Text = "СОХРАНИТЬ ПОСТРОЙКУ ПЕРЕД СОБОЙ", FontSize = 12, Align = TextAnchor.MiddleCenter } }, OpUI + "_SavedBuildings");
                ui.Add(new CuiLabel { Text = { Text = "СТАТУС: ВСТРОЕННЫЙ ДВИЖОК АКТИВЕН", FontSize = 12, Align = TextAnchor.MiddleLeft, Color = "0.55 0.9 0.65 1" }, RectTransform = { AnchorMin = "0.47 0.62", AnchorMax = "0.97 0.72" } }, OpUI + "_SavedBuildings");
                var houses = GetSavedBuildings(p.userID);
                ui.Add(new CuiLabel { Text = { Text = "МОИ СОХРАНЕНИЯ (" + houses.Count + ")", FontSize = 14, Align = TextAnchor.MiddleLeft, Color = "0.9 0.9 0.92 1" }, RectTransform = { AnchorMin = "0.03 0.52", AnchorMax = "0.97 0.60" } }, OpUI + "_SavedBuildings");
                int shown = Mathf.Min(houses.Count, 6);
                for (int i = 0; i < shown; i++)
                {
                    float y = 0.49f - i * 0.075f;
                    ui.Add(new CuiLabel { Text = { Text = (i + 1) + ". " + GetSavedBuildingName(p.userID, houses[i], i), FontSize = 12, Align = TextAnchor.MiddleLeft, Color = "0.88 0.89 0.92 1" }, RectTransform = { AnchorMin = "0.04 " + (y - 0.01f), AnchorMax = "0.40 " + (y + 0.055f) } }, OpUI + "_SavedBuildings");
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
            if (curTab == 5 && edit == "chaoslist")
            {
                ui.Add(new CuiPanel { Image = { Color = "0.055 0.058 0.066 1" }, RectTransform = { AnchorMin = "0.235 0.045", AnchorMax = "0.985 0.82" } }, OpUI, OpUI + "_ChaosList");
                ui.Add(new CuiLabel { Text = { Text = "ВЫБОР СЦЕНАРИЯ / НАСТРОЙКА ОТДЕЛЬНЫХ СОБЫТИЙ", FontSize = 17, Align = TextAnchor.MiddleLeft, Color = "1 1 1 1" }, RectTransform = { AnchorMin = "0.245 0.85", AnchorMax = "0.97 0.915" } }, OpUI);
                ui.Add(new CuiLabel { Text = { Text = "Нажми на название, чтобы выбрать событие. Шестерёнка открывает параметры именно этого сценария.", FontSize = 11, Align = TextAnchor.MiddleLeft, Color = "0.68 0.71 0.76 1" }, RectTransform = { AnchorMin = "0.245 0.815", AnchorMax = "0.97 0.855" } }, OpUI);
                string[] chaosNames = GetChaosActionNames();
                int selectedChaos = GetChaosChoice(p.userID);
                float cellW = 0.236f;
                for (int i = 0; i < chaosNames.Length; i++)
                {
                    int col = i % 3;
                    int row = i / 3;
                    float x0 = 0.245f + col * 0.247f;
                    float yTop = 0.795f - row * 0.078f;
                    float yBottom = yTop - 0.068f;
                    bool chosen = selectedChaos == i;
                    string cardId = OpUI + "_ChaosCard_" + i;
                    ui.Add(new CuiPanel { Image = { Color = chosen ? "0.20 0.055 0.075 1" : "0.075 0.078 0.088 1" }, RectTransform = { AnchorMin = $"{x0:F3} {yBottom:F3}", AnchorMax = $"{x0 + cellW:F3} {yTop:F3}" } }, OpUI, cardId);
                    ui.Add(new CuiButton { Button = { Command = $"berries.chaospick {i}", Color = "0.12 0.12 0.14 1" }, RectTransform = { AnchorMin = "0.015 0.08", AnchorMax = "0.79 0.92" }, Text = { Text = chaosNames[i], FontSize = 9, Align = TextAnchor.MiddleLeft, Color = chosen ? "1 1 1 1" : "0.88 0.89 0.91 1" } }, cardId);
                    ui.Add(new CuiButton { Button = { Command = $"berries.chaosgear {i}", Color = "0.58 0.035 0.075 1" }, RectTransform = { AnchorMin = "0.81 0.08", AnchorMax = "0.985 0.92" }, Text = { Text = "⚙", FontSize = 13, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" } }, cardId);
                }
                ui.Add(new CuiButton { Button = { Command = "berries.opgearclose", Color = "0.18 0.18 0.20 1" }, RectTransform = { AnchorMin = "0.76 0.035", AnchorMax = "0.97 0.085" }, Text = { Text = "НАЗАД", FontSize = 12, Align = TextAnchor.MiddleCenter } }, OpUI);
                CuiHelper.AddUi(p, ui);
                return;
            }

            if (curTab == 5 && string.IsNullOrEmpty(edit))
            {
                int selectedChaos = GetChaosChoice(p.userID);
                string[] chaosNames = GetChaosActionNames();
                ui.Add(new CuiPanel { Image = { Color = "0.055 0.058 0.066 1" }, RectTransform = { AnchorMin = "0.245 0.12", AnchorMax = "0.975 0.82" } }, OpUI, OpUI + "_ChaosHome");
                ui.Add(new CuiLabel { Text = { Text = "АПОКАЛИПСИС  /  CHAOS CONTROL", FontSize = 20, Align = TextAnchor.MiddleLeft, Color = "1 1 1 1" }, RectTransform = { AnchorMin = "0.04 0.82", AnchorMax = "0.96 0.96" } }, OpUI + "_ChaosHome");
                ui.Add(new CuiLabel { Text = { Text = "Выбранный сценарий: " + chaosNames[selectedChaos], FontSize = 13, Align = TextAnchor.MiddleCenter, Color = "0.78 0.80 0.84 1" }, RectTransform = { AnchorMin = "0.06 0.60", AnchorMax = "0.94 0.72" } }, OpUI + "_ChaosHome");
                ui.Add(new CuiButton { Button = { Command = "berries.chaosspawn", Color = "0.62 0.035 0.075 1" }, RectTransform = { AnchorMin = "0.08 0.31", AnchorMax = "0.79 0.53" }, Text = { Text = "СПАВН ДОЖДЯ", FontSize = 21, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" } }, OpUI + "_ChaosHome");
                ui.Add(new CuiButton { Button = { Command = "berries.chaossettings", Color = "0.13 0.14 0.16 1" }, RectTransform = { AnchorMin = "0.82 0.31", AnchorMax = "0.94 0.53" }, Text = { Text = "⚙", FontSize = 25, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" } }, OpUI + "_ChaosHome");
                ui.Add(new CuiLabel { Text = { Text = "Выбери тип события и настрой количество, радиус, мощность и скорость в меню ⚙.", FontSize = 11, Align = TextAnchor.MiddleCenter, Color = "0.63 0.66 0.71 1" }, RectTransform = { AnchorMin = "0.08 0.13", AnchorMax = "0.94 0.25" } }, OpUI + "_ChaosHome");
                CuiHelper.AddUi(p, ui);
                return;
            }
            string[][] btns = {
                new[] { "ПАТРУЛЬНЫЙ ВЕРТОЛЁТ", "ПАТРУЛЬНЫЙ ВЕРТОЛЁТ", "ПАТРУЛЬНЫЙ ВЕРТОЛЁТ", "ПАТРУЛЬНЫЙ ВЕРТОЛЁТ", "МИНИКОПТЕР", "МИНИКОПТЕР", "БОЕВОЙ ВЕРТОЛЁТ", "БОЕВОЙ ВЕРТОЛЁТ", "ВОЗДУШНЫЙ ШАР", "ВОЗДУШНЫЙ ШАР", "УРОНИТЬ ВСЕ ВЕРТОЛЁТЫ", "УДАЛИТЬ ВСЕ МИНИКИ", "ВЗОРВАТЬ ВСЕ ВЕРТОЛЁТЫ", "ВЕРТОЛЁТ НАД ГОЛОВОЙ", "ЭСКАДРИЛЬЯ В НЕБЕ", "ПОДЖЕЧЬ ВСЕ ВЕРТОЛЁТЫ", "УДАЛИТЬ ОБЛОМКИ", "ОЧИСТИТЬ ВСЁ" },
                new[] { "ЧИНУК CH47", "ЧИНУК CH47", "ЧИНУК CH47", "ЧИНУК CH47", "КРЕЙТ ЧИНУКА", "КРЕЙТ ЧИНУКА", "КРЕЙТ ЧИНУКА", "КРЕЙТ ЧИНУКА", "КРЕЙТ ЧИНУКА", "ВЗЛОМАТЬ ВСЕ КРЕЙТЫ", "ЯЩИК С НЕФТЯНКИ", "ЯЩИК С НЕФТЯНКИ", "ЯЩИК С НЕФТЯНКИ", "ДОЖДЬ ИЗ КРЕЙТОВ", "КРУГ ИЗ КРЕЙТОВ", "УРОНИТЬ ВСЕ ЧИНУКИ", "УДАЛИТЬ ВСЕ КРЕЙТЫ", "ОЧИСТИТЬ ВСЁ" },
                new[] { "КРУГ ЭЛИТНЫХ ЯЩИКОВ", "КРУГ ЭЛИТНЫХ ЯЩИКОВ", "КРУГ ЭЛИТНЫХ ЯЩИКОВ", "КРУГ ВОЕННЫХ ЯЩИКОВ", "КРУГ ВОЕННЫХ ЯЩИКОВ", "КРУГ 12 МЕДИЦИНСКИХ", "КРУГ 12 ПОДВОДНЫХ", "КРУГ 24 БОЧЕК", "КРУГ 36 НЕФТЕБОЧЕК", "АИРДРОП", "АИРДРОП", "АИРДРОП", "СОБРАТЬ ЛУТ ИЗ БЛИЖНИХ ЯЩИКОВ", "ЭЛИТНЫЕ ЯЩИКИ", "ВОЕННЫЕ ЯЩИКИ", "ЯЩИКИ ИНСТРУМЕНТОВ", "ЯЩИКИ ЕДЫ", "ОЧИСТИТЬ ВСЁ" },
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

            btns[5] = GetChaosActionNames().Concat(new[] { "ОЧИСТИТЬ СОЗДАННОЕ" }).ToArray();
            // Вкладки 12 (диагностика) и 13 (сохранённые постройки) имеют отдельную
            // отрисовку выше. Оставляем для них служебные слоты, чтобы индекс массива
            // совпадал с индексом вкладки; раздел "Управление" находится на индексе 14.
            btns = btns.Concat(new[]
            {
                new string[18],
                new string[18],
                new[]
                {
                    "СОХРАНИТЬ МИР", "СВОДКА СЕРВЕРА", "СПИСОК ИГРОКОВ", "ВЫЛЕЧИТЬ ВСЕХ",
                    "ВОССТАНОВИТЬ ГОЛОД И ВОДУ", "УБРАТЬ РАДИАЦИЮ У ВСЕХ", "НОРМАЛЬНОЕ ВРЕМЯ 12:00",
                    "ЯСНАЯ ПОГОДА", "СТАНДАРТНАЯ ГРАВИТАЦИЯ", "ПЕРЕЗАГРУЗИТЬ BERRIES WANTED",
                    "ПЕРЕЗАГРУЗИТЬ BERRIES SKINS", "ПЕРЕЗАГРУЗИТЬ BERRIES CORE", "ПЕРЕЗАГРУЗИТЬ BERRIES SKILLS",
                    "ПЕРЕЗАГРУЗИТЬ BERRIES KITS", "ПЕРЕЗАГРУЗИТЬ BERRIES LOADOUTS",
                    "ПЕРЕЗАГРУЗИТЬ BERRIES RACING CARS", "УДАЛИТЬ ОБЪЕКТЫ OP (БЕЗ АПОКАЛИПСИСА)",
                    "ОЧИСТИТЬ ВСЁ СОЗДАННОЕ OP"
                }
            }).ToArray();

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
                if (b < 0 || b >= btns[curTab].Length) continue;
                string label = btns[curTab][b] ?? "НЕИЗВЕСТНОЕ ДЕЙСТВИЕ";
                bool enabled = curTab == 6 && b < 9 && cVals[b];
                string cardColor = enabled ? "0.20 0.055 0.075 1" : "0.085 0.088 0.098 1";
                if (b == 17 && curTab != 6 && curTab != 7 && curTab != 8 && curTab != 10) cardColor = "0.25 0.035 0.055 1";
                ui.Add(new CuiPanel { Image = { Color = cardColor }, RectTransform = { AnchorMin = $"{x0} {yBottom}", AnchorMax = $"{x0 + cellW} {yTop}" } }, OpUI, $"{OpUI}_Card_{n}");
                float gearW = (curTab == 6 || curTab == 10 || curTab == 11 || curTab == 14 || b == 17) ? 0f : 0.105f;
                float actionRight = 0.97f - gearW;
                ui.Add(new CuiButton { Button = { Command = $"berries.opact {curTab} {b}", Color = "0.12 0.12 0.14 1" }, RectTransform = { AnchorMin = "0.018 0.10", AnchorMax = $"{actionRight:F3} 0.90" }, Text = { Text = (curTab == 6 && b < 9 ? label + (enabled ? "  •  ВКЛЮЧЕНО" : "  •  ВЫКЛЮЧЕНО") : label), FontSize = 14, Align = TextAnchor.MiddleLeft, Color = "0.97 0.97 0.98 1" } }, $"{OpUI}_Card_{n}");
                if (gearW > 0f)
                    ui.Add(new CuiButton { Button = { Command = $"berries.opgear {curTab} {b}", Color = "0.58 0.035 0.075 1" }, RectTransform = { AnchorMin = "0.875 0.10", AnchorMax = "0.975 0.90" }, Text = { Text = "⚙", FontSize = 19, Align = TextAnchor.MiddleCenter } }, $"{OpUI}_Card_{n}");
            }

            if (settingsOpen)
            {
                string[] pts = edit.Split('_');
                int et, eb;
                if (pts.Length == 2 && int.TryParse(pts[0], out et) && int.TryParse(pts[1], out eb) && et >= 0 && et < 12 && eb >= 0 && (et == 5 ? eb < 27 : eb < 18))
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
                btn < 0 || (tab == 5 ? btn >= 27 : btn >= 18))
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
            if (row == 0) return tab == 5 ? new[] { "5", "10", "15", "20", "30", "40", "50", "75" } : new[] { "1", "5", "10", "20", "30", "50", "100", "300" };
            if (row == 1) return new[] { "2с", "5с", "8с", "10с", "15с", "20с", "30с", "45с", "60с" };
            if (row == 2) return new[] { "x1", "x2", "x3", "x4", "x5", "x8", "x10", "x15" };
            if (row == 3) return new[] { "0.05", "0.1", "0.15", "0.2", "0.3", "0.5", "0.75", "1.0", "1.5" };
            if (row == 4) return new[] { "10", "20", "30", "40", "45", "50", "60", "80", "100", "120", "150" };
            if (row == 5) return new[] { "5м", "10м", "15м", "25м", "35м", "45м", "50м", "75м", "100м", "150м", "200м", "250м" };
            if (row == 6)
            {
                if (tab == 5) return new[] { "СЛУЧАЙНО", "КВАДРАТ", "КРУГ", "СЕТКА", "ПЕРИМЕТР", "ЛИНИЯ" };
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
                if (tab == 5) return "СХЕМА РАЗМЕЩЕНИЯ";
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
                !int.TryParse(arg.Args[0], out row) || !int.TryParse(arg.Args[1], out option) || tab < 0 || tab >= 12 || btn < 0 || (tab == 5 ? btn >= 27 : btn >= 18) || System.Array.IndexOf(GetSettingRows(tab), row) < 0) return;
            var ac = GetActCfg(tab, btn);
            ApplySettingOption(tab, row, option, ac);
            SaveActCfg();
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
                tab < 0 || tab >= 15 || btn < 0 || (tab == 5 ? btn >= 28 : btn >= 18))
                return;

            var ac = GetActCfg(tab, btn);

            float now = UnityEngine.Time.realtimeSinceStartup;
            float last;
            if (_lastActionTime.TryGetValue(p.userID, out last) && now - last < 0.25f)
                return;
            _lastActionTime[p.userID] = now;

            _activeSpawnTab = tab;
            if ((tab == 5 && btn == 27) || (tab != 5 && btn == 17 && tab != 6 && tab != 7 && tab != 8 && tab != 10))
            {
                if (tab == 5 || tab == 14) ClearAll();
                else ClearOwnedEntities();
                return;
            }
            if (tab == 0) { if (btn == 10) { foreach (var h in BaseNetworkable.serverEntities) (h as PatrolHelicopter)?.Hurt(99999f); return; } if (btn == 11) { foreach (var m in BaseNetworkable.serverEntities) if (m is Minicopter && !m.IsDestroyed) m.Kill(); return; } if (btn == 12) { foreach (var h in BaseNetworkable.serverEntities) if (h is PatrolHelicopter && !h.IsDestroyed) h.Kill(); return; } if (btn == 16) { ClearOwnedEntities(); return; } if (btn == 13) { var heli = GameManager.server.CreateEntity("assets/prefabs/npc/patrol helicopter/patrolhelicopter.prefab", p.transform.position + Vector3.up * 45f, Quaternion.identity); if (heli != null) { heli.Spawn(); TrackSpawned(heli); } return; } if (btn == 14) { SpawnCustom(p, "assets/prefabs/npc/patrol helicopter/patrolhelicopter.prefab", ac, Mathf.Max(45f, ac.Speed), 2); return; } if (btn == 15) { foreach (var h in BaseNetworkable.serverEntities) { var heli = h as PatrolHelicopter; if (heli != null && !heli.IsDestroyed) Effect.server.Run("assets/bundled/prefabs/fireball.prefab", heli.transform.position); } return; } string pf = (btn == 4 || btn == 5) ? "assets/content/vehicles/minicopter/minicopter.entity.prefab" : ((btn == 6 || btn == 7) ? "assets/content/vehicles/attackhelicopter/attackhelicopter.entity.prefab" : ((btn == 8 || btn == 9) ? "assets/prefabs/deployable/hot air balloon/hotairballoon.prefab" : "assets/prefabs/npc/patrol helicopter/patrolhelicopter.prefab")); SpawnCustom(p, pf, ac, (btn == 4 || btn == 5) ? 1.5f : ac.Speed, ac.ModeA); }
            else if (tab == 1) { if (btn == 9) { foreach (var c in BaseNetworkable.serverEntities) { var hc = c as HackableLockedCrate; if (hc != null) { hc.hackSeconds = HackableLockedCrate.requiredHackSeconds; hc.SendNetworkUpdateImmediate(); } } return; } if (btn == 15) { foreach (var c in BaseNetworkable.serverEntities) (c as CH47Helicopter)?.Hurt(99999f); return; } if (btn == 16) { foreach (var ent in BaseNetworkable.serverEntities) { var crate = ent as HackableLockedCrate; if (crate != null && !crate.IsDestroyed) crate.Kill(); } return; } string pf = !(btn >= 4) ? "assets/prefabs/npc/ch47/ch47scientists.entity.prefab" : (btn >= 10 && !(btn >= 13) ? "assets/bundled/prefabs/radtown/crate_elite.prefab" : "assets/prefabs/deployable/chinooklockedcrate/codelockedhackablecrate.prefab"); SpawnCustom(p, pf, ac, !(btn >= 4) ? ac.Speed : (btn == 13 ? ac.Speed : 1f), 0); }
            else if (tab == 2)
            {
                if (btn == 12) { CollectNearbyCrateLoot(p, ac); return; }
                string[] pfs = { "crate_elite", "crate_elite", "crate_elite", "crate_normal", "crate_normal", "crate_medical", "crate_underwater_advanced", "loot_barrel_1", "oil_barrel", "supply_drop", "supply_drop", "supply_drop", "supply_drop", "crate_elite", "crate_normal", "crate_tools", "crate_food_1" };
                SpawnCustom(p, pfs[btn] == "supply_drop" ? "assets/prefabs/misc/supply drop/supply_drop.prefab" : $"assets/bundled/prefabs/radtown/{pfs[btn]}.prefab", ac, pfs[btn] == "supply_drop" ? ac.Speed : 0.4f, 0);
            }
            else if (tab == 3) { if (btn == 4 || btn == 5) { for (int i = 0; i != ac.Count; i++) rust.RunClientCommand(p, "chat.say", "/racecar"); return; } if (btn == 16) { foreach (var b in BaseNetworkable.serverEntities) (b as BradleyAPC)?.Hurt(99999f); return; } string[] pfs = { "assets/prefabs/npc/m2bradley/bradleyapc.prefab", "assets/prefabs/npc/m2bradley/bradleyapc.prefab", "assets/prefabs/npc/m2bradley/bradleyapc.prefab", "assets/prefabs/npc/m2bradley/bradleyapc.prefab", "", "", "assets/content/vehicles/modularcar/car_chassis_3module.entity.prefab", "assets/content/vehicles/bikes/motorbike_sidecar.prefab", "assets/content/vehicles/bikes/motorbike_sidecar.prefab", "assets/content/vehicles/bikes/pedalbike.prefab", "assets/content/vehicles/snowmobiles/snowmobile.prefab", "assets/content/vehicles/snowmobiles/snowmobile.prefab", "assets/content/vehicles/boats/rowboat/rowboat.prefab", "assets/content/vehicles/boats/rhib/rhib.prefab", "assets/content/vehicles/submarine/submarineduo.entity.prefab", "assets/rust.ai/nextai/testridablehorse.prefab", "" }; if (!string.IsNullOrEmpty(pfs[btn])) SpawnCustom(p, pfs[btn], ac, 1f, ac.ModeA); }
            else if (tab == 4) { if (btn == 16) { foreach (var n in BaseNetworkable.serverEntities) if (n is BaseNpc && !n.IsDestroyed) n.Kill(); return; } string[] pfs = { "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_roam.prefab", "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_roam.prefab", "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_roam.prefab", "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_oilrig.prefab", "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_oilrig.prefab", "assets/prefabs/npc/scarecrow/scarecrow.prefab", "assets/prefabs/npc/scarecrow/scarecrow.prefab", "assets/prefabs/npc/scarecrow/scarecrow.prefab", "assets/rust.ai/agents/bear/bear.prefab", "assets/rust.ai/agents/bear/bear.prefab", "assets/rust.ai/agents/bear/bear.prefab", "assets/rust.ai/agents/wolf/wolf.prefab", "assets/rust.ai/agents/wolf/wolf.prefab", "assets/rust.ai/agents/boar/boar.prefab", "assets/rust.ai/agents/stag/stag.prefab", "assets/rust.ai/agents/bear/polarbear.prefab", "" }; if (!string.IsNullOrEmpty(pfs[btn])) SpawnCustom(p, pfs[btn], ac, 0.3f, ac.ModeB); }
            else if (tab == 5) RunChaosAction(p, btn, ac);
            else if (tab == 14) RunServerAdminAction(p, btn);
            else if (tab == 6) { HashSet<ulong>[] sets = { _cAmmo, _cBreak, _cSpeed, _cJump, _cDmg5, _cDmg50, _cFarm, _cGhost, _cStats }; if (!(btn >= 9)) { if (sets[btn].Contains(p.userID)) sets[btn].Remove(p.userID); else sets[btn].Add(p.userID); DrawOp(p); } else if (btn == 9) { p.health = 100f; p.metabolism.calories.value = 500f; p.metabolism.hydration.value = 500f; } else if (btn == 10) p.metabolism.radiation_poison.value = 0f; else if (btn == 11) rust.RunClientCommand(p, "god 1"); else if (btn == 12) rust.RunClientCommand(p, "god 0"); else if (btn == 13) { if (_noclipEnabled.Add(p.userID)) rust.RunClientCommand(p, "noclip"); } else if (btn == 14) { if (_noclipEnabled.Remove(p.userID)) rust.RunClientCommand(p, "noclip"); } else if (btn == 15) rust.RunClientCommand(p, "chat.say", "/clearwanted"); else if (btn == 16) rust.RunClientCommand(p, "chat.say", "/wanted 6"); else if (btn == 17) rust.RunClientCommand(p, "chat.say", "/nowanted"); }
            else if (tab == 7) { for (int m = 0; m != ac.Power; m++) { if (btn == 0) { var am = ItemManager.CreateByName("ammo.rifle.explosive", 1000); if (am != null) { am.name = "ФИОЛЕТОВЫЕ РАКЕТНЫЕ ПАТРОНЫ 5.56"; am.skin = 3037282680; p.GiveItem(am); } } else if (btn == 1) { GiveItemSafe(p, "lmg.m249", 1); GiveItemSafe(p, "ammo.rifle", 1000); } else if (btn == 2) { GiveItemSafe(p, "rifle.l96", 1); GiveItemSafe(p, "weapon.mod.8x.scope", 1); GiveItemSafe(p, "ammo.rifle.hv", 200); } else if (btn == 3) { GiveItemSafe(p, "rifle.ak", 1); GiveItemSafe(p, "weapon.mod.holosight", 1); GiveItemSafe(p, "ammo.rifle", 1000); } else if (btn == 4) { GiveItemSafe(p, "rifle.lr300", 1); GiveItemSafe(p, "weapon.mod.holosight", 1); GiveItemSafe(p, "ammo.rifle", 1000); } else if (btn == 5) { GiveItemSafe(p, "hmlmg", 1); GiveItemSafe(p, "ammo.rifle", 1000); } else if (btn == 6) { GiveItemSafe(p, "shotgun.spas12", 1); GiveItemSafe(p, "ammo.shotgun.slug", 500); } else if (btn == 7) GiveItemSafe(p, "explosive.timed", 100); else if (btn == 8) { GiveItemSafe(p, "rocket.launcher", 1); GiveItemSafe(p, "ammo.rocket.basic", 100); } else if (btn == 9) GiveItemSafe(p, "ammo.rocket.hv", 100); else if (btn == 10) GiveItemSafe(p, "ammo.rocket.fire", 100); else if (btn == 11) { GiveItemSafe(p, "multiplegrenadelauncher", 1); GiveItemSafe(p, "ammo.grenadelauncher.he", 100); } else if (btn == 12) { GiveItemSafe(p, "flamethrower", 1); GiveItemSafe(p, "lowgradefuel", 5000); } else if (btn == 13) GiveItemSafe(p, "explosive.satchel", 100); else if (btn == 14) GiveItemSafe(p, "grenade.f1", 100); else if (btn == 15) { GiveItemSafe(p, "knife.combat", 1); GiveItemSafe(p, "bow.compound", 1); GiveItemSafe(p, "arrow.hv", 200); } else if (btn == 16) { GiveItemSafe(p, "weapon.mod.holosight", 2); GiveItemSafe(p, "weapon.mod.lasersight", 2); GiveItemSafe(p, "weapon.mod.silencer", 2); GiveItemSafe(p, "weapon.mod.8x.scope", 2); } else if (btn == 17) { p.inventory.Strip(); break; } } }
            else if (tab == 8) { for (int m = 0; m != ac.Power; m++) { if (btn == 0) { GiveItemSafe(p, "heavy.plate.helmet", 1); GiveItemSafe(p, "heavy.plate.jacket", 1); GiveItemSafe(p, "heavy.plate.pants", 1); } else if (btn == 1) { GiveItemSafe(p, "metal.facemask", 1); GiveItemSafe(p, "metal.plate.torso", 1); GiveItemSafe(p, "roadsign.kilt", 1); GiveItemSafe(p, "hoodie", 1); GiveItemSafe(p, "pants", 1); GiveItemSafe(p, "shoes.boots", 1); } else if (btn == 2) { GiveItemSafe(p, "coffeecan.helmet", 1); GiveItemSafe(p, "roadsign.jacket", 1); GiveItemSafe(p, "roadsign.kilt", 1); GiveItemSafe(p, "hoodie", 1); GiveItemSafe(p, "pants", 1); } else if (btn == 3) { GiveItemSafe(p, "hazmatsuit", 1); GiveItemSafe(p, "largemedkit", 30); } else if (btn == 4) GiveItemSafe(p, "wood", 100000); else if (btn == 5) GiveItemSafe(p, "stones", 100000); else if (btn == 6) GiveItemSafe(p, "metal.fragments", 100000); else if (btn == 7) GiveItemSafe(p, "metal.refined", 25000); else if (btn == 8) GiveItemSafe(p, "scrap", 50000); else if (btn == 9) GiveItemSafe(p, "lowgradefuel", 10000); else if (btn == 10) GiveItemSafe(p, "gunpowder", 5000); else if (btn == 11) GiveItemSafe(p, "explosives", 5000); else if (btn == 12) { GiveItemSafe(p, "techparts", 200); GiveItemSafe(p, "gears", 200); GiveItemSafe(p, "metalspring", 200); GiveItemSafe(p, "metalpipe", 200); } else if (btn == 13) { GiveItemSafe(p, "keycard_green", 5); GiveItemSafe(p, "keycard_blue", 5); GiveItemSafe(p, "keycard_red", 5); } else if (btn == 14) GiveItemSafe(p, "largemedkit", 50); else if (btn == 15) GiveItemSafe(p, "syringe.medical", 100); else if (btn == 16) { rust.RunClientCommand(p, "chat.say", "/race"); break; } else if (btn == 17) GiveItemSafe(p, "supply.signal", 1); } }
            else if (tab == 9) { if (btn == 0 || btn == 1) { string[] tw = { "rifle.ak", "lmg.m249", "rifle.l96" }; string wn = tw[ac.ModeA % 3]; for (int i = 0; i != ac.Count; i++) { float a = i * (360f / Mathf.Max(1, ac.Count)) * Mathf.Deg2Rad; Vector3 tp = p.transform.position + new Vector3(Mathf.Cos(a) * ac.Radius, 0, Mathf.Sin(a) * ac.Radius); tp.y = TerrainMeta.HeightMap.GetHeight(tp); var t = GameManager.server.CreateEntity("assets/prefabs/npc/autoturret/autoturret_deployed.prefab", tp, Quaternion.identity) as AutoTurret; if (t != null) { t.Spawn(); t.authorizedPlayers.Add(p.userID); t.inventory.AddItem(ItemManager.FindItemDefinition(wn), 1); t.inventory.AddItem(ItemManager.FindItemDefinition("ammo.rifle"), ac.Power * 500); t.InitiateStartup(); TrackSpawned(t); } } } else if (btn == 2) SpawnCustom(p, "assets/prefabs/npc/sam_site_turret/sam_site_turret_deployed.prefab", ac, 0.3f, 0); else if (btn == 3) SpawnCustom(p, "assets/prefabs/npc/flame turret/flameturret.deployed.prefab", ac, 0.3f, 0); else if (btn == 4) SpawnCustom(p, "assets/prefabs/deployable/single shot trap/guntrap.deployed.prefab", ac, 0.3f, 0); else if (btn == 5) { for (int i = 0; i != 12; i++) { float a = i * 30f * Mathf.Deg2Rad; Vector3 wp = p.transform.position + new Vector3(Mathf.Cos(a) * ac.Radius, 0, Mathf.Sin(a) * ac.Radius); wp.y = TerrainMeta.HeightMap.GetHeight(wp); var w = GameManager.server.CreateEntity("assets/prefabs/building/wall.external.high.stone/wall.external.high.stone.prefab", wp, Quaternion.LookRotation(wp - p.transform.position)); if (w != null) { w.Spawn(); TrackSpawned(w); } } } else if (btn == 6) { for (int i = 0; i != 12; i++) { float a = i * 30f * Mathf.Deg2Rad; Vector3 wp = p.transform.position + new Vector3(Mathf.Cos(a) * ac.Radius, 0, Mathf.Sin(a) * ac.Radius); wp.y = TerrainMeta.HeightMap.GetHeight(wp); var w = GameManager.server.CreateEntity("assets/prefabs/building/wall.external.high/wall.external.high.prefab", wp, Quaternion.LookRotation(wp - p.transform.position)); if (w != null) { w.Spawn(); TrackSpawned(w); } } } else if (btn == 7) SpawnCustom(p, "assets/prefabs/deployable/tool cupboard/cupboard.tool.deployed.prefab", ac, 0.2f, 0); else if (btn == 8) SpawnCustom(p, "assets/prefabs/deployable/tier 3 workbench/workbench3.deployed.prefab", ac, 0.2f, 0); else if (btn == 9) SpawnCustom(p, "assets/bundled/prefabs/static/recycler_static.prefab", ac, 0.2f, 0); else if (btn == 10) SpawnCustom(p, "assets/prefabs/deployable/oil refinery/refinery_small_deployed.prefab", ac, 0.2f, 0); else if (btn == 11) SpawnCustom(p, "assets/prefabs/deployable/furnace.large/furnace.large.prefab", ac, 0.2f, 0); else if (btn == 12) SpawnCustom(p, "assets/prefabs/deployable/sleepingbag/sleepingbag_leather_deployed.prefab", ac, 0.2f, 0); else if (btn == 13) SpawnCustom(p, "assets/prefabs/deployable/repair bench/repairbench_deployed.prefab", ac, 0.2f, 0); else if (btn == 14) SpawnCustom(p, "assets/content/vehicles/minicopter/minicopter.entity.prefab", ac, 1.5f, 0); else if (btn == 15) { foreach (var t in BaseNetworkable.serverEntities) if (t is AutoTurret && !t.IsDestroyed) t.Kill(); } else if (btn == 16) { var ammoDef = ItemManager.FindItemDefinition("ammo.rocket.sam"); if (ammoDef != null) foreach (var ent in BaseNetworkable.serverEntities) { var sam = ent as BaseEntity; if (sam == null || sam.IsDestroyed || !sam.ShortPrefabName.Contains("sam_site")) continue; var field = sam.GetType().GetField("inventory", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic); var container = field == null ? null : field.GetValue(sam) as ItemContainer; if (container != null) { container.AddItem(ammoDef, 24); sam.SendNetworkUpdateImmediate(); } } } }
            else if (tab == 10) { string[] cmds = { "env.time 8", "env.time 12", "env.time 19.5", "env.time 0", "weather.clear_chance 1", "weather.fog 1", "weather.rain 1", "weather.storm 1", "weather.fog 0", "weather.rain 0", "physics.gravity -9.81", "physics.gravity -3.0", "physics.gravity -1.0", "physics.gravity -20.0", "server.save", "oxide.reload *", "antihack.enabled false", "" }; if (btn == 17) ClearOwnedEntities(); else ConsoleSystem.Run(ConsoleSystem.Option.Server, cmds[btn]); }
            else if (tab == 11) { if (btn == 7) { Vector3 c = Vector3.zero; c.y = TerrainMeta.HeightMap.GetHeight(c) + 2f; p.Teleport(c); } else if (btn == 8) p.Teleport(p.transform.position + Vector3.up * 300f); else if (btn == 9) { Vector3 fwd = p.transform.position + p.eyes.HeadForward() * 100f; fwd.y = TerrainMeta.HeightMap.GetHeight(fwd) + 2f; p.Teleport(fwd); } else if (btn == 10) { foreach (var pl in BasePlayer.activePlayerList) pl.health = 100f; } else if (btn == 11) { ConsoleSystem.Run(ConsoleSystem.Option.Server, "oxide.load BerriesSkins"); SendReply(p, "<color=#FF2A42>[OP]</color> Плагин скинов ВКЛЮЧЁН!"); } else if (btn == 12) { ConsoleSystem.Run(ConsoleSystem.Option.Server, "oxide.unload BerriesSkins"); SendReply(p, "<color=#FF2A42>[OP]</color> Плагин скинов ВЫКЛЮЧЕН!"); } else if (btn == 13) { CuiHelper.DestroyUi(p, OpUI); rust.RunClientCommand(p, "chat.say", "/kit"); } else if (btn == 14) { CuiHelper.DestroyUi(p, OpUI); rust.RunClientCommand(p, "chat.say", "/skin"); } else if (btn == 15) rust.RunClientCommand(p, "chat.say", "/carchair"); else if (btn == 16) rust.RunClientCommand(p, "chat.say", "/clearwanted"); else if (!(btn >= 7)) { string[] keys = { "oilrig_2", "oilrig_1", "launch_site", "military_tunnel", "airfield", "powerplant", "water_treatment" }; foreach (var m in TerrainMeta.Path.Monuments) if (m != null && !string.IsNullOrEmpty(m.name) && m.name.ToLower().Contains(keys[btn])) { p.Teleport(m.transform.position + Vector3.up * 25f); break; } } }
        }

        // ReSharper disable once Unity.IncorrectMonoBehaviourInstantiation
        private readonly Item _emptyItem = new Item { info = new ItemDefinition() };
        private readonly IPlayer _consolePlayer = new RustConsolePlayer();

        private int _copyLayer =
                LayerMask.GetMask("Construction", "Prevent Building", "Construction Trigger", "Trigger", "Deployed",
                    "Default", "Ragdoll", "Vehicle Large"),
            _groundLayer = LayerMask.GetMask("Terrain", "Default"),
            _rayCopy = LayerMask.GetMask("Construction", "Deployed", "Tree", "Resource", "Prevent Building",
                "Vehicle Large"),
            _rayPaste = LayerMask.GetMask("Construction", "Deployed", "Tree", "Terrain", "World", "Water",
                "Prevent Building");

        private string _copyPermission = "copypaste.copy",
            _listPermission = "copypaste.list",
            _pastePermission = "copypaste.paste",
            _pastebackPermission = "copypaste.pasteback",
            _undoPermission = "copypaste.undo",
            _subDirectory = "copypaste/";

        private readonly HashSet<string> _dlcPrefabs = new();
        private readonly HashSet<int> _dlcItemIds = new();
        private readonly HashSet<ulong> _paidSkinIds = new();
        private readonly Dictionary<string, ItemDefinition> _prefabToItemDef = new();
        private readonly Dictionary<ItemDefinition, string> _itemDefToPrefab = new();
        private readonly uint _floorFramePrefabId = StringPool.Get("assets/prefabs/building core/floor.frame/floor.frame.prefab");
        private readonly uint _floorTriangleFramePrefabId = StringPool.Get("assets/prefabs/building core/floor.triangle.frame/floor.triangle.frame.prefab");
        private const float LegacyElevatorLiftMaxHorizontalDistanceSqr = 1f;
        private const float LegacyElevatorLiftVerticalTolerance = 0.5f;
        private const float LegacyElevatorShaftMatchMaxHorizontalDistanceSqr = 1f;
        private const float LegacyElevatorShaftMatchForwardDotMin = 0.98f;
        private bool _pasteReady;
        private readonly List<PasteData> _pendingPastes = new();

        public class LastPaste
        {
            public string Filename;
            public List<BaseEntity> Entities = new();
        }

        private Dictionary<string, Stack<LastPaste>> _lastPastes = new();

        private Dictionary<string, SignSize> _signSizes = new Dictionary<string, SignSize>
        {
            { "photoframe.landscape", new SignSize(320, 240) },
            { "photoframe.large", new SignSize(320, 240) },
            { "photoframe.portrait", new SignSize(320, 240) },
            { "sign.pictureframe.landscape", new SignSize(256, 192) },
            { "sign.pictureframe.tall", new SignSize(128, 512) },
            { "sign.pictureframe.portrait", new SignSize(205, 256) },
            { "sign.pictureframe.xxl", new SignSize(1024, 512) },
            { "sign.pictureframe.xl", new SignSize(512, 512) },
            { "sign.small.wood", new SignSize(256, 128) },
            { "sign.medium.wood", new SignSize(512, 256) },
            { "sign.large.wood", new SignSize(512, 256) },
            { "sign.huge.wood", new SignSize(1024, 256) },
            { "sign.hanging.banner.large", new SignSize(256, 1024) },
            { "sign.pole.banner.large", new SignSize(256, 1024) },
            { "sign.post.single", new SignSize(256, 128) },
            { "sign.post.double", new SignSize(512, 512) },
            { "sign.post.town", new SignSize(512, 256) },
            { "sign.post.town.roof", new SignSize(512, 256) },
            { "sign.hanging", new SignSize(256, 512) },
            { "sign.hanging.ornate", new SignSize(512, 256) },
            { "sign.neon.xl.animated", new SignSize(256, 256) },
            { "sign.neon.xl", new SignSize(256, 256) },
            { "sign.neon.125x215.animated", new SignSize(256, 128) },
            { "sign.neon.125x215", new SignSize(256, 128) },
            { "sign.neon.125x125", new SignSize(128, 128) },
        };

        private HashSet<Type> ItemModAssociatedEntities = new()
        {
            typeof(PaintedItemStorageEntity),
            typeof(PhotoEntity),
            typeof(SignContent),
            typeof(HeadEntity),
            typeof(PagerEntity),
            typeof(MobileInventoryEntity),
            typeof(Cassette)
        };

        private List<BaseEntity.Slot> _checkSlots = new List<BaseEntity.Slot>
        {
            BaseEntity.Slot.Lock,
            BaseEntity.Slot.UpperModifier,
            BaseEntity.Slot.MiddleModifier,
            BaseEntity.Slot.LowerModifier
        };

        public enum CopyMechanics
        {
            Building,
            Proximity
        }

        private class SignSize
        {
            public int Width;
            public int Height;

            public SignSize(int width, int height)
            {
                Width = width;
                Height = height;
            }
        }

        public enum EmbeddedSkinsMode
        {
            NoSkins = 0,
            AllSkins = 1,
            NoPaidSkins = 2,
            AllowSpecifiedOnly = 3,
            BlockSpecifiedOnly = 4
        }

        public enum LoopMode
        {
            TimedDelay = 1,
            PerFrame = 2,
            Instant = 3
        }

        public enum EmbeddedPasteErrorMode
        {
            Stop = 1,
            UndoPasted = 2,
            Continue = 3
        }

        //Config

        private ConfigData _config;

        private class ConfigData
        {
            [JsonProperty(PropertyName = "Copy Options", Order = 7)]
            public CopyOptions Copy { get; set; }

            [JsonProperty(PropertyName = "Paste Options", Order = 8)]
            public PasteOptions Paste { get; set; }

            [JsonProperty(PropertyName =
                "Amount of entities to paste per batch. Use to tweak performance impact of pasting",  Order = 1)]
            [DefaultValue(5)]
            public int PasteBatchSize = 5;

            [JsonProperty(PropertyName =
                "Amount of entities to copy per batch. Use to tweak performance impact of copying",  Order = 2)]
            [DefaultValue(100)]
            public int CopyBatchSize = 100;

            [JsonProperty(PropertyName =
                "Amount of entities to undo per batch. Use to tweak performance impact of undoing",  Order = 3)]
            [DefaultValue(5)]
            public int UndoBatchSize = 5;

            [JsonProperty(PropertyName = "Loop Execution", Order = 4)]
            public LoopExecutionConfig LoopExecution { get; set; } = new();

            [JsonProperty(PropertyName =
                "Prevent These Prefabs From Spawning", ObjectCreationHandling = ObjectCreationHandling.Replace, Order = 5),
            DefaultValue(typeof(List<string>), "")]
            public List<string> BlockedPrefabs = new();

            [JsonProperty(PropertyName = "Enable data saving feature", Order = 6)]
            [DefaultValue(true)]
            public bool DataSaving = true;

            public class LoopExecutionConfig
            {
                [JsonProperty(PropertyName = "Mode: (1=timed delay [safest], 2=per-frame [balanced], 3=instant [lag])", Order = 1)]
                [DefaultValue((int)LoopMode.TimedDelay)]
                public int Mode { get; set; } = (int)LoopMode.TimedDelay;

                [JsonProperty(PropertyName = "Timed delay between paste batches, in seconds", Order = 2)]
                [DefaultValue(0.075)]
                public float PasteBatchDelay = 0.075f;

                [JsonProperty(PropertyName = "Timed delay between copy batches, in seconds", Order = 3)]
                [DefaultValue(0.075)]
                public float CopyBatchDelay = 0.075f;

                [JsonProperty(PropertyName = "Timed delay between undo batches, in seconds", Order = 4)]
                [DefaultValue(0.075)]
                public float UndoBatchDelay = 0.075f;
            }

            public class CopyOptions
            {
                [JsonProperty(PropertyName = "Check radius from each entity (true/false)")]
                [DefaultValue(true)]
                public bool EachToEach { get; set; } = true;

                [JsonProperty(PropertyName = "Share (true/false)")]
                [DefaultValue(false)]
                public bool Share { get; set; } = false;

                [JsonProperty(PropertyName = "Tree (true/false)")]
                [DefaultValue(false)]
                public bool Tree { get; set; } = false;

                [JsonProperty(PropertyName = "Default radius to look for entities from block")]
                [DefaultValue(3.0f)]
                public float Radius { get; set; } = 3.0f;
            }

            public class PasteOptions
            {
                [JsonProperty(PropertyName = "Auth (true/false)")]
                [DefaultValue(false)]
                public bool Auth { get; set; } = false;

                [JsonProperty(PropertyName = "Deployables (true/false)")]
                [DefaultValue(true)]
                public bool Deployables { get; set; } = true;

                [JsonProperty(PropertyName = "Inventories (true/false)")]
                [DefaultValue(true)]
                public bool Inventories { get; set; } = true;

                [JsonProperty(PropertyName = "Vending Machines (true/false)")]
                [DefaultValue(true)]
                public bool VendingMachines { get; set; } = true;

                [JsonProperty(PropertyName = "Stability (true/false)")]
                [DefaultValue(true)]
                public bool Stability { get; set; } = true;

                [JsonProperty(PropertyName = "EntityOwner (true/false)")]
                [DefaultValue(true)]
                public bool EntityOwner { get; set; } = true;

                [JsonProperty(PropertyName = "DLC items and deployables (true/false)")]
                [DefaultValue(true)]
                public bool Dlc { get; set; } = true;

                [JsonProperty(PropertyName = "Skins (0=no skins, 1=all, 2=no paid skins, 3=allow specified only, 4=block specified only)")]
                [DefaultValue((int)EmbeddedSkinsMode.AllSkins)]
                public int SkinsMode { get; set; } = (int)EmbeddedSkinsMode.AllSkins;

                [JsonProperty(PropertyName = "When an entity fails to paste: (1=stop, 2=undo pasted, 3=continue)")]
                [DefaultValue((int)EmbeddedPasteErrorMode.Stop)]
                public int PasteErrorMode { get; set; } = (int)EmbeddedPasteErrorMode.Stop;

                [JsonProperty(PropertyName = "Specified Skins (skin id, like 2601577757, or item shortname for redirected skins, like hazmatsuit.spacesuit)")]
                public List<object> SpecifiedSkins { get; set; } = new();

                [JsonIgnore]
                public List<ulong> SpecifiedSkinIds = new();

                [JsonIgnore]
                public List<string> SpecifiedSkinRedirects = new();

            }

        }

        private void LoadVariables()
        {
            Config.Settings.DefaultValueHandling = DefaultValueHandling.Populate;

            _config = Config.ReadObject<ConfigData>();

            _config.Copy ??= new();
            _config.Paste ??= new();
            _config.LoopExecution ??= new();
            _config.BlockedPrefabs ??= new();
            _config.Paste.SpecifiedSkins ??= new();

            if (!IsValidSkinsMode(_config.Paste.SkinsMode))
            {
                PrintWarning("Invalid config value specified for 'Skins', resetting to default of 1 (all skins)");
                _config.Paste.SkinsMode = (int)EmbeddedSkinsMode.AllSkins;
            }

            if (!IsValidLoopMode(_config.LoopExecution.Mode))
            {
                PrintWarning("Invalid config value specified for 'Loop Execution Mode', resetting to default of 1 (timed delay)");
                _config.LoopExecution.Mode = (int)LoopMode.TimedDelay;
            }

            if (_config.LoopExecution.Mode == (int)LoopMode.Instant)
                PrintWarning("Loop execution mode is set to instant. Large operations can lag the server and may kick players.");

            if (!IsValidPasteErrorMode(_config.Paste.PasteErrorMode))
            {
                PrintWarning("Invalid config value specified for 'When an entity fails to paste', resetting to default of 1 (stop)");
                _config.Paste.PasteErrorMode = (int)EmbeddedPasteErrorMode.Stop;
            }

            for (var i = 0; i < _config.Paste.SpecifiedSkins.Count; i++)
            {
                var str = _config.Paste.SpecifiedSkins[i].ToString();
                if (string.IsNullOrEmpty(str))
                    continue;

                if (UInt64.TryParse(str, out var skinid))
                    _config.Paste.SpecifiedSkinIds.Add(skinid);
                else if (ItemManager.FindItemDefinition(str) != null)
                    _config.Paste.SpecifiedSkinRedirects.Add(str);
                else
                    PrintWarning($"Ignoring invalid item shortname in 'Specified Skins': {str}");
            }

            Config.WriteObject(_config, true);
        }

        protected override void LoadDefaultConfig()
        {
            var configData = new ConfigData
            {
                Copy = new ConfigData.CopyOptions(),
                Paste = new ConfigData.PasteOptions(),
                LoopExecution = new ConfigData.LoopExecutionConfig()
            };

            Config.WriteObject(configData, true);
        }

        private bool IsValidSkinsMode(int mode) => Enum.IsDefined(typeof(EmbeddedSkinsMode), mode);

        private bool IsValidLoopMode(int opt) => Enum.IsDefined(typeof(LoopMode), opt);

        private bool IsValidPasteErrorMode(int mode) => Enum.IsDefined(typeof(EmbeddedPasteErrorMode), mode);

        //Hooks

        private void InitEmbeddedCopyPaste()
        {
            _embeddedPermission.RegisterPermission(_copyPermission, this);
            _embeddedPermission.RegisterPermission(_listPermission, this);
            _embeddedPermission.RegisterPermission(_pastePermission, this);
            _embeddedPermission.RegisterPermission(_pastebackPermission, this);
            _embeddedPermission.RegisterPermission(_undoPermission, this);

            var compiledLangs = new Dictionary<string, Dictionary<string, string>>();

            foreach (var line in _messages)
            {
                foreach (var translate in line.Value)
                {
                    if (!compiledLangs.ContainsKey(translate.Key))
                        compiledLangs[translate.Key] = new Dictionary<string, string>();

                    compiledLangs[translate.Key][line.Key] = translate.Value;
                }
            }

            foreach (var cLangs in compiledLangs)
            {
                _embeddedLang.RegisterMessages(cLangs.Value, this, cLangs.Key);
            }

            LoadVariables();

            Vis.colBuffer = new Collider[8192 * 16];

            JsonConvert.DefaultSettings = () => new JsonSerializerSettings
            {
                Formatting = Formatting.Indented,
                ReferenceLoopHandling = ReferenceLoopHandling.Ignore
            };

            ProcessItemDefinitions();
        }

        // Heavily influenced by k1lly0u's Player DLC API plugin
        private void ProcessItemDefinitions()
        {
            if ((Steamworks.SteamInventory.Definitions?.Length ?? 0) == 0)
            {
                timer.In(3f, ProcessItemDefinitions);
                return;
            }

            const string WORKSHOP_ID = "workshopid";
            foreach (Steamworks.InventoryDef inventoryDef in Steamworks.SteamInventory.Definitions)
            {
                if (ulong.TryParse(inventoryDef.GetProperty(WORKSHOP_ID), out ulong skinId))
                    _paidSkinIds.Add(skinId);
            }

            for (int i = 0; i < ItemSkinDirectory.Instance.skins.Length; i++)
            {
                ItemSkinDirectory.Skin skin = ItemSkinDirectory.Instance.skins[i];
                _paidSkinIds.Add((ulong)skin.id);
            }

            foreach (ItemDefinition itemDef in ItemManager.itemList)
            {
                string prefabPath = GetPrefabPathFromItemDef(itemDef);
                if (!string.IsNullOrEmpty(prefabPath))
                {
                    _prefabToItemDef[prefabPath] = itemDef;
                    _itemDefToPrefab[itemDef] = prefabPath;
                }

                if (IsDlcItem(itemDef))
                {
                    _dlcItemIds.Add(itemDef.itemid);
                    if (!string.IsNullOrEmpty(prefabPath))
                        _dlcPrefabs.Add(prefabPath);
                }
            }

            Puts($"Skin detection initialized: {_paidSkinIds.Count} official skins, {_dlcItemIds.Count} DLC items. Processing {_pendingPastes.Count} queued paste(s).");

            _pasteReady = true;
            for (int i = 0; i < _pendingPastes.Count; i++)
            {
                var pasteData = _pendingPastes[i];
                timer.Once(i * 0.1f, () =>
                {
                    pasteData.StartLoop(PasteLoop(pasteData));
                });
            }
            _pendingPastes.Clear();
        }

        private string GetPrefabPathFromItemDef(ItemDefinition def)
        {
            if (def.TryGetComponent<ItemModDeployable>(out var deployable))
                return deployable.entityPrefab.resourcePath;

            if (def.TryGetComponent<ItemModEntity>(out var entity))
                return entity.entityPrefab.resourcePath;

            if (def.TryGetComponent<ItemModEntityReference>(out var entityRef))
                return entityRef.entityPrefab.resourcePath;

            return null;
        }

        public static bool IsDlcItem(ItemDefinition definition)
        {
            var parent = definition.Parent;
            return
                (definition.steamItem != null && definition.steamItem.id != 0) ||
                (definition.steamDlc != null && definition.steamDlc.dlcAppID != 0) ||
                (definition.Blueprint != null && definition.steamDlc != null) ||
                (parent != null && parent.Blueprint != null && parent.steamDlc != null) ||
                definition.isRedirectOf != null;
        }

        public ulong FilterSkinId(PasteData pasteData, ulong skinId)
        {
            if (skinId == 0)
                return skinId;

            return pasteData.SkinsMode switch
            {
                EmbeddedSkinsMode.NoSkins => 0,
                EmbeddedSkinsMode.NoPaidSkins when _paidSkinIds.Contains(skinId) => 0,
                EmbeddedSkinsMode.AllowSpecifiedOnly when !_config.Paste.SpecifiedSkinIds.Contains(skinId) => 0,
                EmbeddedSkinsMode.BlockSpecifiedOnly when _config.Paste.SpecifiedSkinIds.Contains(skinId) => 0,
                _ => skinId
            };
        }

        public bool GetItemDefinitionForPrefab(string prefabPath, out ItemDefinition def, bool useRedirect = true)
        {
            def = null;

            if (!_prefabToItemDef.TryGetValue(prefabPath, out def))
                return false;

            if (useRedirect && def?.isRedirectOf != null)
                def = def.isRedirectOf;

            return def != null;
        }

        private bool ShouldRedirectForSkinsMode(PasteData pasteData, ItemDefinition itemDef)
        {
            var useRedirect = pasteData.SkinsMode == EmbeddedSkinsMode.NoSkins ||
                              pasteData.SkinsMode == EmbeddedSkinsMode.NoPaidSkins;

            if (pasteData.SkinsMode == EmbeddedSkinsMode.AllowSpecifiedOnly ||
                pasteData.SkinsMode == EmbeddedSkinsMode.BlockSpecifiedOnly)
            {
                bool isInSpecifiedList = _config.Paste.SpecifiedSkinRedirects.Contains(itemDef.shortname);

                if (pasteData.SkinsMode == EmbeddedSkinsMode.AllowSpecifiedOnly && !isInSpecifiedList)
                    useRedirect = true;
                else if (pasteData.SkinsMode == EmbeddedSkinsMode.BlockSpecifiedOnly && isInSpecifiedList)
                    useRedirect = true;
            }

            return useRedirect;
        }
        #region API

        private bool IsPasteReady() => _pasteReady;

        private object TryCopyFromSteamId(ulong userId, string filename, string[] args, Action callback = null)
        {
            var player = BasePlayer.FindByID(userId);
            if (player == null)
                return Lang("NOT_FOUND_PLAYER");

            RaycastHit hit;

            if (!Physics.Raycast(player.eyes.HeadRay(), out hit, 1000f, _rayCopy))
                return Lang("NO_ENTITY_RAY", player.UserIDString);

            var entity = hit.GetEntity();
            if (!entity.IsValid())
                return Lang("NO_ENTITY_RAY", player.UserIDString);

            return TryCopy(hit.point, entity.GetNetworkRotation().eulerAngles, filename,
                DegreeToRadian(player.GetNetworkRotation().eulerAngles.y), args, player.IPlayer, callback);
        }

        private object TryPasteFromSteamId(ulong userId, string filename, string[] args, Action callback = null,
            Action<BaseEntity> callbackSpawned = null)
        {
            var player = BasePlayer.FindByID(userId);
            if (player == null)
                return Lang("NOT_FOUND_PLAYER");

            RaycastHit hit;

            if (!Physics.Raycast(player.eyes.HeadRay(), out hit, 1000f, _rayPaste))
                return Lang("NO_ENTITY_RAY", player.UserIDString);

            return TryPaste(hit.point, filename, player.IPlayer,
                DegreeToRadian(player.GetNetworkRotation().eulerAngles.y),
                args, callback: callback, callbackSpawned: callbackSpawned).Item1;
        }

        private object TryPasteFromVector3(Vector3 pos, float rotationCorrection, string filename, string[] args,
            Action callback = null, Action<BaseEntity> callbackSpawned = null, int loopMode = 0)
        {
            return TryPaste(pos, filename, _consolePlayer, rotationCorrection, args, callback: callback,
                callbackSpawned: callbackSpawned, loopMode: loopMode).Item1;
        }

        private object TryPasteFromPlayerVector3(BasePlayer player, Vector3 pos, float rotationCorrection,
            string filename, string[] args, Action callback = null, Action<BaseEntity> callbackSpawned = null)
        {
            if (player == null)
                return Lang("NOT_FOUND_PLAYER");
            return TryPaste(pos, filename, player.IPlayer, rotationCorrection, args,
                callback: callback, callbackSpawned: callbackSpawned).Item1;
        }

        private ValueTuple<object, Action> TryPasteFromVector3Cancellable(Vector3 pos, float rotationCorrection,
            string filename, string[] args,
            Action callback = null, Action<BaseEntity> callbackSpawned = null, int loopMode = 0)
        {
            var result = TryPaste(pos, filename, _consolePlayer, rotationCorrection, args, callback: callback,
                callbackSpawned: callbackSpawned, loopMode: loopMode);

            var pasteData = result.Item2;

            return new ValueTuple<object, Action>(result.Item1, () => pasteData.Cancelled = true);
        }

        #endregion

        //Other methods

        private object CheckCollision(HashSet<Dictionary<string, object>> entities, Vector3 startPos, float radius)
        {
            foreach (var entityobj in entities)
            {
                if (Physics.CheckSphere((Vector3)entityobj["position"], radius, _copyLayer))
                    return Lang("BLOCKING_PASTE");
            }

            return true;
        }

        private bool CheckPlaced(string prefabname, Vector3 pos, Quaternion rot)
        {
            const float maxDiff = 0.01f;

            var ents = Pool.Get<List<BaseEntity>>();
            try
            {
                Vis.Entities(pos, maxDiff, ents);

                foreach (var ent in ents)
                {
                    if (ent.IsDestroyed || ent.PrefabName != prefabname)
                        continue;

                    if (Vector3.Distance(ent.transform.position, pos) > maxDiff)
                    {
                        continue;
                    }

                    if (Vector3.Distance(ent.transform.rotation.eulerAngles, rot.eulerAngles) > maxDiff)
                    {
                        continue;
                    }

                    return true;
                }

                return false;
            }
            finally
            {
                Pool.FreeUnmanaged(ref ents);
            }
        }

        private void RemoveEntity(BaseEntity entity)
        {
            if (!entity.IsValid() || entity.IsDestroyed)
                return;

            // Cleanup the hotspot beloning to the node.
            var ore = entity as OreResourceEntity;
            if (ore != null)
            {
                ore.CleanupBonus();
            }

            var io = entity as IOEntity;
            if (io != null)
            {
                try { io.ClearConnections(); } catch { } // this can throw
            }

            var autoTurret = entity as AutoTurret;
            if (autoTurret != null)
            {
                AutoTurret.interferenceUpdateList.Remove(autoTurret);
            }

            entity.Kill();
        }

        private IEnumerator UndoLoop(UndoData undoData)
        {
            var entities = undoData.EntitiesToUndo;
            var player = undoData.Player;
            int entityIndex = 0;

            for (var i = entities.Count - 1; i >= 0; i--)
            {
                var baseEntity = entities.ElementAt(i);
                if (baseEntity is IItemContainerEntity)
                {
                    entities.Remove(baseEntity);
                    // Don't .Kill() the drone storage as it'll cause Drone.Update_Server() to NRE
                    if (baseEntity is DroneStorage droneStorage && droneStorage.inventory != null)
                    {
                        droneStorage.inventory.Clear();
                        continue;
                    }
                    RemoveEntity(baseEntity);
                    if (++entityIndex % _config.UndoBatchSize == 0 && undoData.TryGetBatchYield(_config.LoopExecution.UndoBatchDelay, out var batchYield))
                        yield return batchYield;
                }
            }

            // Take an amount of entities from the entity list (defined in config) and kill them. Will be repeated for every tick until there are no entities left.
            foreach (var p in entities)
            {
                RemoveEntity(p);
                if (++entityIndex % _config.UndoBatchSize == 0 && undoData.TryGetBatchYield(_config.LoopExecution.UndoBatchDelay, out var batchYield))
                    yield return batchYield;
            }

            if (player != null)
            {
                player.Reply(Lang("UNDO_SUCCESS", player.Id) + ": " + undoData.Filename);

                if (_lastPastes.TryGetValue(player.Id, out var checkFrom) && checkFrom.Count == 0)
                    _lastPastes.Remove(player.Id);
            }
        }

        private void Copy(Vector3 sourcePos, Vector3 sourceRot, string filename, float rotationCorrection,
            CopyMechanics copyMechanics, float range, bool saveTree, bool saveShare, bool eachToEach, IPlayer player,
            Action callback)
        {
            var currentLayer = _copyLayer;

            if (saveTree)
                currentLayer |= LayerMask.GetMask("Tree");

            var copyData = new CopyData
            {
                Filename = filename,
                CurrentLayer = currentLayer,
                RotCor = rotationCorrection,
                Range = range,
                SaveShare = saveShare,
                SaveTree = saveTree,
                CopyMechanics = copyMechanics,
                EachToEach = eachToEach,
                SourcePos = sourcePos,
                SourceRot = sourceRot,
                Player = player,
                BasePlayer = player.Object as BasePlayer,
                Callback = callback,
                ExecutionMode = (LoopMode)_config.LoopExecution.Mode
            };

            copyData.CheckFrom.Push(sourcePos);

            copyData.StartLoop(CopyLoop(copyData));
        }

        // Main loop for copy, will fetch all the data needed. Is called every tick untill copy is done (can't find any entities)
        private IEnumerator CopyLoop(CopyData copyData)
        {
            var checkFrom = copyData.CheckFrom;
            var houseList = copyData.HouseList;
            var buildingId = copyData.BuildingId;
            var copyMechanics = copyData.CopyMechanics;
            var range = copyData.Range;

            while (checkFrom.Count > 0)
            {
                var batchSize = checkFrom.Count < _config.CopyBatchSize ? checkFrom.Count : _config.CopyBatchSize;

                for (var i = 0; i < batchSize; i++)
                {
                    if (checkFrom.Count == 0)
                        break;

                    var list = Pool.Get<List<BaseEntity>>();
                    try
                    {
                        Vis.Entities(checkFrom.Pop(), range, list, copyData.CurrentLayer);

                        foreach (var entity in list)
                        {
                            // Skip entities that are already in the list
                            if (!entity.IsValid() || entity.HasParent())
                                continue;

                            // Skip metal detector flags
                            if (entity.GetComponent<MetalDetectorSource>() != null)
                                continue;

                            if (!houseList.Add(entity))
                                continue;

                            var buildingBlock = entity as BuildingBlock;
                            if (copyMechanics == CopyMechanics.Building)
                            {
                                buildingBlock ??= entity.GetComponentInParent<BuildingBlock>();

                                if (buildingBlock != null)
                                {
                                    if (buildingId == 0)
                                        buildingId = buildingBlock.buildingID;

                                    if (buildingId != buildingBlock.buildingID)
                                        continue;
                                }
                            }

                            if (buildingBlock != null)
                                QueueConnectedBlocks(copyData, buildingBlock);

                            var transform = entity.transform;
                            if (copyData.EachToEach && copyData.ScannedPositions.Add(transform.position))
                                checkFrom.Push(transform.position);

                            if (entity.GetComponent<BaseLock>() != null)
                                continue;

                            copyData.RawData.Add(EntityData(entity, transform.position,
                                transform.rotation.eulerAngles / Mathf.Rad2Deg, copyData));
                        }
                    }
                    finally
                    {
                        Pool.FreeUnmanaged(ref list);
                    }

                    copyData.BuildingId = buildingId;
                }

                if (checkFrom.Count > 0 && copyData.TryGetBatchYield(_config.LoopExecution.CopyBatchDelay, out var batchYield))
                    yield return batchYield;
            }

            var path = _subDirectory + copyData.Filename;
            var datafile = Interface.Oxide.DataFileSystem.GetFile(path);

            datafile.Clear();

            var sourcePos = copyData.SourcePos;

            datafile["default"] = new Dictionary<string, object>
            {
                {
                    "position", new Dictionary<string, object>
                        {
                            { "x", sourcePos.x.ToString() },
                            { "y", sourcePos.y.ToString() },
                            { "z", sourcePos.z.ToString() }
                        }
                },
                { "rotationy", copyData.SourceRot.y.ToString() },
                { "rotationdiff", copyData.RotCor.ToString() }
            };

            datafile["entities"] = copyData.RawData;
            datafile["protocol"] = new Dictionary<string, object>
            {
                { "items", 2 },
                { "version", Version }
            };

            Interface.Oxide.DataFileSystem.SaveDatafile(path);

            copyData.Player.Reply(Lang("COPY_SUCCESS", copyData.Player.Id, copyData.Filename));

            copyData.Callback?.Invoke();

            Interface.CallHook("OnCopyFinished", copyData.RawData, copyData.Filename, copyData.Player, copyData.SourcePos);
        }

        private void QueueConnectedBlocks(CopyData copyData, BuildingBlock block)
        {
            var checkFrom = copyData.CheckFrom;
            var scannedPositions = copyData.ScannedPositions;
            var houseList = copyData.HouseList;

            var links = block.GetEntityLinks();
            if (links == null || links.Count == 0)
                return;

            for (var i = 0; i < links.Count; i++)
            {
                var link = links[i];
                if (link == null)
                    continue;

                var connections = link.connections;
                for (var j = 0; j < connections.Length; j++)
                {
                    var neighbor = connections[j].owner as BuildingBlock;
                    if (neighbor != null && neighbor.IsValid() && !houseList.Contains(neighbor) && scannedPositions.Add(neighbor.transform.position))
                        checkFrom.Push(neighbor.transform.position);
                }
            }
        }

        private float DegreeToRadian(float angle)
        {
            return (float)(Math.PI * angle / 180.0f);
        }

        private Dictionary<string, object> EntityData(BaseEntity entity, Vector3 entPos, Vector3 entRot,
            CopyData copyData)
        {
            var normalizedPos = NormalizePosition(copyData.SourcePos, entPos, copyData.RotCor);
            var isChild = entity.HasParent();

            entRot.y -= copyData.RotCor;

            var data = new Dictionary<string, object>
            {
                { "prefabname", entity.PrefabName },
                { "skinid", entity.skinID },
                { "flags", TryCopyFlags(entity) },
                {
                    "pos", new Dictionary<string, object>
                    {
                        { "x", isChild ? entity.transform.localPosition.x.ToString() : normalizedPos.x.ToString() },
                        { "y", isChild ? entity.transform.localPosition.y.ToString() : normalizedPos.y.ToString() },
                        { "z", isChild ? entity.transform.localPosition.z.ToString() : normalizedPos.z.ToString() }
                    }
                },
                {
                    "rot", new Dictionary<string, object>
                    {
                        { "x", isChild ? entity.transform.localRotation.eulerAngles.x.ToString() : entRot.x.ToString() },
                        { "y", isChild ? entity.transform.localRotation.eulerAngles.y.ToString() : entRot.y.ToString() },
                        { "z", isChild ? entity.transform.localRotation.eulerAngles.z.ToString() : entRot.z.ToString() }
                    }
                },
                { "ownerid", entity.OwnerID }
            };

            if (entity.networkEntityScale)
            {
                var scale = entity.transform.localScale;
                data.Add("scale", new Dictionary<string, object>
                {
                    { "x", scale.x.ToString() },
                    { "y", scale.y.ToString() },
                    { "z", scale.z.ToString() }
                });
            }

            if (entity.HasParent())
            {
                if (entity.parentBone != 0)
                {
                    data.Add("parentbone", StringPool.Get(entity.parentBone));
                }

                if (GetSlot(entity.GetParentEntity(), entity, out BaseEntity.Slot? theslot) && theslot != null)
                {
                    data.Add("slot", (int)theslot);
                }
            }

            if (entity.children != null && entity.children.Count > 0)
            {
                var children = new List<object>();
                foreach (var child in entity.children)
                {
                    if (!child.IsValid() || child is BasePlayer)
                        continue;

                    children.Add(EntityData(child, child.transform.position, child.transform.rotation.eulerAngles, copyData));
                }

                if( children.Count > 0 )
                    data.Add("children", children);
            }

            var growableEntity = entity as GrowableEntity;
            if (growableEntity != null)
            {
                var genes = GrowableGeneEncoding.EncodeGenesToInt(growableEntity.Genes);
                if (genes > 0)
                    data.Add("genes", genes);

                var previousGenes = GrowableGeneEncoding.EncodePreviousGenesToInt(growableEntity.Genes);
                if (previousGenes > 0)
                    data.Add("previousGenes", previousGenes);

                data.Add("state", growableEntity.State);
                data.Add("totalAge", growableEntity.Age);
                data.Add("stageAge", growableEntity.stageAge);
                data.Add("yieldFraction", growableEntity.Yield);
                data.Add("yieldPool", growableEntity.yieldPool);
                data.Add("fertilized", growableEntity.Fertilized);

                var perent = growableEntity.GetParentEntity();
                if (perent != null)
                {
                    data.Add("hasParent", true);
                }
            }

            // TryCopySlots(entity, data, copyData.SaveShare);

            var codeLock = entity.GetComponent<CodeLock>();
            if (codeLock != null)
            {
                data.Add("code", codeLock.code);

                if (copyData.SaveShare)
                    data.Add("whitelistPlayers", codeLock.whitelistPlayers);

                if (codeLock.guestCode != null && codeLock.guestCode.Length == 4)
                {
                    data.Add("guestCode", codeLock.guestCode);

                    if (copyData.SaveShare)
                        data.Add("guestPlayers", codeLock.guestPlayers);
                }
            }
            
            var keyLock = entity.GetComponent<KeyLock>();
            if (keyLock != null)
            {
                data.Add("code", keyLock.keyCode.ToString());
                data.Add("firstKeyCreated", keyLock.firstKeyCreated);
            }
            
            var buildingblock = entity as BuildingBlock;

            if (buildingblock != null)
            {
                data.Add("grade", buildingblock.grade);
                if (buildingblock.colorId != 0)
                {
                    data.Add("customColour", buildingblock.colorId);
                }

                if (buildingblock.HasWallpaper(0))
                {
                    data.Add("wallpaperID", buildingblock.wallpaperID);
                    data.Add("wallpaperHealth", buildingblock.wallpaperHealth);
                    data.Add("wallpaperRotation", buildingblock.wallpaperRotation);
                }

                if (buildingblock.HasWallpaper(1))
                {
                    data.Add("wallpaperID2", buildingblock.wallpaperID2);
                    data.Add("wallpaperHealth2", buildingblock.wallpaperHealth2);
                    data.Add("wallpaperRotation2", buildingblock.wallpaperRotation2);
                }
            }

            var container = entity as IItemContainerEntity;
            if (container != null && container.inventory != null)
            {
                ExtractInventory(data, container.inventory, copyData);
            }

            var iSignage = entity as ISignage;
            if (iSignage != null)
            {
                ExtractTextures(data, iSignage.GetTextureCRCs(), entity);
            }

            var photoEntity = entity as PhotoEntity;
            if (photoEntity != null)
            {
                ExtractTextures(data, photoEntity.GetContentCRCs, entity);
            }

            var baseSculpture = entity as BaseSculpture;
            if (baseSculpture != null && baseSculpture.crc != 0)
            {
                var sculptureData = FileStorage.server.Get(entity.net.ID, 0UL, baseSculpture.crc);
                if (sculptureData != null && sculptureData.Length != 0)
                    data.Add("sculpture", Convert.ToBase64String(sculptureData));
            }

            var photoFrame = entity as PhotoFrame;
            if (photoFrame != null && photoFrame._photoEntity.uid.IsValid)
            {
                data.Add("photoEntity", photoFrame._photoEntity.uid.Value);
            }

            var signContent = entity as SignContent;
            if (signContent != null)
            {
                ExtractTextures(data, signContent.GetContentCRCs, entity);
            }

            var paintedItemStorageEntity = entity as PaintedItemStorageEntity;
            if (paintedItemStorageEntity != null)
            {
                ExtractTextures(data, paintedItemStorageEntity.GetContentCRCs, entity);
            }

            var shutterFrame = entity as ShutterFrame;
            if (shutterFrame != null)
                data.Add("isShutterOpen", shutterFrame.IsShutterOpen);

            var ornateFrame = entity as OrnateFrame;
            if (ornateFrame != null)
            {
                data.Add("frameText", ornateFrame.FrameText);
                data.Add("textColour", SerializeUnityEngineColor(ornateFrame.TextColour));
            }

            var lights = entity as ChristmasLights;
            if (lights != null)
            {
                data.Add("animationStyle", lights.animationStyle);
            }

            var stringLights = entity as StringLights;
            if (stringLights != null)
            {
                var lightsPointsList = new List<Dictionary<string, object>>();
                foreach (var pointEntry in stringLights.points)
                {
                    lightsPointsList.Add(new Dictionary<string, object>
                    {
                        { "normal", pointEntry.normal },
                        { "point", NormalizePosition(copyData.SourcePos, stringLights.transform.TransformPoint(pointEntry.point), copyData.RotCor) },
                        { "slack", pointEntry.slack },
                    });
                }
                data.Add("points", lightsPointsList);
                data.Add("lengthUsed", stringLights.lengthUsed);
            }

            var chandelier = entity as Chandelier;
            if (chandelier != null)
            {
                data.Add("chandelierLength", chandelier.ChandelierLength);
            }

            var orientableLight = entity as OrientableLight;
            if (orientableLight != null)
            {
                data.Add("pitchAmount", orientableLight.pitchAmount);
                data.Add("yawAmount", orientableLight.yawAmount);
            }

            var mannequin = entity as Mannequin;
            if (mannequin != null)
            {
                data.Add("poseIndex", mannequin.PoseIndex);
            }

            var partyBalloon = entity as PartyBalloon;
            if (partyBalloon != null)
            {
                data.Add("balloonText", partyBalloon.BalloonText);
                data.Add("balloonColour", SerializeUnityEngineColor(partyBalloon.BalloonColour));
                data.Add("textColour", SerializeUnityEngineColor(partyBalloon.TextColour));
            }

            var playerBoat = entity as PlayerBoat;
            if (playerBoat != null)
            {
                data.Add("lastEditLocalPos", new Dictionary<string, object>
                {
                    { "x", playerBoat.lastEditLocalPos.x.ToString() },
                    { "y", playerBoat.lastEditLocalPos.y.ToString() },
                    { "z", playerBoat.lastEditLocalPos.z.ToString() }
                });
                data.Add("lastEditLocalRot", new Dictionary<string, object>
                {
                    { "x", playerBoat.lastEditLocalRot.x.ToString() },
                    { "y", playerBoat.lastEditLocalRot.y.ToString() },
                    { "z", playerBoat.lastEditLocalRot.z.ToString() }
                });
            }

            if (copyData.SaveShare)
            {
                var sleepingBag = entity as SleepingBag;

                if (sleepingBag != null)
                {
                    data.Add("sleepingbag", new Dictionary<string, object>
                    {
                        { "niceName", sleepingBag.niceName },
                        { "deployerUserID", sleepingBag.deployerUserID },
                        { "isPublic", sleepingBag.IsPublic() }
                    });
                }

                var cupboard = entity as BuildingPrivlidge;

                if (cupboard != null)
                {
                    data.Add("cupboard", new Dictionary<string, object>
                    {
                        { "authorizedPlayers", cupboard.authorizedPlayers.ToList() }
                    });
                }

                var autoTurret = entity as AutoTurret;

                if (autoTurret != null)
                {
                    data.Add("autoturret", new Dictionary<string, object>
                    {
                        { "authorizedPlayers", autoTurret.authorizedPlayers.ToList() }
                    });
                }

                var steeringWheel = entity as SteeringWheel;
                if (steeringWheel != null && steeringWheel.Privilege != null)
                {
                    var dict = new Dictionary<string, object>
                    {
                        { "authorizedPlayers", steeringWheel.Privilege.authorizedPlayers.ToList() }
                    };

                    if (steeringWheel.BoatLock != null && steeringWheel.BoatLock.HasALock)
                        dict["code"] = steeringWheel.BoatLock.Code;

                    data.Add("steeringWheel", dict);
                }
            }

            var firework = entity as PatternFirework;
            if (firework != null && firework?.Design != null && firework?.Design?.stars != null)
            {
                data.Add("patternfirework", new Dictionary<string, object>
                {
                    { "editedBy", firework.Design.editedBy },
                    { "stars", SerializeStarPattern(firework.Design.stars) },
                });
            }

            var tinCanAlarm = entity as TinCanAlarm;
            if (tinCanAlarm != null)
            {
                if (tinCanAlarm.endPoint != Vector3.zero)
                {
                    data.Add("endPoint", NormalizePosition(copyData.SourcePos, tinCanAlarm.endPoint, copyData.RotCor));
                }
            }

            var cctvRc = entity as CCTV_RC;
            if (cctvRc != null)
            {
                data.Add("cctv", new Dictionary<string, object>
                {
                    { "yaw", cctvRc.yawAmount },
                    { "pitch", cctvRc.pitchAmount },
                    { "rcIdentifier", cctvRc.rcIdentifier }
                });
            }

            var computerStation = entity as ComputerStation;
            if (computerStation != null)
            {
                data.Add("bookmarks", computerStation.GenerateControlBookmarkString());
            }

            var wantedPoster = entity as WantedPoster;
            if (wantedPoster != null)
            {
                data.Add("wantedPoster", new Dictionary<string, object>
                {
                    { "playerId", wantedPoster.playerId },
                    { "playerName", wantedPoster.playerName }
                });
            }

            var headEntity = entity as HeadEntity;
            if (headEntity != null)
            {
                ExtractHeadData(data, headEntity.CurrentTrophyData);
            }

            var huntingTrophy = entity as HuntingTrophy;
            if (huntingTrophy != null)
            {
                ExtractHeadData(data, huntingTrophy.CurrentTrophyData);
            }

            // Save RF frequencies for non-IOEntity RF objects (IOEntity frequencies are handled separately)
            var rfObject = entity as IRFObject;
            if (rfObject != null && entity is not IOEntity)
            {
                var frequency = rfObject.GetFrequency();
                if (frequency > 0)
                    data.Add("frequency", frequency);
            }

            var cassette = entity as Cassette;
            if (cassette != null)
            {
                ExtractCassette(data, cassette);
            }

            var elevator = entity as Elevator;
            if (elevator != null)
            {
                data.Add("Floor", elevator.Floor);
                if (elevator.liftEntity.uid.Value != 0)
                    data.Add("liftEntityID", elevator.liftEntity.uid.Value);
            }

            var weaponRack = entity as WeaponRack;
            if (weaponRack != null)
            {
                var gridSlots = new List<object>();
                foreach (var weaponRackGridSlot in weaponRack.gridSlots)
                {
                    if (weaponRackGridSlot != null && weaponRackGridSlot.Used)
                    {
                        gridSlots.Add(new Dictionary<string, object>
                        {
                            { "GridSlotIndex", weaponRackGridSlot.GridSlotIndex },
                            { "InventoryIndex", weaponRackGridSlot.InventoryIndex },
                            { "Rotation", weaponRackGridSlot.Rotation },
                        });
                    }
                }

                data.Add("gridSlots", gridSlots);
            }

            var commandBlock = entity as global::CommandBlock;
            if (commandBlock != null)
            {
                data.Add("currentCommand", commandBlock.currentCommand);
                data.Add("lastPlayerID", commandBlock.lastPlayerID);
            }

            var phoneController = entity.GetComponent<PhoneController>();
            if (phoneController != null && phoneController.savedVoicemail != null && phoneController.savedVoicemail.Count > 0)
            {
                var savedVoicemail = new List<object>();
                foreach (var voicemail in phoneController.savedVoicemail)
                {
                    var oggByte = FileStorage.server.Get(entity.net.ID, voicemail.audioId, voicemail.audioId);
                    if (oggByte != null)
                    {
                        savedVoicemail.Add(new Dictionary<string, object>
                        {
                            { "audio", Convert.ToBase64String(oggByte) },
                            { "userName", voicemail.userName }
                        });
                    }
                }

                data.Add("savedVoicemail", savedVoicemail);
            }

            var vendingMachine = entity as VendingMachine;

            if (vendingMachine != null)
            {
                var sellOrders = new List<object>();

                foreach (var vendItem in vendingMachine.sellOrders.sellOrders)
                {
                    sellOrders.Add(new Dictionary<string, object>
                    {
                        { "itemToSellID", vendItem.itemToSellID },
                        { "itemToSellAmount", vendItem.itemToSellAmount },
                        { "currencyID", vendItem.currencyID },
                        { "currencyAmountPerItem", vendItem.currencyAmountPerItem },
                        { "inStock", vendItem.inStock },
                        { "currencyIsBP", vendItem.currencyIsBP },
                        { "itemToSellIsBP", vendItem.itemToSellIsBP },
                        { "itemCondition", vendItem.itemCondition },
                        { "itemConditionMax", vendItem.itemConditionMax },
                        { "instanceData", vendItem.instanceData },
                        { "attachmentsList", vendItem.attachmentsList },
                        { "totalAttachmentSlots", vendItem.totalAttachmentSlots },
                        { "priceMultiplier", vendItem.priceMultiplier },
                        { "ammoType", vendItem.ammoType },
                        { "ammoCount", vendItem.ammoCount },
                        { "receivedQuantityMultiplier", vendItem.receivedQuantityMultiplier },
                        { "sellSkinId", vendItem.sellSkinId },
                        { "costSkinId", vendItem.costSkinId }
                    });
                }

                data.Add("vendingmachine", new Dictionary<string, object>
                {
                    { "shopName", vendingMachine.shopName },
                    { "isBroadcasting", vendingMachine.IsBroadcasting() },
                    { "sellOrders", sellOrders }
                });
            }

            var ridableHorse2 = entity as RidableHorse;
            if (ridableHorse2 != null)
            {
                data.Add("currentBreedIndex", ridableHorse2.currentBreedIndex);
                if (ridableHorse2.IsTowing && ridableHorse2.towingEntityId.IsValid)
                    data.Add("towingEntityId", ridableHorse2.towingEntityId.Value);
            }

            if (entity is FarmableAnimal farmableAnimal && farmableAnimal.IsValid() && !farmableAnimal.IsDestroyed)
            {
                data["hunger"] = farmableAnimal.AnimalHunger;
                data["thirst"] = farmableAnimal.AnimalThirst;
                data["love"] = farmableAnimal.AnimalLove;
                data["sunlight"] = farmableAnimal.AnimalSunlight;
                data["animalName"] = farmableAnimal.AnimalName;
            }

            if (entity is ChickenCoop chickenCoop && chickenCoop.IsValid() && !chickenCoop.IsDestroyed)
            {
                if (chickenCoop.HasFlag(BaseEntity.Flags.Reserved1))
                {
                    var timeUntilHatches = Facepunch.Pool.Get<List<string>>();
                    for (var i = 0; i < chickenCoop.Animals.Count; i++)
                    {
                        var animal = chickenCoop.Animals[i];
                        if (animal.TimeUntilHatch > 0.0)
                            timeUntilHatches.Add(animal.TimeUntilHatch.ToString());
                    }
                    if (timeUntilHatches.Count > 0)
                        data.Add("timeUntilHatches", timeUntilHatches.ToArray());

                    Facepunch.Pool.FreeUnmanaged(ref timeUntilHatches);
                }
            }

            var constructableEntity = entity as ConstructableEntity;
            if (constructableEntity != null && constructableEntity.currentMaterials.Length > 0)
            {
                data.Add("currentMaterials", constructableEntity.currentMaterials.ToArray());
                data.Add("health", constructableEntity.Health());
            }

            var planterBox = entity as PlanterBox;
            if (planterBox != null)
                data.Add("soilSaturation", planterBox.soilSaturation);

            var boomBox = entity.GetComponent<BoomBox>();
            if (boomBox != null)
                ExtractBoomBox(data, boomBox);

            var deployableBoomBox = entity as DeployableBoomBox;
            if (deployableBoomBox != null)
                data.Add("volume", deployableBoomBox.Volume);

            var dartsGameBoard = entity as DartsGameBoard;
            if (dartsGameBoard != null && dartsGameBoard.Leaderboard != null && dartsGameBoard.Leaderboard.Count > 0)
            {
                var leaderboard = new List<object>(Math.Min(dartsGameBoard.Leaderboard.Count, 5));
                for (var i = 0; i < dartsGameBoard.Leaderboard.Count && i < 5; i++)
                {
                    var entry = dartsGameBoard.Leaderboard[i];
                    if (entry == null)
                        continue;

                    leaderboard.Add(new Dictionary<string, object>
                    {
                        { "userid", entry.userid },
                        { "playerName", entry.playerName },
                        { "dartsThrown", entry.dartsThrown },
                        { "timeTaken", entry.timeTaken }
                    });
                }

                if (leaderboard.Count > 0)
                    data.Add("dartsLeaderboard", leaderboard);
            }

            var ioEntity = entity as IOEntity;

            if (ioEntity.IsValid() && !ioEntity.IsDestroyed)
            {
                var ioData = new Dictionary<string, object>();
                var inputs = ioEntity.inputs.Select(input => new Dictionary<string, object>
                    {
                        { "connectedID", input.connectedTo.entityRef.uid.Value },
                        { "connectedToSlot", input.connectedToSlot },
                        { "niceName", input.niceName },
                        { "wireColour", input.wireColour },
                        { "type", (int)input.type }
                    })
                    .Cast<object>()
                    .ToList();

                ioData.Add("inputs", inputs);

                var outputs = new List<object>();
                foreach (var output in ioEntity.outputs)
                {
                    var ioConnection = new Dictionary<string, object>
                    {
                        { "connectedID", output.connectedTo.entityRef.uid.Value },
                        { "connectedToSlot", output.connectedToSlot },
                        { "niceName", output.niceName },
                        { "wireColour", output.wireColour },
                        { "type", (int)output.type },
                        { "linePoints", output.linePoints?.ToList() ?? new List<Vector3>() },
                        { "lineAnchors", output.lineAnchors != null ? GetLineAnchors(output.lineAnchors, ioEntity) : new List<object>() },
                        { "slackLevels", output.slackLevels?.ToList() ?? new List<float>() },
                    };

                    outputs.Add(ioConnection);
                }

                ioData.Add("outputs", outputs);
                ioData.Add("oldID", ioEntity.net.ID.Value);
                var electricalBranch = ioEntity as ElectricalBranch;
                if (electricalBranch != null)
                {
                    ioData.Add("branchAmount", electricalBranch.branchAmount);
                }

                var counter = ioEntity as PowerCounter;
                if (counter != null)
                {
                    ioData.Add("targetNumber", counter.GetTarget());
                    ioData.Add("counterNumber", counter.counterNumber);
                }

                var timerSwitch = ioEntity as TimerSwitch;
                if (timerSwitch != null)
                {
                    ioData.Add("timerLength", timerSwitch.timerLength);
                }

                var rfBroadcaster = ioEntity as IRFObject;
                if (rfBroadcaster != null)
                {
                    ioData.Add("frequency", rfBroadcaster.GetFrequency());
                }

                var seismicSensor = ioEntity as SeismicSensor;
                if (seismicSensor != null)
                {
                    ioData.Add("range", seismicSensor.range);
                }

                var conveyor = ioEntity as IndustrialConveyor;
                if (conveyor != null)
                {
                    ioData.Add("industrialconveyormode", (int)conveyor.mode);
                    ioData.Add("industrialconveyorfilteritems", SerializeConveyorFilter(conveyor.filterItems));
                }

                var audioVisual = ioEntity as AudioVisualisationEntity;
                if (audioVisual != null)
                {
                    ioData.Add("colour", (int)audioVisual.currentColour);
                    ioData.Add("volumeSensitivity", (int)audioVisual.currentVolumeSensitivity);
                    ioData.Add("speed", (int)audioVisual.currentSpeed);
                    ioData.Add("gradient", audioVisual.currentGradient);
                    if (audioVisual.connectedTo.IsValid(true))
                        ioData.Add("connectedTo", audioVisual.connectedTo.uid.Value);
                }

                var digitalClock = ioEntity as DigitalClock;
                if (digitalClock != null)
                {
                    var alarms = new List<object>();
                    foreach (var alarm in digitalClock.alarms)
                    {
                        alarms.Add(new Dictionary<string, object>
                        {
                            { "time", alarm.time },
                            { "active", alarm.active },
                        });
                    }

                    ioData.Add("muted", digitalClock.muted);
                    ioData.Add("alarms", alarms);
                }

                var electricBattery = ioEntity as ElectricBattery;
                if (electricBattery != null)
                    ioData.Add("rustWattSeconds", electricBattery.rustWattSeconds);

                data.Add("IOEntity", ioData);
            }

            if (entity is StorageContainer or Door or ITowing or ElevatorLift ||
                (isChild && entity is not IOEntity))
            {
                data.Add("oldID", entity.net.ID.Value);
            }

            return data;
        }
        
        private List<object> GetLineAnchors(IOEntity.LineAnchor[] lineAnchors, IOEntity ioEntity)
        {
            var anchors = new List<object>();
            foreach (var anchor in lineAnchors)
            {
                anchors.Add(new Dictionary<string, object>
                {
                    { "position", new Dictionary<string, object>
                        {
                            { "x", anchor.position.x.ToString() },
                            { "y", anchor.position.y.ToString() },
                            { "z", anchor.position.z.ToString() }
                        }
                    },
                    { "index", anchor.index },
                    { "boneName", anchor.boneName },
                    { "entityRefID", anchor.entityRef.uid.Value }
                });
            }

            return anchors;
        }

        private object FindBestHeight(HashSet<Dictionary<string, object>> entities, Vector3 startPos)
        {
            var maxHeight = 0f;

            foreach (var entity in entities)
            {
                var prefab = (string)entity["prefabname"];
                if (prefab.Contains("/foundation/") || prefab.Contains("/foundation.triangle/"))
                {
                    var foundHeight = GetGround((Vector3)entity["position"]);

                    if (foundHeight != null)
                    {
                        var height = (Vector3)foundHeight;

                        if (height.y > maxHeight)
                            maxHeight = height.y;
                    }
                }
            }

            maxHeight += 1f;

            return maxHeight;
        }

        private bool FindRayEntity(Vector3 sourcePos, Vector3 sourceDir, out Vector3 point, out BaseEntity entity,
            int rayLayer)
        {
            RaycastHit hitinfo;
            entity = null;
            point = Vector3.zero;

            if (!Physics.Raycast(sourcePos, sourceDir, out hitinfo, 1000f, rayLayer))
                return false;

            entity = hitinfo.GetEntity();
            point = hitinfo.point;

            return true;
        }

        private byte[] FixSignage(ISignage iSignage, byte[] imageBytes)
        {
            var sign = iSignage as Signage;

            if (sign == null || !_signSizes.ContainsKey(sign.ShortPrefabName))
                return imageBytes;

            var size = Math.Max(sign.paintableSources.Length, 1);
            if (sign.textureIDs == null || sign.textureIDs.Length != size)
            {
                Array.Resize(ref sign.textureIDs, size);
            }

            return ImageResize(imageBytes, _signSizes[sign.ShortPrefabName].Width,
                _signSizes[sign.ShortPrefabName].Height);
        }

        private object GetGround(Vector3 pos)
        {
            RaycastHit hitInfo;
            pos += new Vector3(0, 100, 0);

            if (Physics.Raycast(pos, Vector3.down, out hitInfo, 200, _groundLayer))
                return hitInfo.point;

            return null;
        }

        private int GetItemId(int itemId)
        {
            if (ReplaceItemId.ContainsKey(itemId))
                return ReplaceItemId[itemId];

            return itemId;
        }

        private string GetPrefabName(string prefabName)
        {
            if (ReplacePrefab.TryGetValue(prefabName, out string replacementPrefab))
                return replacementPrefab;

            return prefabName;
        }

        private bool HasAccess(IPlayer player, string permName)
        {
            return player.IsAdmin || player.HasPermission(permName);
        }

        private static bool IsPNG(byte[] imageBytes)
        {
            return imageBytes is { Length: >= 8 } &&
                   imageBytes[0] == 0x89 && imageBytes[1] == 0x50 &&
                   imageBytes[2] == 0x4E && imageBytes[3] == 0x47 &&
                   imageBytes[4] == 0x0D && imageBytes[5] == 0x0A &&
                   imageBytes[6] == 0x1A && imageBytes[7] == 0x0A;
        }

        private byte[] ImageResize(byte[] imageBytes, int width, int height)
        {
            if (imageBytes == null || imageBytes.Length == 0 || width <= 0 || height <= 0)
                return imageBytes;

            var sourceStream = new MemoryStream(imageBytes, writable: false);
            using var src = new Bitmap(sourceStream);

            var output = new MemoryStream();
            if (src.Width == width && src.Height == height)
            {
                if (IsPNG(imageBytes))
                    return imageBytes;

                src.Save(output, ImageFormat.Png);
            }
            else
            {
                using var dest = new Bitmap(width, height, PixelFormat.Format24bppRgb);
                dest.SetResolution(src.HorizontalResolution, src.VerticalResolution);

                using var wrap = new ImageAttributes();
                wrap.SetWrapMode(WrapMode.TileFlipXY);

                var destRect = new Rectangle(0, 0, width, height);

                using var g = Graphics.FromImage(dest);
                g.DrawImage(src, destRect, 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, wrap);

                dest.Save(output, ImageFormat.Png);
            }

            return output.ToArray();
        }

        private string Lang(string key, string userId = null, params object[] args) =>
            string.Format(_embeddedLang.GetMessage(key, this, userId), args);

        private Vector3 NormalizePosition(Vector3 initialPos, Vector3 currentPos, float diffRot)
        {
            var transformedPos = currentPos - initialPos;
            var newX = transformedPos.x * (float)Math.Cos(-diffRot) +
                       transformedPos.z * (float)Math.Sin(-diffRot);
            var newZ = transformedPos.z * (float)Math.Cos(-diffRot) -
                       transformedPos.x * (float)Math.Sin(-diffRot);

            transformedPos.x = newX;
            transformedPos.z = newZ;

            return transformedPos;
        }

        private PasteData Paste(ICollection<Dictionary<string, object>> entities, Dictionary<string, object> protocol,
            bool ownership, Vector3 startPos, IPlayer player, bool stability, float rotationCorrection,
            float heightAdj, bool auth, Action callback, Action<BaseEntity> callbackSpawned, string filename,
            bool checkPlaced, bool enableSaving = true, bool? dlc = null, int? skinsMode = null,
            int? loopMode = null, int? pasteErrorMode = null)
        {
            //Settings

            var isItemReplace = !protocol.ContainsKey("items");

            var eulerRotation = new Vector3(0f, rotationCorrection * Mathf.Rad2Deg, 0f);
            var quaternionRotation = Quaternion.Euler(eulerRotation);
            
            // Parse VersionNumber
            var version = protocol.ContainsKey("version") ? protocol["version"] as Dictionary<string, object> : null;
            
            VersionNumber vNumber = default;
            if (version != null)
                vNumber = new VersionNumber((int)version["Major"], (int)version["Minor"], (int)version["Patch"]);
            
            var pasteData = new PasteData
            {
                HeightAdj = heightAdj,
                IsItemReplace = isItemReplace,
                Entities = entities,
                Player = player,
                BasePlayer = player.Object as BasePlayer,
                QuaternionRotation = quaternionRotation,
                StartPos = startPos,
                Stability = stability,
                Auth = auth,
                Ownership = ownership,
                CallbackFinished = callback,
                CallbackSpawned = callbackSpawned,
                Filename = filename,
                CheckPlaced = checkPlaced,
                Version = vNumber,
                EnableSaving = enableSaving,
                Dlc = dlc ?? _config.Paste.Dlc,
                SkinsMode = (EmbeddedSkinsMode)(skinsMode.HasValue && IsValidSkinsMode(skinsMode.Value)
                    ? skinsMode.Value
                    : _config.Paste.SkinsMode),
                ExecutionMode = (LoopMode)(loopMode.HasValue && IsValidLoopMode(loopMode.Value)
                    ? loopMode.Value
                    : _config.LoopExecution.Mode),
                PasteErrorMode = (EmbeddedPasteErrorMode)(pasteErrorMode.HasValue && IsValidPasteErrorMode(pasteErrorMode.Value)
                    ? pasteErrorMode.Value
                    : _config.Paste.PasteErrorMode)
            };

            if (!_pasteReady)
            {
                PrintWarning($"Pasting '{filename}' has been queued: waiting for Steam definitions");
                _pendingPastes.Add(pasteData);
            }
            else
                NextTick(() => pasteData.StartLoop(PasteLoop(pasteData)));

            return pasteData;
        }

        private IEnumerator PasteLoop(PasteData pasteData)
        {
            if (pasteData.Cancelled)
            {
                var undoData = new UndoData
                {
                    EntitiesToUndo = pasteData.PastedEntities,
                    Player = pasteData.Player,
                    ExecutionMode = pasteData.ExecutionMode,
                    Filename = pasteData.Filename
                };

                undoData.StartLoop(UndoLoop(undoData));

                yield break;
            }

            int entityIndex = 0;

            foreach (var data in pasteData.Entities.ToList())
            {
                pasteData.Entities.Remove(data);

                try
                {
                    PasteEntity(data, pasteData);
                }
                catch (Exception ex)
                {
                    PrintWarning("There was a problem pasting \"{0}\": Failed to paste entity \"{1}\" - {2}",
                        pasteData.Filename,
                        (string)data["prefabname"],
                        ex);

                    pasteData.Player.Reply(Lang("PASTE_FAILED", pasteData.Player.Id, pasteData.Filename));

                    if (pasteData.PasteErrorMode == EmbeddedPasteErrorMode.UndoPasted)
                    {
                        var undoData = new UndoData
                        {
                            EntitiesToUndo = pasteData.PastedEntities,
                            Player = pasteData.Player,
                            ExecutionMode = pasteData.ExecutionMode,
                            Filename = pasteData.Filename
                        };

                        undoData.StartLoop(UndoLoop(undoData));
                    }

                    if (pasteData.PasteErrorMode != EmbeddedPasteErrorMode.Continue)
                        yield break;
                }

                if (++entityIndex % _config.PasteBatchSize == 0 && pasteData.TryGetBatchYield(_config.LoopExecution.PasteBatchDelay, out var batchYield))
                    yield return batchYield;
            }

            if (pasteData.Version <= new VersionNumber(4, 2, 7))
                SnapLegacyFloorFrameEntities(pasteData);

            foreach (var entity in pasteData.StabilityEntities)
            {
                entity.grounded = false;
                entity.InitializeSupports();
                entity.UpdateStability();
            }

            TrySplitPastedBuilding(pasteData);
            PasteDelayedCupboards(pasteData);

            // Adjust IOEntity positions to fix alignment issues for older file versions
            if (pasteData.Version < new VersionNumber(4, 2, 0))
                pasteData.checkPosition = Pool.Get<List<IOEntity>>();

            foreach (var ioData in pasteData.EntityLookup.Values.ToArray())
                ProgressIOEntity(ioData, pasteData);

            if (pasteData.checkPosition != null)
            {
                AdjustIOEntityPositions(pasteData);
                Pool.FreeUnmanaged(ref pasteData.checkPosition);
            }

            foreach (var keyPair in pasteData.ItemsWithSubEntity)
            {
                SetItemSubEntity(pasteData, keyPair.Value, keyPair.Key);
            }

            foreach (var adapter in pasteData.industrialStorageAdaptors)
            {
                if (adapter == null || adapter.IsDestroyed) { continue; } // checking both is good too
                if (!adapter.HasParent())
                {
                    using var ents = Facepunch.Pool.Get<PooledList<BaseEntity>>(); // prevent pool leak on SetParent exception, caused by other plugins
                    Vis.Entities(adapter.transform.position + (adapter.transform.up * -0.2f), 0.01f, ents);
                    if (ents.Count > 0)
                    {
                        adapter.SetParent(ents[0], true, true);
                    }
                }
                adapter.MarkDirtyForceUpdateOutputs();
                adapter.SendNetworkUpdateImmediate();
                adapter.RefreshIndustrialPreventBuilding();
                adapter.NotifyIndustrialNetworkChanged();
            }

            pasteData.FinalProcessingActions.ForEach(action => action());

            pasteData.Player.Reply(Lang("PASTE_SUCCESS", pasteData.Player.Id) + ": " + pasteData.Filename);

#if DEBUG
            pasteData.Player.Reply($"Stopwatch took: {pasteData.Sw.Elapsed.TotalMilliseconds} ms");
#endif

            if (!_lastPastes.TryGetValue(pasteData.Player.Id, out var checkFrom))
                _lastPastes[pasteData.Player.Id] = checkFrom = new();

            checkFrom.Push(new() { Entities = pasteData.PastedEntities, Filename = pasteData.Filename });

            pasteData.CallbackFinished?.Invoke();

            Interface.CallHook("OnPasteFinished", pasteData.PastedEntities, pasteData.Filename, pasteData.Player, pasteData.StartPos);
        }

        private void TrySplitPastedBuilding(PasteData pasteData)
        {
            if (pasteData.CupboardCount < 2 || pasteData.BuildingId == 0)
                return;

            var building = BuildingManager.server.GetBuilding(pasteData.BuildingId);
            if (building != null && building.HasDecayEntities())
                BuildingManager.server.CheckSplit(building.decayEntities[0]);
        }

        private void PasteDelayedCupboards(PasteData pasteData)
        {
            var delayedCupboardsData = pasteData.DelayedCupboardsData;
            if (delayedCupboardsData == null)
                return;

            pasteData.DelayedCupboardsData = null;
            pasteData.ReplayingDelayedCupboards = true;
            try
            {
                for (var i = 0; i < delayedCupboardsData.Count; i++)
                {
                    PasteEntity(delayedCupboardsData[i], pasteData);
                }
            }
            finally
            {
                pasteData.ReplayingDelayedCupboards = false;
            }
        }

        private void FindAndAssignTargetDoor(DoorManipulator doorManipulator)
        {
            if (!doorManipulator.IsValid() || doorManipulator.IsDestroyed)
                return;

            Transform manipulatorTransform = doorManipulator.transform;
            List<Door> doors = Pool.Get<List<Door>>();
            Vis.Entities(manipulatorTransform.position, 1f, doors, 2097152, QueryTriggerInteraction.Ignore);
            Door foundDoor = null;
            float closestDistance = float.PositiveInfinity;
            foreach (Door door in doors)
            {
                if (door.IsValid() && !door.IsDestroyed && !door.IsOnMovingObject())
                {
                    float distance = Vector3.Distance(door.transform.position, manipulatorTransform.position);
                    if (distance < closestDistance)
                    {
                        foundDoor = door;
                        closestDistance = distance;
                    }
                }
            }
            Pool.FreeUnmanaged(ref doors);

            if (foundDoor.IsValid())
            {
                doorManipulator.SetParent(foundDoor, true);
                doorManipulator.SetTargetDoor(foundDoor);
            }
        }

        private void SnapLegacyFloorFrameEntities(PasteData pasteData)
        {
            // Legacy saves can place floor-frame deployables 0.1m low; link only the expected frame sockets instead of refreshing all nearby entity links.
            List<BaseEntity> floorFrameTargets = null;

            for (int i = 0; i < pasteData.PastedEntities.Count; i++)
            {
                StabilityEntity entity = pasteData.PastedEntities[i] as StabilityEntity;
                if (!entity.IsValid() || entity.IsDestroyed || entity is BuildingBlock)
                    continue;

                List<EntityLink> links = entity.links;
                if (links == null || links.Count == 0)
                    continue;

                for (int j = 0; j < links.Count; j++)
                {
                    EntityLink link = links[j];
                    ConstructionSocket socket = link.socket as ConstructionSocket;
                    if (socket == null || !socket.male || !link.IsEmpty() || !IsFloorFrameSocket(socket))
                        continue;

                    if (floorFrameTargets == null)
                    {
                        floorFrameTargets = Pool.Get<List<BaseEntity>>();
                        for (int k = 0; k < pasteData.PastedEntities.Count; k++)
                        {
                            BaseEntity target = pasteData.PastedEntities[k];
                            if (!target.IsValid() || target.IsDestroyed || target is not BuildingBlock)
                                continue;

                            uint prefabID = target.prefabID;
                            if (prefabID == _floorFramePrefabId || prefabID == _floorTriangleFramePrefabId)
                                floorFrameTargets.Add(target);
                        }
                    }

                    SnapLegacyFloorFrameEntity(floorFrameTargets, entity, link);
                    break;
                }
            }

            if (floorFrameTargets != null)
                Pool.FreeUnmanaged(ref floorFrameTargets);
        }

        private void SnapLegacyFloorFrameEntity(List<BaseEntity> floorFrameTargets, BaseEntity entity, EntityLink maleLink)
        {
            const float targetRadiusSqr = 0.5f * 0.5f;

            Transform transform = entity.transform;
            Vector3 offset = new Vector3(0f, 0.1f, 0f);
            transform.position += offset;
            Vector3 malePosition = transform.position + transform.rotation * maleLink.socket.worldPosition;

            for (int i = 0; i < floorFrameTargets.Count; i++)
            {
                BaseEntity target = floorFrameTargets[i];

                if (!target.IsValid() || target.IsDestroyed || target == entity)
                    continue;

                Transform targetTransform = target.transform;
                if ((targetTransform.position - malePosition).sqrMagnitude > targetRadiusSqr)
                    continue;

                List<EntityLink> targetLinks = target.links;
                if (targetLinks == null || targetLinks.Count == 0)
                    continue;

                bool connected = false;
                for (int j = 0; j < targetLinks.Count; j++)
                {
                    EntityLink targetLink = targetLinks[j];

                    ConstructionSocket targetSocket = targetLink.socket as ConstructionSocket;
                    if (targetSocket == null || !targetSocket.female || !IsFloorFrameSocket(targetSocket) || !maleLink.CanConnect(targetLink))
                        continue;

                    if (!maleLink.Contains(targetLink))
                        maleLink.Add(targetLink);

                    if (!targetLink.Contains(maleLink))
                        targetLink.Add(maleLink);

                    connected = true;
                }

                if (connected)
                    return;
            }

            transform.position -= offset;
        }

        private bool IsFloorFrameSocket(ConstructionSocket socket)
        {
            return socket.socketType == ConstructionSocket.Type.FloorFrame ||
                   socket.socketType == ConstructionSocket.Type.FloorFrameTriangle;
        }

        private void AdjustIOEntityPositions(PasteData pasteData)
        {
            Dictionary<IOEntity, OriginalTransforms> originalTransforms = Pool.Get<Dictionary<IOEntity, OriginalTransforms>>();
            List<IOEntity> emptyOutputs = Pool.Get<List<IOEntity>>();

            // First pass: Adjust entities that have outputs
            for (int i = 0; i < pasteData.checkPosition.Count; i++)
            {
                var ioEntity = pasteData.checkPosition[i];
                if (!AdjustIOEntityPosition(ioEntity, originalTransforms, true))
                {
                    // Didn't have any outputs, queue for input check
                    emptyOutputs.Add(ioEntity);
                }
            }

            // Second pass: Adjust entities that didn't have any outputs
            for (int i = 0; i < emptyOutputs.Count; i++)
                AdjustIOEntityPosition(emptyOutputs[i], originalTransforms, false);

            // Third pass: Adjust the line points based on the new positions
            foreach (var (ioEntity, originalTransform) in originalTransforms)
                AdjustLinePointPositions(ioEntity, originalTransform);

            Pool.FreeUnmanaged(ref originalTransforms);
            Pool.FreeUnmanaged(ref emptyOutputs);
        }

        private bool GetConnectedIOEntity(IOEntity.IOSlot ioSlot, bool isCurrentSlotInput, out IOEntity connectedIOEntity, out IOEntity.IOSlot connectedIOSlot)
        {
            connectedIOEntity = null;
            connectedIOSlot = null;

            if (ioSlot == null || ioSlot.connectedTo == null || ioSlot.connectedToSlot < 0)
                return false;

            IOEntity ioEntity = ioSlot.connectedTo.Get();
            if (!ioEntity.IsValid() || ioEntity.IsDestroyed)
                return false;

            IOEntity.IOSlot[] ioEntitySlots = isCurrentSlotInput ? ioEntity.outputs : ioEntity.inputs;
            if (ioEntitySlots == null || ioSlot.connectedToSlot >= ioEntitySlots.Length)
                return false;

            connectedIOEntity = ioEntity;
            connectedIOSlot = ioEntitySlots[ioSlot.connectedToSlot];
            return true;
        }

        private bool AdjustIOEntityPosition(IOEntity ioEntity, Dictionary<IOEntity, OriginalTransforms> originalTransforms, bool checkOutputs)
        {
            Transform transform = ioEntity.transform;

            void ApplyPositionCorrection(Vector3 linePoint, Vector3 handlePosition)
            {
                Vector3 localDiff = linePoint - handlePosition;
                Vector3 worldDiff = transform.TransformDirection(localDiff.normalized) * localDiff.magnitude;
                float magnitude = worldDiff.magnitude;
                if (magnitude >= 0.5f && magnitude <= 1.5f)
                {
                    originalTransforms.Add(ioEntity, new OriginalTransforms(transform, worldDiff));
                    transform.position += worldDiff;
                }
            }

            if (checkOutputs)
            {
                if (ioEntity.outputs == null)
                    return false;

                for (int i = 0; i < ioEntity.outputs.Length; i++)
                {
                    IOEntity.IOSlot ioOutput = ioEntity.outputs[i];
                    if (ioOutput == null || ioOutput.linePoints == null || ioOutput.linePoints.Length == 0)
                        continue;

                    Vector3 linePoint = ioOutput.linePoints[ioOutput.linePoints.Length - 1];
                    if (linePoint == Vector3.zero)
                        continue;

                    ApplyPositionCorrection(linePoint, ioOutput.handlePosition);
                    return true;
                }
            }
            else
            {
                if (ioEntity.inputs == null)
                    return false;

                for (int i = 0; i < ioEntity.inputs.Length; i++)
                {
                    IOEntity.IOSlot ioInput = ioEntity.inputs[i];
                    if (!GetConnectedIOEntity(ioInput, true, out IOEntity outputIoEntity, out IOEntity.IOSlot ioOutput))
                        continue;

                    if (ioOutput.linePoints == null || ioOutput.linePoints.Length == 0)
                        continue;

                    Vector3 linePoint = ioOutput.linePoints[0];
                    if (linePoint == Vector3.zero)
                        continue;

                    Vector3 localLinePoint;
                    if (originalTransforms.TryGetValue(outputIoEntity, out var origTransform))
                    {
                        Vector3 scaledLinePoint = new Vector3(
                            origTransform.localScale.x * linePoint.x,
                            origTransform.localScale.y * linePoint.y,
                            origTransform.localScale.z * linePoint.z
                        );
                        Vector3 rotatedLinePoint = origTransform.rotation * scaledLinePoint;
                        Vector3 worldLinePoint = origTransform.position + rotatedLinePoint;

                        localLinePoint = transform.InverseTransformPoint(worldLinePoint);
                    }
                    else
                    {
                        localLinePoint = transform.InverseTransformPoint(outputIoEntity.transform.TransformPoint(linePoint));
                    }

                    ApplyPositionCorrection(localLinePoint, ioInput.handlePosition);
                    return true;
                }
            }

            return false;
        }

        private void AdjustLinePointPositions(IOEntity ioEntity, OriginalTransforms originalTransform)
        {
            Transform transform = ioEntity.transform;
            Vector3 diff = originalTransform.diff;

            if (ioEntity.outputs != null)
            {
                for (int i = 0; i < ioEntity.outputs.Length; i++)
                {
                    IOEntity.IOSlot ioOutput = ioEntity.outputs[i];
                    if (!GetConnectedIOEntity(ioOutput, false, out IOEntity inputIoEntity, out IOEntity.IOSlot ioInput))
                        continue;

                    if (ioOutput.linePoints != null)
                    {
                        ioOutput.originPosition = transform.position;
                        int max = ioOutput.linePoints.Length - 1;
                        for (int x = 0; x < ioOutput.linePoints.Length; x++)
                        {
                            if (ioOutput.linePoints[x] == Vector3.zero)
                                continue;

                            if (x == 0)
                                ioOutput.linePoints[x] = transform.InverseTransformPoint(inputIoEntity.transform.TransformPoint(inputIoEntity.inputs[ioOutput.connectedToSlot].handlePosition));
                            else if (x == max)
                                ioOutput.linePoints[x] = ioOutput.handlePosition;
                            else
                                ioOutput.linePoints[x] -= diff;
                        }
                    }
                }
            }

            if (ioEntity.inputs != null)
            {
                for (int i = 0; i < ioEntity.inputs.Length; i++)
                {
                    IOEntity.IOSlot ioInput = ioEntity.inputs[i];
                    if (!GetConnectedIOEntity(ioInput, true, out IOEntity outputIoEntity, out IOEntity.IOSlot ioOutput))
                        continue;

                    if (ioOutput.linePoints == null || ioOutput.linePoints.Length == 0)
                        continue;

                    if (ioOutput.linePoints[0] == Vector3.zero)
                        continue;

                    ioOutput.linePoints[0] = outputIoEntity.transform.InverseTransformPoint(transform.TransformPoint(ioInput.handlePosition));
                }
            }

            ioEntity.SendNetworkUpdate();
            ioEntity.RefreshIndustrialPreventBuilding();
        }

        private ElevatorLift FindLegacyElevatorLiftForTopFloor(PasteData pasteData, Elevator elevator)
        {
            var floorZeroPos = elevator.GetWorldSpaceFloorPosition(0);
            var topFloorPos = elevator.GetWorldSpaceFloorPosition(elevator.Floor);
            var elevatorPos = elevator.transform.position;
            var minY = Mathf.Min(floorZeroPos.y, topFloorPos.y) - LegacyElevatorLiftVerticalTolerance;
            var maxY = Mathf.Max(floorZeroPos.y, topFloorPos.y) + LegacyElevatorLiftVerticalTolerance;

            float nearestHorizontalDistanceSqr = float.MaxValue;
            ElevatorLift closestLegacyLift = null;

            foreach (var pastedEntity in pasteData.PastedEntities)
            {
                if (pastedEntity is not ElevatorLift candidateLegacyLift)
                    continue;

                if (!candidateLegacyLift.IsValid() || candidateLegacyLift.IsDestroyed)
                    continue;

                var candidatePos = candidateLegacyLift.transform.position;
                if (candidatePos.y < minY || candidatePos.y > maxY)
                    continue;

                var horizontalDistanceSqr = new Vector2(candidatePos.x - elevatorPos.x, candidatePos.z - elevatorPos.z).sqrMagnitude;
                if (horizontalDistanceSqr > LegacyElevatorLiftMaxHorizontalDistanceSqr)
                    continue;

                if (horizontalDistanceSqr < nearestHorizontalDistanceSqr)
                {
                    nearestHorizontalDistanceSqr = horizontalDistanceSqr;
                    closestLegacyLift = candidateLegacyLift;
                }
            }

            return closestLegacyLift;
        }

        private Dictionary<Elevator, LegacyElevatorRestoreState> GetLegacyElevatorRestoreStates(PasteData pasteData)
        {
            if (pasteData.LegacyElevatorRestoreStates != null)
                return pasteData.LegacyElevatorRestoreStates;

            var shaftGroups = new List<List<Elevator>>();

            foreach (var pastedEntity in pasteData.PastedEntities)
            {
                if (pastedEntity is not Elevator candidateElevator ||
                    !candidateElevator.IsValid() || candidateElevator.IsDestroyed)
                    continue;

                var candidatePos = candidateElevator.transform.position;
                var candidateForward = candidateElevator.transform.forward;

                List<Elevator> matchedShaftGroup = null;
                for (var i = 0; i < shaftGroups.Count; i++)
                {
                    var shaftGroup = shaftGroups[i];
                    if (shaftGroup == null || shaftGroup.Count == 0)
                        continue;

                    var shaftReference = shaftGroup[0];
                    if (shaftReference == null || !shaftReference.IsValid() || shaftReference.IsDestroyed)
                        continue;

                    var referencePos = shaftReference.transform.position;
                    var horizontalDistanceSqr = new Vector2(candidatePos.x - referencePos.x, candidatePos.z - referencePos.z).sqrMagnitude;
                    if (horizontalDistanceSqr > LegacyElevatorShaftMatchMaxHorizontalDistanceSqr)
                        continue;

                    if (Mathf.Abs(Vector3.Dot(candidateForward, shaftReference.transform.forward)) < LegacyElevatorShaftMatchForwardDotMin)
                        continue;

                    matchedShaftGroup = shaftGroup;
                    break;
                }

                if (matchedShaftGroup == null)
                {
                    matchedShaftGroup = new List<Elevator>();
                    shaftGroups.Add(matchedShaftGroup);
                }

                matchedShaftGroup.Add(candidateElevator);
            }

            var restoreStates = new Dictionary<Elevator, LegacyElevatorRestoreState>();
            foreach (var shaftGroup in shaftGroups)
            {
                if (shaftGroup == null || shaftGroup.Count == 0)
                    continue;

                shaftGroup.Sort((left, right) => left.transform.position.y.CompareTo(right.transform.position.y));

                for (var floor = 0; floor < shaftGroup.Count; floor++)
                {
                    var shaftElevator = shaftGroup[floor];
                    if (shaftElevator == null || !shaftElevator.IsValid() || shaftElevator.IsDestroyed)
                        continue;

                    restoreStates[shaftElevator] = new LegacyElevatorRestoreState
                    {
                        Floor = floor,
                        IsTop = floor == shaftGroup.Count - 1
                    };
                }
            }

            pasteData.LegacyElevatorRestoreStates = restoreStates;
            return restoreStates;
        }

        private void PasteEntity(Dictionary<string, object> data, PasteData pasteData, BaseEntity parent = null)
        {
            bool isChild = parent != null;

            var prefabname = GetPrefabName((string)data["prefabname"]);
#if DEBUG
            Puts($"{nameof(PasteLoop)}: Entity {prefabname}");
#endif
            
            var skinid = data.ContainsKey("skinid")
                ? FilterSkinId(pasteData, ulong.Parse(data["skinid"].ToString()))
                : 0;

            if (!pasteData.Dlc || pasteData.SkinsMode != EmbeddedSkinsMode.AllSkins)
            {
                string redirectPrefab = null;
                if (GetItemDefinitionForPrefab(prefabname, out var itemDef, useRedirect: false) &&
                    itemDef.isRedirectOf != null)
                    _itemDefToPrefab.TryGetValue(itemDef.isRedirectOf, out redirectPrefab);

                if (!pasteData.Dlc && _dlcPrefabs.Contains(prefabname))
                {
                    if (redirectPrefab == null || _dlcPrefabs.Contains(redirectPrefab))
                        return;

                    prefabname = redirectPrefab;
                    skinid = 0;
                }
                else if (pasteData.SkinsMode != EmbeddedSkinsMode.AllSkins && redirectPrefab != null)
                {
                    if (ShouldRedirectForSkinsMode(pasteData, itemDef))
                    {
                        prefabname = redirectPrefab;
                        skinid = 0;
                    }
                }
            }

            if (!isChild && !pasteData.ReplayingDelayedCupboards && prefabname.Contains("cupboard.tool") && ++pasteData.CupboardCount >= 2)
            {
                pasteData.DelayedCupboardsData ??= new();
                pasteData.DelayedCupboardsData.Add(data);
                return;
            }

            var pos = isChild ? Vector3.zero : (Vector3)data["position"];
            var rot = isChild ? Quaternion.identity : (Quaternion)data["rotation"];
            var localPos = isChild ? (Vector3)data["position"] : Vector3.zero;
            var localRot = isChild ? (Quaternion)data["rotation"] : Quaternion.identity;
                
            var ownerId = pasteData.BasePlayer?.userID ?? 0;
            if (data.ContainsKey("ownerid"))
            {
#if DEBUG
                Puts($"{nameof(PasteLoop)}: Convert.ToUInt64 1077");
#endif
                ownerId = Convert.ToUInt64(data["ownerid"]);
            }

            if (pasteData.CheckPlaced && CheckPlaced(prefabname, pos, rot))
                return;

            if (prefabname.Contains("pillar"))
                return;

            // Used to copy locks for no reason in previous versions (is included in the slots info so no need to copy locks) so just skipping them.
            if (prefabname.Contains("locks") && pasteData.Version < new VersionNumber(4, 2, 0))
                return;

            if (_config.BlockedPrefabs.Exists(prefabname.Contains))
                return;

            BaseEntity entity = null;

            // Check to see if this child is already spawned
            if (isChild && parent.children != null)
            {
                foreach (var child in parent.children)
                {
                    if (child == null || child.IsDestroyed)
                        continue;

                    // Skip associated entities that can have multiple instances and always have localPosition set to Vector3.zero
                    if (ItemModAssociatedEntities.Contains(child.GetType()) && child.transform.localPosition == Vector3.zero)
                        continue;

                    if (child.PrefabName == prefabname && (child.transform.localPosition - localPos).sqrMagnitude < 0.001f)
                    {
                        entity = child;
                        break;
                    }
                }
            }

            if (entity == null)
                entity = GameManager.server.CreateEntity(GetPrefabName(prefabname), pos, rot);

            if (entity == null)
                return;

            var savedFlags = data.TryGetValue("flags", out var obj) && obj is Dictionary<string, object> rawFlags ? rawFlags : null;
            var restoredDoorAnimationFlagsBeforeSpawn = false;
            var pastedDoor = entity as Door;
            
            var transform = entity.transform;
            
            // If the entity is a child, set the parent and the local position and rotation.
            if (isChild)
            {
                if (!entity.isSpawned)
                {
                    var playerBoat = parent as PlayerBoat;
                    bool needsNormalParenting = entity is DroppedItem;
                    bool playerBoatEntity = playerBoat != null && !needsNormalParenting;

                    if (playerBoatEntity)
                    {
                        if (!pasteData.playerBoats.ContainsKey(playerBoat))
                            pasteData.playerBoats[playerBoat] = new();

                        var playerBoatData = pasteData.playerBoats[playerBoat];

                        transform.position = playerBoat.transform.TransformPoint(localPos);
                        transform.rotation = playerBoat.transform.rotation * localRot;

                        if (entity is BoatBuildingBlock boatBuildingBlock)
                            playerBoatData.blocks.Add(boatBuildingBlock);
                        else
                        {
                            playerBoatData.deployables.Add(entity);
                        }
                    }
                    else
                    {
                        entity.gameObject.Identity();
                        if (data.ContainsKey("parentbone"))
                            entity.SetParent(parent, data["parentbone"].ToString());
                        else
                            entity.SetParent(parent);
                    }

                    // Skip OnDeployed() for entities that don't properly handle null "deployedBy" or "fromItem.info"
                    if (entity is Signage signage)
                    {
                        signage.AddToEasel(parent);
                    }
                    else if (entity is PhotoFrame photo)
                    {
                        photo.AddToEasel(parent);
                    }
                    else if (!playerBoatEntity && ShouldInvokeOnDeployed(entity))
                    {
                        entity.OnDeployed(parent, null, _emptyItem);
                    }

                    // Set local position/rotation for entities that were parented normally
                    if (playerBoat == null || needsNormalParenting)
                    {
                        transform.localPosition = localPos;
                        transform.localRotation = localRot;
                    }
                }
            }
            // If the entity is not a child, set the position and rotation.
            else
            {
                transform.position = pos;
                transform.rotation = rot;
            }

            if (data.TryGetValue("scale", out var scaleObj) && scaleObj is Dictionary<string, object> scaleData)
            {
                var scale = new Vector3(
                    Convert.ToSingle(scaleData["x"]),
                    Convert.ToSingle(scaleData["y"]),
                    Convert.ToSingle(scaleData["z"])
                );

                entity.transform.localScale = scale;
                entity.networkEntityScale = true;
            }

            if (pasteData.BasePlayer != null)
                entity.SendMessage("SetDeployedBy", pasteData.BasePlayer, SendMessageOptions.DontRequireReceiver);

            if (pasteData.Ownership)
                entity.OwnerID = ownerId;

            var buildingBlock = entity as BuildingBlock;
            if (buildingBlock != null)
            {
                buildingBlock.blockDefinition = PrefabAttribute.server.Find<Construction>(buildingBlock.prefabID);
                var grade = (BuildingGrade.Enum)Convert.ToInt32(data["grade"]);
                if (skinid != 0ul && !HasGrade(buildingBlock, grade, skinid))
                    skinid = 0ul;
                buildingBlock.SetGrade(grade);
                if (!pasteData.Stability)
                    buildingBlock.grounded = true;
            }

            var decayEntity = entity as DecayEntity;
            if (decayEntity != null)
            {
                if (pasteData.BuildingId == 0)
                    pasteData.BuildingId = BuildingManager.server.NewBuildingID();

                if (pasteData.ReplayingDelayedCupboards && decayEntity is BuildingPrivlidge)
                {
                    var nearbyBuildingBlock = decayEntity.GetNearbyBuildingBlock();
                    var building = nearbyBuildingBlock?.GetBuilding();
                    decayEntity.buildingID = building?.ID ?? pasteData.BuildingId;
                }
                else
                {
                    decayEntity.AttachToBuilding(pasteData.BuildingId);
                }
            }

            var stabilityEntity = entity as StabilityEntity;
            if (stabilityEntity != null)
            {
                if (!stabilityEntity.grounded)
                {
                    stabilityEntity.grounded = true;
                    pasteData.StabilityEntities.Add(stabilityEntity);
                }
            }

            if (data.TryGetValue("oldID", out var oldIDString))
            {
                ulong oldID = Convert.ToUInt64(oldIDString);
                if (!pasteData.EntityLookup.ContainsKey(oldID))
                {
                    pasteData.EntityLookup.Add(oldID, new Dictionary<string, object>
                    {
                        { "entity", entity }
                    });
                }
            }

            entity.skinID = skinid;

            if (!pasteData.EnableSaving)
            {
                entity.EnableSaving(false);
            }

            if (entity is ModularCar modularCar && data.TryGetValue("children", out var childrenObj))
            {
                // If there are children present, disable the default spawn settings to prevent stacking modules
                // on top of each other, which could cause the vehicle to be destroyed
                var children = childrenObj as List<object>;
                if (children != null && children.Count > 0)
                    modularCar.spawnSettings.useSpawnSettings = false;
            }

            if (!entity.isSpawned)
            {
                if (pastedDoor != null && savedFlags != null)
                {
                    restoredDoorAnimationFlagsBeforeSpawn = RestoreDoorAnimationFlagsBeforeSpawn(pastedDoor, savedFlags);
                }

                entity.Spawn();
            }

            if (entity.net == null || entity.IsDestroyed)
                return;

            var baseSculpture = entity as BaseSculpture;
            if (baseSculpture != null)
            {
                if (data.TryGetValue("sculpture", out var sculptureObj) &&
                    sculptureObj is string encodedSculpture &&
                    !String.IsNullOrEmpty(encodedSculpture))
                {
                    baseSculpture.LoadFromData(Convert.FromBase64String(encodedSculpture));
                }
            }

            var baseCombat = entity as BaseCombatEntity;
            if (buildingBlock != null)
            {
                buildingBlock.SetHealthToMax();
                buildingBlock.UpdateSkin();
                buildingBlock.SendNetworkUpdate();
                buildingBlock.ResetUpkeepTime();
                object customColour;
                if (data.TryGetValue("customColour", out customColour))
                    buildingBlock.SetColorId(Convert.ToUInt32(customColour));

                object rawValue;
                for (int side = 0; side <= 1; side++)
                {
                    string idKey = side == 0 ? "wallpaperID" : "wallpaperID2";

                    if (data.TryGetValue(idKey, out rawValue))
                    {
                        ulong wallpaperId = Convert.ToUInt64(rawValue);
                        int currentSide = side;
                        float rotation = 0f;
                        float health = 0f;

                        string rotationKey = currentSide == 0 ? "wallpaperRotation" : "wallpaperRotation2";
                        if (data.TryGetValue(rotationKey, out rawValue))
                            rotation = Convert.ToSingle(rawValue);

                        string healthKey = currentSide == 0 ? "wallpaperHealth" : "wallpaperHealth2";
                        if (data.TryGetValue(healthKey, out rawValue))
                            health = Convert.ToSingle(rawValue);

                        if (health > 0)
                        {
                            if (health > BuildingBlock.WALLPAPER_MAXHEALTH)
                                health = BuildingBlock.WALLPAPER_MAXHEALTH;

                            // Defer wallpaper until all building blocks are pasted.
                            // Interior wallpaper (side 1) must be "inside" (fully enclosed)
                            // or it will despawn on the next stability tick
                            pasteData.FinalProcessingActions.Add(() =>
                            {
                                if (buildingBlock == null || !buildingBlock.IsValid() || buildingBlock.IsDestroyed)
                                    return;

                                buildingBlock.SetWallpaper(wallpaperId, currentSide, rotation);

                                if (currentSide == 0)
                                    buildingBlock.wallpaperHealth = health;
                                else
                                    buildingBlock.wallpaperHealth2 = health;
                            });
                        }
                    }
                }
            }
            else if (baseCombat != null)
                baseCombat.SetHealth(baseCombat.MaxHealth());

            var firework = entity as PatternFirework;
            if (firework != null && data.ContainsKey("patternfirework"))
            {
                if (firework?.Design == null)
                {
                    firework.Design = new ProtoBuf.PatternFirework.Design();
                    firework.Design.stars = new List<ProtoBuf.PatternFirework.Star>();
                }
                var pattern = (Dictionary<string, object>)data["patternfirework"];
                object editedBy;
                if (data.TryGetValue("editedBy", out editedBy))
                    firework.Design.editedBy = Convert.ToUInt32(pattern["editedBy"]);

                firework.Design.stars = DeSerializeStarPattern(pattern["stars"].ToString());
                firework.SendNetworkUpdate();
            }

            // This needs to stay for the old configs to load properly but is unused because of the new 'children' system.
            pasteData.PastedEntities.AddRange(TryPasteSlots(entity, data, pasteData));

            if (isChild && data.ContainsKey( "slot" ))
            {
                var slot = (BaseEntity.Slot) Convert.ToInt32(data["slot"]);
                if (parent.HasSlot( slot ))
                {
                    parent.SetSlot( slot, entity );
                }
            }
            
            TryPasteLocks(entity, data, pasteData);
            
            var autoTurret = entity as AutoTurret;
            if (autoTurret != null)
            {
                var authorizedPlayers = new List<ulong>();

                if (data.ContainsKey("autoturret"))
                {
#if DEBUG
                    Puts($"{nameof(PasteLoop)}: Convert.ToUInt64 1305");
#endif
                    var autoTurretData = data["autoturret"] as Dictionary<string, object>;
                    authorizedPlayers = (autoTurretData["authorizedPlayers"] as List<object>)
                        .Select(Convert.ToUInt64).ToList();
                }

                if (pasteData.BasePlayer != null && !authorizedPlayers.Contains(pasteData.BasePlayer.userID) &&
                    pasteData.Auth)
                    authorizedPlayers.Add(pasteData.BasePlayer.userID);

                foreach (var userId in authorizedPlayers)
                {
                    autoTurret.authorizedPlayers.Add(userId);
                }

                autoTurret.SendNetworkUpdate();
            }

            var box = entity as IItemContainerEntity;
            if (box != null)
            {
                if (box.inventory == null)
                {
                    if (entity is StorageContainer storageContainer)
                    {
                        storageContainer.CreateInventory(true);
                    }
                    else if (entity is IndustrialCrafter crafter)
                    {
                        crafter.CreateInventory(true);
                    }
                    else if (entity is ContainerIOEntity containerIo)
                    {
                        containerIo.CreateInventory(true);
                        containerIo.OnInventoryFirstCreated(containerIo.inventory);
                    }
                    else
                    {
                        Puts("WARNING: New IItemContainerEntity container '{0}' not supported", entity);
                    }
                }
                else
                {
                    box.inventory.Clear();
                }

                if (box.inventory != null)
                {
                    PopulateInventory(pasteData, data, entity, box.inventory);

                    if (autoTurret != null)
                    {
                        autoTurret.UpdateAttachedWeapon();
                    }

                    entity.SendNetworkUpdate();
                }
            }

            var iSignage = entity as ISignage;
            if (iSignage != null && data.ContainsKey("sign"))
            {
                var signData = data["sign"] as Dictionary<string, object>;

                if (signData.ContainsKey("amount") || signData.ContainsKey("texture") || signData.ContainsKey("texture0"))
                {
                    int amount = signData.ContainsKey("amount") && int.TryParse(signData["amount"].ToString(), out var parsedAmount) ? parsedAmount : 1;

                    uint[] newTextureIDs = new uint[amount];

                    for (var num = 0; num < amount; num++)
                    {
                        string textureKey = $"texture{num}";
                        if (amount == 1 && signData.ContainsKey("texture"))
                        {
                            textureKey = "texture";
                        }

                        if (signData.ContainsKey(textureKey))
                        {
                            var imageBytes = FixSignage(iSignage, Convert.FromBase64String(signData[textureKey].ToString()));
                            newTextureIDs[num] = FileStorage.server.Store(entity.net.ID, (uint)num, iSignage.FileType, imageBytes);
                        }
                        else
                        {
                            newTextureIDs[num] = 0;
                        }
                    }

                    iSignage.RefreshFileCrcs();
                }

                if (iSignage is Signage sign)
                {
                    if (Convert.ToBoolean(signData["locked"]))
                        SetEntityFlag(sign, BaseEntity.Flags.Locked, true);

                    sign.SendNetworkUpdate();
                }
            }

            var photoEntity = entity as PhotoEntity;
            if (photoEntity != null && data.ContainsKey("sign"))
            {
                var signData = data["sign"] as Dictionary<string, object>;

                if (signData.ContainsKey("amount"))
                {
                    int amount;
                    if (int.TryParse(signData["amount"].ToString(), out amount))
                    {
                        for (var num = 0; num < amount; num++)
                        {
                            string textureKey = $"texture{num}";

                            if (signData.ContainsKey(textureKey))
                            {
                                var imageBytes = Convert.FromBase64String(signData[textureKey].ToString());
                                photoEntity.SetImageData(0UL, imageBytes);
                            }
                        }
                    }
                }
            }

            var signContent = entity as SignContent;
            if (signContent != null && data.ContainsKey("sign"))
            {
                var signData = data["sign"] as Dictionary<string, object>;

                if (signData.ContainsKey("amount"))
                {
                    int amount;
                    if (int.TryParse(signData["amount"].ToString(), out amount))
                    {
                        uint[] newTextureIDs = new uint[amount];

                        for (var num = 0; num < amount; num++)
                        {
                            string textureKey = $"texture{num}";

                            if (signData.ContainsKey(textureKey))
                            {
                                var imageBytes = Convert.FromBase64String(signData[textureKey].ToString());
                                newTextureIDs[num] = FileStorage.server.Store(entity.net.ID, (uint)num, FileStorage.Type.png, imageBytes);
                            }
                            else
                            {
                                newTextureIDs[num] = 0;
                            }
                        }

                        signContent.imageCrc = newTextureIDs.Length > 0 ? newTextureIDs[0] : 0;
                    }
                }
            }

            var paintedItemStorageEntity = entity as PaintedItemStorageEntity;
            if (paintedItemStorageEntity != null && data.ContainsKey("sign"))
            {
                var signData = data["sign"] as Dictionary<string, object>;

                if (signData.ContainsKey("amount"))
                {
                    int amount;
                    if (int.TryParse(signData["amount"].ToString(), out amount))
                    {
                        for (var num = 0; num < amount; num++)
                        {
                            if (signData.ContainsKey($"texture{num}"))
                            {
                                var imageBytes = Convert.FromBase64String(signData[$"texture{num}"].ToString());

                                if (ImageProcessing.IsValidPNG(imageBytes, 512, 512))
                                    paintedItemStorageEntity._currentImageCrc = FileStorage.server.Store(paintedItemStorageEntity.net.ID, 0UL, FileStorage.Type.png, imageBytes);
                            }
                        }
                    }
                }
            }

            var shutterFrame = entity as ShutterFrame;
            if (shutterFrame != null)
            {
                if (data.TryGetValue("isShutterOpen", out object value))
                    shutterFrame.IsShutterOpen = Convert.ToBoolean(value);
            }

            var ornateFrame = entity as OrnateFrame;
            if (ornateFrame != null)
            {
                object value;
                if (data.TryGetValue("frameText", out value) && value != null)
                {
                    var frameText = value.ToString();
                    if (!String.IsNullOrEmpty(frameText))
                        ornateFrame.FrameText = frameText;
                }

                if (data.TryGetValue("textColour", out value))
                    ornateFrame.TextColour = DeserializeUnityEngineColor(value);
            }

            var lights = entity as ChristmasLights;
            if (lights != null)
            {
                if (data.ContainsKey("animationStyle"))
                {
                    lights.animationStyle = (ChristmasLights.AnimationType)data["animationStyle"];
                }
            }

            var stringLights = entity as StringLights;
            if (stringLights != null)
            {
                if (data.ContainsKey("points"))
                {
                    if (data.TryGetValue("lengthUsed", out var rawLengthUsed))
                        stringLights.lengthUsed = Convert.ToInt32(rawLengthUsed);

                    var points = data["points"] as List<object>;
                    if (points != null && points.Count > 0)
                    {
                        foreach (Dictionary<string, object> pointEntry in points)
                        {
                            var normal = (Dictionary<string, object>)pointEntry["normal"];
                            var point = (Dictionary<string, object>)pointEntry["point"];

                            var adjustedPoint = pasteData.QuaternionRotation * new Vector3(Convert.ToSingle(point["x"]),
                                Convert.ToSingle(point["y"]),
                                Convert.ToSingle(point["z"])) + pasteData.StartPos;

                            adjustedPoint.y += pasteData.HeightAdj;

                            float slack = 0f;
                            if (pointEntry.TryGetValue("slack", out var rawSlack))
                                slack = Convert.ToSingle(rawSlack);

                            stringLights.points.Add(new StringLights.PointEntry
                            {
                                normal = new Vector3(Convert.ToSingle(normal["x"]), Convert.ToSingle(normal["y"]),
                                    Convert.ToSingle(normal["z"])),
                                point = stringLights.transform.InverseTransformPoint(adjustedPoint),
                                slack = slack
                            });
                        }
                    }
                }
            }

            var chandelier = entity as Chandelier;
            if (chandelier != null)
            {
                if (data.ContainsKey("chandelierLength"))
                {
                    chandelier.SetChandelierLength(Convert.ToSingle(data["chandelierLength"]));
                }
            }

            var orientableLight = entity as OrientableLight;
            if (orientableLight != null)
            {
                if (data.ContainsKey("pitchAmount"))
                {
                    orientableLight.pitchAmount = Convert.ToSingle(data["pitchAmount"]);
                }

                if (data.ContainsKey("yawAmount"))
                {
                    orientableLight.yawAmount = Convert.ToSingle(data["yawAmount"]);
                }
            }

            var mannequin = entity as Mannequin;
            if (mannequin != null)
            {
                if (data.ContainsKey("poseIndex"))
                {
                    mannequin.PoseIndex = Convert.ToInt32(data["poseIndex"]);
                }
            }

            var partyBalloon = entity as PartyBalloon;
            if (partyBalloon != null)
            {
                object value;
                if (data.TryGetValue("balloonText", out value) && value != null)
                {
                    var balloonText = value.ToString();
                    if (!String.IsNullOrEmpty(balloonText))
                        partyBalloon.BalloonText = balloonText;
                }

                if (data.TryGetValue("balloonColour", out value))
                    partyBalloon.BalloonColour = DeserializeUnityEngineColor(value);

                if (data.TryGetValue("textColour", out value))
                    partyBalloon.TextColour = DeserializeUnityEngineColor(value);
            }

            var boatBuildingStation = entity as BoatBuildingStation;
            if (boatBuildingStation != null)
            {
                if (pasteData.Ownership && entity.OwnerID.IsSteamId())
                {
                    boatBuildingStation.bbsOwnerID = entity.OwnerID;
                    boatBuildingStation.AddToBBSList(entity.OwnerID);
                }

                boatBuildingStation.Netting.gameObject.SetActive(false);
                SetEntityFlag(boatBuildingStation, BaseEntity.Flags.On, false);
                boatBuildingStation.StopAutoCloseInvoke();
            }

            var sleepingBag = entity as SleepingBag;
            if (sleepingBag != null && data.ContainsKey("sleepingbag"))
            {
                var bagData = data["sleepingbag"] as Dictionary<string, object>;

                sleepingBag.niceName = bagData["niceName"].ToString();
                var deployerUserID = ulong.Parse(bagData["deployerUserID"].ToString());
                if (sleepingBag.deployerUserID != deployerUserID)
                {
                    var oldUser = sleepingBag.deployerUserID;
                    sleepingBag.deployerUserID = deployerUserID;
                    SleepingBag.OnBagChangedOwnership(sleepingBag, oldUser);
                }
                sleepingBag.SetPublic(Convert.ToBoolean(bagData["isPublic"]));
            }

            var cupboard = entity as BuildingPrivlidge;
            if (cupboard != null)
            {
                var authorizedPlayers = new List<ulong>();

                if (data.ContainsKey("cupboard"))
                {
#if DEBUG
                    Puts($"{nameof(PasteLoop)}: Convert.ToUInt64 1521");
#endif
                    var cupboardData = data["cupboard"] as Dictionary<string, object>;
                    authorizedPlayers = (cupboardData["authorizedPlayers"] as List<object>).Select(Convert.ToUInt64)
                        .ToList();
                }

                if (pasteData.BasePlayer != null && !authorizedPlayers.Contains(pasteData.BasePlayer.userID) &&
                    pasteData.Auth)
                    authorizedPlayers.Add(pasteData.BasePlayer.userID);

                foreach (var userId in authorizedPlayers)
                {
                    cupboard.authorizedPlayers.Add(userId);
                }

                cupboard.SendNetworkUpdate();
            }

            var steeringWheel = entity as SteeringWheel;
            if (steeringWheel != null)
            {
                object value;
                if (data.TryGetValue("steeringWheel", out value) && value is Dictionary<string, object> dict)
                {
                    if (dict.TryGetValue("authorizedPlayers", out value) && value is List<object> rawAuth &&
                        steeringWheel.Privilege != null)
                    {
                        for (var i = 0; i < rawAuth.Count; i++)
                            steeringWheel.Privilege.authorizedPlayers.Add(Convert.ToUInt64(rawAuth[i]));
                    }

                    if (dict.TryGetValue("code", out value) && value is string code && steeringWheel.BoatLock != null &&
                        steeringWheel.BoatLock.IsValidLockCode(code))
                    {
                        steeringWheel.BoatLock.Code = code;
                    }
                }
            }

            var tinCanAlarm = entity as TinCanAlarm;
            if (tinCanAlarm != null)
            {
                if (data.ContainsKey("endPoint"))
                {
                    var endPoint = (Dictionary<string, object>)data["endPoint"];
                    var adjustedEndPoint = pasteData.QuaternionRotation * new Vector3(Convert.ToSingle(endPoint["x"]),
                        Convert.ToSingle(endPoint["y"]),
                        Convert.ToSingle(endPoint["z"])) + pasteData.StartPos;

                    adjustedEndPoint.y += pasteData.HeightAdj;

                    tinCanAlarm.endPoint = adjustedEndPoint;
                    tinCanAlarm.SendNetworkUpdate();
                }
            }

            var cctvRc = entity as CCTV_RC;
            if (cctvRc != null && data.ContainsKey("cctv"))
            {
                var cctv = (Dictionary<string, object>)data["cctv"];
                cctvRc.yawAmount = Convert.ToSingle(cctv["yaw"]);
                cctvRc.pitchAmount = Convert.ToSingle(cctv["pitch"]);
                cctvRc.rcIdentifier = cctv["rcIdentifier"].ToString();
                cctvRc.SendNetworkUpdate();
            }

            var computerStation = entity as ComputerStation;
            if (computerStation != null && data.ContainsKey("bookmarks"))
            {
                var bookmarks = data["bookmarks"] as string;
                foreach (string text in bookmarks.Split(ComputerStation.BookmarkSplit, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (ComputerStation.IsValidIdentifier(text))
                    {
                        computerStation.controlBookmarks.Add(text);
                    }
                }
            }

            var wantedPoster = entity as WantedPoster;
            if (wantedPoster != null && data.ContainsKey("wantedPoster"))
            {
                var poster = (Dictionary<string, object>)data["wantedPoster"];
                wantedPoster.playerId = Convert.ToUInt64(poster["playerId"]);
                wantedPoster.playerName = poster["playerName"].ToString();
                wantedPoster.SendNetworkUpdate();
            }

            var headEntity = entity as HeadEntity;
            if (headEntity != null && data.ContainsKey("currentTrophyData"))
            {
                if (headEntity.CurrentTrophyData == null)
                    headEntity.CurrentTrophyData = Pool.Get<HeadData>();

                PopulateHeadData(data, headEntity.CurrentTrophyData);
            }

            var huntingTrophy = entity as HuntingTrophy;
            if (huntingTrophy != null && data.ContainsKey("currentTrophyData"))
            {
                if (huntingTrophy.CurrentTrophyData == null)
                    huntingTrophy.CurrentTrophyData = Pool.Get<HeadData>();

                PopulateHeadData(data, huntingTrophy.CurrentTrophyData);
            }

            var pagerEntity = entity as PagerEntity;
            if (pagerEntity != null && data.ContainsKey("frequency"))
            {
                pagerEntity.ChangeFrequency(Convert.ToInt32(data["frequency"]));
                pagerEntity.SendNetworkUpdate();
            }

            var rfTimedExplosive = entity as RFTimedExplosive;
            if (rfTimedExplosive != null && data.ContainsKey("frequency"))
            {
                rfTimedExplosive.SetFrequency(Convert.ToInt32(data["frequency"]));
                rfTimedExplosive.SetFuse(0f);
            }

            var cassette = entity as Cassette;
            if (cassette != null)
            {
                PopulateCassette(data, cassette);
            }

            var mobileInventoryEntity = entity as MobileInventoryEntity;
            if (mobileInventoryEntity != null)
            {
                SetEntityFlag(mobileInventoryEntity, MobileInventoryEntity.Ringing, false);
            }

            var elevator = entity as Elevator;
            if (elevator != null)
            {
                if (data.ContainsKey("Floor"))
                    elevator.Floor = Convert.ToInt32(data["Floor"]);

                if (data.TryGetValue("liftEntityID", out var rawId) &&
                    Convert.ToUInt64(rawId) is var oldLiftId && oldLiftId != 0)
                {
                    pasteData.FinalProcessingActions.Add(() =>
                    {
                        if (pasteData.EntityLookup.TryGetValue(oldLiftId, out var entry) &&
                            entry.TryGetValue("entity", out var obj) &&
                            obj is ElevatorLift lift &&
                            lift.IsValid() && !lift.IsDestroyed)
                        {

                            if (elevator.liftEntity.TryGet(true, out var existing) &&
                                existing.IsValid() && !existing.IsDestroyed)
                            {
                                existing.Kill();
                            }

                            elevator.liftEntity.Set(lift);
                            lift.SetOwnerElevator(elevator);
                        }
                    });
                }
                else if (pasteData.Version <= new VersionNumber(4, 2, 7))
                {
                    pasteData.FinalProcessingActions.Add(() =>
                    {
                        if (!elevator.IsValid() || elevator.IsDestroyed)
                            return;

                        if (GetLegacyElevatorRestoreStates(pasteData).TryGetValue(elevator, out var restoreState))
                        {
                            if (elevator.Floor != restoreState.Floor)
                            {
                                elevator.Floor = restoreState.Floor;
                                elevator.SendNetworkUpdate();
                            }

                            if (elevator.IsTop != restoreState.IsTop)
                                SetEntityFlag(elevator, BaseEntity.Flags.Reserved1, restoreState.IsTop);

                            if (!restoreState.IsTop)
                                return;
                        }
                        else if (!elevator.IsTop)
                            return;

                        var legacyPasteLift = FindLegacyElevatorLiftForTopFloor(pasteData, elevator);
                        if (legacyPasteLift == null)
                            return;

                        if (elevator.liftEntity.TryGet(true, out var generatedLiftEntity) &&
                            generatedLiftEntity.IsValid() && !generatedLiftEntity.IsDestroyed &&
                            generatedLiftEntity != legacyPasteLift)
                        {
                            generatedLiftEntity.Kill();
                        }

                        elevator.liftEntity.Set(legacyPasteLift);
                        legacyPasteLift.SetOwnerElevator(elevator);
                    });
                }
            }

            var weaponRack = entity as WeaponRack;
            if (weaponRack != null && data.ContainsKey("gridSlots"))
            {
                var gridSlots = (List<object>)data["gridSlots"];
                if (gridSlots != null)
                {
                    foreach (Dictionary<string, object> gridSlot in gridSlots)
                    {
                        if (gridSlot != null)
                        {
                            int gridSlotIndex = Convert.ToInt32(gridSlot["GridSlotIndex"]);
                            int inventoryIndex = Convert.ToInt32(gridSlot["InventoryIndex"]);
                            int rotation = Convert.ToInt32(gridSlot["Rotation"]);

                            var item = weaponRack.inventory.GetSlot(inventoryIndex);
                            if (item != null)
                            {
                                var slot = weaponRack.gridSlots[inventoryIndex];
                                if (slot != null)
                                {
                                    slot.SetItem(item, item.info, gridSlotIndex, rotation);
                                    weaponRack.SetGridCellContents(slot, false);
                                }
                            }
                        }
                    }
                }
            }

            var commandBlock = entity as global::CommandBlock;
            if (commandBlock != null)
            {
                object rawValue;
                if (data.TryGetValue("currentCommand", out rawValue) &&
                    rawValue is string rawCommand && !string.IsNullOrEmpty(rawCommand))
                    commandBlock.currentCommand = rawCommand;

                if (data.TryGetValue("lastPlayerID", out rawValue))
                    commandBlock.lastPlayerID = Convert.ToUInt64(rawValue);
            }

            var phoneController = entity.GetComponent<PhoneController>();
            if (phoneController != null && data.ContainsKey("savedVoicemail"))
            {
                // Requires the cassette item subentity to exist, delay processing until the very end
                pasteData.FinalProcessingActions.Add(() =>
                {
                    var savedVoicemail = (List<object>)data["savedVoicemail"];
                    if (savedVoicemail != null)
                    {
                        foreach (Dictionary<string, object> voicemail in savedVoicemail)
                        {
                            if (voicemail != null)
                            {
                                byte[] audioData = Convert.FromBase64String(voicemail["audio"].ToString());
                                phoneController.SaveVoicemail(audioData, voicemail["userName"].ToString());
                            }
                        }
                    }
                });
            }

            var vendingMachine = entity as VendingMachine;
            if (vendingMachine != null && data.ContainsKey("vendingmachine"))
            {
                var vendingData = data["vendingmachine"] as Dictionary<string, object>;

                vendingMachine.shopName = vendingData["shopName"].ToString();
                SetEntityFlag(vendingMachine, BaseEntity.Flags.Reserved4,
                    Convert.ToBoolean(vendingData["isBroadcasting"]));

                var sellOrders = vendingData["sellOrders"] as List<object>;

                foreach (var orderPreInfo in sellOrders)
                {
                    var orderInfo = orderPreInfo as Dictionary<string, object>;

                    if (!orderInfo.ContainsKey("inStock"))
                    {
                        orderInfo["inStock"] = 0;
                        orderInfo["currencyIsBP"] = false;
                        orderInfo["itemToSellIsBP"] = false;
                    }

                    int itemToSellId = Convert.ToInt32(orderInfo["itemToSellID"]),
                        currencyId = Convert.ToInt32(orderInfo["currencyID"]);

                    if (pasteData.IsItemReplace)
                    {
                        itemToSellId = GetItemId(itemToSellId);
                        currencyId = GetItemId(currencyId);
                    }

                    var sellOrder = new ProtoBuf.VendingMachine.SellOrder
                    {
                        ShouldPool = false,
                        itemToSellID = itemToSellId,
                        itemToSellAmount = Convert.ToInt32(orderInfo["itemToSellAmount"]),
                        currencyID = currencyId,
                        currencyAmountPerItem = Convert.ToInt32(orderInfo["currencyAmountPerItem"]),
                        inStock = Convert.ToInt32(orderInfo["inStock"]),
                        currencyIsBP = Convert.ToBoolean(orderInfo["currencyIsBP"]),
                        itemToSellIsBP = Convert.ToBoolean(orderInfo["itemToSellIsBP"])
                    };

                    if (orderInfo.TryGetValue("itemCondition", out var itemConditionVal))
                        sellOrder.itemCondition = Convert.ToSingle(itemConditionVal);

                    if (orderInfo.TryGetValue("itemConditionMax", out var itemConditionMaxVal))
                        sellOrder.itemConditionMax = Convert.ToSingle(itemConditionMaxVal);

                    if (orderInfo.TryGetValue("instanceData", out var instanceDataVal))
                        sellOrder.instanceData = Convert.ToInt32(instanceDataVal);

                    if (orderInfo.TryGetValue("totalAttachmentSlots", out var totalAttachmentSlotsVal))
                        sellOrder.totalAttachmentSlots = Convert.ToInt32(totalAttachmentSlotsVal);

                    if (orderInfo.TryGetValue("priceMultiplier", out var priceMultiplierVal))
                        sellOrder.priceMultiplier = Convert.ToSingle(priceMultiplierVal);

                    if (orderInfo.TryGetValue("ammoType", out var ammoTypeVal))
                        sellOrder.ammoType = Convert.ToInt32(ammoTypeVal);

                    if (orderInfo.TryGetValue("ammoCount", out var ammoCountVal))
                        sellOrder.ammoCount = Convert.ToInt32(ammoCountVal);

                    if (orderInfo.TryGetValue("receivedQuantityMultiplier", out var receivedQuantityMultiplierVal))
                        sellOrder.receivedQuantityMultiplier = Convert.ToSingle(receivedQuantityMultiplierVal);

                    if (orderInfo.TryGetValue("sellSkinId", out var sellSkinIdVal))
                        sellOrder.sellSkinId = FilterSkinId(pasteData, Convert.ToUInt64(sellSkinIdVal));

                    if (orderInfo.TryGetValue("costSkinId", out var costSkinIdVal))
                        sellOrder.costSkinId = FilterSkinId(pasteData, Convert.ToUInt64(costSkinIdVal));

                    if (orderInfo.TryGetValue("attachmentsList", out var attachmentsListVal) && attachmentsListVal is IEnumerable<object> attachmentObjs)
                    {
                        sellOrder.attachmentsList = new List<int>();
                        foreach (var a in attachmentObjs)
                            sellOrder.attachmentsList.Add(Convert.ToInt32(a));
                    }

                    vendingMachine.sellOrders.sellOrders.Add(sellOrder);
                }

                vendingMachine.FullUpdate();
            }

            var ridableHorse2 = entity as RidableHorse;
            if (ridableHorse2 != null)
            {
                if (data.TryGetValue("currentBreedIndex", out var currentBreedIndexObj))
                    ridableHorse2.SetBreed(Convert.ToInt32(currentBreedIndexObj));

                if (data.TryGetValue("towingEntityId", out var towingEntityIdObj))
                {
                    // Try to find the ITowing entity after everything has pasted
                    pasteData.FinalProcessingActions.Add(() =>
                    {
                        if (pasteData.EntityLookup.TryGetValue(Convert.ToUInt64(towingEntityIdObj), out var result) &&
                            result.TryGetValue("entity", out var newEntityObj))
                        {
                            if (newEntityObj is BaseEntity newEntity && newEntity.IsValid() && !newEntity.IsDestroyed &&
                                newEntity is ITowing iTowing)
                            {
                                SetEntityFlag(newEntity, BaseEntity.Flags.Reserved14, false);
                                ridableHorse2.towingEntityId = newEntity.net.ID;
                                ridableHorse2.towableEntity = iTowing;
                                ridableHorse2.TowAttach();
                            }
                        }
                    });
                }
            }

            var constructableEntity = entity as ConstructableEntity;
            if (constructableEntity != null)
            {
                if (data.TryGetValue("currentMaterials", out var currentMaterialsObj))
                {
                    var currentMaterials = currentMaterialsObj as List<object>;
                    if (currentMaterials != null)
                    {
                        for (var i = 0; i < currentMaterials.Count; i++)
                            constructableEntity.currentMaterials[i] = Convert.ToInt32(currentMaterials[i]);
                    }
                }

                if (data.TryGetValue("health", out var health))
                    constructableEntity.SetHealth(Mathf.Min(Convert.ToSingle(health), constructableEntity.MaxHealth()));

                constructableEntity.SendNetworkUpdate();
                constructableEntity.UpdateState();
            }

            var planterBox = entity as PlanterBox;
            if (planterBox != null)
            {
                if (data.TryGetValue("soilSaturation", out var rawSoilSaturation))
                    planterBox.soilSaturation = Convert.ToInt32(rawSoilSaturation);
            }

            if (entity is ISplashable)
            {
                pasteData.FinalProcessingActions.Add(() =>
                {
                    if (!entity.IsValid() || entity.IsDestroyed)
                        return;

                    Sprinkler.SplashableGrid.DeregisterEntity(entity);
                    Sprinkler.SplashableGrid.RegisterEntity(entity);
                });
            }

            var growableEntity = entity as GrowableEntity;
            if (growableEntity != null)
            {
                if (data.TryGetValue("genes", out var rawGenes))
                    GrowableGeneEncoding.DecodeIntToGenes(Convert.ToInt32(rawGenes), growableEntity.Genes);

                if (data.TryGetValue("previousGenes", out var rawPreviousGenes))
                    GrowableGeneEncoding.DecodeIntToPreviousGenes(Convert.ToInt32(rawPreviousGenes), growableEntity.Genes);

                if (data.TryGetValue("totalAge", out var rawTotalAge))
                    growableEntity.Age = Convert.ToSingle(rawTotalAge);

                if (data.TryGetValue("stageAge", out var rawStageAge))
                    growableEntity.stageAge = Convert.ToSingle(rawStageAge);

                if (data.TryGetValue("yieldFraction", out var rawYieldFraction))
                    growableEntity.Yield = Convert.ToSingle(rawYieldFraction);

                if (data.TryGetValue("yieldPool", out var rawYieldPool))
                    growableEntity.yieldPool = Convert.ToSingle(rawYieldPool);

                if (data.TryGetValue("fertilized", out var rawFertilized))
                    growableEntity.Fertilized = Convert.ToBoolean(rawFertilized);

                if (data.TryGetValue("state", out var rawState))
                    growableEntity.ChangeState((PlantProperties.State) Convert.ToSingle(rawState), false, true);
            }

            var ioEntity = entity as IOEntity;
            if (ioEntity.IsValid() && !ioEntity.IsDestroyed)
            {
                var ioData = new Dictionary<string, object>();

                if (data.ContainsKey("IOEntity"))
                {
                    ioData = data["IOEntity"] as Dictionary<string, object> ?? new Dictionary<string, object>();
                }

                ioData.Add("entity", ioEntity);
                ioData.Add("newId", ioEntity.net.ID.Value);

                object oldIdObject;
                if (ioData.TryGetValue("oldID", out oldIdObject))
                {
#if DEBUG
                    Puts($"{nameof(PasteLoop)}: Convert.ToUInt64 1619");
#endif
                    var oldId = Convert.ToUInt64(oldIdObject);
                    if (!pasteData.EntityLookup.ContainsKey(oldId)) // duplicate ID from outdated copy
                        pasteData.EntityLookup.Add(oldId, ioData);
                }
            }
            
            bool skipFlags = entity is Anchor && parent is PlayerBoat;
            if (!skipFlags && savedFlags != null)
            {
                using (var updateFlags = entity.StartSetFlags(BaseEntity.FlagsUpdateMode.SendNetworkUpdate))
                {
                    foreach ((string name, object value) in savedFlags)
                    {
                        if (!Enum.TryParse(name, out BaseEntity.Flags flag))
                            continue;

                        if (pastedDoor != null)
                        {
                            if (flag == BaseEntity.Flags.Busy)
                                continue;

                            if (restoredDoorAnimationFlagsBeforeSpawn &&
                                (flag == BaseEntity.Flags.Open || flag == Door.ReverseOpen))
                                continue;
                        }

                        updateFlags.Set(flag, Convert.ToBoolean(value));
                    }
                }
            }
            
            // If the on flag was saved, toggle it off and enter edit mode so it can be properly triggered on
            if (boatBuildingStation != null && boatBuildingStation.IsOn())
            {
                SetEntityFlag(boatBuildingStation, BaseEntity.Flags.On, false);
                boatBuildingStation.EnterEditMode();
            }

            var deployableBoomBox = entity as DeployableBoomBox;
            if (deployableBoomBox != null)
            {
                if (data.TryGetValue("volume", out var volumeObj))
                {
                    deployableBoomBox.Volume = Mathf.Clamp(Convert.ToSingle(volumeObj),
                        DeployableBoomBox.MinVolume,
                        DeployableBoomBox.MaxVolume);
                }
            }

            var dartsGameBoard = entity as DartsGameBoard;
            if (dartsGameBoard != null && data.TryGetValue("dartsLeaderboard", out var leaderboardObj))
            {
                var leaderboardData = leaderboardObj as List<object>;
                if (leaderboardData != null)
                {
                    if (dartsGameBoard.Leaderboard == null)
                        dartsGameBoard.Leaderboard = new List<DartsGameLeaderboard.DartsGameLeaderboardEntry>();
                    else
                        dartsGameBoard.Leaderboard.Clear();

                    for (var i = 0; i < leaderboardData.Count && i < 5; i++)
                    {
                        var entryData = leaderboardData[i] as Dictionary<string, object>;
                        if (entryData == null)
                            continue;

                        var entry = new DartsGameLeaderboard.DartsGameLeaderboardEntry();
                        if (entryData.TryGetValue("userid", out var value))
                            entry.userid = Convert.ToUInt64(value);
                        if (entryData.TryGetValue("playerName", out value))
                            entry.playerName = value?.ToString() ?? string.Empty;
                        else
                            entry.playerName = string.Empty;
                        if (entryData.TryGetValue("dartsThrown", out value))
                            entry.dartsThrown = Convert.ToInt32(value);
                        if (entryData.TryGetValue("timeTaken", out value))
                            entry.timeTaken = Convert.ToSingle(value);

                        dartsGameBoard.Leaderboard.Add(entry);
                    }

                    dartsGameBoard.SendNetworkUpdate();
                }
            }

            if (data.TryGetValue("boomBox", out var boomBoxObj) &&
                boomBoxObj is Dictionary<string, object> boomBoxData && boomBoxData != null &&
                entity.TryGetComponent<BoomBox>(out var boomBox))
            {
                PopulateBoomBox(boomBoxData, boomBox);
                if (boomBox.IsOn())
                {
                    boomBox.ServerTogglePlay(false);
                    pasteData.FinalProcessingActions.Add(() =>
                    {
                        if (boomBox == null)
                            return;

                        boomBox.Invoke(() =>
                        {
                            if (!boomBox.baseEntity.IsValid() || boomBox.baseEntity.IsDestroyed)
                                return;

                            if (!boomBox.HasFlag(BoomBox.HasCassette))
                                boomBox.baseEntity.ClientRPC(RpcTarget.NetworkGroup("OnRadioIPChanged"), boomBox.CurrentRadioIp);

                            boomBox.ServerTogglePlay(true);

                            foreach (var connectedSpeaker in pasteData.ConnectedSpeakers) {
                                if (connectedSpeaker.IsValid() && !connectedSpeaker.IsDestroyed)
                                {
                                    SetEntityFlag(connectedSpeaker, BaseEntity.Flags.Reserved8, false);
                                    SetEntityFlag(connectedSpeaker, BaseEntity.Flags.Reserved8, true);
                                }
                            }
                        }, 1f);
                    });
                }
            }

            var connectedSpeaker = entity as ConnectedSpeaker;
            if (connectedSpeaker != null && connectedSpeaker.HasFlag(BaseEntity.Flags.Reserved8))
                pasteData.ConnectedSpeakers.Add(connectedSpeaker);

            var industrialCrafter = entity as IndustrialCrafter;
            if (industrialCrafter != null)
            {
                SetEntityFlag(industrialCrafter, IndustrialCrafter.Crafting, false);
            }

            if (data.ContainsKey("children"))
            {
                var children = data["children"] as List<object>;

                if (children != null)
                {
                    foreach (var child in children)
                    {
                        var childData = child as Dictionary<string, object>;
                        if (childData == null)
                            continue;

                        PasteEntity(childData, pasteData, entity);
                    }

                    if (entity is PlayerBoat playerBoat)
                    {
                        if (pasteData.playerBoats.TryGetValue(playerBoat, out var playerBoatData))
                        {
                            pasteData.playerBoats.Remove(playerBoat);

                            Vector3 halfExtents;
                            BoatBuildingStation.GetBoatBlocksOBBExtents(playerBoatData.blocks, playerBoat.transform.forward,
                                out Vector3 _, out halfExtents, out Quaternion _);

                            if (data.TryGetValue("lastEditLocalPos", out var rawPos) &&
                                rawPos is Dictionary<string, object> posData)
                            {
                                playerBoat.lastEditLocalPos = new Vector3(
                                    Convert.ToSingle(posData["x"]),
                                    Convert.ToSingle(posData["y"]),
                                    Convert.ToSingle(posData["z"])
                                );
                            }
                            if (data.TryGetValue("lastEditLocalRot", out var rawRot) &&
                                rawRot is Dictionary<string, object> rotData)
                            {
                                playerBoat.lastEditLocalRot = new Vector3(
                                    Convert.ToSingle(rotData["x"]),
                                    Convert.ToSingle(rotData["y"]),
                                    Convert.ToSingle(rotData["z"])
                                );
                            }

                            HashSet<Anchor> anchorsToLower = new();

                            foreach (var rawChildObj in children)
                            {
                                if (rawChildObj is not Dictionary<string, object> childEntityData)
                                    continue;

                                if (!childEntityData.TryGetValue("oldID", out var childOldIdObj))
                                    continue;

                                if (!pasteData.EntityLookup.TryGetValue(Convert.ToUInt64(childOldIdObj), out var childLookupEntry) ||
                                    !childLookupEntry.TryGetValue("entity", out var childLookupEntityObj) ||
                                    childLookupEntityObj is not Anchor childLookupAnchor)
                                    continue;

                                if (childEntityData.TryGetValue("flags", out var mappedChildFlagsObj) &&
                                    mappedChildFlagsObj is Dictionary<string, object> mappedChildFlagsData &&
                                    mappedChildFlagsData.TryGetValue(nameof(BaseEntity.Flags.Reserved3), out var mappedChildLoweredFlagObj) &&
                                    Convert.ToBoolean(mappedChildLoweredFlagObj))
                                    anchorsToLower.Add(childLookupAnchor);
                            }

                            playerBoat.Init(playerBoatData.blocks, playerBoatData.deployables, halfExtents, false);

                            pasteData.FinalProcessingActions.Add(() =>
                            {
                                foreach (var loweringAnchor in anchorsToLower)
                                    loweringAnchor.LowerAnchor(null, true);
                            });
                        }
                    }
                }
            }
            
            var photoFrame = entity as PhotoFrame;
            if (photoFrame != null && data.ContainsKey("photoEntity"))
            {
                if (pasteData.EntityLookup.TryGetValue(Convert.ToUInt64(data["photoEntity"]), out var objData))
                {
                    if (objData["entity"] is BaseEntity baseEntity && baseEntity.IsValid() && !baseEntity.IsDestroyed && baseEntity.net.ID.IsValid)
                    {
                        photoFrame._photoEntity.uid = baseEntity.net.ID;
                    }
                }
            }

            var baseOven = entity as BaseOven;
            if (baseOven != null && baseOven.IsOn())
            {
                baseOven.StartCooking();
            }

            if (entity is IndustrialStorageAdaptor)
            {
                pasteData.industrialStorageAdaptors.Add(entity as IndustrialStorageAdaptor);
            }

            var mixingTable = entity as MixingTable;
            if (mixingTable != null && mixingTable.IsOn())
            {
                List<Item> orderedContainerItems = mixingTable.GetOrderedContainerItems(mixingTable.inventory, out var itemsAreContiguous);
                mixingTable.currentRecipe = RecipeDictionary.GetMatchingRecipeAndQuantity(mixingTable.Recipes, orderedContainerItems, out var quantity);
                mixingTable.currentQuantity = quantity;
                if (mixingTable.currentRecipe == null || !itemsAreContiguous)
                {
                    mixingTable.StopMixing();
                    return;
                }
                mixingTable.RemainingMixTime = mixingTable.currentRecipe.MixingDuration * mixingTable.currentQuantity;
                mixingTable.TotalMixTime = mixingTable.RemainingMixTime;
                if (mixingTable.RemainingMixTime == 0.0)
                {
                    mixingTable.ProduceItem(mixingTable.currentRecipe, mixingTable.currentQuantity);
                }
                else
                {
                    mixingTable.InvokeRepeating(mixingTable.TickMix, 1f, 1f);
                }
            }

            if (entity is FarmableAnimal farmableAnimal)
            {
                if (data.TryGetValue("hunger", out var hunger))
                    farmableAnimal.AnimalHunger = Convert.ToSingle(hunger);
                if (data.TryGetValue("thirst", out var thirst))
                    farmableAnimal.AnimalThirst = Convert.ToSingle(thirst);
                if (data.TryGetValue("love", out var love))
                    farmableAnimal.AnimalLove = Convert.ToSingle(love);
                if (data.TryGetValue("sunlight", out var sunlight))
                    farmableAnimal.AnimalSunlight = Convert.ToSingle(sunlight);
                if (data.TryGetValue("animalName", out var animalName))
                    farmableAnimal.AnimalName = (string) animalName;

                if (parent != null && parent is ChickenCoop chickenCoopParent &&
                    chickenCoopParent.ChickenPrefab.resourceID == entity.prefabID)
                {
                    ChickenCoop.AnimalStatus animalStatus = new ChickenCoop.AnimalStatus();
                    animalStatus.SpawnedAnimal.Set(farmableAnimal);
                    chickenCoopParent.Animals.Add(animalStatus);
                }

                farmableAnimal.SendNetworkUpdate();
            }

            if (entity is ChickenCoop chickenCoop)
            {
                if (entity.HasFlag(BaseEntity.Flags.Reserved1) &&
                    data.TryGetValue("timeUntilHatches", out var timeUntilHatchesObj))
                {
                    var timeUntilHatches = timeUntilHatchesObj as List<object>;
                    if (timeUntilHatches != null && timeUntilHatches.Count > 0)
                    {
                        for (var i = 0; i < timeUntilHatches.Count; i++)
                        {
                            chickenCoop.Animals.Add(new ChickenCoop.AnimalStatus()
                            {
                                TimeUntilHatch = (TimeUntil) Convert.ToSingle(timeUntilHatches[i])
                            });
                        }
                        if (!chickenCoop.IsInvoking(new Action(chickenCoop.CheckEggHatchState)))
                            chickenCoop.InvokeRepeating(new Action(chickenCoop.CheckEggHatchState), 10f, 10f);
                        chickenCoop.SendNetworkUpdate();
                    }
                }
            }

            pasteData.PastedEntities.Add(entity);
            pasteData.CallbackSpawned?.Invoke(entity);
        }

        private static bool RestoreDoorAnimationFlagsBeforeSpawn(Door door, Dictionary<string, object> flags)
        {
            bool hasOpen = flags.TryGetValue(nameof(BaseEntity.Flags.Open), out object openValue);
            bool hasReverseOpen = flags.TryGetValue(nameof(BaseEntity.Flags.Reserved1), out object reverseOpenValue);
            if (!hasOpen && !hasReverseOpen)
                return false;

            // Initialize the animator in its saved pose instead of starting a door animation after spawn.
            using (var updateFlags = door.StartSetFlags(BaseEntity.FlagsUpdateMode.SendNetworkUpdate))
            {
                if (hasOpen)
                    updateFlags.Set(BaseEntity.Flags.Open, Convert.ToBoolean(openValue));

                if (hasReverseOpen)
                    updateFlags.Set(Door.ReverseOpen, Convert.ToBoolean(reverseOpenValue));

                updateFlags.Set(BaseEntity.Flags.Busy, false);
            }

            return true;
        }

        private bool ShouldInvokeOnDeployed(BaseEntity entity)
        {
            if (entity is CustomDoorManipulator
                or AutoTurret
                or GrowableEntity
                or Signage
                or BoatBuildingBlock)
            {
                return false;
            }

            if (entity is SimpleBuildingBlock sbb && sbb.variants.IsNullOrEmpty())
            {
                return false;
            }

            return true;
        }

        private void ProgressIOEntity(Dictionary<string, object> ioData, PasteData pasteData)
        {
            if (!ioData.ContainsKey("entity"))
                return;

            var ioEntity = ioData["entity"] as IOEntity;

            if (!ioEntity.IsValid() || ioEntity.IsDestroyed)
                return;

            if (ioEntity is Sprinkler sprinkler)
            {
                pasteData.FinalProcessingActions.Add(() =>
                {
                    if (!sprinkler.IsValid() || sprinkler.IsDestroyed || !sprinkler.IsOn())
                        return;

                    // Restart the splash callback, then recalculate the rebuilt fluid circuit.
                    sprinkler.RefreshSprinklerState();
                    sprinkler.SendChangedToRoot(forceUpdate: true);
                });
            }

            List<object> inputs = null;
            if (ioData.ContainsKey("inputs"))
                inputs = ioData["inputs"] as List<object>;

            var electricalBranch = ioEntity as ElectricalBranch;
            if (electricalBranch != null && ioData.ContainsKey("branchAmount"))
            {
                electricalBranch.branchAmount = Convert.ToInt32(ioData["branchAmount"]);
            }

            var counter = ioEntity as PowerCounter;
            if (counter != null)
            {
                if (ioData.ContainsKey("targetNumber"))
                    counter.targetCounterNumber = Convert.ToInt32(ioData["targetNumber"]);

                object counterNumber;
                counter.SetCounterNumber(ioData.TryGetValue("counterNumber", out counterNumber) ?
                    Convert.ToInt32(counterNumber) :
                    0);
            }

            var timerSwitch = ioEntity as TimerSwitch;
            if (timerSwitch != null && ioData.ContainsKey("timerLength"))
            {
                timerSwitch.timerLength = Convert.ToSingle(ioData["timerLength"]);
                if(timerSwitch.IsOn())
                {
                    SetEntityFlag(timerSwitch, BaseEntity.Flags.On, false);
                    timerSwitch.SwitchPressed();
                }
            }

            var rfBroadcaster = ioEntity as RFBroadcaster;
            if (rfBroadcaster != null && ioData.ContainsKey("frequency"))
            {
                int newFrequency = Convert.ToInt32(ioData["frequency"]);
                if (ioEntity.IsPowered())
                    RFManager.AddBroadcaster(newFrequency, rfBroadcaster);
                rfBroadcaster.frequency = newFrequency;
                rfBroadcaster.MarkDirty();
            }

            var rfReceiver = ioEntity as RFReceiver;
            if (rfReceiver != null && ioData.ContainsKey("frequency"))
            {
                int newFrequency = Convert.ToInt32(ioData["frequency"]);
                RFManager.AddListener(newFrequency, rfReceiver);
                rfReceiver.frequency = newFrequency;
                rfReceiver.MarkDirty();
            }

            var seismicSensor = ioEntity as SeismicSensor;
            if (seismicSensor != null && ioData.ContainsKey("range"))
            {
                seismicSensor.SetRange(Convert.ToInt32(ioData["range"]));
            }

            var doorManipulator = ioEntity as CustomDoorManipulator;
            if (doorManipulator != null)
            {
                Door door = doorManipulator.GetParentEntity() as Door;
                if (door != null)
                {
                    doorManipulator.SetTargetDoor(door);
                }
                else
                {
                    pasteData.FinalProcessingActions.Add(() => FindAndAssignTargetDoor(doorManipulator));
                }
            }

            var conveyor = ioEntity as IndustrialConveyor;
            if (conveyor != null && ioData.ContainsKey("industrialconveyormode"))
            {
                object mode;
                if (ioData.TryGetValue("industrialconveyormode", out mode))
                    conveyor.mode = (IndustrialConveyor.ConveyorMode)Convert.ToInt32(mode);

                conveyor.filterItems = DeSerializeConveyorFilter(ioData["industrialconveyorfilteritems"].ToString());
                conveyor.SendNetworkUpdate();
            }

            var audioVisual = ioEntity as AudioVisualisationEntity;
            if (audioVisual != null)
            {
                if (ioData.TryGetValue("colour", out object audioObj))
                    audioVisual.currentColour = (AudioVisualisationEntity.LightColour) Convert.ToInt32(audioObj);
                if (ioData.TryGetValue("volumeSensitivity", out audioObj))
                    audioVisual.currentVolumeSensitivity = (AudioVisualisationEntity.VolumeSensitivity) Convert.ToInt32(audioObj);
                if (ioData.TryGetValue("speed", out audioObj))
                    audioVisual.currentSpeed = (AudioVisualisationEntity.Speed) Convert.ToInt32(audioObj);
                if (ioData.TryGetValue("gradient", out audioObj))
                    audioVisual.currentGradient = Convert.ToInt32(audioObj);
                if (ioData.TryGetValue("connectedTo", out audioObj))
                {
                    var oldId = Convert.ToUInt64(audioObj);
                    if (oldId != 0 && pasteData.EntityLookup.TryGetValue(oldId, out var newConnectedTo) && newConnectedTo.TryGetValue("newId", out audioObj))
                        audioVisual.connectedTo.uid = new NetworkableId(Convert.ToUInt64(audioObj));
                }
            }

            var digitalClock = ioEntity as DigitalClock;
            if (digitalClock != null)
            {
                if (ioData.ContainsKey("muted"))
                {
                    digitalClock.muted = Convert.ToBoolean(ioData["muted"]);
                }

                if (ioData.ContainsKey("alarms") && ioData["alarms"] is List<object> alarms)
                {
                    foreach (Dictionary<string, object> alarm in alarms)
                    {
                        if (alarm != null && alarm.ContainsKey("time") && alarm.ContainsKey("active"))
                        {
                            digitalClock.alarms.Add(new DigitalClock.Alarm(TimeSpan.Parse(alarm["time"].ToString()),
                                Convert.ToBoolean(alarm["active"])));
                        }
                    }
                }

                digitalClock.MarkDirty();
                digitalClock.SendNetworkUpdate();
            }

            if (inputs != null && inputs.Count > 0)
            {
                for (var index = 0; index < inputs.Count; index++)
                {
                    var input = inputs[index] as Dictionary<string, object>;
                    object oldIdObject;

                    if (!input.TryGetValue("connectedID", out oldIdObject))
                        continue;

#if DEBUG
                    Puts($"{nameof(PasteLoop)}: Convert.ToUInt64 1712");
#endif
                    var oldId = Convert.ToUInt64(oldIdObject);

                    if (oldId != 0 && pasteData.EntityLookup.ContainsKey(oldId))
                    {
                        if (index >= ioEntity.inputs.Length)
                            continue;

                        if (ioEntity.inputs[index] == null)
                            ioEntity.inputs[index] = new IOEntity.IOSlot();

                        var ioConnection = pasteData.EntityLookup[oldId];
                        if (ioConnection.ContainsKey("newId"))
                        {
#if DEBUG
            Puts($"{nameof(PasteLoop)}: Convert.ToUInt64 1719");
#endif
                            ioEntity.inputs[index].connectedTo.entityRef.uid =
                                new NetworkableId(Convert.ToUInt64(ioConnection["newId"]));
                        }
                    }
                }
            }

            List<object> outputs = null;
            if (ioData.ContainsKey("outputs"))
                outputs = ioData["outputs"] as List<object>;

            if (outputs != null && outputs.Count > 0)
            {
                for (var index = 0; index < outputs.Count; index++)
                {
                    var output = outputs[index] as Dictionary<string, object>;
#if DEBUG
                    Puts($"{nameof(PasteLoop)}: Convert.ToUInt64 1744");
#endif
                    var oldId = Convert.ToUInt64(output["connectedID"]);

                    if (oldId != 0 && pasteData.EntityLookup.ContainsKey(oldId))
                    {
                        if (ioEntity.outputs[index] == null)
                            ioEntity.outputs[index] = new IOEntity.IOSlot();

                        var ioConnection = pasteData.EntityLookup[oldId];

                        if( ioConnection.ContainsKey( "newId" ) )
                        {
                            var ioOutput = ioEntity.outputs[index];
                            var ioEntity2 = ioConnection["entity"] as IOEntity;

                            if (!ioEntity2.IsValid() || ioEntity2.IsDestroyed)
                                continue;

                            var connectedToSlot = Convert.ToInt32( output["connectedToSlot"] );

                            if (connectedToSlot >= ioEntity2.inputs.Length)
                                continue;

                            var ioInput = ioEntity2.inputs[connectedToSlot];

                            ioOutput.connectedTo = new IOEntity.IORef();
                            ioOutput.connectedTo.Set( ioEntity2 );
                            ioOutput.connectedToSlot = connectedToSlot;
                            ioOutput.type = (IOEntity.IOType) Convert.ToInt32( output["type"] );
                            ioOutput.niceName = output["niceName"] as string;
                            ioOutput.connectedTo.Init();

                            ioInput.connectedTo = new IOEntity.IORef();
                            ioInput.connectedTo.Set( ioEntity );
                            ioInput.connectedToSlot = index;
                            ioInput.connectedTo.Init();

                            ioOutput.worldSpaceLineEndRotation =
                                ioEntity2.transform.TransformDirection( ioInput.handleDirection );
                            ioOutput.originPosition = ioEntity.transform.position;
                            ioOutput.originRotation = ioEntity.transform.rotation.eulerAngles;

                            if( output.TryGetValue( "wireColour", out var wireColour ) )
                            {
                                var color = (WireTool.WireColour) Convert.ToInt32( wireColour );
                                ioInput.wireColour = color;
                                ioOutput.wireColour = color;
                            }

                            if (output.ContainsKey( "linePoints" ) && output["linePoints"] is List<object> linePoints)
                            {
                                ioOutput.linePoints = new Vector3[linePoints.Count];
                                for( var i = 0; i < linePoints.Count; i++ )
                                {
                                    var linePoint = linePoints[i] as Dictionary<string, object>;
                                    ioOutput.linePoints[i] = new Vector3(
                                        Convert.ToSingle( linePoint["x"] ),
                                        Convert.ToSingle( linePoint["y"] ),
                                        Convert.ToSingle( linePoint["z"] ) );
                                }
                            }
                            
                            if (output.ContainsKey("slackLevels") && output["slackLevels"] is List<object> slackLevels)
                            {
                                ioOutput.slackLevels = new float[slackLevels.Count];
                                for (var i = 0; i < slackLevels.Count; i++)
                                {
                                    ioOutput.slackLevels[i] = Convert.ToSingle(slackLevels[i]);
                                }
                            }
                            else
                            {
                                ioOutput.slackLevels = new float[ioOutput.linePoints.Count()];
                                for (var i = 0; i < ioOutput.slackLevels.Count(); i++)
                                    ioOutput.slackLevels[i] = 0f;
                            }

                            if (output.ContainsKey("lineAnchors") && output["lineAnchors"] is List<object> lineAnchors)
                            {
                                ioOutput.lineAnchors = new IOEntity.LineAnchor[lineAnchors.Count];
                                for (var i = 0; i < lineAnchors.Count; i++)
                                {
                                    var lineAnchor = lineAnchors[i] as Dictionary<string, object>;
                                    var pos = (Dictionary<string, object>)lineAnchor["position"];

                                    if (pasteData.EntityLookup.TryGetValue(Convert.ToUInt64(lineAnchor["entityRefID"]), out var data))
                                    {
                                        var door = data["entity"] as Door;
                                        if (door.IsValid())
                                        {
                                            ioOutput.lineAnchors[i] = new IOEntity.LineAnchor
                                            {
                                                entityRef = new EntityRef<Door>(door.net.ID),
                                                position = new Vector3(Convert.ToSingle(pos["x"]), Convert.ToSingle(pos["y"]),
                                                    Convert.ToSingle(pos["z"])),
                                                index = Convert.ToInt32(lineAnchor["index"]),
                                                boneName = lineAnchor["boneName"] as string
                                            };                                            
                                        }
                                    }
                                }
                            }

                            ioEntity2.SendNetworkUpdate();
                        }
                    }
                }

                if (pasteData.checkPosition != null)
                    pasteData.checkPosition.Add(ioEntity);
            }

            var electricBattery = ioEntity as ElectricBattery;
            if (electricBattery != null)
            {
                if (ioData.TryGetValue("rustWattSeconds", out var rustWattSeconds))
                    electricBattery.SetCharge(Convert.ToSingle(rustWattSeconds));

                if (electricBattery.IsOn())
                {
                    electricBattery.SetPassthroughOn(false);
                    electricBattery.CheckDischarge();
                }
            }

            ioEntity.MarkDirty();
            ioEntity.UpdateOutputs();
            ioEntity.SendNetworkUpdate();
            ioEntity.RefreshIndustrialPreventBuilding();
        }

        private void SetItemSubEntity(PasteData pasteData, Item item, ulong oldId)
        {
            if (item != null && oldId != 0 && pasteData.EntityLookup.TryGetValue(oldId, out var data))
            {
                if (data["entity"] is BaseEntity subEntity && subEntity.IsValid() && !subEntity.IsDestroyed && subEntity.net.ID.IsValid)
                {
                    InitializeItemInstanceData(item);
                    item.instanceData.subEntity = subEntity.net.ID;
                }
            }
        }

        private void InitializeItemInstanceData(Item item)
        {
            if (item.instanceData == null)
            {
                item.instanceData = new ProtoBuf.Item.InstanceData()
                {
                    ShouldPool = false
                };
            }
        }

        private void ExtractInventory(Dictionary<string, object> data, ItemContainer inventory, CopyData copyData)
        {
            var itemlist = new List<object>();

            foreach (var item in inventory.itemList)
            {
                var itemdata = new Dictionary<string, object>
                {
                    { "condition", item.condition.ToString() },
                    { "maxCondition", item.maxCondition.ToString() },
                    { "id", item.info.itemid },
                    { "amount", item.amount },
                    { "skinid", item.skin },
                    { "fuel", item.fuel },
                    { "position", item.position },
                    { "blueprintTarget", item.blueprintTarget },
                    { "blueprintAmount", item.blueprintAmount },
                    { "dataInt", item.instanceData?.dataInt ?? 0 },
                    { "dataFloat", item.instanceData?.dataFloat ?? 0f }
                };

                if (item.instanceData != null)
                {
                    if (item.instanceData.subEntity != default(NetworkableId))
                    {
                        itemdata.Add("subEntity", item.instanceData.subEntity.Value);
                    }

                    // RF timed explosives
                    if (item.instanceData.dataInt > 0 && item.info != null && item.info.Blueprint != null &&
                        item.info.Blueprint.workbenchLevelRequired == 3)
                    {
                        itemdata.Add("IsOn", item.IsOn());
                    }
                }

                if (item.HasItemOwnership())
                    itemdata.Add("ownershipShares", item.ownershipShares.ToArray());

                if (!string.IsNullOrEmpty(item.name))
                    itemdata["name"] = item.name;

                if (!string.IsNullOrEmpty(item.text))
                    itemdata["text"] = item.text;

                var heldEnt = item.GetHeldEntity();

                if (heldEnt != null)
                {
                    var projectiles = heldEnt.GetComponent<BaseProjectile>();

                    if (projectiles != null)
                    {
                        var magazine = projectiles.primaryMagazine;

                        if (magazine != null)
                        {
                            itemdata.Add("magazine", new Dictionary<string, object>
                        {
                            { magazine.ammoType.itemid.ToString(), magazine.contents }
                        });
                        }
                    }

                    if (heldEnt.children != null && heldEnt.children.Count > 0)
                    {
                        var children = new List<object>();
                        foreach (var child in heldEnt.children)
                        {
                            if (!child.IsValid())
                                continue;

                            children.Add(EntityData(child, child.transform.position,
                                child.transform.rotation.eulerAngles, copyData));
                        }

                        if (children.Count > 0)
                            itemdata["children"] = children;
                    }

                    if (heldEnt is HeldBoomBox heldBoomBox && heldBoomBox.BoxController != null)
                        ExtractBoomBox(itemdata, heldBoomBox.BoxController);
                }

                if (item.contents != null)
                {
                    if (item.contents.capacity > 0 && item.info != null && item.info.HasComponent<ItemModContainerArmorSlot>())
                        itemdata["armorSlotCapacity"] = item.contents.capacity;

                    if (item.contents.itemList != null && item.contents.itemList.Count > 0)
                    {
                        var itemContents = new Dictionary<string, object>();
                        ExtractInventory(itemContents, item.contents, copyData);
                        if (itemContents.ContainsKey("items"))
                            itemdata["items"] = itemContents["items"];
                    }
                }

                itemlist.Add(itemdata);
            }

            data.Add("items", itemlist);
        }

        private void PopulateInventory(PasteData pasteData, Dictionary<string,object> data, BaseEntity entity, ItemContainer inventory)
        {
            var items = new List<object>();

            if (data.ContainsKey("items"))
                items = data["items"] as List<object>;

            object getObj;

            foreach (var itemDef in items)
            {
                var item = itemDef as Dictionary<string, object>;
                var itemid = item.TryGetValue("id", out getObj) ? Convert.ToInt32(getObj) : 0;
                var itemskin = item.TryGetValue("skinid", out getObj)
                    ? FilterSkinId(pasteData, Convert.ToUInt64(getObj))
                    : 0;

                var def = ItemManager.FindItemDefinition(itemid);
                if (!pasteData.Dlc && itemid != 0 && _dlcItemIds.Contains(itemid))
                {
                    if (def?.isRedirectOf == null || _dlcItemIds.Contains(def.isRedirectOf.itemid))
                        continue;

                    itemid = def.isRedirectOf.itemid;
                    itemskin = 0;
                }
                else if (pasteData.SkinsMode != EmbeddedSkinsMode.AllSkins && def?.isRedirectOf != null)
                {
                    if (ShouldRedirectForSkinsMode(pasteData, def))
                    {
                        itemid = def.isRedirectOf.itemid;
                        itemskin = 0;
                    }
                }

                var itemamount = item.TryGetValue("amount", out getObj) ? Convert.ToInt32(getObj) : 0;
                var dataInt = item.TryGetValue("dataInt", out getObj) ? Convert.ToInt32(getObj) : 0;
                var dataFloat = item.TryGetValue("dataFloat", out getObj) ? Convert.ToSingle(getObj) : 0f;

                if (itemid == 0 || itemamount == 0)
                    continue;

                var growableEntity = entity as GrowableEntity;
                if (growableEntity != null)
                {
                    if (data.ContainsKey("genes"))
                    {
                        var genesData = (int)data["genes"];

                        if (genesData > 0)
                        {
                            GrowableGeneEncoding.DecodeIntToGenes(genesData, growableEntity.Genes);
                        }
                    }

                    if (data.ContainsKey("hasParent"))
                    {
                        var isParented = (bool)data["hasParent"];

                        if (isParented)
                        {
                            RaycastHit hitInfo;

                            if (Physics.Raycast(growableEntity.transform.position, Vector3.down, out hitInfo,
                                    .5f, Rust.Layers.DefaultDeployVolumeCheck))
                            {
                                var parentEntity = hitInfo.GetEntity();
                                if (parentEntity != null)
                                {
                                    growableEntity.SetParent(parentEntity, true);
                                }
                            }
                        }
                    }
                }

                if (pasteData.IsItemReplace)
                    itemid = GetItemId(itemid);

                var targetPos = -1;
                if (item.ContainsKey("position"))
                    targetPos = Convert.ToInt32(item["position"]);

                if (entity is BaseOven ov && ov.visualFood && targetPos >= ov._inputSlotIndex &&
                    targetPos < ov._inputSlotIndex + ov.inputSlots &&
                    ItemManager.FindItemDefinition(itemid)?.ItemModCookable == null)
                    continue;

                var i = ItemManager.CreateByItemID(itemid, itemamount, itemskin);

                if (i != null)
                {
                    // ItemModFoodSpoiling handles condition using dataFloat, setting condition here can result in broken stacks and spoiled time remaining
                    if (i.hasCondition && i.info != null && !i.info.HasComponent<ItemModFoodSpoiling>())
                    {
                        if (item.TryGetValue("maxCondition", out getObj))
                        {
                            float maxCondition = Convert.ToSingle(getObj);
                            if (maxCondition > 0f)
                                i.maxCondition = maxCondition;
                        }

                        if (item.TryGetValue("condition", out getObj))
                            i.condition = Convert.ToSingle(getObj);
                    }

                    if (item.TryGetValue("text", out object obj) && obj is string str1 && !string.IsNullOrEmpty(str1))
                        i.text = str1;

                    if (item.TryGetValue("name", out obj) && obj is string str2 && !string.IsNullOrEmpty(str2))
                        i.name = str2;

                    if (item.TryGetValue("fuel", out getObj))
                    {
                        float fuel = Convert.ToSingle(getObj);
                        if (fuel > 0)
                            i.fuel = fuel;
                    }

                    if (item.ContainsKey("blueprintTarget"))
                    {
                        var blueprintTarget = Convert.ToInt32(item["blueprintTarget"]);

                        if (pasteData.IsItemReplace)
                            blueprintTarget = GetItemId(blueprintTarget);

                        if (blueprintTarget != 0)
                            i.blueprintTarget = blueprintTarget;
                    }

                    if (item.TryGetValue("blueprintAmount", out getObj))
                    {
                        var blueprintAmount = Convert.ToInt32(getObj);
                        if (blueprintAmount != 0)
                            i.blueprintAmount = blueprintAmount;
                    }

                    if (dataInt != 0)
                    {
                        InitializeItemInstanceData(i);
                        i.instanceData.dataInt = dataInt;
                    }

                    if (dataFloat != 0f)
                    {
                        InitializeItemInstanceData(i);
                        i.instanceData.dataFloat = dataFloat;
                    }

                    if (item.ContainsKey("IsOn"))
                    {
                        i.SetFlag(global::Item.Flag.IsOn, Convert.ToBoolean(item["IsOn"]));
                    }

                    if (item.ContainsKey("subEntity"))
                    {
                        // Needs to be processed after all of the children are spawned
                        var oldId = Convert.ToUInt64(item["subEntity"]);
                        if (oldId != 0 && !pasteData.ItemsWithSubEntity.ContainsKey(oldId))
                            pasteData.ItemsWithSubEntity.Add(oldId, i);
                    }

                    if (item.TryGetValue("armorSlotCapacity", out var armorSlotCapacityObj))
                    {
                        var armorSlotCapacity = Convert.ToInt32(armorSlotCapacityObj);
                        if (armorSlotCapacity > 0 && i.info != null && i.info.TryGetComponent<ItemModContainerArmorSlot>(out var armorSlot))
                            armorSlot.CreateAtCapacity(armorSlotCapacity, i);
                    }
                    else if (i.info != null && i.info.isWearable &&
                             item.TryGetValue("items", out var rawSlotItems) &&
                             rawSlotItems is List<object> { Count: > 0 } slotItems &&
                             i.info.TryGetComponent<ItemModContainerArmorSlot>(out var armorSlot))
                    {
                        armorSlot.CreateAtCapacity(slotItems.Count, i);
                    }

                    if (item.TryGetValue("ownershipShares", out var ownershipSharesObj))
                    {
                        var ownershipShares = ownershipSharesObj as List<object>;
                        if (ownershipShares != null && ownershipShares.Count > 0)
                        {
                            i.InitializeItemOwnership();
                            if (i.ownershipShares != null)
                            {
                                i.ownershipShares.Clear();
                                for (var num = 0; num < ownershipShares.Count; num++)
                                {
                                    var ownershipShare = ownershipShares[num] as Dictionary<string, object>;
                                    if (ownershipShare == null)
                                        continue;

                                    var itemOwnershipShare = new ItemOwnershipShare();

                                    if (ownershipShare.TryGetValue("username", out var username))
                                        itemOwnershipShare.username = (string) username;
                                    if (ownershipShare.TryGetValue("reason", out var reason))
                                        itemOwnershipShare.reason = (string) reason;
                                    if (ownershipShare.TryGetValue("amount", out var amount))
                                        itemOwnershipShare.amount = Convert.ToInt32(amount);

                                    if (itemOwnershipShare.IsValid())
                                        i.ownershipShares.Add(itemOwnershipShare);
                                }
                            }
                        }
                    }

                    if (item.ContainsKey("items"))
                    {
                        PopulateInventory(pasteData, item, null, i.contents);
                    }

                    var heldent = i.GetHeldEntity();

                    if (heldent != null)
                    {
                        if (item.ContainsKey("magazine"))
                        {
                            var projectiles = heldent.GetComponent<BaseProjectile>();

                            if (projectiles != null)
                            {
                                var magazine = item["magazine"] as Dictionary<string, object>;
                                var ammotype = int.Parse(magazine.Keys.ToArray()[0]);
                                var ammoamount = int.Parse(magazine[ammotype.ToString()].ToString());

                                if (pasteData.IsItemReplace)
                                    ammotype = GetItemId(ammotype);

                                projectiles.primaryMagazine.ammoType = ItemManager.FindItemDefinition(ammotype);
                                projectiles.primaryMagazine.contents = ammoamount;
                            }
                        }

                        if (item.ContainsKey("children"))
                        {
                            PreLoadChildrenData(item);

                            var children = item["children"] as List<object>;
                            if (children != null)
                            {
                                foreach (var child in children)
                                {
                                    var childData = child as Dictionary<string, object>;
                                    if (childData == null)
                                        continue;

                                    PasteEntity(childData, pasteData, heldent);
                                }
                            }
                        }

                        if (item.TryGetValue("boomBox", out var boomBoxObj) &&
                            boomBoxObj is Dictionary<string, object> boomBoxData && boomBoxData != null &&
                            heldent is HeldBoomBox heldBoomBox)
                        {
                            PopulateBoomBox(boomBoxData, heldBoomBox.BoxController);
                        }
                    }

                    var heldEntity = i.GetHeldEntity();
                    if (heldEntity != null && heldEntity is Detonator detonator)
                    {
                        detonator.frequency = dataInt;
                        if ( detonator.IsOn() )
                            RFManager.AddBroadcaster(detonator.frequency, detonator);
                    }

                    i.position = targetPos;

                    if (entity is WaterCatcher waterCatcher)
                    {
                        var info = i.info; // avoid possibility of a concurrency issue
                        var amt = i.amount;
                        waterCatcher.Invoke(() => {
                            if (waterCatcher != null && !waterCatcher.IsDestroyed)
                                waterCatcher.inventory.AddItem(info, amt);
                        }, 1f);
                    }
                    else
                    {
                        inventory.Insert(i);
                    }
                }
            }
        }

        void ExtractTextures(Dictionary<string, object> data, uint[] textureIDs, BaseEntity entity)
        {
            if (textureIDs != null && textureIDs.Length > 0)
            {
                var signData = new Dictionary<string, object>();

                if (entity is Signage sign && sign != null)
                    signData.Add("locked", sign.IsLocked());

                for (var num = 0; num < textureIDs.Length; num++)
                {
                    var textureId = textureIDs[num];
                    if (textureId == 0)
                        continue;

                    var imageByte = FileStorage.server.Get(entity.net.ID, (uint)num, textureId);
                    if (imageByte != null)
                    {
                        signData.Add($"texture{num}", Convert.ToBase64String(imageByte));
                    }
                }

                signData["amount"] = textureIDs.Length;
                data.Add("sign", signData);
            }
        }

        void ExtractBoomBox(Dictionary<string, object> data, BoomBox boomBox)
        {
            if (!string.IsNullOrEmpty(boomBox.CurrentRadioIp))
            {
                data.Add("boomBox", new Dictionary<string, object>()
                {
                    { "radioIp", boomBox.CurrentRadioIp },
                    { "radioBy", boomBox.AssignedRadioBy }
                });
            }
        }

        void PopulateBoomBox(Dictionary<string, object> data, BoomBox boomBox)
        {
            if (boomBox != null)
            {
                if (data.TryGetValue("radioIp", out var boomBoxObj))
                {
                    var radioIp = boomBoxObj as string;
                    if (!string.IsNullOrEmpty(radioIp) && BoomBox.IsStationValid(radioIp))
                        boomBox.CurrentRadioIp = radioIp;
                }
                if (data.TryGetValue("radioBy", out boomBoxObj))
                    boomBox.AssignedRadioBy = Convert.ToUInt64(boomBoxObj);
            }
        }

        void ExtractCassette(Dictionary<string, object> data, Cassette cassette)
        {
            if (cassette.IsValid())
            {
                uint[] contentCRCs = cassette.GetContentCRCs;
                if (contentCRCs != null && contentCRCs.Length == 1)
                {
                    var oggByte = FileStorage.server.Get(cassette.net.ID, 0UL, contentCRCs[0]);
                    if (oggByte != null)
                    {
                        data.Add("audio", Convert.ToBase64String(oggByte));
                    }
                }
            }
        }

        void PopulateCassette(Dictionary<string, object> data, Cassette cassette)
        {
            if (data.ContainsKey("audio"))
            {
                var contentCRC = FileStorage.server.Store(cassette.net.ID, 0UL, FileStorage.Type.ogg, Convert.FromBase64String(data["audio"].ToString()));
                cassette.SetAudioId(contentCRC, 0);
            }
        }

        void ExtractHeadData(Dictionary<string, object> data, HeadData headData)
        {
            if (headData != null)
            {
                data.Add("currentTrophyData", new Dictionary<string, object>
                {
                    { "entitySource", headData.entitySource },
                    { "playerName", headData.playerName },
                    { "playerId", headData.playerId },
                    { "clothing", headData.clothing },
                    { "count", headData.count },
                    { "horseBreed", headData.horseBreed }
                });
            }
        }

        void PopulateHeadData(Dictionary<string,object> data, HeadData headData)
        {
            if (data.ContainsKey("currentTrophyData"))
            {
                var headDataData = (Dictionary<string, object>)data["currentTrophyData"];

                var clothing = Pool.Get<List<int>>();
                if (headDataData["clothing"] is List<object> clothingData)
                {
                    foreach (var clothingItem in clothingData)
                    {
                        clothing.Add(Convert.ToInt32(clothingItem));
                    }
                }
                if (clothing.Count == 0)
                    Pool.FreeUnmanaged(ref clothing);

                headData.entitySource = Convert.ToUInt32(headDataData["entitySource"]);
                headData.playerName = headDataData["playerName"] as string;
                headData.playerId = Convert.ToUInt64(headDataData["playerId"]);
                headData.clothing = clothing;
                headData.count = Convert.ToUInt32(headDataData["count"]);
                headData.horseBreed = Convert.ToInt32(headDataData["horseBreed"]);
            }
        }

        private HashSet<Dictionary<string, object>> PreLoadData(List<object> entities, Vector3 startPos,
            float rotationCorrection, bool deployables, bool inventories, bool auth, bool vending)
        {
            var eulerRotation = new Vector3(0f, rotationCorrection, 0f);
            var quaternionRotation = Quaternion.Euler(eulerRotation * Mathf.Rad2Deg);
            var preloaddata = new HashSet<Dictionary<string, object>>();

            foreach (Dictionary<string, object> entity in entities)
            {
                if (!deployables && !entity.ContainsKey("grade"))
                    continue;

                var pos = (Dictionary<string, object>)entity["pos"];
                var rot = (Dictionary<string, object>)entity["rot"];

                entity.Add("position",
                    quaternionRotation * new Vector3(Convert.ToSingle(pos["x"]), Convert.ToSingle(pos["y"]),
                        Convert.ToSingle(pos["z"])) + startPos);
                entity.Add("rotation",
                    Quaternion.Euler((eulerRotation + new Vector3(Convert.ToSingle(rot["x"]),
                        Convert.ToSingle(rot["y"]), Convert.ToSingle(rot["z"]))) * Mathf.Rad2Deg));

                if (!inventories && entity.ContainsKey("items"))
                    entity["items"] = new List<object>();

                if (!vending && entity["prefabname"].ToString().Contains("vendingmachine"))
                    entity.Remove("vendingmachine");

                PreLoadChildrenData(entity);

                preloaddata.Add(entity);
            }

            return preloaddata;
        }

        private void PreLoadChildrenData(Dictionary<string, object> entity)
        {
            if (entity.ContainsKey("children"))
            {
                var children = entity["children"] as List<object>;

                if (children == null)
                    return;

                // Set the (local) position and rotation of the children
                foreach (var child in children)
                {
                    var childData = child as Dictionary<string, object>;
                    if (childData == null)
                        continue;

                    var childPos = (Dictionary<string, object>)childData["pos"];
                    var childRot = (Dictionary<string, object>)childData["rot"];

                    childData.Add("position",
                        new Vector3(Convert.ToSingle(childPos["x"]), Convert.ToSingle(childPos["y"]),
                            Convert.ToSingle(childPos["z"])));
                    childData.Add("rotation",
                        Quaternion.Euler(new Vector3(Convert.ToSingle(childRot["x"]),
                            Convert.ToSingle(childRot["y"]), Convert.ToSingle(childRot["z"]))));

                    // Recursively process the child's children
                    PreLoadChildrenData(childData);
                }
            }
        }

        private object TryCopy(Vector3 sourcePos, Vector3 sourceRot, string filename, float rotationCorrection,
            string[] args, IPlayer player, Action callback)
        {
            bool saveShare = _config.Copy.Share, saveTree = _config.Copy.Tree, eachToEach = _config.Copy.EachToEach;
            var copyMechanics = CopyMechanics.Proximity;
            var radius = _config.Copy.Radius;

            for (var i = 0;; i += 2)
            {
                if (i >= args.Length)
                    break;

                var valueIndex = i + 1;

                if (valueIndex >= args.Length)
                    return Lang("SYNTAX_COPY");

                var param = args[i].ToLower();

                switch (param)
                {
                    case "e":
                    case "each":
                        if (!bool.TryParse(args[valueIndex], out eachToEach))
                            return Lang("SYNTAX_BOOL", null, param);

                        break;

                    case "m":
                    case "method":
                        switch (args[valueIndex].ToLower())
                        {
                            case "b":
                            case "building":
                                copyMechanics = CopyMechanics.Building;
                                break;

                            case "p":
                            case "proximity":
                                copyMechanics = CopyMechanics.Proximity;
                                break;
                        }

                        break;

                    case "r":
                    case "radius":
                        if (!float.TryParse(args[valueIndex], out radius))
                            return Lang("SYNTAX_RADIUS");

                        break;

                    case "s":
                    case "share":
                        if (!bool.TryParse(args[valueIndex], out saveShare))
                            return Lang("SYNTAX_BOOL", null, param);

                        break;

                    case "t":
                    case "tree":
                        if (!bool.TryParse(args[valueIndex], out saveTree))
                            return Lang("SYNTAX_BOOL", null, param);

                        break;

                    default:
                        return Lang("SYNTAX_COPY");
                }
            }

            Copy(sourcePos, sourceRot, filename, rotationCorrection, copyMechanics, radius, saveTree, saveShare,
                eachToEach, player, callback);

            return true;
        }

        private bool GetSlot(BaseEntity parent, BaseEntity child, out BaseEntity.Slot? slot)
        {
            slot = null;
            
            for (int s = 0; s < (int)BaseEntity.Slot.Count; s++)
            {
                var slotEnum = (BaseEntity.Slot)s;
                
                if (parent.HasSlot( slotEnum ) && parent.GetSlot( slotEnum ) == child)
                {
                    slot = slotEnum;
                    return true;
                }
            }
            
            return false;
        }
        
        // private void TryCopySlots(BaseEntity ent, IDictionary<string, object> housedata, bool saveShare)
        // {
        //     foreach (var slot in _checkSlots)
        //     {
        //         if (!ent.HasSlot(slot))
        //             continue;
        //
        //         var slotEntity = ent.GetSlot(slot);
        //
        //         if (slotEntity == null)
        //             continue;
        //
        //         var codedata = new Dictionary<string, object>
        //         {
        //             { "prefabname", slotEntity.PrefabName },
        //             { "flags", TryCopyFlags(ent) }
        //         };
        //
        //         if (slotEntity.GetComponent<CodeLock>())
        //         {
        //             var codeLock = slotEntity.GetComponent<CodeLock>();
        //
        //             codedata.Add("code", codeLock.code);
        //
        //             if (saveShare)
        //                 codedata.Add("whitelistPlayers", codeLock.whitelistPlayers);
        //
        //             if (codeLock.guestCode != null && codeLock.guestCode.Length == 4)
        //             {
        //                 codedata.Add("guestCode", codeLock.guestCode);
        //
        //                 if (saveShare)
        //                     codedata.Add("guestPlayers", codeLock.guestPlayers);
        //             }
        //         }
        //         else if (slotEntity.GetComponent<KeyLock>())
        //         {
        //             var keyLock = slotEntity.GetComponent<KeyLock>();
        //             var code = keyLock.keyCode;
        //
        //             if (keyLock.firstKeyCreated)
        //                 code |= 0x80;
        //
        //             codedata.Add("ownerId", keyLock.OwnerID.ToString());
        //             codedata.Add("code", code.ToString());
        //         }
        //
        //         var slotName = slot.ToString().ToLower();
        //
        //         housedata.Add(slotName, codedata);
        //     }
        // }

        private Dictionary<string, object> TryCopyFlags(BaseEntity entity)
        {
            var flags = new Dictionary<string, object>();

            foreach (BaseEntity.Flags flag in Enum.GetValues(typeof(BaseEntity.Flags)))
            {
                if (!_config.DataSaving || entity.HasFlag(flag))
                    flags.Add(flag.ToString(), entity.HasFlag(flag));
            }

            return flags;
        }

        private ValueTuple<object, PasteData> TryPaste(Vector3 startPos, string filename, IPlayer player,
            float rotationCorrection,
            string[] args, bool autoHeight = true, Action callback = null,
            Action<BaseEntity> callbackSpawned = null, int? loopMode = null)
        {
            var userId = player?.Id;

            var path = _subDirectory + filename;

            if (!Interface.Oxide.DataFileSystem.ExistsDatafile(path))
                return new ValueTuple<object, PasteData>(Lang("FILE_NOT_EXISTS", userId), null);

            var data = Interface.Oxide.DataFileSystem.GetDatafile(path);

            if (data["default"] == null || data["entities"] == null)
                return new ValueTuple<object, PasteData>(Lang("FILE_BROKEN", userId), null);

            float heightAdj = 0f, blockCollision = 0f;
            int skinsMode = _config.Paste.SkinsMode;
            bool auth = _config.Paste.Auth,
                inventories = _config.Paste.Inventories,
                deployables = _config.Paste.Deployables,
                vending = _config.Paste.VendingMachines,
                stability = _config.Paste.Stability,
                ownership = _config.Paste.EntityOwner,
                dlc = _config.Paste.Dlc,
                checkPlaced = true, enableSaving = true;

            for (var i = 0;; i += 2)
            {
                if (i >= args.Length)
                    break;

                var valueIndex = i + 1;

                if (valueIndex >= args.Length)
                    return new ValueTuple<object, PasteData>(Lang("SYNTAX_PASTE_OR_PASTEBACK", userId), null);

                var param = args[i].ToLower();

                switch (param)
                {
                    case "a":
                    case "auth":
                        if (!bool.TryParse(args[valueIndex], out auth))
                            return new ValueTuple<object, PasteData>(Lang("SYNTAX_BOOL", userId, param), null);

                        break;

                    case "b":
                    case "blockcollision":
                        if (!float.TryParse(args[valueIndex], out blockCollision))
                            return new ValueTuple<object, PasteData>(Lang("SYNTAX_BLOCKCOLLISION", userId), null);

                        break;

                    case "d":
                    case "deployables":
                        if (!bool.TryParse(args[valueIndex], out deployables))
                            return new ValueTuple<object, PasteData>(Lang("SYNTAX_BOOL", userId, param), null);

                        break;

                    case "h":
                    case "height":
                        if (!float.TryParse(args[valueIndex], out heightAdj))
                            return new ValueTuple<object, PasteData>(Lang("SYNTAX_HEIGHT", userId), null);

                        break;

                    case "i":
                    case "inventories":
                        if (!bool.TryParse(args[valueIndex], out inventories))
                            return new ValueTuple<object, PasteData>(Lang("SYNTAX_BOOL", userId, param), null);

                        break;

                    case "s":
                    case "stability":
                        if (!bool.TryParse(args[valueIndex], out stability))
                            return new ValueTuple<object, PasteData>(Lang("SYNTAX_BOOL", userId, param), null);

                        break;

                    case "v":
                    case "vending":
                        if (!bool.TryParse(args[valueIndex], out vending))
                            return new ValueTuple<object, PasteData>(Lang("SYNTAX_BOOL", userId, param), null);

                        break;

                    case "o":
                    case "entityowner":
                        if (!bool.TryParse(args[valueIndex], out ownership))
                            return new ValueTuple<object, PasteData>(Lang("SYNTAX_BOOL", userId, param), null);

                        break;

                    case "cp":
                    case "checkplaced":
                        if (!bool.TryParse(args[valueIndex], out checkPlaced))
                            return new ValueTuple<object, PasteData>(Lang("SYNTAX_BOOL", userId, param), null);

                        break;

                    case "autoheight":
                        if (!bool.TryParse(args[valueIndex], out autoHeight))
                            return new ValueTuple<object, PasteData>(Lang("SYNTAX_BOOL", userId, param), null);

                        break;

                    case "position":
                        startPos = args[valueIndex].ToVector3();
                        break;

                    case "rotation":
                        if (!float.TryParse(args[valueIndex], out rotationCorrection))
                            return new ValueTuple<object, PasteData>(Lang("SYNTAX_FLOAT", userId, param), null);

                        break;

                    case "enablesaving":
                        if (!bool.TryParse(args[valueIndex], out enableSaving))
                            return new(Lang("SYNTAX_BOOL", userId, param), null);

                        break;

                    case "dlc":
                        if (!bool.TryParse(args[valueIndex], out dlc))
                            return new(Lang("SYNTAX_BOOL", userId, param), null);

                        break;

                    case "skins":
                        if (!Int32.TryParse(args[valueIndex], out skinsMode) || !IsValidSkinsMode(skinsMode))
                            return new(Lang("SYNTAX_SKINSMODE", userId, param), null);

                        break;

                    default:
                        return new ValueTuple<object, PasteData>(Lang("SYNTAX_PASTE_OR_PASTEBACK", userId), null);
                }
            }

            startPos.y += heightAdj;

            var preloadData = PreLoadData(data["entities"] as List<object>, startPos, rotationCorrection, deployables, inventories, auth, vending);

            if (autoHeight)
            {
                var bestHeight = FindBestHeight(preloadData, startPos);

                if (bestHeight is string)
                    return new ValueTuple<object, PasteData>(bestHeight, null);

                heightAdj += (float)bestHeight - startPos.y;

                foreach (var entity in preloadData)
                {
                    var pos = (Vector3)entity["position"];
                    pos.y += heightAdj;

                    entity["position"] = pos;
                }
            }

            if (blockCollision > 0f)
            {
                var collision = CheckCollision(preloadData, startPos, blockCollision);

                if (collision is string)
                    return new ValueTuple<object, PasteData>(collision, null);
            }

            var protocol = new Dictionary<string, object>();

            if (data["protocol"] != null)
                protocol = data["protocol"] as Dictionary<string, object>;

            var pasteData = Paste(preloadData, protocol, ownership, startPos, player, stability, rotationCorrection,
                autoHeight ? heightAdj : 0, auth, callback, callbackSpawned, filename, checkPlaced, enableSaving,
                dlc, skinsMode, loopMode);

            return new ValueTuple<object, PasteData>(true, pasteData);
        }

        private void TryPasteLocks(BaseEntity entity, Dictionary<string, object> data, PasteData pasteData)
        {
            if (entity.GetComponent<CodeLock>())
            {
                var code = (string)data["code"];

                if (!string.IsNullOrEmpty(code))
                {
                    var codeLock = entity.GetComponent<CodeLock>();
                    codeLock.code = code;
                    codeLock.hasCode = true;

                    if (pasteData.Auth && pasteData.BasePlayer != null)
                        codeLock.whitelistPlayers.Add(pasteData.BasePlayer.userID);

                    if (data.ContainsKey("whitelistPlayers"))
                    {
                        foreach (var userId in (List<object>)data["whitelistPlayers"])
                        {
#if DEBUG
                            Puts($"{nameof(PasteLoop)}: Convert.ToUInt64 2206");
#endif
                            codeLock.whitelistPlayers.Add(Convert.ToUInt64(userId));
                        }
                    }

                    if (data.ContainsKey("guestCode"))
                    {
                        var guestCode = (string)data["guestCode"];

                        codeLock.guestCode = guestCode;
                        codeLock.hasGuestCode = true;

                        if (data.ContainsKey("guestPlayers"))
                        {
                            foreach (var userId in (List<object>)data["guestPlayers"])
                            {
#if DEBUG
                                Puts($"{nameof(PasteLoop)}: Convert.ToUInt64 2224");
#endif
                                codeLock.guestPlayers.Add(Convert.ToUInt64(userId));
                            }
                        }
                    }

                    SetEntityFlag(codeLock, BaseEntity.Flags.Locked, true);
                }
            }
            else if (entity.GetComponent<KeyLock>())
            {
                var code = Convert.ToInt32(data["code"]);
                var keyLock = entity.GetComponent<KeyLock>();

                if (data.ContainsKey("firstKeyCreated"))
                {
                    keyLock.keyCode = code;
                    keyLock.firstKeyCreated = Convert.ToBoolean(data["firstKeyCreated"]);
                }
                else
                {
                    if ((code & 0x80) != 0)
                    {
                        keyLock.keyCode = code & 0x7F;
                        keyLock.firstKeyCreated = true;
                        SetEntityFlag(keyLock, BaseEntity.Flags.Locked, true);
                    }
                }

                if (pasteData.Ownership && data.ContainsKey("ownerId"))
                {
#if DEBUG
                    Puts($"{nameof(PasteLoop)}: Convert.ToUInt64 2249");
#endif
                    keyLock.OwnerID = Convert.ToUInt64(data["ownerId"]);
                }
            }
        }

        private void SetEntityFlag(BaseEntity entity, BaseEntity.Flags flag, bool state)
        {
            using BaseEntity.FlagsUpdateScope flagsUpdateScope = entity.StartSetFlags(BaseEntity.FlagsUpdateMode.SendNetworkUpdate);
            flagsUpdateScope.Set(flag, state);
        }
        
        private List<BaseEntity> TryPasteSlots(BaseEntity ent, Dictionary<string, object> structure,
            PasteData pasteData)
        {
            var entitySlots = new List<BaseEntity>();

            foreach (var slot in _checkSlots)
            {
                var slotName = slot.ToString().ToLower();

                if (!ent.HasSlot(slot) || !structure.ContainsKey(slotName))
                    continue;

                var slotData = structure[slotName] as Dictionary<string, object>;
                var slotEntity = GameManager.server.CreateEntity(GetPrefabName((string)slotData?["prefabname"]), Vector3.zero);
                if (slotEntity == null)
                    continue;

                slotEntity.gameObject.Identity();
                slotEntity.SetParent(ent, slotName);
                slotEntity.OnDeployed(ent, null, _emptyItem);

                if (!pasteData.EnableSaving)
                {
                    slotEntity.EnableSaving(false);
                }

                slotEntity.Spawn();

                ent.SetSlot(slot, slotEntity);

                entitySlots.Add(slotEntity);

                if (slotName == "lock" && slotData.ContainsKey("code"))
                    TryPasteLocks(slotEntity, slotData, pasteData);

                pasteData.CallbackSpawned?.Invoke(ent);
            }

            return entitySlots;
        }

        private List<IndustrialConveyor.ItemFilter> DeSerializeConveyorFilter(string itemstring)
        {
            List<IndustrialConveyor.ItemFilter> itemFilters = new List<IndustrialConveyor.ItemFilter>();
            try
            {
                foreach (string datapoint in Encoding.ASCII.GetString(Facepunch.Utility.Compression.Uncompress(Convert.FromBase64String(itemstring))).Split('\\'))
                {
                    if (datapoint != null && !string.IsNullOrEmpty(datapoint))
                    {
                        string[] info = datapoint.Split('/');
                        if (info.Length == 6)
                        {
                            IndustrialConveyor.ItemFilter item = new IndustrialConveyor.ItemFilter();
                            if (info[0] != "-1")
                            {
                                item.TargetItem = ItemManager.FindItemDefinition(Convert.ToInt32(info[0]));
                            }
                            item.MaxAmountInOutput = Convert.ToInt32(info[1]);
                            item.BufferAmount = Convert.ToInt32(info[2]);
                            item.MinAmountInInput = Convert.ToInt32(info[3]);
                            if (info[4] != "-1")
                            {
                                item.TargetCategory = (ItemCategory)Convert.ToInt32(info[4]);
                            }
                            item.IsBlueprint = Convert.ToBoolean(info[5]);
                            itemFilters.Add(item);
                        }
                    }
                }
            }
            catch { Puts("DeSerializeConveyorFilter Failed!"); }
            return itemFilters;
        }

        private string SerializeConveyorFilter(List<IndustrialConveyor.ItemFilter> filterItems, string itemstring = "")
        {
            if (filterItems?.Count > 0)
            {
                foreach (var item in filterItems) { itemstring += (item.TargetItem ? item.TargetItem.itemid : "-1") + "/" + item.MaxAmountInOutput + "/" + item.BufferAmount + "/" + item.MinAmountInInput + "/" + (item.TargetCategory.HasValue ? (int) item.TargetCategory.Value : "-1") + "/" + item.IsBlueprint + "\\"; }
                return Convert.ToBase64String(Facepunch.Utility.Compression.Compress(Encoding.ASCII.GetBytes(itemstring)));
            }
            return itemstring;
        }

        private List<ProtoBuf.PatternFirework.Star> DeSerializeStarPattern(string stars)
        {
            List<ProtoBuf.PatternFirework.Star> starlist = new List<ProtoBuf.PatternFirework.Star>();
            try
            {
                foreach (string datapoint in Encoding.ASCII.GetString(Facepunch.Utility.Compression.Uncompress(Convert.FromBase64String(stars))).Split('\\'))
                {
                    if (datapoint != null && !string.IsNullOrEmpty(datapoint))
                    {
                        string[] info = datapoint.Split('/');
                        if (info.Length == 6)
                        {
                            ProtoBuf.PatternFirework.Star star = new ProtoBuf.PatternFirework.Star();
                            star.position = new Vector2(Convert.ToSingle(info[0]), Convert.ToSingle(info[1]));
                            star.color = new UnityEngine.Color(Convert.ToSingle(info[2]), Convert.ToSingle(info[3]), Convert.ToSingle(info[4]), Convert.ToSingle(info[5]));
                            starlist.Add(star);
                        }
                    }
                }
            }
            catch { Puts("DeSerializeStarPattern Failed!"); }
            return starlist;
        }

        private string SerializeStarPattern(List<ProtoBuf.PatternFirework.Star> stars, string starstring = "")
        {
            if (stars?.Count > 0)
            {
                foreach (var star in stars) { starstring += star.position.x + "/" + star.position.y + "/" + star.color.r + "/" + star.color.g + "/" + star.color.b + "/" + star.color.a + "\\"; }
                return Convert.ToBase64String(Facepunch.Utility.Compression.Compress(Encoding.ASCII.GetBytes(starstring)));
            }
            return starstring;
        }

        private Dictionary<string, object> SerializeUnityEngineColor(UnityEngine.Color color)
        {
            return new Dictionary<string, object>
            {
                { "r", color.r.ToString() },
                { "g", color.g.ToString() },
                { "b", color.b.ToString() },
                { "a", color.a.ToString() },
            };
        }

        private UnityEngine.Color DeserializeUnityEngineColor(object rawData)
        {
            if (rawData == null)
                return UnityEngine.Color.white;

            var data = rawData as Dictionary<string, object>;

            if (data == null)
                return UnityEngine.Color.white;

            object val;
            float r = data.TryGetValue("r", out val) && val != null ? Convert.ToSingle(val) : 1f;
            float g = data.TryGetValue("g", out val) && val != null ? Convert.ToSingle(val) : 1f;
            float b = data.TryGetValue("b", out val) && val != null ? Convert.ToSingle(val) : 1f;
            float a = data.TryGetValue("a", out val) && val != null ? Convert.ToSingle(val) : 1f;

            return new UnityEngine.Color(r, g, b, a);
        }

        private object TryPasteBack(string filename, IPlayer player, string[] args)
        {
            var path = _subDirectory + filename;

            if (!Interface.Oxide.DataFileSystem.ExistsDatafile(path))
                return Lang("FILE_NOT_EXISTS", player?.Id);

            var data = Interface.Oxide.DataFileSystem.GetDatafile(path);

            if (data["default"] == null || data["entities"] == null)
                return Lang("FILE_BROKEN", player?.Id);

            var defaultdata = data["default"] as Dictionary<string, object>;
            var pos = defaultdata?["position"] as Dictionary<string, object>;
            var rotationCorrection = Convert.ToSingle(defaultdata?["rotationdiff"]);
            var startPos = new Vector3(Convert.ToSingle(pos?["x"]), Convert.ToSingle(pos?["y"]),
                Convert.ToSingle(pos?["z"]));

            return TryPaste(startPos, filename, player, rotationCorrection, args, false).Item1;
        }

        private static bool HasGrade(BuildingBlock block, BuildingGrade.Enum grade, ulong skin)
        {
            foreach (var constructionGrade in block.blockDefinition.grades)
            {
                var baseGrade = constructionGrade.gradeBase;
                if (baseGrade.type == grade && baseGrade.skin == skin)
                    return true;
            }

            return false;
        }
        
        [Command("copy")]
        private void CmdCopy(IPlayer player, string command, string[] args)
        {
            if (!HasAccess(player, _copyPermission))
            {
                player.Reply(Lang("NO_ACCESS", player.Id));
                return;
            }

            if (args.Length < 1)
            {
                player.Reply(Lang("SYNTAX_COPY", player.Id));
                return;
            }

            var basePlayer = player.Object as BasePlayer;
            var savename = args[0];
            var success =
                TryCopyFromSteamId(basePlayer == null ? 0ul : basePlayer.userID, savename,
                    args.Skip(1).ToArray()) as string;

            if (!string.IsNullOrEmpty(success))
                player.Reply(success);
        }

        [Command("paste")]
        private void CmdPaste(IPlayer player, string command, string[] args)
        {
            if (!HasAccess(player, _pastePermission))
            {
                player.Reply(Lang("NO_ACCESS", player.Id));
                return;
            }

            if (args.Length < 1)
            {
                player.Reply(Lang("SYNTAX_PASTE_OR_PASTEBACK", player.Id));
                return;
            }

            var basePlayer = player.Object as BasePlayer;
            var success =
                TryPasteFromSteamId(basePlayer == null ? 0ul : basePlayer.userID, args[0],
                    args.Skip(1).ToArray()) as string;

            if (!string.IsNullOrEmpty(success))
                player.Reply(success);
        }

        [Command("copylist")]
        private void CmdList(IPlayer player, string command, string[] args)
        {
            if (!HasAccess(player, _listPermission))
            {
                player.Reply(Lang("NO_ACCESS", player.Id));
                return;
            }

            var files = Interface.Oxide.DataFileSystem.GetFiles(_subDirectory);

            var fileList = new List<string>();

            foreach (var file in files)
            {
                var strFileParts = file.Split('/');
                var justfile = strFileParts[strFileParts.Length - 1].Replace(".json", "");
                fileList.Add(justfile);
            }

            player.Reply(Lang("AVAILABLE_STRUCTURES", player.Id));
            player.Reply(string.Join(", ", fileList.ToArray()));
        }

        [Command("pasteback")]
        private void CmdPasteBack(IPlayer player, string command, string[] args)
        {
            if (!HasAccess(player, _pastebackPermission))
            {
                player.Reply(Lang("NO_ACCESS", player.Id));
                return;
            }

            if (args.Length < 1)
            {
                player.Reply(Lang("SYNTAX_PASTEBACK", player.Id));
                return;
            }

            var success = TryPasteBack(args[0], player, args.Skip(1).ToArray()) as string;
            if (!string.IsNullOrEmpty(success))
                player.Reply(success);
        }

        [Command("undo")]
        private void CmdUndo(IPlayer player, string command, string[] args)
        {
            if (!HasAccess(player, _undoPermission))
            {
                player.Reply(Lang("NO_ACCESS", player.Id));
                return;
            }

            if (!_lastPastes.TryGetValue(player.Id, out var checkFrom))
            {
                player.Reply(Lang("NO_PASTED_STRUCTURE", player.Id));
                return;
            }

            LastPaste lastPaste = checkFrom.Pop();

            var undoData = new UndoData
            {
                EntitiesToUndo = lastPaste.Entities,
                Player = player,
                ExecutionMode = (LoopMode)_config.LoopExecution.Mode,
                Filename = lastPaste.Filename
            };

            undoData.StartLoop(UndoLoop(undoData));
        }

        private static readonly Dictionary<string, string> ReplacePrefab = new Dictionary<string, string>
        {
            { "assets/rust.ai/nextai/testridablehorse.prefab", "assets/content/vehicles/horse/ridablehorse.prefab" },
            { "assets/content/vehicles/horse/ridablehorse2.prefab", "assets/content/vehicles/horse/ridablehorse.prefab" },
            { "assets/prefabs/deployable/windmill/windmillsmall/electric.windmill.small.prefab", "assets/prefabs/deployable/windmill/electric.windmill.small.prefab"}
        };

        //Replace between old ItemID to new ItemID

        private static readonly Dictionary<int, int> ReplaceItemId = new Dictionary<int, int>
        {
            { -1461508848, 1545779598 },
            { 2115555558, 588596902 },
            { -533875561, 785728077 },
            { 1621541165, 51984655 },
            { -422893115, -1691396643 },
            { 815896488, -1211166256 },
            { 805088543, -1321651331 },
            { 449771810, 605467368 },
            { 1152393492, 1712070256 },
            { 1578894260, -742865266 },
            { 1436532208, 1638322904 },
            { 542276424, -1841918730 },
            { 1594947829, -17123659 },
            { -1035059994, -1685290200 },
            { 1818890814, -1036635990 },
            { 1819281075, -727717969 },
            { 1685058759, -1432674913 },
            { 93029210, 1548091822 },
            { -1565095136, 352130972 },
            { -1775362679, 215754713 },
            { -1775249157, 14241751 },
            { -1280058093, -1023065463 },
            { -420273765, -1234735557 },
            { 563023711, -2139580305 },
            { 790921853, -262590403 },
            { -337261910, -2072273936 },
            { 498312426, -1950721390 },
            { 504904386, 1655650836 },
            { -1221200300, -559599960 },
            { 510887968, 15388698 },
            { -814689390, 866889860 },
            { 1024486167, 1382263453 },
            { 2021568998, 609049394 },
            { 97329, 1099314009 },
            { 1046072789, -582782051 },
            { 97409, -1273339005 },
            { -1480119738, -1262185308 },
            { 1611480185, 1931713481 },
            { -1386464949, 1553078977 },
            { 93832698, 1776460938 },
            { -1063412582, -586342290 },
            { -1887162396, -996920608 },
            { -55660037, 1588298435 },
            { 919780768, 1711033574 },
            { -365801095, 1719978075 },
            { 68998734, 613961768 },
            { -853695669, 1443579727 },
            { 271534758, 833533164 },
            { -770311783, -180129657 },
            { -1192532973, 1424075905 },
            { -307490664, 1525520776 },
            { 707427396, 602741290 },
            { 707432758, -761829530 },
            { -2079677721, 1783512007 },
            { -1342405573, -1316706473 },
            { -139769801, 1946219319 },
            { -1043746011, -700591459 },
            { 2080339268, 1655979682 },
            { -171664558, -1941646328 },
            { 1050986417, -1557377697 },
            { -1693683664, 1789825282 },
            { 523409530, 1121925526 },
            { 1300054961, 634478325 },
            { -2095387015, 1142993169 },
            { 1428021640, 1104520648 },
            { 94623429, 1534542921 },
            { 1436001773, -1938052175 },
            { 1711323399, 1973684065 },
            { 1734319168, -1848736516 },
            { -1658459025, -1440987069 },
            { -726947205, -751151717 },
            { -341443994, 363467698 },
            { 1540879296, 2009734114 },
            { 94756378, -858312878 },
            { 3059095, 204391461 },
            { 3059624, 1367190888 },
            { 2045107609, -778875547 },
            { 583366917, 998894949 },
            { 2123300234, 1965232394 },
            { 1983936587, -321733511 },
            { 1257201758, -97956382 },
            { -1144743963, 296519935 },
            { -1144542967, -113413047 },
            { -1144334585, -2022172587 },
            { 1066729526, -1101924344 },
            { -1598790097, 1390353317 },
            { -933236257, 1221063409 },
            { -1575287163, -1336109173 },
            { -2104481870, -2067472972 },
            { -1571725662, 1353298668 },
            { 1456441506, 1729120840 },
            { 1200628767, -1112793865 },
            { -778796102, 1409529282 },
            { 1526866730, 674734128 },
            { 1925723260, -1519126340 },
            { 1891056868, 1401987718 },
            { 1295154089, -1878475007 },
            { 498591726, 1248356124 },
            { 1755466030, -592016202 },
            { 726730162, 798638114 },
            { -1034048911, -1018587433 },
            { 252529905, 274502203 },
            { 471582113, -1065444793 },
            { -1138648591, 16333305 },
            { 305916740, 649305914 },
            { 305916742, 649305916 },
            { 305916744, 649305918 },
            { 1908328648, -1535621066 },
            { -2078972355, 1668129151 },
            { -533484654, 989925924 },
            { 1571660245, 1569882109 },
            { 1045869440, -1215753368 },
            { 1985408483, 528668503 },
            { 97513422, 304481038 },
            { 1496470781, -196667575 },
            { 1229879204, 952603248 },
            { -1722829188, 936496778 },
            { 1849912854, 1948067030 },
            { -1266285051, 1413014235 },
            { -1749787215, -1000573653 },
            { 28178745, -946369541 },
            { -505639592, -1999722522 },
            { 1598149413, -1992717673 },
            { -1779401418, -691113464 },
            { -57285700, -335089230 },
            { 98228420, 479143914 },
            { 1422845239, 999690781 },
            { 277631078, -1819763926 },
            { 115739308, 1366282552 },
            { -522149009, -690276911 },
            { 3175989, -1899491405 },
            { 718197703, -746030907 },
            { 384204160, 1840822026 },
            { -1308622549, 143803535 },
            { -217113639, -2124352573 },
            { -1580059655, -265876753 },
            { -1832205789, 1070894649 },
            { 305916741, 649305917 },
            { 936777834, 3222790 },
            { -1224598842, 200773292 },
            { -1976561211, -1506397857 },
            { -1406876421, 1675639563 },
            { -1397343301, -23994173 },
            { 1260209393, 850280505 },
            { -1035315940, 1877339384 },
            { -1381682752, 1714496074 },
            { 696727039, -1022661119 },
            { -2128719593, -803263829 },
            { -1178289187, -1903165497 },
            { 1351172108, 1181207482 },
            { -450738836, -1539025626 },
            { -966287254, -324675402 },
            { 340009023, 671063303 },
            { 124310981, -1478212975 },
            { 1501403549, -2094954543 },
            { 698310895, -1252059217 },
            { 523855532, 1266491000 },
            { 2045246801, -886280491 },
            { 583506109, -237809779 },
            { -148163128, 794356786 },
            { -132588262, -1773144852 },
            { -1666761111, 196700171 },
            { -465236267, 442289265 },
            { -1211618504, 1751045826 },
            { 2133577942, -1982036270 },
            { -1014825244, -682687162 },
            { -991829475, 1536610005 },
            { -642008142, -1709878924 },
            { 661790782, 1272768630 },
            { -1440143841, -1780802565 },
            { 569119686, 1746956556 },
            { 1404466285, -1102429027 },
            { -1616887133, -48090175 },
            { -1167640370, -1163532624 },
            { -1284735799, 1242482355 },
            { -1278649848, -1824943010 },
            { 776005741, 1814288539 },
            { 108061910, -316250604 },
            { 255101535, -1663759755 },
            { -51678842, 1658229558 },
            { -789202811, 254522515 },
            { 516382256, -132516482 },
            { 50834473, 1381010055 },
            { -975723312, 1159991980 },
            { 1908195100, -850982208 },
            { -1097452776, -110921842 },
            { 146685185, -1469578201 },
            { -1716193401, -1812555177 },
            { 193190034, -2069578888 },
            { 371156815, -852563019 },
            { 3343606, -1966748496 },
            { 825308669, -1137865085 },
            { 830965940, -586784898 },
            { 1662628660, -163828118 },
            { 1662628661, -163828117 },
            { 1662628662, -163828112 },
            { -1832205788, 1070894648 },
            { -1832205786, 1070894646 },
            { 1625090418, 181590376 },
            { -1269800768, -874975042 },
            { 429648208, -1190096326 },
            { -1832205787, 1070894647 },
            { -1832205785, 1070894645 },
            { 107868, 696029452 },
            { 997973965, -2012470695 },
            { -46188931, -702051347 },
            { -46848560, -194953424 },
            { -2066726403, -989755543 },
            { -2043730634, 1873897110 },
            { 1325935999, -1520560807 },
            { -225234813, -78533081 },
            { -202239044, -1509851560 },
            { -322501005, 1422530437 },
            { -1851058636, 1917703890 },
            { -1828062867, -1162759543 },
            { -1966381470, -1130350864 },
            { 968732481, 1391703481 },
            { 991728250, -242084766 },
            { -253819519, 621915341 },
            { -1714986849, 1827479659 },
            { -1691991080, 813023040 },
            { 179448791, -395377963 },
            { 431617507, -1167031859 },
            { 688032252, 69511070 },
            { -1059362949, -4031221 },
            { 1265861812, 1110385766 },
            { 374890416, 317398316 },
            { 1567404401, 1882709339 },
            { -1057402571, 95950017 },
            { -758925787, -1130709577 },
            { -1411620422, 1052926200 },
            { 88869913, -542577259 },
            { -2094080303, 1318558775 },
            { 843418712, -1962971928 },
            { -1569356508, -1405508498 },
            { -1569280852, 1478091698 },
            { 449769971, 1953903201 },
            { 590532217, -2097376851 },
            { 3387378, 1414245162 },
            { 1767561705, 1992974553 },
            { 106433500, 237239288 },
            { -1334615971, -1778159885 },
            { -135651869, 1722154847 },
            { -1595790889, 1850456855 },
            { -459156023, -1695367501 },
            { 106434956, -1779183908 },
            { -578028723, -1302129395 },
            { -586116979, 286193827 },
            { -1379225193, -75944661 },
            { -930579334, 649912614 },
            { 548699316, 818877484 },
            { 142147109, 1581210395 },
            { 148953073, 1903654061 },
            { 102672084, 980333378 },
            { 640562379, -1651220691 },
            { -1732316031, -1622660759 },
            { -2130280721, 756517185 },
            { -1725510067, -722241321 },
            { 1974032895, -1673693549 },
            { -225085592, -567909622 },
            { 509654999, 1898094925 },
            { 466113771, -1511285251 },
            { 2033918259, 1373971859 },
            { 2069925558, -1736356576 },
            { -1026117678, 803222026 },
            { 1987447227, -1861522751 },
            { 540154065, -544317637 },
            { 1939428458, 176787552 },
            { -288010497, -2002277461 },
            { -847065290, 1199391518 },
            { 3506021, 963906841 },
            { 649603450, 442886268 },
            { 3506418, 1414245522 },
            { 569935070, -1104881824 },
            { 113284, -1985799200 },
            { 1916127949, -277057363 },
            { -1775234707, -1978999529 },
            { -388967316, 1326180354 },
            { 2007564590, -575483084 },
            { -1705696613, 177226991 },
            { 670655301, -253079493 },
            { 1148128486, -1958316066 },
            { -141135377, 567235583 },
            { 109266897, -932201673 },
            { -527558546, 2087678962 },
            { -1745053053, -904863145 },
            { 1223860752, 573926264 },
            { -419069863, 1234880403 },
            { -1617374968, -1994909036 },
            { 2057749608, 1950721418 },
            { 24576628, -2025184684 },
            { -1659202509, 1608640313 },
            { 2107229499, -1549739227 },
            { 191795897, -765183617 },
            { -1009492144, 795371088 },
            { 2077983581, -1367281941 },
            { 378365037, 352499047 },
            { -529054135, -1199897169 },
            { -529054134, -1199897172 },
            { 486166145, -1023374709 },
            { 1628490888, 23352662 },
            { 1498516223, 1205607945 },
            { -632459882, -1647846966 },
            { -626812403, -845557339 },
            { 385802761, -1370759135 },
            { 2117976603, 121049755 },
            { 1338515426, -996185386 },
            { -1455694274, 98508942 },
            { 1579245182, 2070189026 },
            { -587434450, 1521286012 },
            { -163742043, 1542290441 },
            { -1224714193, -1832422579 },
            { 644359987, 826309791 },
            { -1962514734, -143132326 },
            { -705305612, 1153652756 },
            { -357728804, -1819233322 },
            { -698499648, -1138208076 },
            { 1213686767, -1850571427 },
            { 386382445, -855748505 },
            { 1859976884, 553887414 },
            { 960793436, 996293980 },
            { 1001265731, 2048317869 },
            { 1253290621, -1754948969 },
            { 470729623, -1293296287 },
            { 1051155022, -369760990 },
            { 865679437, -1878764039 },
            { 927253046, -1039528932 },
            { 109552593, 1796682209 },
            { -2092529553, 1230323789 },
            { 691633666, -363689972 },
            { -2055888649, 1629293099 },
            { 621575320, -41440462 },
            { -2118132208, 1602646136 },
            { -1127699509, 1540934679 },
            { -685265909, -92759291 },
            { 552706886, -1100422738 },
            { 1835797460, -1021495308 },
            { -892259869, 642482233 },
            { -1623330855, -465682601 },
            { -1616524891, 1668858301 },
            { 789892804, 171931394 },
            { -1289478934, -1583967946 },
            { -892070738, -2099697608 },
            { -891243783, -1581843485 },
            { 889398893, -1157596551 },
            { -1625468793, 1397052267 },
            { 1293049486, 1975934948 },
            { 1369769822, 559147458 },
            { 586484018, 1079279582 },
            { 110115790, 593465182 },
            { 1490499512, 1523195708 },
            { 3552619, 2019042823 },
            { 1471284746, 73681876 },
            { 456448245, -1758372725 },
            { 110547964, 795236088 },
            { 1588977225, -1667224349 },
            { 918540912, -209869746 },
            { -471874147, 1686524871 },
            { 205978836, 1723747470 },
            { -1044400758, -129230242 },
            { -2073307447, -1331212963 },
            { 435230680, 2106561762 },
            { -864578046, 223891266 },
            { 1660607208, 935692442 },
            { 260214178, -1478445584 },
            { -1847536522, 198438816 },
            { -496055048, -967648160 },
            { -1792066367, 99588025 },
            { 562888306, -956706906 },
            { -427925529, -1429456799 },
            { 995306285, 1451568081 },
            { -378017204, -1117626326 },
            { 447918618, -148794216 },
            { 313836902, 1516985844 },
            { 1175970190, -796583652 },
            { 525244071, -148229307 },
            { -1021702157, -819720157 },
            { -402507101, 671706427 },
            { -1556671423, -1183726687 },
            { 61936445, -1614955425 },
            { 112903447, -1779180711 },
            { 1817873886, -1100168350 },
            { 1824679850, -132247350 },
            { -1628526499, -1863559151 },
            { 547302405, -119235651 },
            { 1840561315, 2114754781 },
            { -460592212, -1379835144 },
            { 3655341, -151838493 },
            { 1554697726, 418081930 },
            { -1883959124, 832133926 },
            { -481416622, 1524187186 },
            { -481416621, -41896755 },
            { -481416620, -1607980696 },
            { -1151126752, 1058261682 },
            { -1926458555, 794443127 }
        };

        //Languages phrases

        private readonly Dictionary<string, Dictionary<string, string>> _messages =
            new Dictionary<string, Dictionary<string, string>>
            {
                {
                    "FILE_NOT_EXISTS", new Dictionary<string, string>
                    {
                        { "en", "File does not exist" },
                        { "ru", "Файл не существует" },
                        { "nl", "Bestand bestaat niet." }
                    }
                },
                {
                    "FILE_BROKEN", new Dictionary<string, string>
                    {
                        { "en", "Something went wrong during pasting because of a error in the file." },
                        { "ru", "Файл поврежден, вставка невозможна" },
                        { "nl", "Er is iets misgegaan tijdens het plakken door een beschadigd bestand." }
                    }
                },
                {
                    "NO_ACCESS", new Dictionary<string, string>
                    {
                        { "en", "You don't have the permissions to use this command" },
                        { "ru", "У вас нет прав доступа к данной команде" },
                        { "nl", "U heeft geen toestemming/permissie om dit commando te gebruiken." }
                    }
                },
                {
                    "SYNTAX_PASTEBACK", new Dictionary<string, string>
                    {
                        {
                            "en", "Syntax: /pasteback <Target Filename> <options values>\n" +
                                  "height XX - Adjust the height\n" +
                                  "vending - Information and sellings in vending machine\n" +
                                  "stability <true/false> - Whether or not to disable stability\n" +
                                  "deployables <true/false> - Whether or not to copy deployables\n" +
                                  "auth <true/false> - Whether or not to copy lock and cupboard whitelists\n" +
                                  "position <x,y,z> - Override position\n" +
                                  "rotation <X> - Override rotation\n" +
                                  "dlc <true/false> - false to exclude DLC items and deployables\n" +
                                  "skins <0-4> - 0=no skins, 1=all, 2=no paid skins, 3=allow specified only, 4=block specified only"
                        },
                        {
                            "ru", "Синтаксис: /pasteback <Название Объекта> <опция значение>\n" +
                                  "height XX - Высота от земли\n" +
                                  "vending - Информация и товары в торговом автомате"
                        },
                        {
                            "nl", "Syntax: /pasteback <Bestandsnaam> <opties waarden>\n" +
                                  "height XX - Pas de hoogte aan \n" +
                                  "vending <true/false> - Informatie en inventaris van \"vending machines\" kopiëren\n" +
                                  "stability <true/false> - of de stabiliteit van het gebouw uitgezet moet worden\n" +
                                  "deployables <true/false> - of de \"deployables\" gekopiërd moeten worden\n" +
                                  "auth <true/false> - Of authorisatie op sloten en tool cupboards gekopiërd moet worden"
                        }
                    }
                },
                {
                    "SYNTAX_PASTE_OR_PASTEBACK", new Dictionary<string, string>
                    {
                        {
                            "en", "Syntax: /paste or /pasteback <Target Filename> <options values>\n" +
                                  "height XX - Adjust the height\n" +
                                  "autoheight true/false - sets best height, carefull of the steep\n" +
                                  "blockcollision XX - blocks the entire paste if something the new building collides with something\n" +
                                  "deployables true/false - false to remove deployables\n" +
                                  "inventories true/false - false to ignore inventories\n" +
                                  "vending - Information and sellings in vending machine\n" +
                                  "stability <true/false> - Whether or not to disable stability on the building\n" +
                                  "position <x,y,z> - Override position\n" +
                                  "rotation <X> - Override rotation\n" +
                                  "dlc <true/false> - false to exclude DLC items and deployables\n" +
                                  "skins <0-4> - 0=no skins, 1=all, 2=no paid skins, 3=allow specified only, 4=block specified only"
                        },
                        {
                            "ru", "Синтаксис: /paste or /pasteback <Название Объекта> <опция значение>\n" +
                                  "height XX - Высота от земли\n" +
                                  "autoheight true/false - автоматически подобрать высоту от земли\n" +
                                  "blockcollision XX - блокировать вставку, если что-то этому мешает\n" +
                                  "deployables true/false - false для удаления предметов\n" +
                                  "inventories true/false - false для игнорирования копирования инвентаря\n" +
                                  "vending - Информация и товары в торговом автомате"
                        },
                        {
                            "nl", "Syntax: /paste of /pasteback <Bestandsnaam> <opties waarden>\n" +
                                  "height XX - Pas de hoogte aan \n" +
                                  "autoheight true/false - probeert de optimale hoogte te vinden om gebouw te plaatsen. Werkt optimaal op vlakke grond.\n" +
                                  "vending true/false - Informatie en inventaris van \"vending machines\" kopiëren\n" +
                                  "stability <true/false> - of de stabiliteit van het gebouw uitgezet moet worden\n" +
                                  "deployables <true/false> - of de \"deployables\" gekopiërd moeten worden\n" +
                                  "auth <true/false> - Of authorisatie op sloten en tool cupboards gekopiërd moet worden"
                        }
                    }
                },
                {
                    "PASTEBACK_SUCCESS", new Dictionary<string, string>
                    {
                        { "en", "You've successfully placed back the structure" },
                        { "ru", "Постройка успешно вставлена на старое место" },
                        { "nl", "Het gebouw is succesvol teruggeplaatst." }
                    }
                },
                {
                    "PASTE_SUCCESS", new Dictionary<string, string>
                    {
                        { "en", "You've successfully pasted the structure" },
                        { "ru", "Постройка успешно вставлена" },
                        { "nl", "Het gebouw is succesvol geplaatst." }
                    }
                },
                {
                    "PASTE_FAILED", new Dictionary<string, string>
                    {
                        { "en", "There was a problem pasting \"{0}\", see logs for more information" },
                        { "ru", "Произошла ошибка при вставке \"{0}\", подробности смотрите в журналах" },
                        { "nl", "Er is een probleem opgetreden bij het plakken van \"{0}\", zie de logs voor meer informatie" }
                    }
                },
                {
                    "SYNTAX_COPY", new Dictionary<string, string>
                    {
                        {
                            "en", "Syntax: /copy <Target Filename> <options values>\n" +
                                  "radius XX (default 3) - The radius in which to search for the next object (performs this search from every other object)\n" +
                                  "method proximity/building (default proximity) - Building only copies objects which are part of the building, proximity copies everything (within the radius)\n" +
                                  "deployables true/false (saves deployables or not) - Whether to save deployables\n" +
                                  "inventories true/false (saves inventories or not) - Whether to save inventories of found objects with inventories."
                        },
                        {
                            "ru", "Синтаксис: /copy <Название Объекта> <опция значение>\n" +
                                  "radius XX (default 3)\n" +
                                  "method proximity/building (по умолчанию proximity)\n" +
                                  "deployables true/false (сохранять предметы или нет)\n" +
                                  "inventories true/false (сохранять инвентарь или нет)"
                        },
                        {
                            "nl", "Syntax: /copy <Bestandsnaam> <opties waarden>\n" +
                                  "radius XX (standaard 3) - De radius waarin copy paste naar het volgende object zoekt\n" +
                                  "method proximity/building (standaard proximity) - Building kopieërd alleen objecten die bij het gebouw horen, proximity kopieërd alles wat gevonden is\n" +
                                  "deployables true/false (saves deployables or not) - Of de data van gevonden \"deployables\" opgeslagen moet worden\n" +
                                  "inventories true/false (saves inventories or not) - Of inventarissen van objecten (kisten, tool cupboards, etc) opgeslagen moet worden"
                        }
                    }
                },
                {
                    "NO_ENTITY_RAY", new Dictionary<string, string>
                    {
                        { "en", "Couldn't ray something valid in front of you" },
                        { "ru", "Не удалось найти какой-либо объект перед вами" },
                        { "nl", "U kijkt niet naar een geschikt object om een kopie op te starten." }
                    }
                },
                {
                    "COPY_SUCCESS", new Dictionary<string, string>
                    {
                        { "en", "The structure was successfully copied as {0}" },
                        { "ru", "Постройка успешно скопирована под названием: {0}" },
                        { "nl", "Gebouw is succesvol gekopieërd" }
                    }
                },
                {
                    "NO_PASTED_STRUCTURE", new Dictionary<string, string>
                    {
                        { "en", "You must paste structure before undoing it" },
                        { "ru", "Вы должны вставить постройку перед тем, как отменить действие" },
                        {
                            "nl",
                            "U moet eerst een gebouw terugplaatsen alvorens deze ongedaan gemaakt kan worden (duhh)"
                        }
                    }
                },
                {
                    "UNDO_SUCCESS", new Dictionary<string, string>
                    {
                        { "en", "You've successfully undid what you pasted" },
                        { "ru", "Вы успешно снесли вставленную постройку" },
                        { "nl", "Laatse geplaatste gebouw is succesvol ongedaan gemaakt." }
                    }
                },
                {
                    "NOT_FOUND_PLAYER", new Dictionary<string, string>
                    {
                        { "en", "Couldn't find the player" },
                        { "ru", "Не удалось найти игрока" },
                        { "nl", "Speler niet gevonden." }
                    }
                },
                {
                    "SYNTAX_SKINSMODE", new Dictionary<string, string>
                    {
                        { "en", "Option {0} must be <0-4> 0=no skins, 1=all, 2=no paid skins, 3=allow specified only, 4=block specified only" },
                        { "ru", "Опция {0} должна быть <0-4> 0=без скинов, 1=все, 2=без платных скинов, 3=только разрешенные, 4=блокировать указанные" },
                        { "nl", "Optie {0} moet <0-4> zijn 0=geen skins, 1=alle, 2=geen betaalde skins, 3=alleen toegestane, 4=blokkeer opgegeven" }
                    }
                },
                {
                    "SYNTAX_BOOL", new Dictionary<string, string>
                    {
                        { "en", "Option {0} must be true/false" },
                        { "ru", "Опция {0} принимает значения true/false" },
                        { "nl", "Optie {0} moet true of false zijn" }
                    }
                },
                {
                    "SYNTAX_FLOAT", new Dictionary<string, string>
                    {
                        { "en", "Option {0} must be a decimal" },
                        { "ru", "Опция {0} принимает только числовые значения с точкой" },
                        { "nl", "Optie {0} moet een decimal zijn" }
                    }
                },
                {
                    "SYNTAX_HEIGHT", new Dictionary<string, string>
                    {
                        { "en", "Option height must be a number" },
                        { "ru", "Опция height принимает только числовые значения" },
                        { "nl", "De optie height accepteert alleen nummers" }
                    }
                },
                {
                    "SYNTAX_BLOCKCOLLISION", new Dictionary<string, string>
                    {
                        { "en", "Option blockcollision must be a number, 0 will deactivate the option" },
                        {
                            "ru",
                            "Опция blockcollision принимает только числовые значения, 0 позволяет отключить проверку"
                        },
                        { "nl", "Optie blockcollision accepteert alleen nummers, 0 schakelt deze functionaliteit uit" }
                    }
                },
                {
                    "SYNTAX_RADIUS", new Dictionary<string, string>
                    {
                        { "en", "Option radius must be a number" },
                        { "ru", "Опция radius принимает только числовые значения" },
                        { "nl", "Optie height accepteert alleen nummers" }
                    }
                },
                {
                    "BLOCKING_PASTE", new Dictionary<string, string>
                    {
                        { "en", "Something is blocking the paste" },
                        { "ru", "Что-то препятствует вставке" },
                        { "nl", "Iets blokkeert het plaatsen van dit gebouw" }
                    }
                },
                {
                    "AVAILABLE_STRUCTURES", new Dictionary<string, string>
                    {
                        { "ru", "<color=orange>Доступные постройки:</color>" },
                        { "en", "<color=orange>Available structures:</color>" },
                        { "nl", "Beschikbare bestanden om te plaatsen zijn:" }
                    }
                }
            };

        public class CopyData : LoopManager
        {
            public IPlayer Player;
            public BasePlayer BasePlayer;
            public Stack<Vector3> CheckFrom = new Stack<Vector3>();
            public HashSet<Vector3> ScannedPositions = new HashSet<Vector3>();
            public HashSet<BaseEntity> HouseList = new HashSet<BaseEntity>();
            public List<object> RawData = new List<object>();
            public Vector3 SourcePos;
            public Vector3 SourceRot;
            public Action Callback;

            public string Filename;
            public int CurrentLayer;
            public float RotCor;
            public float Range;
            public bool SaveTree;
            public bool SaveShare;
            public CopyMechanics CopyMechanics;
            public bool EachToEach;
            public uint BuildingId = 0;

#if DEBUG
            public Stopwatch Sw = new Stopwatch();
#endif
        }

        public class PasteData : LoopManager
        {
            public ICollection<Dictionary<string, object>> Entities;
            public List<BaseEntity> PastedEntities = new List<BaseEntity>();
            public string Filename;

            public Dictionary<ulong, Dictionary<string, object>> EntityLookup =
                new Dictionary<ulong, Dictionary<string, object>>();

            public Dictionary<PlayerBoat, PlayerBoatData> playerBoats = new();
            public Dictionary<ulong, Item> ItemsWithSubEntity = new Dictionary<ulong, Item>();
            public List<Action> FinalProcessingActions = new List<Action>();
            public IPlayer Player;
            public BasePlayer BasePlayer;
            public Dictionary<Elevator, LegacyElevatorRestoreState> LegacyElevatorRestoreStates;
            public List<StabilityEntity> StabilityEntities = new List<StabilityEntity>();
            public List<IndustrialStorageAdaptor> industrialStorageAdaptors = new List<IndustrialStorageAdaptor>();
            public List<ConnectedSpeaker> ConnectedSpeakers = new List<ConnectedSpeaker>();
            public List<IOEntity> checkPosition;
            public Quaternion QuaternionRotation;
            public Action CallbackFinished;
            public Action<BaseEntity> CallbackSpawned;

            public bool Auth;
            public Vector3 StartPos;
            public float HeightAdj;
            public bool Stability;
            public bool IsItemReplace;
            public bool Ownership;
            public bool CheckPlaced = true;
            public bool EnableSaving = true;
            public bool Dlc = true;
            public EmbeddedSkinsMode SkinsMode = EmbeddedSkinsMode.AllSkins;
            public EmbeddedPasteErrorMode PasteErrorMode = EmbeddedPasteErrorMode.Stop;

            public bool Cancelled = false;

            public uint BuildingId = 0;
            public int CupboardCount;
            public List<Dictionary<string, object>> DelayedCupboardsData;
            public bool ReplayingDelayedCupboards;

            public VersionNumber Version { get; set; }

#if DEBUG
            public Stopwatch Sw = new Stopwatch();
#endif
        }

        public class UndoData : LoopManager
        {
            public List<BaseEntity> EntitiesToUndo;
            public IPlayer Player;
            public string Filename;
        }

        public class LoopManager
        {
            public LoopMode ExecutionMode = LoopMode.TimedDelay;

            public void StartLoop(IEnumerator iEnumerator)
            {
                if (ExecutionMode == LoopMode.Instant)
                {
                    while (iEnumerator.MoveNext()) { }
                }
                else
                {
                    ServerMgr.Instance.StartCoroutine(iEnumerator);
                }
            }

            public bool TryGetBatchYield(float batchWait, out object batchYield)
            {
                if (ExecutionMode == LoopMode.TimedDelay)
                {
                    batchYield = CoroutineEx.waitForSeconds(batchWait);
                    return true;
                }

                if (ExecutionMode == LoopMode.PerFrame)
                {
                    batchYield = null;
                    return true;
                }

                batchYield = null;
                return false;
            }
        }

        public class PlayerBoatData
        {
            public List<BoatBuildingBlock> blocks = new();
            public List<BaseEntity> deployables = new();
        }

        public class LegacyElevatorRestoreState
        {
            public int Floor;
            public bool IsTop;
        }

        public struct OriginalTransforms
        {
            public Vector3 position;
            public Quaternion rotation;
            public Vector3 localScale;
            public Vector3 diff;

            public OriginalTransforms(Transform transform, Vector3 localDiff)
            {
                position = transform.position;
                rotation = transform.rotation;
                localScale = transform.localScale;
                diff = transform.InverseTransformDirection(localDiff);
            }
        }

        private VersionNumber ParseVersionNumber(string versionString)
        {
            string[] array = versionString.Split(new char[1] { '.' }, StringSplitOptions.RemoveEmptyEntries);
            int major = int.Parse(array[0]);
            int minor = int.Parse(array[1]);
            int patch = int.Parse(array[2]);
            return new VersionNumber(major, minor, patch);
        }
    
    }
}


