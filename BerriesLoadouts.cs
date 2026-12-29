using System;
using System.Collections.Generic;
using Oxide.Core;
using Oxide.Game.Rust.Cui;
using UnityEngine;
using UnityEngine.UI;

namespace Oxide.Plugins
{
    [Info("BerriesLoadouts", "HyperX", "1.1.0")]
    [Description("Berries outfit and armor preset manager")]
    public class BerriesLoadouts : RustPlugin
    {
        private const string DataFileName = "BerriesLoadouts";
        private const string UiName = "BerriesLoadouts.UI";
        private const int SlotCount = 8;

        private StoredData _data;
        private readonly HashSet<ulong> _open = new HashSet<ulong>();
        private readonly Dictionary<ulong, string> _pendingNames = new Dictionary<ulong, string>();
        private readonly Dictionary<ulong, int> _confirmOverwrite = new Dictionary<ulong, int>();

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
            Puts("BerriesLoadouts 1.1.0 loaded. Eight scrollable named slots with overwrite confirmation and direct inventory replacement.");
        }

        private void Unload()
        {
            foreach (var player in BasePlayer.activePlayerList)
                DestroyUi(player);
            _open.Clear();
            SaveData();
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

        [ChatCommand("loadouts")]
        private void ChatOpen(BasePlayer player, string command, string[] args)
        {
            if (player != null)
                ToggleUi(player);
        }

        private void OnPlayerInput(BasePlayer player, InputState input)
        {
            if (player == null || !player.IsConnected || input == null)
                return;

            if (input.WasJustPressed(BUTTON.FIRE_THIRD))
                ToggleUi(player);
        }

        private void ToggleUi(BasePlayer player)
        {
            if (player == null || !player.IsConnected)
                return;

            if (_open.Contains(player.userID))
                DestroyUi(player);
            else
                ShowUi(player);
        }

        private void ShowUi(BasePlayer player)
        {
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
            AddText(container, UiName, "Название нового комплекта:", 9, "0.05 0.765", "0.38 0.82", TextAnchor.MiddleLeft, "0.68 0.76 0.69 1");

            string pendingName;
            if (!_pendingNames.TryGetValue(player.userID, out pendingName)) pendingName = string.Empty;
            container.Add(new CuiElement
            {
                Name = UiName + ".NameInput",
                Parent = UiName,
                Components =
                {
                    new CuiImageComponent { Color = "0.08 0.12 0.10 1" },
                    new CuiInputFieldComponent
                    {
                        Text = pendingName,
                        FontSize = 11,
                        Align = TextAnchor.MiddleLeft,
                        Color = "1 1 1 1",
                        CharsLimit = 32,
                        IsPassword = false,
                        NeedsKeyboard = true,
                        Command = "berriesloadouts.name"
                    },
                    new CuiRectTransformComponent
                    {
                        AnchorMin = "0.39 0.765",
                        AnchorMax = "0.95 0.82"
                    }
                }
            });

            int confirmSlot;
            bool hasConfirm = _confirmOverwrite.TryGetValue(player.userID, out confirmSlot);
            if (hasConfirm)
            {
                AddText(container, UiName, "ВНИМАНИЕ: слот " + confirmSlot + " занят. Подтверждение удалит старый комплект и заменит его новым.",
                    9, "0.05 0.715", "0.95 0.76", TextAnchor.MiddleCenter, "1 0.32 0.30 1");
                AddButton(container, UiName, "berriesloadouts.savecancel", "ОТМЕНА ПЕРЕЗАПИСИ",
                    "0.72 0.665", "0.95 0.71", "0.42 0.12 0.12 1", 9);
            }
            else
            {
                AddText(container, UiName, "Сохраняются броня, одежда, хотбар и инвентарь. Ниже — 8 прокручиваемых слотов.",
                    9, "0.05 0.715", "0.95 0.76", TextAnchor.MiddleCenter, "0.68 0.76 0.69 1");
            }

            container.Add(new CuiElement
            {
                Name = UiName + ".Scroll",
                Parent = UiName,
                Components =
                {
                    new CuiImageComponent { Color = "0.025 0.04 0.03 0.35" },
                    new CuiScrollViewComponent
                    {
                        ContentTransform = new CuiRectTransform
                        {
                            AnchorMin = "0 0.98",
                            AnchorMax = "1 0.98",
                            OffsetMin = "0 -1040",
                            OffsetMax = "0 0",
                            Pivot = "0.5 1"
                        },
                        Vertical = true,
                        Horizontal = false,
                        MovementType = ScrollRect.MovementType.Clamped,
                        Elasticity = 0.18f,
                        Inertia = true,
                        DecelerationRate = 0.3f,
                        ScrollSensitivity = 24f,
                        VerticalScrollbar = new CuiScrollbar { AutoHide = false, Size = 18 }
                    },
                    new CuiRectTransformComponent
                    {
                        AnchorMin = "0.04 0.09",
                        AnchorMax = "0.96 0.70",
                        Pivot = "0.5 1"
                    }
                }
            });

            string scrollContent = UiName + ".Scroll___Content";
            var playerData = GetPlayerData(player.userID, false);
            for (int slot = 1; slot <= SlotCount; slot++)
            {
                OutfitData outfit = null;
                if (playerData != null)
                    playerData.Slots.TryGetValue(slot, out outfit);

                int rowTop = -12 - (slot - 1) * 126;
                int rowBottom = rowTop - 112;
                string rowName = UiName + ".Slot." + slot;

                container.Add(new CuiPanel
                {
                    Image = { Color = slot % 2 == 0 ? "0.075 0.105 0.085 0.98" : "0.09 0.13 0.105 0.98" },
                    RectTransform =
                    {
                        AnchorMin = "0 1",
                        AnchorMax = "1 1",
                        OffsetMin = "0 " + rowBottom,
                        OffsetMax = "0 " + rowTop
                    }
                }, scrollContent, rowName);

                string slotTitle = outfit == null
                    ? "СЛОТ " + slot + "  —  ПУСТО"
                    : "СЛОТ " + slot + "  —  " + (string.IsNullOrEmpty(outfit.Name) ? "КОМПЛЕКТ" : outfit.Name.ToUpperInvariant());

                AddText(container, rowName, slotTitle, 12, "0.025 0.54", "0.55 0.96",
                    TextAnchor.MiddleLeft, "0.90 0.97 0.90 1");

                string detail = outfit == null
                    ? "Пустой слот — можно сохранить текущий инвентарь."
                    : (outfit.Items == null ? 0 : outfit.Items.Count) + " предмет(ов) • " + outfit.SavedAt;

                AddText(container, rowName, detail, 9, "0.025 0.08", "0.57 0.50",
                    TextAnchor.MiddleLeft, "0.62 0.72 0.64 1");

                bool awaitingThisSlot = hasConfirm && confirmSlot == slot;
                if (awaitingThisSlot)
                {
                    AddButton(container, rowName, "berriesloadouts.saveconfirm " + slot, "ПОДТВЕРДИТЬ ЗАМЕНУ",
                        "0.60 0.53", "0.96 0.92", "0.58 0.15 0.13 1", 9);
                }
                else
                {
                    AddButton(container, rowName, "berriesloadouts.save " + slot, "СОХРАНИТЬ",
                        "0.60 0.53", "0.77 0.92", "0.16 0.43 0.23 1", 9);
                }

                AddButton(container, rowName, "berriesloadouts.load " + slot, "НАДЕТЬ",
                    "0.79 0.53", "0.96 0.92", outfit == null ? "0.20 0.22 0.20 1" : "0.27 0.36 0.28 1", 9);
            }

            AddText(container, UiName, "Прокручивай список вниз • Открыть / закрыть: СКМ • /loadouts", 9,
                "0.05 0.015", "0.95 0.06", TextAnchor.MiddleCenter, "0.48 0.60 0.50 1");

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
            if (player != null)
                DestroyUi(player);
        }

        [ConsoleCommand("berriesloadouts.name")]
        private void CmdName(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (player == null || !player.IsConnected) return;

            string name = arg.Args == null || arg.Args.Length == 0 ? string.Empty : string.Join(" ", arg.Args);
            name = name.Replace("\n", " ").Replace("\r", " ").Trim();
            if (name.Length > 32) name = name.Substring(0, 32);
            _pendingNames[player.userID] = name;
            SendReply(player, string.IsNullOrEmpty(name) ? "Название очищено. Будет использовано имя по умолчанию." : "Название комплекта: " + name);
        }

        [ConsoleCommand("berriesloadouts.save")]
        private void CmdSave(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (player == null || !player.IsConnected) return;

            int slot;
            if (arg.Args == null || arg.Args.Length < 1 || !int.TryParse(arg.Args[0], out slot) || slot < 1 || slot > SlotCount)
            {
                SendReply(player, "Использование: berriesloadouts.save 1-8");
                return;
            }

            PlayerData playerData = GetPlayerData(player.userID, false);
            OutfitData existing;
            if (playerData != null && playerData.Slots.TryGetValue(slot, out existing) && existing != null)
            {
                _confirmOverwrite[player.userID] = slot;
                SendReply(player, "Слот " + slot + " уже занят. Подтверди перезапись — старый комплект будет заменён.");
                ShowUi(player);
                return;
            }

            SaveOutfit(player, slot);
            ShowUi(player);
        }

        [ConsoleCommand("berriesloadouts.saveconfirm")]
        private void CmdSaveConfirm(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (player == null || !player.IsConnected) return;

            int slot;
            int pendingSlot;
            if (arg.Args == null || arg.Args.Length < 1 ||
                !int.TryParse(arg.Args[0], out slot) ||
                !_confirmOverwrite.TryGetValue(player.userID, out pendingSlot) ||
                pendingSlot != slot || slot < 1 || slot > SlotCount)
            {
                SendReply(player, "Подтверждение перезаписи не найдено. Повтори сохранение.");
                ShowUi(player);
                return;
            }

            _confirmOverwrite.Remove(player.userID);
            SaveOutfit(player, slot);
            ShowUi(player);
        }

        [ConsoleCommand("berriesloadouts.savecancel")]
        private void CmdSaveCancel(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (player == null || !player.IsConnected) return;
            _confirmOverwrite.Remove(player.userID);
            ShowUi(player);
        }

        [ConsoleCommand("berriesloadouts.load")]
        private void CmdLoad(ConsoleSystem.Arg arg)
        {
            var player = arg.Player();
            if (player == null || !player.IsConnected)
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
            string customName;
            if (!_pendingNames.TryGetValue(player.userID, out customName) || string.IsNullOrWhiteSpace(customName))
                customName = "Комплект " + slot;

            var outfit = new OutfitData
            {
                Name = customName.Trim(),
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
            _pendingNames.Remove(player.userID);
            _confirmOverwrite.Remove(player.userID);
            SendReply(player, "Комплект «" + outfit.Name + "» сохранён в слоте " + slot + ". Предметов: " + outfit.Items.Count + ".");
        }

        private void LoadOutfit(BasePlayer player, int slot)
        {
            PlayerData playerData = GetPlayerData(player.userID, false);
            OutfitData outfit;
            if (playerData == null || !playerData.Slots.TryGetValue(slot, out outfit) || outfit == null || outfit.Items == null)
            {
                SendReply(player, "Слот " + slot + " пуст.");
                return;
            }

            ItemContainer wear = player.inventory.containerWear;
            ItemContainer main = player.inventory.containerMain;
            ItemContainer belt = player.inventory.containerBelt;
            if (wear == null || main == null || belt == null)
            {
                SendReply(player, "Инвентарь недоступен.");
                return;
            }

            ItemContainer[] targets = new ItemContainer[] { wear, main, belt };
            var created = new List<Item>();
            var oldAllowed = new List<Item>();

            // First reconstruct every saved item while the current inventory is still intact.
            foreach (LoadoutItemData entry in outfit.Items)
            {
                if (entry == null || string.IsNullOrEmpty(entry.ShortName) || entry.Amount < 1 ||
                    entry.Container < 0 || entry.Container > 2)
                {
                    foreach (Item createdItem in created)
                        if (createdItem != null) createdItem.Remove();
                    SendReply(player, "Сохранение повреждено. Текущий инвентарь не изменён.");
                    return;
                }

                Item item = UnpackItem(entry);
                if (item == null)
                {
                    foreach (Item createdItem in created)
                        if (createdItem != null) createdItem.Remove();
                    SendReply(player, "Не удалось создать предмет " + entry.ShortName + ". Текущий инвентарь не изменён.");
                    return;
                }
                created.Add(item);
            }

            // The player explicitly asked for replacement: no temporary free-slot requirement.
            foreach (ItemContainer container in targets)
            {
                if (container == null || container.itemList == null) continue;
                foreach (Item item in new List<Item>(container.itemList))
                    if (IsAllowedLoadoutItem(item))
                        oldAllowed.Add(item);
            }

            foreach (Item oldItem in oldAllowed)
                if (oldItem != null)
                    oldItem.Remove();

            int placed = 0;
            int droppedOrOverflowed = 0;
            for (int i = 0; i < outfit.Items.Count; i++)
            {
                LoadoutItemData entry = outfit.Items[i];
                Item item = created[i];
                if (item == null) continue;

                ItemContainer target = targets[entry.Container];
                bool moved = target != null && item.MoveToContainer(target, entry.Position, false);
                if (!moved && main != null)
                    moved = item.MoveToContainer(main);

                if (moved)
                {
                    placed++;
                    continue;
                }

                // GiveItem uses Rust's normal overflow/drop handling instead of refusing the set.
                player.GiveItem(item);
                droppedOrOverflowed++;
            }

            player.SendNetworkUpdateImmediate();
            SendReply(player, "Комплект «" + outfit.Name + "» восстановлен. Размещено: " + placed +
                ". Передано через переполнение инвентаря: " + droppedOrOverflowed + ".");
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


