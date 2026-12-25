using UnityEditor;
using UnityEngine;

/// <summary>Run once before making a player build, so the runtime PBR/instancing shader variants are not stripped.</summary>
public static class HollowmereShaderKeepalive
{
    [MenuItem("Tools/Hollowmere/Create PBR Template Materials")]
    public static void Create()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Hollowmere")) AssetDatabase.CreateFolder("Assets", "Hollowmere");
        if (!AssetDatabase.IsValidFolder("Assets/Hollowmere/Resources")) AssetDatabase.CreateFolder("Assets/Hollowmere", "Resources");
        Make("HM_PBRTemplate", false);
        Make("HM_PBRCutoutTemplate", true);
        AssetDatabase.SaveAssets();
    }

    static void Make(string name, bool cutout)
    {
        string path = "Assets/Hollowmere/Resources/" + name + ".mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
        var set = HollowmereArt.Get(HollowmereArt.Surf.Plaster);
        var m = HollowmereArt.NewMaterial(set.albedo, set.normal, set.albedo, set.occlusion, Color.white, cutout);
        // Keywords stay on the asset; the generated textures are assigned at runtime.
        foreach (var p in new[] { "_BaseMap", "_MainTex", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" })
            if (m.HasProperty(p)) m.SetTexture(p, Texture2D.whiteTexture);
        if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", Texture2D.normalTexture);
        AssetDatabase.CreateAsset(m, path);
    }
}