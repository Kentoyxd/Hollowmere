using System;
using System.Collections.Generic;
using UnityEngine;
using S = HollowmereArt.Surf;

/// <summary>
/// A small split shape grammar. Each rule rewrites a Scope (oriented box) into child scopes or terminal geometry:
/// Building -> Plinth Storey+ Roof;  Storey -> Facade x4;  Facade -> Repeat(Bay);  Bay -> Door | Window | Wall.
/// </summary>
public class HollowmereArchitect
{
    struct Scope
    {
        public Vector3 pos; public Quaternion rot; public Vector3 size; // pos = bottom centre
        public Scope(Vector3 p, Vector3 s, Quaternion r) { pos = p; size = s; rot = r; }
        public Scope(float x, float y, float z, float w, float h, float d) : this(new Vector3(x, y, z), new Vector3(w, h, d), Quaternion.identity) { }
        public Vector3 At(float x, float y, float z) { return pos + rot * new Vector3(x, y, z); }
    }

    readonly HollowmereMesh mesh = new HollowmereMesh();
    readonly Dictionary<string, Action<Scope>> rules = new Dictionary<string, Action<Scope>>();
    readonly System.Random rng;
    readonly Material stone, darkStone, plaster, timber, roof, glow, dark, iron, gold, cloth, rock;

    HollowmereArchitect(int seed)
    {
        rng = new System.Random(seed);
        stone = HollowmereArt.Pbr(S.Blocks, HollowmereModelFactory.Hex("b9bcc0"));
        darkStone = HollowmereArt.Pbr(S.Blocks, HollowmereModelFactory.Hex("777b80"));
        plaster = HollowmereArt.Pbr(S.Plaster, HollowmereModelFactory.Hex("e8dcc0"));
        timber = HollowmereArt.Pbr(S.Planks, HollowmereModelFactory.Hex("8a6040"));
        roof = HollowmereArt.Pbr(S.Shingles, HollowmereModelFactory.Hex("2b63d1"));
        cloth = HollowmereArt.Pbr(S.Cloth, HollowmereModelFactory.Hex("2b63d1"));
        dark = HollowmereArt.Pbr(S.Planks, HollowmereModelFactory.Hex("2a1c12"));
        iron = HollowmereArt.Pbr(S.Metal, HollowmereModelFactory.Hex("50565e"), 0.8f);
        gold = HollowmereArt.Pbr(S.Gold, HollowmereModelFactory.Hex("f0c040"), 0.85f);
        rock = HollowmereArt.Pbr(S.Rock, HollowmereModelFactory.Hex("b0a89a"));
        glow = HollowmereModelFactory.GetMat("windowGlow", HollowmereModelFactory.Hex("ffd66b"), 0f, 0.4f, true, 1.5f);

        rules["StoneStorey"] = s => Storey(s, stone, false);
        rules["TimberStorey"] = s => Storey(s, plaster, true);
        rules["Facade"] = Facade;
        rules["Door"] = Door;
        rules["Window"] = Window;
        rules["Gable"] = Gable;
        rules["Spire"] = Spire;
        rules["Tower"] = Tower;
        rules["Battlement"] = Battlement;
        rules["Wall"] = Wall;
        rules["Chimney"] = Chimney;
    }

    void Do(string symbol, Scope s) { rules[symbol](s); }
    float R(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }
    void Box(string name, Material m, Scope s) { mesh.Box(name, m, s.pos, s.size, s.rot); }
    void Box(string name, Material m, Scope parent, float x, float y, float z, float w, float h, float d)
    { mesh.Box(name, m, parent.At(x, y, z), new Vector3(w, h, d), parent.rot); }

    // ---------- rules ----------
    void Storey(Scope s, Material wall, bool framed)
    {
        Box(framed ? "UpperWalls" : "LowerWalls", wall, s);
        for (int face = 0; face < 4; face++)
        {
            bool alongX = (face & 1) == 0;
            float width = alongX ? s.size.x : s.size.z, half = (alongX ? s.size.z : s.size.x) * 0.5f;
            Quaternion q = s.rot * Quaternion.Euler(0f, face * 90f, 0f);
            // face 0 is +z (the entrance side); Facade scopes look outward along their local +z
            var f = new Scope(s.pos + q * new Vector3(0f, 0f, half), new Vector3(width, s.size.y, 0.1f), q);
            if (framed)
            {
                Box("Beams", timber, f, 0f, 0f, 0.03f, width + 0.1f, 0.14f, 0.1f);
                Box("Beams", timber, f, 0f, s.size.y - 0.14f, 0.03f, width + 0.1f, 0.14f, 0.1f);
            }
            bool entrance = !framed && face == 0;
            FacadeSplit(f, framed, entrance);
        }
    }

    bool facadeFramed, facadeEntrance;
    void FacadeSplit(Scope f, bool framed, bool entrance) { facadeFramed = framed; facadeEntrance = entrance; Do("Facade", f); }

    void Facade(Scope f)
    {
        int bays = Mathf.Max(1, Mathf.FloorToInt(f.size.x / 1.05f));
        if (facadeEntrance && bays % 2 == 0) bays++;
        float w = f.size.x / bays;
        for (int i = 0; i <= bays; i++)
        {
            float x = -f.size.x * 0.5f + i * w;
            if (facadeFramed) Box("Beams", timber, f, x, 0f, 0.03f, 0.13f, f.size.y, 0.09f);
            else if (i == 0 || i == bays) Box("Buttresses", darkStone, f, x, 0f, 0.06f, 0.28f, f.size.y * R(0.82f, 0.95f), 0.24f);
        }
        for (int i = 0; i < bays; i++)
        {
            var bay = new Scope(f.At(-f.size.x * 0.5f + (i + 0.5f) * w, 0f, 0f), new Vector3(w, f.size.y, 0.1f), f.rot);
            if (facadeEntrance && i == bays / 2) Do("Door", bay);
            else if (R(0f, 1f) < (facadeFramed ? 0.75f : 0.45f)) Do("Window", bay);
            else if (facadeFramed)
                mesh.Box("Beams", timber, bay.At(0f, 0.05f, 0.03f), new Vector3(0.1f, f.size.y * 1.05f, 0.07f), f.rot * Quaternion.Euler(0f, 0f, i % 2 == 0 ? 32f : -32f));
        }
    }

    void Door(Scope b)
    {
        float w = Mathf.Min(0.95f, b.size.x * 0.85f), h = Mathf.Min(1.25f, b.size.y * 0.88f);
        Box("DoorFrame", darkStone, b, 0f, 0f, 0.05f, w + 0.28f, h + 0.18f, 0.14f);
        Box("Doors", dark, b, 0f, 0f, 0.11f, w, h, 0.08f);
        Box("Iron", iron, b, 0f, h * 0.25f, 0.16f, w, 0.07f, 0.03f);
        Box("Iron", iron, b, 0f, h * 0.7f, 0.16f, w, 0.07f, 0.03f);
        Box("Steps", stone, b, 0f, 0f, 0.3f, w + 0.4f, 0.1f, 0.35f);
    }

    void Window(Scope b)
    {
        float w = Mathf.Min(0.34f, b.size.x * 0.45f), h = b.size.y * 0.42f, y = b.size.y * 0.32f;
        Box("Windows", glow, b, 0f, y, 0.04f, w, h, 0.05f);
        Box("Mullions", dark, b, 0f, y, 0.075f, 0.04f, h, 0.03f);
        Box("Sills", stone, b, 0f, y - 0.09f, 0.08f, w + 0.2f, 0.09f, 0.16f);
        Box("Sills", timber, b, 0f, y + h, 0.08f, w + 0.18f, 0.08f, 0.13f);
    }

    /// <summary>Gable roof with ridge along x; size.y is the rise.</summary>
    void Gable(Scope s)
    {
        float x = s.size.x * 0.5f + 0.36f, z = s.size.z * 0.5f + 0.5f, h = s.size.y * 1.2f;
        Vector3 a = s.At(-x, 0, z), b = s.At(x, 0, z), c = s.At(x, 0, -z), d = s.At(-x, 0, -z);
        Vector3 l = s.At(-x, h, 0), r = s.At(x, h, 0);
        mesh.Quad("TeamRoof", roof, b, a, l, r);
        mesh.Quad("TeamRoof", roof, d, c, r, l);
        float gx = s.size.x * 0.5f, gz = s.size.z * 0.5f;
        mesh.Tri("Gables", plaster, s.At(gx, 0, gz), s.At(gx, 0, -gz), s.At(gx, h * 0.94f, 0), new Vector2(0, 0), new Vector2(2, 0), new Vector2(1, 1));
        mesh.Tri("Gables", plaster, s.At(-gx, 0, -gz), s.At(-gx, 0, gz), s.At(-gx, h * 0.94f, 0), new Vector2(0, 0), new Vector2(2, 0), new Vector2(1, 1));
        Box("Beams", timber, s, 0f, h - 0.08f, 0f, x * 2f + 0.1f, 0.2f, 0.24f);
        for (int end = -1; end <= 1; end += 2)
        {
            // heavy bargeboards and upswept gold ridge horns
            mesh.Tube("Beams", timber, s.At(end * x, 0f, z), s.At(end * x, h, 0f), 0.11f, 0.11f, 6);
            mesh.Tube("Beams", timber, s.At(end * x, 0f, -z), s.At(end * x, h, 0f), 0.11f, 0.11f, 6);
            mesh.Tube("Finials", gold, s.At(end * x, h, 0f), s.At(end * (x + 0.28f), h + 0.45f, 0f), 0.14f, 0f, 7);
        }
        for (int side = -1; side <= 1; side += 2) Box("Beams", timber, s, 0f, -0.05f, side * z, x * 2f, 0.1f, 0.08f);
    }

    void Spire(Scope s)
    {
        Vector3 top = s.pos + Vector3.up * s.size.y;
        // flared eave under a tall cone
        mesh.Tube("TeamRoof", roof, s.pos - Vector3.up * 0.08f, s.pos + Vector3.up * s.size.y * 0.24f, s.size.x * 0.68f, s.size.x * 0.4f, 12, false);
        mesh.Tube("TeamRoof", roof, s.pos + Vector3.up * s.size.y * 0.24f, top, s.size.x * 0.4f, 0f, 12);
        mesh.Tube("Iron", iron, top - Vector3.up * 0.08f, top + Vector3.up * 0.3f, 0.04f, 0.02f, 6);
        mesh.Tube("Finials", gold, top + Vector3.up * 0.26f, top + Vector3.up * 0.42f, 0.11f, 0f, 8);
    }

    void Battlement(Scope s)
    {
        float r = s.size.x * 0.5f;
        int n = Mathf.Max(6, Mathf.RoundToInt(6.283f * r / 0.42f));
        for (int i = 0; i < n; i += 1)
        {
            Quaternion q = Quaternion.Euler(0f, i * 360f / n, 0f);
            mesh.Box("Merlons", stone, s.pos + q * new Vector3(0f, 0f, r - 0.09f), new Vector3(0.24f, s.size.y, 0.18f), q);
        }
    }

    void Tower(Scope s)
    {
        float r = s.size.x * 0.5f, h = s.size.y;
        mesh.Tube("Towers", darkStone, s.pos, s.pos + Vector3.up * 0.45f, r * 1.18f, r, 12);
        mesh.Tube("Towers", stone, s.pos + Vector3.up * 0.45f, s.pos + Vector3.up * h, r, r * 0.94f, 12);
        mesh.Tube("Corbels", darkStone, s.pos + Vector3.up * (h - 0.12f), s.pos + Vector3.up * (h + 0.16f), r * 0.98f, r * 1.14f, 12);
        for (int i = 0; i < 4; i++)
        {
            Quaternion q = Quaternion.Euler(0f, i * 90f + 45f, 0f);
            mesh.Box("Windows", glow, s.pos + q * new Vector3(0f, h * 0.55f, r * 0.95f), new Vector3(0.12f, 0.42f, 0.06f), q);
        }
        Do("Battlement", new Scope(s.pos + Vector3.up * (h + 0.16f), new Vector3(r * 2.3f, 0.28f, r * 2.3f), s.rot));
    }

    /// <summary>Curtain wall along the scope's x axis, with repeated merlons.</summary>
    void Wall(Scope s)
    {
        Box("WallBase", darkStone, s, 0f, 0f, 0f, s.size.x, 0.35f, s.size.z + 0.2f);
        Box("Walls", stone, s, 0f, 0.35f, 0f, s.size.x, s.size.y - 0.35f, s.size.z);
        int n = Mathf.Max(1, Mathf.FloorToInt(s.size.x / 0.7f));
        for (int i = 0; i < n; i++)
            Box("Merlons", stone, s, -s.size.x * 0.5f + (i + 0.5f) * s.size.x / n, s.size.y, 0f, 0.36f, 0.32f, s.size.z);
    }

    void Chimney(Scope s)
    {
        Box("Chimney", darkStone, s);
        Box("Chimney", stone, s, 0f, s.size.y, 0f, s.size.x + 0.14f, 0.14f, s.size.z + 0.14f);
        Box("Embers", glow, s, 0f, s.size.y + 0.14f, 0f, s.size.x * 0.55f, 0.03f, s.size.z * 0.55f);
    }

    // ---------- axioms ----------
    void TownHall()
    {
        Box("Plinth", darkStone, new Scope(0f, 0f, 0f, 6.1f, 0.3f, 6.1f));
        Do("StoneStorey", new Scope(0f, 0.3f, -0.3f, 3.8f, 1.55f, 3.2f));
        Do("TimberStorey", new Scope(0f, 1.85f, -0.3f, 4.05f, 1.3f, 3.45f));
        Do("Gable", new Scope(0f, 3.15f, -0.3f, 4.05f, 1.5f, 3.45f));
        for (int sx = -1; sx <= 1; sx += 2)
        {
            Do("Tower", new Scope(sx * 2.3f, 0.3f, 1.9f, 1.25f, 2.9f, 1.25f));
            Do("Spire", new Scope(sx * 2.3f, 3.45f, 1.9f, 1.3f, 1.35f, 1.3f));
            Do("Tower", new Scope(sx * 2.4f, 0.3f, -2.4f, 0.9f, 1.8f, 0.9f));
            Do("Wall", new Scope(new Vector3(sx * 2.55f, 0.3f, -0.25f), new Vector3(3.6f, 0.85f, 0.3f), Quaternion.Euler(0f, 90f, 0f)));
        }
        Do("Wall", new Scope(0f, 0.3f, -2.55f, 3.9f, 0.85f, 0.3f));
        Do("Chimney", new Scope(1.2f, 3.2f, -1.2f, 0.45f, 1.55f, 0.45f));
    }

    void Barracks()
    {
        Box("Plinth", darkStone, new Scope(0f, 0f, 0f, 4.4f, 0.25f, 4.4f));
        Do("StoneStorey", new Scope(-0.3f, 0.25f, -0.55f, 3.3f, 1.6f, 2.5f));
        Do("Gable", new Scope(-0.3f, 1.85f, -0.55f, 3.3f, 1.25f, 2.5f));
        Do("Tower", new Scope(1.65f, 0.25f, -1.3f, 1.0f, 2.5f, 1.0f));
        Do("Spire", new Scope(1.65f, 3.05f, -1.3f, 1.05f, 0.9f, 1.05f));
        // training yard: palisade, weapon rack and target dummy
        for (float x = -2.05f; x <= 2.1f; x += 0.27f)
            if (Mathf.Abs(x + 0.3f) > 0.75f) mesh.Tube("Palisade", timber, new Vector3(x, 0.25f, 2.05f), new Vector3(x, R(0.8f, 0.95f), 2.05f), 0.11f, 0.08f, 6);
        Box("Beams", timber, new Scope(1.45f, 0.75f, 1.35f, 0.9f, 0.08f, 0.08f));
        for (int i = 0; i < 4; i++) mesh.Tube("Spears", iron, new Vector3(1.1f + i * 0.23f, 0.25f, 1.55f), new Vector3(1.1f + i * 0.23f, 1.45f, 1.3f), 0.03f, 0.015f, 5);
        mesh.Tube("Posts", timber, new Vector3(-1.6f, 0.25f, 1.4f), new Vector3(-1.6f, 1.15f, 1.4f), 0.07f, 0.07f, 6);
        Box("Straw", plaster, new Scope(-1.6f, 0.7f, 1.4f, 0.55f, 0.13f, 0.13f));
    }

    void Aviary()
    {
        mesh.Tube("Plinth", darkStone, Vector3.zero, new Vector3(0f, 0.35f, 0f), 2.1f, 1.95f, 12);
        Do("Tower", new Scope(0f, 0.35f, 0f, 2.1f, 2.1f, 2.1f));
        mesh.Tube("Deck", timber, new Vector3(0f, 2.6f, 0f), new Vector3(0f, 2.8f, 0f), 1.75f, 1.75f, 12);
        for (int i = 0; i < 6; i++)
        {
            Quaternion q = Quaternion.Euler(0f, i * 60f, 0f);
            mesh.Tube("Struts", timber, q * new Vector3(0f, 1.6f, 1.0f), q * new Vector3(0f, 2.6f, 1.65f), 0.08f, 0.08f, 6);
            mesh.Tube("Posts", timber, q * new Vector3(0f, 2.8f, 0.85f), q * new Vector3(0f, 3.65f, 0.85f), 0.08f, 0.08f, 6);
            if (i % 2 == 0) mesh.Box("Perches", timber, q * new Vector3(0f, 2.65f, 1.95f), new Vector3(0.2f, 0.14f, 0.9f), q);
        }
        Do("Spire", new Scope(0f, 3.6f, 0f, 2.5f, 1.45f, 2.5f));
    }

    /// <summary>Gold refinery: rock outcrop, timbered adit, ore cart, smelter and ore seams.</summary>
    void Refinery()
    {
        for (int i = 0; i < 9; i++)
        {
            var p = new Vector3(R(-1.1f, 1.1f), -0.1f, R(-1.2f, 0.1f));
            float h = R(0.8f, 1.9f);
            mesh.Tube("Rocks", rock, p, p + new Vector3(R(-0.2f, 0.2f), h, R(-0.2f, 0.2f)), R(0.6f, 0.9f), R(0.15f, 0.35f), 6);
        }
        for (int i = 0; i < 14; i++)
        {
            var p = new Vector3(R(-1.3f, 1.3f), R(0.05f, 1.1f), R(-0.2f, 0.65f));
            mesh.Tube("GoldOre", gold, p, p + new Vector3(R(-0.2f, 0.2f), R(0.2f, 0.45f), R(-0.1f, 0.2f)), R(0.08f, 0.16f), 0f, 5);
        }
        Box("Adit", dark, new Scope(0f, 0f, 0.55f, 0.85f, 0.9f, 0.3f));
        for (int s = -1; s <= 1; s += 2)
        {
            Box("Beams", timber, new Scope(s * 0.5f, 0f, 0.75f, 0.16f, 1.05f, 0.18f));
            Box("Rails", iron, new Scope(s * 0.2f, 0.02f, 1.25f, 0.05f, 0.05f, 1.1f));
        }
        Box("Beams", timber, new Scope(0f, 1.02f, 0.75f, 1.3f, 0.18f, 0.22f));
        Box("Cart", timber, new Scope(0f, 0.14f, 1.35f, 0.5f, 0.3f, 0.55f));
        Box("GoldOre", gold, new Scope(0f, 0.42f, 1.35f, 0.38f, 0.12f, 0.42f));
        Box("Smelter", darkStone, new Scope(1.3f, 0f, 0.35f, 0.65f, 0.7f, 0.65f));
        Box("Embers", glow, new Scope(1.3f, 0.12f, 0.7f, 0.3f, 0.25f, 0.04f));
        Do("Chimney", new Scope(1.3f, 0.7f, 0.25f, 0.28f, 1.0f, 0.28f));
    }

    void Farm()
    {
        Do("TimberStorey", new Scope(-0.55f, 0f, -0.6f, 2.0f, 1.2f, 1.7f));
        Do("Gable", new Scope(-0.55f, 1.2f, -0.6f, 2.0f, 0.95f, 1.7f));
        Material straw = HollowmereArt.Pbr(S.Planks, HollowmereModelFactory.Hex("f2c84a"));
        Box("Soil", dark, new Scope(0.2f, 0f, 1.05f, 3.2f, 0.06f, 1.3f));
        for (float x = -1.2f; x <= 1.7f; x += 0.28f)
            for (float z = 0.6f; z <= 1.55f; z += 0.3f) mesh.Tube("Wheat", straw, new Vector3(x, 0f, z), new Vector3(x + R(-0.05f, 0.05f), R(0.35f, 0.55f), z), 0.07f, 0.11f, 5);
        mesh.Tube("Silo", plaster, new Vector3(1.15f, 0f, -0.75f), new Vector3(1.15f, 1.7f, -0.75f), 0.55f, 0.55f, 10);
        Do("Spire", new Scope(1.15f, 1.7f, -0.75f, 1.1f, 0.7f, 1.1f));
    }

    void LumberMill()
    {
        Do("StoneStorey", new Scope(-0.8f, 0f, -0.8f, 2.2f, 1.4f, 2.0f));
        Do("Gable", new Scope(-0.8f, 1.4f, -0.8f, 2.2f, 1.0f, 2.0f));
        for (int i = 0; i < 9; i++)
        {
            int row = i < 4 ? 0 : i < 7 ? 1 : 2, col = i - (row == 0 ? 0 : row == 1 ? 4 : 7);
            float x = 0.55f + col * 0.4f + row * 0.2f, y = 0.2f + row * 0.34f;
            mesh.Tube("Logs", timber, new Vector3(x, y, -1.8f), new Vector3(x, y, -0.1f), 0.2f, 0.2f, 8);
        }
        Box("SawBench", timber, new Scope(0.7f, 0f, 1.1f, 1.7f, 0.55f, 0.8f));
        mesh.Tube("SawBlade", iron, new Vector3(0.7f, 0.85f, 1.05f), new Vector3(0.7f, 0.85f, 1.13f), 0.6f, 0.6f, 14);
        mesh.Tube("Hub", gold, new Vector3(0.7f, 0.85f, 1.0f), new Vector3(0.7f, 0.85f, 1.18f), 0.14f, 0.14f, 8);
    }

    void GuardTower()
    {
        Box("Plinth", darkStone, new Scope(0f, 0f, 0f, 2.3f, 0.3f, 2.3f));
        Do("Tower", new Scope(0f, 0.3f, 0f, 1.6f, 3.4f, 1.6f));
        mesh.Tube("Deck", timber, new Vector3(0f, 3.85f, 0f), new Vector3(0f, 4.05f, 0f), 1.2f, 1.2f, 10);
        for (int sx = -1; sx <= 1; sx += 2)
            for (int sz = -1; sz <= 1; sz += 2) mesh.Tube("Posts", timber, new Vector3(sx * 0.65f, 4.0f, sz * 0.65f), new Vector3(sx * 0.65f, 4.8f, sz * 0.65f), 0.09f, 0.09f, 6);
        Do("Spire", new Scope(0f, 4.75f, 0f, 2.0f, 1.3f, 2.0f));
    }

    void Smithy()
    {
        Box("Plinth", darkStone, new Scope(0f, 0f, 0f, 3.9f, 0.2f, 3.9f));
        Do("StoneStorey", new Scope(-0.4f, 0.2f, -0.7f, 2.6f, 1.45f, 1.9f));
        Do("Gable", new Scope(-0.4f, 1.65f, -0.7f, 2.6f, 0.95f, 1.9f));
        Do("Chimney", new Scope(1.35f, 0.2f, -0.8f, 0.8f, 2.9f, 0.8f));
        Box("Forge", darkStone, new Scope(1.2f, 0.2f, 0.75f, 1.1f, 0.6f, 0.9f));
        Box("Coals", glow, new Scope(1.2f, 0.8f, 0.75f, 0.8f, 0.07f, 0.6f));
        mesh.Tube("Stump", timber, new Vector3(-0.3f, 0.2f, 1.1f), new Vector3(-0.3f, 0.65f, 1.1f), 0.28f, 0.24f, 8);
        Box("Anvil", iron, new Scope(-0.3f, 0.65f, 1.1f, 0.3f, 0.18f, 0.24f));
        Box("Anvil", iron, new Scope(-0.3f, 0.83f, 1.1f, 0.75f, 0.16f, 0.32f));
    }

    void Chapel()
    {
        Box("Plinth", darkStone, new Scope(0f, 0f, 0f, 3.7f, 0.3f, 3.7f));
        Do("StoneStorey", new Scope(0f, 0.3f, -0.2f, 2.4f, 1.9f, 2.8f));
        Do("Gable", new Scope(0f, 2.2f, -0.2f, 2.4f, 1.35f, 2.8f));
        Do("Tower", new Scope(0f, 0.3f, 1.25f, 1.2f, 3.1f, 1.2f));
        Do("Spire", new Scope(0f, 3.65f, 1.25f, 1.3f, 1.8f, 1.3f));
        for (int s = -1; s <= 1; s += 2)
        {
            mesh.Tube("Braziers", iron, new Vector3(s * 1.4f, 0.3f, 1.5f), new Vector3(s * 1.4f, 0.95f, 1.5f), 0.07f, 0.2f, 8);
            mesh.Tube("Flames", glow, new Vector3(s * 1.4f, 0.95f, 1.5f), new Vector3(s * 1.4f, 1.35f, 1.5f), 0.16f, 0f, 7);
        }
    }

    public static int Build(Transform parent, string key, int seed)
    {
        var a = new HollowmereArchitect(seed);
        switch (key)
        {
            case "townhall": a.TownHall(); break;
            case "barracks": a.Barracks(); break;
            case "aviary": a.Aviary(); break;
            case "gold": a.Refinery(); break;
            case "farm": a.Farm(); break;
            case "lumbermill": a.LumberMill(); break;
            case "tower": a.GuardTower(); break;
            case "smithy": a.Smithy(); break;
            case "chapel": a.Chapel(); break;
            default: return 0;
        }
        a.mesh.Emit(parent);
        return a.mesh.TriangleCount;
    }

    /// <summary>Visual-only fortification pieces for the map edges.</summary>
    public static void BuildRampart(Transform parent, Vector3 from, Vector3 to, int seed)
    {
        var a = new HollowmereArchitect(seed);
        Vector3 d = to - from;
        Quaternion q = Quaternion.Euler(0f, -Mathf.Atan2(d.z, d.x) * Mathf.Rad2Deg, 0f);
        a.Do("Wall", new Scope((from + to) * 0.5f, new Vector3(d.magnitude, 1.4f, 0.5f), q));
        foreach (var p in new[] { from, to })
        {
            a.Do("Tower", new Scope(p, new Vector3(1.3f, 2.2f, 1.3f), Quaternion.identity));
            a.Do("Spire", new Scope(p + Vector3.up * 2.45f, new Vector3(1.4f, 1.1f, 1.4f), Quaternion.identity));
        }
        a.mesh.Emit(parent);
    }

    /// <summary>Team banner on a pole, used by the buildings so HollowmereView can wave and tint it.</summary>
    public static void AddFlag(Transform parent, Vector3 pos)
    {
        var a = new HollowmereArchitect(1);
        a.mesh.Tube("Flagpole", a.timber, pos - Vector3.up * 1.4f, pos + Vector3.up * 0.35f, 0.05f, 0.04f, 6);
        a.mesh.Emit(parent);
        var flag = new GameObject("Flag");
        flag.transform.SetParent(parent, false);
        flag.transform.localPosition = pos;
        var b = new HollowmereArchitect(2);
        b.mesh.Box("TeamFlagMesh", b.cloth, new Vector3(0.45f, -0.25f, 0f), new Vector3(0.85f, 0.5f, 0.04f), Quaternion.identity);
        b.mesh.Emit(flag.transform);
    }
}
