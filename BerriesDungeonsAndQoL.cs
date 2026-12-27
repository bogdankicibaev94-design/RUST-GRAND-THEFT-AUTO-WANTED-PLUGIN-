using System.Collections.Generic;
using Oxide.Core;
using Oxide.Game.Rust.Cui;
using UnityEngine;
namespace Oxide.Plugins
{
    [Info("BerriesDungeonsAndQoL", "HyperX", "6.0.0")]
    public class BerriesDungeonsAndQoL : RustPlugin
    {
        private const string HomeUI = "Berries_Home_UI";
        private const string BpHudUI = "Berries_BpHud_UI";
        private Dictionary<ulong, List<HomePoint>> _homes = new Dictionary<ulong, List<HomePoint>>();
        private Dictionary<ulong, StorageContainer> _bps = new Dictionary<ulong, StorageContainer>();
        private HashSet<ulong> _rem = new HashSet<ulong>();
        private class HomePoint { public string Name; public float X, Y, Z; }
        private void OnServerInitialized()
        {
            _homes = Interface.Oxide.DataFileSystem.ReadObject<Dictionary<ulong, List<HomePoint>>>("BerriesHomes") ?? new Dictionary<ulong, List<HomePoint>>();
            foreach (var p in BasePlayer.activePlayerList) DrawBpHud(p);
        }
        private void OnPlayerConnected(BasePlayer p) { if (p != null) timer.Once(3f, () => { if (p.IsConnected) DrawBpHud(p); }); }
        private void Unload() { Interface.Oxide.DataFileSystem.WriteObject("BerriesHomes", _homes); foreach (var p in BasePlayer.activePlayerList) CuiHelper.DestroyUi(p, BpHudUI); foreach (var kv in _bps) if (kv.Value != null && !kv.Value.IsDestroyed) kv.Value.Kill(); }
        private void OnPlayerLootEnd(PlayerLoot l) { var p = l?.GetComponent<BasePlayer>(); if (p != null) DrawBpHud(p); }
        private void DrawBpHud(BasePlayer p)
        {
            if (p == null || !p.IsConnected) return;
            CuiHelper.DestroyUi(p, BpHudUI);
            int cnt = (_bps.ContainsKey(p.userID) && _bps[p.userID] != null && !_bps[p.userID].IsDestroyed) ? _bps[p.userID].inventory.itemList.Count : 0;
            var ui = new CuiElementContainer();
            ui.Add(new CuiPanel { Image = { Color = "0 0 0 0" }, RectTransform = { AnchorMin = "0.650 0.008", AnchorMax = "0.695 0.098" } }, "Hud", BpHudUI);
            ui.Add(new CuiPanel { Image = { Color = "0.04 0.04 0.05 0.85", Sprite = "assets/content/ui/uibackgroundblur-ingamemenu.png" }, RectTransform = { AnchorMin = "0.05 0.22", AnchorMax = "0.95 0.98" } }, BpHudUI, BpHudUI + "_Box");
            var bpDef = ItemManager.FindItemDefinition("largebackpack") ?? ItemManager.FindItemDefinition("smallbackpack") ?? ItemManager.FindItemDefinition("burlap.trousers");
            if (bpDef != null) ui.Add(new CuiElement { Parent = BpHudUI + "_Box", Components = { new CuiImageComponent { ItemId = bpDef.itemid, Color = "1 1 1 0.95" }, new CuiRectTransformComponent { AnchorMin = "0.14 0.14", AnchorMax = "0.86 0.86" } } });
            ui.Add(new CuiLabel { Text = { Text = $"{cnt}/12", FontSize = 10, Align = TextAnchor.MiddleCenter, Color = "0.92 0.92 0.95 0.95" }, RectTransform = { AnchorMin = "0 0", AnchorMax = "1 0.22" } }, BpHudUI);
            ui.Add(new CuiButton { Button = { Command = "berries.openbp", Color = "0 0 0 0" }, RectTransform = { AnchorMin = "0 0.22", AnchorMax = "1 0.98" }, Text = { Text = "" } }, BpHudUI);
            CuiHelper.AddUi(p, ui);
        }
        [ConsoleCommand("berries.openbp")] private void CmdHudBp(ConsoleSystem.Arg arg) { var p = arg.Player(); if (p != null) OpenBp(p); }
        [ChatCommand("bp")] private void CmdBP(BasePlayer p, string c, string[] a) => OpenBp(p);
        private void OpenBp(BasePlayer p)
        {
            if (!_bps.ContainsKey(p.userID) || _bps[p.userID] == null || _bps[p.userID].IsDestroyed)
            {
                var box = GameManager.server.CreateEntity("assets/prefabs/deployable/woodenbox/woodbox_deployed.prefab", new Vector3(0f, -500f, 0f), Quaternion.identity) as StorageContainer;
                if (box == null) return; box.Spawn(); box.limitNetworking = true; _bps[p.userID] = box;
            }
            var target = _bps[p.userID];
            timer.Once(0.15f, () => { p.inventory.loot.Clear(); p.inventory.loot.PositionChecks = false; p.inventory.loot.entitySource = target; p.inventory.loot.AddContainer(target.inventory); p.inventory.loot.SendImmediate(); p.ClientRPC(RpcTarget.Player("RPC_OpenLootPanel", p), target.panelName); });
        }
        [ChatCommand("sethome")]
        private void CmdSH(BasePlayer p, string c, string[] a)
        {
            if (!_homes.ContainsKey(p.userID)) _homes[p.userID] = new List<HomePoint>();
            if (_homes[p.userID].Count >= 3) { SendReply(p, "<color=#FF2A42>[Berries Home]</color> Максимум 3 дома! Удалите старый в <b>/home</b>"); return; }
            string name = a.Length > 0 ? string.Join(" ", a) : $"Дом #{_homes[p.userID].Count + 1}";
            var pos = p.transform.position; _homes[p.userID].Add(new HomePoint { Name = name, X = pos.x, Y = pos.y, Z = pos.z });
            SendReply(p, $"<color=#FF2A42>[Berries Home]</color> Точка <b>{name}</b> сохранена! Меню: <b>/home</b>");
        }
        [ChatCommand("home")] private void CmdH(BasePlayer p, string c, string[] a) => ShowHomeMenu(p);
        [ConsoleCommand("berries.closehome")] private void CmdCloseH(ConsoleSystem.Arg arg) { if (arg.Player() != null) CuiHelper.DestroyUi(arg.Player(), HomeUI); }
        [ConsoleCommand("berries.tphome")] private void CmdTpHome(ConsoleSystem.Arg arg) { var p = arg.Player(); if (p == null || arg.Args == null || !int.TryParse(arg.Args[0], out int idx)) return; if (_homes.ContainsKey(p.userID) && idx >= 0 && idx < _homes[p.userID].Count) { CuiHelper.DestroyUi(p, HomeUI); var h = _homes[p.userID][idx]; p.Teleport(new Vector3(h.X, h.Y, h.Z)); SendReply(p, $"<color=#FF2A42>[Berries Home]</color> Вы дома: <b>{h.Name}</b>!"); } }
        [ConsoleCommand("berries.delhome")] private void CmdDelHome(ConsoleSystem.Arg arg) { var p = arg.Player(); if (p == null || arg.Args == null || !int.TryParse(arg.Args[0], out int idx)) return; if (_homes.ContainsKey(p.userID) && idx >= 0 && idx < _homes[p.userID].Count) { _homes[p.userID].RemoveAt(idx); ShowHomeMenu(p); } }
        private void ShowHomeMenu(BasePlayer p)
        {
            CuiHelper.DestroyUi(p, HomeUI); if (!_homes.ContainsKey(p.userID)) _homes[p.userID] = new List<HomePoint>();
            var list = _homes[p.userID]; var ui = new CuiElementContainer();
            ui.Add(new CuiPanel { Image = { Color = "0.01 0.01 0.02 0.88", FadeIn = 0.2f }, RectTransform = { AnchorMin = "0 0", AnchorMax = "1 1" }, CursorEnabled = true }, "Overlay", HomeUI);
            ui.Add(new CuiPanel { Image = { Color = "0.06 0.06 0.08 0.99", FadeIn = 0.25f }, RectTransform = { AnchorMin = "0.28 0.24", AnchorMax = "0.72 0.76" } }, HomeUI, HomeUI + "_Main");
            ui.Add(new CuiPanel { Image = { Color = "0.88 0.11 0.20 1" }, RectTransform = { AnchorMin = "0 0.98", AnchorMax = "0.40 1" } }, HomeUI + "_Main");
            ui.Add(new CuiLabel { Text = { Text = $"ТОЧКИ <color=#FF2A42>ДОМА</color>  ({list.Count}/3)", FontSize = 20, Align = TextAnchor.MiddleLeft, Color = "1 1 1 1" }, RectTransform = { AnchorMin = "0.06 0.83", AnchorMax = "0.85 0.96" } }, HomeUI + "_Main");
            ui.Add(new CuiButton { Button = { Command = "berries.closehome", Color = "0.88 0.11 0.20 1" }, RectTransform = { AnchorMin = "0.88 0.85", AnchorMax = "0.95 0.94" }, Text = { Text = "✕", FontSize = 13, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" } }, HomeUI + "_Main");
            if (list.Count == 0) ui.Add(new CuiLabel { Text = { Text = "Нет сохранённых точек дома.\nВстаньте на фундамент и напишите <b>/sethome название</b>", FontSize = 14, Align = TextAnchor.MiddleCenter, Color = "0.75 0.75 0.80 1" }, RectTransform = { AnchorMin = "0.08 0.15", AnchorMax = "0.92 0.80" } }, HomeUI + "_Main");
            else for (int i = 0; i != list.Count; i++)
            {
                float yTop = 0.79f - i * 0.23f; var h = list[i]; string row = $"{HomeUI}_R_{i}";
                ui.Add(new CuiPanel { Image = { Color = "0.11 0.11 0.14 1" }, RectTransform = { AnchorMin = $"0.06 {yTop - 0.19f}", AnchorMax = $"0.94 {yTop}" } }, HomeUI + "_Main", row);
                ui.Add(new CuiLabel { Text = { Text = $"<b>{h.Name}</b>\n<color=#888895><size=11>КВАДРАТ: {MapHelper.PositionToString(new Vector3(h.X, h.Y, h.Z))}</size></color>", FontSize = 14, Align = TextAnchor.MiddleLeft, Color = "1 1 1 1" }, RectTransform = { AnchorMin = "0.05 0", AnchorMax = "0.60 1" } }, row);
                ui.Add(new CuiButton { Button = { Command = $"berries.tphome {i}", Color = "0.88 0.11 0.20 1" }, RectTransform = { AnchorMin = "0.62 0.20", AnchorMax = "0.84 0.80" }, Text = { Text = "ТЕЛЕПОРТ", FontSize = 11, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" } }, row);
                ui.Add(new CuiButton { Button = { Command = $"berries.delhome {i}", Color = "0.20 0.20 0.25 1" }, RectTransform = { AnchorMin = "0.86 0.20", AnchorMax = "0.96 0.80" }, Text = { Text = "✕", FontSize = 12, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" } }, row);
            }
            CuiHelper.AddUi(p, ui);
        }
        [ChatCommand("remove")] private void CmdR(BasePlayer p, string c, string[] a) { _rem.Add(p.userID); SendReply(p, "<color=#FF2A42>[Berries Remove]</color> Удаление включено на 30 сек! Ударьте по своей стене."); timer.Once(30f, () => _rem.Remove(p.userID)); }
        private void OnHammerHit(BasePlayer p, HitInfo info) { if (p != null && info?.HitEntity != null && _rem.Contains(p.userID) && (info.HitEntity.OwnerID == p.userID || p.IsAdmin)) info.HitEntity.Kill(); }
    }
}
