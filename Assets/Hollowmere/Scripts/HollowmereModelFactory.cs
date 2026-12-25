using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public static class HollowmereModelFactory
{
    public const string MaterialsFolder = "Assets/Hollowmere/Materials";

    static readonly Dictionary<string, Material> matCache = new Dictionary<string, Material>();
    static Shader cachedLitShader;
    static Shader cachedUnlitShader;
    static Mesh cachedConeMesh;

    public static void ClearCache()
    {
        matCache.Clear();
        cachedLitShader = null;
        cachedUnlitShader = null;
    }

    static Shader GetPipelineDefaultShader()
    {
        GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Shader s = null;
        if (temp != null)
        {
            MeshRenderer mr = temp.GetComponent<MeshRenderer>();
            if (mr != null && mr.sharedMaterial != null)
                s = mr.sharedMaterial.shader;
            Object.DestroyImmediate(temp);
        }
        return s;
    }

    static Shader LitShader()
    {
        if (cachedLitShader != null) return cachedLitShader;
        cachedLitShader = Shader.Find("Universal Render Pipeline/Lit");
        if (cachedLitShader == null) cachedLitShader = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (cachedLitShader == null) cachedLitShader = Shader.Find("Standard");
        if (cachedLitShader == null) cachedLitShader = Shader.Find("Diffuse");
        if (cachedLitShader == null) cachedLitShader = GetPipelineDefaultShader();
        return cachedLitShader;
    }

    static Shader UnlitShader()
    {
        if (cachedUnlitShader != null) return cachedUnlitShader;
        Shader s = Shader.Find("Universal Render Pipeline/Unlit");
        if (s == null) s = Shader.Find("Unlit/Color");
        if (s == null) s = Shader.Find("Sprites/Default");
        if (s == null) s = LitShader();
        cachedUnlitShader = s;
        return cachedUnlitShader;
    }

#if UNITY_EDITOR
    static void EnsureMaterialsFolderExists()
    {
        if (AssetDatabase.IsValidFolder(MaterialsFolder)) return;
        if (!AssetDatabase.IsValidFolder("Assets/Hollowmere"))
            AssetDatabase.CreateFolder("Assets", "Hollowmere");
        if (!AssetDatabase.IsValidFolder(MaterialsFolder))
            AssetDatabase.CreateFolder("Assets/Hollowmere", "Materials");
    }
#endif

    static void ConfigureMaterialProperties(Material m, Color col, float metallic, float smoothness, bool emissive, float emissionBoost)
    {
        if (m == null) return;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        if (m.HasProperty("_Color")) m.SetColor("_Color", col);

        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);

        if (emissive && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", col * emissionBoost);
        }
    }

    static Mesh GetConeMesh()
    {
        if (cachedConeMesh != null) return cachedConeMesh;

        const int segs = 20;
        const float radius = 0.5f;
        const float halfH = 0.5f;

        Vector3[] verts = new Vector3[segs + 2];
        Vector2[] uvs = new Vector2[segs + 2];
        List<int> tris = new List<int>();

        verts[0] = new Vector3(0f, halfH, 0f);
        uvs[0] = new Vector2(0.5f, 1f);

        int baseCenterIdx = segs + 1;
        verts[baseCenterIdx] = new Vector3(0f, -halfH, 0f);
        uvs[baseCenterIdx] = new Vector2(0.5f, 0.5f);

        for (int i = 0; i < segs; i++)
        {
            float a = (i / (float)segs) * Mathf.PI * 2f;
            float cs = Mathf.Cos(a);
            float sn = Mathf.Sin(a);
            verts[i + 1] = new Vector3(cs * radius, -halfH, sn * radius);
            uvs[i + 1] = new Vector2(cs * 0.5f + 0.5f, sn * 0.5f + 0.5f);
        }

        for (int i = 0; i < segs; i++)
        {
            int next = (i + 1) % segs;
            tris.Add(0);
            tris.Add(next + 1);
            tris.Add(i + 1);

            tris.Add(baseCenterIdx);
            tris.Add(i + 1);
            tris.Add(next + 1);
        }

        cachedConeMesh = new Mesh();
        cachedConeMesh.name = "HM_ProceduralCone";
        cachedConeMesh.vertices = verts;
        cachedConeMesh.uv = uvs;
        cachedConeMesh.triangles = tris.ToArray();
        cachedConeMesh.RecalculateNormals();
        return cachedConeMesh;
    }

    public static Color Hex(string hex, float a = 1f)
    {
        Color c;
        if (!ColorUtility.TryParseHtmlString("#" + hex, out c)) c = Color.gray;
        c.a = a;
        return c;
    }

    public static Material GetMat(string key, Color col, float metallic = 0f, float smoothness = 0.35f, bool emissive = false, float emissionBoost = 1.5f)
    {
        Material m;
        if (matCache.TryGetValue(key, out m) && m != null && m.shader != null) return m;

        Shader targetShader = emissive ? UnlitShader() : LitShader();
        if (targetShader == null) targetShader = GetPipelineDefaultShader();

#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            EnsureMaterialsFolderExists();
            string assetPath = MaterialsFolder + "/HM_" + key + ".mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing != null)
            {
                if (existing.shader == null || existing.shader.name == "Hidden/InternalErrorShader")
                    existing.shader = targetShader;
                ConfigureMaterialProperties(existing, col, metallic, smoothness, emissive, emissionBoost);
                EditorUtility.SetDirty(existing);
                matCache[key] = existing;
                return existing;
            }

            m = new Material(targetShader);
            m.name = "HM_" + key;
            ConfigureMaterialProperties(m, col, metallic, smoothness, emissive, emissionBoost);
            AssetDatabase.CreateAsset(m, assetPath);
            EditorUtility.SetDirty(m);
            matCache[key] = m;
            return m;
        }
#endif

        m = new Material(targetShader);
        m.name = "HM_" + key;
        ConfigureMaterialProperties(m, col, metallic, smoothness, emissive, emissionBoost);
        matCache[key] = m;
        return m;
    }

    public static Material CreateGhostMaterial(bool valid)
    {
        Shader s = UnlitShader();
        if (s == null) s = GetPipelineDefaultShader();
        Color c = valid ? new Color(0.28f, 0.95f, 0.45f, 0.45f) : new Color(0.95f, 0.25f, 0.22f, 0.45f);

#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            EnsureMaterialsFolderExists();
            string key = valid ? "ghostValid" : "ghostInvalid";
            string assetPath = MaterialsFolder + "/HM_" + key + ".mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing != null)
            {
                if (existing.shader == null || existing.shader.name == "Hidden/InternalErrorShader")
                    existing.shader = s;
                if (existing.HasProperty("_BaseColor")) existing.SetColor("_BaseColor", c);
                if (existing.HasProperty("_Color")) existing.SetColor("_Color", c);
                EditorUtility.SetDirty(existing);
                return existing;
            }

            Material assetMat = new Material(s);
            assetMat.name = "HM_" + key;
            if (assetMat.HasProperty("_BaseColor")) assetMat.SetColor("_BaseColor", c);
            if (assetMat.HasProperty("_Color")) assetMat.SetColor("_Color", c);
            AssetDatabase.CreateAsset(assetMat, assetPath);
            EditorUtility.SetDirty(assetMat);
            return assetMat;
        }
#endif

        Material m = new Material(s);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        return m;
    }

    static Transform Node(Transform parent, string name, Vector3 localPos, Vector3 localEuler)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localEulerAngles = localEuler;
        return go.transform;
    }

    static GameObject CreateShape(string name, string shape)
    {
        if (shape == "cone")
        {
            GameObject go = new GameObject(name);
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = GetConeMesh();
            go.AddComponent<MeshRenderer>();
            return go;
        }

        PrimitiveType prim = PrimitiveType.Cube;
        switch (shape)
        {
            case "sphere": prim = PrimitiveType.Sphere; break;
            case "capsule": prim = PrimitiveType.Capsule; break;
            case "cylinder": prim = PrimitiveType.Cylinder; break;
            case "plane": prim = PrimitiveType.Plane; break;
            case "quad": prim = PrimitiveType.Quad; break;
            default: prim = PrimitiveType.Cube; break;
        }

        GameObject pGo = GameObject.CreatePrimitive(prim);
        pGo.name = name;
        Collider col = pGo.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
        return pGo;
    }

    static GameObject Part(Transform parent, string name, string shape, Vector3 localPos, Vector3 localEuler, Vector3 localScale, Material mat, bool castShadows = true)
    {
        GameObject go = CreateShape(name, shape);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localEulerAngles = localEuler;
        go.transform.localScale = localScale;

        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = castShadows
            ? UnityEngine.Rendering.ShadowCastingMode.On
            : UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    public static GameObject Build(string key)
    {
        switch (key)
        {
            case "peasant":
            case "footman":
            case "rifleman":
            case "sorceress":
            case "priest":
            case "mortar":
            case "gryphon":
            case "dragonhawk":
                return CreateUnit(key);
            case "townhall":
            case "barracks":
            case "aviary":
                return CreateBuilding(key);
            case "gold":
            case "tree":
                return CreateNode(key);
            case "bullet":
            case "orb":
            case "shell":
            case "hammer":
            case "fire":
                return CreateProjectile(key);
            case "ring":
                return CreateRingFx();
            case "beam":
                return CreateBeamFx();
            default:
                return CreateUnit("footman");
        }
    }

    public static GameObject CreateUnit(string type)
    {
        GameObject root = new GameObject("Unit_" + type);
        Transform r = root.transform;

        Material skin = GetMat("skin", Hex("e2b48a"), 0f, 0.3f);
        Material leather = GetMat("leather", Hex("5e3b22"), 0.05f, 0.35f);
        Material darkLeather = GetMat("darkLeather", Hex("382214"), 0.05f, 0.3f);
        Material wood = GetMat("wood", Hex("7a4e28"), 0f, 0.28f);
        Material steel = GetMat("steel", Hex("9aa4b0"), 0.78f, 0.65f);
        Material darkSteel = GetMat("darkSteel", Hex("464d56"), 0.72f, 0.55f);
        Material gold = GetMat("goldMetal", Hex("eab83e"), 0.85f, 0.72f);
        Material clothWhite = GetMat("clothWhite", Hex("ebe6d8"), 0f, 0.25f);
        Material teamDefault = GetMat("teamDefault", Hex("2b63d1"), 0.1f, 0.4f);

        bool flying = type == "gryphon" || type == "dragonhawk";
        float barH = 2.15f;
        float ringR = 0.85f;
        float colR = 0.45f;
        float colH = 1.6f;

        if (type == "peasant")
        {
            barH = 1.95f;
            ringR = 0.75f;

            Transform body = Node(r, "Body", new Vector3(0f, 0.62f, 0f), Vector3.zero);
            Part(body, "Torso", "capsule", new Vector3(0f, 0.24f, 0f), Vector3.zero, new Vector3(0.42f, 0.28f, 0.30f), leather);
            Part(body, "TeamTunic", "cube", new Vector3(0f, 0.16f, 0.01f), Vector3.zero, new Vector3(0.40f, 0.34f, 0.31f), teamDefault);
            Part(body, "Belt", "cube", new Vector3(0f, 0.04f, 0f), Vector3.zero, new Vector3(0.44f, 0.08f, 0.33f), darkLeather);
            Part(body, "Buckle", "cube", new Vector3(0f, 0.04f, 0.17f), Vector3.zero, new Vector3(0.10f, 0.09f, 0.04f), gold);

            Transform head = Node(body, "Head", new Vector3(0f, 0.54f, 0f), Vector3.zero);
            Part(head, "Skull", "sphere", new Vector3(0f, 0.15f, 0f), Vector3.zero, new Vector3(0.30f, 0.32f, 0.30f), skin);
            Part(head, "Hood", "sphere", new Vector3(0f, 0.20f, -0.02f), Vector3.zero, new Vector3(0.33f, 0.24f, 0.33f), leather);
            Part(head, "Brim", "cylinder", new Vector3(0f, 0.22f, 0.02f), new Vector3(8f, 0f, 0f), new Vector3(0.46f, 0.02f, 0.46f), wood);

            Transform legL = Node(r, "LegL", new Vector3(-0.12f, 0.60f, 0f), Vector3.zero);
            Part(legL, "ThighL", "capsule", new Vector3(0f, -0.24f, 0f), Vector3.zero, new Vector3(0.15f, 0.22f, 0.16f), darkLeather);
            Part(legL, "BootL", "cube", new Vector3(0f, -0.52f, 0.04f), Vector3.zero, new Vector3(0.16f, 0.14f, 0.24f), leather);

            Transform legR = Node(r, "LegR", new Vector3(0.12f, 0.60f, 0f), Vector3.zero);
            Part(legR, "ThighR", "capsule", new Vector3(0f, -0.24f, 0f), Vector3.zero, new Vector3(0.15f, 0.22f, 0.16f), darkLeather);
            Part(legR, "BootR", "cube", new Vector3(0f, -0.52f, 0.04f), Vector3.zero, new Vector3(0.16f, 0.14f, 0.24f), leather);

            Transform armL = Node(body, "ArmL", new Vector3(-0.27f, 0.42f, 0f), Vector3.zero);
            Part(armL, "SleeveL", "capsule", new Vector3(0f, -0.18f, 0f), Vector3.zero, new Vector3(0.13f, 0.18f, 0.13f), clothWhite);
            Part(armL, "HandL", "sphere", new Vector3(0f, -0.38f, 0f), Vector3.zero, new Vector3(0.12f, 0.12f, 0.12f), skin);

            Transform armR = Node(body, "ArmR", new Vector3(0.27f, 0.42f, 0f), Vector3.zero);
            Part(armR, "SleeveR", "capsule", new Vector3(0f, -0.18f, 0f), Vector3.zero, new Vector3(0.13f, 0.18f, 0.13f), clothWhite);
            Part(armR, "HandR", "sphere", new Vector3(0f, -0.38f, 0f), Vector3.zero, new Vector3(0.12f, 0.12f, 0.12f), skin);

            Transform weapon = Node(armR, "Weapon", new Vector3(0f, -0.38f, 0.05f), new Vector3(15f, 0f, 0f));
            Part(weapon, "PickHandle", "cylinder", new Vector3(0f, 0f, 0.24f), new Vector3(90f, 0f, 0f), new Vector3(0.05f, 0.34f, 0.05f), wood);
            Part(weapon, "PickHead", "cube", new Vector3(0f, 0.08f, 0.52f), Vector3.zero, new Vector3(0.06f, 0.36f, 0.09f), steel);

            Transform carryGold = Node(body, "CarryGold", new Vector3(0f, 0.24f, -0.24f), Vector3.zero);
            Part(carryGold, "Sack", "sphere", Vector3.zero, Vector3.zero, new Vector3(0.36f, 0.40f, 0.28f), leather);
            Part(carryGold, "GoldNugget1", "sphere", new Vector3(-0.06f, 0.18f, 0f), Vector3.zero, new Vector3(0.14f, 0.12f, 0.14f), gold);
            Part(carryGold, "GoldNugget2", "sphere", new Vector3(0.07f, 0.16f, 0.02f), Vector3.zero, new Vector3(0.13f, 0.13f, 0.13f), gold);

            Transform carryWood = Node(body, "CarryWood", new Vector3(0f, 0.26f, -0.24f), Vector3.zero);
            Part(carryWood, "Log1", "cylinder", new Vector3(0f, 0.06f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.13f, 0.28f, 0.13f), wood);
            Part(carryWood, "Log2", "cylinder", new Vector3(0f, -0.06f, 0.03f), new Vector3(0f, 0f, 90f), new Vector3(0.13f, 0.28f, 0.13f), wood);
            Part(carryWood, "Log3", "cylinder", new Vector3(0f, 0.14f, -0.02f), new Vector3(0f, 0f, 90f), new Vector3(0.12f, 0.26f, 0.12f), wood);
        }
        else if (type == "footman")
        {
            barH = 2.20f;
            ringR = 0.88f;

            Transform body = Node(r, "Body", new Vector3(0f, 0.66f, 0f), Vector3.zero);
            Part(body, "Cuirass", "capsule", new Vector3(0f, 0.26f, 0f), Vector3.zero, new Vector3(0.48f, 0.30f, 0.34f), steel);
            Part(body, "TeamTunic", "cube", new Vector3(0f, 0.12f, 0.01f), Vector3.zero, new Vector3(0.44f, 0.42f, 0.35f), teamDefault);
            Part(body, "TeamCape", "cube", new Vector3(0f, 0.14f, -0.20f), new Vector3(8f, 0f, 0f), new Vector3(0.42f, 0.56f, 0.05f), teamDefault);
            Part(body, "PauldronL", "sphere", new Vector3(-0.30f, 0.44f, 0f), Vector3.zero, new Vector3(0.24f, 0.20f, 0.26f), steel);
            Part(body, "PauldronR", "sphere", new Vector3(0.30f, 0.44f, 0f), Vector3.zero, new Vector3(0.24f, 0.20f, 0.26f), steel);
            Part(body, "Belt", "cube", new Vector3(0f, 0.04f, 0f), Vector3.zero, new Vector3(0.49f, 0.09f, 0.36f), darkLeather);

            Transform head = Node(body, "Head", new Vector3(0f, 0.58f, 0f), Vector3.zero);
            Part(head, "Helm", "sphere", new Vector3(0f, 0.16f, 0f), Vector3.zero, new Vector3(0.34f, 0.36f, 0.34f), steel);
            Part(head, "Visor", "cube", new Vector3(0f, 0.14f, 0.15f), Vector3.zero, new Vector3(0.26f, 0.12f, 0.10f), darkSteel);
            Part(head, "TeamCrest", "cube", new Vector3(0f, 0.36f, -0.02f), new Vector3(-12f, 0f, 0f), new Vector3(0.08f, 0.18f, 0.28f), teamDefault);

            Transform legL = Node(r, "LegL", new Vector3(-0.14f, 0.64f, 0f), Vector3.zero);
            Part(legL, "GreaveL", "capsule", new Vector3(0f, -0.26f, 0f), Vector3.zero, new Vector3(0.17f, 0.24f, 0.18f), steel);
            Part(legL, "SabatonL", "cube", new Vector3(0f, -0.56f, 0.05f), Vector3.zero, new Vector3(0.18f, 0.14f, 0.26f), darkSteel);

            Transform legR = Node(r, "LegR", new Vector3(0.14f, 0.64f, 0f), Vector3.zero);
            Part(legR, "GreaveR", "capsule", new Vector3(0f, -0.26f, 0f), Vector3.zero, new Vector3(0.17f, 0.24f, 0.18f), steel);
            Part(legR, "SabatonR", "cube", new Vector3(0f, -0.56f, 0.05f), Vector3.zero, new Vector3(0.18f, 0.14f, 0.26f), darkSteel);

            Transform armL = Node(body, "ArmL", new Vector3(-0.31f, 0.42f, 0.04f), Vector3.zero);
            Part(armL, "VambraceL", "capsule", new Vector3(0f, -0.18f, 0f), Vector3.zero, new Vector3(0.14f, 0.18f, 0.14f), steel);
            Part(armL, "TeamShield", "cube", new Vector3(-0.10f, -0.22f, 0.12f), new Vector3(0f, -18f, 0f), new Vector3(0.07f, 0.56f, 0.42f), teamDefault);
            Part(armL, "ShieldTrim", "cube", new Vector3(-0.09f, -0.22f, 0.12f), new Vector3(0f, -18f, 0f), new Vector3(0.05f, 0.60f, 0.46f), steel);
            Part(armL, "ShieldBoss", "sphere", new Vector3(-0.14f, -0.22f, 0.13f), Vector3.zero, new Vector3(0.08f, 0.14f, 0.14f), gold);

            Transform armR = Node(body, "ArmR", new Vector3(0.31f, 0.42f, 0f), Vector3.zero);
            Part(armR, "VambraceR", "capsule", new Vector3(0f, -0.18f, 0f), Vector3.zero, new Vector3(0.14f, 0.18f, 0.14f), steel);
            Transform weapon = Node(armR, "Weapon", new Vector3(0f, -0.38f, 0.06f), Vector3.zero);
            Part(weapon, "Grip", "cylinder", new Vector3(0f, 0f, 0.04f), new Vector3(90f, 0f, 0f), new Vector3(0.05f, 0.10f, 0.05f), darkLeather);
            Part(weapon, "Crossguard", "cube", new Vector3(0f, 0f, 0.15f), Vector3.zero, new Vector3(0.24f, 0.05f, 0.05f), gold);
            Part(weapon, "Blade", "cube", new Vector3(0f, 0f, 0.48f), Vector3.zero, new Vector3(0.04f, 0.10f, 0.62f), steel);
        }
        else if (type == "rifleman")
        {
            barH = 2.05f;
            ringR = 0.82f;

            Transform body = Node(r, "Body", new Vector3(0f, 0.56f, 0f), Vector3.zero);
            Part(body, "Coat", "capsule", new Vector3(0f, 0.24f, 0f), Vector3.zero, new Vector3(0.50f, 0.27f, 0.36f), leather);
            Part(body, "TeamTunic", "cube", new Vector3(0f, 0.16f, 0.02f), Vector3.zero, new Vector3(0.46f, 0.34f, 0.35f), teamDefault);
            Part(body, "TeamCape", "cube", new Vector3(0f, 0.14f, -0.21f), new Vector3(10f, 0f, 0f), new Vector3(0.46f, 0.48f, 0.05f), teamDefault);

            Transform head = Node(body, "Head", new Vector3(0f, 0.52f, 0f), Vector3.zero);
            Part(head, "Face", "sphere", new Vector3(0f, 0.14f, 0f), Vector3.zero, new Vector3(0.32f, 0.32f, 0.32f), skin);
            Part(head, "Beard", "cone", new Vector3(0f, 0.02f, 0.11f), new Vector3(165f, 0f, 0f), new Vector3(0.28f, 0.28f, 0.22f), GetMat("beard", Hex("8d4a24"), 0f, 0.25f));
            Part(head, "HatCrown", "cylinder", new Vector3(0f, 0.26f, 0f), Vector3.zero, new Vector3(0.32f, 0.10f, 0.32f), darkLeather);
            Part(head, "HatBrim", "cylinder", new Vector3(0f, 0.21f, 0f), Vector3.zero, new Vector3(0.52f, 0.02f, 0.52f), darkLeather);

            Transform legL = Node(r, "LegL", new Vector3(-0.14f, 0.54f, 0f), Vector3.zero);
            Part(legL, "BootL", "capsule", new Vector3(0f, -0.24f, 0f), Vector3.zero, new Vector3(0.18f, 0.22f, 0.19f), darkLeather);

            Transform legR = Node(r, "LegR", new Vector3(0.14f, 0.54f, 0f), Vector3.zero);
            Part(legR, "BootR", "capsule", new Vector3(0f, -0.24f, 0f), Vector3.zero, new Vector3(0.18f, 0.22f, 0.19f), darkLeather);

            Transform armL = Node(body, "ArmL", new Vector3(-0.28f, 0.36f, 0.12f), new Vector3(-45f, 20f, 0f));
            Part(armL, "SleeveL", "capsule", new Vector3(0f, -0.16f, 0f), Vector3.zero, new Vector3(0.14f, 0.16f, 0.14f), leather);

            Transform armR = Node(body, "ArmR", new Vector3(0.28f, 0.36f, 0.08f), new Vector3(-65f, -10f, 0f));
            Part(armR, "SleeveR", "capsule", new Vector3(0f, -0.16f, 0f), Vector3.zero, new Vector3(0.14f, 0.16f, 0.14f), leather);

            Transform weapon = Node(armR, "Weapon", new Vector3(-0.08f, -0.32f, 0.10f), new Vector3(65f, 10f, 0f));
            Part(weapon, "Stock", "cube", new Vector3(0f, -0.02f, 0.04f), new Vector3(-8f, 0f, 0f), new Vector3(0.08f, 0.12f, 0.44f), wood);
            Part(weapon, "Barrel", "cylinder", new Vector3(0f, 0.04f, 0.46f), new Vector3(90f, 0f, 0f), new Vector3(0.06f, 0.38f, 0.06f), darkSteel);
            Part(weapon, "Muzzle", "cylinder", new Vector3(0f, 0.04f, 0.82f), new Vector3(90f, 0f, 0f), new Vector3(0.08f, 0.04f, 0.08f), gold);
        }
        else if (type == "sorceress" || type == "priest")
        {
            bool isPriest = type == "priest";
            Material robeMain = isPriest ? clothWhite : GetMat("arcaneRobe", Hex("38245e"), 0.05f, 0.35f);
            Material magicGlow = isPriest
                ? GetMat("holyGlow", Hex("ffe875"), 0f, 0.5f, true, 1.8f)
                : GetMat("arcaneGlow", Hex("b85cff"), 0f, 0.5f, true, 1.8f);

            barH = 2.20f;
            ringR = 0.82f;

            Transform body = Node(r, "Body", new Vector3(0f, 0.64f, 0f), Vector3.zero);
            Part(body, "RobeTorso", "capsule", new Vector3(0f, 0.24f, 0f), Vector3.zero, new Vector3(0.42f, 0.30f, 0.32f), robeMain);
            Part(body, "TeamTunic", "cube", new Vector3(0f, 0.14f, 0.02f), Vector3.zero, new Vector3(0.34f, 0.46f, 0.34f), teamDefault);
            Part(body, "Mantle", "cylinder", new Vector3(0f, 0.44f, 0f), Vector3.zero, new Vector3(0.54f, 0.05f, 0.42f), isPriest ? gold : teamDefault);

            Transform head = Node(body, "Head", new Vector3(0f, 0.56f, 0f), Vector3.zero);
            Part(head, "Face", "sphere", new Vector3(0f, 0.15f, 0f), Vector3.zero, new Vector3(0.28f, 0.30f, 0.28f), skin);
            if (isPriest)
            {
                Part(head, "Miter", "cone", new Vector3(0f, 0.34f, 0f), Vector3.zero, new Vector3(0.28f, 0.28f, 0.28f), clothWhite);
                Part(head, "MiterTrim", "cylinder", new Vector3(0f, 0.24f, 0f), Vector3.zero, new Vector3(0.31f, 0.03f, 0.31f), gold);
            }
            else
            {
                Part(head, "WizardHat", "cone", new Vector3(0f, 0.38f, -0.03f), new Vector3(-12f, 0f, 0f), new Vector3(0.30f, 0.38f, 0.30f), teamDefault);
                Part(head, "HatBrim", "cylinder", new Vector3(0f, 0.24f, 0f), Vector3.zero, new Vector3(0.52f, 0.02f, 0.52f), robeMain);
            }

            Transform legL = Node(r, "LegL", new Vector3(-0.11f, 0.62f, 0f), Vector3.zero);
            Part(legL, "RobeHemL", "capsule", new Vector3(0f, -0.28f, 0f), Vector3.zero, new Vector3(0.18f, 0.26f, 0.18f), robeMain);

            Transform legR = Node(r, "LegR", new Vector3(0.11f, 0.62f, 0f), Vector3.zero);
            Part(legR, "RobeHemR", "capsule", new Vector3(0f, -0.28f, 0f), Vector3.zero, new Vector3(0.18f, 0.26f, 0.18f), robeMain);

            Transform armL = Node(body, "ArmL", new Vector3(-0.26f, 0.40f, 0f), Vector3.zero);
            Part(armL, "SleeveL", "capsule", new Vector3(0f, -0.18f, 0f), Vector3.zero, new Vector3(0.14f, 0.19f, 0.14f), robeMain);

            Transform armR = Node(body, "ArmR", new Vector3(0.26f, 0.40f, 0.06f), new Vector3(-25f, 0f, 0f));
            Part(armR, "SleeveR", "capsule", new Vector3(0f, -0.18f, 0f), Vector3.zero, new Vector3(0.14f, 0.19f, 0.14f), robeMain);

            Transform weapon = Node(armR, "Weapon", new Vector3(0f, -0.34f, 0.06f), new Vector3(25f, 0f, 0f));
            Part(weapon, "StaffShaft", "cylinder", new Vector3(0f, 0.20f, 0f), Vector3.zero, new Vector3(0.05f, 0.64f, 0.05f), isPriest ? gold : wood);
            GameObject orb = Part(weapon, "Glow", "sphere", new Vector3(0f, 0.90f, 0f), Vector3.zero, new Vector3(0.22f, 0.22f, 0.22f), magicGlow, false);
            orb.transform.localScale = new Vector3(0.22f, 0.22f, 0.22f);
        }
        else if (type == "mortar")
        {
            barH = 2.25f;
            ringR = 1.28f;
            colR = 0.72f;

            Transform body = Node(r, "Body", new Vector3(0f, 0.42f, 0f), Vector3.zero);
            Part(body, "Chassis", "cube", new Vector3(0f, 0.08f, 0f), Vector3.zero, new Vector3(0.76f, 0.16f, 1.08f), wood);
            Part(body, "TeamShield", "cube", new Vector3(0f, 0.34f, 0.34f), new Vector3(-14f, 0f, 0f), new Vector3(0.84f, 0.44f, 0.07f), teamDefault);

            float[] wx = { -0.44f, 0.44f };
            float[] wz = { -0.34f, 0.34f };
            for (int xi = 0; xi < 2; xi++)
            {
                for (int zi = 0; zi < 2; zi++)
                {
                    Part(body, "Wheel_" + xi + "_" + zi, "cylinder", new Vector3(wx[xi], -0.06f, wz[zi]), new Vector3(0f, 0f, 90f), new Vector3(0.56f, 0.08f, 0.56f), darkLeather);
                    Part(body, "Hub_" + xi + "_" + zi, "cylinder", new Vector3(wx[xi], -0.06f, wz[zi]), new Vector3(0f, 0f, 90f), new Vector3(0.22f, 0.10f, 0.22f), steel);
                }
            }

            Transform turret = Node(body, "Turret", new Vector3(0f, 0.28f, 0.06f), Vector3.zero);
            Part(turret, "MortarTube", "cylinder", new Vector3(0f, 0.22f, 0.16f), new Vector3(52f, 0f, 0f), new Vector3(0.36f, 0.42f, 0.36f), darkSteel);
            Part(turret, "MortarRim", "cylinder", new Vector3(0f, 0.45f, 0.44f), new Vector3(52f, 0f, 0f), new Vector3(0.42f, 0.06f, 0.42f), gold);

            Part(body, "CrewTorso", "capsule", new Vector3(-0.24f, 0.38f, -0.36f), Vector3.zero, new Vector3(0.34f, 0.22f, 0.28f), leather);
            Transform head = Node(body, "Head", new Vector3(-0.24f, 0.66f, -0.36f), Vector3.zero);
            Part(head, "CrewHelm", "sphere", new Vector3(0f, 0.10f, 0f), Vector3.zero, new Vector3(0.26f, 0.26f, 0.26f), steel);
            Transform armR = Node(body, "ArmR", new Vector3(-0.08f, 0.52f, -0.32f), Vector3.zero);
            Part(armR, "Ramrod", "cylinder", new Vector3(0f, 0f, 0.24f), new Vector3(90f, 0f, 0f), new Vector3(0.05f, 0.34f, 0.05f), wood);
        }
        else if (type == "gryphon")
        {
            barH = 2.45f;
            ringR = 1.08f;
            colR = 0.62f;

            Material plumage = GetMat("gryphonFeather", Hex("9e7a48"), 0.05f, 0.32f);
            Material lionFur = GetMat("lionFur", Hex("c99848"), 0.05f, 0.30f);
            Material stormGlow = GetMat("stormGlow", Hex("66d9ff"), 0f, 0.5f, true, 1.9f);

            Transform body = Node(r, "Body", new Vector3(0f, 0.55f, 0f), Vector3.zero);
            Part(body, "GryphonChest", "capsule", new Vector3(0f, 0.08f, 0.14f), new Vector3(78f, 0f, 0f), new Vector3(0.56f, 0.42f, 0.50f), plumage);
            Part(body, "LionHind", "capsule", new Vector3(0f, 0.04f, -0.26f), new Vector3(88f, 0f, 0f), new Vector3(0.46f, 0.36f, 0.44f), lionFur);
            Part(body, "TeamSaddle", "cube", new Vector3(0f, 0.26f, -0.02f), Vector3.zero, new Vector3(0.54f, 0.16f, 0.46f), teamDefault);

            Transform head = Node(body, "Head", new Vector3(0f, 0.26f, 0.54f), Vector3.zero);
            Part(head, "EagleHead", "sphere", new Vector3(0f, 0.10f, 0.08f), Vector3.zero, new Vector3(0.34f, 0.32f, 0.38f), clothWhite);
            Part(head, "Beak", "cone", new Vector3(0f, 0.06f, 0.32f), new Vector3(98f, 0f, 0f), new Vector3(0.16f, 0.24f, 0.16f), gold);

            Transform wingL = Node(body, "WingL", new Vector3(-0.24f, 0.22f, 0.06f), Vector3.zero);
            Part(wingL, "WingLMain", "cube", new Vector3(-0.56f, 0.04f, -0.04f), new Vector3(0f, -10f, 8f), new Vector3(1.10f, 0.06f, 0.48f), plumage);
            Part(wingL, "WingLTip", "cube", new Vector3(-1.12f, 0.08f, -0.10f), new Vector3(0f, -18f, 14f), new Vector3(0.54f, 0.04f, 0.34f), clothWhite);

            Transform wingR = Node(body, "WingR", new Vector3(0.24f, 0.22f, 0.06f), Vector3.zero);
            Part(wingR, "WingRMain", "cube", new Vector3(0.56f, 0.04f, -0.04f), new Vector3(0f, 10f, -8f), new Vector3(1.10f, 0.06f, 0.48f), plumage);
            Part(wingR, "WingRTip", "cube", new Vector3(1.12f, 0.08f, -0.10f), new Vector3(0f, 18f, -14f), new Vector3(0.54f, 0.04f, 0.34f), clothWhite);

            Part(body, "RiderTorso", "capsule", new Vector3(0f, 0.52f, -0.02f), Vector3.zero, new Vector3(0.36f, 0.22f, 0.28f), teamDefault);
            Part(body, "RiderHelm", "sphere", new Vector3(0f, 0.80f, 0.02f), Vector3.zero, new Vector3(0.26f, 0.26f, 0.26f), steel);
            Transform armR = Node(body, "ArmR", new Vector3(0.24f, 0.62f, 0.04f), Vector3.zero);
            Part(armR, "HammerHaft", "cylinder", new Vector3(0f, 0.08f, 0.16f), new Vector3(55f, 0f, 0f), new Vector3(0.05f, 0.26f, 0.05f), wood);
            Part(armR, "Glow", "cube", new Vector3(0f, 0.24f, 0.34f), new Vector3(55f, 0f, 0f), new Vector3(0.22f, 0.16f, 0.16f), stormGlow, false);
        }
        else if (type == "dragonhawk")
        {
            barH = 2.75f;
            ringR = 1.28f;
            colR = 0.72f;

            Material scales = GetMat("dragonScales", Hex("b83828"), 0.25f, 0.48f);
            Material belly = GetMat("dragonBelly", Hex("e6a856"), 0.1f, 0.4f);
            Material fireGlow = GetMat("fireGlow", Hex("ff7a1a"), 0f, 0.5f, true, 2.0f);

            Transform body = Node(r, "Body", new Vector3(0f, 0.55f, 0f), Vector3.zero);
            Part(body, "DragonTorso", "capsule", new Vector3(0f, 0.08f, 0.10f), new Vector3(84f, 0f, 0f), new Vector3(0.54f, 0.56f, 0.48f), scales);
            Part(body, "DragonBelly", "capsule", new Vector3(0f, -0.02f, 0.12f), new Vector3(84f, 0f, 0f), new Vector3(0.42f, 0.48f, 0.36f), belly);
            Part(body, "DragonTail", "cone", new Vector3(0f, 0.06f, -0.78f), new Vector3(-86f, 0f, 0f), new Vector3(0.32f, 0.72f, 0.28f), scales);
            Part(body, "TeamBanner", "cube", new Vector3(0f, 0.26f, 0.02f), Vector3.zero, new Vector3(0.56f, 0.14f, 0.48f), teamDefault);

            Transform head = Node(body, "Head", new Vector3(0f, 0.32f, 0.68f), Vector3.zero);
            Part(head, "Snout", "cone", new Vector3(0f, 0.04f, 0.22f), new Vector3(88f, 0f, 0f), new Vector3(0.30f, 0.44f, 0.24f), scales);
            Part(head, "HornL", "cone", new Vector3(-0.12f, 0.18f, -0.06f), new Vector3(-35f, -15f, 15f), new Vector3(0.08f, 0.28f, 0.08f), gold);
            Part(head, "HornR", "cone", new Vector3(0.12f, 0.18f, -0.06f), new Vector3(-35f, 15f, -15f), new Vector3(0.08f, 0.28f, 0.08f), gold);

            Transform wingL = Node(body, "WingL", new Vector3(-0.24f, 0.20f, 0.12f), Vector3.zero);
            Part(wingL, "WingLMembrane", "cube", new Vector3(-0.72f, 0.04f, -0.06f), new Vector3(0f, -12f, 6f), new Vector3(1.42f, 0.05f, 0.58f), scales);
            Part(wingL, "WingLSpar", "cube", new Vector3(-0.72f, 0.06f, 0.22f), new Vector3(0f, -12f, 6f), new Vector3(1.46f, 0.08f, 0.08f), gold);

            Transform wingR = Node(body, "WingR", new Vector3(0.24f, 0.20f, 0.12f), Vector3.zero);
            Part(wingR, "WingRMembrane", "cube", new Vector3(0.72f, 0.04f, -0.06f), new Vector3(0f, 12f, -6f), new Vector3(1.42f, 0.05f, 0.58f), scales);
            Part(wingR, "WingRSpar", "cube", new Vector3(0.72f, 0.06f, 0.22f), new Vector3(0f, 12f, -6f), new Vector3(1.46f, 0.08f, 0.08f), gold);

            Part(body, "RiderTorso", "capsule", new Vector3(0f, 0.52f, 0.02f), Vector3.zero, new Vector3(0.34f, 0.22f, 0.26f), gold);
            Part(body, "TeamCrest", "cone", new Vector3(0f, 0.82f, 0.04f), Vector3.zero, new Vector3(0.24f, 0.26f, 0.24f), teamDefault);
            Transform armR = Node(body, "ArmR", new Vector3(0.22f, 0.60f, 0.08f), Vector3.zero);
            Part(armR, "FireLance", "cylinder", new Vector3(0f, 0.02f, 0.34f), new Vector3(84f, 0f, 0f), new Vector3(0.05f, 0.44f, 0.05f), gold);
            Part(armR, "Glow", "sphere", new Vector3(0f, 0.06f, 0.78f), Vector3.zero, new Vector3(0.18f, 0.18f, 0.24f), fireGlow, false);
        }

        CapsuleCollider col = root.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, colH * 0.5f, 0f);
        col.radius = colR;
        col.height = colH;

        HollowmereView view = root.AddComponent<HollowmereView>();
        view.Configure(type, false, flying, barH, ringR);
        return root;
    }

    public static GameObject CreateBuilding(string type)
    {
        GameObject root = new GameObject("Building_" + type);
        Transform r = root.transform;

        Material stone = GetMat("stone", Hex("7c8288"), 0.05f, 0.28f);
        Material darkStone = GetMat("darkStone", Hex("4b5056"), 0.05f, 0.25f);
        Material plaster = GetMat("plaster", Hex("d6ccb8"), 0f, 0.22f);
        Material timber = GetMat("timber", Hex("5a381d"), 0f, 0.28f);
        Material gold = GetMat("goldMetal", Hex("eab83e"), 0.85f, 0.72f);
        Material windowGlow = GetMat("windowGlow", Hex("ffd66b"), 0f, 0.4f, true, 1.5f);
        Material teamDefault = GetMat("teamDefault", Hex("2b63d1"), 0.1f, 0.4f);

        float barH = 4.6f;
        float ringR = 2.6f;
        Vector3 boxSize = new Vector3(4.2f, 3.4f, 4.2f);

        if (type == "townhall")
        {
            barH = 5.4f;
            ringR = 3.55f;
            boxSize = new Vector3(6.2f, 4.4f, 6.2f);

            Part(r, "Plinth", "cube", new Vector3(0f, 0.20f, 0f), Vector3.zero, new Vector3(6.2f, 0.40f, 6.2f), darkStone);
            Part(r, "KeepBase", "cube", new Vector3(0f, 1.45f, -0.15f), Vector3.zero, new Vector3(4.6f, 2.2f, 4.2f), plaster);
            Part(r, "StoneTrim", "cube", new Vector3(0f, 0.70f, -0.15f), Vector3.zero, new Vector3(4.76f, 0.75f, 4.36f), stone);
            Part(r, "TeamRoofMain", "cube", new Vector3(0f, 3.05f, -0.15f), Vector3.zero, new Vector3(4.9f, 0.95f, 4.5f), teamDefault);
            Part(r, "RoofRidge", "cube", new Vector3(0f, 3.62f, -0.15f), Vector3.zero, new Vector3(4.2f, 0.35f, 1.6f), timber);

            float[] tx = { -2.25f, 2.25f };
            for (int i = 0; i < 2; i++)
            {
                Part(r, "Tower_" + i, "cylinder", new Vector3(tx[i], 1.95f, 1.45f), Vector3.zero, new Vector3(1.35f, 1.75f, 1.35f), stone);
                Part(r, "TeamRoofTower_" + i, "cone", new Vector3(tx[i], 4.25f, 1.45f), Vector3.zero, new Vector3(1.65f, 1.25f, 1.65f), teamDefault);
                Part(r, "TowerFinial_" + i, "sphere", new Vector3(tx[i], 4.92f, 1.45f), Vector3.zero, new Vector3(0.24f, 0.24f, 0.24f), gold);
            }

            Part(r, "GateFrame", "cube", new Vector3(0f, 1.05f, 2.02f), Vector3.zero, new Vector3(1.55f, 1.55f, 0.35f), stone);
            Part(r, "GateDoor", "cube", new Vector3(0f, 0.98f, 2.12f), Vector3.zero, new Vector3(1.15f, 1.35f, 0.20f), timber);
            Part(r, "Window1", "cube", new Vector3(-1.35f, 1.75f, 1.98f), Vector3.zero, new Vector3(0.45f, 0.65f, 0.12f), windowGlow, false);
            Part(r, "Window2", "cube", new Vector3(1.35f, 1.75f, 1.98f), Vector3.zero, new Vector3(0.45f, 0.65f, 0.12f), windowGlow, false);

            Part(r, "Flagpole", "cylinder", new Vector3(0f, 4.45f, 0.5f), Vector3.zero, new Vector3(0.10f, 1.15f, 0.10f), timber);
            Transform flag = Node(r, "Flag", new Vector3(0.05f, 5.25f, 0.5f), Vector3.zero);
            Part(flag, "TeamFlagMesh", "cube", new Vector3(0.55f, 0f, 0f), Vector3.zero, new Vector3(1.05f, 0.52f, 0.05f), teamDefault);
        }
        else if (type == "barracks")
        {
            barH = 4.2f;
            ringR = 2.55f;
            boxSize = new Vector3(4.4f, 3.2f, 4.4f);

            Part(r, "Foundation", "cube", new Vector3(0f, 0.18f, 0f), Vector3.zero, new Vector3(4.4f, 0.36f, 4.4f), darkStone);
            Part(r, "BarracksHall", "cube", new Vector3(0f, 1.25f, -0.25f), Vector3.zero, new Vector3(3.6f, 1.85f, 3.0f), stone);
            Part(r, "TimberFrame", "cube", new Vector3(0f, 1.35f, -0.25f), Vector3.zero, new Vector3(3.72f, 0.26f, 3.12f), timber);
            Part(r, "TeamRoof", "cube", new Vector3(0f, 2.55f, -0.25f), new Vector3(8f, 0f, 0f), new Vector3(3.95f, 0.85f, 3.35f), teamDefault);

            Part(r, "PorchPostL", "cylinder", new Vector3(-1.45f, 1.05f, 1.65f), Vector3.zero, new Vector3(0.22f, 0.90f, 0.22f), timber);
            Part(r, "PorchPostR", "cylinder", new Vector3(1.45f, 1.05f, 1.65f), Vector3.zero, new Vector3(0.22f, 0.90f, 0.22f), timber);
            Part(r, "PorchAwning", "cube", new Vector3(0f, 1.98f, 1.45f), new Vector3(18f, 0f, 0f), new Vector3(3.3f, 0.16f, 1.15f), teamDefault);
            Part(r, "Gate", "cube", new Vector3(0f, 0.95f, 1.28f), Vector3.zero, new Vector3(1.25f, 1.35f, 0.18f), timber);

            Part(r, "Flagpole", "cylinder", new Vector3(-1.65f, 2.75f, 1.55f), Vector3.zero, new Vector3(0.09f, 0.95f, 0.09f), timber);
            Transform flag = Node(r, "Flag", new Vector3(-1.60f, 3.45f, 1.55f), Vector3.zero);
            Part(flag, "TeamFlagMesh", "cube", new Vector3(0.42f, 0f, 0f), Vector3.zero, new Vector3(0.80f, 0.42f, 0.05f), teamDefault);
        }
        else if (type == "aviary")
        {
            barH = 4.9f;
            ringR = 2.55f;
            boxSize = new Vector3(4.2f, 4.1f, 4.2f);

            Material skyGlow = GetMat("aviaryGlow", Hex("7be3ff"), 0f, 0.5f, true, 1.7f);

            Part(r, "Foundation", "cylinder", new Vector3(0f, 0.20f, 0f), Vector3.zero, new Vector3(4.1f, 0.20f, 4.1f), darkStone);
            Part(r, "SpireLower", "cylinder", new Vector3(0f, 1.35f, 0f), Vector3.zero, new Vector3(2.4f, 1.10f, 2.4f), stone);
            Part(r, "RoostDeck", "cylinder", new Vector3(0f, 2.55f, 0f), Vector3.zero, new Vector3(3.4f, 0.22f, 3.4f), timber);
            Part(r, "SpireUpper", "cylinder", new Vector3(0f, 3.15f, 0f), Vector3.zero, new Vector3(1.5f, 0.55f, 1.5f), plaster);
            Part(r, "TeamRoof", "cone", new Vector3(0f, 4.25f, 0f), Vector3.zero, new Vector3(2.2f, 1.25f, 2.2f), teamDefault);
            Part(r, "Glow", "sphere", new Vector3(0f, 5.05f, 0f), Vector3.zero, new Vector3(0.36f, 0.36f, 0.36f), skyGlow, false);

            Transform flag = Node(r, "Flag", new Vector3(1.55f, 3.10f, 0f), Vector3.zero);
            Part(flag, "TeamFlagMesh", "cube", new Vector3(0.38f, 0f, 0f), Vector3.zero, new Vector3(0.72f, 0.36f, 0.05f), teamDefault);
        }

        BoxCollider box = root.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, boxSize.y * 0.5f, 0f);
        box.size = boxSize;

        HollowmereView view = root.AddComponent<HollowmereView>();
        view.Configure(type, true, false, barH, ringR);
        return root;
    }

    public static GameObject CreateNode(string type)
    {
        GameObject root = new GameObject("Node_" + type);
        Transform r = root.transform;

        if (type == "gold")
        {
            Material rock = GetMat("mineRock", Hex("5c5852"), 0.05f, 0.25f);
            Material darkRock = GetMat("mineDark", Hex("292622"), 0f, 0.2f);
            Material timber = GetMat("timber", Hex("5a381d"), 0f, 0.28f);
            Material ore = GetMat("goldOre", Hex("ffd23f"), 0.88f, 0.78f, true, 1.25f);

            Part(r, "MoundMain", "sphere", new Vector3(0f, 0.72f, 0f), Vector3.zero, new Vector3(3.1f, 1.85f, 2.8f), rock);
            Part(r, "MoundSide", "sphere", new Vector3(-0.95f, 0.55f, 0.45f), Vector3.zero, new Vector3(1.8f, 1.35f, 1.7f), rock);
            Part(r, "ShaftOpening", "cube", new Vector3(0f, 0.62f, 1.15f), Vector3.zero, new Vector3(1.15f, 1.15f, 0.55f), darkRock);
            Part(r, "BeamL", "cube", new Vector3(-0.62f, 0.68f, 1.32f), Vector3.zero, new Vector3(0.18f, 1.25f, 0.20f), timber);
            Part(r, "BeamR", "cube", new Vector3(0.62f, 0.68f, 1.32f), Vector3.zero, new Vector3(0.18f, 1.25f, 0.20f), timber);
            Part(r, "BeamTop", "cube", new Vector3(0f, 1.32f, 1.32f), Vector3.zero, new Vector3(1.52f, 0.20f, 0.22f), timber);

            Part(r, "Vein1", "cube", new Vector3(1.05f, 0.72f, 0.85f), new Vector3(24f, 35f, 18f), new Vector3(0.52f, 0.48f, 0.52f), ore);
            Part(r, "Vein2", "cube", new Vector3(-1.15f, 0.85f, 0.75f), new Vector3(15f, -28f, 32f), new Vector3(0.46f, 0.44f, 0.46f), ore);
            Part(r, "Vein3", "cube", new Vector3(0.35f, 1.48f, 0.25f), new Vector3(38f, 12f, -20f), new Vector3(0.48f, 0.42f, 0.48f), ore);

            SphereCollider sc = root.AddComponent<SphereCollider>();
            sc.center = new Vector3(0f, 0.8f, 0f);
            sc.radius = 1.65f;
        }
        else
        {
            Material bark = GetMat("treeBark", Hex("54361d"), 0f, 0.22f);
            Material leaf1 = GetMat("leafDark", Hex("245724"), 0f, 0.28f);
            Material leaf2 = GetMat("leafMid", Hex("34742d"), 0f, 0.30f);
            Material leaf3 = GetMat("leafLight", Hex("4b8f38"), 0f, 0.32f);

            Part(r, "Trunk", "cylinder", new Vector3(0f, 0.95f, 0f), Vector3.zero, new Vector3(0.42f, 0.95f, 0.42f), bark);
            Part(r, "CanopyBase", "sphere", new Vector3(0f, 2.05f, 0f), Vector3.zero, new Vector3(1.95f, 1.45f, 1.95f), leaf1);
            Part(r, "CanopyMid", "sphere", new Vector3(0.22f, 2.65f, -0.15f), Vector3.zero, new Vector3(1.55f, 1.25f, 1.55f), leaf2);
            Part(r, "CanopyTop", "sphere", new Vector3(-0.12f, 3.15f, 0.12f), Vector3.zero, new Vector3(1.05f, 0.95f, 1.05f), leaf3);

            CapsuleCollider cc = root.AddComponent<CapsuleCollider>();
            cc.center = new Vector3(0f, 1.5f, 0f);
            cc.radius = 0.85f;
            cc.height = 3.2f;
        }

        return root;
    }

    public static GameObject CreateProjectile(string kind)
    {
        GameObject root = new GameObject("Proj_" + kind);
        Transform r = root.transform;

        if (kind == "bullet")
        {
            Material m = GetMat("bulletGlow", Hex("ffe885"), 0f, 0.5f, true, 2.0f);
            Part(r, "Slug", "capsule", Vector3.zero, new Vector3(90f, 0f, 0f), new Vector3(0.10f, 0.26f, 0.10f), m, false);
        }
        else if (kind == "orb")
        {
            Material core = GetMat("orbCore", Hex("f3d4ff"), 0f, 0.5f, true, 2.2f);
            Material aura = GetMat("orbAura", Hex("a64dff"), 0f, 0.5f, true, 1.6f);
            Part(r, "Core", "sphere", Vector3.zero, Vector3.zero, new Vector3(0.26f, 0.26f, 0.26f), core, false);
            Part(r, "Aura", "sphere", Vector3.zero, Vector3.zero, new Vector3(0.42f, 0.42f, 0.42f), aura, false);
        }
        else if (kind == "shell")
        {
            Material iron = GetMat("darkSteel", Hex("383d44"), 0.8f, 0.6f);
            Material spark = GetMat("sparkGlow", Hex("ff8822"), 0f, 0.5f, true, 2.0f);
            Part(r, "Bomb", "sphere", Vector3.zero, Vector3.zero, new Vector3(0.36f, 0.36f, 0.36f), iron);
            Part(r, "Fuse", "sphere", new Vector3(0f, 0.22f, 0f), Vector3.zero, new Vector3(0.14f, 0.14f, 0.14f), spark, false);
        }
        else if (kind == "hammer")
        {
            Material wood = GetMat("wood", Hex("7a4e28"), 0f, 0.28f);
            Material storm = GetMat("stormGlow", Hex("66d9ff"), 0f, 0.5f, true, 2.0f);
            Part(r, "Haft", "cylinder", Vector3.zero, Vector3.zero, new Vector3(0.07f, 0.30f, 0.07f), wood, false);
            Part(r, "Head", "cube", new Vector3(0f, 0.24f, 0f), Vector3.zero, new Vector3(0.32f, 0.18f, 0.18f), storm, false);
        }
        else
        {
            Material inner = GetMat("fireInner", Hex("fff08a"), 0f, 0.5f, true, 2.2f);
            Material outer = GetMat("fireOuter", Hex("ff5a14"), 0f, 0.5f, true, 1.8f);
            Part(r, "Inner", "sphere", Vector3.zero, Vector3.zero, new Vector3(0.28f, 0.28f, 0.36f), inner, false);
            Part(r, "Outer", "sphere", new Vector3(0f, 0f, -0.06f), Vector3.zero, new Vector3(0.42f, 0.42f, 0.54f), outer, false);
        }

        return root;
    }

    public static GameObject CreateRingFx()
    {
        GameObject root = new GameObject("RingFx");
        Material m = GetMat("ringFx", Hex("ffd65c", 0.72f), 0f, 0.5f, true, 1.5f);
        Part(root.transform, "Disc", "cylinder", Vector3.zero, Vector3.zero, new Vector3(1f, 0.02f, 1f), m, false);
        return root;
    }

    public static GameObject CreateBeamFx()
    {
        GameObject root = new GameObject("BeamFx");
        Material m = GetMat("beamFx", Hex("ffe875", 0.85f), 0f, 0.5f, true, 1.9f);
        Part(root.transform, "Ray", "cylinder", Vector3.zero, new Vector3(90f, 0f, 0f), new Vector3(1f, 0.5f, 1f), m, false);
        return root;
    }
}