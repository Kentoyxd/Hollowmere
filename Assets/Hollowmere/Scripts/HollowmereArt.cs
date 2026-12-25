using System.Collections.Generic;
using UnityEngine;

/// <summary>Procedural, tileable PBR texture sets, material creation and a bucketed mesh builder.</summary>
public static class HollowmereArt
{
    public enum Surf { Grass, Dirt, Rock, Blocks, Planks, Shingles, Plaster, Metal, Bark, Leaf, Cloth, Leather, Gold }

    public class TexSet { public Texture2D albedo, normal, occlusion; public float[] height; public Color[] pixels; public float smooth; }

    public const int Size = 256;
    static readonly Dictionary<Surf, TexSet> sets = new Dictionary<Surf, TexSet>();
    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    static readonly Dictionary<string, Texture2D> masks = new Dictionary<string, Texture2D>();

    // ---------- tileable noise ----------
    static float Hash(int x, int y, int s)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263 + s * 1442695041;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0x7fffffff) / (float)int.MaxValue;
        }
    }
    static int Wrap(int v, int p) { v %= p; return v < 0 ? v + p : v; }

    public static float Noise(float u, float v, int period, int seed)
    {
        float x = u * period, y = v * period;
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
        float fx = x - xi, fy = y - yi;
        fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
        float a = Hash(Wrap(xi, period), Wrap(yi, period), seed), b = Hash(Wrap(xi + 1, period), Wrap(yi, period), seed);
        float c = Hash(Wrap(xi, period), Wrap(yi + 1, period), seed), d = Hash(Wrap(xi + 1, period), Wrap(yi + 1, period), seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }

    public static float Fbm(float u, float v, int period, int seed, int octaves = 4)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        for (int i = 0; i < octaves; i++)
        {
            sum += Noise(u, v, period << i, seed + i * 17) * amp;
            norm += amp; amp *= 0.5f;
        }
        return sum / norm;
    }

    static float Cellular(float u, float v, int period, int seed, out float id)
    {
        float x = u * period, y = v * period;
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
        float d1 = 9f, d2 = 9f; id = 0f;
        for (int oy = -1; oy <= 1; oy++)
            for (int ox = -1; ox <= 1; ox++)
            {
                int cx = xi + ox, cy = yi + oy, wx = Wrap(cx, period), wy = Wrap(cy, period);
                float dx = cx + Hash(wx, wy, seed) - x, dy = cy + Hash(wx, wy, seed + 1) - y;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d < d1) { d2 = d1; d1 = d; id = Hash(wx, wy, seed + 2); }
                else if (d < d2) d2 = d;
            }
        return d2 - d1; // 0 on cell borders
    }

    static Color Rgb(int hex) { return new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, 1f); }

    // ---------- surfaces ----------
    static void Sample(Surf s, float u, float v, out Color c, out float h)
    {
        float n = Fbm(u, v, 8, 11), fine = Fbm(u, v, 64, 29, 2);
        switch (s)
        {
            case Surf.Grass:
            {
                float blade = Noise(u, v * 0.5f, 128, 5) * 0.6f + fine * 0.4f;
                c = Color.Lerp(Rgb(0x23401c), Rgb(0x58822f), n);
                c = Color.Lerp(c, Rgb(0x8a9a45), Mathf.Clamp01((Fbm(u, v, 4, 91) - 0.55f) * 3f));
                c *= 0.75f + blade * 0.55f; h = blade * 0.6f + n * 0.4f; break;
            }
            case Surf.Dirt:
            {
                float id; float e = Cellular(u, v, 22, 7, out id);
                float pebble = id > 0.72f ? Mathf.Clamp01(e * 2.5f) : 0f;
                c = Color.Lerp(Rgb(0x4f3b26), Rgb(0x8a6c46), n);
                c = Color.Lerp(c, Rgb(0x9a907e), pebble * 0.7f);
                c *= 0.8f + fine * 0.4f; h = n * 0.35f + pebble * 0.55f + fine * 0.1f; break;
            }
            case Surf.Rock:
            {
                float id; float e = Cellular(u + n * 0.12f, v + fine * 0.05f, 6, 13, out id);
                float crack = Mathf.Clamp01(e * 6f);
                c = Color.Lerp(Rgb(0x4a4d4c), Rgb(0x8c887c), n * 0.7f + id * 0.3f) * (0.55f + crack * 0.45f) * (0.85f + fine * 0.3f);
                h = crack * 0.45f + n * 0.45f + fine * 0.1f; break;
            }
            case Surf.Blocks:
            {
                float row = v * 6f; int r = Mathf.FloorToInt(row);
                float col = u * 4f + (r & 1) * 0.5f;
                float ex = Mathf.Min(col - Mathf.Floor(col), 1f - (col - Mathf.Floor(col))) * 1.5f;
                float ey = Mathf.Min(row - r, 1f - (row - r));
                float bevel = Mathf.Clamp01(Mathf.Min(ex, ey) * 9f - (fine - 0.5f));
                float tone = Hash(Wrap(Mathf.FloorToInt(col), 4), Wrap(r, 6), 3);
                c = Color.Lerp(Rgb(0x8d8d88), Rgb(0xc4bfb0), tone) * (0.8f + n * 0.4f);
                c = Color.Lerp(Rgb(0x494640), c, bevel);
                h = bevel * 0.75f + n * 0.2f + fine * 0.05f; break;
            }
            case Surf.Planks:
            {
                float p = u * 6f; int i = Mathf.FloorToInt(p);
                float gap = Mathf.Clamp01(Mathf.Min(p - i, 1f - (p - i)) * 14f);
                float grain = Noise(u * 1f, v * 0.125f, 64, 41 + i);
                c = Color.Lerp(Rgb(0x8c6a48), Rgb(0xd0ad80), grain * 0.7f + Hash(i, 0, 9) * 0.3f) * (0.45f + gap * 0.55f);
                h = gap * 0.6f + grain * 0.4f; break;
            }
            case Surf.Shingles: // near-neutral so team colour tints it cleanly
            {
                float row = v * 8f; int r = Mathf.FloorToInt(row);
                float col = u * 8f + (r & 1) * 0.5f;
                float fx = col - Mathf.Floor(col), fy = row - r;
                float scallop = fy - Mathf.Abs(fx - 0.5f) * 0.35f;
                float edge = Mathf.Clamp01(Mathf.Min(fx, 1f - fx) * 10f);
                float tone = 0.72f + Hash(Wrap(Mathf.FloorToInt(col), 8), Wrap(r, 8), 4) * 0.28f;
                float l = tone * (0.55f + 0.45f * Mathf.Clamp01(scallop * 1.6f)) * (0.65f + 0.35f * edge) * (0.9f + fine * 0.2f);
                c = new Color(l, l, l, 1f); h = (1f - fy) * 0.7f * edge + fine * 0.1f; break;
            }
            case Surf.Plaster:
            {
                float l = 0.82f + n * 0.2f + (fine - 0.5f) * 0.12f;
                c = new Color(l, l * 0.97f, l * 0.91f, 1f); h = n * 0.6f + fine * 0.4f; break;
            }
            case Surf.Metal:
            case Surf.Gold:
            {
                float scratch = Noise(u * 1f, v * 0.0625f, 256, 61);
                float l = 0.82f + n * 0.14f + (scratch > 0.78f ? 0.14f : 0f) - (fine > 0.68f ? 0.1f : 0f);
                c = new Color(l, l, l, 1f); h = n * 0.5f + scratch * 0.2f + fine * 0.3f; break;
            }
            case Surf.Bark:
            {
                float ridge = 1f - Mathf.Abs(Noise(u + n * 0.08f, v * 0.25f, 16, 77) * 2f - 1f);
                c = Color.Lerp(Rgb(0x2b1d10), Rgb(0x73553a), ridge) * (0.8f + fine * 0.4f);
                h = ridge * 0.85f + fine * 0.15f; break;
            }
            case Surf.Leaf: // cutout cluster of small leaves
            {
                float id; float e = Cellular(u, v, 7, 101, out id);
                float dx = u - 0.5f, dy = v - 0.5f;
                bool inside = dx * dx + dy * dy < 0.23f && e > 0.12f && id > 0.18f;
                c = Color.Lerp(Rgb(0x2f5a22), Rgb(0x8fb445), id) * (0.75f + e * 0.45f);
                c.a = inside ? 1f : 0f; h = e; break;
            }
            case Surf.Cloth:
            {
                float weave = ((Mathf.FloorToInt(u * 64f) + Mathf.FloorToInt(v * 64f)) & 1) == 0 ? 1f : 0.86f;
                float l = weave * (0.88f + n * 0.2f);
                c = new Color(l, l, l, 1f); h = weave * 0.7f + fine * 0.3f; break;
            }
            default: // leather and skin
            {
                float id; float e = Cellular(u, v, 28, 201, out id);
                float l = 0.8f + n * 0.25f + Mathf.Clamp01(e * 3f) * 0.08f;
                c = new Color(l, l, l, 1f); h = Mathf.Clamp01(e * 3f) * 0.6f + n * 0.4f; break;
            }
        }
    }

    static float Smoothness(Surf s)
    {
        switch (s)
        {
            case Surf.Metal: return 0.62f; case Surf.Gold: return 0.74f; case Surf.Leather: return 0.32f;
            case Surf.Shingles: return 0.3f; case Surf.Planks: return 0.25f; case Surf.Leaf: return 0.2f;
            default: return 0.14f;
        }
    }

    public static TexSet Get(Surf s)
    {
        TexSet t;
        if (sets.TryGetValue(s, out t) && t.albedo != null) return t;
        t = new TexSet { height = new float[Size * Size], pixels = new Color[Size * Size], smooth = Smoothness(s) };
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                Color c; float h;
                Sample(s, x / (float)Size, y / (float)Size, out c, out h);
                float a = c.a;
                c.r = Mathf.Clamp01(c.r); c.g = Mathf.Clamp01(c.g); c.b = Mathf.Clamp01(c.b); c.a = a;
                t.pixels[y * Size + x] = c; t.height[y * Size + x] = h;
            }
        var occ = new Color[Size * Size];
        for (int i = 0; i < occ.Length; i++) { float o = Mathf.Clamp01(0.55f + t.height[i] * 0.6f); occ[i] = new Color(o, o, o, 1f); }
        t.albedo = MakeTexture(Size, Size, t.pixels, false, false);
        t.normal = MakeTexture(Size, Size, NormalsFromHeight(t.height, Size, Size, 2.2f, true), true, false);
        t.occlusion = MakeTexture(Size, Size, occ, true, false);
        sets[s] = t;
        return t;
    }

    public static Color[] NormalsFromHeight(float[] h, int w, int ht, float strength, bool wrap)
    {
        var n = new Color[w * ht];
        for (int y = 0; y < ht; y++)
            for (int x = 0; x < w; x++)
            {
                int l = wrap ? Wrap(x - 1, w) : Mathf.Max(x - 1, 0), r = wrap ? Wrap(x + 1, w) : Mathf.Min(x + 1, w - 1);
                int d = wrap ? Wrap(y - 1, ht) : Mathf.Max(y - 1, 0), u = wrap ? Wrap(y + 1, ht) : Mathf.Min(y + 1, ht - 1);
                Vector3 v = new Vector3((h[y * w + l] - h[y * w + r]) * strength, (h[d * w + x] - h[u * w + x]) * strength, 1f).normalized;
                n[y * w + x] = new Color(v.x * 0.5f + 0.5f, v.y * 0.5f + 0.5f, v.z * 0.5f + 0.5f, 1f);
            }
        return n;
    }

    public static Texture2D MakeTexture(int w, int h, Color[] px, bool linear, bool clamp)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, true, linear);
        t.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        t.filterMode = FilterMode.Trilinear; t.anisoLevel = 4;
        t.SetPixels(px); t.Apply(true);
        return t;
    }

    static Texture2D Mask(float metallic, float smooth)
    {
        string k = metallic.ToString("0.00") + "_" + smooth.ToString("0.00");
        Texture2D t;
        if (masks.TryGetValue(k, out t) && t != null) return t;
        var px = new Color[16];
        for (int i = 0; i < 16; i++) px[i] = new Color(metallic, metallic, metallic, smooth);
        t = MakeTexture(4, 4, px, true, false);
        masks[k] = t;
        return t;
    }

    // ---------- materials ----------
    static Shader lit;
    public static Shader LitShader()
    {
        if (lit != null) return lit;
        lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) lit = Shader.Find("Standard");
        return lit;
    }

    static void Set(Material m, string prop, float v) { if (m.HasProperty(prop)) m.SetFloat(prop, v); }
    static void Tex(Material m, string prop, Texture t, string keyword)
    {
        if (!m.HasProperty(prop)) return;
        m.SetTexture(prop, t);
        if (keyword != null) m.EnableKeyword(keyword);
    }

    /// <summary>Instancing-ready PBR material: albedo, normal, metallic/smoothness and occlusion maps.</summary>
    public static Material NewMaterial(Texture albedo, Texture normal, Texture mask, Texture occlusion, Color tint, bool cutout)
    {
        // Template assets (see Editor menu) keep the shader variants from being stripped in player builds.
        Material template = Resources.Load<Material>(cutout ? "HM_PBRCutoutTemplate" : "HM_PBRTemplate");
        Material m = template != null ? new Material(template) : new Material(LitShader());
        m.enableInstancing = true;
        Tex(m, "_BaseMap", albedo, null); Tex(m, "_MainTex", albedo, null);
        Tex(m, "_BumpMap", normal, "_NORMALMAP");
        Tex(m, "_MetallicGlossMap", mask, "_METALLICSPECGLOSSMAP");
        if (m.HasProperty("_MetallicGlossMap")) m.EnableKeyword("_METALLICGLOSSMAP");
        Tex(m, "_OcclusionMap", occlusion, "_OCCLUSIONMAP");
        Set(m, "_Smoothness", 1f); Set(m, "_GlossMapScale", 1f);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
        if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
        if (cutout)
        {
            Set(m, "_AlphaClip", 1f); Set(m, "_Mode", 1f); Set(m, "_Cutoff", 0.45f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.renderQueue = 2450;
        }
        return m;
    }

    public static Material Pbr(Surf s, Color tint, float metallic = 0f, float tiling = 1f)
    {
        string key = s + "|" + ColorUtility.ToHtmlStringRGBA(tint) + "|" + metallic.ToString("0.00") + "|" + tiling.ToString("0.00");
        Material m;
        if (mats.TryGetValue(key, out m) && m != null) return m;
        TexSet t = Get(s);
        m = NewMaterial(t.albedo, t.normal, Mask(metallic, t.smooth), t.occlusion, tint, s == Surf.Leaf);
        m.name = "HMP_" + key;
        var scale = new Vector2(tiling, tiling);
        if (m.HasProperty("_BaseMap")) m.SetTextureScale("_BaseMap", scale);
        if (m.HasProperty("_MainTex")) m.SetTextureScale("_MainTex", scale);
        mats[key] = m;
        return m;
    }
}

/// <summary>Accumulates geometry per material, then emits one child object per material.</summary>
public class HollowmereMesh
{
    class Bucket
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<int> t = new List<int>();
        public Material mat;
    }
    readonly Dictionary<string, Bucket> buckets = new Dictionary<string, Bucket>();
    public const float TexelScale = 0.55f;

    Bucket B(string name, Material m)
    {
        Bucket b;
        if (!buckets.TryGetValue(name, out b)) { b = new Bucket { mat = m }; buckets[name] = b; }
        return b;
    }

    /// <summary>Hands parts lying below a joint over to the joint's own mesh (shields, gloves, held items).</summary>
    public void MoveBelow(HollowmereMesh to, float jointY)
    {
        foreach (var name in new List<string>(buckets.Keys))
        {
            var src = buckets[name]; float y = 0f;
            foreach (var p in src.v) y += p.y;
            if (src.v.Count == 0 || y / src.v.Count >= jointY) continue;
            var dst = to.B(name, src.mat); int first = dst.v.Count;
            foreach (var p in src.v) dst.v.Add(p - new Vector3(0f, jointY, 0f));
            dst.uv.AddRange(src.uv);
            foreach (var i in src.t) dst.t.Add(first + i);
            buckets.Remove(name);
        }
    }

    public int TriangleCount { get { int n = 0; foreach (var b in buckets.Values) n += b.t.Count / 3; return n; } }

    /// <summary>Corners in clockwise order as seen from the front face.</summary>
    public void Quad(string name, Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        Bucket k = B(name, m);
        int i = k.v.Count;
        float w = (b - a).magnitude * TexelScale, h = (d - a).magnitude * TexelScale;
        k.v.Add(a); k.v.Add(b); k.v.Add(c); k.v.Add(d);
        k.uv.Add(new Vector2(0, 0)); k.uv.Add(new Vector2(w, 0)); k.uv.Add(new Vector2(w, h)); k.uv.Add(new Vector2(0, h));
        // a=bottom-left, b=bottom-right, c=top-right, d=top-left
        k.t.Add(i); k.t.Add(i + 2); k.t.Add(i + 1); k.t.Add(i); k.t.Add(i + 3); k.t.Add(i + 2);
    }

    public void Tri(string name, Material m, Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
    {
        Bucket k = B(name, m);
        int i = k.v.Count;
        k.v.Add(a); k.v.Add(b); k.v.Add(c); k.uv.Add(ua); k.uv.Add(ub); k.uv.Add(uc);
        k.t.Add(i); k.t.Add(i + 1); k.t.Add(i + 2);
    }

    /// <summary>Box given by its bottom-centre and size, rotated about that point.</summary>
    public void Box(string name, Material m, Vector3 bottom, Vector3 size, Quaternion rot)
    {
        float x = size.x * 0.5f, y = size.y, z = size.z * 0.5f;
        Vector3 p000 = bottom + rot * new Vector3(-x, 0, -z), p100 = bottom + rot * new Vector3(x, 0, -z);
        Vector3 p101 = bottom + rot * new Vector3(x, 0, z), p001 = bottom + rot * new Vector3(-x, 0, z);
        Vector3 up = rot * new Vector3(0, y, 0);
        Quad(name, m, p000, p100, p100 + up, p000 + up);   // -z
        Quad(name, m, p100, p101, p101 + up, p100 + up);   // +x
        Quad(name, m, p101, p001, p001 + up, p101 + up);   // +z
        Quad(name, m, p001, p000, p000 + up, p001 + up);   // -x
        Quad(name, m, p000 + up, p100 + up, p101 + up, p001 + up);
    }

    /// <summary>Tapered prism between two points; used for towers, posts, branches and roofs (r1 = 0).</summary>
    public void Tube(string name, Material m, Vector3 p0, Vector3 p1, float r0, float r1, int sides, bool cap = true)
    {
        Vector3 axis = (p1 - p0).normalized;
        Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.95f ? Vector3.forward : Vector3.up).normalized;
        Vector3 other = Vector3.Cross(axis, side);
        float len = (p1 - p0).magnitude * TexelScale, around = Mathf.Max(1f, Mathf.Round(6.283f * r0 * TexelScale));
        for (int i = 0; i < sides; i++)
        {
            float a0 = i * 6.2831853f / sides, a1 = (i + 1) * 6.2831853f / sides;
            Vector3 d0 = side * Mathf.Cos(a0) + other * Mathf.Sin(a0), d1 = side * Mathf.Cos(a1) + other * Mathf.Sin(a1);
            float u0 = around * i / sides, u1 = around * (i + 1) / sides;
            Vector3 b0 = p0 + d0 * r0, b1 = p0 + d1 * r0, t0 = p1 + d0 * r1, t1 = p1 + d1 * r1;
            Tri(name, m, b0, b1, t1, new Vector2(u0, 0), new Vector2(u1, 0), new Vector2(u1, len));
            if (r1 > 0.0001f)
            {
                Tri(name, m, b0, t1, t0, new Vector2(u0, 0), new Vector2(u1, len), new Vector2(u0, len));
                if (cap) Tri(name, m, p1, t0, t1, Vector2.zero, new Vector2(r1, 0), new Vector2(0, r1));
            }
        }
    }

    /// <summary>Smooth-shaded surface from rings of points; the last column repeats the first.</summary>
    public void Grid(string name, Material m, Vector3[,] p)
    {
        Bucket k = B(name, m);
        int start = k.v.Count, rows = p.GetLength(0), cols = p.GetLength(1);
        for (int i = 0; i < rows; i++)
            for (int j = 0; j < cols; j++)
            {
                k.v.Add(p[i, j]);
                k.uv.Add(new Vector2(j * 2f / (cols - 1), i / (float)(rows - 1)));
            }
        for (int i = 0; i < rows - 1; i++)
            for (int j = 0; j < cols - 1; j++)
            {
                int a = start + i * cols + j, b = a + 1, c = a + cols, d = c + 1;
                k.t.Add(a); k.t.Add(b); k.t.Add(d); k.t.Add(a); k.t.Add(d); k.t.Add(c);
            }
    }

    public Mesh ToMesh(string name)
    {
        Bucket k;
        if (!buckets.TryGetValue(name, out k)) return null;
        var mesh = new Mesh { name = name };
        if (k.v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(k.v); mesh.SetUVs(0, k.uv); mesh.SetTriangles(k.t, 0);
        mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
        return mesh;
    }

    public void Emit(Transform parent)
    {
        foreach (var kv in buckets)
        {
            var go = new GameObject(kv.Key);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = ToMesh(kv.Key);
            go.AddComponent<MeshRenderer>().sharedMaterial = kv.Value.mat;
        }
    }
}