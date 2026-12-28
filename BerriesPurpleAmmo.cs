using System.Collections.Generic;
using Oxide.Game.Rust.Cui;
using UnityEngine;
namespace Oxide.Plugins
{
    [Info("BerriesPurpleAmmo", "HyperX", "2.0.1")]
    public class BerriesPurpleAmmo : RustPlugin
    {
        private const ulong OwnerUserId = 76561199705997204UL;
        private const string HudId = "Berries_PurpleAmmo_HUD";
        private HashSet<ulong> _hasPurple = new HashSet<ulong>();
        private void OnServerInitialized() => timer.Every(0.5f, () => { foreach (var p in BasePlayer.activePlayerList) UpdateHud(p); });
        private void Unload() { foreach (var p in BasePlayer.activePlayerList) CuiHelper.DestroyUi(p, HudId); }
        [ChatCommand("purp")]
        private void CmdPurp(BasePlayer p, string c, string[] a)
        {
            if (p == null) return;
            if (p.userID != OwnerUserId)
            {
                SendReply(p, "<color=#D500F9>[Berries Ammo]</color> Выдача специальных патронов доступна только владельцу сервера.");
                return;
            }
            var item = ItemManager.CreateByName("ammo.rifle.explosive", 250, 0UL);
            if (item != null) { item.name = "ФИОЛЕТОВЫЕ РАКЕТНЫЕ ПАТРОНЫ 5.56"; p.GiveItem(item); }
            _hasPurple.Add(p.userID);
            UpdateHud(p);
            SendReply(p, "<color=#D500F9>[Berries Ammo]</color> Выдано <b>250 Фиолетовых Ракетных Патронов</b>! Зарядите через <b>R</b>.");
        }
        private void UpdateHud(BasePlayer p)
        {
            if (p == null || !p.IsConnected) return;
            CuiHelper.DestroyUi(p, HudId);
            if (!_hasPurple.Contains(p.userID)) return;
            var proj = p.GetActiveItem()?.GetHeldEntity() as BaseProjectile;
            if (proj == null || proj.primaryMagazine?.ammoType?.shortname != "ammo.rifle.explosive") return;
            int cnt = proj.primaryMagazine.contents;
            var ui = new CuiElementContainer();
            ui.Add(new CuiPanel { Image = { Color = "0 0 0 0" }, RectTransform = { AnchorMin = "0.298 0.008", AnchorMax = "0.343 0.098" } }, "Hud", HudId);
            ui.Add(new CuiPanel { Image = { Color = "0.04 0.04 0.05 0.88", Sprite = "assets/content/ui/uibackgroundblur-ingamemenu.png" }, RectTransform = { AnchorMin = "0.05 0.22", AnchorMax = "0.95 0.98" } }, HudId, HudId + "_Box");
            ui.Add(new CuiPanel { Image = { Color = "0.35 0.08 0.55 1" }, RectTransform = { AnchorMin = "0.41 0.16", AnchorMax = "0.59 0.22" } }, HudId + "_Box");
            ui.Add(new CuiPanel { Image = { Color = "0.55 0.12 0.85 1" }, RectTransform = { AnchorMin = "0.39 0.24", AnchorMax = "0.61 0.56" } }, HudId + "_Box");
            ui.Add(new CuiPanel { Image = { Color = "0.72 0.20 0.98 1" }, RectTransform = { AnchorMin = "0.42 0.56", AnchorMax = "0.58 0.66" } }, HudId + "_Box");
            ui.Add(new CuiPanel { Image = { Color = "0.88 0.35 1.00 1" }, RectTransform = { AnchorMin = "0.44 0.66", AnchorMax = "0.56 0.80" } }, HudId + "_Box");
            ui.Add(new CuiPanel { Image = { Color = "0.95 0.65 1.00 1" }, RectTransform = { AnchorMin = "0.47 0.80", AnchorMax = "0.53 0.88" } }, HudId + "_Box");
            ui.Add(new CuiLabel { Text = { Text = $"{cnt}", FontSize = 10, Align = TextAnchor.MiddleCenter, Color = "0.88 0.45 1 1" }, RectTransform = { AnchorMin = "0 0", AnchorMax = "1 0.22" } }, HudId);
            CuiHelper.AddUi(p, ui);
        }
        private void OnPlayerAttack(BasePlayer attacker, HitInfo info)
        {
            if (attacker == null || info == null || !_hasPurple.Contains(attacker.userID)) return;
            var proj = attacker.GetActiveItem()?.GetHeldEntity() as BaseProjectile;
            if (proj == null || proj.primaryMagazine?.ammoType?.shortname != "ammo.rifle.explosive") return;
            Vector3 hitPos = info.HitPositionWorld;
            if (hitPos == Vector3.zero) return;
            Effect.server.Run("assets/bundled/prefabs/fx/survey_explosion.prefab", hitPos);
            var rocket = GameManager.server.CreateEntity("assets/prefabs/ammo/rocket/rocket_basic.prefab", hitPos, Quaternion.identity) as TimedExplosive;
            if (rocket != null) { rocket.creatorEntity = attacker; rocket.Spawn(); rocket.Explode(); }
        }
    }
}

