using UnityEngine;

/// <summary>Title screen, campaign, skirmish map select, pause menu and loading screen.</summary>
public partial class Hollowmere
{
    int mapIndex, picked, pendingMap = -1, builtMap = -1;
    bool campaign, loadDrawn;
    float menuY;

    static int Unlocked() { return PlayerPrefs.GetInt("hm_unlocked", 0); }

    void LoadMapWorld()
    {
        var map = HollowmereMap.All[mapIndex];
        HollowmereFoliage.LeafTint = map.leafTint;
        env.BuildWorld(map);
        builtMap = mapIndex;
    }

    void StartMatch(int index, bool isCampaign)
    {
        campaign = isCampaign;
        pendingMap = index; loadDrawn = false;
        ShowMenu("load"); // draw the loading screen before the slow terrain build
    }

    void FinishLoading()
    {
        mapIndex = pendingMap; pendingMap = -1;
        PlayerPrefs.SetInt("hm_map", mapIndex);
        if (builtMap != mapIndex) LoadMapWorld();
        InitGame(); CloseMenu();
    }

    void QuitGame()
    {
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    bool MenuButton(float x, string label, bool enabled = true)
    {
        bool old = GUI.enabled; GUI.enabled = enabled;
        bool hit = Btn(x, menuY, 250f, 42f, label);
        GUI.enabled = old; menuY += 52f;
        return hit;
    }

    void Heading(string s)
    {
        Txt(new Rect(0f, 30f, UW, 60f), s, sHuge, C("f5d77f"));
        GUI.DrawTexture(new Rect(UW * 0.5f - 180f, 92f, 360f, 3f), texGoldTrim);
    }

    void DrawMenuScreen()
    {
        float cx = UW * 0.5f;
        if (menuMode == "load")
        {
            var m = HollowmereMap.All[pendingMap >= 0 ? pendingMap : mapIndex];
            Fill(new Rect(0f, 0f, UW, UH), C("0b0d0a"));
            Heading(m.name.ToUpper());
            DrawPreview(new Rect(cx - 240f, 130f, 480f, 300f), m);
            Txt(new Rect(cx - 260f, 450f, 520f, 50f), m.briefing, sWrapC, C("e0dbc8"));
            Txt(new Rect(0f, UH - 90f, UW, 30f), "Loading...", sCtr, C("f5d77f"));
            if (Event.current.type == EventType.Repaint) loadDrawn = true;
            return;
        }

        bool title = menuMode == "main" || menuMode == "single" || menuMode == "credits";
        Fill(new Rect(0f, 0f, UW, UH), new Color(.02f, .03f, .025f, title ? .35f : .84f));

        if (menuMode == "pause")
        {
            Panel(new Rect(cx - 165f, UH * 0.5f - 190f, 330f, 370f));
            Txt(new Rect(0f, UH * 0.5f - 175f, UW, 40f), "GAME PAUSED", sCtr, C("f5d77f"));
            menuY = UH * 0.5f - 125f;
            if (MenuButton(cx - 125f, "Return to Game")) CloseMenu();
            if (MenuButton(cx - 125f, "Restart Mission")) StartGame();
            if (MenuButton(cx - 125f, "Options")) showSettings = true;
            if (MenuButton(cx - 125f, "Quit to Main Menu")) ShowMenu("main");
            if (MenuButton(cx - 125f, "Exit Game")) QuitGame();
            return;
        }

        if (title)
        {
            Txt(new Rect(0f, UH * 0.12f, UW - 320f, 90f), "HOLLOWMERE", sBig, C("f5d77f"));
            Txt(new Rect(0f, UH * 0.12f + 90f, UW - 320f, 30f), "THE CRIMSON WAR", sCtr, C("e0dbc8"));
            // stone slab hanging on chains, right side
            var slab = new Rect(UW - 310f, UH * 0.5f - 180f, 290f, 320f);
            for (float y = 0f; y < slab.y; y += 14f)
                foreach (float x in new[] { slab.x + 40f, slab.xMax - 48f })
                    Frame(new Rect(x, y, 8f, 18f), C("8a8578"), 2f);
            Panel(slab);
            float bx = slab.x + 20f; menuY = slab.y + 24f;
            if (menuMode == "main")
            {
                if (MenuButton(bx, "Single Player")) menuMode = "single";
                if (MenuButton(bx, "Options")) showSettings = true;
                if (MenuButton(bx, "Credits")) menuMode = "credits";
                if (MenuButton(bx, "Quit")) QuitGame();
            }
            else if (menuMode == "single")
            {
                if (MenuButton(bx, "Campaign")) { menuMode = "campaign"; picked = Mathf.Min(Unlocked(), HollowmereMap.All.Length - 1); }
                if (MenuButton(bx, "Skirmish")) { menuMode = "skirmish"; picked = mapIndex; }
                if (MenuButton(bx, "Back")) menuMode = "main";
            }
            else
            {
                Txt(new Rect(bx, menuY, 250f, 150f), "Hollowmere\n\nA real-time strategy game of the Human and Crimson Alliances.", sWrapC, C("e0dbc8"));
                menuY += 200f;
                if (MenuButton(bx, "Back")) menuMode = "main";
            }
            return;
        }

        bool isCampaign = menuMode == "campaign";
        Heading(isCampaign ? "CAMPAIGN" : "SKIRMISH");
        var list = new Rect(cx - 450f, 120f, 330f, 420f); Panel(list);
        for (int i = 0; i < HollowmereMap.All.Length; i++)
        {
            var m = HollowmereMap.All[i];
            bool open = !isCampaign || i <= Unlocked();
            string label = isCampaign ? (i + 1) + ". " + (open ? m.name : "Locked") : m.name + "  (" + m.size + ")";
            var r = new Rect(list.x + 12f, list.y + 14f + i * 50f, list.width - 24f, 42f);
            bool old = GUI.enabled; GUI.enabled = open;
            if (GUI.Toggle(r, picked == i, label, sBtn) && picked != i) { picked = i; Sfx("click", -6f); }
            GUI.enabled = old;
        }

        var info = new Rect(cx - 105f, 120f, 555f, 420f); Panel(info);
        var sel0 = HollowmereMap.All[picked];
        DrawPreview(new Rect(info.x + 37f, info.y + 14f, 480f, 300f), sel0);
        Txt(new Rect(info.x + 20f, info.y + 322f, info.width - 40f, 24f), sel0.name, sTitle, C("f5d77f"));
        Txt(new Rect(info.x + 20f, info.y + 348f, info.width - 40f, 60f), isCampaign ? sel0.briefing : sel0.desc, sWrap, C("e0dbc8"));

        Txt(new Rect(cx - 450f, 556f, 100f, 28f), "Difficulty", sLbl, C("e8e3d2"));
        int d = GUI.Toolbar(new Rect(cx - 370f, 554f, 250f, 32f), diff, new[] { "Easy", "Normal", "Hard" }, sBtn);
        if (d != diff) { diff = d; SaveSettings(); }
        if (Btn(cx + 130f, 552f, 150f, 40f, "Back")) menuMode = "single";
        if (Btn(cx + 295f, 552f, 155f, 40f, "Start Game")) StartMatch(picked, isCampaign);
    }

    // Small top-down map: trees dark green, gold yellow, your base blue, enemy bases red.
    void DrawPreview(Rect r, HollowmereMap m)
    {
        Inset(r);
        float k = r.width / W;
        Color ground = Color.Lerp(C("43602c"), C(m.groundHex), m.groundBlend);
        Fill(new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f), ground);
        foreach (var line in m.roads)
            for (int i = 0; i + 1 < line.Length; i++)
            {
                Vector2 a = V(line[i][0], line[i][1]), b = V(line[i + 1][0], line[i + 1][1]);
                for (float t = 0f; t <= 1f; t += 0.02f)
                {
                    Vector2 p = Vector2.Lerp(a, b, t);
                    Dot(r.x + p.x * k, r.y + p.y * k, 4f, C("8a6a42"));
                }
            }
        Color leaf = C("1f4a1f") * m.leafTint; leaf.a = 1f;
        foreach (var f in m.forests)
            for (int i = 0; i < f[2]; i++)
            {
                float a = i * 2.4f, d = f[3] * Mathf.Sqrt((i + 0.5f) / f[2]);
                Dot(r.x + (f[0] + Mathf.Cos(a) * d) * k, r.y + (f[1] + Mathf.Sin(a) * d) * k, 5f, leaf);
            }
        foreach (var g in m.gold) { Dot(r.x + g[0] * k, r.y + g[1] * k, 7f, C("5a4008")); Dot(r.x + g[0] * k, r.y + g[1] * k, 5f, C("ffd24a")); }
        BaseMark(r, m.player * k, 0);
        BaseMark(r, m.enemy * k, 1);
        if (m.enemy2.HasValue) BaseMark(r, m.enemy2.Value * k, 1);
    }

    void BaseMark(Rect r, Vector2 p, int team)
    {
        var box = new Rect(r.x + p.x - 9f, r.y + p.y - 9f, 18f, 18f);
        Fill(box, TeamCol(team));
        Frame(box, Color.white, 2f);
    }
}