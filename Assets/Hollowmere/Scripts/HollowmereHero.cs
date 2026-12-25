using UnityEngine;

/// <summary>Champion hero (levels, mana, abilities), neutral bandit camps and upkeep.</summary>
public partial class Hollowmere
{
    const int HERO_MAX = 8, XP_PER_LEVEL = 120, CREEPS = 2;
    const float MANA_MAX = 200f, BOLT_RANGE = 170f;
    static readonly string[] ABILITY = { "Storm Bolt", "Holy Light", "War Stomp" };
    static readonly int[] MANA_COST = { 60, 50, 80 }, UNLOCK = { 1, 2, 4 };
    readonly int[] heroXp = new int[3]; // kept when the hero dies, so revival keeps the level

    int HeroLevel(int team) { return Mathf.Min(HERO_MAX, 1 + heroXp[team] / XP_PER_LEVEL); }
    float HeroMaxHp(int team) { return T["hero"].hp + 50f * (HeroLevel(team) - 1); }
    E Hero(int team) { return units.Find(u => u.team == team && u.type == "hero" && u.hp > 0); }
    bool HeroPending(int team) { return Hero(team) != null || blds.Exists(b => b.team == team && b.q.Contains("hero")); }

    // Warcraft III upkeep: big armies earn less gold
    int UpkeepPct(int team) { int f = Food(team); return f > 60 ? 60 : f > 40 ? 80 : 100; }

    void OnDeath(E dead)
    {
        int xp = dead.isu ? FOOD[dead.type] * 20 : 60;
        for (int team = 0; team < 2; team++)
        {
            var h = Hero(team);
            if (h == null || team == dead.team || Vector2.Distance(h.pos, dead.pos) > 240f) continue;
            int before = HeroLevel(team); heroXp[team] += xp;
            if (HeroLevel(team) == before) continue;
            h.mhp = HeroMaxHp(team); h.hp = h.mhp;
            if (team == 0) { FloatText(h.pos, "Level " + HeroLevel(0) + "!", C("ffd23f")); Sfx("train", -4f); }
            SpawnRing(h.pos, 30f);
        }
        var k = dead.lastHitBy;
        if (dead.team == 2 && k != null && k.team == 0) { gold += 30; FloatText(dead.pos, "+30 gold", C("f0d27a")); Sfx("coin", -6f); }
        if (dead.type == "hero" && dead.team == 0) Say("Your Champion has fallen. Revive him at the Town Hall.");
    }

    bool CanCast(E h, int i) { return h.stun <= 0 && HeroLevel(h.team) >= UNLOCK[i] && h.mana >= MANA_COST[i]; }

    void CastBolt(E h, E t)
    {
        h.mana -= MANA_COST[0]; FaceToward(h, t.pos);
        if (h.view != null) h.view.TriggerAttack();
        Hurt(t, 60f + 10f * HeroLevel(h.team), h);
        t.stun = 150;
        FloatText(t.pos, "Stunned", C("9fd8ff")); Sfx("hammer");
        if (env != null) env.SpawnBurst(ToWorld(t.pos, AirHeight(t) + 1f), C("66d9ff"), 14, 3.5f, 0.22f, 0.5f, 3f);
    }

    /// <summary>Holy Light (1) and War Stomp (2) take effect around the hero at once.</summary>
    void CastAround(E h, int i)
    {
        if (!CanCast(h, i)) return;
        h.mana -= MANA_COST[i];
        foreach (var u in units)
        {
            float d = Vector2.Distance(u.pos, h.pos);
            if (u.hp <= 0) continue;
            if (i == 1 && u.team == h.team && d < 120f) u.hp = Mathf.Min(u.mhp, u.hp + 45f + 8f * HeroLevel(h.team));
            else if (i == 2 && Hostile(h, u) && !u.air && d < 75f) { Hurt(u, 25f + 5f * HeroLevel(h.team), h); u.stun = 120; }
        }
        SpawnRing(h.pos, i == 1 ? 120f : 75f);
        Sfx(i == 1 ? "heal" : "boom");
        if (i == 2) Shake(0.3f);
    }

    void UseAbility(int i)
    {
        var h = sel.Count > 0 ? sel[0] : null;
        if (h == null || h.type != "hero" || h.team != 0) return;
        if (HeroLevel(0) < UNLOCK[i]) { Say(ABILITY[i] + " unlocks at level " + UNLOCK[i] + "."); return; }
        if (h.mana < MANA_COST[i]) { Say("Not enough mana."); return; }
        if (i == 0) { mode = "bolt"; Say("Click an enemy unit."); }
        else CastAround(h, i);
    }

    void TargetBolt()
    {
        var h = sel.Count > 0 ? sel[0] : null;
        var t = RayPickEntity(-2);
        mode = "";
        if (h == null || h.type != "hero") return;
        if (t == null || !t.isu || !Hostile(h, t)) { Say("Cannot cast on that."); return; }
        h.next.Clear(); h.resume = null; h.am = null; h.hold = false;
        h.o = new Order { k = "cast", t = t };
        Say("");
    }

    void StepHero(E h)
    {
        h.mana = Mathf.Min(MANA_MAX, h.mana + 0.02f);
        if (h.team != 1 || h.stun > 0 || frame % 30 != 0) return;
        // the enemy hero casts for itself
        var foe = Near(h, BOLT_RANGE);
        if (foe != null && foe.isu && CanCast(h, 0)) CastBolt(h, foe);
        else if (h.hp < h.mhp * 0.6f && CanCast(h, 1)) CastAround(h, 1);
        else if (units.FindAll(u => Hostile(h, u) && u.hp > 0 && Vector2.Distance(u.pos, h.pos) < 75f).Count >= 3) CastAround(h, 2);
    }

    // Bandits fight only the player, so the enemy's attack waves are not eaten on the way over.
    static bool Foes(int a, int b) { return a != b && a + b != 3; } // 0 you, 1 enemy, 2 bandits
    static bool Hostile(E a, E b) { return Foes(a.team, b.team); }

    void SpawnCreeps()
    {
        foreach (var n in nodes.ToArray())
        {
            if (n.type != "gold" || blds.Exists(b => Vector2.Distance(b.pos, n.pos) < 230f)) continue;
            for (int i = 0; i < CREEPS; i++)
            {
                Vector2 p = n.pos + V(i * 30 - 15, n.pos.y > MAP_H - 70 ? -38 : 38);
                var c = MkU(i == 0 ? "footman" : "rifleman", p, 2);
                c.home = p;
            }
        }
    }

    void SelectArmy()
    {
        var army = units.FindAll(u => u.team == 0 && u.type != "peasant" && u.hp > 0);
        if (army.Count == 0) { Say("You have no army yet."); return; }
        sel.Clear(); sel.AddRange(army); buildMenu = false; Sfx("select", -6f);
    }
}