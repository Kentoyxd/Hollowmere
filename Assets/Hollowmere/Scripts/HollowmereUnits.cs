using System.Collections.Generic;
using UnityEngine;
using S = HollowmereArt.Surf;

/// <summary>
/// Original chunky fantasy-strategy unit models: oversized shoulders, hands and weapons, strong silhouettes.
/// Node names and pivots match what HollowmereView animates.
/// </summary>
public class HollowmereUnits
{
    public class Node
    {
        public string name; public Node parent; public Vector3 pos, euler;
        public readonly HollowmereMesh mesh = new HollowmereMesh();
    }

    public readonly List<Node> nodes = new List<Node>();
    readonly Node root;
    Material steel, iron, gold, team, leather, dark, wood, skin, linen, hair, fur, feather, robe;

    static Material P(S s, string hex, float metal = 0f) { return HollowmereArt.Pbr(s, HollowmereModelFactory.Hex(hex), metal); }
    static Material Glow(string key, string hex) { return HollowmereModelFactory.GetMat(key, HollowmereModelFactory.Hex(hex), 0f, 0.5f, true, 1.9f); }
    static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
    static Vector2 U(float x, float y) { return new Vector2(x, y); }

    HollowmereUnits()
    {
        steel = P(S.Metal, "c3ccd8", 0.45f); iron = P(S.Metal, "59616c", 0.5f); gold = P(S.Gold, "f4bc38", 0.55f);
        team = P(S.Cloth, "2b63d1"); leather = P(S.Leather, "8a5530"); dark = P(S.Leather, "3d2718"); wood = P(S.Planks, "a5723f");
        skin = P(S.Leather, "f0b98c"); linen = P(S.Cloth, "e9ddc0"); hair = P(S.Cloth, "c4622a"); fur = P(S.Cloth, "d09a48");
        feather = P(S.Cloth, "8d6038"); robe = P(S.Cloth, "4b2f7c");
        root = new Node { name = "" }; nodes.Add(root);
    }

    Node N(string name, Node parent, Vector3 pos, Vector3 euler = default(Vector3))
    {
        var n = new Node { name = name, parent = parent, pos = pos, euler = euler };
        nodes.Add(n);
        return n;
    }

    // ---------- shapes ----------
    /// <summary>Superellipsoid: round = 1 gives an ellipsoid, smaller values give a rounded box. taper scales the top.</summary>
    void Blob(Node n, string part, Material m, Vector3 c, Vector3 size, float round = 1f, float taper = 1f, Vector3 euler = default(Vector3))
    {
        const int Rows = 8, Cols = 14;
        var q = Quaternion.Euler(euler.x, euler.y, euler.z);
        var pts = new Vector3[Rows + 1, Cols + 1];
        for (int i = 0; i <= Rows; i++)
        {
            float lat = -Mathf.PI * 0.5f + Mathf.PI * i / Rows;
            float y = Pow(Mathf.Sin(lat), round), r = Pow(Mathf.Cos(lat), round), t = Mathf.Lerp(1f, taper, (y + 1f) * 0.5f);
            for (int j = 0; j <= Cols; j++)
            {
                float a = Mathf.PI * 2f * j / Cols;
                pts[i, j] = c + q * V(Pow(Mathf.Cos(a), round) * r * t * size.x * 0.5f, y * size.y * 0.5f, -Pow(Mathf.Sin(a), round) * r * t * size.z * 0.5f);
            }
        }
        n.mesh.Grid(part, m, pts);
    }
    static float Pow(float v, float p) { return (v < 0f ? -1f : 1f) * Mathf.Pow(Mathf.Abs(v), p); }

    /// <summary>Flat extruded outline in the XY plane (counter-clockwise), for blades, shields, wings and cloth.</summary>
    void Slab(Node n, string part, Material m, Vector3 at, Vector3 euler, float thick, params Vector2[] p)
    {
        var q = Quaternion.Euler(euler.x, euler.y, euler.z);
        Vector2 mid = U(0, 0);
        foreach (var v in p) mid += v * (1f / p.Length);
        System.Func<Vector2, float, Vector3> W = (v, z) => at + q * V(v.x, v.y, z);
        float h = thick * 0.5f;
        for (int i = 0; i < p.Length; i++)
        {
            Vector2 a = p[i], b = p[(i + 1) % p.Length];
            n.mesh.Tri(part, m, W(mid, h), W(a, h), W(b, h), mid, a, b);
            n.mesh.Tri(part, m, W(mid, -h), W(b, -h), W(a, -h), mid, b, a);
            n.mesh.Tri(part, m, W(a, h), W(a, -h), W(b, -h), a, a, b);
            n.mesh.Tri(part, m, W(a, h), W(b, -h), W(b, h), a, b, b);
        }
    }

    void Rod(Node n, string part, Material m, Vector3 a, Vector3 b, float r0, float r1) { n.mesh.Tube(part, m, a, b, r0, r1, 10, r1 > 0f); }

    // ---------- shared anatomy ----------
    void Leg(Node leg, Material cloth, Material boot, float len)
    {
        float k = -len * 0.5f;
        var shin = N("Knee" + leg.name.Substring(3), leg, V(0, k, 0));
        Blob(leg, "Legs", cloth, V(0, k * 0.5f, 0), V(0.23f, len * 0.6f, 0.24f), 0.85f, 1.15f);
        Blob(shin, "Knees", cloth, V(0, 0, 0), V(0.215f, 0.19f, 0.225f)); // rounds off the bend
        Blob(shin, "Legs", cloth, V(0, -len * 0.18f, 0), V(0.205f, len * 0.42f, 0.215f), 0.85f, 1.05f);
        Blob(shin, "Boots", boot, V(0, -len + 0.13f - k, 0.06f), V(0.28f, 0.26f, 0.38f), 0.6f, 0.85f);
        Blob(shin, "Cuffs", boot, V(0, -len + 0.27f - k, 0.01f), V(0.31f, 0.1f, 0.33f), 0.55f);
    }

    void Arm(Node arm, Material sleeve, Material glove, float len = 0.42f)
    {
        float e = -len * 0.45f;
        var fore = N("Elbow" + arm.name.Substring(3), arm, V(0, e, 0));
        Blob(arm, "Sleeves", sleeve, V(0, e * 0.5f, 0), V(0.19f, len * 0.58f, 0.2f), 0.85f);
        Blob(fore, "Elbows", sleeve, V(0, 0, 0), V(0.18f, 0.17f, 0.19f));
        Blob(fore, "Sleeves", sleeve, V(0, -len * 0.13f, 0), V(0.175f, len * 0.36f, 0.185f), 0.85f);
        Blob(fore, "Gauntlets", glove, V(0, -len * 0.74f - e, 0), V(0.23f, 0.22f, 0.24f), 0.65f, 1.3f);
        Blob(fore, "Fists", glove, V(0, -len - e, 0.02f), V(0.2f, 0.18f, 0.21f), 0.7f);
    }

    /// <summary>Weapons and shields were authored on the whole arm: hang them from the forearm.</summary>
    void JointArms()
    {
        foreach (var fore in nodes.ToArray())
        {
            if (!fore.name.StartsWith("Elbow")) continue;
            var arm = fore.parent;
            foreach (var n in nodes)
                if (n != fore && n.parent == arm) { n.parent = fore; n.pos -= fore.pos; }
            arm.mesh.MoveBelow(fore.mesh, fore.pos.y);
        }
    }

    void Face(Node head, bool beard)
    {
        Blob(head, "Face", skin, V(0, 0.15f, 0.02f), V(0.3f, 0.31f, 0.3f), 0.85f);
        Blob(head, "Nose", skin, V(0, 0.13f, 0.18f), V(0.08f, 0.09f, 0.1f));
        for (int s = -1; s <= 1; s += 2)
        {
            Blob(head, "Eyes", dark, V(s * 0.065f, 0.185f, 0.165f), V(0.045f, 0.035f, 0.025f));
            Blob(head, "Brows", hair, V(s * 0.07f, 0.22f, 0.16f), V(0.11f, 0.035f, 0.05f), 0.6f, 1f, V(0, 0, s * 14f));
        }
        if (!beard) return;
        Blob(head, "Beard", hair, V(0, 0.0f, 0.12f), V(0.34f, 0.3f, 0.19f), 0.85f, 1.35f);
        for (int s = -1; s <= 1; s += 2)
        {
            Blob(head, "Moustache", hair, V(s * 0.09f, 0.08f, 0.19f), V(0.18f, 0.07f, 0.08f), 1f, 1f, V(0, 0, -s * 24f));
            Rod(head, "Braids", hair, V(s * 0.08f, -0.06f, 0.17f), V(s * 0.1f, -0.24f, 0.19f), 0.06f, 0.03f);
            Blob(head, "Bands", gold, V(s * 0.1f, -0.2f, 0.19f), V(0.09f, 0.05f, 0.09f), 0.7f);
        }
    }

    void Sword(Node w)
    {
        Rod(w, "Grip", dark, V(0, 0, -0.08f), V(0, 0, 0.12f), 0.04f, 0.04f);
        Blob(w, "Pommel", gold, V(0, 0, -0.11f), V(0.11f, 0.11f, 0.09f));
        Blob(w, "Guard", gold, V(0, 0, 0.14f), V(0.1f, 0.38f, 0.08f), 0.6f);
        Slab(w, "Blade", steel, V(0, 0, 0.17f), V(0, -90, 0), 0.04f, U(0, -0.09f), U(0.62f, -0.075f), U(0.82f, 0), U(0.62f, 0.075f), U(0, 0.09f));
        Slab(w, "Fuller", iron, V(0, 0, 0.2f), V(0, -90, 0), 0.05f, U(0, -0.018f), U(0.56f, 0), U(0, 0.018f));
    }

    // ---------- units ----------
    void Footman()
    {
        var body = N("Body", root, V(0, 0.66f, 0));
        Blob(body, "Breastplate", steel, V(0, 0.27f, 0.01f), V(0.62f, 0.5f, 0.42f), 0.8f, 1.18f);
        Blob(body, "Waist", iron, V(0, 0.02f, 0), V(0.44f, 0.24f, 0.32f), 0.7f);
        Blob(body, "Belt", dark, V(0, -0.02f, 0), V(0.49f, 0.11f, 0.37f), 0.5f);
        Blob(body, "Buckle", gold, V(0, -0.02f, 0.19f), V(0.14f, 0.13f, 0.06f), 0.6f);
        Slab(body, "TeamTabard", team, V(0, 0, 0.225f), V(0, 0, 0), 0.03f, U(-0.14f, -0.34f), U(0, -0.42f), U(0.14f, -0.34f), U(0.17f, 0.4f), U(-0.17f, 0.4f));
        Slab(body, "Emblem", gold, V(0, 0.22f, 0.247f), V(0, 0, 0), 0.02f, U(0, -0.1f), U(0.07f, 0), U(0, 0.1f), U(-0.07f, 0));
        Slab(body, "TeamCape", team, V(0, 0.42f, -0.24f), V(14, 0, 0), 0.04f, U(-0.34f, -0.82f), U(-0.12f, -0.72f), U(0.1f, -0.85f), U(0.34f, -0.76f), U(0.23f, 0.02f), U(-0.23f, 0.02f));
        Blob(body, "Gorget", gold, V(0, 0.5f, 0.01f), V(0.36f, 0.12f, 0.32f), 0.8f);
        for (int s = -1; s <= 1; s += 2)
        {
            Blob(body, "Pauldrons", steel, V(s * 0.42f, 0.48f, 0), V(0.44f, 0.33f, 0.46f), 0.85f, 0.7f, V(0, 0, -s * 18f));
            Blob(body, "PauldronRims", gold, V(s * 0.44f, 0.4f, 0), V(0.46f, 0.09f, 0.48f), 0.75f, 1f, V(0, 0, -s * 18f));
            Blob(body, "TeamPauldrons", team, V(s * 0.44f, 0.6f, 0), V(0.2f, 0.12f, 0.3f), 0.8f, 1f, V(0, 0, -s * 18f));
        }
        var head = N("Head", body, V(0, 0.55f, 0.02f));
        Blob(head, "Helm", steel, V(0, 0.17f, 0), V(0.38f, 0.4f, 0.39f), 0.8f, 0.82f);
        Blob(head, "Visor", iron, V(0, 0.13f, 0.14f), V(0.32f, 0.22f, 0.17f), 0.6f, 1.05f);
        Blob(head, "Slit", dark, V(0, 0.19f, 0.228f), V(0.24f, 0.035f, 0.02f), 0.5f);
        Blob(head, "Nasal", gold, V(0, 0.16f, 0.232f), V(0.05f, 0.24f, 0.025f), 0.6f);
        Blob(head, "Brow", gold, V(0, 0.25f, 0.02f), V(0.4f, 0.06f, 0.42f), 0.75f);
        Slab(head, "TeamCrest", team, V(0, 0.33f, 0), V(0, -90, 0), 0.09f, U(0.14f, 0), U(0.1f, 0.19f), U(-0.1f, 0.24f), U(-0.3f, 0.08f), U(-0.34f, -0.14f), U(-0.18f, 0.02f));
        Leg(N("LegL", root, V(-0.17f, 0.64f, 0)), iron, steel, 0.64f);
        Leg(N("LegR", root, V(0.17f, 0.64f, 0)), iron, steel, 0.64f);
        var armL = N("ArmL", body, V(-0.44f, 0.4f, 0.02f));
        Arm(armL, iron, steel);
        var heater = new[] { U(0, -0.45f), U(0.27f, -0.2f), U(0.3f, 0.27f), U(0, 0.34f), U(-0.3f, 0.27f), U(-0.27f, -0.2f) };
        var rim = new Vector2[heater.Length];
        for (int i = 0; i < heater.Length; i++) rim[i] = heater[i] * 1.14f;
        Slab(armL, "Rim", gold, V(-0.06f, -0.24f, 0.19f), V(0, -20, 0), 0.05f, rim);
        Slab(armL, "TeamShield", team, V(-0.072f, -0.24f, 0.222f), V(0, -20, 0), 0.04f, heater);
        Blob(armL, "Boss", gold, V(-0.085f, -0.22f, 0.26f), V(0.17f, 0.17f, 0.09f));
        var armR = N("ArmR", body, V(0.44f, 0.4f, 0));
        Arm(armR, iron, steel);
        Sword(N("Weapon", armR, V(0.02f, -0.42f, 0.06f), V(-48, 8, 0)));
    }

    void Peasant()
    {
        var body = N("Body", root, V(0, 0.6f, 0));
        Blob(body, "Shirt", linen, V(0, 0.27f, 0), V(0.46f, 0.46f, 0.33f), 0.8f, 1.1f);
        Blob(body, "TeamTunic", team, V(0, 0.18f, 0.01f), V(0.48f, 0.36f, 0.36f), 0.65f);
        Blob(body, "Belt", dark, V(0, 0.03f, 0.01f), V(0.5f, 0.1f, 0.38f), 0.5f);
        Slab(body, "Apron", leather, V(0, 0, 0.2f), V(0, 0, 0), 0.03f, U(-0.15f, -0.28f), U(0.15f, -0.28f), U(0.12f, 0.03f), U(-0.12f, 0.03f));
        var head = N("Head", body, V(0, 0.5f, 0.02f));
        Face(head, false);
        Blob(head, "Hair", hair, V(0, 0.2f, -0.06f), V(0.35f, 0.3f, 0.27f));
        Blob(head, "Hood", leather, V(0, 0.29f, -0.01f), V(0.38f, 0.21f, 0.4f), 0.85f, 0.7f);
        Blob(head, "Brim", leather, V(0, 0.25f, 0), V(0.47f, 0.055f, 0.5f), 0.8f);
        Leg(N("LegL", root, V(-0.14f, 0.58f, 0)), dark, leather, 0.58f);
        Leg(N("LegR", root, V(0.14f, 0.58f, 0)), dark, leather, 0.58f);
        Arm(N("ArmL", body, V(-0.31f, 0.4f, 0)), linen, skin);
        var armR = N("ArmR", body, V(0.31f, 0.4f, 0));
        Arm(armR, linen, skin);
        var w = N("Weapon", armR, V(0, -0.42f, 0.05f), V(-25, 0, 0));
        Rod(w, "Handle", wood, V(0, 0, -0.14f), V(0, 0, 0.6f), 0.04f, 0.045f);
        Slab(w, "PickHead", iron, V(0, 0, 0.53f), V(0, -90, 0), 0.08f, U(0.08f, 0), U(0.02f, 0.16f), U(-0.09f, 0.31f), U(-0.06f, 0.06f), U(-0.06f, -0.08f), U(0.08f, -0.16f));
        var sack = N("CarryGold", body, V(0, 0.3f, -0.3f));
        Blob(sack, "Sack", leather, V(0, 0, 0), V(0.42f, 0.46f, 0.3f), 0.85f, 0.7f);
        for (int i = 0; i < 3; i++) Blob(sack, "Nuggets", gold, V(-0.1f + i * 0.1f, 0.22f + (i % 2) * 0.05f, 0), V(0.14f, 0.12f, 0.14f), 0.7f);
        var logs = N("CarryWood", body, V(0, 0.34f, -0.3f));
        for (int i = 0; i < 3; i++) Rod(logs, "Logs", wood, V(-0.34f, i == 2 ? 0.13f : 0, -i * 0.04f), V(0.34f, i == 2 ? 0.13f : 0, -i * 0.04f), 0.085f, 0.085f);
    }

    void Rifleman() // a stout dwarf marksman
    {
        var body = N("Body", root, V(0, 0.48f, 0));
        Blob(body, "Coat", leather, V(0, 0.25f, 0), V(0.66f, 0.54f, 0.46f), 0.8f, 0.95f);
        Blob(body, "TeamTunic", team, V(0, 0.2f, 0.015f), V(0.62f, 0.34f, 0.48f), 0.65f);
        Blob(body, "Belt", dark, V(0, 0.04f, 0.01f), V(0.68f, 0.12f, 0.51f), 0.55f);
        Blob(body, "Buckle", gold, V(0, 0.04f, 0.27f), V(0.17f, 0.15f, 0.06f), 0.6f);
        Rod(body, "Bandolier", dark, V(-0.27f, 0.47f, 0.2f), V(0.24f, 0.1f, 0.27f), 0.04f, 0.04f);
        for (int s = -1; s <= 1; s += 2) Blob(body, "Pauldrons", iron, V(s * 0.36f, 0.43f, 0), V(0.3f, 0.23f, 0.34f), 0.8f, 0.7f);
        Blob(body, "Pack", wood, V(0, 0.27f, -0.3f), V(0.38f, 0.36f, 0.24f), 0.4f);
        var head = N("Head", body, V(0, 0.48f, 0.05f));
        Face(head, true);
        Blob(head, "Helmet", iron, V(0, 0.29f, 0), V(0.39f, 0.25f, 0.4f), 0.85f, 0.75f);
        Blob(head, "TeamCrest", team, V(0, 0.4f, -0.02f), V(0.09f, 0.1f, 0.3f), 0.8f);
        for (int s = -1; s <= 1; s += 2) Blob(head, "Goggles", gold, V(s * 0.09f, 0.29f, 0.19f), V(0.13f, 0.11f, 0.07f), 0.8f);
        Leg(N("LegL", root, V(-0.18f, 0.46f, 0)), dark, leather, 0.46f);
        Leg(N("LegR", root, V(0.18f, 0.46f, 0)), dark, leather, 0.46f);
        Arm(N("ArmL", body, V(-0.38f, 0.37f, 0.06f), V(-52, 38, 0)), leather, dark, 0.38f);
        var armR = N("ArmR", body, V(0.38f, 0.37f, 0.03f), V(-48, -12, 0));
        Arm(armR, leather, dark, 0.38f);
        var w = N("Weapon", armR, V(-0.05f, -0.39f, 0.03f), V(48, 6, 0));
        Slab(w, "Stock", wood, V(0, 0, 0), V(0, -90, 0), 0.11f, U(-0.3f, -0.16f), U(-0.14f, -0.16f), U(0.05f, -0.03f), U(0.42f, -0.02f), U(0.42f, 0.07f), U(-0.3f, 0.05f));
        Rod(w, "Barrel", iron, V(0, 0.08f, 0.05f), V(0, 0.08f, 0.82f), 0.055f, 0.055f);
        Rod(w, "Muzzle", gold, V(0, 0.08f, 0.76f), V(0, 0.08f, 0.9f), 0.07f, 0.095f);
        Rod(w, "Sight", gold, V(0, 0.17f, 0.05f), V(0, 0.17f, 0.3f), 0.04f, 0.05f);
    }

    void Caster(bool priest)
    {
        Material cloth = priest ? linen : robe, magic = priest ? Glow("holyGlow", "ffe875") : Glow("arcaneGlow", "b85cff");
        var body = N("Body", root, V(0, 0.68f, 0));
        Blob(body, "Robe", cloth, V(0, 0.24f, 0), V(0.42f, 0.5f, 0.3f), 0.85f, 1.12f);
        Slab(body, "Skirt", cloth, V(0, 0, 0), V(0, 0, 0), 0.34f, U(-0.33f, -0.56f), U(0.33f, -0.56f), U(0.17f, 0.1f), U(-0.17f, 0.1f));
        Slab(body, "TeamTabard", team, V(0, 0, 0.19f), V(-9, 0, 0), 0.03f, U(-0.12f, -0.52f), U(0.12f, -0.52f), U(0.09f, 0.38f), U(-0.09f, 0.38f));
        Blob(body, "Sash", gold, V(0, 0.07f, 0), V(0.42f, 0.09f, 0.38f), 0.6f);
        for (int s = -1; s <= 1; s += 2)
        {
            Blob(body, "TeamMantle", team, V(s * 0.27f, 0.45f, 0), V(0.32f, 0.17f, 0.36f), 0.85f, 0.7f, V(0, 0, -s * 22f));
            if (!priest) Rod(body, "Spikes", gold, V(s * 0.3f, 0.5f, -0.04f), V(s * 0.5f, 0.78f, -0.1f), 0.06f, 0f);
        }
        var head = N("Head", body, V(0, 0.52f, 0.01f));
        Face(head, false);
        if (priest)
        {
            Blob(head, "Hood", linen, V(0, 0.2f, -0.05f), V(0.42f, 0.44f, 0.35f), 0.85f, 0.75f);
            Blob(head, "Circlet", gold, V(0, 0.28f, 0.0f), V(0.4f, 0.05f, 0.41f), 0.9f);
            Blob(head, "Jewel", magic, V(0, 0.28f, 0.205f), V(0.07f, 0.08f, 0.04f));
        }
        else
        {
            Blob(head, "Hair", gold, V(0, 0.17f, -0.07f), V(0.38f, 0.38f, 0.27f));
            Rod(head, "Ponytail", gold, V(0, 0.22f, -0.18f), V(0, -0.2f, -0.34f), 0.1f, 0.02f);
            for (int s = -1; s <= 1; s += 2) Rod(head, "Ears", skin, V(s * 0.14f, 0.16f, 0), V(s * 0.33f, 0.28f, -0.05f), 0.045f, 0f);
            Blob(head, "Circlet", gold, V(0, 0.27f, 0.02f), V(0.34f, 0.045f, 0.34f), 0.9f);
        }
        Leg(N("LegL", root, V(-0.12f, 0.62f, 0)), cloth, dark, 0.62f);
        Leg(N("LegR", root, V(0.12f, 0.62f, 0)), cloth, dark, 0.62f);
        var armL = N("ArmL", body, V(-0.3f, 0.4f, 0));
        Arm(armL, cloth, skin);
        Blob(armL, "Bells", cloth, V(0, -0.27f, 0), V(0.27f, 0.22f, 0.27f), 0.7f, 0.55f);
        var armR = N("ArmR", body, V(0.3f, 0.4f, 0.04f), V(-28, 0, 0));
        Arm(armR, cloth, skin);
        var w = N("Weapon", armR, V(0.14f, -0.42f, 0.05f), V(28, 0, 0));
        Rod(w, "Staff", priest ? gold : wood, V(0, -0.5f, 0), V(0, 0.82f, 0), 0.035f, 0.045f);
        for (int s = -1; s <= 1; s += 2)
            Slab(w, "Prongs", gold, V(0, 0.82f, 0), V(0, 0, 0), 0.05f, U(s * 0.03f, 0), U(s * 0.19f, 0.1f), U(s * 0.14f, 0.34f), U(s * 0.11f, 0.13f));
        var orb = N("Glow", w, V(0, 1.02f, 0));
        Blob(orb, "Crystal", magic, V(0, 0, 0), V(0.18f, 0.26f, 0.18f), 1.6f);
    }

    void Mortar()
    {
        var body = N("Body", root, V(0, 0.42f, 0));
        Blob(body, "Carriage", wood, V(0, 0.05f, 0.05f), V(0.7f, 0.22f, 1.05f), 0.3f);
        Blob(body, "Bands", iron, V(0, 0.05f, 0.42f), V(0.74f, 0.25f, 0.11f), 0.3f);
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 hub = V(s * 0.46f, -0.05f, 0.08f);
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI / 8f, b = (i + 1) * Mathf.PI / 8f;
                Rod(body, "Rims", dark, hub + V(0, Mathf.Sin(a) * 0.33f, Mathf.Cos(a) * 0.33f), hub + V(0, Mathf.Sin(b) * 0.33f, Mathf.Cos(b) * 0.33f), 0.065f, 0.065f);
                if (i % 2 == 0) Rod(body, "Spokes", wood, hub, hub + V(0, Mathf.Sin(a) * 0.3f, Mathf.Cos(a) * 0.3f), 0.035f, 0.03f);
            }
            Blob(body, "Hubs", gold, hub + V(s * 0.04f, 0, 0), V(0.16f, 0.17f, 0.17f), 0.7f);
        }
        var turret = N("Turret", body, V(0, 0.24f, 0.12f));
        Vector3 aim = V(0, 0.78f, 0.62f);
        Rod(turret, "Barrel", iron, aim * -0.2f, aim * 0.55f, 0.25f, 0.21f);
        Rod(turret, "Rings", gold, aim * -0.05f, aim * 0.04f, 0.28f, 0.28f);
        Rod(turret, "Mouth", gold, aim * 0.5f, aim * 0.66f, 0.23f, 0.3f);
        Blob(turret, "Bore", dark, aim * 0.665f, V(0.4f, 0.03f, 0.4f), 1f, 1f, V(51, 0, 0));
        Blob(body, "TeamShield", team, V(0, 0.2f, 0.6f), V(0.66f, 0.34f, 0.08f), 0.5f);
        // gunner
        Blob(body, "Coat", leather, V(-0.12f, 0.27f, -0.6f), V(0.46f, 0.46f, 0.35f), 0.8f);
        Blob(body, "TeamTunic", team, V(-0.12f, 0.23f, -0.59f), V(0.48f, 0.26f, 0.37f), 0.65f);
        for (int s = -1; s <= 1; s += 2) Blob(body, "Boots", dark, V(-0.12f + s * 0.15f, -0.27f, -0.58f), V(0.2f, 0.32f, 0.28f), 0.6f);
        var head = N("Head", body, V(-0.12f, 0.47f, -0.56f));
        Face(head, true);
        Blob(head, "Helmet", iron, V(0, 0.29f, 0), V(0.39f, 0.24f, 0.4f), 0.85f, 0.75f);
        var armR = N("ArmR", body, V(0.14f, 0.4f, -0.52f), V(-60, 0, 0));
        Arm(armR, leather, dark, 0.36f);
        Rod(armR, "Ramrod", wood, V(0, -0.4f, -0.2f), V(0, -0.4f, 0.5f), 0.035f, 0.035f);
        Blob(armR, "Swab", linen, V(0, -0.4f, 0.55f), V(0.15f, 0.15f, 0.18f), 0.7f);
    }

    void Wing(Node wing, int s, Material main, Material tip)
    {
        for (int i = 0; i < 7; i++)
        {
            float x = s * (0.16f + i * 0.17f), len = 0.46f + i * 0.055f;
            Slab(wing, i > 3 ? "Primaries" : "Secondaries", i > 3 ? tip : main, V(x, 0.02f - i * 0.004f, 0.06f - i * 0.025f), V(90, -s * i * 6f, 0), 0.025f,
                U(-0.1f, 0), U(-0.07f, -len * 0.85f), U(0, -len), U(0.08f, -len * 0.82f), U(0.1f, 0));
        }
        Rod(wing, "WingBone", main, V(0, 0.04f, 0.1f), V(s * 0.72f, 0.1f, 0.16f), 0.11f, 0.075f);
        Rod(wing, "WingBone", main, V(s * 0.72f, 0.1f, 0.16f), V(s * 1.36f, 0.08f, -0.08f), 0.075f, 0.02f);
    }

    void Rider(Node body, Material armour, bool dwarf)
    {
        Blob(body, "RiderTorso", armour, V(0, 0.55f, -0.08f), V(0.36f, 0.38f, 0.28f), 0.8f, 1.15f);
        Blob(body, "TeamTabard", team, V(0, 0.52f, -0.07f), V(0.33f, 0.25f, 0.31f), 0.6f);
        for (int s = -1; s <= 1; s += 2)
        {
            Blob(body, "RiderPauldrons", gold, V(s * 0.23f, 0.69f, -0.08f), V(0.21f, 0.17f, 0.25f), 0.85f);
            Rod(body, "RiderLegs", dark, V(s * 0.12f, 0.4f, -0.06f), V(s * 0.34f, 0.08f, 0.08f), 0.1f, 0.08f);
        }
        var head = N("Head_Rider", body, V(0, 0.71f, -0.06f));
        Face(head, dwarf);
        Blob(head, "Helmet", steel, V(0, 0.29f, -0.01f), V(0.37f, 0.23f, 0.39f), 0.85f, 0.7f);
        for (int s = -1; s <= 1; s += 2) Rod(head, "Horns", linen, V(s * 0.15f, 0.29f, 0), V(s * 0.33f, 0.49f, -0.06f), 0.06f, 0f);
    }

    void Gryphon()
    {
        var body = N("Body", root, V(0, 0.55f, 0));
        Blob(body, "Chest", feather, V(0, 0.06f, 0.18f), V(0.66f, 0.62f, 0.72f));
        Blob(body, "Ruff", linen, V(0, 0.16f, 0.38f), V(0.55f, 0.52f, 0.4f), 0.9f);
        Blob(body, "Haunches", fur, V(0, 0.02f, -0.32f), V(0.56f, 0.5f, 0.66f));
        Rod(body, "Tail", fur, V(0, 0.08f, -0.6f), V(0, 0.22f, -1.08f), 0.08f, 0.05f);
        Blob(body, "TailTuft", hair, V(0, 0.24f, -1.14f), V(0.2f, 0.2f, 0.28f));
        Blob(body, "TeamSaddle", team, V(0, 0.27f, -0.08f), V(0.62f, 0.2f, 0.5f), 0.6f);
        for (int s = -1; s <= 1; s += 2)
        {
            Rod(body, "Forelegs", gold, V(s * 0.21f, -0.1f, 0.34f), V(s * 0.25f, -0.46f, 0.46f), 0.11f, 0.065f);
            Rod(body, "HindLegs", fur, V(s * 0.21f, -0.06f, -0.38f), V(s * 0.25f, -0.46f, -0.5f), 0.14f, 0.07f);
            for (int t = -1; t <= 1; t++)
                Rod(body, "Talons", gold, V(s * 0.25f, -0.45f, 0.46f), V(s * 0.25f + t * 0.09f, -0.54f, 0.62f), 0.045f, 0f);
            Blob(body, "Paws", fur, V(s * 0.25f, -0.47f, -0.47f), V(0.18f, 0.13f, 0.24f), 0.8f);
        }
        var head = N("Head", body, V(0, 0.36f, 0.62f));
        Blob(head, "EagleHead", linen, V(0, 0.08f, 0.02f), V(0.38f, 0.4f, 0.42f), 0.9f);
        Slab(head, "UpperBeak", gold, V(0, 0.08f, 0.17f), V(0, -90, 0), 0.14f, U(0, -0.07f), U(0.2f, -0.04f), U(0.27f, -0.18f), U(0.3f, 0), U(0.2f, 0.1f), U(0, 0.11f));
        Rod(head, "LowerBeak", gold, V(0, -0.02f, 0.16f), V(0, -0.04f, 0.34f), 0.055f, 0f);
        for (int s = -1; s <= 1; s += 2)
        {
            Blob(head, "Eyes", dark, V(s * 0.14f, 0.13f, 0.17f), V(0.07f, 0.06f, 0.06f));
            Rod(head, "EarTufts", feather, V(s * 0.11f, 0.22f, -0.04f), V(s * 0.24f, 0.44f, -0.22f), 0.075f, 0f);
        }
        Wing(N("WingL", body, V(-0.27f, 0.22f, 0.12f)), -1, feather, linen);
        Wing(N("WingR", body, V(0.27f, 0.22f, 0.12f)), 1, feather, linen);
        Rider(body, leather, true);
        var armR = N("ArmR", body, V(0.27f, 0.66f, -0.06f), V(-65, 0, 0));
        Arm(armR, leather, dark, 0.36f);
        Rod(armR, "HammerHaft", wood, V(0, -0.36f, -0.1f), V(0, -0.36f, 0.4f), 0.04f, 0.04f);
        Blob(armR, "HammerHead", iron, V(0, -0.36f, 0.44f), V(0.34f, 0.22f, 0.2f), 0.35f);
        var spark = N("Glow", armR, V(0, -0.36f, 0.44f));
        for (int s = -1; s <= 1; s += 2) Blob(spark, "Runes", Glow("stormGlow", "66d9ff"), V(s * 0.17f, 0, 0), V(0.05f, 0.14f, 0.13f));
    }

    // ---------- the dragon (unit key "dragonhawk") ----------
    /// <summary>One smooth tube through the control points (Catmull-Rom), tail-to-head or head-to-tail.</summary>
    void Loft(Node n, string part, Material m, Vector3[] p, float[] r)
    {
        const int Steps = 4, Cols = 14;
        int rows = (p.Length - 1) * Steps + 1;
        var pts = new Vector3[rows, Cols + 1];
        for (int i = 0; i < rows; i++)
        {
            int k = Mathf.Min(i / Steps, p.Length - 2);
            float t = (i - k * Steps) / (float)Steps;
            Vector3 a = p[Mathf.Max(k - 1, 0)], b = p[k], c = p[k + 1], d = p[Mathf.Min(k + 2, p.Length - 1)];
            Vector3 pos = (b * 2f + (c - a) * t + (a * 2f - b * 5f + c * 4f - d) * (t * t) + (b * 3f - a - c * 3f + d) * (t * t * t)) * 0.5f;
            Vector3 axis = ((c - a) * (1f - t) + (d - b) * t).normalized;
            Vector3 side = (Vector3.right - axis * axis.x).normalized, other = Vector3.Cross(axis, side);
            float radius = Mathf.Lerp(r[k], r[k + 1], t);
            for (int j = 0; j <= Cols; j++)
            {
                float ang = Mathf.PI * 2f * j / Cols;
                pts[i, j] = pos + side * (Mathf.Cos(ang) * radius) + other * (Mathf.Sin(ang) * radius);
            }
        }
        n.mesh.Grid(part, m, pts);
    }

    /// <summary>A curved, tapering horn or claw through three points.</summary>
    void Horn(Node n, string part, Material m, Vector3 a, Vector3 b, Vector3 c, float r)
    {
        Rod(n, part, m, a, b, r, r * 0.65f);
        Rod(n, part, m, b, c, r * 0.65f, 0f);
    }

    static void Sheet(Node n, string part, Material m, Vector3 a, Vector3 b, Vector3 c)
    {
        n.mesh.Tri(part, m, a, b, c, new Vector2(a.x, a.z), new Vector2(b.x, b.z), new Vector2(c.x, c.z));
        n.mesh.Tri(part, m, a, c, b, new Vector2(a.x, a.z), new Vector2(c.x, c.z), new Vector2(b.x, b.z));
    }

    void DragonWing(Node w, int s, Material hide, Material bone)
    {
        Vector3 shoulder = V(0, 0, 0), elbow = V(s * 1.25f, 0.85f, -0.15f), wrist = V(s * 2.35f, 1.35f, 0.45f);
        Vector3[] tips = { V(s * 4.7f, 1.55f, -0.2f), V(s * 4.0f, 0.85f, -1.55f), V(s * 2.75f, 0.35f, -2.15f), V(s * 1.35f, 0f, -1.9f), V(s * 0.05f, -0.25f, -1.35f) };
        for (int i = 0; i + 1 < tips.Length; i++)
        {
            // each panel sags toward the wrist, giving the scalloped, torn-leather edge
            Vector3 root = i < 2 ? wrist : elbow;
            Vector3 sag = Vector3.Lerp((tips[i] + tips[i + 1]) * 0.5f, root, 0.24f) - V(0, 0.12f, 0);
            Sheet(w, "TeamMembrane", team, root, tips[i], sag);
            Sheet(w, "TeamMembrane", team, root, sag, tips[i + 1]);
        }
        Sheet(w, "TeamMembrane", team, wrist, tips[2], elbow);
        Sheet(w, "TeamMembrane", team, shoulder, elbow, tips[3]);
        Sheet(w, "TeamMembrane", team, shoulder, tips[3], tips[4]);
        Sheet(w, "TeamMembrane", team, shoulder, wrist, elbow);
        Rod(w, "WingBones", hide, shoulder, elbow, 0.24f, 0.17f);
        Rod(w, "WingBones", hide, elbow, wrist, 0.17f, 0.13f);
        Blob(w, "Knuckles", hide, elbow, Vector3.one * 0.36f);
        Blob(w, "Knuckles", hide, wrist, Vector3.one * 0.3f);
        for (int i = 0; i < 3; i++) Rod(w, "Fingers", hide, wrist, tips[i], 0.1f, 0.015f);
        Rod(w, "Fingers", hide, elbow, tips[3], 0.08f, 0.015f);
        Horn(w, "WingClaws", bone, wrist, wrist + V(s * 0.1f, 0.4f, 0.3f), wrist + V(s * 0.05f, 0.45f, 0.75f), 0.11f);
    }

    void Dragon()
    {
        Material hide = P(S.Leather, "3b3138"), plate = P(S.Leather, "a9713f"), bone = P(S.Planks, "e3d6b4"), maw = P(S.Leather, "7a1712");
        Material fire = Glow("fireGlow", "ff7a1a"), eye = Glow("dragonEye", "ffd21a");
        var body = N("Body", root, V(0, 0.55f, 0));

        // one continuous spine: tail tip -> hips -> chest -> arched neck
        Vector3[] spine = { V(-0.55f, 0.25f, -4.6f), V(-0.45f, -0.25f, -3.9f), V(0.1f, -0.5f, -3.05f), V(0.25f, -0.3f, -2.2f), V(0, -0.02f, -1.4f),
                            V(0, 0, -0.65f), V(0, 0.08f, 0.15f), V(0, 0.22f, 0.85f), V(0, 0.75f, 1.35f), V(0, 1.35f, 1.55f), V(0, 1.7f, 1.95f) };
        float[] girth = { 0.03f, 0.09f, 0.16f, 0.26f, 0.45f, 0.6f, 0.66f, 0.68f, 0.4f, 0.29f, 0.27f };
        Loft(body, "Hide", hide, spine, girth);
        for (int i = 1; i + 1 < spine.Length; i++)
        {
            Vector3 mid = (spine[i] + spine[i + 1]) * 0.5f;
            float g = (girth[i] + girth[i + 1]) * 0.5f;
            foreach (var at in new[] { spine[i], mid })
            {
                float r = at.z == spine[i].z ? girth[i] : g;
                Horn(body, "TeamCrestSpikes", team, at + V(0, r * 0.82f, 0), at + V(0, r + 0.2f + r * 0.25f, -0.12f), at + V(0, r + 0.25f + r * 0.4f, -0.42f), 0.05f + r * 0.11f);
                if (i > 3) Blob(body, "BellyPlates", plate, at - V(0, r * 0.68f, -0.04f), V(r * 1.35f, r * 0.72f, r * 0.8f), 0.75f);
            }
        }
        Vector3 end = spine[0];
        // barbed arrowhead
        foreach (float side in new[] { -1f, 1f })
        {
            Horn(body, "TailBarbs", bone, end, end + V(side * 0.22f, 0.04f, -0.06f), end + V(side * 0.42f, 0.14f, 0.3f), 0.09f);
        }
        Horn(body, "TailBarbs", bone, end, end + V(-0.08f, 0.1f, -0.36f), end + V(-0.16f, 0.26f, -0.78f), 0.12f);

        for (int s = -1; s <= 1; s += 2)
            for (int front = 0; front < 2; front++)
            {
                float z = front == 1 ? 0.8f : -0.95f, big = front == 1 ? 0.9f : 1.15f;
                Vector3 hip = V(s * 0.5f, -0.1f, z), knee = V(s * 0.82f, -0.62f, z + (front == 1 ? -0.2f : 0.5f)), foot = V(s * 0.8f, -1.2f, z + (front == 1 ? 0.3f : 0.05f));
                Blob(body, "Thighs", hide, Vector3.Lerp(hip, knee, 0.25f), V(0.46f, 0.72f, 0.62f) * big);
                Rod(body, "Limbs", hide, hip, knee, 0.25f * big, 0.15f * big);
                Blob(body, "Joints", hide, knee, Vector3.one * 0.31f * big);
                Rod(body, "Limbs", hide, knee, foot, 0.15f * big, 0.11f * big);
                Blob(body, "Feet", hide, foot, V(0.34f, 0.22f, 0.4f) * big, 0.8f);
                Horn(body, "Spurs", bone, knee, knee + V(s * 0.12f, 0.08f, -0.22f), knee + V(s * 0.14f, 0.05f, -0.45f), 0.07f);
                for (int t = -1; t <= 1; t++)
                    Horn(body, "Claws", bone, foot + V(t * 0.12f, 0, 0.12f), foot + V(t * 0.19f, -0.06f, 0.42f), foot + V(t * 0.21f, -0.34f, 0.52f), 0.075f * big);
            }

        var head = N("Head", body, V(0, 1.7f, 1.95f), V(6, 0, 0));
        Blob(head, "Skull", hide, V(0, 0.12f, 0.08f), V(0.72f, 0.52f, 0.7f), 0.85f);
        Loft(head, "Snout", hide, new[] { V(0, 0.14f, 0.2f), V(0, 0.11f, 0.65f), V(0, 0.07f, 1.05f), V(0, 0.04f, 1.32f) }, new[] { 0.29f, 0.2f, 0.16f, 0.1f });
        Blob(head, "SnoutTip", hide, V(0, 0.04f, 1.3f), V(0.24f, 0.21f, 0.24f));
        Horn(head, "NoseHorn", bone, V(0, 0.17f, 1.1f), V(0, 0.36f, 1.12f), V(0, 0.48f, 1.0f), 0.07f);
        // gaping lower jaw
        Loft(head, "Jaw", hide, new[] { V(0, -0.1f, 0.05f), V(0, -0.32f, 0.5f), V(0, -0.47f, 0.9f), V(0, -0.49f, 1.14f) }, new[] { 0.21f, 0.14f, 0.1f, 0.04f });
        Blob(head, "Tongue", maw, V(0, -0.24f, 0.6f), V(0.2f, 0.07f, 0.72f), 0.8f, 1f, V(24, 0, 0));
        Blob(head, "Throat", maw, V(0, -0.04f, 0.3f), V(0.38f, 0.26f, 0.2f));
        for (int s = -1; s <= 1; s += 2)
        {
            for (int i = 0; i < 6; i++)
            {
                float z = 0.45f + i * 0.155f, x = s * (0.2f - i * 0.022f), len = i == 4 ? 0.29f : 0.15f - (i % 2) * 0.04f;
                Rod(head, "Teeth", bone, V(x, -0.01f - i * 0.006f, z), V(x * 1.08f, -0.01f - len, z + 0.02f), 0.038f, 0f);
                float jy = -0.2f - i * 0.052f;
                if (i < 5) Rod(head, "Teeth", bone, V(x * 0.7f, jy, z + 0.03f), V(x * 0.76f, jy + len * 0.8f, z + 0.05f), 0.03f, 0f);
            }
            Blob(head, "BrowRidge", hide, V(s * 0.23f, 0.34f, 0.34f), V(0.24f, 0.14f, 0.44f), 0.7f, 0.8f, V(14, s * 12f, -s * 24f));
            Blob(head, "Eyes", eye, V(s * 0.28f, 0.23f, 0.43f), V(0.11f, 0.075f, 0.16f), 1f, 1f, V(0, s * 20f, -s * 18f));
            Blob(head, "Pupils", hide, V(s * 0.325f, 0.23f, 0.47f), V(0.025f, 0.075f, 0.035f));
            Blob(head, "Nostrils", fire, V(s * 0.085f, 0.1f, 1.37f), V(0.055f, 0.04f, 0.045f));
            Horn(head, "Horns", bone, V(s * 0.24f, 0.36f, -0.02f), V(s * 0.46f, 0.72f, -0.5f), V(s * 0.5f, 0.82f, -1.2f), 0.14f);
            Horn(head, "Horns", bone, V(s * 0.33f, 0.18f, -0.05f), V(s * 0.64f, 0.28f, -0.42f), V(s * 0.74f, 0.46f, -0.82f), 0.1f);
            Horn(head, "CheekSpikes", bone, V(s * 0.3f, -0.02f, 0.05f), V(s * 0.52f, -0.14f, -0.14f), V(s * 0.6f, -0.14f, -0.44f), 0.075f);
            Horn(head, "ChinSpikes", bone, V(s * 0.09f, -0.45f, 0.72f), V(s * 0.13f, -0.64f, 0.6f), V(s * 0.14f, -0.68f, 0.38f), 0.045f);
        }
        var breath = N("Glow", head, V(0, -0.1f, 0.48f));
        Blob(breath, "Ember", fire, V(0, 0, 0), V(0.22f, 0.13f, 0.3f));

        DragonWing(N("WingL", body, V(-0.42f, 0.55f, 0.45f), V(-24, 0, -26)), -1, hide, bone);
        DragonWing(N("WingR", body, V(0.42f, 0.55f, 0.45f), V(-24, 0, 26)), 1, hide, bone);
    }

    void Champion()
    {
        var body = N("Body", root, V(0, 0.72f, 0));
        Blob(body, "Breastplate", gold, V(0, 0.3f, 0.01f), V(0.7f, 0.56f, 0.46f), 0.8f, 1.2f);
        Blob(body, "Waist", steel, V(0, 0.02f, 0), V(0.48f, 0.26f, 0.34f), 0.7f);
        Blob(body, "Belt", dark, V(0, -0.02f, 0), V(0.53f, 0.12f, 0.39f), 0.5f);
        Slab(body, "TeamTabard", team, V(0, 0, 0.245f), V(0, 0, 0), 0.03f, U(-0.16f, -0.46f), U(0, -0.56f), U(0.16f, -0.46f), U(0.18f, 0.4f), U(-0.18f, 0.4f));
        Slab(body, "Emblem", gold, V(0, 0.24f, 0.268f), V(0, 0, 0), 0.02f, U(0, -0.14f), U(0.05f, -0.04f), U(0.13f, 0), U(0.05f, 0.04f), U(0, 0.14f), U(-0.05f, 0.04f), U(-0.13f, 0), U(-0.05f, -0.04f));
        Slab(body, "TeamCape", team, V(0, 0.48f, -0.27f), V(13, 0, 0), 0.04f, U(-0.46f, -1.08f), U(-0.16f, -0.98f), U(0.14f, -1.12f), U(0.46f, -1.02f), U(0.28f, 0.02f), U(-0.28f, 0.02f));
        for (int s = -1; s <= 1; s += 2)
        {
            Blob(body, "Pauldrons", gold, V(s * 0.48f, 0.54f, 0), V(0.52f, 0.4f, 0.54f), 0.85f, 0.7f, V(0, 0, -s * 20f));
            Blob(body, "PauldronRims", steel, V(s * 0.5f, 0.44f, 0), V(0.55f, 0.1f, 0.57f), 0.75f, 1f, V(0, 0, -s * 20f));
            Rod(body, "Spikes", steel, V(s * 0.56f, 0.68f, 0), V(s * 0.72f, 0.92f, 0), 0.07f, 0f);
        }
        var head = N("Head", body, V(0, 0.62f, 0.03f));
        Face(head, true);
        Blob(head, "Helm", gold, V(0, 0.27f, -0.02f), V(0.4f, 0.28f, 0.41f), 0.85f, 0.75f);
        Blob(head, "Circlet", steel, V(0, 0.23f, 0), V(0.43f, 0.07f, 0.45f), 0.75f);
        for (int s = -1; s <= 1; s += 2)
            Slab(head, "Wings", linen, V(s * 0.21f, 0.26f, -0.02f), V(0, s < 0 ? 180 : 0, 0), 0.04f, U(0, -0.04f), U(0.16f, 0.08f), U(0.3f, 0.36f), U(0.18f, 0.28f), U(0.14f, 0.34f), U(0, 0.12f));
        Leg(N("LegL", root, V(-0.2f, 0.7f, 0)), steel, gold, 0.7f);
        Leg(N("LegR", root, V(0.2f, 0.7f, 0)), steel, gold, 0.7f);
        var armL = N("ArmL", body, V(-0.5f, 0.42f, 0.02f));
        Arm(armL, steel, gold, 0.46f);
        Blob(armL, "Tome", leather, V(-0.02f, -0.48f, 0.14f), V(0.24f, 0.3f, 0.1f), 0.4f);
        Blob(armL, "Clasp", gold, V(-0.02f, -0.48f, 0.2f), V(0.07f, 0.09f, 0.03f), 0.6f);
        var armR = N("ArmR", body, V(0.5f, 0.42f, 0));
        Arm(armR, steel, gold, 0.46f);
        var w = N("Weapon", armR, V(0.02f, -0.46f, 0.06f), V(-55, 8, 0));
        Rod(w, "Haft", wood, V(0, 0, -0.3f), V(0, 0, 0.82f), 0.05f, 0.05f);
        Blob(w, "HammerHead", steel, V(0, 0, 0.92f), V(0.3f, 0.56f, 0.32f), 0.45f);
        Blob(w, "HammerBands", gold, V(0, 0, 0.92f), V(0.34f, 0.12f, 0.36f), 0.45f);
        var rune = Glow("stormGlow", "66d9ff");
        for (int s = -1; s <= 1; s += 2) Blob(w, "Rune", rune, V(s * 0.16f, 0.14f, 0.92f), V(0.04f, 0.12f, 0.12f));
    }

    void Bandit(bool archer)
    {
        var body = N("Body", root, V(0, 0.6f, 0));
        Blob(body, "Jerkin", dark, V(0, 0.26f, 0), V(0.5f, 0.48f, 0.36f), 0.8f, 1.12f);
        Blob(body, "Vest", leather, V(0, 0.22f, 0.01f), V(0.52f, 0.34f, 0.38f), 0.6f);
        Blob(body, "Belt", iron, V(0, 0.02f, 0.01f), V(0.53f, 0.09f, 0.4f), 0.5f);
        Blob(body, "TeamScarf", team, V(0, 0.48f, 0.02f), V(0.36f, 0.14f, 0.34f), 0.8f);
        var head = N("Head", body, V(0, 0.52f, 0.02f));
        Face(head, false);
        Blob(head, "Mask", dark, V(0, 0.09f, 0.13f), V(0.29f, 0.13f, 0.14f), 0.7f);
        Blob(head, "Hood", leather, V(0, 0.27f, -0.04f), V(0.42f, 0.32f, 0.42f), 0.85f, 0.7f);
        Rod(head, "HoodTip", leather, V(0, 0.36f, -0.16f), V(0, 0.26f, -0.38f), 0.09f, 0f);
        Leg(N("LegL", root, V(-0.14f, 0.58f, 0)), dark, leather, 0.58f);
        Leg(N("LegR", root, V(0.14f, 0.58f, 0)), dark, leather, 0.58f);
        var armL = N("ArmL", body, V(-0.33f, 0.4f, 0));
        Arm(armL, dark, skin);
        var armR = N("ArmR", body, V(0.33f, 0.4f, 0));
        Arm(armR, dark, skin);
        if (!archer)
        {
            var w = N("Weapon", armR, V(0, -0.42f, 0.05f), V(-35, 0, 0));
            Rod(w, "Grip", wood, V(0, 0, -0.08f), V(0, 0, 0.16f), 0.04f, 0.04f);
            Slab(w, "Cleaver", iron, V(0, 0, 0.16f), V(0, -90, 0), 0.04f, U(0, -0.06f), U(0.5f, -0.14f), U(0.56f, 0.12f), U(0.3f, 0.08f), U(0, 0.05f));
            return;
        }
        var bow = N("Weapon", armL, V(0, -0.42f, 0.1f));
        var tips = new[] { V(0, -0.46f, -0.08f), V(0, -0.26f, 0.08f), V(0, 0, 0.12f), V(0, 0.26f, 0.08f), V(0, 0.46f, -0.08f) };
        for (int i = 0; i + 1 < tips.Length; i++) Rod(bow, "Bow", wood, tips[i], tips[i + 1], 0.035f, 0.035f);
        Rod(bow, "String", linen, tips[0], tips[4], 0.008f, 0.008f);
        Rod(body, "Quiver", leather, V(-0.14f, 0.05f, -0.26f), V(0.16f, 0.52f, -0.26f), 0.09f, 0.11f);
        for (int i = 0; i < 3; i++) Rod(body, "Arrows", linen, V(0.1f + i * 0.05f, 0.48f, -0.26f), V(0.16f + i * 0.07f, 0.68f, -0.28f), 0.02f, 0.035f);
    }

    public static HollowmereUnits Model(string key)
    {
        var u = new HollowmereUnits();
        switch (key)
        {
            case "peasant": u.Peasant(); break;
            case "footman": u.Footman(); break;
            case "hero": u.Champion(); break;
            case "bandit": u.Bandit(false); break;
            case "banditarcher": u.Bandit(true); break;
            case "rifleman": u.Rifleman(); break;
            case "sorceress": u.Caster(false); break;
            case "priest": u.Caster(true); break;
            case "mortar": u.Mortar(); break;
            case "gryphon": u.Gryphon(); break;
            case "dragonhawk": u.Dragon(); break;
            default: return null;
        }
        u.JointArms();
        return u;
    }

    public void Emit(Transform parent)
    {
        var made = new Dictionary<Node, Transform> { { root, parent } };
        foreach (var n in nodes) // parents are always created before children
        {
            if (n == root) { n.mesh.Emit(parent); continue; }
            var t = new GameObject(n.name).transform;
            t.SetParent(made[n.parent], false);
            t.localPosition = n.pos;
            t.localRotation = Quaternion.Euler(n.euler.x, n.euler.y, n.euler.z);
            made[n] = t;
            n.mesh.Emit(t);
        }
    }
}