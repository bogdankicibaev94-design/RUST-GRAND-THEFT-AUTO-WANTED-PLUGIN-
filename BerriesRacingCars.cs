using System.Collections.Generic;
using Oxide.Game.Rust.Cui;
using UnityEngine;
namespace Oxide.Plugins
{
    [Info("BerriesRacingCars", "HyperX", "3.1.0")]
    public class BerriesRacingCars : RustPlugin
    {
        private const ulong OwnerUserId = 76561199705997204UL;
        private const string AmphUI = "Berries_Amph_UI";
        private bool CanModifyCar(BasePlayer player, ModularCar car)
        {
            return player != null && car != null &&
                (player.userID == OwnerUserId || (car.OwnerID != 0 && car.OwnerID == player.userID));
        }
        private HashSet<ulong> _armoredCars = new HashSet<ulong>();
        private HashSet<ulong> _amphPlayers = new HashSet<ulong>(); private HashSet<ulong> _camDrivers = new HashSet<ulong>();
        private void OnServerInitialized() => timer.Every(0.05f, () => SuperCarTick());
        private void Unload() { foreach (var p in BasePlayer.activePlayerList) CuiHelper.DestroyUi(p, AmphUI); }
        private void ShowAmphUI(BasePlayer p, bool show)
        {
            if (p == null || !p.IsConnected) return;
            if (!show) { if (_amphPlayers.Remove(p.userID)) CuiHelper.DestroyUi(p, AmphUI); return; }
            if (_amphPlayers.Contains(p.userID)) return;
            _amphPlayers.Add(p.userID);
            CuiHelper.DestroyUi(p, AmphUI);
            var ui = new CuiElementContainer();
            ui.Add(new CuiPanel { Image = { Color = "0.02 0.14 0.22 0.92" }, RectTransform = { AnchorMin = "0.30 0.13", AnchorMax = "0.70 0.19" } }, "Overlay", AmphUI);
            ui.Add(new CuiPanel { Image = { Color = "0.00 0.78 1.00 1" }, RectTransform = { AnchorMin = "0 0.85", AnchorMax = "1 1" } }, AmphUI);
            ui.Add(new CuiLabel { Text = { Text = "РЕЖИМ АМФИБИИ АКТИВИРОВАН • ВЫ ПЛЫВЁТЕ ПО ВОДЕ!", FontSize = 12, Align = TextAnchor.MiddleCenter, Color = "0.85 0.98 1 1" }, RectTransform = { AnchorMin = "0.02 0.05", AnchorMax = "0.98 0.85" } }, AmphUI);
            CuiHelper.AddUi(p, ui);
        }
        [ChatCommand("cam")]
        private void CmdCam(BasePlayer p, string c, string[] a)
        {
            if (p == null) return;
            float dist = (a.Length > 0 && float.TryParse(a[0], out float v)) ? Mathf.Clamp(v, 2f, 15f) : 7.0f;
            p.SendConsoleCommand($"client.camdist {dist}");
            p.SendConsoleCommand("client.camoffset 0,1.5,0");
            SendReply(p, $"<color=#00B0FF>[Berries Camera]</color> Дистанция камеры от 3-го лица установлена на <b>{dist}м</b>!");
        }
        [ChatCommand("race")]
        private void CmdRaceParts(BasePlayer p, string c, string[] a)
        {
            if (p == null) return;
            if (p.userID != OwnerUserId)
            {
                SendReply(p, "<color=#00B0FF>[Berries Racing]</color> Выдача гоночных деталей доступна только владельцу сервера.");
                return;
            }
            string[] parts = { "carburetor3", "crankshaft3", "sparkplug3", "piston3", "valve3" };
            string[] names = { "[ГОНОЧНЫЙ] КАРБЮРАТОР x2.5", "[ГОНОЧНЫЙ] КОЛЕНВАЛ x2.5", "[ГОНОЧНЫЕ] СВЕЧИ x2.5", "[ГОНОЧНЫЕ] ПОРШНИ x2.5", "[ГОНОЧНЫЕ] КЛАПАНЫ x2.5" };
            for (int i = 0; i != parts.Length; i++)
            {
                int amt = (parts[i] == "sparkplug3" || parts[i] == "piston3" || parts[i] == "valve3") ? 4 : 1;
                var item = ItemManager.CreateByName(parts[i], amt);
                if (item != null) { item.name = names[i]; p.GiveItem(item); }
            }
            SendReply(p, "<color=#00B0FF>[Berries Racing]</color> Выданы все 5 <b>Синих Гоночных Деталей x2.5</b>!");
        }
        [ChatCommand("carup")]
        private void CmdCarUp(BasePlayer p, string c, string[] a)
        {
            if (p == null) return;
            var car = p.GetMountedVehicle() as ModularCar;
            if (car == null) { RaycastHit hit; if (Physics.Raycast(p.eyes.HeadRay(), out hit, 8f)) car = hit.GetEntity()?.GetComponentInParent<ModularCar>(); }
            if (car == null) { SendReply(p, "<color=#00B0FF>[Berries Racing]</color> Сядьте в машину или посмотрите на неё!"); return; }
            if (!CanModifyCar(p, car))
            {
                SendReply(p, "<color=#00B0FF>[Berries Racing]</color> Усиливать можно только собственный автомобиль.");
                return;
            }
            UpgradeCar(car);
            SendReply(p, "<color=#00B0FF>[Berries Racing]</color> Модули машины <b>усилены в 3 раза (+70% пулестойкость)</b>!");
        }
        [ChatCommand("carchair")]
        private void CmdCarChair(BasePlayer p, string c, string[] a)
        {
            if (p == null) return;
            ModularCar car = p.GetMountedVehicle() as ModularCar;
            if (car == null)
            {
                float best = 12f;
                foreach (var col in Physics.OverlapSphere(p.transform.position, 12f))
                {
                    var mc = col.GetComponentInParent<ModularCar>();
                    if (mc != null && Vector3.Distance(p.transform.position, mc.transform.position) < best) { best = Vector3.Distance(p.transform.position, mc.transform.position); car = mc; }
                }
            }
            if (car == null) { SendReply(p, "<color=#00B0FF>[Berries Racing]</color> Подойдите ближе к пикапу или сядьте в него!"); return; }
            if (!CanModifyCar(p, car))
            {
                SendReply(p, "<color=#00B0FF>[Berries Racing]</color> Устанавливать кресла можно только в собственный автомобиль.");
                return;
            }
            Vector3[] spots = { new Vector3(-0.48f, 0.42f, -1.15f), new Vector3(0.48f, 0.42f, -1.15f) };
            for (int i = 0; i != 2; i++)
            {
                var chair = GameManager.server.CreateEntity("assets/prefabs/deployable/chair/chair.deployed.prefab", car.transform.position, Quaternion.identity);
                if (chair != null) { chair.Spawn(); chair.SetParent(car, false, false); chair.transform.localPosition = spots[i]; chair.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); chair.SendNetworkUpdateImmediate(); }
            }
            SendReply(p, "<color=#00B0FF>[Berries Racing]</color> В кузов установлены <b>2 боевых кресла</b>!");
        }
        [ChatCommand("racecar")]
        private void CmdRaceCar(BasePlayer p, string c, string[] a) { if (p == null || p.userID != OwnerUserId) return;
            if (p == null) return;
            Vector3 pos = p.transform.position + p.eyes.HeadForward() * 6f; pos.y = TerrainMeta.HeightMap.GetHeight(pos) + 0.8f;
            var car = GameManager.server.CreateEntity("assets/content/vehicles/modularcar/car_chassis_3module.entity.prefab", pos, Quaternion.Euler(0, p.eyes.rotation.eulerAngles.y, 0)) as ModularCar;
            if (car == null) return; car.Spawn();
            car.TryAddModule(ItemManager.CreateByName("vehicle.1mod.cockpit.with.engine"), 0);
            car.TryAddModule(ItemManager.CreateByName("vehicle.2mod.flatbed"), 1);
            timer.Once(0.3f, () =>
            {
                if (car == null || car.IsDestroyed) return;
                UpgradeCar(car);
                var eng = car.GetComponentInChildren<VehicleModuleEngine>();
                var inv = eng?.GetContainer()?.inventory;
                if (inv != null)
                {
                    inv.Clear();
                    string[] parts = { "carburetor3", "crankshaft3", "sparkplug3", "piston3", "valve3" };
                    for (int i = 0; i != inv.capacity; i++) { string pt = parts[i % parts.Length]; var it = ItemManager.CreateByName(pt, 1); if (it != null) { it.name = "[ГОНОЧНАЯ ДЕТАЛЬ x2.5]"; if (!it.MoveToContainer(inv, i)) it.MoveToContainer(inv); } }
                }
                var fuel = car.GetFuelSystem() as EntityFuelSystem;
                if (fuel != null) { var fItem = ItemManager.CreateByName("lowgradefuel", 500); if (fItem != null) fItem.MoveToContainer(fuel.GetFuelContainer().inventory); }
            });
            SendReply(p, "<color=#00B0FF>[Berries Racing]</color> Заспавнен <b>Суперкар-Пикап Амфибия x2.5</b>!");
        }
        private void UpgradeCar(ModularCar car) { _armoredCars.Add(car.net.ID.Value); foreach (var mod in car.AttachedModuleEntities) if (mod != null) { mod.InitializeHealth(mod.MaxHealth() * 3f, mod.MaxHealth() * 3f); mod.SendNetworkUpdateImmediate(); } }
        private void SuperCarTick()
        {
            var activeDrivers = new HashSet<ulong>();
            foreach (var p in BasePlayer.activePlayerList)
            {
                var car = p.GetMountedVehicle() as ModularCar;
                if (car == null || car.GetDriver() != p)
                {
                    ShowAmphUI(p, false);
                    if (_camDrivers.Remove(p.userID)) { p.SendConsoleCommand("client.camdist 2.5"); p.SendConsoleCommand("client.camoffset 0,1,0"); }
                    continue;
                }
                var inv = car.GetComponentInChildren<VehicleModuleEngine>()?.GetContainer()?.inventory; if (inv == null) continue;
                bool hasRace = false;
                foreach (var it in inv.itemList) if (it.name != null && it.name.Contains("ГОНОЧН")) { hasRace = true; it.condition = it.maxCondition; }
                if (!hasRace) { ShowAmphUI(p, false); continue; }
                activeDrivers.Add(p.userID);
                if (_camDrivers.Add(p.userID)) { p.SendConsoleCommand("client.camdist 7.0"); p.SendConsoleCommand("client.camoffset 0,1.5,0"); }
                var rb = car.GetComponent<Rigidbody>(); if (rb == null) continue;
                rb.mass = 15000f; rb.centerOfMass = new Vector3(0f, -0.75f, 0f);
                bool gas = p.serverInput.IsDown(BUTTON.FORWARD), back = p.serverInput.IsDown(BUTTON.BACKWARD);
                bool left = p.serverInput.IsDown(BUTTON.LEFT), right = p.serverInput.IsDown(BUTTON.RIGHT);
                float waterY = TerrainMeta.WaterMap.GetHeight(car.transform.position);
                bool inWater = waterY > TerrainMeta.HeightMap.GetHeight(car.transform.position) + 0.3f && car.transform.position.y < waterY + 0.8f;
                ShowAmphUI(p, inWater);
                if (inWater)
                {
                    car.engineController?.FinishStartingEngine();
                    Vector3 pos = car.transform.position;
                    if (pos.y < waterY - 0.15f) { pos.y = Mathf.Lerp(pos.y, waterY - 0.05f, 0.35f); car.transform.position = pos; }
                    rb.velocity = new Vector3(rb.velocity.x, 0f, rb.velocity.z);
                    float turn = (right ? 1.8f : 0f) - (left ? 1.8f : 0f);
                    if (turn != 0f) car.transform.Rotate(0f, turn, 0f);
                    float wspd = gas ? 30f : (back ? -14f : 0f);
                    Vector3 wv = car.transform.forward * wspd;
                    rb.velocity = new Vector3(Mathf.Lerp(rb.velocity.x, wv.x, 0.25f), 0f, Mathf.Lerp(rb.velocity.z, wv.z, 0.25f));
                    continue;
                }
                if (gas || back)
                {
                    car.engineController?.FinishStartingEngine();
                    float spd = gas ? 36f : -16f;
                    float upLift = rb.velocity.y;
                    RaycastHit slopeHit;
                    if (gas && Physics.Raycast(car.transform.position + Vector3.up * 0.8f, car.transform.forward, out slopeHit, 4.5f, LayerMask.GetMask("Terrain", "World", "Construction")))
                    {
                        if (slopeHit.collider.gameObject.layer == LayerMask.NameToLayer("Terrain")) upLift = 18f;
                        else
                        {
                            float launchFwd = Random.Range(55f, 85f);
                            float launchUp = Random.Range(22f, 32f);
                            rb.velocity = (car.transform.forward * launchFwd) + (Vector3.up * launchUp);
                            Effect.server.Run("assets/bundled/prefabs/fx/impacts/metal/metal1.prefab", slopeHit.point);
                            SendReply(p, "<color=#00B0FF>[ТРАМПЛИН-КАТАПУЛЬТА]</color> Полёт на 200 метров вперёд!");
                            continue;
                        }
                    }
                    if (rb.velocity.y > 4f || rb.velocity.y < -4f)
                    {
                        float airTurn = (right ? 1.5f : 0f) - (left ? 1.5f : 0f);
                        if (airTurn != 0f) car.transform.Rotate(0f, airTurn, 0f);
                        continue;
                    }
                    Vector3 tv = car.transform.forward * spd;
                    rb.velocity = new Vector3(Mathf.Lerp(rb.velocity.x, tv.x, 0.35f), upLift, Mathf.Lerp(rb.velocity.z, tv.z, 0.35f));
                }
                foreach (var col in Physics.OverlapSphere(car.transform.position + car.transform.forward * 2.8f, 2.5f))
                {
                    var tree = col.GetComponentInParent<TreeEntity>();
                    if (tree != null && !tree.IsDestroyed) { tree.Kill(BaseNetworkable.DestroyMode.Gib); continue; }
                    var ent = col.GetComponentInParent<BaseCombatEntity>();
                    if (ent != null && !ent.IsDestroyed && ent != car && !(ent is BasePlayer) && (ent is LootContainer || ent.ShortPrefabName.Contains("sign") || ent.ShortPrefabName.Contains("barricade") || ent.ShortPrefabName.Contains("pole"))) ent.Kill();
                }
            }
        }
        private void OnEntityTakeDamage(BaseCombatEntity e, HitInfo info) { if (e != null && info != null) { var car = e as ModularCar ?? e.GetComponentInParent<ModularCar>(); if (car != null && _armoredCars.Contains(car.net.ID.Value)) { if (info.damageTypes.Has(Rust.DamageType.Collision) || info.damageTypes.Has(Rust.DamageType.Blunt)) info.damageTypes.ScaleAll(0f); else info.damageTypes.ScaleAll(0.30f); } } }
    }
}




