using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Client;
using UnityEngine;

[Info("BerriesWantedClient")]
public class BerriesWantedClient : CarbonClientPlugin
{
    private const string BundleFileName = "BerriesWantedModels.bundle";
    private const BaseEntity.Flags MarkerFlag = BaseEntity.Flags.Reserved13;
    private AssetBundle _bundle;
    private readonly Dictionary<string, Replacement> _active = new Dictionary<string, Replacement>();
    private readonly HashSet<int> _missingAssetWarnings = new HashSet<int>();

    private sealed class Replacement
    {
        public BaseEntity Entity;
        public GameObject Instance;
        public SkinnedMeshRenderer[] NativeRenderers;
        public bool[] NativeEnabled;
    }

    public override void OnInit()
    {
        try
        {
            string root = Path.GetFullPath(Path.Combine(
                Application.dataPath, "..", "BepInEx", "carbon", "BerriesWanted", "models"));
            string bundlePath = Path.Combine(root, BundleFileName);

            if (!File.Exists(bundlePath))
            {
                Log("Model bundle not found: " + bundlePath + ". Native Rust scientist visuals remain active.");
                return;
            }

            _bundle = AssetBundle.LoadFromFile(bundlePath);
            if (_bundle == null)
            {
                Log("AssetBundle.LoadFromFile returned null. Native visuals remain active.");
                return;
            }

            Log("Loaded model bundle: " + bundlePath);
        }
        catch (Exception ex)
        {
            Log("Model bundle initialization failed: " + ex);
        }
    }

    [Command("bw.visuals")]
    public string VisualStatus(Arg arg)
    {
        return "BerriesWantedClient | Bundle loaded: " + (_bundle != null) +
               " | Active custom NPC visuals: " + _active.Count +
               " | Asset warnings: " + _missingAssetWarnings.Count;
    }

    // Patched from BaseNetworkable.ClientSpawn by the hook manifest.
    public void OnEntitySpawned(BaseNetworkable networkable)
    {
        try
        {
            BaseEntity entity = networkable as BaseEntity;
            if (entity == null || !entity.HasFlag(MarkerFlag)) return;

            BasePlayer npc = entity as BasePlayer;
            if (npc == null) return;

            string key = entity.net == null ? entity.GetInstanceID().ToString() : entity.net.ID.ToString();
            if (_active.ContainsKey(key)) return;

            if (_bundle == null)
            {
                WarnOnce(0, "Wanted NPC marker received, but the model AssetBundle is not loaded.");
                return;
            }

            int profileId = ReadProfileId(entity);
            string assetName = GetAssetName(profileId);
            if (string.IsNullOrEmpty(assetName))
            {
                WarnOnce(profileId, "No model asset mapping exists for profile " + profileId + ".");
                return;
            }

            GameObject prefab = _bundle.LoadAsset<GameObject>(assetName);
            if (prefab == null)
            {
                WarnOnce(profileId, "Bundle does not contain GameObject asset '" + assetName + "'.");
                return;
            }

            Transform[] nativeBones = npc.GetComponentsInChildren<Transform>(true);
            SkinnedMeshRenderer[] nativeRenderers = npc.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (nativeBones == null || nativeBones.Length == 0 || nativeRenderers == null || nativeRenderers.Length == 0)
            {
                WarnOnce(profileId, "NPC rig or native skinned renderers were not found; keeping the original model.");
                return;
            }

            GameObject instance = UnityEngine.Object.Instantiate(prefab);
            instance.name = "BerriesWanted_" + assetName;
            instance.transform.SetParent(npc.transform, false);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;

            if (!RebindBones(instance, nativeBones))
            {
                UnityEngine.Object.Destroy(instance);
                WarnOnce(profileId, "Model bone names do not match the Rust scientist rig; keeping the original model.");
                return;
            }

            // The original Rust NPC Animator drives the native skeleton.
            // A second Animator on the replacement prefab would compete with it.
            Animator[] replacementAnimators = instance.GetComponentsInChildren<Animator>(true);
            for (int i = 0; i < replacementAnimators.Length; i++)
            {
                if (replacementAnimators[i] != null)
                    replacementAnimators[i].enabled = false;
            }

            bool[] nativeEnabled = new bool[nativeRenderers.Length];
            for (int i = 0; i < nativeRenderers.Length; i++)
            {
                nativeEnabled[i] = nativeRenderers[i] != null && nativeRenderers[i].enabled;
                if (nativeRenderers[i] != null) nativeRenderers[i].enabled = false;
            }

            _active[key] = new Replacement
            {
                Entity = entity,
                Instance = instance,
                NativeRenderers = nativeRenderers,
                NativeEnabled = nativeEnabled
            };

            Log("Replaced wanted NPC visual. net=" + key + " profile=" + profileId + " asset=" + assetName);
        }
        catch (Exception ex)
        {
            Log("NPC visual replacement failed: " + ex);
        }
    }

    private void Update()
    {
        if (_active.Count == 0) return;

        List<string> stale = null;
        foreach (KeyValuePair<string, Replacement> entry in _active)
        {
            Replacement replacement = entry.Value;
            if (replacement == null || replacement.Entity == null || replacement.Entity.IsDestroyed)
            {
                if (stale == null) stale = new List<string>();
                stale.Add(entry.Key);
            }
        }

        if (stale == null) return;
        for (int i = 0; i < stale.Count; i++)
        {
            Replacement replacement;
            if (!_active.TryGetValue(stale[i], out replacement)) continue;
            RestoreNativeRenderers(replacement);
            if (replacement.Instance != null)
                UnityEngine.Object.Destroy(replacement.Instance);
            _active.Remove(stale[i]);
        }
    }

    private static void RestoreNativeRenderers(Replacement replacement)
    {
        if (replacement == null || replacement.NativeRenderers == null || replacement.NativeEnabled == null)
            return;

        int count = Math.Min(replacement.NativeRenderers.Length, replacement.NativeEnabled.Length);
        for (int i = 0; i < count; i++)
        {
            if (replacement.NativeRenderers[i] != null)
                replacement.NativeRenderers[i].enabled = replacement.NativeEnabled[i];
        }
    }

    private static int ReadProfileId(BaseEntity entity)
    {
        int value = 0;
        if (entity.HasFlag(BaseEntity.Flags.Reserved14)) value |= 1;
        if (entity.HasFlag(BaseEntity.Flags.Reserved15)) value |= 2;
        if (entity.HasFlag(BaseEntity.Flags.Reserved16)) value |= 4;
        return value;
    }

    private static string GetAssetName(int profileId)
    {
        switch (profileId)
        {
            case 1: return "BW_SpecialForces";
            case 2: return "BW_EnhancedPolice";
            case 3: return "BW_Sniper";
            case 4: return "BW_Arctic";
            case 5: return "BW_Heavy";
            default: return null;
        }
    }

    private bool RebindBones(GameObject instance, Transform[] nativeBones)
    {
        var byName = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
        var ambiguousNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < nativeBones.Length; i++)
        {
            Transform bone = nativeBones[i];
            if (bone == null || string.IsNullOrEmpty(bone.name)) continue;

            if (byName.ContainsKey(bone.name))
            {
                ambiguousNames.Add(bone.name);
                byName.Remove(bone.name);
                continue;
            }

            if (!ambiguousNames.Contains(bone.name))
                byName.Add(bone.name, bone);
        }

        SkinnedMeshRenderer[] renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        if (renderers == null || renderers.Length == 0) return false;

        for (int r = 0; r < renderers.Length; r++)
        {
            SkinnedMeshRenderer renderer = renderers[r];
            if (renderer == null) return false;

            Transform[] sourceBones = renderer.bones;
            if (sourceBones == null || sourceBones.Length == 0) return false;

            Transform[] mappedBones = new Transform[sourceBones.Length];
            for (int i = 0; i < sourceBones.Length; i++)
            {
                Transform sourceBone = sourceBones[i];
                if (sourceBone == null ||
                    ambiguousNames.Contains(sourceBone.name) ||
                    !byName.TryGetValue(sourceBone.name, out mappedBones[i]))
                    return false;
            }

            renderer.bones = mappedBones;
            if (renderer.rootBone != null)
            {
                Transform mappedRoot;
                if (ambiguousNames.Contains(renderer.rootBone.name) ||
                    !byName.TryGetValue(renderer.rootBone.name, out mappedRoot)) return false;
                renderer.rootBone = mappedRoot;
            }
        }

        return true;
    }

    private void WarnOnce(int profileId, string message)
    {
        if (_missingAssetWarnings.Add(profileId)) Log(message);
    }

    public override void OnUninit()
    {
        foreach (KeyValuePair<string, Replacement> entry in _active)
        {
            Replacement replacement = entry.Value;
            if (replacement == null) continue;

            RestoreNativeRenderers(replacement);

            if (replacement.Instance != null)
                UnityEngine.Object.Destroy(replacement.Instance);
        }

        _active.Clear();
        if (_bundle != null)
        {
            _bundle.Unload(false);
            _bundle = null;
        }
    }
}
