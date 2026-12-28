using Oxide.Game.Rust.Cui;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("BerriesCore", "HyperX", "4.1.2")]
    [Description("Berries server welcome, live server information, PvE protection and x3 gathering.")]
    public class BerriesCore : RustPlugin
    {
        private const string WelcomeUI = "Berries_Welcome_UI";
        private const string PublicConnectAddress = "edu-rewrite.tun.ply.gg:53520";
        private int _sectionId;

        private readonly string[] _joinMsgs =
        {
            "🌿 <b>{0}</b> присоединился к BERRIES PVE. Добро пожаловать!",
            "⚡ <b>{0}</b> прибыл на остров BERRIES. Удачного выживания!",
            "👋 Встречаем <b>{0}</b>! Осваивайтесь и приятной игры.",
            "🏕️ <b>{0}</b> теперь на сервере. Удачи в исследовании острова!",
            "🚙 <b>{0}</b> подключился к BERRIES. Хорошей игры!"
        };

        private void OnPlayerConnected(BasePlayer p)
        {
            if (p == null) return;

            string msg = string.Format(_joinMsgs[UnityEngine.Random.Range(0, _joinMsgs.Length)], p.displayName);
            Server.Broadcast("<color=#FF2A42>[BERRIES]</color> " + msg);
            timer.Once(3f, () => { if (p != null && p.IsConnected) ShowWelcome(p); });
        }

        [ChatCommand("info")]
        private void CmdInfo(BasePlayer p, string c, string[] a)
        {
            ShowWelcome(p);
        }

        [ConsoleCommand("berries.closewelcome")]
        private void CmdClose(ConsoleSystem.Arg arg)
        {
            BasePlayer p = arg.Player();
            if (p != null) CuiHelper.DestroyUi(p, WelcomeUI);
        }

        private string BuildServerInfo()
        {
            string serverName = string.IsNullOrWhiteSpace(ConVar.Server.hostname)
                ? "BERRIES PVE"
                : ConVar.Server.hostname;

            int online = BasePlayer.activePlayerList == null ? 0 : BasePlayer.activePlayerList.Count;
            int maxPlayers = ConVar.Server.maxplayers;
            int gamePort = ConVar.Server.port;
            int queryPort = ConVar.Server.queryport;
            int mapSize = World.Size;

            return
                "<b>СЕРВЕР:</b> " + serverName + "\n" +
                "<b>ОНЛАЙН:</b> " + online + "/" + maxPlayers + "     <b>РАЗМЕР МИРА:</b> " + mapSize + " м\n" +
                "<b>ПОРТЫ:</b> игровой " + gamePort + " UDP • query " + queryPort + " UDP\n" +
                "<b>ПОДКЛЮЧЕНИЕ:</b> F1 → <color=#9BE7A4>connect " + PublicConnectAddress + "</color>\n" +
                "<b>РЕЖИМ:</b> PvE — урон между игроками блокируется; чужие принадлежащие игрокам постройки защищены.";
        }

        private void ShowWelcome(BasePlayer p)
        {
            if (p == null || !p.IsConnected) return;

            CuiHelper.DestroyUi(p, WelcomeUI);
            _sectionId = 0;
            var ui = new CuiElementContainer();

            ui.Add(new CuiPanel
            {
                Image = { Color = "0.01 0.01 0.02 0.94", FadeIn = 0.2f },
                RectTransform = { AnchorMin = "0 0", AnchorMax = "1 1" },
                CursorEnabled = true
            }, "Overlay", WelcomeUI);

            ui.Add(new CuiPanel
            {
                Image = { Color = "0.06 0.06 0.08 0.99" },
                RectTransform = { AnchorMin = "0.12 0.07", AnchorMax = "0.88 0.93" }
            }, WelcomeUI, WelcomeUI + "_Main");

            ui.Add(new CuiPanel
            {
                Image = { Color = "0.88 0.11 0.20 1" },
                RectTransform = { AnchorMin = "0 0.982", AnchorMax = "0.38 1" }
            }, WelcomeUI + "_Main");

            ui.Add(new CuiLabel
            {
                Text = { Text = "BERRIES <color=#FF2A42>PVE</color>", FontSize = 25, Align = TextAnchor.MiddleLeft, Color = "1 1 1 1" },
                RectTransform = { AnchorMin = "0.04 0.885", AnchorMax = "0.68 0.975" }
            }, WelcomeUI + "_Main");

            ui.Add(new CuiLabel
            {
                Text = { Text = "SERVER INFO  •  LIVE", FontSize = 11, Align = TextAnchor.MiddleRight, Color = "1 0.45 0.50 1" },
                RectTransform = { AnchorMin = "0.68 0.89", AnchorMax = "0.96 0.97" }
            }, WelcomeUI + "_Main");

            AddSection(ui, WelcomeUI + "_Main", "SERVER", BuildServerInfo(), "0.04 0.66", "0.96 0.86");
            AddSection(ui, WelcomeUI + "_Main", "ИГРОВЫЕ ВОЗМОЖНОСТИ",
                "<b>/st</b> — дерево навыков: 4 ветки и 20 навыков.\n" +
                "<b>/home</b> и <b>/sethome</b> — до 3 личных точек дома.\n" +
                "<b>/bp</b> — личное хранилище на 12 слотов. <b>/remove</b> — удаление своих построек молотом в течение 30 секунд после команды.\n" +
                "<b>/skin</b> и <b>/skins</b> — каталог скинов. <b>/cam</b> — настройка дистанции камеры.",
                "0.04 0.38", "0.96 0.64");

            AddSection(ui, WelcomeUI + "_Main", "СИСТЕМЫ BERRIES",
                "<b>РОЗЫСК:</b> уровни 1–6 повышаются за игровые события с NPC. <b>/nowanted</b> отключает или включает розыск для себя.\n" +
                "<b>СБОР:</b> базовые действия по сбору ресурсов дают x3. Размеры стаков настраиваются отдельными серверными плагинами.\n" +
                "<b>ГОНОЧНЫЕ МАШИНЫ:</b> специальные автомобильные механики и усиления доступны через серверные команды владельца.\n" +
                "<b>АДМИНИСТРИРОВАНИЕ:</b> OP-панель и сохранение/загрузка комплектов защищены отдельным паролем; доступ сохраняется до выхода с сервера. Редактор комплектов NPC и серверные команды владельца остаются ограниченными.",
                "0.04 0.10", "0.96 0.36");

            ui.Add(new CuiButton
            {
                Button = { Command = "berries.closewelcome", Color = "0.88 0.11 0.20 1" },
                RectTransform = { AnchorMin = "0.34 0.025", AnchorMax = "0.66 0.085" },
                Text = { Text = "НАЧАТЬ ВЫЖИВАНИЕ  ▶", FontSize = 12, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" }
            }, WelcomeUI + "_Main");

            CuiHelper.AddUi(p, ui);
        }

        private void AddSection(CuiElementContainer ui, string parent, string title, string body, string min, string max)
        {
            string panel = parent + "_Section_" + (++_sectionId).ToString();
            ui.Add(new CuiPanel
            {
                Image = { Color = "0.11 0.11 0.14 0.97" },
                RectTransform = { AnchorMin = min, AnchorMax = max }
            }, parent, panel);

            ui.Add(new CuiPanel
            {
                Image = { Color = "0.88 0.11 0.20 1" },
                RectTransform = { AnchorMin = "0 0", AnchorMax = "0.008 1" }
            }, panel);

            ui.Add(new CuiLabel
            {
                Text = { Text = "<color=#FF2A42><b>" + title + "</b></color>", FontSize = 12, Align = TextAnchor.MiddleLeft, Color = "1 1 1 1" },
                RectTransform = { AnchorMin = "0.025 0.78", AnchorMax = "0.97 0.98" }
            }, panel);

            ui.Add(new CuiLabel
            {
                Text = { Text = body, FontSize = 11, Align = TextAnchor.MiddleLeft, Color = "0.90 0.92 0.95 1" },
                RectTransform = { AnchorMin = "0.025 0.04", AnchorMax = "0.975 0.80" }
            }, panel);
        }

        private object OnEntityTakeDamage(BaseCombatEntity e, HitInfo i)
        {
            if (e == null || i == null) return null;
            BasePlayer attacker = i.InitiatorPlayer;
            if (attacker == null || !attacker.userID.IsSteamId()) return null;

            BasePlayer victim = e as BasePlayer;
            if (victim != null && victim.userID.IsSteamId() && victim != attacker) return true;

            if ((e is BuildingBlock || e is Door || e is DecayEntity) &&
                e.OwnerID != 0 && e.OwnerID != attacker.userID && !attacker.IsAdmin)
                return true;

            return null;
        }

        private void OnDispenserGather(ResourceDispenser d, BaseEntity e, Item i)
        {
            if (i != null) i.amount = Mathf.CeilToInt(i.amount * 3f);
        }

        private void OnDispenserBonus(ResourceDispenser d, BasePlayer p, Item i)
        {
            if (i != null) i.amount = Mathf.CeilToInt(i.amount * 3f);
        }

        private void OnQuarryGather(MiningQuarry q, Item i)
        {
            if (i != null) i.amount = Mathf.CeilToInt(i.amount * 3f);
        }

        private void OnCollectiblePickup(CollectibleEntity c, BasePlayer p)
        {
            if (c?.itemList != null)
                foreach (var item in c.itemList)
                    item.amount = Mathf.CeilToInt(item.amount * 3f);
        }
    }
}