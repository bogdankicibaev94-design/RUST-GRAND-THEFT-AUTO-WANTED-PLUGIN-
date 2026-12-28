// Requires: BerriesOwnerAuth
using System;
using System.Collections.Generic;
using Oxide.Core;
using Oxide.Core.Plugins;
using Oxide.Game.Rust.Cui;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("BerriesLoadouts", "HyperX", "1.0.5")]
    [Description("Session-password-gated outfit and armor preset manager")]
    public class BerriesLoadouts : RustPlugin
    {
        private const string DataFileName = "BerriesLoadouts";
        private const string UiName = "BerriesLoadouts.UI";
        private const int SlotCount = 3;
        [PluginReference] private Plugin BerriesOwnerAuth;

        private StoredData _data;
        private readonly HashSet<ulong> _open = new HashSet<ulong>();

        private class StoredData
        {
            public Dictionary<string, PlayerData> Players = new Dictionary<string, PlayerData>();
        }

        private class PlayerData
        {
            public Dictionary<int, OutfitData> Slots = new Dictionary<int, OutfitData>();
        }

        private class OutfitData
        {
            public string Name;
            public string SavedAt;
            public List<LoadoutItemData> Items = new List<LoadoutItemData>();
        }

        private class LoadoutItemData
        {
            public string ShortName;
            public int Amount;
            public ulong Skin;
            public float Condition;
            public int Position;
            public int Container;
            public int Ammo;
            public string AmmoType;
            public List<LoadoutItemData> Mods = new List<LoadoutItemData>();
        }

        private class StagedItem
        {
            public Item Item;
            public ItemContainer OriginalContainer;
            public int OriginalPosition;
        }

        private void Init()
        {
            LoadData();
        }

        private void OnServerInitialized()
        {
            Puts("BerriesLoadouts 1.0.5 loaded. Clothing and non-weapon inventory items are supported.");
        }

        private void Unload()
        {
            foreach (var player in BasePlayer.activePlayerList)
                DestroyUi(player);
            _open.Clear();
            SaveData();
        }

        private void OnPlayerDisconnected(BasePlayer player, string reason)
        {
            if (player != null)
                DestroyUi(player);
        }

        private void LoadData()
        {
            try
            {
                _data = Interface.Oxide.DataFileSystem.ReadObject<StoredData>(DataFileName);
                if (_data == null)
                    _data = new StoredData();
                if (_data.Players == null)
                    _data.Players = new Dictionary<string, PlayerData>();
            }
            catch (Exception ex)
            {
                PrintError("Could not read data file: " + ex.Message);
                _data = new StoredData();
            }
        }

        private void SaveData()
        {
            try
            {
                // Keep the previous valid snapshot as a simple recovery copy.
                if (_data != null)
                    Interface.Oxide.DataFileSystem.WriteObject(DataFileName + ".backup", _data);
                Interface.Oxide.DataFileSystem.WriteObject(DataFileName, _data);
            }
            catch (Exception ex)
            {
                PrintError("Could not write data file: " + ex.Message);
            }
        }

        private PlayerData GetPlayerData(ulong userId, bool create)
        {
            string key = userId.ToString();
            PlayerData playerData;
            if (_data.Players.TryGetValue(key, out playerData))
                return playerData;

            if (!create)
                return null;

            playerData = new PlayerData();
            _data.Players[key] = playerData;
            return playerData;
        }

        private bool IsAuthorized(BasePlayer player)
        {
            if (player == null || !player.IsConnected || BerriesOwnerAuth == null)
                return false;

            object result = BerriesOwnerAuth.Call("IsAuthenticated", player);
            return result is bool && (bool)result;
        }

        private void RequestOwnerLogin(BasePlayer player)
        {
            if (player == null || !player.IsConnected)
                return;

            if (BerriesOwnerAuth == null)
            {
                SendReply(player, "Сервис парольной авторизации не загружен. Обратитесь к владельцу сервера.");
                return;
            }

            BerriesOwnerAuth.Call("OpenPrompt", player, "loadouts");
        }

        private void OnBerriesOwnerAuthenticated(BasePlayer player, string target)
        {
            if (player != null && player.IsConnected && target == "loadouts")
                ToggleUi(player);
        }

        [ChatCommand("loadouts")]
        private void ChatOpen(BasePlayer player, string command, string[] args)
        {
            if (player == null)
                return;

            if (!IsAuthorized(player))
            {
                RequestOwnerLogin(player);
                return;
            }

            ToggleUi(player);
        }

        private void OnPlayerInput(BasePlayer player, InputState input)
        {
            if (player == null || !player.IsConnected || input == null)
                return;

            if (!input.WasJustPressed(BUTTON.FIRE_THIRD))
                return;

            if (!IsAuthorized(player))
            {
                RequestOwnerLogin(player);
                return;
            }

            ToggleUi(player);
        }

        private void ToggleUi(BasePlayer player)
        {
            if (!IsAuthorized(player) || !player.IsConnected)
                return;

            if (_open.Contains(player.userID))
                DestroyUi(player);
            else
                ShowUi(player);
        }

        private void ShowUi(BasePlayer player)
        {
            if (!IsAuthorized(player) || !player.IsConnected) return;
            DestroyUi(player);

            var container = new CuiElementContainer();
            container.Add(new CuiPanel
            {
                Image = { Color = "0.035 0.055 0.045 0.97" },
                RectTransform = { AnchorMin = "0.29 0.22", AnchorMax = "0.71 0.78" },
                CursorEnabled = true
            }, "Overlay", UiName);

            container.Add(new CuiPanel
            {
                Image = { Color = "0.18 0.48 0.27 1" },
                RectTransform = { AnchorMin = "0 0.91", AnchorMax = "1 1" }
            }, UiName);

            AddText(container, UiName, "BERRIES  /  LOADOUTS", 18, "0.04 0.915", "0.72 0.995", TextAnchor.MiddleLeft, "0.82 1 0.84 1");
            AddButton(container, UiName, "berriesloadouts.close", "×", "0.91 0.915", "0.99 0.995", "0.55 0.12 0.12 1", 22);

            AddText(container, UiName, "СОХРАНЕНИЕ КОМПЛЕКТОВ", 15, "0.05 0.82", "0.95 0.90", TextAnchor.MiddleCenter, "0.92 0.96 0.92 1");
            AddText(container, UiName, "Сохраняются броня, одежда и все предметы из хотбара и инвентаря.", 10,
                "0.07 0.75", "0.93 0.82", TextAnchor.MiddleCenter, "0.68 0.76 0.69 1");

            var playerData = GetPlayerData(player.userID, false);
            for (int slot = 1; slot <= SlotCount; slot++)
            {
                OutfitData outfit = null;
                if (playerData != null)
                    playerData.Slots.TryGetValue(slot, out outfit);

                float top = 0.68f - (slot - 1) * 0.205f;
                float bottom = top - 0.17f;
                string min = "0.06 " + bottom.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);
                string max = "0.94 " + top.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);

                container.Add(new CuiPanel
                {
                    Image = { Color = "0.085 0.12 0.095 0.98" },
                    RectTransform = { AnchorMin = min, AnchorMax = max }
                }, UiName);

                string slotTitle = outfit == null
                    ? "СЛОТ " + slot + "  —  ПУСТО"
                    : "СЛОТ " + slot + "  —  " + (string.IsNullOrEmpty(outfit.Name) ? "КОМПЛЕКТ" : outfit.Name.ToUpperInvariant());

                AddText(container, UiName, slotTitle, 13, "0.09 " + (bottom + 0.105f).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture),
                    "0.56 " + (top - 0.015f).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture),
                    TextAnchor.MiddleLeft, "0.88 0.96 0.88 1");

                string detail = outfit == null
                    ? "Здесь пока нет сохранённой экипировки."
                    : outfit.Items.Count + " предмет(ов) • " + outfit.SavedAt;

                AddText(container, UiName, detail, 9,
                    "0.09 " + bottom.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture),
                    "0.57 " + (bottom + 0.095f).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture),
                    TextAnchor.MiddleLeft, "0.62 0.72 0.64 1");

                AddButton(container, UiName, "berriesloadouts.save " + slot, "СОХРАНИТЬ", "0.61 " + (bottom + 0.085f).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture),
                    "0.78 " + (top - 0.02f).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture), "0.16 0.43 0.23 1", 10);

                AddButton(container, UiName, "berriesloadouts.load " + slot, "НАДЕТЬ", "0.80 " + (bottom + 0.085f).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture),
                    "0.93 " + (top - 0.02f).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture), outfit == null ? "0.20 0.22 0.20 1" : "0.27 0.36 0.28 1", 10);
            }

            AddText(container, UiName, "Открыть / закрыть: СКМ    •    Команда: /loadouts", 9,
                "0.05 0.015", "0.95 0.065", TextAnchor.MiddleCenter, "0.48 0.60 0.50 1");

            CuiHelper.AddUi(player, container);
            _open.Add(player.userID);
        }

        private void AddText(CuiElementContainer container, string parent, string text, int size,
            string min, string max, TextAnchor align, string color)
        {
            container.Add(new CuiLabel
            {
                Text = { Text = text, FontSize = size, Align = align, Color = color },
                RectTransform = { AnchorMin = min, AnchorMax = max }
            }, parent);
        }

        private void AddButton(CuiElementContainer container, string parent, string command, string text,
            string min, string max, string color, int size)
        {
            container.Add(new CuiButton
            {
                Button = { Color = color, Command = command },
                RectTransform = { AnchorMin = min, AnchorMax = max },
                Text = { Text = text, FontSize = size, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" }
            }, parent);
        }

        private void DestroyUi(BasePlayer player)
        {
            if (player == null)
                return;

            CuiHelper.DestroyUi(player, UiName);
            _open.Remove(player.userID);
        }

        [ConsoleCommand("berriesloadouts.close")]
        private void CmdClose(ConsoleSystem.Arg arg)
        {
            var player = arg.Player();
            if (IsAuthorized(player))
                DestroyUi(player);
        }

        [ConsoleCommand("berriesloadouts.save")]
        private void CmdSave(ConsoleSystem.Arg arg)
        {
            var player = arg.Player();
            if (!IsAuthorized(player) || !player.IsConnected)
                return;

            int slot;
            if (arg.Args == null || arg.Args.Length < 1 || !int.TryParse(arg.Args[0], out slot) || slot < 1 || slot > SlotCount)
            {
                SendReply(player, "Использование: berriesloadouts.save 1-3");
                return;
            }

            SaveOutfit(player, slot);
            ShowUi(player);
        }

        [ConsoleCommand("berriesloadouts.load")]
        private void CmdLoad(ConsoleSystem.Arg arg)
        {
            var player = arg.Player();
            if (!IsAuthorized(player) || !player.IsConnected)
                return;

            int slot;
            if (arg.Args == null || arg.Args.Length < 1 || !int.TryParse(arg.Args[0], out slot) || slot < 1 || slot > SlotCount)
            {
                SendReply(player, "Использование: berriesloadouts.load 1-3");
                return;
            }

            LoadOutfit(player, slot);
            ShowUi(player);
        }

        private bool IsAllowedLoadoutItem(Item item) { return item != null && item.info != null; }

        private LoadoutItemData PackItem(Item item, int containerType)
        {
            var d = new LoadoutItemData { ShortName = item.info.shortname, Amount = item.amount, Skin = item.skin, Condition = item.hasCondition ? item.condition : 0f, Position = item.position, Container = containerType };
            var gun = item.GetHeldEntity() as BaseProjectile;
            if (gun != null && gun.primaryMagazine != null) { d.Ammo = gun.primaryMagazine.contents; if (gun.primaryMagazine.ammoType != null) d.AmmoType = gun.primaryMagazine.ammoType.shortname; }
            if (item.contents != null && item.contents.itemList != null) foreach (var m in item.contents.itemList) if (m != null && m.info != null) d.Mods.Add(PackItem(m, 0));
            return d;
        }
        private Item UnpackItem(LoadoutItemData e)
        {
            var item = ItemManager.CreateByName(e.ShortName, e.Amount, e.Skin);
            if (item == null) return null;
            if (item.hasCondition && e.Condition > 0f) item.condition = Mathf.Clamp(e.Condition, 0f, item.maxCondition);
            var gun = item.GetHeldEntity() as BaseProjectile;
            if (gun != null && gun.primaryMagazine != null) { if (!string.IsNullOrEmpty(e.AmmoType)) { var ad = ItemManager.FindItemDefinition(e.AmmoType); if (ad != null) gun.primaryMagazine.ammoType = ad; } gun.primaryMagazine.contents = e.Ammo; gun.SendNetworkUpdateImmediate(); }
            if (e.Mods != null && item.contents != null) foreach (var me in e.Mods) { var mi = UnpackItem(me); if (mi != null && !mi.MoveToContainer(item.contents, me.Position, false)) mi.Remove(); }
            return item;
        }
        private void CaptureContainer(ItemContainer container, int containerType, OutfitData outfit)
        {
            if (container == null) return;
            foreach (var item in container.itemList) if (IsAllowedLoadoutItem(item)) outfit.Items.Add(PackItem(item, containerType));
        }

        private void SaveOutfit(BasePlayer player, int slot)
        {
            if (!IsAuthorized(player)) return;
            var outfit = new OutfitData
            {
                Name = "Комплект " + slot,
                SavedAt = DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss")
            };

            CaptureContainer(player.inventory.containerWear, 0, outfit);
            CaptureContainer(player.inventory.containerMain, 1, outfit);
            CaptureContainer(player.inventory.containerBelt, 2, outfit);

            if (outfit.Items.Count == 0)
            {
                SendReply(player, "Нет подходящих предметов для сохранения.");
                return;
            }

            var playerData = GetPlayerData(player.userID, true);
            playerData.Slots[slot] = outfit;
            SaveData();
            SendReply(player, "Комплект " + slot + " сохранён. Предметов: " + outfit.Items.Count + ".");
        }

        private void LoadOutfit(BasePlayer player, int slot)
        {
            if (!IsAuthorized(player)) return;
            var playerData = GetPlayerData(player.userID, false);
            OutfitData outfit;
            if (playerData == null || !playerData.Slots.TryGetValue(slot, out outfit) || outfit == null || outfit.Items == null)
            {
                SendReply(player, "Слот " + slot + " пуст.");
                return;
            }

            var wear = player.inventory.containerWear;
            var main = player.inventory.containerMain;
            var belt = player.inventory.containerBelt;
            if (wear == null || main == null || belt == null)
            {
                SendReply(player, "Инвентарь недоступен.");
                return;
            }

            var targets = new ItemContainer[] { wear, main, belt };
            var stagedOld = new List<StagedItem>();
            var created = new List<Item>();
            var reservedMain = new HashSet<int>();
            foreach (var entry in outfit.Items)
                if (entry != null && entry.Container == 1)
                    reservedMain.Add(entry.Position);

            // Stage current supported items in free main-inventory cells, never touching excluded items.
            var oldAllowed = new List<Item>();
            foreach (var container in targets)
                foreach (var item in new List<Item>(container.itemList))
                    if (IsAllowedLoadoutItem(item))
                        oldAllowed.Add(item);

            var stagingPositions = new List<int>();
            for (int i = 0; i < main.capacity; i++)
            {
                if (reservedMain.Contains(i))
                    continue;
                if (main.GetSlot(i) == null)
                    stagingPositions.Add(i);
            }

            if (stagingPositions.Count < oldAllowed.Count)
            {
                SendReply(player, "Недостаточно свободных ячеек для безопасной замены. Освободи место в основном инвентаре и повтори.");
                return;
            }

            for (int i = 0; i < oldAllowed.Count; i++)
            {
                Item oldItem = oldAllowed[i];
                ItemContainer originalContainer = oldItem.parent;
                int originalPosition = oldItem.position;
                if (!oldItem.MoveToContainer(main, stagingPositions[i], false))
                {
                    RollbackStagedItems(stagedOld);
                    SendReply(player, "Не удалось подготовить инвентарь. Ничего не заменено.");
                    return;
                }
                stagedOld.Add(new StagedItem { Item = oldItem, OriginalContainer = originalContainer, OriginalPosition = originalPosition });
            }

            foreach (var entry in outfit.Items)
            {
                if (entry == null || string.IsNullOrEmpty(entry.ShortName) || entry.Amount < 1 || entry.Container < 0 || entry.Container > 2)
                {
                    RollbackLoadoutInventory(created, stagedOld, targets);
                    SendReply(player, "Сохранение повреждено. Исходные предметы возвращены.");
                    return;
                }

                ItemContainer target = targets[entry.Container];
                Item item = UnpackItem(entry); if (item == null) { RollbackLoadoutInventory(created, stagedOld, targets); SendReply(player, "Ошибка предмета: " + entry.ShortName); return; }

                bool moved = item.MoveToContainer(target, entry.Position, false);
                if (!moved)
                {
                    item.Remove();
                    RollbackLoadoutInventory(created, stagedOld, targets);
                    SendReply(player, "Не удалось разместить предмет " + entry.ShortName + ". Исходный инвентарь возвращён.");
                    return;
                }
                created.Add(item);
            }

            foreach (var staged in stagedOld)
                if (staged.Item != null)
                    staged.Item.Remove();

            player.SendNetworkUpdateImmediate();
            SendReply(player, "Комплект " + slot + " успешно восстановлен. Предметов: " + created.Count + ".");
        }

        private void RollbackLoadoutInventory(List<Item> created, List<StagedItem> stagedOld, ItemContainer[] containers)
        {
            foreach (var item in created)
                if (item != null)
                    item.Remove();
            RollbackStagedItems(stagedOld);
        }

        private void RollbackStagedItems(List<StagedItem> stagedOld)
        {
            for (int i = stagedOld.Count - 1; i >= 0; i--)
            {
                StagedItem staged = stagedOld[i];
                if (staged == null || staged.Item == null || staged.OriginalContainer == null)
                    continue;
                if (!staged.Item.MoveToContainer(staged.OriginalContainer, staged.OriginalPosition, false))
                    staged.Item.MoveToContainer(staged.OriginalContainer);
            }
        }

    }
}


