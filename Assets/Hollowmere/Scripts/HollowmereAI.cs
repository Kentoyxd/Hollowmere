using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The enemy plays by the player's rules: peasants gather, it builds and rebuilds, keeps food up,
/// researches, expands, counters your army, defends its base and attacks in growing waves.
/// </summary>
public partial class Hollowmere
{
    readonly List<E> attackers = new List<E>();
    int waveFood, nextAttack, attackStartFood;

    int ByDiff(int easy, int normal, int hard) { return diff == 0 ? easy : diff == 1 ? normal : hard; }

    void AiReset()
    {
        attackers.Clear(); attackStartFood = 0;
        enG = ByDiff(150, 200, 300); enW = ByDiff(100, 150, 200);
        waveFood = ByDiff(6, 8, 10);
        nextAttack = 60 * ByDiff(210, 150, 110);
    }

    static bool IsArmy(E u) { return u.team == 1 && u.hp > 0 && u.type != "peasant"; }
    int FoodOf(List<E> list) { int n = 0; foreach (var u in list) n += FOOD[u.type]; return n; }
    int Count(string type) { return blds.FindAll(b => b.team == 1 && b.type == type).Count; }
    E AiHall() { return blds.Find(b => b.team == 1 && b.type == "townhall"); }

    void Ai()
    {
        if (frame % 30 != 0) return;
        var hall = AiHall();
        if (hall == null) return;
        attackers.RemoveAll(u => u.hp <= 0);
        var workers = units.FindAll(u => u.team == 1 && u.type == "peasant" && u.hp > 0);
        var army = units.FindAll(IsArmy);

        AiEconomy(workers);
        bool saving = AiBuild(workers, hall);
        if (!saving || FoodOf(army) < 6) AiTrain(army);
        AiCommand(army, hall);
    }

    void AiEconomy(List<E> workers)
    {
        int goldMiners = workers.FindAll(u => u.o != null && u.o.k == "gather" && u.o.n != null && u.o.n.type == "gold").Count;
        foreach (var u in workers)
        {
            if (u.o != null) continue;
            string want = goldMiners < (workers.Count * 3 + 2) / 5 ? "gold" : "tree";
            var n = NearNode(u, want) ?? NearNode(u, want == "gold" ? "tree" : "gold");
            if (n == null) continue;
            if (n.type == "gold") goldMiners++;
            u.o = new Order { k = "gather", n = n, m = u.carry > 0 ? "ret" : "go" };
        }
        var hc = T["hero"];
        var seat = blds.Find(h => h.team == 1 && h.type == "townhall" && h.build <= 0 && h.q.Count < 2);
        if (seat != null && frame / 60 > ByDiff(200, 130, 90) && !HeroPending(1) && enG >= hc.g && enW >= hc.w && Food(1) + FOOD["hero"] <= FoodCap(1))
        { enG -= hc.g; enW -= hc.w; seat.q.Add("hero"); }
        int target = ByDiff(5, 7, 9) * Mathf.Max(1, Count("townhall"));
        var c = T["peasant"];
        foreach (var h in blds)
            if (workers.Count < target && h.team == 1 && h.type == "townhall" && h.build <= 0 && h.q.Count == 0 && enG >= c.g && Food(1) < FoodCap(1))
            { enG -= c.g; h.q.Add("peasant"); }
    }

    /// <summary>Returns true while the AI is saving up for a building.</summary>
    bool AiBuild(List<E> workers, E hall)
    {
        // unfinished or damaged buildings get a peasant
        foreach (var b in blds)
        {
            if (b.team != 1 || (b.build <= 0 && b.hp >= b.mhp * 0.8f)) continue;
            if (!workers.Exists(u => u.o != null && u.o.k == "build" && u.o.t == b))
            {
                var w = FreeWorker(workers, b.pos);
                if (w != null) SendToBuild(new List<E> { w }, b);
            }
            if (b.build > 0) return false; // one construction at a time
        }

        int secs = frame / 60;
        string want = null; Vector2 near = hall.pos;
        if (Count("barracks") == 0) want = "barracks";
        else if (FoodCap(1) - Food(1) < 5 && FoodCap(1) < FOOD_MAX) want = "farm";
        else if (NeedExpansion(out near)) want = "townhall";
        else if (secs > 45 && Count("lumbermill") == 0) { want = "lumbermill"; near = hall.pos; }
        else if (secs > ByDiff(200, 120, 80) && Count("tower") < ByDiff(1, 2, 3)) want = "tower";
        else if (secs > ByDiff(240, 170, 120) && Count("smithy") == 0) want = "smithy";
        else if (secs > ByDiff(260, 190, 140) && Count("aviary") == 0) want = "aviary";
        else if (diff > 0 && secs > 300 && Count("chapel") == 0) want = "chapel";
        else if (diff == 2 && secs > 330 && Count("barracks") < 2) want = "barracks";
        if (want == null) return false;

        var d = BLD[want];
        if (enG < d.g || enW < d.w) return true;
        var builder = FreeWorker(workers, near);
        Vector2 spot;
        if (builder == null || !AiSpot(want, near, out spot)) return false;
        enG -= d.g; enW -= d.w;
        var site = MkB(want, spot, 1);
        site.build = d.ticks; site.hp = site.mhp * 0.1f;
        SendToBuild(new List<E> { builder }, site);
        return false;
    }

    E FreeWorker(List<E> workers, Vector2 at)
    {
        E best = null; float bd = 1e9f;
        foreach (var u in workers)
        {
            if (u.o != null && u.o.k == "build") continue;
            float d = Vector2.Distance(u.pos, at);
            if (d < bd) { bd = d; best = u; }
        }
        return best;
    }

    bool NeedExpansion(out Vector2 at)
    {
        at = AiHall().pos;
        foreach (var h in blds)
            if (h.team == 1 && h.type == "townhall" && nodes.Exists(n => n.type == "gold" && n.amt > 200 && Vector2.Distance(n.pos, h.pos) < 200f)) return false;
        float bd = 1e9f; bool ok = false; Vector2 home = at;
        foreach (var n in nodes)
        {
            if (n.type != "gold" || n.amt <= 200 || blds.Exists(b => b.team == 0 && Vector2.Distance(b.pos, n.pos) < 230f)) continue;
            float d = Vector2.Distance(n.pos, home);
            if (d < bd) { bd = d; at = n.pos; ok = true; }
        }
        return ok;
    }

    bool AiSpot(string type, Vector2 near, out Vector2 spot)
    {
        float turn = UnityEngine.Random.value * TAU;
        for (float ring = 65f; ring <= 260f; ring += 20f)
            for (int i = 0; i < 16; i++)
            {
                float a = turn + i * TAU / 16f;
                spot = near + V(Mathf.Cos(a), Mathf.Sin(a)) * ring;
                if (!OkSpot(spot, type, 1)) continue;
                Vector2 p = spot; float r = BLD[type].r;
                // leave lanes so the base never walls itself in
                if (blds.Exists(b => Vector2.Distance(b.pos, p) < b.r + r + 24f)) continue;
                if (nodes.Exists(n => n.type == "gold" && Vector2.Distance(n.pos, p) < n.r + r + 30f)) continue;
                return true;
            }
        spot = near;
        return false;
    }

    void AiTrain(List<E> army)
    {
        // what the player fields decides what gets built
        float melee = 0, soft = 0, air = 0, forts = 0;
        foreach (var u in units)
        {
            if (u.team != 0 || u.hp <= 0 || u.type == "peasant") continue;
            if (u.air) air += FOOD[u.type]; else if (u.type == "footman") melee += FOOD[u.type]; else soft += FOOD[u.type];
        }
        foreach (var b in blds) if (b.team == 0 && b.type == "tower") forts++;
        float total = Mathf.Max(1f, melee + soft + air), smart = diff == 0 ? 1f : diff == 1 ? 3f : 6f;
        bool late = frame / 60 > ByDiff(300, 220, 170);

        var options = new Dictionary<string, float> {
            { "footman", 1.2f + smart * soft / total },
            { "rifleman", 1.0f + smart * air / total },
            { "sorceress", 0.4f + smart * 0.5f * melee / total },
            { "priest", army.FindAll(u => u.type == "priest").Count < army.Count / 6 ? 0.6f : 0f },
            { "mortar", 0.2f + forts * 0.4f },
            { "gryphon", late ? 0.5f + smart * 0.6f * melee / total : 0f },
            { "dragonhawk", late ? 0.2f + smart * 0.3f * melee / total : 0f },
        };
        foreach (var b in blds)
        {
            if (b.team != 1 || b.build > 0 || b.q.Count >= 2) continue;
            string[] list = TRAINS[b.type];
            if (b.type == "smithy")
            {
                if (army.Count < 5 || b.q.Count > 0) continue;
                string up = weaponLevel[1] <= armorLevel[1] ? "weapons" : "armor";
                var c = T[up];
                if (CanResearch(b, up) && enG >= c.g && enW >= c.w) { enG -= c.g; enW -= c.w; b.q.Add(up); }
                continue;
            }
            float sum = 0f;
            foreach (var k in list) { float w; if (options.TryGetValue(k, out w)) sum += w; }
            if (sum <= 0f) continue;
            float roll = UnityEngine.Random.value * sum; string pick = null;
            foreach (var k in list) { float w; if (options.TryGetValue(k, out w) && w > 0f) { pick = k; if ((roll -= w) <= 0f) break; } }
            var d = T[pick];
            if (enG >= d.g && enW >= d.w && Food(1) + FOOD[pick] <= FoodCap(1)) { enG -= d.g; enW -= d.w; b.q.Add(pick); }
        }
    }

    void AiSend(E u, Vector2 to)
    {
        u.am = to; u.o = new Order { k = "amove", pos = to };
    }

    void AiCommand(List<E> army, E hall)
    {
        // 1. defend: anything of yours near an enemy building
        E threat = units.Find(u => u.team == 0 && u.hp > 0 && blds.Exists(b => b.team == 1 && Vector2.Distance(b.pos, u.pos) < 170f));
        if (threat != null)
        {
            foreach (var u in army)
                if (!attackers.Contains(u) && (u.o == null || u.o.k != "atk")) AiSend(u, threat.pos);
            return;
        }

        // 2. manage the current attack
        if (attackers.Count > 0)
        {
            if (FoodOf(attackers) * 10 < attackStartFood * 3) // retreat a beaten force
            {
                foreach (var u in attackers) { u.am = null; u.o = new Order { k = "move", pos = hall.pos + V(0, 60) }; }
                attackers.Clear();
            }
            else foreach (var u in attackers)
                if (u.o == null) { var t = AttackTarget(u.pos); if (t != null) AiSend(u, t.pos); }
        }

        // 3. gather the reserve in front of the base, then launch
        var reserve = army.FindAll(u => !attackers.Contains(u));
        var post = blds.Find(b => b.team == 1 && b.type == "barracks") ?? hall;
        Vector2 rally = post.pos + (V(W * 0.5f, MAP_H * 0.5f) - post.pos).normalized * 70f;
        if (attackers.Count == 0 && frame >= nextAttack && FoodOf(reserve) >= waveFood)
        {
            var target = AttackTarget(hall.pos);
            if (target == null) return;
            foreach (var u in reserve) { attackers.Add(u); AiSend(u, target.pos); }
            attackStartFood = FoodOf(attackers);
            waveFood = Mathf.Min(waveFood + ByDiff(2, 4, 5), ByDiff(20, 32, 44));
            nextAttack = frame + 60 * ByDiff(100, 70, 50);
            Say("Crimson Alliance forces are marching on your base!"); Sfx("horn");
        }
        else foreach (var u in reserve)
            if (u.o == null && Vector2.Distance(u.pos, rally) > 70f) u.o = new Order { k = "move", pos = rally + V(Rnd(-25, 25), Rnd(-25, 25)) };
    }

    /// <summary>Nearest of your buildings, leaning towards halls and other economy.</summary>
    E AttackTarget(Vector2 from)
    {
        E best = null; float bd = 1e9f;
        foreach (var b in blds)
        {
            if (b.team != 0 || b.hp <= 0) continue;
            float d = Vector2.Distance(b.pos, from) - (b.type == "townhall" ? 120f : b.type == "farm" ? 40f : 0f);
            if (d < bd) { bd = d; best = b; }
        }
        return best;
    }
}