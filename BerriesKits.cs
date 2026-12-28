using System;
using System.Collections.Generic;
using Oxide.Core;
using Oxide.Game.Rust.Cui;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("BerriesKits", "HyperX", "1.0.1")]
    [Description("Red Berries scientist outfit profiles for Wanted divisions.")]
    public class BerriesKits : RustPlugin
    {
        private const ulong OwnerUserId = 76561199705997204UL;
        private const string DataName = "BerriesKits";
        private const string Ui = "BerriesKits.UI";
        private const float Range = 12f;
        private Store _store;

        private class Store { public Dictionary<string, Kit> Kits = new Dictionary<string, Kit>(); }
        private class Kit { public string Division; public string SourcePrefab; public string SavedUtc; public List<WearEntry> Wear = new List<WearEntry>();
            public List<WearEntry> Belt = new List<WearEntry>(); }
        private class WearEntry { public string ShortName; public int Amount; public ulong Skin; public float Condition; public int Slot;
            public int Ammo;
            public string AmmoType;
            public List<WearEntry> Mods = new List<WearEntry>();
        }
        private class Division { public string Id; public string Name; public string Detail; }

        private readonly List<Division> _divisions = new List<Division>
        {
            new Division { Id="1", Name="ДОРОЖНЫЙ ПАТРУЛЬ", Detail="Уровень 1 · пеший отряд" },
            new Division { Id="2", Name="МОБИЛЬНЫЙ ПАТРУЛЬ", Detail="Уровень 2 · мотоцикл" },
            new Division { Id="3", Name="УСИЛЕННЫЙ ПАТРУЛЬ", Detail="Уровень 3 · полицейский автомобиль" },
            new Division { Id="4", Name="СПЕЦОТРЯД", Detail="Уровень 4 · специальное подразделение" },
            new Division { Id="6", Name="ТЯЖЁЛЫЙ ОТРЯД", Detail="Уровень 6 · тяжёлое подразделение" }
        };

        private void Init()
        {
            try { _store = Interface.Oxide.DataFileSystem.ReadObject<Store>(DataName); }
            catch { _store = new Store(); }
            if (_store == null) _store = new Store();
            if (_store.Kits == null) _store.Kits = new Dictionary<string, Kit>();
            Puts("BerriesKits 1.0.0 загружен. Команда: /bkits");
        }

        private void Unload()
        {
            foreach (BasePlayer p in BasePlayer.activePlayerList) CuiHelper.DestroyUi(p, Ui);
            SaveStore();
        }

        private void SaveStore() { Interface.Oxide.DataFileSystem.WriteObject(DataName, _store); }

        private bool IsOwner(BasePlayer player) { return player != null && player.userID == OwnerUserId; }

        [ChatCommand("bkits")]
        private void ChatKits(BasePlayer player, string command, string[] args)
        {
            if (!IsOwner(player)) { if (player != null) SendReply(player, "<color=#d94350>[RED BERRIES]</color> Редактор комплектов учёных доступен только владельцу сервера."); return; }
            if (args != null && args.Length >= 2)
            {
                string action = args[0].ToLowerInvariant();
                if (action == "capture") { Capture(player, args[1]); return; }
                if (action == "apply") { Apply(player, args[1]); return; }
            }
            OpenUi(player);
        }

        [ConsoleCommand("berrieskits.close")]
        private void CloseUi(ConsoleSystem.Arg arg)
        {
            BasePlayer p = arg.Player();
            if (IsOwner(p)) CuiHelper.DestroyUi(p, Ui);
        }

        [ConsoleCommand("berrieskits.capture")]
        private void UiCapture(ConsoleSystem.Arg arg)
        {
            BasePlayer p = arg.Player();
            if (!IsOwner(p)) return;
            Capture(p, arg.GetString(0, ""));
            OpenUi(p);
        }

        [ConsoleCommand("berrieskits.apply")]
        private void UiApply(ConsoleSystem.Arg arg)
        {
            BasePlayer p = arg.Player();
            if (!IsOwner(p)) return;
            Apply(p, arg.GetString(0, ""));
            OpenUi(p);
        }

        private Division GetDivision(string id) { return _divisions.Find(x => x.Id == id); }

        private HumanNPC NearestNpc(BasePlayer player)
        {
            HumanNPC best = null;
            float bestDistance = Range;
            foreach (HumanNPC npc in UnityEngine.Object.FindObjectsOfType<HumanNPC>())
            {
                if (npc == null || npc.IsDestroyed || npc.inventory == null) continue;
                float d = Vector3.Distance(player.transform.position, npc.transform.position);
                if (d <= bestDistance) { best = npc; bestDistance = d; }
            }
            return best;
        }

        private void Capture(BasePlayer player, string id)
        {
            if (!IsOwner(player)) return;
            Division division = GetDivision(id);
            if (division == null) { SendReply(player, "<color=#d94350>[RED BERRIES]</color> Номер подразделения должен быть 1, 2, 3, 4 или 6."); return; }
            HumanNPC npc = NearestNpc(player);
            if (npc == null || npc.inventory.containerWear == null) { SendReply(player, "<color=#d94350>[RED BERRIES]</color> В радиусе 12 м не найден учёный."); return; }
            Kit kit = new Kit { Division = division.Name, SourcePrefab = npc.ShortPrefabName, SavedUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss 'UTC'") };
            Func<Item, WearEntry> pack = null;
            pack = item => {
                var e = new WearEntry { ShortName = item.info.shortname, Amount = item.amount, Skin = item.skin, Condition = item.condition, Slot = item.position };
                var gun = item.GetHeldEntity() as BaseProjectile;
                if (gun != null && gun.primaryMagazine != null) { e.Ammo = gun.primaryMagazine.contents; if (gun.primaryMagazine.ammoType != null) e.AmmoType = gun.primaryMagazine.ammoType.shortname; }
                if (item.contents != null && item.contents.itemList != null) foreach (var m in item.contents.itemList) if (m != null && m.info != null) e.Mods.Add(pack(m));
                return e;
            };
            foreach (Item item in npc.inventory.containerWear.itemList) if (item != null && item.info != null) kit.Wear.Add(pack(item));
            if (npc.inventory.containerBelt != null) foreach (Item item in npc.inventory.containerBelt.itemList) if (item != null && item.info != null) kit.Belt.Add(pack(item));
            _store.Kits[id] = kit;
            SaveStore();
            SendReply(player, "<color=#d94350>[RED BERRIES]</color> Сохранён комплект «" + division.Name + "»: одежды — " + kit.Wear.Count + ", оружия/хотбара — " + kit.Belt.Count + ".");
            Puts("[BerriesKits] Сохранён профиль " + id + "; items=" + kit.Wear.Count + "; source=" + npc.ShortPrefabName);
        }

        private void Apply(BasePlayer player, string id)
        {
            if (!IsOwner(player)) return;
            Division division = GetDivision(id);
            Kit kit;
            if (division == null) { SendReply(player, "<color=#d94350>[RED BERRIES]</color> Неизвестный номер подразделения."); return; }
            if (!_store.Kits.TryGetValue(id, out kit) || kit == null) { SendReply(player, "<color=#d94350>[RED BERRIES]</color> Сначала сохрани комплект этого подразделения."); return; }
            HumanNPC npc = NearestNpc(player);
            if (npc == null || npc.inventory.containerWear == null) { SendReply(player, "<color=#d94350>[RED BERRIES]</color> В радиусе 12 м не найден учёный."); return; }
            npc.inventory.containerWear.Clear();
            if (npc.inventory.containerBelt != null) npc.inventory.containerBelt.Clear();
            int restored = 0;
            Func<WearEntry, Item> unpack = null;
            unpack = entry => {
                if (entry == null || string.IsNullOrEmpty(entry.ShortName)) return null;
                Item item = ItemManager.CreateByName(entry.ShortName, Math.Max(1, entry.Amount), entry.Skin);
                if (item == null) return null;
                if (entry.Condition > 0f) item.condition = Mathf.Clamp(entry.Condition, 0f, item.maxCondition);
                var gun = item.GetHeldEntity() as BaseProjectile;
                if (gun != null && gun.primaryMagazine != null) { if (!string.IsNullOrEmpty(entry.AmmoType)) { var ad = ItemManager.FindItemDefinition(entry.AmmoType); if (ad != null) gun.primaryMagazine.ammoType = ad; } gun.primaryMagazine.contents = entry.Ammo; gun.SendNetworkUpdateImmediate(); }
                if (entry.Mods != null && item.contents != null) foreach (var me in entry.Mods) { var mi = unpack(me); if (mi != null && !mi.MoveToContainer(item.contents, me.Slot, false)) mi.Remove(); }
                return item;
            };
            foreach (WearEntry entry in kit.Wear) { Item item = unpack(entry); if (item != null && (item.MoveToContainer(npc.inventory.containerWear, entry.Slot) || item.MoveToContainer(npc.inventory.containerWear))) restored++; else if (item != null) item.Remove(); }
            if (kit.Belt != null && npc.inventory.containerBelt != null) foreach (WearEntry entry in kit.Belt) { Item item = unpack(entry); if (item != null && (item.MoveToContainer(npc.inventory.containerBelt, entry.Slot) || item.MoveToContainer(npc.inventory.containerBelt))) restored++; else if (item != null) item.Remove(); }
            var active = npc.inventory.containerBelt != null ? npc.inventory.containerBelt.GetSlot(0) : null;
            if (active != null) npc.UpdateActiveItem(active.uid);
            npc.SendNetworkUpdateImmediate();
            SendReply(player, "<color=#d94350>[RED BERRIES]</color> На ближайшего учёного применён комплект «" + division.Name + "». Предметов: " + restored + ".");
            Puts("[BerriesKits] Применён профиль " + id + "; restored=" + restored + "; target=" + npc.ShortPrefabName);
        }

        private void OpenUi(BasePlayer player)
        {
            if (!IsOwner(player)) return;
            CuiHelper.DestroyUi(player, Ui);
            CuiElementContainer c = new CuiElementContainer();
            c.Add(new CuiPanel { Image = { Color = "0.025 0.027 0.035 0.98" }, RectTransform = { AnchorMin = "0.19 0.105", AnchorMax = "0.81 0.895" }, CursorEnabled = true }, "Overlay", Ui);
            c.Add(new CuiPanel { Image = { Color = "0.66 0.045 0.085 1" }, RectTransform = { AnchorMin = "0 0.91", AnchorMax = "1 1" } }, Ui, Ui + ".Head");
            Label(c, Ui + ".Head", "BERRIES  //  KITS", 22, "0.04 0.15", "0.72 0.86", TextAnchor.MiddleLeft, "1 1 1 1");
            Label(c, Ui, "ПРОФИЛИ ЭКИПИРОВКИ ПОДРАЗДЕЛЕНИЙ УЧЁНЫХ", 11, "0.04 0.84", "0.90 0.91", TextAnchor.MiddleLeft, "0.72 0.73 0.77 1");
            c.Add(new CuiButton { Button = { Color = "0.16 0.035 0.045 1", Command = "berrieskits.close" }, RectTransform = { AnchorMin = "0.92 0.925", AnchorMax = "0.98 0.985" }, Text = { Text = "X", FontSize = 14, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" } }, Ui);
            float top = 0.805f, h = 0.142f, gap = 0.018f;
            for (int i = 0; i < _divisions.Count; i++)
            {
                Division d = _divisions[i];
                float ymax = top - i * (h + gap), ymin = ymax - h;
                string card = Ui + ".Card." + d.Id;
                c.Add(new CuiPanel { Image = { Color = "0.075 0.078 0.09 1" }, RectTransform = { AnchorMin = "0.035 " + F(ymin), AnchorMax = "0.965 " + F(ymax) } }, Ui, card);
                c.Add(new CuiPanel { Image = { Color = "0.78 0.055 0.105 1" }, RectTransform = { AnchorMin = "0 0", AnchorMax = "0.012 1" } }, card);
                Label(c, card, d.Name, 13, "0.035 0.52", "0.59 0.90", TextAnchor.MiddleLeft, "1 1 1 1");
                Label(c, card, d.Detail, 10, "0.035 0.12", "0.60 0.52", TextAnchor.MiddleLeft, "0.68 0.69 0.73 1");
                Kit kit;
                bool saved = _store.Kits.TryGetValue(d.Id, out kit) && kit != null;
                string status = saved ? "СОХРАНЕНО · " + (kit.Wear.Count + (kit.Belt != null ? kit.Belt.Count : 0)) + " ПРЕДМ." : "НЕТ СОХРАНЁННОГО ПРОФИЛЯ";
                Label(c, card, status, 9, "0.62 0.55", "0.97 0.90", TextAnchor.MiddleRight, saved ? "0.55 0.88 0.62 1" : "0.88 0.48 0.51 1");
                c.Add(new CuiButton { Button = { Color = "0.62 0.045 0.09 1", Command = "berrieskits.capture " + d.Id }, RectTransform = { AnchorMin = "0.64 0.10", AnchorMax = "0.80 0.46" }, Text = { Text = "СОХРАНИТЬ", FontSize = 9, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" } }, card);
                c.Add(new CuiButton { Button = { Color = saved ? "0.13 0.22 0.18 1" : "0.12 0.12 0.13 1", Command = saved ? "berrieskits.apply " + d.Id : "" }, RectTransform = { AnchorMin = "0.82 0.10", AnchorMax = "0.97 0.46" }, Text = { Text = "ПРИМЕНИТЬ", FontSize = 9, Align = TextAnchor.MiddleCenter, Color = saved ? "0.78 0.95 0.82 1" : "0.42 0.42 0.45 1" } }, card);
            }
            Label(c, Ui, "СОХРАНЯЕТСЯ ОДЕЖДА, БРОНЯ И ОРУЖИЕ NPC · oxide/data/BerriesKits.json", 9, "0.04 0.025", "0.96 0.075", TextAnchor.MiddleCenter, "0.57 0.58 0.62 1");
            CuiHelper.AddUi(player, c);
        }

        private string F(float value) { return value.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture); }
        private void Label(CuiElementContainer c, string parent, string text, int size, string min, string max, TextAnchor align, string color)
        {
            c.Add(new CuiLabel { Text = { Text = text, FontSize = size, Align = align, Color = color }, RectTransform = { AnchorMin = min, AnchorMax = max } }, parent);
        }
    }
}

