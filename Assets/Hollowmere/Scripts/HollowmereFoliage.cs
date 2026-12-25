using System.Collections.Generic;
using UnityEngine;

/// <summary>Trees grown with the space colonization algorithm (Runions et al. 2007).</summary>
public static class HollowmereFoliage
{
    public class Tree { public Mesh bark, leaves; }

    const float Influence = 1.3f, Kill = 0.3f, Step = 0.22f;
    const int Variants = 5;
    static readonly Tree[] cache = new Tree[Variants * 2];

    class Node { public Vector3 pos; public int parent; public float area; public Vector3 pull; public int pulls; public int children; }

    public static Material BarkMat { get { return HollowmereArt.Pbr(HollowmereArt.Surf.Bark, Color.white); } }
    public static Color LeafTint = Color.white; // set per map
    public static Material LeafMat { get { return HollowmereArt.Pbr(HollowmereArt.Surf.Leaf, LeafTint); } }

    /// <param name="low">Cheaper version for the decorative border forest.</param>
    public static Tree Get(int variant, bool low)
    {
        variant = Mathf.Abs(variant) % Variants;
        int slot = variant + (low ? Variants : 0);
        if (cache[slot] == null || cache[slot].bark == null) cache[slot] = Grow(1000 + variant * 37, low);
        return cache[slot];
    }

    static float R(System.Random r, float a, float b) { return a + (float)r.NextDouble() * (b - a); }
    static Vector3 InBall(System.Random r)
    {
        while (true)
        {
            var p = new Vector3(R(r, -1, 1), R(r, -1, 1), R(r, -1, 1));
            if (p.sqrMagnitude <= 1f) return p;
        }
    }

    static Tree Grow(int seed, bool low)
    {
        var rng = new System.Random(seed);
        var centre = new Vector3(0f, R(rng, 2.25f, 2.55f), 0f);
        var radii = new Vector3(R(rng, 0.95f, 1.2f), R(rng, 0.9f, 1.15f), R(rng, 0.95f, 1.2f));
        var attractors = new List<Vector3>();
        int count = low ? 110 : 240;
        for (int i = 0; i < count; i++) attractors.Add(centre + Vector3.Scale(InBall(rng), radii));

        var nodes = new List<Node> { new Node { pos = Vector3.zero, parent = -1 } };
        while (nodes[nodes.Count - 1].pos.y < centre.y - radii.y * 0.75f)
        {
            int p = nodes.Count - 1;
            var next = nodes[p].pos + new Vector3(R(rng, -0.03f, 0.03f), Step, R(rng, -0.03f, 0.03f));
            nodes.Add(new Node { pos = next, parent = p });
        }

        for (int it = 0; it < 60 && attractors.Count > 0; it++)
        {
            foreach (var n in nodes) { n.pull = Vector3.zero; n.pulls = 0; }
            for (int a = attractors.Count - 1; a >= 0; a--)
            {
                int best = -1; float bd = Influence * Influence;
                for (int i = 0; i < nodes.Count; i++)
                {
                    float d = (attractors[a] - nodes[i].pos).sqrMagnitude;
                    if (d < bd) { bd = d; best = i; }
                }
                if (best < 0) continue;
                if (bd < Kill * Kill) { attractors.RemoveAt(a); continue; }
                nodes[best].pull += (attractors[a] - nodes[best].pos).normalized;
                nodes[best].pulls++;
            }
            int existing = nodes.Count, added = 0;
            for (int i = 0; i < existing; i++)
            {
                if (nodes[i].pulls == 0) continue;
                Vector3 dir = (nodes[i].pull.normalized + Vector3.up * 0.18f + InBall(rng) * 0.12f).normalized;
                Vector3 pos = nodes[i].pos + dir * Step;
                bool duplicate = false;
                for (int j = 0; j < nodes.Count && !duplicate; j++) duplicate = (nodes[j].pos - pos).sqrMagnitude < Step * Step * 0.2f;
                if (duplicate) continue;
                nodes.Add(new Node { pos = pos, parent = i }); added++;
            }
            if (added == 0) break;
        }

        // Pipe model: a parent's cross-section is the sum of its children's (children always follow parents).
        for (int i = 1; i < nodes.Count; i++) nodes[nodes[i].parent].children++;
        for (int i = nodes.Count - 1; i > 0; i--)
        {
            if (nodes[i].children == 0) nodes[i].area = 1f;
            nodes[nodes[i].parent].area += nodes[i].area;
        }
        float scale = 0.28f / Mathf.Pow(Mathf.Max(1f, nodes[0].area), 0.45f);

        var wood = new HollowmereMesh();
        var foliage = new HollowmereMesh();
        Material bark = BarkMat, leaf = LeafMat;
        for (int i = 1; i < nodes.Count; i++)
        {
            Node n = nodes[i], p = nodes[n.parent];
            float r0 = Mathf.Pow(p.area, 0.45f) * scale, r1 = Mathf.Pow(n.area, 0.45f) * scale;
            r0 = Mathf.Min(r0, r1 * 1.5f);
            if (!low || r1 > 0.04f) wood.Tube("bark", bark, p.pos, n.pos, r0, r1, r1 > 0.07f ? 7 : 3, false);
            if (n.area <= 3f && n.pos.y > 1.2f)
            {
                int cards = low ? 1 : 2;
                for (int c = 0; c < cards; c++) Card(foliage, leaf, n.pos + InBall(rng) * 0.16f, R(rng, 0.3f, 0.44f) * (low ? 1.7f : 1f), rng);
            }
        }
        return new Tree { bark = wood.ToMesh("bark"), leaves = foliage.ToMesh("leaves") };
    }

    static void Card(HollowmereMesh mesh, Material m, Vector3 c, float half, System.Random rng)
    {
        Quaternion q = Quaternion.Euler(R(rng, 30f, 75f), R(rng, 0f, 360f), R(rng, -20f, 20f));
        Vector3 x = q * Vector3.right * half, y = q * Vector3.up * half;
        Vector3 a = c - x - y, b = c + x - y, d = c + x + y, e = c - x + y;
        Vector2 u0 = new Vector2(0, 0), u1 = new Vector2(1, 0), u2 = new Vector2(1, 1), u3 = new Vector2(0, 1);
        // both windings, so the card is visible from either side with any Lit shader
        mesh.Tri("leaves", m, a, d, b, u0, u2, u1); mesh.Tri("leaves", m, a, e, d, u0, u3, u2);
        mesh.Tri("leaves", m, a, b, d, u0, u1, u2); mesh.Tri("leaves", m, a, d, e, u0, u2, u3);
    }

    public static void Attach(Transform parent, int variant)
    {
        Tree t = Get(variant, false);
        Child(parent, "Bark", t.bark, BarkMat);
        Child(parent, "Leaves", t.leaves, LeafMat);
    }

    static void Child(Transform parent, string name, Mesh mesh, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
    }
}