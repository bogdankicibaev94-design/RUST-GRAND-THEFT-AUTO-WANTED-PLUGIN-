using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class BerriesWantedBundleBuilder
{
    private const string PrefabFolder = "Assets/BerriesWanted/Prefabs";
    private const string OutputFolder = "Build/AssetBundles";
    private const string BundleName = "BerriesWantedModels.bundle";

    private static readonly string[] ProfileNames =
    {
        "BW_SpecialForces",
        "BW_EnhancedPolice",
        "BW_Sniper",
        "BW_Arctic",
        "BW_Heavy"
    };

    [MenuItem("Berries Wanted/Build Windows AssetBundle")]
    public static void BuildWindows()
    {
        string[] assetPaths = new string[ProfileNames.Length];

        for (int i = 0; i < ProfileNames.Length; i++)
        {
            string path = PrefabFolder + "/" + ProfileNames[i] + ".prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);

            if (prefab == null)
            {
                throw new InvalidOperationException(
                    "Missing prefab: " + path +
                    ". Import and rig all five profile prefabs before building.");
            }

            SkinnedMeshRenderer[] renderers =
                prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);

            if (renderers == null || renderers.Length == 0)
            {
                throw new InvalidOperationException(
                    "Prefab has no SkinnedMeshRenderer: " + path);
            }

            assetPaths[i] = path;
        }

        Directory.CreateDirectory(OutputFolder);

        AssetBundleBuild build = new AssetBundleBuild
        {
            assetBundleName = BundleName,
            assetNames = assetPaths
        };

        AssetBundleManifest manifest = BuildPipeline.BuildAssetBundles(
            OutputFolder,
            new[] { build },
            BuildAssetBundleOptions.ChunkBasedCompression,
            BuildTarget.StandaloneWindows64);

        if (manifest == null)
            throw new InvalidOperationException("Unity BuildPipeline returned no AssetBundleManifest.");

        string outputPath = Path.Combine(OutputFolder, BundleName);
        if (!File.Exists(outputPath))
            throw new FileNotFoundException("AssetBundle output was not created.", outputPath);

        Debug.Log("[BerriesWanted] AssetBundle built: " + Path.GetFullPath(outputPath));
        EditorUtility.RevealInFinder(Path.GetFullPath(outputPath));
    }
}
