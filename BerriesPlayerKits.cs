using System;
using System.Collections.Generic;
using Oxide.Core;
using Oxide.Game.Rust.Cui;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("BerriesPlayerKits", "HyperX", "1.0.0")]
    [Description("Balanced cooldown kits for the Berries PvE server.")]
    public class BerriesPlayerKits : RustPlugin
    {
        private const string DataName = "BerriesPlayerKits";
        private const string UiName = "Berries_Player_Kits_UI";
        private const int KitCount = 5;

        private class StoredData
        {
            public Dictionary<ulong, Dictionary<string, long>> LastClaims = new Dictionary<ulong, Dictionary<string, long>>();
        }

        private class ItemGrant
        {
            public string ShortName;
            public int Amount;
            public ItemGrant(string shortName, int amount) { ShortName = shortName; Amount = amount; }
        }

        private class KitDefinition
        {
            public string Id;
            public string Name;
            public string Description;
            public string CooldownLabel;
            public long CooldownSeconds;
            public List<ItemGrant> Items = new List<ItemGrant>();
        }

        private StoredData _data;
        private readonly List<KitDefinition> _kits = new List<KitDefinition>
        {
            new KitDefinition
            {
                Id = "starter", Name = "СТАРТОВЫЙ", Description = "Инструменты, факел, бинты и первые ресурсы.",
                CooldownLabel = "24 часа", CooldownSeconds = 86400,
                Items = new List<ItemGrant> { new ItemGrant("stone.pickaxe", 1), new ItemGrant("stonehatchet", 1), new ItemGrant("torch", 1), new ItemGrant("bandage", 6), new ItemGrant("wood", 2000), new ItemGrant("stones", 1000), new ItemGrant("scrap", 50) }
            },
            new KitDefinition
            {
                Id = "harvester", Name = "СБОРЩИК", Description = "Улучшенные инструменты и запас основных ресурсов.",
                CooldownLabel = "8 часов", CooldownSeconds = 28800,
                Items = new List<ItemGrant> { new ItemGrant("pickaxe", 1), new ItemGrant("hatchet", 1), new ItemGrant("wood", 3000), new ItemGrant("stones", 3000), new ItemGrant("metal.ore", 1000), new ItemGrant("sulfur.ore", 500), new ItemGrant("scrap", 100) }
            },
            new KitDefinition
            {
                Id = "medic", Name = "МЕДИК", Description = "Медицинские шприцы, аптечки и защита от радиации.",
                CooldownLabel = "6 часов", CooldownSeconds = 21600,
                Items = new List<ItemGrant> { new ItemGrant("syringe.medical", 6), new ItemGrant("bandage", 10), new ItemGrant("largemedkit", 2), new ItemGrant("antiradpills", 4), new ItemGrant("water.bottle", 2) }
            },
            new KitDefinition
            {
                Id = "hunter", Name = "ОХОТНИК", Description = "Арбалет, лук, стрелы, броня и лечение для вылазок.",
                CooldownLabel = "12 часов", CooldownSeconds = 43200,
                Items = new List<ItemGrant> { new ItemGrant("crossbow", 1), new ItemGrant("arrow.wooden", 128), new ItemGrant("bow.hunting", 1), new ItemGrant("roadsign.jacket", 1), new ItemGrant("roadsign.kilt", 1), new ItemGrant("hoodie", 1), new ItemGrant("pants", 1), new ItemGrant("shoes.boots", 1), new ItemGrant("bandage", 6), new ItemGrant("syringe.medical", 3) }
            },
            new KitDefinition
            {
                Id = "builder", Name = "СТРОИТЕЛЬ", Description = "План строительства, молоток и материалы для базы.",
                CooldownLabel = "12 часов", CooldownSeconds = 43200,
                Items = new List<ItemGrant> { new ItemGrant("building.planner", 1), new ItemGrant("hammer", 1), new ItemGrant("wood", 8000), new ItemGrant("stones", 4000), new ItemGrant("metal.fragments", 1500), new ItemGrant("gears", 10), new ItemGrant("metalpipe", 10) }
            }
        };

        private void Init()
        {
            LoadData();
        }

        private void OnServerInitialized()
        {
            timer.Every(120f, SaveData);
            Puts("BerriesPlayerKits 1.0.0 loaded. Commands: /kit, /kits.");
        }

        private void Unload()
        {
            SaveData();
            foreach (BasePlayer player in BasePlayer.activePlayerList)
                CuiHelper.DestroyUi(player, UiName);
        }

        private void LoadData()
        {
            try
            {
                _data = Interface.Oxide.DataFileSystem.ReadObject<StoredData>(DataName);
            }
            catch (Exception ex)
            {
                PrintWarning("Could not read kit cooldown data: " + ex.Message);
            }

            if (_data == null) _data = new StoredData();
            if (_data.LastClaims == null) _data.LastClaims = new Dictionary<ulong, Dictionary<string, long>>();
        }

        private void SaveData()
        {
            try
            {
                if (_data != null)
                    Interface.Oxide.DataFileSystem.WriteObject(DataName, _data);
            }
            catch (Exception ex)
            {
                PrintError("Could not save kit cooldown data: " + ex.Message);
            }
        }

        private Dictionary<string, long> GetPlayerClaims(ulong userId)
        {
            Dictionary<string, long> claims;
            if (!_data.LastClaims.TryGetValue(userId, out claims) || claims == null)
                _data.LastClaims[userId] = claims = new Dictionary<string, long>();
            return claims;
        }

        private KitDefinition FindKit(string id)
        {
            return _kits.Find(k => string.Equals(k.Id, id, StringComparison.OrdinalIgnoreCase));
        }

        [ChatCommand("kit")]
        private void ChatKit(BasePlayer player, string command, string[] args)
        {
            if (player == null) return;
            OpenUi(player);
        }

        [ChatCommand("kits")]
        private void ChatKits(BasePlayer player, string command, string[] args)
        {
            if (player == null) return;
            OpenUi(player);
        }

        [ConsoleCommand("berriesplayerkits.close")]
        private void CmdClose(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (player != null) CuiHelper.DestroyUi(player, UiName);
        }

        [ConsoleCommand("berriesplayerkits.claim")]
        private void CmdClaim(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (player == null || !player.IsConnected || arg.Args == null || arg.Args.Length != 1) return;
            ClaimKit(player, arg.Args[0]);
            OpenUi(player);
        }

        private long GetRemainingSeconds(BasePlayer player, KitDefinition kit)
        {
            long last;
            if (!GetPlayerClaims(player.userID).TryGetValue(kit.Id, out last) || last <= 0L)
                return 0L;

            long elapsedTicks = DateTime.UtcNow.Ticks - last;
            if (elapsedTicks < 0L) elapsedTicks = 0L;
            long elapsedSeconds = elapsedTicks / TimeSpan.TicksPerSecond;
            return Math.Max(0L, kit.CooldownSeconds - elapsedSeconds);
        }

        private string FormatRemaining(long seconds)
        {
            if (seconds <= 0L) return "ГОТОВ К ВЫДАЧЕ";
            long hours = seconds / 3600L;
            long minutes = (seconds % 3600L) / 60L;
            long secs = seconds % 60L;
            if (hours > 0L)
                return "ПОВТОР ЧЕРЕЗ " + hours + "ч " + minutes.ToString("00") + "м";
            return "ПОВТОР ЧЕРЕЗ " + minutes + "м " + secs.ToString("00") + "с";
        }

        private bool ValidateKit(KitDefinition kit, BasePlayer player)
        {
            foreach (ItemGrant grant in kit.Items)
            {
                if (grant == null || grant.Amount < 1 || ItemManager.FindItemDefinition(grant.ShortName) == null)
                {
                    PrintWarning("Kit " + kit.Id + " contains an invalid item: " + (grant == null ? "null" : grant.ShortName));
                    SendReply(player, "<color=#ff5266>[BERRIES KITS]</color> Набор временно недоступен: ошибка предмета " + (grant == null ? "unknown" : grant.ShortName) + ".");
                    return false;
                }
            }
            return true;
        }

        private bool GiveGrant(BasePlayer player, ItemGrant grant)
        {
            ItemDefinition definition = ItemManager.FindItemDefinition(grant.ShortName);
            if (definition == null) return false;

            int remaining = grant.Amount;
            int stackLimit = Math.Max(1, definition.stackable);
            while (remaining > 0)
            {
                int amount = Math.Min(remaining, stackLimit);
                Item item = ItemManager.CreateByName(grant.ShortName, amount);
                if (item == null)
                {
                    PrintWarning("Failed to create kit item " + grant.ShortName + " x" + amount);
                    return false;
                }
                player.GiveItem(item);
                remaining -= amount;
            }
            return true;
        }

        private void ClaimKit(BasePlayer player, string id)
        {
            KitDefinition kit = FindKit(id);
            if (kit == null)
            {
                SendReply(player, "<color=#ff5266>[BERRIES KITS]</color> Такого набора нет.");
                return;
            }

            long remaining = GetRemainingSeconds(player, kit);
            if (remaining > 0L)
            {
                SendReply(player, "<color=#ff5266>[BERRIES KITS]</color> " + kit.Name + ": " + FormatRemaining(remaining) + ".");
                return;
            }

            if (!ValidateKit(kit, player)) return;

            bool complete = true;
            foreach (ItemGrant grant in kit.Items)
                if (!GiveGrant(player, grant)) complete = false;

            GetPlayerClaims(player.userID)[kit.Id] = DateTime.UtcNow.Ticks;
            SaveData();
            player.SendNetworkUpdateImmediate();

            if (complete)
                SendReply(player, "<color=#ff5266>[BERRIES KITS]</color> Получен набор «" + kit.Name + "». Следующая выдача: " + kit.CooldownLabel + ".");
            else
                SendReply(player, "<color=#ff5266>[BERRIES KITS]</color> Набор выдан частично из-за ошибки создания предмета. Перезагрузка не сбросит задержку.");
            Puts("[BerriesPlayerKits] " + player.UserIDString + " claimed " + kit.Id + "; complete=" + complete);
        }

        private void OpenUi(BasePlayer player)
        {
            if (player == null || !player.IsConnected) return;
            CuiHelper.DestroyUi(player, UiName);

            CuiElementContainer ui = new CuiElementContainer();
            ui.Add(new CuiPanel
            {
                Image = { Color = "0.025 0.027 0.035 0.985" },
                RectTransform = { AnchorMin = "0.20 0.12", AnchorMax = "0.80 0.88" },
                CursorEnabled = true
            }, "Overlay", UiName);
            ui.Add(new CuiPanel
            {
                Image = { Color = "0.68 0.035 0.085 1" },
                RectTransform = { AnchorMin = "0 0.91", AnchorMax = "1 1" }
            }, UiName);
            AddLabel(ui, UiName, "BERRIES  //  НАБОРЫ", 21, "0.04 0.915", "0.76 0.995", TextAnchor.MiddleLeft, "1 1 1 1");
            AddLabel(ui, UiName, "Пять полезных PvE-комплектов. Задержка сохраняется после перезапуска сервера.", 10, "0.04 0.845", "0.96 0.91", TextAnchor.MiddleCenter, "0.72 0.75 0.81 1");
            ui.Add(new CuiButton
            {
                Button = { Color = "0.20 0.035 0.055 1", Command = "berriesplayerkits.close" },
                RectTransform = { AnchorMin = "0.92 0.925", AnchorMax = "0.98 0.985" },
                Text = { Text = "×", FontSize = 20, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" }
            }, UiName);

            float cardHeight = 0.145f;
            float gap = 0.012f;
            float top = 0.81f;
            for (int i = 0; i < _kits.Count; i++)
            {
                KitDefinition kit = _kits[i];
                float ymax = top - i * (cardHeight + gap);
                float ymin = ymax - cardHeight;
                string card = UiName + ".Card." + kit.Id;
                ui.Add(new CuiPanel
                {
                    Image = { Color = "0.075 0.080 0.095 0.99" },
                    RectTransform = { AnchorMin = "0.035 " + F(ymin), AnchorMax = "0.965 " + F(ymax) }
                }, UiName, card);
                ui.Add(new CuiPanel
                {
                    Image = { Color = "0.76 0.045 0.10 1" },
                    RectTransform = { AnchorMin = "0 0", AnchorMax = "0.012 1" }
                }, card);

                AddLabel(ui, card, kit.Name, 14, "0.035 0.55", "0.58 0.92", TextAnchor.MiddleLeft, "1 1 1 1");
                AddLabel(ui, card, kit.Description, 10, "0.035 0.10", "0.74 0.58", TextAnchor.MiddleLeft, "0.72 0.75 0.80 1");
                AddLabel(ui, card, "ЗАДЕРЖКА: " + kit.CooldownLabel, 9, "0.61 0.56", "0.96 0.90", TextAnchor.MiddleRight, "0.66 0.68 0.73 1");

                long remaining = GetRemainingSeconds(player, kit);
                bool ready = remaining <= 0L;
                AddLabel(ui, card, FormatRemaining(remaining), 9, "0.60 0.16", "0.96 0.52", TextAnchor.MiddleRight, ready ? "0.55 0.91 0.62 1" : "0.96 0.62 0.43 1");
                ui.Add(new CuiButton
                {
                    Button = { Color = ready ? "0.62 0.035 0.085 1" : "0.17 0.18 0.21 1", Command = ready ? "berriesplayerkits.claim " + kit.Id : "" },
                    RectTransform = { AnchorMin = "0.77 0.13", AnchorMax = "0.96 0.47" },
                    Text = { Text = ready ? "ПОЛУЧИТЬ" : "НЕДОСТУПЕН", FontSize = 9, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" }
                }, card);
            }

            AddLabel(ui, UiName, "Команда: /kit   •   Предметы попадут в инвентарь или выпадут рядом, если он заполнен.", 9, "0.04 0.015", "0.96 0.065", TextAnchor.MiddleCenter, "0.55 0.58 0.64 1");
            CuiHelper.AddUi(player, ui);
        }

        private void AddLabel(CuiElementContainer ui, string parent, string text, int size, string min, string max, TextAnchor align, string color)
        {
            ui.Add(new CuiLabel
            {
                Text = { Text = text, FontSize = size, Align = align, Color = color },
                RectTransform = { AnchorMin = min, AnchorMax = max }
            }, parent);
        }

        private string F(float value)
        {
            return value.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}