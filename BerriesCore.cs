using Oxide.Game.Rust.Cui;
using UnityEngine;
namespace Oxide.Plugins
{
    [Info("BerriesCore", "HyperX", "4.0.0")]
    public class BerriesCore : RustPlugin
    {
        private const string WelcomeUI = "Berries_Welcome_UI";
                private readonly string[] _joinMsgs = {
            "🔥 <b>{0}</b> ворвался на сервер! Готовьте ракеты и гоночные тачки!",
            "⚡ <b>{0}</b> десантировался на остров BERRIES! Держитесь крепче!",
            "🚔 Внимание всем постам: <b>{0}</b> прибыл в штат и уже ищет приключения!",
            "💥 <b>{0}</b> зашёл на сервер — уровень хаоса в секторе резко вырос!",
            "👑 Легенда <b>{0}</b> теперь в сети! Поприветствуем в чате!",
            "🏎️ <b>{0}</b> прогревает движок x2.5 и врывается в игру!",
            "🎯 <b>{0}</b> подключился к серверу! Кто первый на РТ или за боссом?",
            "🌟 На горизонте появился <b>{0}</b>! Самое время открыть /kit и /skin!",
            "💣 <b>{0}</b> зашёл на огонёк — копам 6★ лучше не попадаться на глаза!",
            "🚀 <b>{0}</b> успешно приземлился на сервер! Удачного фарма и ярких погонь!"
        };
        private void OnPlayerConnected(BasePlayer p)
        {
            if (p == null) return;
            string msg = string.Format(_joinMsgs[UnityEngine.Random.Range(0, _joinMsgs.Length)], p.displayName);
            Server.Broadcast($"<color=#FF2A42>[BERRIES]</color> {msg}");
            timer.Once(3f, () => { if (p != null && p.IsConnected) ShowWelcome(p); });
        }
        [ChatCommand("info")] private void CmdInfo(BasePlayer p, string c, string[] a) => ShowWelcome(p);
        [ConsoleCommand("berries.closewelcome")] private void CmdClose(ConsoleSystem.Arg arg) { if (arg.Player() != null) CuiHelper.DestroyUi(arg.Player(), WelcomeUI); }
        private void ShowWelcome(BasePlayer p)
        {
            CuiHelper.DestroyUi(p, WelcomeUI);
            var ui = new CuiElementContainer();
            ui.Add(new CuiPanel { Image = { Color = "0.01 0.01 0.02 0.88", FadeIn = 0.25f }, RectTransform = { AnchorMin = "0 0", AnchorMax = "1 1" }, CursorEnabled = true }, "Overlay", WelcomeUI);
            ui.Add(new CuiPanel { Image = { Color = "0.85 0.10 0.18 0.35", FadeIn = 0.3f }, RectTransform = { AnchorMin = "0.185 0.105", AnchorMax = "0.815 0.895" } }, WelcomeUI);
            ui.Add(new CuiPanel { Image = { Color = "0.06 0.06 0.08 0.99", FadeIn = 0.3f }, RectTransform = { AnchorMin = "0.14 0.08", AnchorMax = "0.86 0.92" } }, WelcomeUI, WelcomeUI + "_Main");
            ui.Add(new CuiPanel { Image = { Color = "0.88 0.11 0.20 1" }, RectTransform = { AnchorMin = "0 0.985", AnchorMax = "0.35 1" } }, WelcomeUI + "_Main");
            ui.Add(new CuiPanel { Image = { Color = "0.88 0.11 0.20 1" }, RectTransform = { AnchorMin = "0.65 0", AnchorMax = "1 0.015" } }, WelcomeUI + "_Main");
            ui.Add(new CuiLabel { Text = { Text = "BERRIES <color=#FF2A42>PVE</color>", FontSize = 26, Align = TextAnchor.MiddleLeft, Color = "1 1 1 1" }, RectTransform = { AnchorMin = "0.04 0.88", AnchorMax = "0.65 0.97" } }, WelcomeUI + "_Main");
            ui.Add(new CuiLabel { Text = { Text = "СЕЗОН 1  •  РЕЙТЫ X3  •  BETA", FontSize = 12, Align = TextAnchor.MiddleRight, Color = "1 0.35 0.45 1" }, RectTransform = { AnchorMin = "0.55 0.88", AnchorMax = "0.96 0.97" } }, WelcomeUI + "_Main");

            ui.Add(new CuiPanel { Image = { Color = "0.11 0.11 0.14 0.95" }, RectTransform = { AnchorMin = "0.04 0.65", AnchorMax = "0.96 0.86" } }, WelcomeUI + "_Main", WelcomeUI + "_C1");
            ui.Add(new CuiPanel { Image = { Color = "0.88 0.11 0.20 1" }, RectTransform = { AnchorMin = "0 0", AnchorMax = "0.008 1" } }, WelcomeUI + "_C1");
            ui.Add(new CuiLabel { Text = { Text = "<color=#FF2A42><b>ОСОБЕННОСТИ ПРОЕКТА И СТАТУС РАЗРАБОТКИ (BETA)</b></color>\n▸  <b>Полная PvE-защита и рейты:</b> Игроки и постройки защищены от урона, фарм <b>x3</b>, стаки ресурсов <b>x2</b>.\n▸  <b>В разработке:</b> База скинов Мастерской Steam пополняется на лету; возможны редкие рестарты для обнов.\n▸  <b>Прямой вход для друзей:</b> Подключение через консоль <b>F1</b> (<b>client.connect</b>) по адресу Playit.gg.", FontSize = 14, Align = TextAnchor.MiddleLeft, Color = "0.90 0.90 0.93 1" }, RectTransform = { AnchorMin = "0.03 0.05", AnchorMax = "0.97 0.95" } }, WelcomeUI + "_C1");

            ui.Add(new CuiPanel { Image = { Color = "0.11 0.11 0.14 0.95" }, RectTransform = { AnchorMin = "0.04 0.41", AnchorMax = "0.96 0.63" } }, WelcomeUI + "_Main", WelcomeUI + "_C2");
            ui.Add(new CuiPanel { Image = { Color = "0.88 0.11 0.20 1" }, RectTransform = { AnchorMin = "0 0", AnchorMax = "0.008 1" } }, WelcomeUI + "_C2");
            ui.Add(new CuiLabel { Text = { Text = "<color=#FF2A42><b>БАЗОВАЯ НАВИГАЦИЯ И ВЫЖИВАНИЕ</b></color>\n▸  <b>/st</b>  —  Интерактивное Дерево Навыков (4 ветки прокачки, 12 перков)\n▸  <b>/home</b>  и  <b>/sethome</b>  —  Меню телепортации по домам (до 3 точек)   |   <b>/bp</b>  —  Рюкзак на 18 слотов\n▸  <b>/remove</b>  —  Быстрое удаление своих построек киянкой   |   <b>/info</b>  —  Открыть это окно", FontSize = 14, Align = TextAnchor.MiddleLeft, Color = "0.90 0.90 0.93 1" }, RectTransform = { AnchorMin = "0.03 0.05", AnchorMax = "0.97 0.95" } }, WelcomeUI + "_C2");

            ui.Add(new CuiPanel { Image = { Color = "0.11 0.11 0.14 0.95" }, RectTransform = { AnchorMin = "0.04 0.16", AnchorMax = "0.96 0.39" } }, WelcomeUI + "_Main", WelcomeUI + "_C3");
            ui.Add(new CuiPanel { Image = { Color = "0.88 0.11 0.20 1" }, RectTransform = { AnchorMin = "0 0", AnchorMax = "0.008 1" } }, WelcomeUI + "_C3");
            ui.Add(new CuiLabel { Text = { Text = "<color=#FF2A42><b>УНИКАЛЬНЫЕ ФИШКИ И ЭКШЕН</b></color>\n▸  <b>/kit</b>  —  24 полных боевых набора с бронёй, обвесами и медициной\n▸  <b>/skin</b>  и  <b>Колёсико мыши (/set)</b>  —  Тысячи скинов с поиском и сохранение 6 готовых сетов экипировки\n▸  <b>/wanted 1..6</b>  и  <b>/racecar</b>  —  Система погони GTA (копы, вертолёты, Брэдли) и гоночные пикапы x2.5", FontSize = 14, Align = TextAnchor.MiddleLeft, Color = "0.90 0.90 0.93 1" }, RectTransform = { AnchorMin = "0.03 0.05", AnchorMax = "0.97 0.95" } }, WelcomeUI + "_C3");

            ui.Add(new CuiButton { Button = { Command = "berries.closewelcome", Color = "0.88 0.11 0.20 1" }, RectTransform = { AnchorMin = "0.33 0.04", AnchorMax = "0.67 0.13" }, Text = { Text = "НАЧАТЬ ВЫЖИВАНИЕ  ▶", FontSize = 13, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" } }, WelcomeUI + "_Main");
            CuiHelper.AddUi(p, ui);
        }
        private object OnEntityTakeDamage(BaseCombatEntity e, HitInfo i)
        {
            if (e == null || i == null) return null; BasePlayer a = i.InitiatorPlayer; if (a == null || !a.userID.IsSteamId()) return null;
            BasePlayer v = e as BasePlayer; if (v != null && v.userID.IsSteamId() && v != a) return true;
            if ((e is BuildingBlock || e is Door || e is DecayEntity) && e.OwnerID != 0 && e.OwnerID != a.userID && !a.IsAdmin) return true; return null;
        }
        private void OnDispenserGather(ResourceDispenser d, BaseEntity e, Item i) { if (i != null) i.amount = Mathf.CeilToInt(i.amount * 3f); }
        private void OnDispenserBonus(ResourceDispenser d, BasePlayer p, Item i) { if (i != null) i.amount = Mathf.CeilToInt(i.amount * 3f); }
        private void OnQuarryGather(MiningQuarry q, Item i) { if (i != null) i.amount = Mathf.CeilToInt(i.amount * 3f); }
        private void OnCollectiblePickup(CollectibleEntity c, BasePlayer p) { if (c?.itemList != null) foreach (var x in c.itemList) x.amount = Mathf.CeilToInt(x.amount * 3f); }
    }
}


