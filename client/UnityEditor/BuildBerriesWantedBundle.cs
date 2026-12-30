using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class BerriesWantedBundleBuilder
{
    private const string SourceFolder = "Assets/BerriesWanted/Source";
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

    private static string ProjectRoot
    {
        get { return Directory.GetParent(Application.dataPath).FullName; }
    }

    private static string FullProjectPath(string relativePath)
    {
        return Path.Combine(ProjectRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
    }

    [MenuItem("Berries Wanted/Build Windows AssetBundle")]
    public static void BuildWindows()
    {
        Directory.CreateDirectory(FullProjectPath(PrefabFolder));
        Directory.CreateDirectory(FullProjectPath(OutputFolder));
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        List<string> assetPaths = new List<string>();

        for (int i = 0; i < ProfileNames.Length; i++)
        {
            string profile = ProfileNames[i];
            string prefabPath = PrefabFolder + "/" + profile + ".prefab";
            string sourcePath = SourceFolder + "/" + profile + ".fbx";

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null && File.Exists(FullProjectPath(sourcePath)))
            {
                prefab = CreatePrefabFromFbx(profile, sourcePath, prefabPath);
            }

            if (prefab == null)
            {
                if (i == 0)
                {
                    throw new InvalidOperationException(
                        "The required first profile is missing. Expected either " +
                        sourcePath + " or " + prefabPath);
                }

                Debug.LogWarning(
                    "[BerriesWanted] Optional profile not present yet; skipped: " + profile);
                continue;
            }

            ValidateSkinnedModel(prefab, prefabPath);
            assetPaths.Add(prefabPath);
        }

        if (assetPaths.Count == 0)
            throw new InvalidOperationException("No valid BerriesWanted model prefabs were found.");

        AssetBundleBuild build = new AssetBundleBuild
        {
            assetBundleName = BundleName,
            assetNames = assetPaths.ToArray()
        };

        AssetBundleManifest manifest = BuildPipeline.BuildAssetBundles(
            FullProjectPath(OutputFolder),
            new[] { build },
            BuildAssetBundleOptions.ChunkBasedCompression,
            BuildTarget.StandaloneWindows64);

        if (manifest == null)
            throw new InvalidOperationException("Unity BuildPipeline returned no AssetBundleManifest.");

        string outputPath = FullProjectPath(Path.Combine(OutputFolder, BundleName));
        if (!File.Exists(outputPath))
            throw new FileNotFoundException("AssetBundle output was not created.", outputPath);

        Debug.Log("[BerriesWanted] Profiles included: " + string.Join(", ", assetPaths.ToArray()));
        Debug.Log("[BerriesWanted] AssetBundle built: " + Path.GetFullPath(outputPath));
        EditorUtility.RevealInFinder(Path.GetFullPath(outputPath));
    }

    private static GameObject CreatePrefabFromFbx(
        string profile,
        string sourcePath,
        string prefabPath)
    {
        AssetDatabase.ImportAsset(
            sourcePath,
            ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);

        GameObject importedModel = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
        if (importedModel == null)
            throw new InvalidOperationException("Unity could not import FBX: " + sourcePath);

        ValidateSkinnedModel(importedModel, sourcePath);

        GameObject instance = PrefabUtility.InstantiatePrefab(importedModel) as GameObject;
        if (instance == null)
            instance = UnityEngine.Object.Instantiate(importedModel);

        instance.name = profile;
        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
        UnityEngine.Object.DestroyImmediate(instance);

        if (savedPrefab == null)
            throw new InvalidOperationException("Could not save generated prefab: " + prefabPath);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Debug.Log("[BerriesWanted] Created prefab from FBX: " + prefabPath);

        return AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
    }

    private static void ValidateSkinnedModel(GameObject model, string sourcePath)
    {
        SkinnedMeshRenderer[] renderers =
            model.GetComponentsInChildren<SkinnedMeshRenderer>(true);

        if (renderers == null || renderers.Length == 0)
            throw new InvalidOperationException(
                "No SkinnedMeshRenderer found in " + sourcePath +
                ". The model must be rigged before it can replace an animated NPC.");

        int validRenderers = 0;
        for (int i = 0; i < renderers.Length; i++)
        {
            SkinnedMeshRenderer renderer = renderers[i];
            if (renderer == null || renderer.sharedMesh == null ||
                renderer.bones == null || renderer.bones.Length == 0)
                continue;

            bool allBonesPresent = true;
            for (int b = 0; b < renderer.bones.Length; b++)
            {
                if (renderer.bones[b] == null)
                {
                    allBonesPresent = false;
                    break;
                }
            }

            if (allBonesPresent) validRenderers++;
        }

        if (validRenderers == 0)
            throw new InvalidOperationException(
                "SkinnedMeshRenderer exists but no renderer has a valid mesh and bone list: " +
                sourcePath);
    }
}
