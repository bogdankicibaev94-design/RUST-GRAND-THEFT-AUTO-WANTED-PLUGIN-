using System.Collections.Generic;
using Oxide.Core;
using Oxide.Game.Rust.Cui;
using UnityEngine;
namespace Oxide.Plugins
{
    [Info("BerriesSkills", "HyperX", "6.1.1")]
    public class BerriesSkills : RustPlugin
    {
        private const ulong OwnerUserId = 76561199705997204UL;
        private const string SkillUI = "Berries_Skills_UI";
        private Dictionary<ulong, PlayerData> _data = new Dictionary<ulong, PlayerData>();
        private Dictionary<ulong, int> _tab = new Dictionary<ulong, int>();
        private class PlayerData { public int Level = 1, Points = 15; public float Xp = 0f; public Dictionary<string, int> Skills = new Dictionary<string, int>(); }
        private class SkillNode { public string Id, ParentId, Title, Desc, ItemIcon; public int Tab, Max; public float X, Y; public SkillNode(string id, string par, int tab, float x, float y, int max, string icon, string title, string desc) { Id = id; ParentId = par; Tab = tab; X = x; Y = y; Max = max; ItemIcon = icon; Title = title; Desc = desc; } }
        private readonly List<SkillNode> _tree = new List<SkillNode>
        {
            new SkillNode("wood", "", 0, 0.375f, 0.61f, 3, "axe.salvaged", "ЛЕСОРУБ", "+20% к добыче дерева за уровень."),
            new SkillNode("ore", "wood", 0, 0.14f, 0.33f, 3, "pickaxe", "ШАХТЁР", "+20% к добыче руды и камня за ур."),
            new SkillNode("pickup", "wood", 0, 0.61f, 0.33f, 3, "wood", "СОБИРАТЕЛЬ", "+30% к подбору ресурсов с земли."),
            new SkillNode("smelt", "ore", 0, 0.14f, 0.05f, 3, "metal.fragments", "ПЛАВИЛЬЩИК", "15% шанс авто-плавки металла."),
            new SkillNode("sulfur", "pickup", 0, 0.61f, 0.05f, 3, "sulfur.ore", "ХИМИК", "+25% к добыче серной руды."),
            new SkillNode("dmg", "", 1, 0.375f, 0.61f, 3, "rifle.ak", "ОХОТНИК НА РТ", "+12% урона по всем ботам и NPC."),
            new SkillNode("crit", "dmg", 1, 0.14f, 0.33f, 3, "weapon.mod.8x.scope", "СНАЙПЕР", "12% шанс крита x1.5 по ботам."),
            new SkillNode("boom", "dmg", 1, 0.61f, 0.33f, 3, "explosive.timed", "ПОДРЫВНИК", "+15% урона взрывчатки по базам."),
            new SkillNode("vamp", "crit", 1, 0.14f, 0.05f, 3, "syringe.medical", "ВАМПИРИЗМ", "+8 HP за каждое убийство бота."),
            new SkillNode("bleed", "boom", 1, 0.61f, 0.05f, 3, "shotgun.spas12", "ШТУРМОВИК", "+20% урона из дробовиков и ПП."),
            new SkillNode("def", "", 2, 0.375f, 0.61f, 3, "metal.plate.torso", "БРОНЕКОЖА", "-10% входящего урона от ботов."),
            new SkillNode("rad", "def", 2, 0.14f, 0.33f, 3, "antiradpills", "АНТИРАД", "-25% получения радиации на РТ."),
            new SkillNode("regen", "def", 2, 0.61f, 0.33f, 3, "apple", "МЕТАБОЛИЗМ", "+4 еды и воды при добыче."),
            new SkillNode("meds", "rad", 2, 0.14f, 0.05f, 3, "largemedkit", "ПОЛЕВОЙ МЕДИК", "+25% к лечению шприцами."),
            new SkillNode("thorns", "regen", 2, 0.61f, 0.05f, 3, "heavy.plate.helmet", "ТИТАН", "15% шанс заблокировать урон."),
            new SkillNode("scrap", "", 3, 0.375f, 0.61f, 3, "scrap", "МАРОДЁР", "15% шанс x2 скрапа из бочек."),
            new SkillNode("comp", "scrap", 3, 0.14f, 0.33f, 3, "gears", "МЕХАНИК", "12% шанс x2 компонентов."),
            new SkillNode("craft", "scrap", 3, 0.61f, 0.33f, 3, "workbench3", "ИНЖЕНЕР", "+25% к скорости крафта."),
            new SkillNode("ammo", "comp", 3, 0.14f, 0.05f, 3, "ammo.rifle", "ЭКОНОМИЯ ПУЛЬ", "15% шанс не потратить патрон."),
            new SkillNode("luck", "craft", 3, 0.61f, 0.05f, 3, "supply.signal", "ВЕЗУНЧИК", "+25% к получаемому опыту XP.")
        };
        private void OnServerInitialized() => _data = Interface.Oxide.DataFileSystem.ReadObject<Dictionary<ulong, PlayerData>>("BerriesSkills") ?? new Dictionary<ulong, PlayerData>();
        private void Unload() => Interface.Oxide.DataFileSystem.WriteObject("BerriesSkills", _data);
        private PlayerData GetData(ulong id) { if (!_data.ContainsKey(id)) _data[id] = new PlayerData(); return _data[id]; }
        private int GetSkill(ulong id, string s) { var d = GetData(id); return d.Skills.ContainsKey(s) ? d.Skills[s] : 0; }
        private void PlayFx(BasePlayer p, string fx) { if (p != null && p.IsConnected) EffectNetwork.Send(new Effect(fx, p, 0, Vector3.zero, Vector3.forward), p.net.connection); }
        private void AddXp(BasePlayer p, float amount)
        {
            if (p == null || !p.userID.IsSteamId()) return; var d = GetData(p.userID);
            int luck = GetSkill(p.userID, "luck"); if (luck > 0) amount *= (1f + luck * 0.25f);
            d.Xp += amount;
            if (d.Xp >= d.Level * 100f) { d.Xp -= d.Level * 100f; d.Level++; d.Points += 2; PlayFx(p, "assets/prefabs/misc/xmas/presents/effects/unwrap.prefab"); SendReply(p, $"<color=#FF2A42>[Berries Skills]</color> Уровень <b>{d.Level}</b>! Очков: <b>{d.Points}</b> (/st)"); }
            int r = GetSkill(p.userID, "regen"); if (r > 0) { p.metabolism.calories.Add(r * 4f); p.metabolism.hydration.Add(r * 4f); }
        }
        [ChatCommand("st")] private void CmdST(BasePlayer p, string c, string[] a) { PlayFx(p, "assets/bundled/prefabs/fx/notice/loot.drag.grab.fx.prefab"); DrawUI(p, true); }
        [ChatCommand("stgive")]
        private void CmdGive(BasePlayer p, string c, string[] a)
        {
            if (p == null || p.userID != OwnerUserId) return;
            GetData(p.userID).Points += 15;
            PlayFx(p, "assets/prefabs/deployable/research table/effects/research-success.prefab");
            SendReply(p, "<color=#FF2A42>[Berries Skills]</color> Выдано 15 очков навыков!");
        }
        [ConsoleCommand("berries.closeskill")] private void CmdClose(ConsoleSystem.Arg arg) { var p = arg.Player(); if (p != null) { PlayFx(p, "assets/bundled/prefabs/fx/notice/loot.drag.drop.fx.prefab"); CuiHelper.DestroyUi(p, SkillUI); } }
        [ConsoleCommand("berries.skilltab")] private void CmdTab(ConsoleSystem.Arg arg) { var p = arg.Player(); if (p != null && arg.Args != null && int.TryParse(arg.Args[0], out int t)) { _tab[p.userID] = (t + 4) % 4; PlayFx(p, "assets/bundled/prefabs/fx/notice/loot.drag.grab.fx.prefab"); DrawUI(p, true); } }
        [ConsoleCommand("berries.skillreset")] private void CmdReset(ConsoleSystem.Arg arg) { var p = arg.Player(); if (p == null) return; var d = GetData(p.userID); int refPts = 0; foreach (var kv in d.Skills) refPts += kv.Value; d.Skills.Clear(); d.Points += refPts; PlayFx(p, "assets/prefabs/locks/keypad/effects/lock.code.denied.prefab"); DrawUI(p, false); }
        private bool IsUnlocked(ulong uid, SkillNode n) { if (string.IsNullOrEmpty(n.ParentId)) return true; var par = _tree.Find(x => x.Id == n.ParentId); return par != null && GetSkill(uid, par.Id) >= par.Max; }
        [ConsoleCommand("berries.skillup")]
        private void CmdUp(ConsoleSystem.Arg arg)
        {
            var p = arg.Player(); if (p == null || arg.Args == null || arg.Args.Length == 0) return;
            var n = _tree.Find(x => x.Id == arg.Args[0]); var d = GetData(p.userID); int cur = GetSkill(p.userID, n.Id);
            if (n == null || d.Points <= 0 || cur >= n.Max || !IsUnlocked(p.userID, n)) return;
            d.Points--; d.Skills[n.Id] = cur + 1;
            PlayFx(p, "assets/prefabs/deployable/research table/effects/research-success.prefab");
            var tabNodes = _tree.FindAll(x => x.Tab == n.Tab);
            bool tabDone = true;
            foreach (var tn in tabNodes) if (GetSkill(p.userID, tn.Id) < tn.Max) tabDone = false;
            if (tabDone)
            {
                int nextTab = (n.Tab + 1) % 4;
                _tab[p.userID] = nextTab;
                PlayFx(p, "assets/prefabs/misc/xmas/presents/effects/unwrap.prefab");
                SendReply(p, "<color=#FF2A42>[Berries Skills]</color> Раздел полностью изучен! Переход к следующей ветке...");
                DrawUI(p, true);
                return;
            }
            DrawUI(p, false);
        }
        private void DrawUI(BasePlayer p, bool anim)
        {
            CuiHelper.DestroyUi(p, SkillUI); var d = GetData(p.userID); int curTab = _tab.ContainsKey(p.userID) ? _tab[p.userID] : 0; var ui = new CuiElementContainer();
            float fMain = anim ? 0.22f : 0f; float fTree = anim ? 0.30f : 0f;
            ui.Add(new CuiPanel { Image = { Color = "0.01 0.01 0.02 0.88", FadeIn = fMain }, RectTransform = { AnchorMin = "0 0", AnchorMax = "1 1" }, CursorEnabled = true }, "Overlay", SkillUI);
            ui.Add(new CuiPanel { Image = { Color = "0.88 0.11 0.20 0.32", FadeIn = fMain }, RectTransform = { AnchorMin = "0.146 0.065", AnchorMax = "0.854 0.935" } }, SkillUI);
            ui.Add(new CuiPanel { Image = { Color = "0.06 0.06 0.08 0.99", FadeIn = fMain }, RectTransform = { AnchorMin = "0.15 0.07", AnchorMax = "0.85 0.93" } }, SkillUI, SkillUI + "_Main");
            ui.Add(new CuiPanel { Image = { Color = "0.88 0.11 0.20 1" }, RectTransform = { AnchorMin = "0 0.988", AnchorMax = "0.30 1" } }, SkillUI + "_Main");
            ui.Add(new CuiLabel { Text = { Text = "BERRIES <color=#FF2A42>SKILL TREE</color>", FontSize = 20, Align = TextAnchor.MiddleLeft, Color = "1 1 1 1" }, RectTransform = { AnchorMin = "0.03 0.91", AnchorMax = "0.38 0.985" } }, SkillUI + "_Main");
            ui.Add(new CuiPanel { Image = { Color = "0.12 0.12 0.15 1" }, RectTransform = { AnchorMin = "0.35 0.925", AnchorMax = "0.65 0.97" } }, SkillUI + "_Main", SkillUI + "_XP");
            float xpPct = Mathf.Clamp01(d.Xp / (d.Level * 100f));
            if (xpPct > 0.01f) ui.Add(new CuiPanel { Image = { Color = "0.88 0.11 0.20 1" }, RectTransform = { AnchorMin = "0 0", AnchorMax = $"{xpPct} 1" } }, SkillUI + "_XP");
            ui.Add(new CuiLabel { Text = { Text = $"УРОВЕНЬ {d.Level}  •  {Mathf.FloorToInt(d.Xp)}/{d.Level * 100} XP", FontSize = 11, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" }, RectTransform = { AnchorMin = "0 0", AnchorMax = "1 1" } }, SkillUI + "_XP");
            ui.Add(new CuiLabel { Text = { Text = $"ОЧКИ: <color=#FF2A42><b>{d.Points}</b></color>", FontSize = 15, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" }, RectTransform = { AnchorMin = "0.67 0.915", AnchorMax = "0.80 0.98" } }, SkillUI + "_Main");
            ui.Add(new CuiButton { Button = { Command = "berries.skillreset", Color = "0.16 0.12 0.14 1" }, RectTransform = { AnchorMin = "0.81 0.925", AnchorMax = "0.92 0.97" }, Text = { Text = "СБРОС", FontSize = 11, Align = TextAnchor.MiddleCenter, Color = "1 0.4 0.45 1" } }, SkillUI + "_Main");
            ui.Add(new CuiButton { Button = { Command = "berries.closeskill", Color = "0.88 0.11 0.20 1" }, RectTransform = { AnchorMin = "0.935 0.925", AnchorMax = "0.975 0.97" }, Text = { Text = "✕", FontSize = 13, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" } }, SkillUI + "_Main");
            string[] tabs = { "ДОБЫЧА", "ОХОТА И БОЙ", "ВЫЖИВАНИЕ", "УДАЧА И КРАФТ" };
            ui.Add(new CuiButton { Button = { Command = $"berries.skilltab {curTab - 1}", Color = "0.14 0.14 0.18 1" }, RectTransform = { AnchorMin = "0.03 0.835", AnchorMax = "0.075 0.89" }, Text = { Text = "◀", FontSize = 13, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" } }, SkillUI + "_Main");
            ui.Add(new CuiButton { Button = { Command = $"berries.skilltab {curTab + 1}", Color = "0.14 0.14 0.18 1" }, RectTransform = { AnchorMin = "0.925 0.835", AnchorMax = "0.97 0.89" }, Text = { Text = "▶", FontSize = 13, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" } }, SkillUI + "_Main");
            for (int i = 0; i != 4; i++)
            {
                float x0 = 0.085f + i * 0.21f; bool active = i == curTab;
                ui.Add(new CuiButton { Button = { Command = $"berries.skilltab {i}", Color = active ? "0.88 0.11 0.20 1" : "0.12 0.12 0.15 1" }, RectTransform = { AnchorMin = $"{x0} 0.835", AnchorMax = $"{x0 + 0.20f} 0.89" }, Text = { Text = tabs[i], FontSize = 12, Align = TextAnchor.MiddleCenter, Color = active ? "1 1 1 1" : "0.75 0.75 0.80 1" } }, SkillUI + "_Main");
            }
            var nodes = _tree.FindAll(x => x.Tab == curTab); float cardW = 0.25f; float cardH = 0.195f;
            foreach (var n in nodes)
            {
                int cur = GetSkill(p.userID, n.Id); bool unlocked = IsUnlocked(p.userID, n); bool maxed = cur >= n.Max;
                if (!string.IsNullOrEmpty(n.ParentId))
                {
                    var par = nodes.Find(x => x.Id == n.ParentId);
                    if (par != null)
                    {
                        string lCol = unlocked ? "0.88 0.11 0.20 1" : "0.22 0.22 0.26 1";
                        float px = par.X + cardW * 0.5f; float cx = n.X + cardW * 0.5f; float midY = n.Y + cardH + 0.042f;
                        ui.Add(new CuiPanel { Image = { Color = lCol, FadeIn = fTree }, RectTransform = { AnchorMin = $"{px - 0.0025f} {midY}", AnchorMax = $"{px + 0.0025f} {par.Y}" } }, SkillUI + "_Main");
                        if (Mathf.Abs(px - cx) > 0.01f) ui.Add(new CuiPanel { Image = { Color = lCol, FadeIn = fTree }, RectTransform = { AnchorMin = $"{Mathf.Min(px, cx)} {midY - 0.003f}", AnchorMax = $"{Mathf.Max(px, cx)} {midY + 0.003f}" } }, SkillUI + "_Main");
                        ui.Add(new CuiPanel { Image = { Color = lCol, FadeIn = fTree }, RectTransform = { AnchorMin = $"{cx - 0.0025f} {n.Y + cardH}", AnchorMax = $"{cx + 0.0025f} {midY}" } }, SkillUI + "_Main");
                    }
                }
                string card = $"{SkillUI}_N_{n.Id}";
                ui.Add(new CuiPanel { Image = { Color = unlocked ? "0.11 0.11 0.14 1" : "0.08 0.08 0.10 0.88", FadeIn = fTree }, RectTransform = { AnchorMin = $"{n.X} {n.Y}", AnchorMax = $"{n.X + cardW} {n.Y + cardH}" } }, SkillUI + "_Main", card);
                ui.Add(new CuiPanel { Image = { Color = maxed ? "0.18 0.78 0.35 1" : (unlocked ? "0.88 0.11 0.20 1" : "0.22 0.22 0.25 1"), FadeIn = fTree }, RectTransform = { AnchorMin = "0 0", AnchorMax = "0.02 1" } }, card);
                var itemDef = ItemManager.FindItemDefinition(n.ItemIcon);
                if (itemDef != null) ui.Add(new CuiElement { Parent = card, Components = { new CuiImageComponent { ItemId = itemDef.itemid, Color = unlocked ? "1 1 1 1" : "0.4 0.4 0.4 0.7", FadeIn = fTree }, new CuiRectTransformComponent { AnchorMin = "0.05 0.28", AnchorMax = "0.27 0.88" } } });
                ui.Add(new CuiLabel { Text = { Text = n.Title, FontSize = 13, Align = TextAnchor.UpperLeft, Color = unlocked ? "1 1 1 1" : "0.48 0.48 0.52 1", FadeIn = fTree }, RectTransform = { AnchorMin = "0.30 0.68", AnchorMax = "0.78 0.94" } }, card);
                ui.Add(new CuiLabel { Text = { Text = $"{cur}/{n.Max}", FontSize = 13, Align = TextAnchor.UpperRight, Color = maxed ? "0.2 0.85 0.4 1" : "1 0.3 0.4 1", FadeIn = fTree }, RectTransform = { AnchorMin = "0.78 0.68", AnchorMax = "0.95 0.94" } }, card);
                ui.Add(new CuiLabel { Text = { Text = n.Desc, FontSize = 10, Align = TextAnchor.UpperLeft, Color = unlocked ? "0.82 0.82 0.86 1" : "0.40 0.40 0.44 1", FadeIn = fTree }, RectTransform = { AnchorMin = "0.30 0.26", AnchorMax = "0.95 0.68" } }, card);
                string bTxt = maxed ? "ИЗУЧЕНО [3/3]" : (!unlocked ? "ЗАБЛОКИРОВАНО" : (d.Points > 0 ? "+ ИЗУЧИТЬ" : "НЕТ ОЧКОВ"));
                string bCol = maxed ? "0.15 0.42 0.22 1" : (unlocked && d.Points > 0 ? "0.88 0.11 0.20 1" : "0.16 0.16 0.20 1");
                ui.Add(new CuiButton { Button = { Command = (unlocked && !maxed && d.Points > 0) ? $"berries.skillup {n.Id}" : "", Color = bCol, FadeIn = fTree }, RectTransform = { AnchorMin = "0.05 0.05", AnchorMax = "0.95 0.23" }, Text = { Text = bTxt, FontSize = 10, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" } }, card);
            }
            CuiHelper.AddUi(p, ui);
        }
        private void OnDispenserGather(ResourceDispenser d, BaseEntity e, Item i)
        {
            var p = e as BasePlayer; if (p == null || i == null) return; AddXp(p, 12f);
            if (i.info.shortname == "wood") { int l = GetSkill(p.userID, "wood"); if (l > 0) i.amount = Mathf.CeilToInt(i.amount * (1f + l * 0.20f)); }
            else if (i.info.shortname.Contains("ore")) { int l = GetSkill(p.userID, "ore"); if (l > 0) i.amount = Mathf.CeilToInt(i.amount * (1f + l * 0.20f)); if (i.info.shortname == "sulfur.ore") { int s = GetSkill(p.userID, "sulfur"); if (s > 0) i.amount = Mathf.CeilToInt(i.amount * (1f + s * 0.25f)); } int sm = GetSkill(p.userID, "smelt"); if (sm > 0 && UnityEngine.Random.Range(0, 100) < sm * 15) { var m = ItemManager.CreateByName("metal.fragments", Mathf.Max(5, i.amount / 3)); if (m != null) p.GiveItem(m); } }
        }
        private void OnEntityDeath(BaseCombatEntity e, HitInfo info) { var p = info?.InitiatorPlayer; if (p == null || !p.userID.IsSteamId()) return; if (e is NPCPlayer || e is BaseAnimalNPC) { AddXp(p, 65f); int v = GetSkill(p.userID, "vamp"); if (v > 0) p.Heal(v * 8f); } else if (e != null && e.ShortPrefabName.Contains("barrel")) AddXp(p, 25f); }
        private void OnEntityTakeDamage(BaseCombatEntity e, HitInfo info)
        {
            if (e == null || info == null) return; var a = info.InitiatorPlayer;
            if (a != null && a.userID.IsSteamId() && (e is NPCPlayer || e is BaseAnimalNPC)) { int dmg = GetSkill(a.userID, "dmg"); if (dmg > 0) info.damageTypes.ScaleAll(1f + dmg * 0.12f); int crit = GetSkill(a.userID, "crit"); if (crit > 0 && UnityEngine.Random.Range(0, 100) < crit * 12) info.damageTypes.ScaleAll(1.5f); }
            var v = e as BasePlayer; if (v != null && v.userID.IsSteamId() && a != null && !a.userID.IsSteamId()) { int def = GetSkill(v.userID, "def"); if (def > 0) info.damageTypes.ScaleAll(Mathf.Max(0.2f, 1f - def * 0.10f)); }
        }
    }
}

