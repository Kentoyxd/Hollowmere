using UnityEngine;

/// <summary>Battlefields. Coordinates are gameplay units: 960 x 600, x to the east, y to the south.</summary>
public class HollowmereMap
{
    public string name, size, desc, briefing, groundHex = "ffffff", grassHex = "d8f0a0";
    public float groundBlend;                 // 0 = plain grass, 1 = fully recoloured
    public Color leafTint = Color.white;
    public Vector2 player, enemy, barracks, aviary;
    public Vector2? enemy2;                   // optional enemy outpost (town hall + barracks)
    public int[][] gold;                      // x, y, amount
    public int[][] forests;                   // x, y, trees, spread
    public int[][][] roads;                   // polylines of x, y

    static Vector2 P(float x, float y) { return new Vector2(x, y); }
    static int[] I(params int[] v) { return v; }
    static int[][] L(params int[][] v) { return v; }

    public static readonly HollowmereMap[] All =
    {
        new HollowmereMap {
            name = "Hollowmere Vale", size = "1 vs 1", desc = "The classic battlefield: one road, rich mines.",
            briefing = "The Crimson Alliance has crossed the vale. Raise an army and raze their Town Hall.",
            player = P(110,480), enemy = P(850,120), barracks = P(770,215), aviary = P(680,260),
            gold = L(I(190,545,1500), I(55,395,1500), I(480,300,1200), I(900,215,1500), I(770,60,1500)),
            forests = L(I(260,420,10,50), I(120,300,8,45), I(300,545,7,40), I(700,160,10,50), I(840,300,8,45), I(660,60,7,40), I(380,160,7,45), I(580,450,7,45)),
            roads = new[] { L(I(110,480), I(240,420), I(390,340), I(480,300), I(580,260), I(720,190), I(850,120)) } },
        new HollowmereMap {
            name = "Amberfall Crossing", size = "1 vs 1", desc = "Autumn woods. Two roads flank a central grove.",
            briefing = "Their raiders hide among the autumn trees. Choose your road and strike.",
            groundHex = "b8863a", groundBlend = 0.6f, grassHex = "e8b050", leafTint = new Color(1.9f, 0.85f, 0.35f),
            player = P(110,120), enemy = P(850,480), barracks = P(750,500), aviary = P(830,370),
            gold = L(I(190,55,1500), I(55,225,1500), I(800,90,1800), I(160,510,1800), I(770,560,1500), I(905,375,1500)),
            forests = L(I(480,300,16,75), I(280,230,8,45), I(680,370,8,45), I(330,520,9,50), I(630,80,9,50), I(60,340,7,40), I(900,260,7,40)),
            roads = new[] { L(I(110,120), I(450,100), I(760,190), I(850,480)), L(I(110,120), I(200,410), I(510,500), I(850,480)) } },
        new HollowmereMap {
            name = "Frostmarch Pass", size = "1 vs 1", desc = "Snowbound pass. Lumber is plentiful, gold is thin.",
            briefing = "Winter closes the pass. Gold is scarce, so spend it well.",
            groundHex = "dfe8f4", groundBlend = 0.85f, grassHex = "c8d8e8", leafTint = new Color(1.3f, 1.45f, 1.7f),
            player = P(100,300), enemy = P(860,300), barracks = P(770,370), aviary = P(770,220),
            gold = L(I(110,185,1100), I(120,430,900), I(850,185,1100), I(840,430,900), I(480,300,2000)),
            forests = L(I(280,80,14,70), I(480,70,14,70), I(680,80,14,70), I(280,520,14,70), I(480,530,14,70), I(680,520,14,70), I(340,200,6,35), I(620,400,6,35)),
            roads = new[] { L(I(100,300), I(300,300), I(480,300), I(660,300), I(860,300)) } },
        new HollowmereMap {
            name = "The Ashen Barrens", size = "1 vs 1", desc = "Dry wasteland. Little wood, open ground for armies.",
            briefing = "Nothing grows here. Guard what lumber you find and meet them in the open.",
            groundHex = "a87850", groundBlend = 0.8f, grassHex = "b89060", leafTint = new Color(1.2f, 0.8f, 0.55f),
            player = P(130,500), enemy = P(830,100), barracks = P(730,110), aviary = P(840,210),
            gold = L(I(60,420,2500), I(235,550,1500), I(900,170,2500), I(725,45,1500), I(280,140,2500), I(680,460,2500)),
            forests = L(I(60,540,7,35), I(240,400,6,35), I(900,60,7,35), I(720,200,6,35), I(100,90,8,45), I(860,510,8,45)),
            roads = new[] { L(I(130,500), I(280,140), I(830,100)), L(I(130,500), I(680,460), I(830,100)) } },
        new HollowmereMap {
            name = "Twin Bastions", size = "1 vs 2", desc = "Two Crimson strongholds. Destroy both Town Halls.",
            briefing = "They have built a second stronghold. Both Town Halls must fall.",
            player = P(110,300), enemy = P(850,110), barracks = P(760,130), aviary = P(850,215), enemy2 = P(840,490),
            gold = L(I(120,180,2000), I(120,430,2000), I(900,200,1500), I(900,400,1500), I(460,90,2000), I(460,510,2000)),
            forests = L(I(280,160,9,50), I(280,440,9,50), I(520,300,12,60), I(650,80,7,40), I(650,520,7,40), I(50,70,9,45), I(50,530,9,45)),
            roads = new[] { L(I(110,300), I(360,230), I(850,110)), L(I(110,300), I(360,370), I(840,490)) } },
        new HollowmereMap {
            name = "Heart of the Crimson Wood", size = "1 vs 2", desc = "The final fortress, deep in a blood-red forest.",
            briefing = "This is their heartland. End the war here.",
            groundHex = "5a5038", groundBlend = 0.55f, grassHex = "8a7050", leafTint = new Color(1.8f, 0.4f, 0.3f),
            player = P(110,490), enemy = P(850,110), barracks = P(750,100), aviary = P(850,230), enemy2 = P(560,110),
            gold = L(I(195,550,2000), I(55,400,2000), I(450,330,3000), I(920,190,2000), I(560,40,1500), I(830,500,2500)),
            forests = L(I(100,120,14,70), I(280,200,14,65), I(330,420,8,45), I(620,280,12,60), I(720,420,12,60), I(900,330,8,45), I(380,60,8,40), I(520,540,10,55)),
            roads = new[] { L(I(110,490), I(450,330), I(560,110)), L(I(450,330), I(850,110)) } },
    };
}