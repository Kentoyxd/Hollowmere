using System.Collections.Generic;
using UnityEngine;

/// <summary>Quality of life, smarter combat and on-screen indicators.</summary>
public partial class Hollowmere
{
    /// <summary>Idle working peasants patch up nearby damaged buildings before going back to gathering.</summary>
    bool AutoRepair(E u)
    {
        if (wood <= 0) return false;
        var b = blds.Find(x => x.team == 0 && x.hp > 0 && x.build <= 0 && x.hp < x.mhp * 0.9f && Vector2.Distance(x.pos, u.pos) < 180f);
        if (b == null) return false;
        SendToBuild(new List<E> { u }, b);
        return true;
    }

    /// <summary>Idle soldiers near a victim join the fight.</summary>
    void CallForHelp(E victim, E attacker)
    {
        if (attacker == null || !attacker.isu || attacker.hp <= 0 || !Hostile(victim, attacker)) return;
        foreach (var a in units)
            if (a.team == victim.team && a.o == null && !a.hold && a.hp > 0 && a.type != "peasant" && a.type != "priest"
                && (!attacker.air || T[a.type].aa) && Vector2.Distance(a.pos, victim.pos) < 110f)
                a.o = new Order { k = "atk", t = attacker, m = "auto", from = a.pos };
    }

    void RangeCircle(Vector2 centre, float radius, Color col)
    {
        Vector2 prev = Vector2.zero; bool has = false;
        for (int i = 0; i <= 40; i++)
        {
            float a = i * TAU / 40f; Vector2 s;
            bool ok = ToScr(centre + V(Mathf.Cos(a), Mathf.Sin(a)) * radius, 0.1f, out s);
            if (ok && has) Line(prev, s, col, 1.5f);
            prev = s; has = ok;
        }
    }

    void DrawIndicators()
    {
        if (inMenu || Event.current.type != EventType.Repaint) return;
        float k = Mathf.Max(1f, scale);

        // attack range of the selection, and of a tower being placed
        int rings = 0;
        foreach (var s in sel)
        {
            if (s.hp <= 0 || s.team != 0) continue;
            float range = s.isu ? T[s.type].rng : s.type == "tower" ? TOWER.rng : 0f;
            if (range > 30f && ++rings <= 6) RangeCircle(s.pos, range, C("ffffff", 0.22f));
        }
        if (mode == "build" && buildType == "tower") RangeCircle(mouseMap, TOWER.rng, C("ffd24a", 0.5f));

        // the route each selected unit is really taking
        int routes = 0;
        foreach (var u in sel)
        {
            if (!u.isu || u.o == null || u.path == null || u.hp <= 0 || ++routes > 12) continue;
            Vector2 a, b;
            if (!ToScr(u.pos, 0.2f, out a)) continue;
            for (int i = u.pathI; i < u.path.Count; i++)
                if (ToScr(u.path[i], 0.2f, out b)) { Line(a, b, C("bfe8ff", 0.25f), 1.5f * k); a = b; }
        }

        // arrow at the screen edge pointing to an attack you cannot see
        if (alertT > 0)
        {
            Vector2 s; bool front = ToScr(alertPos, 0.5f, out s);
            var mid = new Vector2(Screen.width * 0.5f, Screen.height * 0.4f);
            float hw = Screen.width * 0.45f, hh = Screen.height * 0.28f;
            Vector2 d = front ? s - mid : mid - s;
            if (!front || Mathf.Abs(d.x) > hw || Mathf.Abs(d.y) > hh)
            {
                d /= Mathf.Max(Mathf.Abs(d.x) / hw, Mathf.Abs(d.y) / hh, 0.001f);
                Vector2 tip = mid + d, dir = d.normalized;
                Arrow(tip - dir * 40f * k, tip, C("ff4a3a"), 5f * k, 16f * k);
                Txt(new Rect(tip.x - dir.x * 70f * k - 70f, tip.y - dir.y * 70f * k - 10f, 140f, 20f), "Attack! [Backspace]", sSmall, C("ff9a8a"));
            }
        }

        // hover an enemy to see how your selected unit matches up
        var me = sel.Find(x => x.isu && x.team == 0 && x.hp > 0);
        Vector2 mp = vmouse * scale;
        if (me == null || OverHud(mp)) return;
        var t = RayPickEntity(-2);
        if (t == null) return;
        float mult = Mult(me, t);
        bool cannot = t.air && !T[me.type].aa;
        string verdict = cannot ? "Cannot attack flyers" : mult >= 1.4f ? "Strong x" + mult.ToString("0.##") : mult <= 0.75f ? "Weak x" + mult.ToString("0.##") : "Even match";
        Color col = cannot || mult <= 0.75f ? C("ff7a6a") : mult >= 1.4f ? C("7dff8a") : C("e8e3d2");
        string name; if (!NAMES.TryGetValue(t.type, out name)) name = t.type;
        var r = new Rect(mp.x + 18f, mp.y + 14f, 170f, 40f);
        Fill(r, C("000000", 0.75f));
        Txt(new Rect(r.x, r.y + 1f, r.width, 20f), name + "  " + Mathf.CeilToInt(t.hp) + "/" + Mathf.CeilToInt(t.mhp), sSmall, C("e8e3d2"));
        Txt(new Rect(r.x, r.y + 19f, r.width, 20f), verdict, sSmall, col);
    }
}

public partial class Hollowmere
{
    /// <summary>The ally in range missing the biggest share of health.</summary>
    E MostWounded(E u, float range)
    {
        E best = null; float low = 1f;
        foreach (var a in units)
            if (a != u && a.team == u.team && a.hp > 0 && a.hp / a.mhp < low && Vector2.Distance(u.pos, a.pos) < range) { low = a.hp / a.mhp; best = a; }
        return best;
    }

    /// <summary>A different reachable resource of the same kind, for a worker that cannot get to its own.</summary>
    N OtherNode(E u, N current)
    {
        N best = null; float bd = 300f;
        foreach (var n in nodes)
        {
            float d = Vector2.Distance(u.pos, n.pos);
            if (n != current && n.type == current.type && n.amt > 0 && d < bd && Accessible(n)) { bd = d; best = n; }
        }
        return best;
    }

    /// <summary>Right-clicking a drop-off with laden peasants makes them deliver, then go back to work.</summary>
    bool ReturnCargo(List<E> workers, E site)
    {
        if (site.build > 0 || site.hp < site.mhp) return false;
        bool any = false;
        foreach (var u in workers)
        {
            if (u.carry <= 0 || (site.type != "townhall" && !(site.type == "lumbermill" && u.ct == "tree"))) continue;
            u.next.Clear(); u.resume = null; u.am = null; u.hold = false; u.autoWork = true;
            u.o = new Order { k = "gather", n = NearNode(u, u.ct), m = "ret" }; any = true;
        }
        return any;
    }
}

public partial class Hollowmere
{
    /// <summary>A free spot beside a building for a new unit, on the side facing its rally point.</summary>
    Vector2 SpawnPoint(E b)
    {
        Vector2 to = b.rally.HasValue ? b.rally.Value - b.pos : V(0f, 1f);
        float first = Mathf.Atan2(to.y, to.x);
        for (float extra = 14f; extra <= 70f; extra += 14f)
            for (int i = 0; i < 16; i++)
            {
                float a = first + (i % 2 == 0 ? 1f : -1f) * ((i + 1) / 2) * TAU / 16f; // fan out from the rally side
                Vector2 p = b.pos + V(Mathf.Cos(a), Mathf.Sin(a)) * (b.r + extra);
                if (p.x < 14f || p.y < 14f || p.x > W - 14f || p.y > MAP_H - 14f) continue;
                if (blds.Exists(x => Vector2.Distance(x.pos, p) < x.r + 10f) || nodes.Exists(n => Vector2.Distance(n.pos, p) < n.r + 10f)) continue;
                return p;
            }
        return b.pos + V(0f, b.r + 12f);
    }
}