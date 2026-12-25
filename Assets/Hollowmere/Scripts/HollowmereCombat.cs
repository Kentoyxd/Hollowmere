using UnityEngine;

/// <summary>
/// Rock-paper-scissors, Warcraft style: attack type against armor type.
/// Footmen beat Riflemen, Riflemen beat flyers, flyers beat Footmen.
/// </summary>
public partial class Hollowmere
{
    enum Atk { Normal, Pierce, Magic, Siege }
    enum Arm { Light, Medium, Heavy, Unarmored, Fortified }

    static readonly float[,] DAMAGE = {
        //  Light  Medium Heavy  Unarm. Fort.
        {   1.0f,  1.5f,  1.0f,  1.25f, 0.7f },  // Normal
        {   2.0f,  0.9f,  0.7f,  1.5f,  0.4f },  // Pierce
        {   1.0f,  0.75f, 1.5f,  1.0f,  0.4f },  // Magic
        {   0.5f,  1.0f,  0.6f,  1.5f,  1.0f },  // Siege
    };

    static Atk AttackOf(string type)
    {
        switch (type)
        {
            case "rifleman": case "tower": return Atk.Pierce;
            case "sorceress": case "gryphon": case "dragonhawk": return Atk.Magic;
            case "mortar": return Atk.Siege;
            default: return Atk.Normal;
        }
    }

    static Arm ArmorType(E e)
    {
        if (!e.isu) return Arm.Fortified;
        switch (e.type)
        {
            case "footman": case "hero": return Arm.Heavy;
            case "rifleman": return Arm.Medium;
            case "gryphon": case "dragonhawk": return Arm.Light;
            default: return Arm.Unarmored;
        }
    }

    static float Mult(E src, E target) { return src == null ? 1f : DAMAGE[(int)AttackOf(src.type), (int)ArmorType(target)]; }

    static string Matchup(string type)
    {
        switch (type)
        {
            case "peasant": return "Weak fighter.";
            case "hero": return "Strong vs Riflemen. Weak vs Sorceresses and flyers.";
            case "footman": return "Strong vs Riflemen. Weak vs flyers and Sorceresses.";
            case "rifleman": return "Strong vs flyers and casters. Weak vs Footmen.";
            case "sorceress": return "Strong vs Footmen. Weak vs Riflemen.";
            case "priest": return "Support. Protect from Riflemen and Footmen.";
            case "mortar": return "Strong vs buildings and casters. Weak vs flyers.";
            case "gryphon": case "dragonhawk": return "Strong vs Footmen. Weak vs Riflemen.";
            default: return "";
        }
    }
}