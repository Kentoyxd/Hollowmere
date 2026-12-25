using System.Collections.Generic;
using UnityEngine;

/// <summary>Buildings, peasant construction and repair, research, guard towers and chapel healing.</summary>
public partial class Hollowmere
{
    class BD
    {
        public string name, hot, desc; public int g, w, ticks, hp, food, armor; public float r, barH, ringR; public Vector3 box;
    }
    static BD B(string name, string hot, int g, int w, int seconds, int hp, float r, int food, int armor, float barH, float ringR, Vector3 box, string desc)
    { return new BD { name = name, hot = hot, g = g, w = w, ticks = seconds * 60, hp = hp, r = r, food = food, armor = armor, barH = barH, ringR = ringR, box = box, desc = desc }; }

    // Order of BUILDABLE is the order of the build menu.
    static readonly string[] BUILDABLE = { "farm", "barracks", "lumbermill", "tower", "smithy", "chapel", "aviary", "townhall" };
    static readonly Dictionary<string, BD> BLD = new Dictionary<string, BD> {
        { "farm",       B("Farm", "F", 40, 40, 6, 400, 20f, 6, 1, 3.4f, 2.1f, new Vector3(3.6f, 2.6f, 3.6f), "Cheap food: +6.") },
        { "barracks",   B("Barracks", "B", 80, 100, 10, 700, 24f, 8, 2, 4.2f, 2.55f, new Vector3(4.4f, 3.2f, 4.4f), "Trains ground troops and support units. +8 food.") },
        { "lumbermill", B("Lumber Mill", "M", 60, 40, 8, 600, 24f, 0, 1, 4.0f, 2.55f, new Vector3(4.4f, 3f, 4.4f), "Lumber drop-off. Peasants carry +2 lumber per trip.") },
        { "tower",      B("Guard Tower", "T", 70, 90, 8, 500, 14f, 0, 3, 5.6f, 1.5f, new Vector3(2.4f, 4.6f, 2.4f), "Shoots enemy ground and air units in range.") },
        { "smithy",     B("Blacksmith", "S", 90, 70, 9, 650, 22f, 0, 2, 4.0f, 2.4f, new Vector3(4f, 3f, 4f), "Researches better weapons and armor.") },
        { "chapel",     B("Chapel", "C", 80, 90, 9, 550, 22f, 0, 1, 5.6f, 2.4f, new Vector3(3.8f, 4f, 3.8f), "Slowly heals your units nearby.") },
        { "aviary",     B("Gryphon Aviary", "V", 120, 150, 10, 700, 24f, 8, 2, 4.9f, 2.55f, new Vector3(4.2f, 4.1f, 4.2f), "Trains Gryphon Riders and Dragons. +8 food.") },
        { "townhall",   B("Town Hall", "H", 300, 200, 22, 1500, 34f, 0, 4, 5.4f, 3.55f, new Vector3(6.2f, 4.4f, 6.2f), "Trains Peasants. Gold and lumber drop-off.") },
    };

    const int MAX_UPGRADE = 3;
    static readonly UD TOWER = U(500, 0f, 12, 170, 55, 14, 0, 0, 0, "bullet", aa: true);
    readonly int[] weaponLevel = new int[3], armorLevel = new int[3];
    bool buildMenu;

    // ---------- shells for buildings that have no FBX or factory model ----------
    static bool IsNewBuilding(string key) { return key == "farm" || key == "lumbermill" || key == "tower" || key == "smithy" || key == "chapel"; }

    GameObject NewBuildingShell(string key, Vector3 pos, Quaternion rot)
    {
        var go = BuildingShell(key);
        go.transform.SetParent(worldRoot, false);
        go.transform.position = pos; go.transform.rotation = rot;
        return go;
    }

    /// <summary>Collider and view for a building that has no FBX or factory model. Also used by the prefab builder.</summary>
    public static GameObject BuildingShell(string key)
    {
        var d = BLD[key];
        var go = new GameObject("Building_" + key);
        var box = go.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, d.box.y * 0.5f, 0f); box.size = d.box;
        go.AddComponent<HollowmereView>().Configure(key, true, false, d.barH, d.ringR);
        return go;
    }

    // ---------- placement and construction ----------
    bool AnyPeasant() { return units.Exists(u => u.team == 0 && u.type == "peasant" && u.hp > 0); }

    static bool Building(E u) { return (u.o != null && u.o.k == "build") || u.next.Exists(o => o.k == "build"); }

    /// <summary>
    /// Free selected peasants build, otherwise the closest free one. Busy peasants are never interrupted;
    /// with queue (Shift) they take the new site after their current one.
    /// </summary>
    List<E> PickBuilders(Vector2 at, bool queue)
    {
        var chosen = sel.FindAll(s => s.isu && s.team == 0 && s.type == "peasant" && s.hp > 0);
        var list = chosen.FindAll(u => queue || !Building(u));
        if (list.Count > 0) return list;
        E best = null; float bd = 1e9f;
        foreach (var u in units)
        {
            if (u.team != 0 || u.type != "peasant" || u.hp <= 0 || Building(u)) continue;
            float d = Vector2.Distance(u.pos, at);
            if (d < bd) { bd = d; best = u; }
        }
        if (best == null && queue) best = units.Find(u => u.team == 0 && u.type == "peasant" && u.hp > 0);
        if (best != null) list.Add(best);
        return list;
    }

    void SendToBuild(List<E> builders, E site)
    {
        foreach (var u in builders)
        {
            u.hold = false; u.am = null; u.stuckT = 0; u.next.Clear(); u.resume = null;
            u.o = new Order { k = "build", t = site, m = "go" };
            u.autoWork = true; // go back to gathering afterwards
        }
    }

    void PlaceBuilding(Vector2 p)
    {
        var d = BLD[buildType];
        if (gold < d.g || wood < d.w) { Say("Not enough resources."); return; }
        if (!OkSpot(p, buildType)) { Say("Cannot build there."); return; }
        bool queue = Event.current != null && Event.current.shift; // Shift keeps placing and queues
        var builders = PickBuilders(p, queue);
        if (builders.Count == 0) { Say(AnyPeasant() ? "Cannot build: no available builders." : "You need a Peasant to build."); return; }
        gold -= d.g; wood -= d.w;
        var site = MkB(buildType, p, 0);
        site.build = d.ticks; site.hp = site.mhp * 0.1f;
        foreach (var u in builders)
            if (queue && u.o != null && u.o.k == "build") u.next.Add(new Order { k = "build", t = site, m = "go" });
            else SendToBuild(new List<E> { u }, site);
        Sfx("build"); if (!queue) { mode = ""; Say(""); }
    }

    void CancelConstruction(E site)
    {
        if (site.build <= 0 || site.hp <= 0) return;
        var d = BLD[site.type];
        gold += d.g * 3 / 4; wood += d.w * 3 / 4;
        site.cancelled = true; site.hp = 0f;
        Say("Construction cancelled: 75% refunded.");
    }

    void StepBuilder(E u)
    {
        var site = u.o.t;
        if (site == null || site.hp <= 0 || (site.build <= 0 && site.hp >= site.mhp)) { u.o = null; return; }
        if (Vector2.Distance(u.pos, site.pos) > site.r + u.r + 14f)
        {
            u.o.m = "go";
            if (u.still > 60) { u.p++; u.still = 0; } // blocked: try another side
            float ang = (u.GetHashCode() & 1023) * (TAU / 1024f) + u.p * 1.6f;
            Mv(u, site.pos + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (site.r + u.r * 0.9f), 2f);
            return;
        }
        if (site.build <= 0 && (u.team == 0 ? wood : enW) <= 0) { u.o = null; return; } // cannot repair without lumber
        u.o.m = "work";
        FaceToward(u, site.pos);
        site.workers++;
        if (frame % 36 == 0)
        {
            Sfx("chop", -14f);
            if (env != null) env.SpawnBurst(ToWorld(Vector2.Lerp(u.pos, site.pos, 0.3f), 0.8f), C("c9a86a"), 3, 1.8f, 0.12f, 0.3f, 6f);
        }
    }

    /// <summary>Returns true while the building is still a construction site.</summary>
    bool StepConstruction(E b)
    {
        int workers = b.workers; b.workers = 0;
        if (b.build > 0)
        {
            if (workers == 0) return true; // work pauses without a peasant
            int total = BLD[b.type].ticks;
            b.buildAcc += 1f + 0.5f * (workers - 1);
            while (b.buildAcc >= 1f && b.build > 0) { b.buildAcc -= 1f; b.build--; b.hp = Mathf.Min(b.mhp, b.hp + b.mhp * 0.9f / total); }
            if (b.build == 0 && b.team == 0)
            {
                Say(BLD[b.type].name + " complete.");
                Sfx("train", -4f);
                if (env != null) env.SpawnBurst(ToWorld(b.pos, 1.2f), C("ffe082"), 12, 3.8f, 0.24f, 0.55f, 5f);
            }
            return true;
        }
        if (workers > 0 && b.hp < b.mhp && frame % 30 == 0 && (b.team == 0 ? wood : enW) > 0)
        {
            if (b.team == 0) wood--; else enW--; // repairing costs lumber
            b.hp = Mathf.Min(b.mhp, b.hp + 12f * workers);
        }
        return false;
    }

    // ---------- what finished buildings do ----------
    bool Has(int team, string type) { return blds.Exists(b => b.team == team && b.type == type && b.build <= 0 && b.hp > 0); }

    E DropOff(E u)
    {
        E best = null; float bd = 1e9f;
        foreach (var b in blds)
        {
            if (b.team != u.team || b.build > 0 || b.hp <= 0) continue;
            if (b.type != "townhall" && !(b.type == "lumbermill" && u.ct == "tree")) continue;
            float d = Vector2.Distance(u.pos, b.pos);
            if (d < bd) { bd = d; best = b; }
        }
        return best;
    }

    void StepFunction(E b)
    {
        if (b.type == "tower")
        {
            if (b.cd > 0) { b.cd--; return; }
            var t = Near(b, TOWER.rng);
            if (t != null) { b.cd = TOWER.cd; Fire(b, t, TOWER); }
        }
        else if (b.type == "chapel" && frame % 30 == 0)
        {
            foreach (var u in units)
                if (u.team == b.team && u.hp > 0 && u.hp < u.mhp && Vector2.Distance(u.pos, b.pos) < 140f)
                {
                    u.hp = Mathf.Min(u.mhp, u.hp + 2f);
                    if (env != null) env.SpawnBurst(ToWorld(u.pos, AirHeight(u) + 1f), C("ffe875"), 2, 1f, 0.1f, 0.4f, -2f);
                }
        }
    }

    bool CanResearch(E b, string key)
    {
        int level = key == "weapons" ? weaponLevel[b.team] : armorLevel[b.team];
        foreach (var other in blds) if (other.team == b.team) foreach (var q in other.q) if (q == key) level++;
        return level < MAX_UPGRADE;
    }

    void FinishResearch(string key, int team)
    {
        if (key == "weapons") weaponLevel[team]++; else armorLevel[team]++;
        if (team == 0) { Say(NAMES[key] + " upgraded to level " + (key == "weapons" ? weaponLevel[0] : armorLevel[0]) + "."); Sfx("train", -4f); }
    }

    // ---------- command card ----------
    void DrawBuildMenu()
    {
        for (int i = 0; i < BUILDABLE.Length; i++)
        {
            string k = BUILDABLE[i]; var d = BLD[k];
            if (CmdBtn(i, k, d.hot, gold >= d.g && wood >= d.w && AnyPeasant(), BuildTip(k, d.hot))) StartBuild(k);
        }
        if (CmdBtn(11, "stop", "Esc", true, "Back")) buildMenu = false;
    }

    /// <summary>Hotkeys while the build menu is open. Returns true if the key was used.</summary>
    bool BuildMenuKey(KeyCode key)
    {
        if (!buildMenu) return false;
        if (key == KeyCode.Escape) { buildMenu = false; return true; }
        foreach (var k in BUILDABLE)
            if (key.ToString() == BLD[k].hot) { StartBuild(k); return true; }
        return false;
    }
}