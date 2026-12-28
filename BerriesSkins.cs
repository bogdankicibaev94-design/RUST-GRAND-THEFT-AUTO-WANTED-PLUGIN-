// Reference: Rust.Workshop
using System;
using System.Collections.Generic;
using System.Linq;
using Oxide.Core;
using Oxide.Game.Rust.Cui;
using Rust.Workshop;
using UnityEngine;
namespace Oxide.Plugins
{
    [Info("BerriesSkins", "HyperX", "6.1.1")]
    public class BerriesSkins : RustPlugin
    {
        private const ulong OwnerUserId = 76561199705997204UL;
        private const string SkinUI = "Berries_Skins_UI";
        private class SkinEntry { public ulong SkinId; public string Title, Source, Author, Created, Stats; public SkinEntry(ulong id, string t, string src = "Мастерская Steam", string auth = "Сообщество", string cr = "Неизвестно", string st = "") { SkinId = id; Title = t; Source = src; Author = auth; Created = cr; Stats = st; } }
        private Dictionary<string, List<SkinEntry>> _db = new Dictionary<string, List<SkinEntry>>();
        private readonly Dictionary<string, HashSet<ulong>> _seenIds = new Dictionary<string, HashSet<ulong>>();
        private Dictionary<ulong, int> _leftPage = new Dictionary<ulong, int>();
        private int _bootCount = 0;
        private Dictionary<int, List<string>> _cats = new Dictionary<int, List<string>>();
        private Dictionary<ulong, int> _selCat = new Dictionary<ulong, int>(), _selPage = new Dictionary<ulong, int>();
        private Dictionary<ulong, string> _selItem = new Dictionary<ulong, string>(), _search = new Dictionary<ulong, string>();
        private Dictionary<ulong, SkinEntry> _selInfo = new Dictionary<ulong, SkinEntry>();
        private void AddW(string sn, ulong id, string name, string src = "Мастерская Steam", string auth = "Сообщество", string cr = "Официальный каталог", string st = "Одобрен Facepunch")
        {
            if (string.IsNullOrEmpty(sn)) return;
            if (!_db.ContainsKey(sn) || _db[sn] == null || !_seenIds.ContainsKey(sn))
            {
                _db[sn] = new List<SkinEntry> { new SkinEntry(0, "СТАНДАРТ", "Базовая игра Rust", "Facepunch Studios", "2013", "Стандартная модель") };
                _seenIds[sn] = new HashSet<ulong> { 0 };
            }
            if (id != 0 && _seenIds[sn].Add(id))
            {
                string safeName = string.IsNullOrWhiteSpace(name) ? ("WORKSHOP #" + id) : name.Replace("<", "‹").Replace(">", "›");
                _db[sn].Add(new SkinEntry(id, safeName, src, auth, cr, st));
                _bootCount++;
            }
        }
        private void OnServerInitialized()
        {
            _cats[0] = new List<string>();
            _cats[1] = new List<string> { "rifle.ak", "rifle.lr300", "smg.mp5", "smg.thompson", "smg.2", "rifle.l96", "rifle.bolt", "rifle.semiauto", "pistol.semiauto", "pistol.m92", "pistol.prototype17", "pistol.python", "shotgun.pump", "shotgun.spas12", "rocket.launcher", "bow.hunting", "crossbow" };
            _cats[2] = new List<string> { "metal.facemask", "metal.plate.torso", "roadsign.jacket", "roadsign.kilt", "coffeecan.helmet", "hoodie", "pants", "shoes.boots", "hazmatsuit", "largebackpack", "smallbackpack" };
            _cats[3] = new List<string> { "door.hinged.metal", "door.double.hinged.metal", "door.hinged.toptier", "door.double.hinged.toptier", "wall.frame.garagedoor", "box.wooden.large", "box.wooden", "sleepingbag", "furnace", "vending.machine" };
            _cats[4] = new List<string> { "hammer", "hatchet", "pickaxe", "icepick.salvaged", "axe.salvaged", "explosive.satchel", "grenade.f1", "rock" };
            foreach (var c in _cats.Values) foreach (var sn in c) AddW(sn, 0, "СТАНДАРТ");
            if (ItemSkinDirectory.Instance != null && ItemSkinDirectory.Instance.skins != null)
            {
                foreach (var sk in ItemSkinDirectory.Instance.skins)
                {
                    var def = ItemManager.FindItemDefinition(sk.itemid);
                    if (def == null || !_db.ContainsKey(def.shortname)) continue;
                    ulong wId = sk.invItem != null && sk.invItem.workshopID != 0 ? sk.invItem.workshopID : (ulong)sk.id;
                    if (wId != 0) AddW(def.shortname, wId, string.IsNullOrEmpty(sk.invItem?.displayName?.english) ? $"СКИН #{wId}" : sk.invItem.displayName.english, "Торговая площадка Steam");
                }
            }
            if (Approved.All != null)
            {
                foreach (var kv in Approved.All)
                {
                    var app = kv.Value;
                    if (app == null || string.IsNullOrEmpty(app.Skinnable?.ItemName)) continue;
                    if (_db.ContainsKey(app.Skinnable.ItemName) && app.WorkshopdId != 0) AddW(app.Skinnable.ItemName, app.WorkshopdId, string.IsNullOrEmpty(app.Name) ? $"WORKSHOP #{app.WorkshopdId}" : app.Name, "Торговая площадка Steam");
                }
            }
            LoadSavedSkins();
            LoadFavs();
// Периодическое сохранение отключено; сохранение выполняется при Unload().
            Puts($"[BerriesSkins v6] Загружено {_bootCount} записей. Автоматический сетевой сканер отключён.");
        }

        private void LoadSavedSkins()
        {
            try
            {
                var d = Interface.Oxide.DataFileSystem.ReadObject<Dictionary<string, List<SkinEntry>>>("BerriesSkins_Workshop");
                if (d == null) return;
                foreach (var kv in d)
                {
                    if (kv.Value == null) continue;
                    foreach (var sk in kv.Value)
                    {
                        if (sk == null || sk.SkinId == 0) continue;
                        AddW(kv.Key, sk.SkinId, sk.Title, sk.Source, sk.Author, sk.Created, sk.Stats);
                    }
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[BerriesSkins] Ошибка чтения BerriesSkins_Workshop.json: " + ex.Message);
            }
        }
        private static long StatNum(string s, string key)
        {
            if (string.IsNullOrEmpty(s)) return -1;
            var m = System.Text.RegularExpressions.Regex.Match(s, key + @"\s*:\s*(\d+)");
            return m.Success ? long.Parse(m.Groups[1].Value) : -1;
        }
        private List<string> _recentFinds = new List<string>();
        private void Unload()
{
// Каталог принадлежит отдельной программе; плагин его не перезаписывает.
    SaveFavs();

    foreach (var p in BasePlayer.activePlayerList)
        CuiHelper.DestroyUi(p, SkinUI);
}
        [ChatCommand("skin")] private void CmdSkin(BasePlayer p, string c, string[] a) { if (p == null) return; if (a.Length > 0) { _search[p.userID] = string.Join(" ", a); _selPage[p.userID] = 0; } OpenSkins(p); }
        [ChatCommand("skins")] private void CmdSkins(BasePlayer p, string c, string[] a) => CmdSkin(p, c, a);
        [ChatCommand("addskin")]
        private void CmdAddSkin(BasePlayer p, string c, string[] a)
        {
            if (p == null) return;
            if (p.userID != OwnerUserId)
            {
                SendReply(p, "<color=#FF2A42>[Berries Skins]</color> Добавлять новые скины в общий каталог может только владелец сервера.");
                return;
            }
            if (a.Length == 0 || !ulong.TryParse(a[0], out ulong id)) return;
            var act = p.GetActiveItem(); if (act == null) return;
            string title = a.Length > 1 ? string.Join(" ", a.Skip(1)) : $"WORKSHOP #{id}";
            AddW(act.info.shortname, id, title, "Добавлен вручную");
            act.skin = id; act.MarkDirty(); p.inventory.SendSnapshot();
        }
        private void OpenSkins(BasePlayer p)
        {
            var act = p.GetActiveItem();
            if (act != null && _db.ContainsKey(act.info.shortname)) { _selItem[p.userID] = act.info.shortname; _selCat[p.userID] = 0; _selPage[p.userID] = 0; }
            else if (!_selCat.ContainsKey(p.userID)) { _selCat[p.userID] = 1; _selItem[p.userID] = "rifle.ak"; _selPage[p.userID] = 0; }
            DrawSkins(p);
        }
        
        
        private class FavEntry { public string Shortname, Title; public ulong SkinId; }
        private Dictionary<ulong, List<FavEntry>> _favs = new Dictionary<ulong, List<FavEntry>>();
        private HashSet<ulong> _cfgOpen = new HashSet<ulong>();
        private Dictionary<ulong, int> _fSizeMode = new Dictionary<ulong, int>(), _fTopMode = new Dictionary<ulong, int>(), _fNameMode = new Dictionary<ulong, int>();
        private void SaveFavs() => Interface.Oxide.DataFileSystem.WriteObject("BerriesSkins_Favs", _favs);
        private void LoadFavs() { var d = Interface.Oxide.DataFileSystem.ReadObject<Dictionary<ulong, List<FavEntry>>>("BerriesSkins_Favs"); if (d != null) _favs = d; }
        [ConsoleCommand("bskin.cfg")] private void CmdCfg(ConsoleSystem.Arg arg) { var p = arg.Player(); if (p != null) { if (_cfgOpen.Contains(p.userID)) _cfgOpen.Remove(p.userID); else _cfgOpen.Add(p.userID); Effect.server.Run("assets/bundled/prefabs/fx/notice/loot.drag.grab.fx.prefab", p.transform.position); DrawSkins(p); } }
        [ConsoleCommand("bskin.fav")]
        private void CmdFav(ConsoleSystem.Arg arg)
        {
            var p = arg.Player(); if (p == null) return;
            string sn = _selItem.ContainsKey(p.userID) ? _selItem[p.userID] : "rifle.ak";
            var sk = _selInfo.ContainsKey(p.userID) ? _selInfo[p.userID] : (_db.ContainsKey(sn) ? _db[sn][0] : null);
            if (sk == null || sk.SkinId == 0) return;
            if (!_favs.ContainsKey(p.userID)) _favs[p.userID] = new List<FavEntry>();
            var ex = _favs[p.userID].FirstOrDefault(x => x.SkinId == sk.SkinId && x.Shortname == sn);
            if (ex != null) _favs[p.userID].Remove(ex);
            else _favs[p.userID].Add(new FavEntry { Shortname = sn, SkinId = sk.SkinId, Title = sk.Title });
            SaveFavs();
            Effect.server.Run("assets/locks/keypad/effects/lock.code.updated.prefab", p.transform.position);
            DrawSkins(p);
        }
        [ConsoleCommand("bskin.goto")] private void CmdGoto(ConsoleSystem.Arg arg) { var p = arg.Player(); if (p != null && arg.Args != null && arg.Args.Length != 0 && int.TryParse(arg.Args[0], out int pg) && pg >= 1) { _selPage[p.userID] = pg - 1; DrawSkins(p); } }
        [ConsoleCommand("bskin.flt")]
        private void CmdFlt(ConsoleSystem.Arg arg)
        {
            var p = arg.Player(); if (p == null || arg.Args == null || arg.Args.Length == 0) return;
            int m = int.Parse(arg.Args[0]);
            if (m == 0) _fSizeMode[p.userID] = (_fSizeMode.ContainsKey(p.userID) ? _fSizeMode[p.userID] : 0) == 0 ? 1 : 0;
            else if (m == 1) _fTopMode[p.userID] = (_fTopMode.ContainsKey(p.userID) ? _fTopMode[p.userID] : 0) == 0 ? 1 : 0;
            else if (m == 2) _fNameMode[p.userID] = (_fNameMode.ContainsKey(p.userID) ? _fNameMode[p.userID] : 0) == 0 ? 1 : 0;
            _selPage[p.userID] = 0; Effect.server.Run("assets/locks/keypad/effects/lock.code.updated.prefab", p.transform.position); DrawSkins(p);
        }
        private void DrawSkins(BasePlayer p)
        {
            CuiHelper.DestroyUi(p, SkinUI);
            int cat = Mathf.Clamp(_selCat.ContainsKey(p.userID) ? _selCat[p.userID] : 1, 0, 5);
            int page = _selPage.ContainsKey(p.userID) ? _selPage[p.userID] : 0;
            int fSz = _fSizeMode.ContainsKey(p.userID) ? _fSizeMode[p.userID] : 0;
            int fTp = _fTopMode.ContainsKey(p.userID) ? _fTopMode[p.userID] : 0;
            int fNm = _fNameMode.ContainsKey(p.userID) ? _fNameMode[p.userID] : 0;
            string q = _search.ContainsKey(p.userID) ? _search[p.userID] : "";
            var invItems = new List<string>();
            if (p.inventory.containerBelt != null) foreach (var it in p.inventory.containerBelt.itemList) if (_db.ContainsKey(it.info.shortname) && !invItems.Contains(it.info.shortname)) invItems.Add(it.info.shortname);
            if (p.inventory.containerWear != null) foreach (var it in p.inventory.containerWear.itemList) if (_db.ContainsKey(it.info.shortname) && !invItems.Contains(it.info.shortname)) invItems.Add(it.info.shortname);
            if (p.inventory.containerMain != null) foreach (var it in p.inventory.containerMain.itemList) if (_db.ContainsKey(it.info.shortname) && !invItems.Contains(it.info.shortname)) invItems.Add(it.info.shortname);
            var userFavs = _favs.ContainsKey(p.userID) ? _favs[p.userID] : new List<FavEntry>();
            var favItems = userFavs.Select(x => x.Shortname).Distinct().ToList();
            var itemList = cat == 5 ? (favItems.Count != 0 ? favItems : _cats[1]) : (cat == 0 ? (invItems.Count != 0 ? invItems : _cats[1]) : _cats[cat]);
            if (itemList == null || itemList.Count == 0)
                itemList = _db.Keys.Take(1).ToList();
            if (itemList.Count == 0) return;
            string curShort = (_selItem.ContainsKey(p.userID) && itemList.Contains(_selItem[p.userID])) ? _selItem[p.userID] : itemList[0];
            _selItem[p.userID] = curShort;
            List<SkinEntry> skins;
            if (cat == 5)
            {
                var fForItem = userFavs.Where(x => x.Shortname == curShort).Select(x => new SkinEntry(x.SkinId, x.Title, "Избранное игрока", "Сохранено вами", "Избранное", "Быстрый доступ")).ToList();
                skins = string.IsNullOrEmpty(q) ? fForItem : fForItem.Where(x => x.Title.ToLower().Contains(q.ToLower()) || x.SkinId.ToString().Contains(q)).ToList();
                if (skins.Count == 0) skins.Add(new SkinEntry(0, "В ИЗБРАННОМ ПУСТО"));
            }
            else
            {
                var allSkins = _db.ContainsKey(curShort) ? _db[curShort] : new List<SkinEntry> { new SkinEntry(0, "СТАНДАРТ") };
                skins = string.IsNullOrEmpty(q) ? allSkins.ToList() : allSkins.Where(x => x.Title.ToLower().Contains(q.ToLower()) || x.SkinId.ToString().Contains(q)).ToList();
                if (fSz == 1) skins = skins.Where(x => x.SkinId == 0 || x.Source.Contains("Торговая") || (StatNum(x.Stats, "Размер") >= 0 ? StatNum(x.Stats, "Размер") >= 800 : StatNum(x.Stats, "Подписчиков") > 0)).ToList();
                if (fTp == 1) skins = skins.Where(x => x.SkinId == 0 || x.Source.Contains("Торговая") || StatNum(x.Stats, "Подписчиков") > 0).ToList();
                if (fNm == 1) skins = skins.Where(x => x.SkinId == 0 || (x.Title.Length >= 4 && !x.Title.ToLower().Contains("test") && !x.Title.ToLower().Contains("my "))).ToList();
                if (skins.Count == 0) skins.Add(new SkinEntry(0, "НИЧЕГО НЕ НАЙДЕНО"));
            }
            int perPage = 12, maxPages = Mathf.Max(1, Mathf.CeilToInt(skins.Count / (float)perPage));
            page = Mathf.Clamp(page, 0, maxPages - 1); _selPage[p.userID] = page;
            var ui = new CuiElementContainer();
            ui.Add(new CuiPanel { Image = { Color = "0.04 0.04 0.06 0.96", FadeIn = 0.20f }, RectTransform = { AnchorMin = "0.06 0.06", AnchorMax = "0.94 0.94" }, CursorEnabled = true }, "Overlay", SkinUI);
            ui.Add(new CuiPanel { Image = { Color = "0.88 0.11 0.20 1", FadeIn = 0.20f }, RectTransform = { AnchorMin = "0 0.92", AnchorMax = "1 1" } }, SkinUI);
            ui.Add(new CuiLabel { Text = { Text = $"BERRIES SKINBOX PRO • {_bootCount} РЕАЛЬНЫХ СКИНОВ RUST • ИЗБРАННЫХ: {userFavs.Count}", FontSize = 13, Align = TextAnchor.MiddleLeft, Color = "1 1 1 1" }, RectTransform = { AnchorMin = "0.03 0.92", AnchorMax = "0.80 1" } }, SkinUI);
            ui.Add(new CuiButton { Button = { Command = "bskin.cfg", Color = _cfgOpen.Contains(p.userID) ? "0.16 0.68 0.35 1" : "0.14 0.15 0.20 1" }, RectTransform = { AnchorMin = "0.81 0.93", AnchorMax = "0.93 0.99" }, Text = { Text = "⚙ НАСТРОЙКИ", FontSize = 10, Align = TextAnchor.MiddleCenter } }, SkinUI);
            ui.Add(new CuiButton { Button = { Close = SkinUI, Color = "0.12 0.12 0.15 1" }, RectTransform = { AnchorMin = "0.94 0.93", AnchorMax = "0.99 0.99" }, Text = { Text = "X", FontSize = 14, Align = TextAnchor.MiddleCenter } }, SkinUI);
            string[] cNames = { "МОЙ ИНВЕНТАРЬ", "ОРУЖИЕ", "БРОНЯ И РЮКЗАКИ", "ДВЕРИ И ЯЩИКИ", "ИНСТРУМЕНТЫ", "★ ИЗБРАННОЕ" };
            for (int i = 0; i != 6; i++) { float x0 = 0.02f + i * 0.161f; ui.Add(new CuiButton { Button = { Command = $"bskin.cat {i}", Color = i == cat ? (i == 5 ? "0.92 0.62 0.10 1" : "0.88 0.11 0.20 1") : "0.13 0.14 0.18 1" }, RectTransform = { AnchorMin = $"{x0} 0.84", AnchorMax = $"{x0 + 0.155f} 0.90" }, Text = { Text = cNames[i], FontSize = 10, Align = TextAnchor.MiddleCenter } }, SkinUI); }
            ui.Add(new CuiPanel { Image = { Color = "0.07 0.07 0.10 0.95" }, RectTransform = { AnchorMin = "0.02 0.12", AnchorMax = "0.23 0.82" } }, SkinUI, SkinUI + "_L");
            int leftPg = _leftPage.ContainsKey(p.userID) ? Mathf.Max(0, _leftPage[p.userID]) : 0;
            int maxLeftPg = Mathf.Max(1, Mathf.CeilToInt(itemList.Count / 12f));
            if (leftPg >= maxLeftPg) leftPg = maxLeftPg - 1;
            _leftPage[p.userID] = leftPg;
            int leftStart = leftPg * 12;
            int maxLeft = Mathf.Min(Mathf.Max(0, itemList.Count - leftStart), 12);
            for (int i = 0; i != maxLeft; i++) { string sn = itemList[leftStart + i]; var def = ItemManager.FindItemDefinition(sn); float y1 = 0.88f - i * 0.065f; string btnId = SkinUI + "_li" + i; ui.Add(new CuiButton { Button = { Command = $"bskin.item {sn}", Color = sn == curShort ? "0.88 0.11 0.20 0.95" : "0.12 0.13 0.17 0.9" }, RectTransform = { AnchorMin = $"0.04 {y1 - 0.058f}", AnchorMax = $"0.96 {y1}" }, Text = { Text = "" } }, SkinUI + "_L", btnId); if (def != null) ui.Add(new CuiElement { Parent = btnId, Components = { new CuiImageComponent { ItemId = def.itemid }, new CuiRectTransformComponent { AnchorMin = "0.04 0.10", AnchorMax = "0.18 0.90" } } }); ui.Add(new CuiLabel { Text = { Text = def != null ? def.displayName.english.ToUpper() : sn, FontSize = 9, Align = TextAnchor.MiddleLeft, Color = "1 1 1 1" }, RectTransform = { AnchorMin = "0.22 0.05", AnchorMax = "0.96 0.95" } }, btnId); }
            if (maxLeftPg > 1)
            {
                ui.Add(new CuiButton { Button = { Command = "bskin.lspage -1", Color = "0.13 0.14 0.18 1" }, RectTransform = { AnchorMin = "0.06 0.01", AnchorMax = "0.28 0.065" }, Text = { Text = "<", FontSize = 11, Align = TextAnchor.MiddleCenter } }, SkinUI + "_L");
                ui.Add(new CuiLabel { Text = { Text = $"СПИСОК {leftPg + 1}/{maxLeftPg}", FontSize = 9, Align = TextAnchor.MiddleCenter }, RectTransform = { AnchorMin = "0.3 0.01", AnchorMax = "0.7 0.065" } }, SkinUI + "_L");
                ui.Add(new CuiButton { Button = { Command = "bskin.lspage 1", Color = "0.13 0.14 0.18 1" }, RectTransform = { AnchorMin = "0.72 0.01", AnchorMax = "0.94 0.065" }, Text = { Text = ">", FontSize = 11, Align = TextAnchor.MiddleCenter } }, SkinUI + "_L");
            }
            ui.Add(new CuiLabel { Text = { Text = "ПОИСК:", FontSize = 11, Align = TextAnchor.MiddleLeft, Color = "0.95 0.25 0.35 1" }, RectTransform = { AnchorMin = "0.25 0.77", AnchorMax = "0.31 0.82" } }, SkinUI);
            ui.Add(new CuiPanel { Image = { Color = "0.12 0.13 0.18 1" }, RectTransform = { AnchorMin = "0.31 0.77", AnchorMax = "0.68 0.82" } }, SkinUI, SkinUI + "_SBox");
            ui.Add(new CuiElement { Parent = SkinUI + "_SBox", Components = { new CuiInputFieldComponent { Text = q, FontSize = 12, Align = TextAnchor.MiddleLeft, Command = "bskin.search", Color = "1 1 1 1", NeedsKeyboard = true }, new CuiRectTransformComponent { AnchorMin = "0.02 0.05", AnchorMax = "0.98 0.95" } } });
            ui.Add(new CuiButton { Button = { Command = "bskin.clear", Color = "0.88 0.11 0.20 0.95" }, RectTransform = { AnchorMin = "0.69 0.77", AnchorMax = "0.76 0.82" }, Text = { Text = "СБРОС", FontSize = 10, Align = TextAnchor.MiddleCenter } }, SkinUI);
            var curDef = ItemManager.FindItemDefinition(curShort);
            int start = page * perPage;
            for (int i = 0; i != perPage; i++) { int idx = start + i; if (!(idx < skins.Count)) break; var sk = skins[idx]; int col = i % 4, row = i / 4; float x0 = 0.25f + col * 0.128f, y1 = 0.75f - row * 0.21f; string card = SkinUI + "_sk" + idx; ui.Add(new CuiButton { Button = { Command = $"bskin.apply {sk.SkinId}", Color = "0.11 0.12 0.16 0.95", FadeIn = 0.18f }, RectTransform = { AnchorMin = $"{x0} {y1 - 0.195f}", AnchorMax = $"{x0 + 0.122f} {y1}" }, Text = { Text = "" } }, SkinUI, card); if (curDef != null) ui.Add(new CuiElement { Parent = card, Components = { new CuiImageComponent { ItemId = curDef.itemid, SkinId = sk.SkinId, FadeIn = 0.22f }, new CuiRectTransformComponent { AnchorMin = "0.18 0.26", AnchorMax = "0.82 0.92" } } }); ui.Add(new CuiLabel { Text = { Text = sk.Title, FontSize = 9, Align = TextAnchor.MiddleCenter, Color = "0.95 0.95 0.98 1" }, RectTransform = { AnchorMin = "0.04 0.03", AnchorMax = "0.96 0.24" } }, card); }
            var infoSk = _selInfo.ContainsKey(p.userID) ? _selInfo[p.userID] : skins[0];
            if (infoSk == null || !skins.Any(x => x.SkinId == infoSk.SkinId))
                infoSk = skins[0];
            _selInfo[p.userID] = infoSk;
            bool isFav = userFavs.Any(x => x.SkinId == infoSk.SkinId && x.Shortname == curShort);
            ui.Add(new CuiPanel { Image = { Color = "0.08 0.09 0.13 0.98", FadeIn = 0.20f }, RectTransform = { AnchorMin = "0.77 0.12", AnchorMax = "0.98 0.82" } }, SkinUI, SkinUI + "_Info");
            ui.Add(new CuiLabel { Text = { Text = "ДОСЬЕ СКИНА", FontSize = 13, Align = TextAnchor.MiddleCenter, Color = "0.95 0.25 0.35 1" }, RectTransform = { AnchorMin = "0.05 0.90", AnchorMax = "0.95 0.98" } }, SkinUI + "_Info");
            if (curDef != null) ui.Add(new CuiElement { Parent = SkinUI + "_Info", Components = { new CuiImageComponent { ItemId = curDef.itemid, SkinId = infoSk.SkinId }, new CuiRectTransformComponent { AnchorMin = "0.24 0.62", AnchorMax = "0.76 0.89" } } });
            ui.Add(new CuiButton { Button = { Command = "bskin.fav", Color = isFav ? "0.16 0.68 0.35 1" : "0.92 0.58 0.10 1" }, RectTransform = { AnchorMin = "0.08 0.53", AnchorMax = "0.92 0.60" }, Text = { Text = isFav ? "✓ В ИЗБРАННОМ (УБРАТЬ)" : "★ ДОБАВИТЬ В ИЗБРАННОЕ", FontSize = 9, Align = TextAnchor.MiddleCenter } }, SkinUI + "_Info");
            string dossier = "<b>Название:</b>\n" + infoSk.Title + "\n\n<b>Источник:</b>\n" + infoSk.Source + "\n\n<b>Workshop ID:</b>\n#" + infoSk.SkinId + "\n\n<b>Создатель:</b>\n" + infoSk.Author + "\n\n<b>Статистика:</b>\n" + infoSk.Stats;
            ui.Add(new CuiLabel { Text = { Text = dossier, FontSize = 10, Align = TextAnchor.UpperLeft, Color = "0.92 0.94 0.98 1" }, RectTransform = { AnchorMin = "0.07 0.03", AnchorMax = "0.93 0.51" } }, SkinUI + "_Info");
            ui.Add(new CuiButton { Button = { Command = $"bskin.page {Mathf.Max(0, page - 1)}", Color = "0.88 0.11 0.20 0.85" }, RectTransform = { AnchorMin = "0.25 0.03", AnchorMax = "0.36 0.09" }, Text = { Text = "< НАЗАД", FontSize = 11, Align = TextAnchor.MiddleCenter } }, SkinUI);
            ui.Add(new CuiLabel { Text = { Text = $"СТР. {page + 1}/{maxPages} ({skins.Count})", FontSize = 10, Align = TextAnchor.MiddleCenter }, RectTransform = { AnchorMin = "0.365 0.03", AnchorMax = "0.505 0.09" } }, SkinUI);
            ui.Add(new CuiLabel { Text = { Text = "СТР №:", FontSize = 10, Align = TextAnchor.MiddleRight, Color = "0.95 0.25 0.35 1" }, RectTransform = { AnchorMin = "0.505 0.03", AnchorMax = "0.565 0.09" } }, SkinUI);
            ui.Add(new CuiPanel { Image = { Color = "0.12 0.13 0.18 1" }, RectTransform = { AnchorMin = "0.57 0.035", AnchorMax = "0.635 0.085" } }, SkinUI, SkinUI + "_GBox");
            ui.Add(new CuiElement { Parent = SkinUI + "_GBox", Components = { new CuiInputFieldComponent { Command = "bskin.goto", FontSize = 11, Align = TextAnchor.MiddleCenter, Text = $"{page + 1}", Color = "1 1 1 1", CharsLimit = 4, NeedsKeyboard = true }, new CuiRectTransformComponent { AnchorMin = "0 0", AnchorMax = "1 1" } } });
            ui.Add(new CuiButton { Button = { Command = $"bskin.page {Mathf.Min(maxPages - 1, page + 1)}", Color = "0.88 0.11 0.20 0.85" }, RectTransform = { AnchorMin = "0.645 0.03", AnchorMax = "0.76 0.09" }, Text = { Text = "ВПЕРЁД >", FontSize = 11, Align = TextAnchor.MiddleCenter } }, SkinUI);
            if (_cfgOpen.Contains(p.userID))
            {
                ui.Add(new CuiPanel { Image = { Color = "0.03 0.03 0.05 0.98", FadeIn = 0.20f }, RectTransform = { AnchorMin = "0.28 0.25", AnchorMax = "0.72 0.75" } }, SkinUI, SkinUI + "_Cfg");
                ui.Add(new CuiPanel { Image = { Color = "0.88 0.11 0.20 1", FadeIn = 0.20f }, RectTransform = { AnchorMin = "0 0.86", AnchorMax = "1 1" } }, SkinUI + "_Cfg");
                ui.Add(new CuiLabel { Text = { Text = "⚙ НАСТРОЙКИ ФИЛЬТРАЦИИ СКИНОВ", FontSize = 13, Align = TextAnchor.MiddleLeft, Color = "1 1 1 1" }, RectTransform = { AnchorMin = "0.05 0.86", AnchorMax = "0.88 1" } }, SkinUI + "_Cfg");
                ui.Add(new CuiButton { Button = { Command = "bskin.cfg", Color = "0.12 0.12 0.15 1" }, RectTransform = { AnchorMin = "0.90 0.88", AnchorMax = "0.98 0.98" }, Text = { Text = "X", FontSize = 13, Align = TextAnchor.MiddleCenter } }, SkinUI + "_Cfg");
                ui.Add(new CuiButton { Button = { Command = "bskin.flt 0", Color = fSz == 1 ? "0.16 0.68 0.35 1" : "0.14 0.15 0.20 1" }, RectTransform = { AnchorMin = "0.08 0.64", AnchorMax = "0.92 0.78" }, Text = { Text = fSz == 1 ? "✓ ОТСЕИВАТЬ ОДНОТОННЫЕ ЗАЛИВКИ (< 800 КБ)" : "ОТСЕИВАТЬ ОДНОТОННЫЕ ЗАЛИВКИ (< 800 КБ)", FontSize = 11, Align = TextAnchor.MiddleCenter } }, SkinUI + "_Cfg");
                ui.Add(new CuiButton { Button = { Command = "bskin.flt 1", Color = fTp == 1 ? "0.16 0.68 0.35 1" : "0.14 0.15 0.20 1" }, RectTransform = { AnchorMin = "0.08 0.44", AnchorMax = "0.92 0.58" }, Text = { Text = fTp == 1 ? "✓ ТОЛЬКО СКИНЫ С ПОДПИСЧИКАМИ В STEAM" : "ТОЛЬКО СКИНЫ С ПОДПИСЧИКАМИ В STEAM", FontSize = 11, Align = TextAnchor.MiddleCenter } }, SkinUI + "_Cfg");
                ui.Add(new CuiButton { Button = { Command = "bskin.flt 2", Color = fNm == 1 ? "0.16 0.68 0.35 1" : "0.14 0.15 0.20 1" }, RectTransform = { AnchorMin = "0.08 0.24", AnchorMax = "0.92 0.38" }, Text = { Text = fNm == 1 ? "✓ СКРЫВАТЬ ТЕСТОВЫЕ ИМЕНА (TEST / MY)" : "СКРЫВАТЬ ТЕСТОВЫЕ ИМЕНА (TEST / MY)", FontSize = 11, Align = TextAnchor.MiddleCenter } }, SkinUI + "_Cfg");
                ui.Add(new CuiButton { Button = { Command = "bskin.cfg", Color = "0.88 0.11 0.20 1" }, RectTransform = { AnchorMin = "0.30 0.06", AnchorMax = "0.70 0.18" }, Text = { Text = "ПРИМЕНИТЬ И ЗАКРЫТЬ", FontSize = 11, Align = TextAnchor.MiddleCenter } }, SkinUI + "_Cfg");
            }
            CuiHelper.AddUi(p, ui);
        }
        [ConsoleCommand("bskin.search")] private void CmdSearch(ConsoleSystem.Arg arg) { var p = arg.Player(); if (p != null) { _search[p.userID] = arg.Args != null ? string.Join(" ", arg.Args) : ""; _selPage[p.userID] = 0; DrawSkins(p); } }
        [ConsoleCommand("bskin.clear")] private void CmdClear(ConsoleSystem.Arg arg) { var p = arg.Player(); if (p != null) { _search[p.userID] = ""; _selPage[p.userID] = 0; DrawSkins(p); } }
        [ConsoleCommand("bskin.cat")]
        private void CmdCat(ConsoleSystem.Arg arg)
        {
            var p = arg.Player();
            if (p == null || arg.Args == null || arg.Args.Length == 0) return;
            if (!int.TryParse(arg.Args[0], out int cat) || cat < 0 || cat > 5) return;

            _selCat[p.userID] = cat;
            _leftPage[p.userID] = 0;
            _selPage[p.userID] = 0;
            _selInfo.Remove(p.userID);
            DrawSkins(p);
        }
        [ConsoleCommand("bskin.item")]
        private void CmdItem(ConsoleSystem.Arg arg)
        {
            var p = arg.Player();
            if (p == null || arg.Args == null || arg.Args.Length == 0) return;

            string shortname = arg.Args[0].ToString();
            if (!_db.ContainsKey(shortname)) return;

            _selItem[p.userID] = shortname;
            _selPage[p.userID] = 0;
            _selInfo.Remove(p.userID);
            DrawSkins(p);
        }
        [ConsoleCommand("bskin.page")]
        private void CmdPage(ConsoleSystem.Arg arg)
        {
            var p = arg.Player();
            if (p == null || arg.Args == null || arg.Args.Length == 0) return;
            if (!int.TryParse(arg.Args[0], out int page) || page < 0) return;

            _selPage[p.userID] = page;
            DrawSkins(p);
        }
        [ConsoleCommand("bskin.lspage")]
        private void CmdLeftPage(ConsoleSystem.Arg arg)
        {
            var p = arg.Player(); if (p == null || arg.Args == null || arg.Args.Length == 0) return;
            if (!int.TryParse(arg.Args[0], out int delta)) return;
            int cur = _leftPage.ContainsKey(p.userID) ? _leftPage[p.userID] : 0;
            _leftPage[p.userID] = Mathf.Max(0, cur + delta);
            DrawSkins(p);
        }
        [ConsoleCommand("bskin.apply")]
        private void CmdApply(ConsoleSystem.Arg arg)
        {
            var p = arg.Player(); if (p == null || arg.Args == null || arg.Args.Length == 0) return;
            if (!ulong.TryParse(arg.Args[0], out ulong skinId)) return;
            string targetShort = _selItem.ContainsKey(p.userID) ? _selItem[p.userID] : "";
            if (_db.ContainsKey(targetShort)) { var found = _db[targetShort].FirstOrDefault(x => x.SkinId == skinId); if (found != null) _selInfo[p.userID] = found; }
            if (p.inventory.containerBelt != null) foreach (var it in p.inventory.containerBelt.itemList) if (it.info.shortname == targetShort) { it.skin = skinId; it.MarkDirty(); var held = it.GetHeldEntity(); if (held != null) { held.skinID = skinId; held.SendNetworkUpdateImmediate(); } }
            if (p.inventory.containerWear != null) foreach (var it in p.inventory.containerWear.itemList) if (it.info.shortname == targetShort) { it.skin = skinId; it.MarkDirty(); }
            if (p.inventory.containerMain != null) foreach (var it in p.inventory.containerMain.itemList) if (it.info.shortname == targetShort) { it.skin = skinId; it.MarkDirty(); }
            RaycastHit hit;
            if (Physics.Raycast(p.eyes.HeadRay(), out hit, 6f)) { var ent = hit.GetEntity(); if (ent != null && ent.OwnerID == p.userID) { ent.skinID = skinId; ent.SendNetworkUpdateImmediate(); } }
            p.inventory.SendSnapshot();
            Effect.server.Run("assets/prefabs/deployable/repair bench/effects/skinchange_spraypaint.prefab", p.transform.position);
            DrawSkins(p);
        }
    }
}


