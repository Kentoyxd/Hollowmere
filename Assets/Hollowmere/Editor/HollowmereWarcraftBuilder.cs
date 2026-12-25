using UnityEditor;
using UnityEngine;

public static class HollowmereWarcraftBuilder
{
    const string PrefabsFolder = "Assets/Hollowmere/Prefabs";
    const string ResourcesFolder = "Assets/Hollowmere/Resources";
    const string BakedFolder = "Assets/Hollowmere/Baked";
    static int bakedCount;

    static readonly string[] AllKeys =
    {
        "peasant", "footman", "rifleman", "sorceress", "priest", "mortar", "gryphon", "dragonhawk", "hero",
        "townhall", "barracks", "aviary", "farm", "lumbermill", "tower", "smithy", "chapel",
        "gold", "tree",
        "bullet", "orb", "shell", "hammer", "fire",
        "ring", "beam"
    };

    static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Hollowmere"))
            AssetDatabase.CreateFolder("Assets", "Hollowmere");
        if (!AssetDatabase.IsValidFolder(HollowmereModelFactory.MaterialsFolder))
            AssetDatabase.CreateFolder("Assets/Hollowmere", "Materials");
        if (!AssetDatabase.IsValidFolder(PrefabsFolder))
            AssetDatabase.CreateFolder("Assets/Hollowmere", "Prefabs");
        if (!AssetDatabase.IsValidFolder(ResourcesFolder))
            AssetDatabase.CreateFolder("Assets/Hollowmere", "Resources");
    }

    // The selection ring and health bars are recreated by HollowmereView at runtime.
    static void StripRuntimeChildren(GameObject go)
    {
        for (int i = go.transform.childCount - 1; i >= 0; i--)
        {
            Transform c = go.transform.GetChild(i);
            if (c.name == "SelectionRing" || c.name.StartsWith("WorldBar")) Object.DestroyImmediate(c.gameObject);
        }
    }

    static void Save(Object asset, string extension)
    {
        if (asset == null || EditorUtility.IsPersistent(asset)) return;
        AssetDatabase.CreateAsset(asset, BakedFolder + "/baked_" + (bakedCount++) + extension);
    }

    static void SaveGenerated(GameObject go)
    {
        foreach (var filter in go.GetComponentsInChildren<MeshFilter>(true)) Save(filter.sharedMesh, ".asset");
        foreach (var renderer in go.GetComponentsInChildren<Renderer>(true))
            foreach (var material in renderer.sharedMaterials)
            {
                if (material == null || EditorUtility.IsPersistent(material)) continue;
                foreach (var property in material.GetTexturePropertyNames()) Save(material.GetTexture(property), ".asset");
                Save(material, ".mat");
            }
    }

    [MenuItem("Tools/Hollowmere/Build Articulated Prefabs & Theme")]
    public static void BuildArticulatedPrefabsAndTheme()
    {
        EnsureFolders();
        HollowmereModelFactory.ClearCache();
        // generated meshes, textures and materials must be saved as assets or a prefab cannot keep them
        AssetDatabase.DeleteAsset(BakedFolder);
        AssetDatabase.CreateFolder("Assets/Hollowmere", "Baked");
        bakedCount = 0;

        int builtCount = 0;
        int fbxCount = 0;
        var builtPrefabs = new System.Collections.Generic.Dictionary<string, GameObject>();

        for (int i = 0; i < AllKeys.Length; i++)
        {
            string key = AllKeys[i];
            bool shell = key == "farm" || key == "lumbermill" || key == "tower" || key == "smithy" || key == "chapel";
            bool fromFbx = !shell;
            GameObject instance = shell ? Hollowmere.BuildingShell(key) : HollowmereFbx.Build(key);
            if (instance == null) { fromFbx = false; instance = HollowmereModelFactory.Build(key); }
            if (instance == null) continue;

            HollowmereUpgrade.Apply(instance, key); // the same new models the game shows
            StripRuntimeChildren(instance);
            SaveGenerated(instance);

            string prefabPath = PrefabsFolder + "/" + key + ".prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
            Object.DestroyImmediate(instance);
            builtCount++;
            if (fromFbx) fbxCount++;
            if (saved != null) builtPrefabs[key] = saved;
        }

        string themePath = ResourcesFolder + "/HollowmereTheme.asset";
        HollowmereTheme theme = AssetDatabase.LoadAssetAtPath<HollowmereTheme>(themePath);
        if (theme == null)
        {
            theme = ScriptableObject.CreateInstance<HollowmereTheme>();
            AssetDatabase.CreateAsset(theme, themePath);
        }

        theme.EnsurePopulated();
        foreach (var kv in builtPrefabs) theme.SetPrefab(kv.Key, kv.Value);
        EditorUtility.SetDirty(theme);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[HollowmereWarcraftBuilder] Rebuilt " + builtCount + " prefabs (" + fbxCount + " from FBX, " + (builtCount - fbxCount) + " procedural) and updated " + themePath);
    }
}