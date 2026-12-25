using System.Collections.Generic;
using UnityEngine;

public class HollowmereEnvironment : MonoBehaviour
{
    const float MAP_W = 96f;
    const float MAP_D = 60f;

    struct Burst
    {
        public GameObject go;
        public Vector3 vel;
        public float life;
        public float maxLife;
        public float gravity;
        public float startScale;
        public float endScale;
    }

    readonly List<Burst> bursts = new List<Burst>();
    readonly List<Object> createdAssets = new List<Object>();
    Transform envRoot;
    Light sunLight;

    static Shader cachedUnlitShader;

    static Shader UnlitShader()
    {
        if (cachedUnlitShader != null) return cachedUnlitShader;
        cachedUnlitShader = Shader.Find("Sprites/Default");
        if (cachedUnlitShader == null) cachedUnlitShader = Shader.Find("Unlit/Color");
        if (cachedUnlitShader == null) cachedUnlitShader = HollowmereArt.LitShader();
        return cachedUnlitShader;
    }

    static Color Hex(string hex, float a = 1f)
    {
        Color c;
        if (!ColorUtility.TryParseHtmlString("#" + hex, out c)) c = Color.gray;
        c.a = a;
        return c;
    }

    public void BuildWorld(HollowmereMap battlefield)
    {
        map = battlefield;
        if (envRoot != null) { envRoot.gameObject.SetActive(false); Destroy(envRoot.gameObject); }
        // free the previous map's terrain textures and effects
        foreach (var o in createdAssets) if (o != null) Destroy(o);
        createdAssets.Clear(); bursts.Clear();
        LoadLayout();
        envRoot = new GameObject("HollowmereEnvironment").transform;
        envRoot.SetParent(transform, false);
        batches.Clear();

        SetupLighting();
        BuildTerrain();
        BuildScatter();
        BuildFortifications();
    }

    void SetupLighting()
    {
        // warm low sun against cool sky fill
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.46f, 0.58f, 0.80f, 1f);
        RenderSettings.ambientEquatorColor = new Color(0.36f, 0.38f, 0.42f, 1f);
        RenderSettings.ambientGroundColor = new Color(0.20f, 0.17f, 0.13f, 1f);

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.20f, 0.24f, 0.30f, 1f); // start/end follow the camera

        foreach (var l in FindObjectsByType<Light>())
            if (l.type == LightType.Directional) { sunLight = l; break; }
        if (sunLight == null)
        {
            var lg = new GameObject("SunLight");
            lg.transform.SetParent(transform, false);
            sunLight = lg.AddComponent<Light>();
            sunLight.type = LightType.Directional;
        }
        sunLight.transform.rotation = Quaternion.Euler(36f, -12f, 0f);
        sunLight.color = new Color(1.0f, 0.86f, 0.64f, 1f);
        sunLight.intensity = 1.55f;
        sunLight.shadows = LightShadows.Soft;
        sunLight.shadowStrength = 0.78f;
        sunLight.shadowBias = 0.04f;
        sunLight.shadowNormalBias = 0.3f;
        SetShadowDistance(130f);
    }

    // The long isometric camera sits well past the default shadow distance. Set it without a hard URP dependency.
    float oldShadowDistance = -1f;
    void SetShadowDistance(float d)
    {
        QualitySettings.shadowDistance = d;
        var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
        if (rp == null) return;
        var p = rp.GetType().GetProperty("shadowDistance");
        if (p == null || !p.CanWrite) return;
        if (oldShadowDistance < 0f) oldShadowDistance = (float)p.GetValue(rp, null);
        p.SetValue(rp, d, null);
    }

    // ---------- terrain: CPU vertex displacement + baked procedural splat textures ----------
    static readonly List<Vector2[]> Roads = new List<Vector2[]>();
    static readonly List<Vector2> Plazas = new List<Vector2>();
    static readonly List<float> PlazaRadius = new List<float>();
    HollowmereMap map;

    static Vector2 W2(float x, float y) { return new Vector2(x * 0.1f, (600f - y) * 0.1f); }
    static void Plaza(Vector2 at, float r) { Plazas.Add(W2(at.x, at.y)); PlazaRadius.Add(r); }

    void LoadLayout()
    {
        Roads.Clear(); Plazas.Clear(); PlazaRadius.Clear();
        foreach (var line in map.roads)
        {
            var pts = new Vector2[line.Length];
            for (int i = 0; i < line.Length; i++) pts[i] = W2(line[i][0], line[i][1]);
            Roads.Add(pts);
        }
        Plaza(map.player, 6.2f); Plaza(map.enemy, 6.2f); Plaza(map.barracks, 3.8f); Plaza(map.aviary, 3.8f);
        if (map.enemy2.HasValue) Plaza(map.enemy2.Value, 5.5f);
    }

    const float Margin = 26f;
    public Texture2D MinimapTexture { get; private set; }

    static float RoadDistance(Vector2 p)
    {
        float best = 999f;
        foreach (var pts in Roads)
            for (int i = 0; i < pts.Length - 1; i++) best = Mathf.Min(best, DistanceToSegment(p, pts[i], pts[i + 1]));
        return best;
    }

    static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
        return Vector2.Distance(p, a + ab * t);
    }

    /// <summary>Gameplay runs on the y = 0 plane, so relief stays within a few cm inside the map and rises outside.</summary>
    public static float HeightAt(float x, float z)
    {
        float inside = (Mathf.PerlinNoise(x * 0.17f + 5f, z * 0.17f + 9f) - 0.55f) * 0.22f
                     + (Mathf.PerlinNoise(x * 0.7f, z * 0.7f) - 0.5f) * 0.05f;
        inside = Mathf.Min(inside, 0.02f);
        float road = 1f - Mathf.Clamp01((RoadDistance(new Vector2(x, z)) - 1.4f) / 1.6f);
        inside = Mathf.Lerp(inside, -0.07f, road);
        float out_ = Mathf.Max(Mathf.Max(-x, x - MAP_W), Mathf.Max(-z, z - MAP_D));
        if (out_ <= 0.5f) return inside;
        float k = Mathf.SmoothStep(0f, 1f, (out_ - 0.5f) / 9f);
        float ridge = 1f - Mathf.Abs(Mathf.PerlinNoise(x * 0.085f + 31f, z * 0.085f + 17f) * 2f - 1f);
        float crag = Mathf.PerlinNoise(x * 0.33f, z * 0.33f);
        // keep the near (south-west) rim low so it never hides the battlefield
        float near = (z < 0f || x < 0f) ? 0.35f : 1f;
        return inside + k * (ridge * ridge * 6.5f + crag * 1.6f) * near;
    }

    static Color Layer(HollowmereArt.TexSet t, float x, float z, float tile, out float h)
    {
        const int N = HollowmereArt.Size;
        int u = ((int)((x + Margin) / tile * N)) % N, v = ((int)((z + Margin) / tile * N)) % N;
        h = t.height[v * N + u];
        return t.pixels[v * N + u];
    }

    void BuildTerrain()
    {
        var grass = HollowmereArt.Get(HollowmereArt.Surf.Grass);
        var dirt = HollowmereArt.Get(HollowmereArt.Surf.Dirt);
        var rock = HollowmereArt.Get(HollowmereArt.Surf.Rock);
        var cobble = HollowmereArt.Get(HollowmereArt.Surf.Blocks);

        float spanX = MAP_W + Margin * 2f, spanZ = MAP_D + Margin * 2f;
        const int TW = 2048, TH = 1536;
        var albedo = new Color[TW * TH];
        var height = new float[TW * TH];
        Color ground = Hex(map.groundHex);
        for (int y = 0; y < TH; y++)
        {
            float z = y / (float)(TH - 1) * spanZ - Margin;
            for (int x = 0; x < TW; x++)
            {
                float wx = x / (float)(TW - 1) * spanX - Margin;
                float hg, hd, hr, hc;
                Color c = Layer(grass, wx, z, 7f, out hg);
                float h = hg * 0.5f;
                float macro = Mathf.PerlinNoise(wx * 0.11f + 3f, z * 0.11f + 7f);
                float detail = Mathf.PerlinNoise(wx * 0.6f, z * 0.6f) - 0.5f;
                if (map.groundBlend > 0f) c = Color.Lerp(c, ground * (0.55f + c.grayscale * 1.3f), map.groundBlend);

                float bare = Mathf.Clamp01((macro - 0.58f + detail * 0.3f) * 5f);
                float road = Mathf.Clamp01((2.6f - RoadDistance(new Vector2(wx, z)) + detail * 1.8f) * 1.3f);
                float d = Mathf.Max(bare * 0.85f, road);
                Color cd = Layer(dirt, wx, z, 5f, out hd);
                c = Color.Lerp(c, cd, d); h = Mathf.Lerp(h, hd, d);

                float paved = 0f;
                for (int i = 0; i < Plazas.Count; i++)
                    paved = Mathf.Max(paved, Mathf.Clamp01((PlazaRadius[i] - Vector2.Distance(new Vector2(wx, z), Plazas[i]) + detail * 2.5f) * 0.9f));
                if (paved > 0f)
                {
                    Color cc = Layer(cobble, wx, z, 4f, out hc) * 0.82f; cc.a = 1f;
                    float a = Mathf.Clamp01(paved * 1.6f - (1f - hc) * 0.5f);
                    c = Color.Lerp(c, cc, a); h = Mathf.Lerp(h, hc, a);
                }

                float outside = Mathf.Max(Mathf.Max(-wx, wx - MAP_W), Mathf.Max(-z, z - MAP_D));
                float stony = Mathf.Clamp01((outside - 2.5f + detail * 4f) * 0.35f) * Mathf.Clamp01(0.35f + macro);
                if (stony > 0f)
                {
                    Color cr = Layer(rock, wx, z, 9f, out hr);
                    c = Color.Lerp(c, cr, stony); h = Mathf.Lerp(h, hr, stony);
                }
                float shade = 0.84f + macro * 0.3f;
                c.r *= shade; c.g *= shade; c.b *= shade; c.a = 1f;
                albedo[y * TW + x] = c; height[y * TW + x] = h;
            }
        }
        Texture2D alb = HollowmereArt.MakeTexture(TW, TH, albedo, false, true);
        Texture2D nrm = HollowmereArt.MakeTexture(TW, TH, HollowmereArt.NormalsFromHeight(height, TW, TH, 2.0f, false), true, true);
        createdAssets.Add(alb); createdAssets.Add(nrm);

        // minimap: the playable rectangle only, top of texture = north
        const int MW = 192, MH = 120;
        var mini = new Color[MW * MH];
        for (int y = 0; y < MH; y++)
            for (int x = 0; x < MW; x++)
            {
                int tx = (int)((Margin + (x + 0.5f) / MW * MAP_W) / spanX * TW);
                int ty = (int)((Margin + (y + 0.5f) / MH * MAP_D) / spanZ * TH);
                Color c = albedo[ty * TW + tx] * 0.95f; c.a = 1f;
                mini[y * MW + x] = c;
            }
        MinimapTexture = HollowmereArt.MakeTexture(MW, MH, mini, false, true);
        createdAssets.Add(MinimapTexture);

        const float Cell = 0.5f;
        int nx = Mathf.CeilToInt(spanX / Cell), nz = Mathf.CeilToInt(spanZ / Cell);
        var verts = new Vector3[(nx + 1) * (nz + 1)];
        var uvs = new Vector2[verts.Length];
        var tris = new int[nx * nz * 6];
        for (int j = 0; j <= nz; j++)
            for (int i = 0; i <= nx; i++)
            {
                float u = i / (float)nx, v = j / (float)nz;
                float x = u * spanX - Margin, z = v * spanZ - Margin;
                verts[j * (nx + 1) + i] = new Vector3(x, HeightAt(x, z), z);
                uvs[j * (nx + 1) + i] = new Vector2(u, v);
            }
        int k = 0;
        for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                int a = j * (nx + 1) + i, b = a + 1, c = a + nx + 1, d = c + 1;
                tris[k++] = a; tris[k++] = c; tris[k++] = b;
                tris[k++] = b; tris[k++] = c; tris[k++] = d;
            }
        var mesh = new Mesh { name = "HollowmereTerrain", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.vertices = verts; mesh.uv = uvs; mesh.triangles = tris;
        mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
        createdAssets.Add(mesh);

        Material mat = HollowmereArt.NewMaterial(alb, nrm, null, null, Color.white, false);
        mat.DisableKeyword("_METALLICSPECGLOSSMAP"); mat.DisableKeyword("_METALLICGLOSSMAP"); mat.DisableKeyword("_OCCLUSIONMAP");
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.08f);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.08f);
        createdAssets.Add(mat);

        var go = new GameObject("BattlefieldGround");
        go.transform.SetParent(envRoot, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.receiveShadows = true;
    }

    // ---------- GPU-instanced scatter ----------
    class Batch
    {
        public Mesh mesh; public Material mat; public bool shadows;
        public readonly List<Matrix4x4> m = new List<Matrix4x4>();
    }
    readonly Dictionary<string, Batch> batches = new Dictionary<string, Batch>();

    void Add(string key, Mesh mesh, Material mat, bool shadows, Vector3 p, float yaw, Vector3 scale)
    {
        Batch b;
        if (!batches.TryGetValue(key, out b)) { b = new Batch { mesh = mesh, mat = mat, shadows = shadows }; batches[key] = b; }
        b.m.Add(Matrix4x4.TRS(p, Quaternion.Euler(0f, yaw, 0f), scale));
    }

    void BuildScatter()
    {
        var rng = new System.Random(42077);
        System.Func<float, float, float> R = (a, b) => a + (float)rng.NextDouble() * (b - a);

        var tuftB = new HollowmereMesh();
        Material grassMat = HollowmereArt.Pbr(HollowmereArt.Surf.Grass, Hex(map.grassHex));
        for (int i = 0; i < 9; i++)
        {
            float a = i * 2.4f, r = 0.02f + 0.02f * i;
            Vector3 p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), side = new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a)) * 0.035f;
            Vector3 tip = p + new Vector3(Mathf.Cos(a) * 0.1f, 0.22f + (i % 3) * 0.07f, Mathf.Sin(a) * 0.1f);
            Vector2 u0 = Vector2.zero, u1 = new Vector2(0.2f, 0f), u2 = new Vector2(0.1f, 0.4f);
            tuftB.Tri("t", grassMat, p - side, tip, p + side, u0, u2, u1);
            tuftB.Tri("t", grassMat, p - side, p + side, tip, u0, u1, u2);
        }
        var pebbleB = new HollowmereMesh();
        Material rockMat = HollowmereArt.Pbr(HollowmereArt.Surf.Rock, Hex("c4c0b4"));
        pebbleB.Tube("r", rockMat, new Vector3(0f, -0.1f, 0f), new Vector3(0.05f, 0.18f, 0.03f), 0.34f, 0.28f, 7, false);
        pebbleB.Tube("r", rockMat, new Vector3(0.05f, 0.18f, 0.03f), new Vector3(0.02f, 0.38f, 0f), 0.28f, 0f, 7);
        var flowerB = new HollowmereMesh();
        Material petal = HollowmereArt.Pbr(HollowmereArt.Surf.Cloth, Hex("f2d25a"));
        flowerB.Tube("f", petal, new Vector3(0f, 0.12f, 0f), new Vector3(0f, 0.19f, 0f), 0.02f, 0.07f, 6);
        Mesh tuft = tuftB.ToMesh("t"), pebble = pebbleB.ToMesh("r"), flower = flowerB.ToMesh("f");
        createdAssets.Add(tuft); createdAssets.Add(pebble); createdAssets.Add(flower);

        // clumped meadows
        for (int c = 0; c < 900; c++)
        {
            float cx = R(-4f, MAP_W + 4f), cz = R(-4f, MAP_D + 4f);
            for (int i = 0; i < 9; i++)
            {
                float x = cx + R(-1.1f, 1.1f), z = cz + R(-1.1f, 1.1f);
                var p = new Vector2(x, z);
                if (RoadDistance(p) < 2.6f || OnPlaza(p)) continue;
                Add("tuft", tuft, grassMat, false, new Vector3(x, HeightAt(x, z), z), R(0f, 360f), Vector3.one * R(0.6f, 1.25f));
                if (c % 11 == 0 && i < 4) Add("flower", flower, petal, false, new Vector3(x + 0.15f, HeightAt(x, z), z), 0f, Vector3.one);
            }
        }
        // pebbles inside the map stay small so nothing looks like an obstacle
        for (int i = 0; i < 700; i++)
        {
            float x = R(0f, MAP_W), z = R(0f, MAP_D);
            float s = R(0.15f, 0.45f);
            if (OnPlaza(new Vector2(x, z))) continue;
            Add("pebble", pebble, rockMat, false, new Vector3(x, HeightAt(x, z), z), R(0f, 360f), new Vector3(s, s * 0.7f, s));
        }
        // boulders and forest beyond the playable edge
        for (int i = 0; i < 1500; i++)
        {
            float x = R(-Margin + 2f, MAP_W + Margin - 2f), z = R(-Margin + 2f, MAP_D + Margin - 2f);
            float outside = Mathf.Max(Mathf.Max(-x, x - MAP_W), Mathf.Max(-z, z - MAP_D));
            if (outside < 1.6f) continue;
            var pos = new Vector3(x, HeightAt(x, z) - 0.1f, z);
            if (i % 5 == 0)
            {
                float s = R(1.2f, 3.6f);
                Add("boulder", pebble, rockMat, true, pos, R(0f, 360f), new Vector3(s, s * R(0.8f, 1.5f), s));
            }
            else
            {
                int v = rng.Next(5);
                var t = HollowmereFoliage.Get(v, true);
                float yaw = R(0f, 360f), s = R(0.75f, 1.25f);
                Add("bark" + v, t.bark, HollowmereFoliage.BarkMat, true, pos, yaw, Vector3.one * s);
                Add("leaf" + v, t.leaves, HollowmereFoliage.LeafMat, true, pos, yaw, Vector3.one * s);
            }
        }
    }

    static bool OnPlaza(Vector2 p)
    {
        for (int i = 0; i < Plazas.Count; i++) if (Vector2.Distance(p, Plazas[i]) < PlazaRadius[i]) return true;
        return false;
    }

    void DrawScatter()
    {
        if (envRoot == null) return;
        foreach (var b in batches.Values)
        {
            var rp = new RenderParams(b.mat)
            {
                shadowCastingMode = b.shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off,
                receiveShadows = true,
                worldBounds = new Bounds(new Vector3(MAP_W * 0.5f, 3f, MAP_D * 0.5f), new Vector3(MAP_W + Margin * 2f, 20f, MAP_D + Margin * 2f))
            };
            for (int start = 0; start < b.m.Count; start += 1023)
                Graphics.RenderMeshInstanced(rp, b.mesh, 0, b.m, Mathf.Min(1023, b.m.Count - start), start);
        }
    }

    // Ramparts hug the map edge behind each base, where units cannot usefully walk. They are visual only.
    void BuildFortifications()
    {
        var holder = new GameObject("Fortifications").transform;
        holder.SetParent(envRoot, false);
        Rampart(holder, map.player, 3);
        Rampart(holder, map.enemy, 5);
        if (map.enemy2.HasValue) Rampart(holder, map.enemy2.Value, 7);
    }

    static void Rampart(Transform holder, Vector2 at, int seed)
    {
        Vector2 w = W2(at.x, at.y);
        bool west = w.x < MAP_W * 0.5f, south = w.y < MAP_D * 0.5f;
        // only bases close to a corner get walls
        if (Mathf.Abs(w.x - (west ? 0f : MAP_W)) > 18f || Mathf.Abs(w.y - (south ? 0f : MAP_D)) > 18f) return;
        float x = west ? 0.1f : 95.9f, z = south ? -0.2f : 60.2f;
        HollowmereArchitect.BuildRampart(holder, new Vector3(x, 0f, south ? 1f : 43f), new Vector3(x, 0f, south ? 17f : 59f), seed);
        HollowmereArchitect.BuildRampart(holder, new Vector3(west ? 1.6f : 79f, 0f, z), new Vector3(west ? 17f : 94.4f, 0f, z), seed + 1);
    }

    public void SpawnBurst(Vector3 worldPos, Color color, int count = 8, float speed = 3.5f, float scale = 0.22f, float life = 0.45f, float gravity = 7.5f)
    {
        if (envRoot == null) return;
        Material mat = new Material(UnlitShader());
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        createdAssets.Add(mat);

        for (int i = 0; i < count; i++)
        {
            GameObject p = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            p.name = "FxBurst";
            Destroy(p.GetComponent<Collider>());
            p.transform.SetParent(envRoot, false);
            p.transform.position = worldPos + Random.insideUnitSphere * 0.25f;
            p.transform.localScale = Vector3.one * scale;
            MeshRenderer mr = p.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            Vector3 dir = Random.onUnitSphere;
            dir.y = Mathf.Abs(dir.y) * 0.85f + 0.35f;

            bursts.Add(new Burst
            {
                go = p,
                vel = dir * Random.Range(speed * 0.55f, speed * 1.15f),
                life = life * Random.Range(0.75f, 1.15f),
                maxLife = life,
                gravity = gravity,
                startScale = scale,
                endScale = 0.02f
            });
        }
    }

    void Update()
    {
        DrawScatter();
        float dt = Time.deltaTime;
        for (int i = bursts.Count - 1; i >= 0; i--)
        {
            Burst b = bursts[i];
            b.life -= dt;
            if (b.life <= 0f || b.go == null)
            {
                if (b.go != null) Destroy(b.go);
                bursts.RemoveAt(i);
                continue;
            }

            b.vel.y -= b.gravity * dt;
            b.go.transform.position += b.vel * dt;
            float t = 1f - Mathf.Clamp01(b.life / Mathf.Max(0.01f, b.maxLife));
            float s = Mathf.Lerp(b.startScale, b.endScale, t);
            b.go.transform.localScale = Vector3.one * s;
            bursts[i] = b;
        }
    }

    void OnDestroy()
    {
        if (oldShadowDistance >= 0f) SetShadowDistance(oldShadowDistance);
        for (int i = 0; i < createdAssets.Count; i++)
        {
            if (createdAssets[i] != null) Destroy(createdAssets[i]);
        }
    }
}