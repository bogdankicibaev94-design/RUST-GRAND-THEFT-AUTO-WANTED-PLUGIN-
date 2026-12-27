using System.Collections.Generic;
namespace Oxide.Plugins
{
    [Info("BerriesStacksX2", "HyperX", "1.0.0")]
    public class BerriesStacksX2 : RustPlugin
    {
        private Dictionary<int, int> _orig = new Dictionary<int, int>();
        private void OnServerInitialized()
        {
            foreach (var def in ItemManager.itemList)
            {
                if (def == null || def.stackable <= 1) continue;
                if (!_orig.ContainsKey(def.itemid)) _orig[def.itemid] = def.stackable;
                def.stackable = _orig[def.itemid] * 2;
            }
            Puts($"[BerriesStacksX2] Стаки всех {_orig.Count} стакающихся предметов увеличены ровно в 2 раза (x2)!");
        }
        private void Unload()
        {
            foreach (var def in ItemManager.itemList)
                if (def != null && _orig.ContainsKey(def.itemid)) def.stackable = _orig[def.itemid];
        }
    }
}
