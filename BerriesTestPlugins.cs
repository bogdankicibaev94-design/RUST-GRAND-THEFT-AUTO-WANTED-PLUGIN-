using System;
using Oxide.Core;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("BerriesTestPlugins", "HyperX", "1.3.1")]
    [Description("Tests Arctic and Naval scientist suits without changing native NPC prefabs.")]
    public class BerriesTestPlugins : RustPlugin
    {
        private const ulong OwnerUserId = 76561199705997204UL;
        private const string OilRigPrefab = "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_oilrig.prefab";
        private const string ArcticPrefab = "assets/rust.ai/agents/npcplayer/humannpc/scientist/scientistnpc_patrol_arctic.prefab";

        private HumanNPC currentNpc;
        private Timer cleanupTimer;

        [ChatCommand("btest")]
        private void CmdBTest(BasePlayer player, string command, string[] args)
        {
            if (player == null || player.userID != OwnerUserId) return;

            if (args == null || args.Length == 0 || args[0].ToLowerInvariant() == "help")
            {
                SendReply(player, "Команды: /btest naval | /btest arctic | /btest cleanup");
                return;
            }

            string mode = args[0].ToLowerInvariant();

            if (mode == "cleanup")
            {
                CleanupCurrent();
                SendReply(player, "Тестовый NPC удалён.");
                return;
            }

            if (mode == "naval")
            {
                SpawnSuitTest(player, "NAVAL", OilRigPrefab, "hazmatsuit_scientist_naval");
                return;
            }

            if (mode == "arctic")
            {
                SpawnSuitTest(player, "ARCTIC", ArcticPrefab, "hazmatsuit_scientist_arctic");
                return;
            }

            SendReply(player, "Неизвестный режим. Используй /btest help");
        }

        private void SpawnSuitTest(BasePlayer player, string label, string prefab, string suitShortname)
        {
            CleanupCurrent();

            Vector3 position = player.transform.position + player.transform.forward * 5f;
            HumanNPC npc = GameManager.server.CreateEntity(prefab, position, Quaternion.identity) as HumanNPC;

            if (npc == null)
            {
                Puts("[BTEST " + label + "] ОШИБКА: CreateEntity не вернул HumanNPC.");
                return;
            }

            npc.enableSaving = false;
            npc.Spawn();
            currentNpc = npc;

            Puts("========== BTEST SUIT TEST: " + label + " ==========");
            Puts("[BTEST " + label + "] SPAWN: net=" + (npc.net != null) +
                " | id=" + (npc.net != null ? npc.net.ID.ToString() : "нет") +
                " | prefab=" + prefab);

            LogWear(npc, label, "до замены");

            timer.Once(0.5f, () =>
            {
                if (!IsValid(npc)) return;

                ApplySuit(npc, label, suitShortname);
                npc.SendNetworkUpdateImmediate();
                LogWear(npc, label, "сразу после замены");

                timer.Once(3f, () =>
                {
                    if (!IsValid(npc))
                    {
                        Puts("[BTEST " + label + "] CHECK +3s: NPC уже отсутствует.");
                        return;
                    }

                    Puts("[BTEST " + label + "] CHECK +3s: NPC существует | position=" + npc.transform.position);
                    LogWear(npc, label, "через 3 секунды");
                });
            });

            cleanupTimer = timer.Once(45f, () =>
            {
                if (currentNpc == npc) CleanupCurrent();
                Puts("[BTEST " + label + "] Автоочистка завершена.");
            });

            Puts("========== END BTEST SUIT TEST: " + label + " ==========");
        }

        private void ApplySuit(HumanNPC npc, string label, string shortname)
        {
            if (npc.inventory == null || npc.inventory.containerWear == null)
            {
                Puts("[BTEST " + label + "] ОШИБКА: контейнер одежды недоступен.");
                return;
            }

            Item item = ItemManager.CreateByName(shortname, 1);

            if (item == null)
            {
                Puts("[BTEST " + label + "] ОШИБКА: ItemManager не создал предмет " + shortname);
                return;
            }

            npc.inventory.containerWear.Clear();

            if (!item.MoveToContainer(npc.inventory.containerWear))
            {
                Puts("[BTEST " + label + "] ОШИБКА: предмет создан, но не перемещён в containerWear.");
                item.Remove();
                return;
            }

            Puts("[BTEST " + label + "] ЗАМЕНА УСПЕШНА: " + shortname);
        }

        private void LogWear(HumanNPC npc, string label, string stage)
        {
            if (!IsValid(npc) || npc.inventory == null || npc.inventory.containerWear == null)
            {
                Puts("[BTEST CLOTHING] " + label + " | " + stage + " | контейнер недоступен.");
                return;
            }

            Puts("[BTEST CLOTHING] " + label + " | " + stage + " | BEGIN");

            foreach (Item item in npc.inventory.containerWear.itemList)
            {
                if (item == null || item.info == null) continue;

                string displayName = item.info.displayName != null
                    ? item.info.displayName.english
                    : "нет названия";

                Puts("[BTEST CLOTHING] item=" + item.info.shortname +
                    " | itemID=" + item.info.itemid +
                    " | skinID=" + item.skin +
                    " | name=" + displayName +
                    " | amount=" + item.amount);
            }

            Puts("[BTEST CLOTHING] " + label + " | " + stage + " | END");
        }

        private bool IsValid(HumanNPC npc)
        {
            return npc != null && !npc.IsDestroyed;
        }

        private void CleanupCurrent()
        {
            if (cleanupTimer != null)
            {
                cleanupTimer.Destroy();
                cleanupTimer = null;
            }

            if (IsValid(currentNpc))
                currentNpc.Kill();

            currentNpc = null;
        }

        private void Unload()
        {
            CleanupCurrent();
        }

        // BERRIES_ROAD_SCAN_V1
        private void OnServerInitialized() { timer.Once(8f, BerriesRoadScan); }
        private void BerriesRoadScan() { Puts("========== BERRIES ROAD SCAN =========="); try { var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static; var prop = typeof(TerrainMeta).GetProperty("Path", flags); object root = prop != null ? prop.GetValue(null, null) : null; if (root == null) { var field = typeof(TerrainMeta).GetField("Path", flags); if (field != null) root = field.GetValue(null); } if (root == null) { Puts("[BROAD] TerrainMeta.Path не найден или равен null."); return; } Puts("[BROAD] Корневой тип: " + root.GetType().FullName); var seen = new System.Collections.Generic.HashSet<int>(); var points = new System.Collections.Generic.HashSet<Vector3>(); BerriesRoadWalk(root, "TerrainMeta.Path", 0, seen, points); Puts("[BROAD] Уникальных координат Vector3: " + points.Count); int shown = 0; foreach (Vector3 v in points) { if (shown >= 40) break; Puts("[BROAD POINT] X=" + v.x.ToString("F1") + " Y=" + v.y.ToString("F1") + " Z=" + v.z.ToString("F1")); shown++; } Puts("[BROAD] Показано координат: " + shown + " из " + points.Count); } catch (Exception ex) { Puts("[BROAD] ОШИБКА: " + ex.GetType().Name + ": " + ex.Message); } finally { Puts("========== END BERRIES ROAD SCAN =========="); } }
        private bool BerriesRoadRelevant(string n) { return n.IndexOf("road", System.StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("path", System.StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("main", System.StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("side", System.StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("trail", System.StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("point", System.StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("node", System.StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("spline", System.StringComparison.OrdinalIgnoreCase) >= 0; }
        private void BerriesRoadWalk(object obj, string label, int depth, System.Collections.Generic.HashSet<int> seen, System.Collections.Generic.HashSet<Vector3> points) { if (obj == null || depth > 7) return; if (obj is Vector3) { points.Add((Vector3)obj); return; } Type t = obj.GetType(); if (t.IsPrimitive || t.IsEnum || obj is string || obj is UnityEngine.Object) return; int key = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj); if (!seen.Add(key)) return; if (obj is System.Collections.IEnumerable) { int count = 0; foreach (object item in (System.Collections.IEnumerable)obj) { count++; if (item != null) BerriesRoadWalk(item, label + "[" + count + "]", depth + 1, seen, points); if (count >= 50000) break; } if (BerriesRoadRelevant(label)) Puts("[BROAD LIST] " + label + " | тип=" + t.FullName + " | элементов=" + count); return; } var fs = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic; foreach (var f in t.GetFields(fs)) { if (f.IsStatic) continue; if (f.FieldType == typeof(Vector3) || typeof(System.Collections.IEnumerable).IsAssignableFrom(f.FieldType) || BerriesRoadRelevant(f.Name)) { try { BerriesRoadWalk(f.GetValue(obj), label + "." + f.Name, depth + 1, seen, points); } catch { } } } foreach (var p in t.GetProperties(fs)) { if (!p.CanRead || p.GetIndexParameters().Length != 0) continue; if (p.PropertyType == typeof(Vector3) || typeof(System.Collections.IEnumerable).IsAssignableFrom(p.PropertyType) || BerriesRoadRelevant(p.Name)) { try { BerriesRoadWalk(p.GetValue(obj, null), label + "." + p.Name, depth + 1, seen, points); } catch { } } } }

    }
}