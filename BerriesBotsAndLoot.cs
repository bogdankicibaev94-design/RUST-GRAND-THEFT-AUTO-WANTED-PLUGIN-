using System.Collections.Generic;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("BerriesBotsAndLoot", "HyperX", "1.0.0")]
    public class BerriesBotsAndLoot : RustPlugin
    {
        private readonly HashSet<string> _junk = new HashSet<string> { "can.beans.empty", "can.tuna.empty", "waterjug", "bota.bag", "seed.corn", "seed.pumpkin", "seed.hemp" };

        private void OnServerInitialized()
        {
            foreach (var item in ItemManager.itemList)
            {
                if (item.category == ItemCategory.Resources && item.stackable > 1) item.stackable = Mathf.Max(item.stackable * 5, 5000);
                else if (item.category == ItemCategory.Component && item.stackable > 1) item.stackable = 100;
            }
        }

        private void OnEntitySpawned(BaseNetworkable net)
        {
            var npc = net as NPCPlayer;
            if (npc != null)
            {
                npc.InitializeHealth(110f, 110f);
                return;
            }

            var container = net as LootContainer;
            if (container != null && container.inventory != null)
            {
                timer.Once(0.5f, () =>
                {
                    if (container == null || container.IsDestroyed || container.inventory == null) return;
                    for (int i = container.inventory.itemList.Count - 1; i != -1; i--)
                    {
                        var item = container.inventory.itemList[i];
                        if (_junk.Contains(item.info.shortname)) { item.Remove(); continue; }
                        if (item.info.shortname == "scrap" || item.info.category == ItemCategory.Component)
                            item.amount = Mathf.CeilToInt(item.amount * 2f);
                    }
                });
            }
        }

        private void OnEntityTakeDamage(BaseCombatEntity entity, HitInfo info)
        {
            if (entity is BasePlayer && (entity as BasePlayer).userID.IsSteamId() && info?.Initiator is NPCPlayer)
            {
                info.damageTypes.ScaleAll(0.65f);
            }
        }
    }
}

