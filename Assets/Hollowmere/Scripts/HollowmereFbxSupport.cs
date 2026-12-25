using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Loads the articulated FBX models from Resources/HollowmereModels/&lt;key&gt;.fbx and turns them into
/// game-ready objects: HM materials (so team colour + glow keep working), colliders and HollowmereView.
/// Node names inside the FBX (Body, Head, ArmL, ArmR, Weapon, LegL, LegR, WingL, WingR, Turret, Flag,
/// Glow, CarryGold, CarryWood) are what HollowmereView animates, and parts whose name contains
/// team/banner/cape/shield/roof/crest/tunic/flag are tinted with the team colour.
/// Returns null when no FBX exists for a key, so callers can fall back to HollowmereModelFactory.
/// </summary>
public static class HollowmereFbx
{
    public const string ResourcesPath = "HollowmereModels/";

    struct MatDef
    {
        public string hex; public float metallic, smoothness, boost; public bool emissive;
        public MatDef(string h, float m, float s, bool e, float b) { hex = h; metallic = m; smoothness = s; emissive = e; boost = b; }
    }

    static readonly Dictionary<string, MatDef> Mats = new Dictionary<string, MatDef>
    {
        { "skin", new MatDef("e2b48a", 0f, 0.3f, false, 0f) },
        { "leather", new MatDef("5e3b22", 0.05f, 0.35f, false, 0f) },
        { "darkLeather", new MatDef("382214", 0.05f, 0.3f, false, 0f) },
        { "wood", new MatDef("7a4e28", 0f, 0.28f, false, 0f) },
        { "steel", new MatDef("9aa4b0", 0.78f, 0.65f, false, 0f) },
        { "darkSteel", new MatDef("464d56", 0.72f, 0.55f, false, 0f) },
        { "goldMetal", new MatDef("eab83e", 0.85f, 0.72f, false, 0f) },
        { "clothWhite", new MatDef("ebe6d8", 0f, 0.25f, false, 0f) },
        { "teamDefault", new MatDef("2b63d1", 0.1f, 0.4f, false, 0f) },
        { "beard", new MatDef("8d4a24", 0f, 0.25f, false, 0f) },
        { "hair", new MatDef("4a2e18", 0f, 0.3f, false, 0f) },
        { "eye", new MatDef("14120f", 0f, 0.6f, false, 0f) },
        { "rope", new MatDef("a08a5a", 0f, 0.2f, false, 0f) },
        { "arcaneRobe", new MatDef("38245e", 0.05f, 0.35f, false, 0f) },
        { "holyGlow", new MatDef("ffe875", 0f, 0.5f, true, 1.8f) },
        { "arcaneGlow", new MatDef("b85cff", 0f, 0.5f, true, 1.8f) },
        { "gryphonFeather", new MatDef("9e7a48", 0.05f, 0.32f, false, 0f) },
        { "lionFur", new MatDef("c99848", 0.05f, 0.3f, false, 0f) },
        { "stormGlow", new MatDef("66d9ff", 0f, 0.5f, true, 1.9f) },
        { "dragonScales", new MatDef("b83828", 0.25f, 0.48f, false, 0f) },
        { "dragonBelly", new MatDef("e6a856", 0.1f, 0.4f, false, 0f) },
        { "fireGlow", new MatDef("ff7a1a", 0f, 0.5f, true, 2.0f) },
        { "stone", new MatDef("7c8288", 0.05f, 0.28f, false, 0f) },
        { "darkStone", new MatDef("4b5056", 0.05f, 0.25f, false, 0f) },
        { "plaster", new MatDef("d6ccb8", 0f, 0.22f, false, 0f) },
        { "timber", new MatDef("5a381d", 0f, 0.28f, false, 0f) },
        { "windowGlow", new MatDef("ffd66b", 0f, 0.4f, true, 1.5f) },
        { "aviaryGlow", new MatDef("7be3ff", 0f, 0.5f, true, 1.7f) },
        { "mineRock", new MatDef("5c5852", 0.05f, 0.25f, false, 0f) },
        { "mineDark", new MatDef("292622", 0f, 0.2f, false, 0f) },
        { "goldOre", new MatDef("ffd23f", 0.88f, 0.78f, true, 1.25f) },
        { "treeBark", new MatDef("54361d", 0f, 0.22f, false, 0f) },
        { "leafDark", new MatDef("245724", 0f, 0.28f, false, 0f) },
        { "leafMid", new MatDef("34742d", 0f, 0.3f, false, 0f) },
        { "leafLight", new MatDef("4b8f38", 0f, 0.32f, false, 0f) },
        { "moss", new MatDef("3d5a2a", 0f, 0.2f, false, 0f) },
        { "bulletGlow", new MatDef("ffe885", 0f, 0.5f, true, 2.0f) },
        { "orbCore", new MatDef("f3d4ff", 0f, 0.5f, true, 2.2f) },
        { "orbAura", new MatDef("a64dff", 0f, 0.5f, true, 1.6f) },
        { "sparkGlow", new MatDef("ff8822", 0f, 0.5f, true, 2.0f) },
        { "fireInner", new MatDef("fff08a", 0f, 0.5f, true, 2.2f) },
        { "fireOuter", new MatDef("ff5a14", 0f, 0.5f, true, 1.8f) },
        { "iron", new MatDef("383d44", 0.8f, 0.6f, false, 0f) },
    };

    struct Cfg
    {
        public string prefix; public bool building, flying; public float barH, ringR;
        public float colR, colH;            // capsule collider (units, trees)
        public Vector3 box;                 // box collider size (buildings)
        public float sphereR; public Vector3 sphereC; // sphere collider (gold mine)
        public int colliderKind;            // 0 none, 1 capsule, 2 box, 3 sphere
    }

    static bool TryConfig(string key, out Cfg c)
    {
        c = new Cfg();
        switch (key)
        {
            case "peasant":   c = Unit("Unit_", 1.95f, 0.75f, 0.45f, false); return true;
            case "footman":   c = Unit("Unit_", 2.20f, 0.88f, 0.45f, false); return true;
            case "rifleman":  c = Unit("Unit_", 2.05f, 0.82f, 0.45f, false); return true;
            case "sorceress":
            case "priest":    c = Unit("Unit_", 2.20f, 0.82f, 0.45f, false); return true;
            case "mortar":    c = Unit("Unit_", 2.25f, 1.28f, 0.72f, false); return true;
            case "gryphon":   c = Unit("Unit_", 2.45f, 1.08f, 0.62f, true); return true;
            case "dragonhawk":c = Unit("Unit_", 2.75f, 1.28f, 0.72f, true); return true;
            case "townhall":  c = Bld(5.4f, 3.55f, new Vector3(6.2f, 4.4f, 6.2f)); return true;
            case "barracks":  c = Bld(4.2f, 2.55f, new Vector3(4.4f, 3.2f, 4.4f)); return true;
            case "aviary":    c = Bld(4.9f, 2.55f, new Vector3(4.2f, 4.1f, 4.2f)); return true;
            case "gold":
                c.prefix = "Node_"; c.colliderKind = 3; c.sphereC = new Vector3(0f, 0.8f, 0f); c.sphereR = 1.65f; return true;
            case "tree":
                c.prefix = "Node_"; c.colliderKind = 1; c.colR = 0.85f; c.colH = 3.2f; return true;
            case "bullet": case "orb": case "shell": case "hammer": case "fire":
                c.prefix = "Proj_"; return true;
            default: return false;
        }
    }

    static Cfg Unit(string prefix, float barH, float ringR, float colR, bool flying)
    {
        Cfg c = new Cfg();
        c.prefix = prefix; c.barH = barH; c.ringR = ringR; c.flying = flying;
        c.colliderKind = 1; c.colR = colR; c.colH = 1.6f;
        return c;
    }

    static Cfg Bld(float barH, float ringR, Vector3 box)
    {
        Cfg c = new Cfg();
        c.prefix = "Building_"; c.building = true; c.barH = barH; c.ringR = ringR;
        c.colliderKind = 2; c.box = box;
        return c;
    }

    public static bool Exists(string key)
    {
        return Resources.Load<GameObject>(ResourcesPath + key) != null;
    }

    static Material Resolve(string rawName)
    {
        string n = rawName ?? "";
        int p = n.IndexOf(" (Instance)");
        if (p >= 0) n = n.Substring(0, p);
        MatDef d;
        if (Mats.TryGetValue(n, out d))
            return HollowmereModelFactory.GetMat(n, HollowmereModelFactory.Hex(d.hex), d.metallic, d.smoothness, d.emissive, d.boost > 0f ? d.boost : 1.5f);
        return HollowmereModelFactory.GetMat("fbx_" + n, new Color(0.62f, 0.62f, 0.62f), 0f, 0.3f);
    }

    static bool IsEmissive(string rawName)
    {
        string n = rawName ?? "";
        MatDef d; return Mats.TryGetValue(n, out d) && d.emissive;
    }

    /// <summary>Builds a game-ready instance from Resources/HollowmereModels/key, or null if there is no FBX / config.</summary>
    public static GameObject Build(string key)
    {
        Cfg c;
        if (!TryConfig(key, out c)) return null;
        GameObject src = Resources.Load<GameObject>(ResourcesPath + key);
        if (src == null) return null;

        GameObject root = Object.Instantiate(src);
        root.name = c.prefix + key;
        root.transform.position = Vector3.zero;
        root.transform.rotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;

        for (int i = root.transform.childCount - 1; i >= 0; i--)
        {
            Transform ch = root.transform.GetChild(i);
            if (ch.name.StartsWith("_Probe")) Object.DestroyImmediate(ch.gameObject);
        }
        foreach (var a in root.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(a);
        foreach (var cam in root.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(cam);
        foreach (var l in root.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l);

        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            bool glow = false;
            for (int i = 0; i < mats.Length; i++)
            {
                string mn = mats[i] != null ? mats[i].name : "";
                glow |= IsEmissive(mn);
                mats[i] = Resolve(mn);
            }
            r.sharedMaterials = mats;
            r.shadowCastingMode = glow ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = !glow;
        }

        foreach (var col in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
        switch (c.colliderKind)
        {
            case 1:
                CapsuleCollider cc = root.AddComponent<CapsuleCollider>();
                cc.center = new Vector3(0f, (c.colH > 0f ? c.colH : 1.6f) * 0.5f, 0f);
                cc.radius = c.colR; cc.height = c.colH > 0f ? c.colH : 1.6f;
                break;
            case 2:
                BoxCollider bc = root.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, c.box.y * 0.5f, 0f); bc.size = c.box;
                break;
            case 3:
                SphereCollider sc = root.AddComponent<SphereCollider>();
                sc.center = c.sphereC; sc.radius = c.sphereR;
                break;
        }

        if (c.barH > 0f)
        {
            HollowmereView view = root.AddComponent<HollowmereView>();
            view.Configure(key, c.building, c.flying, c.barH, c.ringR);
        }
        return root;
    }
}

#if UNITY_EDITOR
/// <summary>Applies sane import settings to every FBX under a HollowmereModels folder.</summary>
public class HollowmereFbxPostprocessor : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        if (!assetPath.Replace('\\', '/').Contains("/HollowmereModels/")) return;
        ModelImporter mi = assetImporter as ModelImporter;
        if (mi == null) return;
        mi.globalScale = 1f;
        mi.useFileScale = false;
        mi.importAnimation = false;
        mi.animationType = ModelImporterAnimationType.None;
        mi.importCameras = false;
        mi.importLights = false;
        mi.importBlendShapes = false;
        mi.isReadable = false;
        mi.meshCompression = ModelImporterMeshCompression.Off;
        mi.optimizeMeshPolygons = true;
        mi.optimizeMeshVertices = true;
        mi.importNormals = ModelImporterNormals.Import;
        mi.importTangents = ModelImporterTangents.CalculateMikk;
        mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
        mi.materialName = ModelImporterMaterialName.BasedOnMaterialName;
    }


    void OnPostprocessModel(GameObject g)
    {
        if (!assetPath.Replace('\\', '/').Contains("/HollowmereModels/")) return;

        // Orientation self-check: the generator puts probes at +X and +Z (Unity space).
        Transform pr = FindChild(g.transform, "_ProbeRight");
        Transform pf = FindChild(g.transform, "_ProbeFwd");
        if (pr != null && pr.localPosition.x < 0f) FlipAxis(g, 0);
        if (pf != null && pf.localPosition.z < 0f) FlipAxis(g, 2);
        FixWinding(g);
    }

    static Transform FindChild(Transform t, string name)
    {
        for (int i = 0; i < t.childCount; i++)
        {
            Transform c = t.GetChild(i);
            if (c.name == name) return c;
            Transform n = FindChild(c, name);
            if (n != null) return n;
        }
        return null;
    }

    static List<Mesh> UniqueMeshes(GameObject g)
    {
        var list = new List<Mesh>();
        foreach (var mf in g.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh != null && !list.Contains(mf.sharedMesh)) list.Add(mf.sharedMesh);
        return list;
    }

    // Mirrors the whole model across the plane perpendicular to the given axis (0=x,1=y,2=z).
    static void FlipAxis(GameObject g, int axis)
    {
        foreach (Transform t in g.GetComponentsInChildren<Transform>(true))
        {
            if (t == g.transform) continue;
            Vector3 p = t.localPosition; p[axis] = -p[axis]; t.localPosition = p;
            Quaternion q = t.localRotation;
            // reflection keeps the rotation component along the mirrored axis and w, negates the other two
            if (axis != 0) q.x = -q.x;
            if (axis != 1) q.y = -q.y;
            if (axis != 2) q.z = -q.z;
            t.localRotation = q;
        }
        foreach (Mesh m in UniqueMeshes(g))
        {
            Vector3[] v = m.vertices; Vector3[] n = m.normals;
            for (int i = 0; i < v.Length; i++) v[i][axis] = -v[i][axis];
            for (int i = 0; i < n.Length; i++) n[i][axis] = -n[i][axis];
            m.vertices = v; m.normals = n; m.RecalculateBounds();
        }
    }

    // Unity front faces are clockwise: cross(b-a, c-a) must agree with the vertex normals.
    static void FixWinding(GameObject g)
    {
        foreach (Mesh m in UniqueMeshes(g))
        {
            Vector3[] v = m.vertices; Vector3[] n = m.normals;
            if (n == null || n.Length != v.Length) continue;
            for (int s = 0; s < m.subMeshCount; s++)
            {
                int[] tri = m.GetTriangles(s);
                float agree = 0f;
                for (int i = 0; i + 2 < tri.Length; i += 3)
                {
                    Vector3 c = Vector3.Cross(v[tri[i + 1]] - v[tri[i]], v[tri[i + 2]] - v[tri[i]]);
                    agree += Vector3.Dot(c, n[tri[i]] + n[tri[i + 1]] + n[tri[i + 2]]);
                }
                if (agree < 0f)
                {
                    for (int i = 0; i + 2 < tri.Length; i += 3) { int tmp = tri[i + 1]; tri[i + 1] = tri[i + 2]; tri[i + 2] = tmp; }
                    m.SetTriangles(tri, s);
                }
            }
        }
    }

    [MenuItem("Tools/Hollowmere/Reimport FBX Models")]
    public static void ReimportAll()
    {
        AssetDatabase.ImportAsset("Assets/Hollowmere/Resources/HollowmereModels",
            ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        Debug.Log("[Hollowmere] FBX models reimported.");
    }
}
#endif
