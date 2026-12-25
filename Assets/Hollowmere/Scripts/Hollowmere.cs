using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public partial class Hollowmere : MonoBehaviour
{
    public HollowmereTheme theme;
    [Tooltip("Narrow-lens camera at 45 degrees yaw. Untick for the original view.")]
    public bool isometric = true;
    [Tooltip("Screenshot setup: you start with a barracks and two extra squads. Changes game balance.")]
    public bool showcaseStart = false;
    float CamYaw { get { return isometric ? 45f : 0f; } }

    const float W = 960f, MAP_H = 600f, BASE_W = 960f, BASE_H = 740f, HUD_H = 154f, TOP_H = 28f, TAU = Mathf.PI * 2f;
    const int FOOD_BASE = 10, FOOD_MAX = 80;
    const float WORLD_SCALE = 0.1f;
    const int SR = 22050;

    class UD { public int hp, dmg, cd, g, w, tt; public float sp, rng, r, splash, bm; public string kind; public bool air, aa; }
    static UD U(int hp, float sp, int dmg, float rng, int cd, float r, int g, int w, int tt, string kind, float splash = 0f, float bm = 1f, bool air = false, bool aa = false)
    { return new UD { hp = hp, sp = sp, dmg = dmg, rng = rng, cd = cd, r = r, g = g, w = w, tt = tt, kind = kind, splash = splash, bm = bm, air = air, aa = aa }; }

    static readonly Dictionary<string, UD> T = new Dictionary<string, UD> {
        {"peasant", U(40, 1.2f, 3, 4, 50, 6, 50, 0, 150, "melee")},
        {"footman", U(105, 1.05f, 10, 4, 40, 8, 60, 20, 220, "melee")},
        {"rifleman", U(60, 1.1f, 8, 115, 52, 7, 55, 40, 220, "bullet", aa: true)},
        {"sorceress", U(45, 1.0f, 16, 130, 90, 7, 90, 60, 300, "orb", 28f, 0.5f, aa: true)},
        {"priest", U(50, 1.1f, 0, 0, 45, 7, 70, 40, 260, "heal")},
        {"mortar", U(130, 0.55f, 36, 230, 155, 13, 120, 100, 420, "shell", 36f, 3f)},
        {"gryphon", U(95, 2.0f, 13, 85, 42, 9, 105, 45, 270, "hammer", 14f, 1f, air: true, aa: true)},
        {"dragonhawk", U(195, 1.35f, 17, 105, 65, 20, 195, 105, 440, "fire", 28f, 1f, true, true)},
        {"hero", U(260, 1.15f, 18, 6, 40, 9, 150, 50, 600, "melee")},
        // blacksmith research: only gold, lumber and time are used
        {"weapons", U(1, 0f, 0, 0, 0, 0, 100, 60, 600, "research")},
        {"armor", U(1, 0f, 0, 0, 0, 0, 100, 80, 600, "research")},
    };
    static readonly Dictionary<string, string> NAMES = new Dictionary<string, string> {
        {"peasant","Peasant"},{"footman","Footman"},{"rifleman","Rifleman"},{"sorceress","Sorceress"},{"priest","Priest"},{"mortar","Mortar Team"},
        {"gryphon","Gryphon Rider"},{"dragonhawk","Dragon"},{"townhall","Town Hall"},{"barracks","Barracks"},{"aviary","Gryphon Aviary"},
        {"farm","Farm"},{"lumbermill","Lumber Mill"},{"tower","Guard Tower"},{"smithy","Blacksmith"},{"chapel","Chapel"},{"weapons","Weapons"},{"armor","Armor"},{"hero","Champion"} };
    static readonly Dictionary<string, string[]> TRAINS = new Dictionary<string, string[]> {
        {"townhall", new[]{"peasant","hero"}}, {"barracks", new[]{"footman","rifleman","sorceress","priest","mortar"}}, {"aviary", new[]{"gryphon","dragonhawk"}},
        {"smithy", new[]{"weapons","armor"}}, {"farm", new string[0]}, {"lumbermill", new string[0]}, {"tower", new string[0]}, {"chapel", new string[0]} };
    static readonly string[] TRAINABLE = { "peasant", "footman", "rifleman", "sorceress", "priest", "mortar", "gryphon", "dragonhawk", "hero" };
    static readonly Dictionary<string, int> GAP = new Dictionary<string, int> { {"click",30},{"hit",70},{"rifle",60},{"orb",80},{"launch",150},{"fire",150},{"hammer",70},{"boom",60},{"die",90},{"heal",120},{"chop",90},{"mine",90},{"coin",80},{"select",60},{"order",60} };

    static readonly Dictionary<string, int> FOOD = new Dictionary<string, int> {
        {"peasant",1},{"footman",2},{"rifleman",2},{"sorceress",2},{"priest",2},{"mortar",3},{"gryphon",3},{"dragonhawk",4},{"weapons",0},{"armor",0},{"hero",4} };
    static readonly Dictionary<string, string> DESC = new Dictionary<string, string> {
        {"peasant","Gathers gold and lumber. Right-click a mine or tree."},
        {"footman","Armored frontline infantry."},
        {"rifleman","Long-range marksman. Can shoot air units."},
        {"sorceress","Arcane orbs with splash damage. Can hit air units."},
        {"hero","Your hero. Gains levels in battle and casts spells. One at a time."},
        {"priest","Heals wounded allies nearby."},
        {"mortar","Siege artillery, devastating against buildings. Ground targets only."},
        {"gryphon","Fast flyer that hurls the Storm Hammer."},
        {"dragonhawk","Colossal winged beast that breathes fire."},
        {"barracks","Trains ground troops and support units. Adds food."},
        {"aviary","Trains Gryphon Riders and Dragons. Adds food."},
        {"townhall","Heart of your base. Trains Peasants and receives resources."},
        {"farm","Provides food for your army."},{"lumbermill","Lumber drop-off. Peasants carry more lumber."},
        {"tower","Automatically shoots enemies in range."},{"smithy","Researches weapon and armor upgrades."},{"chapel","Heals your units nearby."},
        {"weapons","+2 damage for all your units. Three levels."},{"armor","+1 armor for all your units. Three levels."} };

    class Order { public string k, m; public Vector2 pos, from; public E t; public N n; }
    class E
    {
        public bool isu, air; public string type = "", ct = ""; public int team, cd, carry, gt, p;
        public Vector2 pos, prevPos; public float hp, mhp, r, yaw = 45f;
        public Order o; public Vector2? am; public List<string> q = new List<string>();
        public bool hold, cancelled; public Vector2? rally; public N rallyNode; public int build;
        public bool autoWork; public int idleT, stuckT, workers; public float buildAcc; public string lastRes = "gold";
        public int kills, rank; public E lastHitBy; public int fireT;
        public List<Vector2> path; public int pathI, pathVer, pathFrame, still; public Vector2 pathGoal; public bool moving;
        public int stun; public float mana; public Vector2 home; public Order resume; public readonly List<Order> next = new List<Order>();
        public GameObject go; public HollowmereView view;
    }
    class N { public string type; public Vector2 pos; public int amt; public float r; public GameObject go; }
    class Fx
    {
        public bool proj, ring, hasCol; public string kind; public Vector2 a, b; public E t;
        public int l, m, team; public float arc, dmg, sp, bm, big; public Vector3? from; public Color col; public E src;
        public GameObject go;
    }

    readonly List<E> units = new List<E>(), blds = new List<E>(), sel = new List<E>();
    readonly List<N> nodes = new List<N>();
    readonly List<Fx> fx = new List<Fx>();
    readonly Dictionary<Collider, E> colliderToEntity = new Dictionary<Collider, E>();
    readonly Dictionary<Collider, N> colliderToNode = new Dictionary<Collider, N>();
    Transform worldRoot;
    HollowmereEnvironment env;

    int gold, wood, frame, msgT, enG, enW;
    float acc, simSpeed = 1f;
    string mode = "", buildType = "barracks", status = "", endText = "";
    bool over, god, frozen, aiOn = true, dragOn, inMenu = true, showSettings, console, focusCon;
    string menuMode = "main", conText = "";
    Vector2 dragA, dragB, mouseMap = new Vector2(480, 300);
    readonly List<string> log = new List<string>(), hist = new List<string>();
    int histI; float lastToggle;

    GameObject ghostObj; Renderer[] ghostRenderers; string ghostCurrentType = "";
    Material runtimeGhostValid, runtimeGhostInvalid;
    Camera rtsCam;
    Vector3 camFocus = new Vector3(22f, 0f, 16f);
    float camZoom = 26f, camZoomT = 26f;

    int diff = 1, hbMode; float gameSpeed = 1f, masterVol = 0.8f, sfxVol = 1f, musicVol = 0.5f; bool fullscreen, consoleOk = true, muteAll, edgeScroll = true;
    float scale = 1f, UW = 960f, UH = 740f; Vector2 vmouse;
    GUIStyle sLbl, sBtn, sBig, sCon, sNone, sTitle, sSmall, sWrap, sWrapC, sCtr, sHot, sBar, sHuge, sRes, sFloat;
    Texture2D texStone, texDark, texDot, texBtn, texBtnHi, texBtnDn, texBtnOn, texGoldTrim;
    readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();
    Camera portCam; RenderTexture portRT; Light portLight;
    int kills, losses, alertT, alertCd, idleI, lastGroupI = -1;
    Vector2 alertPos; float lastGroupT, lastClickT; string lastClickType = ""; bool miniDrag;
    readonly List<E>[] groups = new List<E>[10];
    struct FloatT { public Vector2 pos; public string s; public Color col; public float t0; }
    struct Ping { public Vector2 pos; public int kind; public float t0; }
    readonly List<Ping> pings = new List<Ping>();
    float shakeAmt;
    class Corpse { public GameObject go; public bool air, bld, landed; public float age, vy; public Vector3 spin; public Quaternion rot0; public float y0; }
    readonly List<Corpse> corpses = new List<Corpse>();
    const int MAX_RANK = 3, KILLS_PER_RANK = 3;
    const float RANK_DMG = 0.15f, RANK_HP = 0.12f;
    readonly List<FloatT> floats = new List<FloatT>();

    readonly Dictionary<string, AudioClip> snd = new Dictionary<string, AudioClip>();
    readonly Dictionary<string, float> lastSnd = new Dictionary<string, float>();
    AudioSource[] pool; int poolI; AudioSource music;

    static readonly Dictionary<string, Color> cache = new Dictionary<string, Color>();
    static Color C(string hex, float a = 1f) { Color c; if (!cache.TryGetValue(hex, out c)) { ColorUtility.TryParseHtmlString("#" + hex, out c); cache[hex] = c; } c.a = a; return c; }
    static Vector2 V(float x, float y) { return new Vector2(x, y); }
    static float Rnd(float a, float b) { return UnityEngine.Random.Range(a, b); }
    static float Nz() { return UnityEngine.Random.value * 2f - 1f; }

    static Vector3 ToWorld(Vector2 p, float y = 0f)
    {
        return new Vector3(p.x * WORLD_SCALE, y, (MAP_H - p.y) * WORLD_SCALE);
    }
    static Vector2 FromWorld(Vector3 w)
    {
        return new Vector2(w.x / WORLD_SCALE, MAP_H - (w.z / WORLD_SCALE));
    }
    float AirHeight(E u) { return u.type == "dragonhawk" ? 4.8f : (u.air ? 2.55f : 0f); }

    Vector2 GetMouseScreenPos()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
        return Input.mousePosition;
#endif
    }

    void Awake()
    {
        if (theme == null) theme = Resources.Load<HollowmereTheme>("HollowmereTheme");
        worldRoot = new GameObject("HollowmereWorld").transform;
        worldRoot.SetParent(transform);

        env = gameObject.AddComponent<HollowmereEnvironment>();
        mapIndex = Mathf.Clamp(PlayerPrefs.GetInt("hm_map", 0), 0, HollowmereMap.All.Length - 1);
        LoadMapWorld();

        runtimeGhostValid = HollowmereModelFactory.CreateGhostMaterial(true);
        runtimeGhostInvalid = HollowmereModelFactory.CreateGhostMaterial(false);

        rtsCam = Camera.main;
        if (rtsCam == null)
        {
            var cg = new GameObject("RTS_Camera");
            rtsCam = cg.AddComponent<Camera>();
            rtsCam.tag = "MainCamera";
            cg.AddComponent<AudioListener>();
        }
        rtsCam.clearFlags = CameraClearFlags.SolidColor;
        rtsCam.backgroundColor = C("18241c");
        rtsCam.fieldOfView = isometric ? 18f : 42f;
        rtsCam.farClipPlane = 400f;

        LoadSettings();
        pool = new AudioSource[14];
        for (int i = 0; i < pool.Length; i++) { pool[i] = gameObject.AddComponent<AudioSource>(); pool[i].playOnAwake = false; }
        music = gameObject.AddComponent<AudioSource>(); music.loop = true; music.playOnAwake = false;

        InitGame();
        ApplySettings();
        ShowMenu("main");
        Log("<b>Dev console</b>. Type <i>help</i> for commands.");
    }

    System.Collections.IEnumerator Start() { yield return null; SynthAll(); StartMusic(); }

    void Update()
    {
        if (pendingMap >= 0 && loadDrawn) FinishLoading();
        UpdateCamera();
        UpdateMouseMap();
        UpdateBuildGhost();

        acc += Mathf.Min(Time.unscaledDeltaTime, 0.1f) * simSpeed;
        while (acc >= 1f / 60f) { acc -= 1f / 60f; Step(); }

        SyncVisuals();
        UpdateCorpses();
        UpdatePortrait();
        floats.RemoveAll(f => Time.unscaledTime - f.t0 > 1.3f);
        pings.RemoveAll(pg => Time.unscaledTime - pg.t0 > 0.9f);
        UpdateMusic();
    }

    void UpdateCamera()
    {
        if (rtsCam == null) return;
        if (!inMenu && !(console && GUI.GetNameOfFocusedControl() == "con"))
        {
            float panSpeed = camZoom * 1.15f * Time.unscaledDeltaTime;
            Vector3 move = Vector3.zero;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var ms = Mouse.current;
            if (kb != null)
            {
                if (kb.upArrowKey.isPressed || kb.iKey.isPressed) move.z += 1f;
                if (kb.downArrowKey.isPressed || kb.kKey.isPressed) move.z -= 1f;
                if (kb.leftArrowKey.isPressed || kb.jKey.isPressed) move.x -= 1f;
                if (kb.rightArrowKey.isPressed || kb.lKey.isPressed) move.x += 1f;
            }
            camFocus += Quaternion.Euler(0f, CamYaw, 0f) * move.normalized * panSpeed;

            if (ms != null)
            {
                if (ms.middleButton.isPressed)
                {
                    Vector2 d = ms.delta.ReadValue();
                    camFocus -= Quaternion.Euler(0f, CamYaw, 0f) * new Vector3(d.x, 0f, d.y) * camZoom * 0.004f;
                }
                float scroll = ms.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                    camZoomT = Mathf.Clamp(camZoomT - Mathf.Sign(scroll) * 2.2f, 10f, 48f);
            }

            if (kb != null && kb.spaceKey.wasPressedThisFrame)
            {
                var baseBld = blds.Find(b => b.team == 0 && b.type == "townhall");
                if (baseBld != null) camFocus = ToWorld(baseBld.pos);
            }
#else
            if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.I)) move.z += 1f;
            if (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.K)) move.z -= 1f;
            if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.J)) move.x -= 1f;
            if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.L)) move.x += 1f;
            camFocus += Quaternion.Euler(0f, CamYaw, 0f) * move.normalized * panSpeed;

            if (Input.GetMouseButton(2))
            {
                camFocus -= Quaternion.Euler(0f, CamYaw, 0f) * new Vector3(Input.GetAxis("Mouse X"), 0f, Input.GetAxis("Mouse Y")) * camZoom * 0.06f;
            }

            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f)
                camZoomT = Mathf.Clamp(camZoomT - scroll * 2.2f, 10f, 48f);

            if (Input.GetKeyDown(KeyCode.Space))
            {
                var baseBld = blds.Find(b => b.team == 0 && b.type == "townhall");
                if (baseBld != null) camFocus = ToWorld(baseBld.pos);
            }
#endif
        }

        // title screen: drift slowly over the battlefield
        if (inMenu && menuMode != "pause")
        {
            float t = Time.unscaledTime * 0.07f;
            camFocus = Vector3.Lerp(camFocus, new Vector3(48f + Mathf.Sin(t) * 30f, 0f, 30f + Mathf.Sin(t * 1.7f) * 14f), 0.02f);
        }
        camZoom = Mathf.Lerp(camZoom, camZoomT, 0.2f);
        if (edgeScroll && !inMenu && Application.isFocused)
        {
            Vector2 mp = GetMouseScreenPos(); Vector3 em = Vector3.zero; const float EB = 3f;
            if (mp.x >= 0f && mp.x < Screen.width && mp.y >= 0f && mp.y < Screen.height)
            {
                if (mp.x <= EB) em.x -= 1f; else if (mp.x >= Screen.width - EB) em.x += 1f;
                if (mp.y <= EB) em.z -= 1f; else if (mp.y >= Screen.height - EB) em.z += 1f;
            }
            camFocus += Quaternion.Euler(0f, CamYaw, 0f) * em.normalized * camZoom * 1.15f * Time.unscaledDeltaTime;
        }
        camFocus.x = Mathf.Clamp(camFocus.x, 4f, W * WORLD_SCALE - 4f);
        camFocus.z = Mathf.Clamp(camFocus.z, 2f, MAP_H * WORLD_SCALE - 2f);

        Quaternion tilt = Quaternion.Euler(isometric ? 42f : 52f, CamYaw, 0f);
        // pull back to keep the same framing when the lens is narrowed
        float dist = camZoom * Mathf.Tan(21f * Mathf.Deg2Rad) / Mathf.Tan(rtsCam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        Vector3 offset = tilt * new Vector3(0f, 0f, -dist);
        RenderSettings.fogStartDistance = dist + 8f;
        RenderSettings.fogEndDistance = dist + 75f;
        Vector3 shake = Vector3.zero;
        if (shakeAmt > 0.001f)
        {
            shake = new Vector3(Nz(), Nz(), Nz()) * shakeAmt;
            shakeAmt = Mathf.MoveTowards(shakeAmt, 0f, Time.unscaledDeltaTime * 1.6f);
        }
        rtsCam.transform.position = camFocus + offset + shake;
        rtsCam.transform.rotation = tilt;
    }

    void UpdateMouseMap()
    {
        if (rtsCam == null) return;
        Ray ray = rtsCam.ScreenPointToRay(GetMouseScreenPos());
        Plane ground = new Plane(Vector3.up, Vector3.zero);
        float enter;
        if (ground.Raycast(ray, out enter))
        {
            Vector2 p = FromWorld(ray.GetPoint(enter));
            mouseMap = new Vector2(Mathf.Clamp(p.x, 0f, W), Mathf.Clamp(p.y, 0f, MAP_H));
        }
    }

    GameObject InstantiateVisual(string key, Vector3 pos, Quaternion rot)
    {
        // new buildings have no prefab; the theme would hand back the factory's default footman
        GameObject prefab = theme != null && !IsNewBuilding(key) ? theme.GetPrefab(key) : null;
        GameObject built;
        if (prefab != null)
        {
            built = Instantiate(prefab, pos, rot, worldRoot);
            built.SetActive(true); // runtime templates are stored inactive
        }
        else if (IsNewBuilding(key)) built = NewBuildingShell(key, pos, rot);
        else
        {
            built = HollowmereModelFactory.Build(key);
            built.transform.SetParent(worldRoot, false);
            built.transform.position = pos;
            built.transform.rotation = rot;
        }
        HollowmereUpgrade.Apply(built, key);
        return built;
    }

    void UpdateBuildGhost()
    {
        bool show = mode == "build" && !inMenu;
        if (!show)
        {
            if (ghostObj != null) ghostObj.SetActive(false);
            return;
        }
        if (ghostObj == null || ghostCurrentType != buildType)
        {
            if (ghostObj != null) Destroy(ghostObj);
            ghostCurrentType = buildType;
            ghostObj = InstantiateVisual(buildType, ToWorld(mouseMap, 0.05f), Quaternion.identity);
            foreach (var col in ghostObj.GetComponentsInChildren<Collider>()) col.enabled = false;
            var view = ghostObj.GetComponent<HollowmereView>();
            if (view != null) { view.SetSelected(false); view.UpdateBars(false, 1f, false, 0f); }
            ghostRenderers = ghostObj.GetComponentsInChildren<Renderer>();
        }
        if (ghostObj != null)
        {
            ghostObj.SetActive(true);
            ghostObj.transform.position = ToWorld(mouseMap, 0.05f);
            Material mat = OkSpot(mouseMap, buildType)
                ? (theme != null && theme.ghostValidMat != null ? theme.ghostValidMat : runtimeGhostValid)
                : (theme != null && theme.ghostInvalidMat != null ? theme.ghostInvalidMat : runtimeGhostInvalid);
            if (mat != null && ghostRenderers != null)
            {
                for (int i = 0; i < ghostRenderers.Length; i++)
                    if (ghostRenderers[i] != null) ghostRenderers[i].sharedMaterial = mat;
            }
        }
    }

    void LoadSettings()
    {
        diff = Mathf.Clamp(PlayerPrefs.GetInt("hm_diff", 1), 0, 2); gameSpeed = Mathf.Clamp(PlayerPrefs.GetFloat("hm_speed", 1f), 0.5f, 2f);
        hbMode = Mathf.Clamp(PlayerPrefs.GetInt("hm_hb", 0), 0, 2); fullscreen = PlayerPrefs.GetInt("hm_fs", 0) == 1;
        consoleOk = PlayerPrefs.GetInt("hm_con", 1) == 1; edgeScroll = PlayerPrefs.GetInt("hm_edge", 1) == 1; masterVol = PlayerPrefs.GetFloat("hm_master", 0.8f);
        sfxVol = PlayerPrefs.GetFloat("hm_sfx", 1f); musicVol = PlayerPrefs.GetFloat("hm_music", 0.5f); muteAll = PlayerPrefs.GetInt("hm_mute", 0) == 1;
    }
    void SaveSettings()
    {
        PlayerPrefs.SetInt("hm_diff", diff); PlayerPrefs.SetFloat("hm_speed", gameSpeed); PlayerPrefs.SetInt("hm_hb", hbMode);
        PlayerPrefs.SetInt("hm_fs", fullscreen ? 1 : 0); PlayerPrefs.SetInt("hm_con", consoleOk ? 1 : 0); PlayerPrefs.SetInt("hm_edge", edgeScroll ? 1 : 0); PlayerPrefs.SetFloat("hm_master", masterVol);
        PlayerPrefs.SetFloat("hm_sfx", sfxVol); PlayerPrefs.SetFloat("hm_music", musicVol); PlayerPrefs.SetInt("hm_mute", muteAll ? 1 : 0); PlayerPrefs.Save();
    }
    void ApplySettings()
    {
        if (Screen.fullScreen != fullscreen) Screen.fullScreen = fullscreen;
        if (!inMenu) simSpeed = gameSpeed;
        if (!consoleOk && console) ToggleConsole();
    }

    void RegisterColliders(GameObject go, E e)
    {
        foreach (var c in go.GetComponentsInChildren<Collider>()) colliderToEntity[c] = e;
    }
    void RegisterNodeColliders(GameObject go, N n)
    {
        foreach (var c in go.GetComponentsInChildren<Collider>()) colliderToNode[c] = n;
    }
    void UnregisterColliders(GameObject go)
    {
        if (go == null) return;
        foreach (var c in go.GetComponentsInChildren<Collider>())
        {
            colliderToEntity.Remove(c);
            colliderToNode.Remove(c);
        }
    }

    E MkU(string type, Vector2 p, int team)
    {
        var d = T[type];
        var u = new E { isu = true, type = type, pos = p, prevPos = p, team = team, hp = d.hp, mhp = d.hp, r = d.r, air = d.air, yaw = team == 0 ? 45f : 225f };
        string look = team != 2 ? type : type == "rifleman" ? "banditarcher" : "bandit";
        u.go = InstantiateVisual(look, ToWorld(p, AirHeight(u)), Quaternion.Euler(0f, u.yaw, 0f));
        if (type == "hero") { u.go.transform.localScale = Vector3.one * 1.3f; u.mhp = u.hp = HeroMaxHp(team); u.mana = 100f; }
        u.view = u.go.GetComponent<HollowmereView>();
        if (u.view == null) u.view = u.go.AddComponent<HollowmereView>();
        u.view.unitType = look == "banditarcher" ? "rifleman" : look;
        u.view.isBuilding = false;
        u.view.isFlying = d.air;
        u.view.SetTeamColor(TeamCol(team));
        u.view.SetSelected(false);
        RegisterColliders(u.go, u);
        units.Add(u);
        return u;
    }

    E MkB(string type, Vector2 p, int team)
    {
        var d = BLD[type];
        var b = new E { type = type, pos = p, prevPos = p, team = team, hp = d.hp, mhp = d.hp, r = d.r };
        b.go = InstantiateVisual(type, ToWorld(p, 0f), Quaternion.identity);
        b.view = b.go.GetComponent<HollowmereView>();
        if (b.view == null) b.view = b.go.AddComponent<HollowmereView>();
        b.view.unitType = type;
        b.view.isBuilding = true;
        b.view.SetTeamColor(TeamCol(team));
        b.view.SetSelected(false);
        b.fireT = UnityEngine.Random.Range(0, 12);
        RegisterColliders(b.go, b);
        blds.Add(b);
        gridDirty = true;
        return b;
    }

    void AddNode(string type, Vector2 p, int amt, float r)
    {
        var n = new N { type = type, pos = p, amt = amt, r = r };
        float rotY = type == "tree" ? Rnd(0f, 360f) : 0f;
        n.go = InstantiateVisual(type, ToWorld(p, 0f), Quaternion.Euler(0f, rotY, 0f));
        if (type == "tree") n.go.transform.localScale = Vector3.one * Rnd(0.85f, 1.2f);
        RegisterNodeColliders(n.go, n);
        nodes.Add(n);
        gridDirty = true;
    }

    void Cluster(float cx, float cy, int n, float sp)
    {
        for (int i = 0; i < n; i++)
        {
            var p = V(cx + Rnd(-sp, sp), cy + Rnd(-sp, sp));
            if (p.x < 10 || p.x > W - 10 || p.y < 10 || p.y > MAP_H - 10) continue;
            bool clear = true;
            foreach (var b in blds) if (Vector2.Distance(b.pos, p) < b.r + 30) clear = false;
            foreach (var m in nodes) if (Vector2.Distance(m.pos, p) < m.r + 14) clear = false;
            if (clear) AddNode("tree", p, 100, 9f);
        }
    }

    void InitGame()
    {
        foreach (var u in units) if (u.go != null) Destroy(u.go);
        foreach (var b in blds) if (b.go != null) Destroy(b.go);
        foreach (var n in nodes) if (n.go != null) Destroy(n.go);
        foreach (var f in fx) if (f.go != null) Destroy(f.go);
        units.Clear(); blds.Clear(); nodes.Clear(); fx.Clear(); sel.Clear();
        colliderToEntity.Clear(); colliderToNode.Clear();
        shakeAmt = 0f; buildMenu = false;
        System.Array.Clear(weaponLevel, 0, 3); System.Array.Clear(armorLevel, 0, 3);
        foreach (var c in corpses) if (c.go != null) Destroy(c.go);
        corpses.Clear();

        gold = new[] { 300, 200, 150 }[diff]; wood = new[] { 180, 120, 80 }[diff]; 
        mode = ""; over = false; frame = 0; 
        kills = 0; losses = 0; alertT = 0; alertCd = 0; floats.Clear(); pings.Clear(); lastClickType = "";
        for (int gi = 0; gi < groups.Length; gi++) groups[gi] = null;

        var map = HollowmereMap.All[mapIndex];
        Vector2 home = map.player;
        float sx = home.x < W * 0.5f ? 1f : -1f, sy = home.y >= MAP_H * 0.5f ? 1f : -1f; // mirrors start layouts
        MkB("townhall", home, 0); MkB("townhall", map.enemy, 1); MkB("barracks", map.barracks, 1); MkB("aviary", map.aviary, 1);
        if (map.enemy2.HasValue)
        {
            Vector2 o = map.enemy2.Value;
            MkB("townhall", o, 1); MkB("barracks", o + V(-95, o.y > MAP_H * 0.5f ? -10 : 40), 1);
        }
        Vector2 front = (V(W * 0.5f, MAP_H * 0.5f) - map.barracks).normalized * 55f;
        for (int i = 0; i < 3; i++)
        {
            MkU("peasant", home + V((40 + i * 14) * sx, 45 * sy), 0);
            MkU("footman", map.barracks + front + V((i - 1) * 18, 0), 1);
        }
        foreach (var h in blds.FindAll(b => b.team == 1 && b.type == "townhall"))
            for (int i = 0; i < (h.pos == map.enemy ? 5 : 3); i++) MkU("peasant", h.pos + V(-28 + i * 14, 48), 1);
        AiReset();
        System.Array.Clear(heroXp, 0, heroXp.Length);
        foreach (var g in map.gold) AddNode("gold", V(g[0], g[1]), g[2], 16f);
        foreach (var c in map.forests) Cluster(c[0], c[1], c[2], c[3]);
        SpawnCreeps();

        if (showcaseStart)
        {
            MkB("barracks", home + V(105 * sx, -50 * sy), 0);
            for (int i = 0; i < 4; i++) { MkU("footman", home + V((125 + i * 16) * sx, (20 + i * 5) * sy), 0); MkU("rifleman", home + V((115 + i * 16) * sx, (38 + i * 5) * sy), 0); }
            for (int i = 0; i < 4; i++) MkU("rifleman", map.barracks + front + V(i * 16 - 24, 20), 1);
        }

        camFocus = ToWorld(home + V(50 * sx, -20 * sy));
        Say("");
    }

    void Say(string m)
    {
        status = m; msgT = m != "" ? 150 : 0;
        if (m.StartsWith("Not enough") || m.StartsWith("Army limit") || m.StartsWith("Queue") || m.StartsWith("Cannot") || m.Contains(" costs ")) Sfx("error", -4f);
    }
    void Log(string s) { log.Add(s); if (log.Count > 200) log.RemoveAt(0); }

    void FaceToward(E u, Vector2 target)
    {
        Vector2 delta = target - u.pos;
        if (delta.sqrMagnitude > 0.01f)
            u.yaw = Mathf.Atan2(delta.x, -delta.y) * Mathf.Rad2Deg;
    }

    E Near(E u, float range)
    {
        E best = null; float bs = 1e9f; bool aa = u.type == "tower" || T[u.type].aa;
        foreach (var x in units) Consider(u, x, range, aa, 0f, ref best, ref bs);
        foreach (var x in blds) Consider(u, x, range, aa, 60f, ref best, ref bs);
        return best;
    }
    // prefers targets this unit counters, and fighters over buildings
    void Consider(E u, E x, float range, bool aa, float penalty, ref E best, ref float bs)
    {
        if (!Hostile(u, x) || x.hp <= 0 || (x.air && !aa)) return;
        float d = Vector2.Distance(u.pos, x.pos) - x.r;
        if (d >= range) return;
        float score = d + penalty + (x.isu && x.type == "peasant" ? 30f : 0f) - (Mult(u, x) - 1f) * 45f;
        if (score < bs) { bs = score; best = x; }
    }
    N NearNode(E u, string type)
    {
        N best = null; float bd = 700f;
        foreach (var n in nodes) if (n.type == type && n.amt > 0 && Vector2.Distance(u.pos, n.pos) < bd && Accessible(n)) { bd = Vector2.Distance(u.pos, n.pos); best = n; }
        return best;
    }

    Vector2 GatherSlot(E u, N n)
    {
        float ang = (u.GetHashCode() & 1023) * (TAU / 1024f);
        float dist = n.r + u.r * 0.65f;
        Vector2 p = n.pos + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist;
        return new Vector2(Mathf.Clamp(p.x, 12f, W - 12f), Mathf.Clamp(p.y, 12f, MAP_H - 12f));
    }

    bool IsWorkingPeasant(E u)
    {
        if (u.type == "peasant" && u.o != null && u.o.k == "build") return u.o.m == "work";
        if (u.type != "peasant" || u.o == null || u.o.k != "gather") return false;
        if (u.o.m == "ret")
        {
            var c = DropOff(u);
            return c != null && Vector2.Distance(u.pos, c.pos) <= c.r + u.r + 18f;
        }
        return u.o.n != null && u.o.n.amt > 0 && Vector2.Distance(u.pos, u.o.n.pos) <= u.o.n.r + u.r + 18f;
    }

    float UnitPushWeight(E u)
    {
        if (IsWorkingPeasant(u)) return 100f;
        if (u.hold) return 10f;
        if (u.o != null && u.o.k == "atk" && u.o.t != null && u.o.t.hp > 0 && Vector2.Distance(u.pos, u.o.t.pos) - u.o.t.r - u.r <= T[u.type].rng + 4f) return 8f;
        if (u.o == null) return 0.6f;
        return 1f;
    }

    void StepU(E u)
    {
        if (u.hp <= 0) return;
        var d = T[u.type];
        if (u.type == "hero") StepHero(u);
        if (u.stun > 0) { u.stun--; return; }
        if (u.o == null && u.next.Count > 0) { u.o = u.next[0]; u.next.RemoveAt(0); u.am = u.o.k == "amove" ? u.o.pos : (Vector2?)null; }
        if (u.team == 2 && Vector2.Distance(u.pos, u.home) > 140f && (u.o == null || u.o.k != "move")) u.o = new Order { k = "move", pos = u.home };
        if (u.type == "priest") { StepPriest(u); return; }
        if (u.cd > 0) u.cd--;
        if (u.type == "peasant" && u.team == 0)
        {
            if (u.o != null) { if (u.o.k == "gather") { u.autoWork = true; if (u.o.n != null) u.lastRes = u.o.n.type; } u.idleT = 0; }
            else { u.idleT++; if (u.autoWork && u.idleT % 30 == 1 && !AutoRepair(u)) AutoWork(u); }
        }
        if (u.hold)
        {
            var ht = Near(u, Mathf.Max(d.rng + u.r, 12f));
            if (ht != null) { FaceToward(u, ht.pos); if (u.cd <= 0) { u.cd = d.cd; Fire(u, ht, d); } }
            return;
        }
        float aggro = u.team == 2 ? 80f : Mathf.Max(130f, d.rng + u.r + 20f);
        if (u.o == null && u.type != "peasant") { var t0 = Near(u, aggro); if (t0 != null) { u.am = null; u.o = new Order { k = "atk", t = t0, m = "auto", from = u.pos }; } }
        var o = u.o; if (o == null) return;
        switch (o.k)
        {
            case "move":
                if (Mv(u, o.pos, 4f)) { u.o = null; u.stuckT = 0; if (u.team == 2) u.hp = u.mhp; }
                break;
            case "patrol":
                {
                    var foe = Near(u, aggro); if (foe != null) { u.resume = o; u.o = new Order { k = "atk", t = foe, m = "auto" }; return; }
                    if (Mv(u, o.pos, 8f)) { var back = o.from; o.from = o.pos; o.pos = back; }
                    break;
                }
            case "cast":
                {
                    if (o.t.hp <= 0) { u.o = null; return; }
                    if (Vector2.Distance(u.pos, o.t.pos) > BOLT_RANGE) Mv(u, o.t.pos, 0f);
                    else { if (CanCast(u, 0)) CastBolt(u, o.t); u.o = null; }
                    break;
                }
            case "amove":
                {
                    var t = Near(u, aggro); if (t != null) { u.o = new Order { k = "atk", t = t, m = "auto" }; u.stuckT = 0; return; }
                    if (Mv(u, o.pos, 60f)) { u.o = null; u.stuckT = 0; }
                    break;
                }
            case "atk":
                {
                    var t = o.t;
                    if (t.hp <= 0 && u.resume != null) { u.o = u.resume; u.resume = null; return; }
                    if (t.hp <= 0 || (o.m == "auto" && u.still > 90))
                    {
                        u.o = u.am.HasValue ? new Order { k = "amove", pos = u.am.Value }
                            : o.from != Vector2.zero && Vector2.Distance(u.pos, o.from) > 60f ? new Order { k = "move", pos = o.from } : null;
                        u.stuckT = 0; u.still = 0; return;
                    }
                    if (!t.isu && u.am.HasValue && frame % 30 == 0) { var foe = Near(u, aggro); if (foe != null && foe.isu) { o.t = foe; return; } }
                    FaceToward(u, t.pos);
                    float gap = Vector2.Distance(u.pos, t.pos) - t.r - u.r;
                    if (o.m == "auto" && gap > d.rng && frame % 20 == 0)
                    {
                        // do not chase past a target that is already in reach, or too far from your post
                        var close = Near(u, d.rng + u.r);
                        if (close != null && close != t) { o.t = close; return; }
                        if (!u.am.HasValue && u.resume == null && o.from != Vector2.zero && Vector2.Distance(u.pos, o.from) > 220f) { u.o = new Order { k = "move", pos = o.from }; return; }
                    }
                    if (gap > d.rng)
                    {
                        Vector2 dest = t.pos;
                        if (d.rng <= 10f && gap < 38f)
                        {
                            Vector2 toT = t.pos - u.pos;
                            float distT = toT.magnitude;
                            if (distT > 0.01f)
                            {
                                Vector2 dir = toT / distT;
                                Vector2 right = new Vector2(-dir.y, dir.x);
                                float leftLoad = 0f, rightLoad = 0f;
                                bool blockedAhead = false;
                                foreach (var other in units)
                                {
                                    if (other == u || other.hp <= 0 || other.air != u.air) continue;
                                    Vector2 rel = other.pos - u.pos;
                                    float fwd = Vector2.Dot(rel, dir);
                                    if (fwd > 0f && fwd < distT)
                                    {
                                        float lat = Vector2.Dot(rel, right);
                                        if (Mathf.Abs(lat) < u.r + other.r + 3f)
                                        {
                                            blockedAhead = true;
                                            if (lat >= 0f) rightLoad += 1f; else leftLoad += 1f;
                                        }
                                    }
                                }
                                if (blockedAhead)
                                {
                                    float side = rightLoad <= leftLoad ? 1f : -1f;
                                    dest += right * (side * (t.r + u.r * 1.5f));
                                    if (++u.stuckT > 35)
                                    {
                                        u.stuckT = 0;
                                        var alt = Near(u, 85f);
                                        if (alt != null && alt != t) { o.t = alt; return; }
                                    }
                                }
                                else u.stuckT = 0;
                            }
                        }
                        Mv(u, dest, 0f);
                    }
                    else
                    {
                        u.stuckT = 0;
                        if (u.cd <= 0) { u.cd = d.cd; Fire(u, t, d); }
                    }
                    break;
                }
            case "ground":
                {
                    FaceToward(u, o.pos);
                    if (Vector2.Distance(u.pos, o.pos) > d.rng) Mv(u, o.pos, 0f);
                    else if (u.cd <= 0) { u.cd = d.cd; FireGround(u, o.pos, d); }
                    break;
                }
            case "build":
                StepBuilder(u);
                break;
            case "gather":
                {
                    var n = o.n;
                    if (o.m == "ret")
                    {
                        var c = DropOff(u); if (c == null) { u.o = null; return; }
                        float dist = Vector2.Distance(u.pos, c.pos);
                        if (dist <= c.r + u.r + 16f)
                        {
                            if (u.ct == "gold") u.carry = u.carry * UpkeepPct(u.team) / 100;
                            if (u.team == 0) { if (u.ct == "gold") gold += u.carry; else wood += u.carry; }
                            else { int got = u.carry * ByDiff(8, 10, 13) / 10; if (u.ct == "gold") enG += got; else enW += got; }
                            if (u.team == 0) FloatText(u.pos, "+" + u.carry, u.ct == "gold" ? C("f0d27a") : C("9bd777"));
                            if (u.team == 0) Sfx("coin", -10f); u.carry = 0; o.m = "go"; u.gt = 0;
                        }
                        else Mv(u, c.pos, c.r + u.r + 1f);
                    }
                    else
                    {
                        if (n == null || n.amt <= 0)
                        {
                            var a = NearNode(u, n != null ? n.type : u.lastRes);
                            if (a != null) { o.n = a; u.gt = 0; }
                            else u.o = null;
                            return;
                        }
                        float dist = Vector2.Distance(u.pos, n.pos);
                        Vector2 slot = GatherSlot(u, n);
                        if (dist <= n.r + u.r + 18f)
                        {
                            FaceToward(u, n.pos);
                            if (dist > n.r + u.r + 2f) Mv(u, slot, 2f);
                            if (++u.gt >= 70)
                            {
                                u.gt = 0; int k = Mathf.Min(n.type == "tree" && Has(u.team, "lumbermill") ? 12 : 10, n.amt); n.amt -= k; u.carry = k; u.ct = n.type; o.m = "ret";
                                Sfx(n.type == "tree" ? "chop" : "mine", -10f);
                                if (env != null)
                                    env.SpawnBurst(ToWorld(n.pos, 0.9f), n.type == "gold" ? C("ffd23f") : C("7c5028"), 5, 2.2f, 0.14f, 0.32f, 6f);
                            }
                        }
                        else
                        {
                            Mv(u, Solid(Layer(u), slot) ? n.pos : slot, 2f);
                            if (u.still > 90) { u.still = 0; var alt = OtherNode(u, n); if (alt != null) o.n = alt; }
                        }
                    }
                    break;
                }
        }
    }

    static readonly Dictionary<string, int> ARMOR = new Dictionary<string, int> {
        {"hero",3},{"footman",3},{"mortar",2},{"gryphon",1},{"dragonhawk",2},};
    int ArmorOf(E e)
    {
        if (!e.isu) return BLD[e.type].armor;
        int a; ARMOR.TryGetValue(e.type, out a); return a + e.rank + armorLevel[e.team] + (e.type == "hero" ? HeroLevel(e.team) / 2 : 0);
    }

    float DmgOf(E u, UD d) { return (d.dmg + (u.type == "hero" ? 3 * (HeroLevel(u.team) - 1) : 0) + (u.isu && d.dmg > 0 ? 2 * weaponLevel[u.team] : 0)) * (1f + RANK_DMG * u.rank); }

    // Applies damage, records who dealt it (for veterancy), shows a damage number.
    void Hurt(E t, float amount, E src, bool showNumber = true)
    {
        if (t == null || t.hp <= 0 || amount <= 0f) return;
        float mult = Mult(src, t);
        amount = Mathf.Max(1f, amount * mult - ArmorOf(t));
        t.hp -= amount;
        // idle soldiers hit back
        if (t.isu && t.o == null && !t.hold && t.type != "peasant" && t.type != "priest" && src != null && src.isu && src.hp > 0 && (!src.air || T[t.type].aa))
            t.o = new Order { k = "atk", t = src };
        if (src != null) t.lastHitBy = src;
        CallForHelp(t, src);
        if (t.view != null) t.view.TriggerHit();
        if (showNumber && (t.team != 0 || src == null || src.team != 0))
            FloatText(t.pos + V(Rnd(-6f, 6f), 0f), Mathf.RoundToInt(amount) + (mult >= 1.4f ? "!" : ""), t.team != 0 ? C("ffe9a8") : C("ff7a6a"));
    }

    void CreditKill(E dead)
    {
        var k = dead.lastHitBy;
        if (k == null || k.hp <= 0 || !k.isu || k.team == dead.team || k.type == "hero" || k.rank >= MAX_RANK) return;
        if (++k.kills % KILLS_PER_RANK != 0) return;
        k.rank++;
        float oldMax = k.mhp; k.mhp = T[k.type].hp * (1f + RANK_HP * k.rank);
        k.hp = Mathf.Min(k.mhp, k.hp + (k.mhp - oldMax) + k.mhp * 0.25f);
        if (k.team == 0) { FloatText(k.pos, "Rank " + k.rank + "!", C("ffd23f")); Sfx("train", -8f); }
        if (k.view != null) k.view.transform.localScale = Vector3.one * (1f + 0.06f * k.rank);
        if (env != null) env.SpawnBurst(ToWorld(k.pos, AirHeight(k) + 1.2f), C("ffd23f"), 12, 3.2f, 0.2f, 0.6f, -1.5f);
        SpawnRing(k.pos, 18f);
    }

    void Bury(E e)
    {
        if (e.go == null) return;
        UnregisterColliders(e.go);
        foreach (var c in e.go.GetComponentsInChildren<Collider>()) c.enabled = false;
        if (e.view != null) { e.view.SetSelected(false); e.view.UpdateBars(false, 0f, false, 0f); e.view.SetWorking(false); if (e.isu) e.view.Die(); }
        corpses.Add(new Corpse
        {
            go = e.go, air = e.air, bld = !e.isu, rot0 = e.go.transform.rotation, y0 = e.go.transform.position.y,
            spin = new Vector3(Rnd(-240f, 240f), Rnd(-120f, 120f), Rnd(-240f, 240f))
        });
        e.go = null;
    }

    void UpdateCorpses()
    {
        float dt = Time.deltaTime;
        for (int i = corpses.Count - 1; i >= 0; i--)
        {
            var c = corpses[i];
            if (c.go == null) { corpses.RemoveAt(i); continue; }
            c.age += dt;
            var tr = c.go.transform; Vector3 p = tr.position; bool done = false;
            if (c.bld)
            {
                p.y = c.y0 - c.age * 0.9f;
                tr.rotation = c.rot0 * Quaternion.Euler(Mathf.Sin(c.age * 40f) * 1.5f, 0f, Mathf.Min(c.age, 1f) * 5f);
                done = c.age > 1.8f;
            }
            else if (c.air)
            {
                if (!c.landed)
                {
                    c.vy -= 16f * dt; p.y += c.vy * dt;
                    tr.Rotate(c.spin * dt, Space.World);
                    if (p.y <= 0.1f)
                    {
                        p.y = 0.1f; c.landed = true; c.age = 0f;
                        if (env != null) env.SpawnBurst(p + Vector3.up * 0.2f, C("8a7a5a"), 8, 2.4f, 0.22f, 0.5f, 6f);
                    }
                }
                else { p.y = 0.1f - c.age * 0.5f; done = c.age > 1.5f; }
            }
            else
            {
                // stagger back, topple with gathering speed, bounce once, then sink
                float fall = Mathf.Clamp01((c.age - 0.18f) / 0.42f);
                float bounce = c.age > 0.6f && c.age < 0.85f ? Mathf.Sin((c.age - 0.6f) / 0.25f * Mathf.PI) : 0f;
                float side = c.spin.x > 0f ? 1f : -1f; // some fall backwards, some on their face
                float tilt = c.age < 0.18f ? -12f * side * Mathf.Sin(c.age / 0.18f * Mathf.PI) : side * (88f * fall * fall - 8f * bounce);
                tr.rotation = c.rot0 * Quaternion.Euler(tilt, c.spin.y * 0.15f * fall, 0f);
                p.y = c.y0 + bounce * 0.08f - Mathf.Max(0f, c.age - 2.4f) * 0.4f;
                if (c.age >= 0.6f && c.age - dt < 0.6f && env != null) env.SpawnBurst(p + Vector3.up * 0.15f, C("8a7a5a"), 6, 1.6f, 0.16f, 0.4f, 5f);
                done = c.age > 4f;
            }
            tr.position = p;
            if (done) { Destroy(c.go); corpses.RemoveAt(i); }
        }
    }

    void Shake(float a) { shakeAmt = Mathf.Max(shakeAmt, a); }

    void SpawnFxVisual(Fx f, string prefabKey)
    {
        f.from = null;
        if (prefabKey == "bullet")
        {
            var tower = blds.Find(x => x.type == "tower" && x.pos == f.a);
            if (tower != null) f.from = ToWorld(tower.pos, 4.3f);
        }
        if (f.src != null && f.src.type == "dragonhawk" && f.src.go != null)
            f.from = f.src.go.transform.TransformPoint(new Vector3(0f, 2.0f, 3.1f)); // the jaws
        f.go = InstantiateVisual(prefabKey, f.from ?? ToWorld(f.a, 1.25f), Quaternion.identity);
        if (f.from != null && prefabKey == "fire") f.go.transform.localScale = Vector3.one * 3f;
    }

    bool CanGround(E u)
    {
        if (u == null || !u.isu || u.hp <= 0) return false;
        var d = T[u.type]; return d.splash > 0f && d.kind != "bullet" && d.kind != "heal";
    }

    void FireGround(E u, Vector2 p, UD d)
    {
        if (u.view != null) u.view.TriggerAttack();
        int m = d.kind == "shell" ? 40 : d.kind == "orb" ? 14 : d.kind == "hammer" ? 11 : 10;
        Sfx(d.kind == "orb" ? "orb" : d.kind == "shell" ? "launch" : d.kind == "hammer" ? "hammer" : "fire", -5f);
        Vector2 target = p + new Vector2(Nz(), Nz()) * (d.kind == "shell" ? 12f : 6f);
        var f = new Fx
        {
            proj = true, kind = d.kind, a = u.pos, b = target, t = null, l = m, m = m,
            arc = d.kind == "shell" ? 4.5f : d.kind == "hammer" ? 0.8f : 0f,
            dmg = DmgOf(u, d), sp = d.splash, bm = d.bm, team = u.team, src = u
        };
        SpawnFxVisual(f, d.kind);
        fx.Add(f);
    }

    void OrderGround(Vector2 p)
    {
        int n = 0;
        foreach (var u in sel)
        {
            if (!CanGround(u)) continue;
            u.am = null; u.hold = false; u.stuckT = 0;
            u.next.Clear(); u.resume = null; u.o = new Order { k = "ground", pos = p }; n++;
        }
        if (n == 0) { Say("Selected units cannot attack the ground."); return; }
        AddPing(p, 1); SpawnRing(p, 24f); Sfx("order", -6f);
    }
    void StartGround()
    {
        foreach (var s in sel) if (CanGround(s)) { mode = "agnd"; Say("Click the ground to bombard. Esc cancels."); return; }
        Say("Selected units cannot attack the ground.");
    }

    void Fire(E u, E t, UD d)
    {
        if (u.view != null) u.view.TriggerAttack();

        switch (d.kind)
        {
            case "orb": case "shell": case "fire": case "hammer":
                {
                    int m = d.kind == "shell" ? 40 : d.kind == "orb" ? 14 : d.kind == "hammer" ? 11 : 10;
                    Sfx(d.kind == "orb" ? "orb" : d.kind == "shell" ? "launch" : d.kind == "hammer" ? "hammer" : "fire", -5f);
                    var f = new Fx
                    {
                        proj = true, kind = d.kind, a = u.pos, b = t.pos, t = t, l = m, m = m,
                        arc = d.kind == "shell" ? 4.5f : d.kind == "hammer" ? 0.8f : 0f,
                        dmg = DmgOf(u, d), sp = d.splash, bm = d.bm, team = u.team, src = u
                    };
                    SpawnFxVisual(f, d.kind);
                    fx.Add(f);
                    break;
                }
            case "bullet":
                {
                    Hurt(t, DmgOf(u, d), u);
                    if (env != null)
                        env.SpawnBurst(ToWorld(t.pos, t.air ? AirHeight(t) : 0.9f), C("ffcf5c"), 5, 2.8f, 0.14f, 0.28f, 5f);
                    var f = new Fx { proj = true, kind = "bullet", a = u.pos, b = t.pos, t = t, l = 5, m = 5 };
                    SpawnFxVisual(f, "bullet");
                    fx.Add(f);
                    Sfx("rifle", -6f); if (t.team == 0) NoteAlert(t.pos);
                    break;
                }
            default:
                Hurt(t, DmgOf(u, d), u);
                if (env != null)
                    env.SpawnBurst(ToWorld(t.pos, 0.9f), C("ff5a3a"), 6, 2.6f, 0.16f, 0.30f, 6f);
                Sfx("hit", -6f); if (t.team == 0) NoteAlert(t.pos);
                break;
        }
    }

    void Impact(Fx f)
    {
        if (f.kind == "bullet") return;
        var t = f.t; Vector2 p = t != null && t.hp > 0 ? t.pos : f.b;
        foreach (var x in units)
        {
            if (!Foes(f.team, x.team) || x.hp <= 0) continue;
            if (x.air && f.kind == "shell") continue;
            if (x == t || Vector2.Distance(p, x.pos) < f.sp + x.r)
            {
                Hurt(x, f.dmg, f.src);
            }
        }
        foreach (var b in blds)
        {
            if (Foes(f.team, b.team) && b.hp > 0 && (b == t || Vector2.Distance(p, b.pos) < f.sp + b.r))
            {
                Hurt(b, f.dmg * f.bm, f.src);
            }
        }

        if (env != null)
        {
            Color burstCol = f.kind == "orb" ? C("c066ff") : (f.kind == "hammer" ? C("66d9ff") : (f.kind == "fire" ? C("ff771a") : C("ff9d3b")));
            int cnt = f.kind == "shell" ? 14 : 9;
            float spd = f.kind == "shell" ? 4.8f : 3.4f;
            float sc = f.kind == "shell" ? 0.28f : 0.20f;
            env.SpawnBurst(ToWorld(p, 0.75f), burstCol, cnt, spd, sc, 0.48f, 8f);
        }

        var rf = new Fx { ring = true, a = p, l = 14, m = 14, big = Mathf.Max(f.sp, 12f) };
        rf.go = InstantiateVisual("ring", ToWorld(p, 0.08f), Quaternion.identity);
        fx.Add(rf);
        if (f.team != 0 && t != null && t.team == 0) NoteAlert(p);
        if (f.kind == "shell") Shake(0.35f);
        Sfx("boom", f.kind == "shell" ? -2f : -12f);
    }

    E WoundedAlly(E u, float range)
    {
        E best = null; float bd = range;
        foreach (var a in units) if (a != u && a.team == u.team && a.hp > 0 && a.hp < a.mhp && Vector2.Distance(u.pos, a.pos) < bd) { bd = Vector2.Distance(u.pos, a.pos); best = a; }
        return best;
    }

    void StepPriest(E u)
    {
        if (u.cd > 0) u.cd--;
        var tgt = MostWounded(u, 90f);
        if (tgt != null && u.cd <= 0)
        {
            FaceToward(u, tgt.pos);
            if (u.view != null) u.view.TriggerAttack();
            tgt.hp = Mathf.Min(tgt.mhp, tgt.hp + 14f); u.cd = 45;
            if (tgt.team == 0) FloatText(tgt.pos, "+14", C("7dffa0"));
            if (env != null) env.SpawnBurst(ToWorld(tgt.pos, 1.1f), C("ffe875"), 6, 2.2f, 0.16f, 0.42f, -2.5f);
            var bf = new Fx { a = u.pos, b = tgt.pos, l = 10, m = 10 };
            bf.go = InstantiateVisual("beam", ToWorld(u.pos, 1.4f), Quaternion.identity);
            fx.Add(bf);
            Sfx("heal", -10f);
        }
        if (u.hold) return; // holding priests heal but stay put
        if (u.o != null && u.o.k == "amove" && WoundedAlly(u, 90f) != null) return; // stay with the wounded
        if (u.o == null) { var f = WoundedAlly(u, 220f); if (f != null && Vector2.Distance(u.pos, f.pos) > 50) Mv(u, f.pos, 50); }
        else if (Mv(u, u.o.pos, u.o.k == "move" ? 4f : 60f)) { u.o = null; u.stuckT = 0; }
    }

    void StepB(E b)
    {
        if (StepConstruction(b)) return;
        StepFunction(b);
        if (b.q.Count == 0) return;
        b.p++;
        if (b.p >= T[b.q[0]].tt)
        {
            string t = b.q[0]; b.q.RemoveAt(0); b.p = 0;
            if (T[t].kind == "research") { FinishResearch(t, b.team); return; }
            var u = MkU(t, SpawnPoint(b), b.team);
            if (b.team == 0) Sfx(t == "gryphon" ? "screech" : t == "dragonhawk" ? "roar" : "train", -4f);
            if (b.team == 0 && b.rally.HasValue)
            {
                var rn = b.rallyNode == null ? null : (b.rallyNode.amt > 0 ? b.rallyNode : NearNode(u, b.rallyNode.type));
                if (rn != null && t == "peasant") u.o = new Order { k = "gather", n = rn, m = "go" };
                else
                {
                    // soldiers fight their way to the rally point
                    var dest = b.rally.Value + V(Rnd(-12f, 12f), Rnd(-12f, 12f));
                    if (t != "peasant") u.am = dest;
                    u.o = new Order { k = t == "peasant" ? "move" : "amove", pos = dest };
                }
            }
            else if (t == "peasant" && b.team == 0) { u.autoWork = true; var n = NearNode(b, "gold"); if (n != null) u.o = new Order { k = "gather", n = n, m = "go" }; }
        }
    }

    Vector2 AttackPoint(Vector2 target, int i)
    {
        float sx = target.x < W * 0.5f ? 1f : -1f, sy = target.y >= MAP_H * 0.5f ? 1f : -1f;
        return target + V(40 * sx + (i % 4 - 1.5f) * 16f, (-30 + (i / 4) * 16f) * sy);
    }

    void Step()
    {
        if (over || frozen || inMenu) return;
        frame++;
        searches = 0;
        if (gridDirty) RebuildGrid();
        foreach (var u in units) { u.prevPos = u.pos; u.moving = false; }
        foreach (var u in units) StepU(u);
        foreach (var b in blds.ToArray()) StepB(b);
        if (aiOn) Ai();
        if (god) { foreach (var u in units) if (u.team == 0) u.hp = u.mhp; foreach (var b in blds) if (b.team == 0) b.hp = b.mhp; }

        for (int i = 0; i < units.Count; i++)
        {
            var a = units[i];
            if (a.hp <= 0) continue;
            bool workA = IsWorkingPeasant(a);
            float wA = UnitPushWeight(a);
            for (int j = i + 1; j < units.Count; j++)
            {
                var b = units[j];
                if (b.hp <= 0 || a.air != b.air) continue;
                bool workB = IsWorkingPeasant(b);
                if (workA && workB) continue;

                Vector2 delta = b.pos - a.pos;
                float d = delta.magnitude;
                float m = a.r + b.r;
                if (d < m)
                {
                    Vector2 dir;
                    if (d > 0.01f) dir = delta / d;
                    else
                    {
                        float ang = ((i * 73 + j * 137) & 255) * (TAU / 256f);
                        dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                    }
                    float wB = UnitPushWeight(b);
                    float totalW = wA + wB;
                    float shareA = wB / totalW;
                    float shareB = wA / totalW;
                    float overlap = (m - d) * 0.45f;
                    a.pos -= dir * (overlap * shareA);
                    b.pos += dir * (overlap * shareB);
                }
            }

            if (!a.air)
            {
                foreach (var bld in blds)
                {
                    if (bld.hp <= 0) continue;
                    float minDist = bld.r + a.r * 0.85f;
                    Vector2 delta = a.pos - bld.pos;
                    float d = delta.magnitude;
                    if (d < minDist && d > 0.01f)
                        a.pos = bld.pos + (delta / d) * minDist;
                }
                foreach (var nd in nodes)
                {
                    if (nd.amt <= 0) continue;
                    float minDist = nd.r + a.r * 0.7f;
                    Vector2 delta = a.pos - nd.pos;
                    float d = delta.magnitude;
                    if (d < minDist && d > 0.01f)
                        a.pos = nd.pos + (delta / d) * minDist;
                }
            }

            a.pos = new Vector2(Mathf.Clamp(a.pos.x, a.r, W - a.r), Mathf.Clamp(a.pos.y, a.r, MAP_H - a.r));

            // count ticks spent trying to move and getting nowhere
            if (a.moving && Vector2.Distance(a.pos, a.prevPos) < T[a.type].sp * 0.3f) a.still++; else a.still = 0;
            if (a.o != null && a.o.k == "move" && (a.still > 150 || a.still > 25 && Vector2.Distance(a.pos, a.o.pos) < 45f)) { a.o = null; a.still = 0; }

            if (a.o != null && (a.o.k == "move" || a.o.k == "amove"))
            {
                float moved = Vector2.Distance(a.pos, a.prevPos);
                float goalDist = Vector2.Distance(a.pos, a.o.pos);
                float settleRadius = a.o.k == "amove" ? 72f : 34f;
                if (goalDist < settleRadius && moved < T[a.type].sp * 0.25f)
                {
                    if (++a.stuckT >= 14) { a.o = null; a.stuckT = 0; }
                }
                else a.stuckT = 0;
            }
        }

        foreach (var u in units)
        {
            if (u.hp <= 0)
            {
                if (u.team == 0) losses++; else kills++;
                OnDeath(u);
                CreditKill(u);
                Sfx("die", -8f);
                if (env != null) env.SpawnBurst(ToWorld(u.pos, AirHeight(u) + 0.7f), TeamCol(u.team), 10, 3.6f, 0.20f, 0.50f, 7f);
                Bury(u);
            }
        }
        foreach (var b in blds)
        {
            if (b.hp <= 0)
            {
                Sfx("collapse"); Shake(0.7f); if (!b.cancelled) { CreditKill(b); OnDeath(b); }
                if (env != null) env.SpawnBurst(ToWorld(b.pos, 1.5f), C("ff8833"), 18, 5.5f, 0.34f, 0.75f, 9f);
                Bury(b);
            }
        }
        foreach (var n in nodes)
        {
            if (n.amt <= 0)
            {
                UnregisterColliders(n.go);
                if (n.go != null) Destroy(n.go);
            }
        }

        if (env != null)
        {
            foreach (var b in blds)
            {
                if (b.build > 0 || b.hp <= 0 || b.hp / b.mhp > 0.5f || (frame + b.fireT) % 12 != 0) continue;
                float sev = 1f - b.hp / b.mhp;
                Vector2 off = V(Rnd(-0.6f, 0.6f) * b.r, Rnd(-0.6f, 0.6f) * b.r);
                env.SpawnBurst(ToWorld(b.pos + off, 1.6f), sev > 0.7f ? C("ff6a1a") : C("3a3532"), 2 + (int)(sev * 3f), 1.2f, 0.22f, 0.7f, -1.5f);
            }
            if (frame % 3 == 0)
                foreach (var f in fx)
                    if (f.proj && f.go != null && f.kind != "bullet" && f.l > 1)
                    {
                        Color tc = f.kind == "orb" ? C("c066ff") : f.kind == "fire" ? C("ff771a") : f.kind == "hammer" ? C("66d9ff") : C("8a8178");
                        env.SpawnBurst(f.go.transform.position, tc, 1, 0.4f, 0.12f, 0.3f, 0f);
                    }
        }
        if (blds.Exists(b => b.hp <= 0) || nodes.Exists(n => n.amt <= 0)) gridDirty = true;
        units.RemoveAll(u => u.hp <= 0); blds.RemoveAll(b => b.hp <= 0); nodes.RemoveAll(n => n.amt <= 0); sel.RemoveAll(s => s.hp <= 0);
        for (int i = fx.Count - 1; i >= 0; i--)
        {
            var f = fx[i]; f.l--;
            if (f.l == 0 && f.proj) Impact(f);
            if (f.l <= 0 && f.go != null) Destroy(f.go);
        }
        fx.RemoveAll(f => f.l <= 0);
        if (msgT > 0 && --msgT == 0) status = "";
        if (alertT > 0) alertT--; if (alertCd > 0) alertCd--;
        bool mine = false, theirs = false;
        foreach (var b in blds) if (b.type == "townhall") { if (b.team == 0) mine = true; else theirs = true; }
        if (!mine) Finish("Defeat"); else if (!theirs) Finish("Victory");
    }

    void SyncVisuals()
    {
        foreach (var u in units)
        {
            if (u.go == null) continue;
            float hover = u.air ? Mathf.Sin(Time.time * 3.5f + u.pos.x) * 0.18f : 0f;
            u.go.transform.position = Vector3.Lerp(u.go.transform.position, ToWorld(u.pos, AirHeight(u) + hover), 0.35f);
            u.go.transform.rotation = Quaternion.Slerp(u.go.transform.rotation, Quaternion.Euler(0f, u.yaw, 0f), 0.25f);
            if (u.view != null)
            {
                u.view.SetSelected(sel.Contains(u));
                u.view.UpdateBars(ShowBar(u), u.hp / u.mhp, false, 0f);
                u.view.SetCarry(u.ct, u.carry);
                u.view.SetWorking(IsWorkingPeasant(u) && u.o != null && u.o.m != "ret");
                if (u.type == "mortar") u.view.SetCatapultFired(u.cd > 130);
            }
        }
        foreach (var b in blds)
        {
            if (b.view == null) continue;
            b.view.SetSelected(sel.Contains(b));
            bool building = b.build > 0;
            bool hasQ = building || b.q.Count > 0;
            float qPct = building ? 1f - b.build / (float)BLD[b.type].ticks : (hasQ ? (float)b.p / T[b.q[0]].tt : 0f);
            if (b.go != null) b.go.transform.localScale = new Vector3(1f, building ? Mathf.Lerp(1f, 0.35f, b.build / (float)BLD[b.type].ticks) : 1f, 1f);
            b.view.UpdateBars(ShowBar(b) || building, b.hp / b.mhp, hasQ, qPct);
        }
        foreach (var f in fx)
        {
            if (f.go == null) continue;
            float k = 1f - (float)f.l / Mathf.Max(1, f.m);
            if (f.proj)
            {
                Vector2 endPos = f.t != null && f.t.hp > 0 ? f.t.pos : f.b;
                Vector3 wp = Vector3.Lerp(f.from ?? ToWorld(f.a, 1.3f), ToWorld(endPos, 1.1f), k);
                wp.y += Mathf.Sin(Mathf.PI * k) * f.arc;
                if (f.kind == "hammer")
                    f.go.transform.Rotate(900f * Time.deltaTime, 0f, 0f);
                else
                {
                    Vector3 dir = ToWorld(endPos, 1.1f) - f.go.transform.position;
                    if (dir.sqrMagnitude > 0.001f) f.go.transform.rotation = Quaternion.LookRotation(dir);
                }
                f.go.transform.position = wp;
            }
            else if (f.ring)
            {
                float s = Mathf.Lerp(0.4f, (f.big > 0 ? f.big : 14f) * WORLD_SCALE * 2f, k);
                f.go.transform.localScale = new Vector3(s, 0.02f, s);
            }
            else
            {
                Vector3 p0 = ToWorld(f.a, 1.4f), p1 = ToWorld(f.b, 1.2f);
                f.go.transform.position = (p0 + p1) * 0.5f;
                f.go.transform.LookAt(p1);
                f.go.transform.localScale = new Vector3(0.14f, 0.14f, Vector3.Distance(p0, p1));
            }
        }
    }

    void Finish(string t)
    {
        over = true; endText = t; Sfx(t == "Victory" ? "win" : "lose");
        if (campaign && t == "Victory" && mapIndex + 1 > Unlocked()) { PlayerPrefs.SetInt("hm_unlocked", mapIndex + 1); PlayerPrefs.Save(); }
    }

    int Food(int team = 0)
    {
        int n = 0;
        foreach (var u in units) if (u.team == team) n += FOOD[u.type];
        foreach (var b in blds) if (b.team == team) foreach (var q in b.q) n += FOOD[q];
        return n;
    }
    int FoodCap(int team = 0)
    {
        int n = FOOD_BASE;
        foreach (var b in blds) if (b.team == team && b.build <= 0) n += BLD[b.type].food;
        return Mathf.Min(n, FOOD_MAX);
    }

    void Train(string k)
    {
        if (sel.Count == 0 || sel[0].isu || sel[0].team != 0) return;
        var b = sel[0];
        foreach (var other in sel) // the shortest queue among selected buildings of this type
            if (!other.isu && other.team == 0 && other.type == b.type && other.build <= 0 && (b.build > 0 || other.q.Count < b.q.Count)) b = other;
        if (k == "hero" && HeroPending(0)) { Say("You already have a Champion."); return; }
        string[] list; if (!TRAINS.TryGetValue(b.type, out list) || Array.IndexOf(list, k) < 0) return;
        var c = T[k];
        if (b.build > 0) { Say("Cannot train while under construction."); return; }
        if (gold < c.g) { Say("Not enough gold."); return; }
        if (wood < c.w) { Say("Not enough lumber."); return; }
        if (Food() + FOOD[k] > FoodCap()) { Say("Not enough food. Build a Farm."); return; }
        if (b.q.Count >= 5) { Say("Queue is full."); return; }
        if (c.kind == "research" && !CanResearch(b, k)) { Say("Already fully upgraded."); return; }
        gold -= c.g; wood -= c.w; b.q.Add(k); Sfx("coin", -8f);
    }
    void CancelQueue(E b, int idx)
    {
        if (idx < 0 || idx >= b.q.Count) return;
        var c = T[b.q[idx]]; gold += c.g; wood += c.w;
        b.q.RemoveAt(idx); if (idx == 0) b.p = 0;
        Sfx("click", -6f);
    }
    void Hotkey(int i)
    {
        if (sel.Count > 0 && sel[0].type == "hero" && sel[0].team == 0) { if (i < 3) UseAbility(i); return; }
        if (sel.Count == 0 || sel[0].isu || sel[0].team != 0) return;
        var l = TRAINS[sel[0].type]; if (i >= l.Length) return;
        int times = Event.current != null && Event.current.shift ? 5 : 1; // Shift queues five
        for (int n = 0; n < times; n++) Train(l[i]);
    }

    void Patrol(Vector2 p)
    {
        foreach (var u in sel)
        {
            if (!u.isu || u.type == "priest" || u.type == "peasant") continue;
            u.next.Clear(); u.resume = null; u.am = null; u.hold = false;
            u.o = new Order { k = "patrol", pos = p, from = u.pos };
        }
        AddPing(p, 1); Sfx("order", -6f);
    }

    void StartMove() { foreach (var s in sel) if (s.isu) { mode = "move"; Say("Click where to move."); return; } }
    void StopSel()
    {
        bool any = false;
        foreach (var s in sel) if (s.isu) { s.o = null; s.next.Clear(); s.resume = null; s.am = null; s.hold = false; s.autoWork = false; s.stuckT = 0; any = true; }
        mode = ""; if (any) Sfx("order", -6f);
    }
    void HoldSel()
    {
        bool any = false;
        foreach (var s in sel) if (s.isu) { s.o = null; s.next.Clear(); s.resume = null; s.am = null; s.hold = true; s.autoWork = false; s.stuckT = 0; any = true; }
        mode = ""; if (any) { Say("Holding position."); Sfx("order", -6f); }
    }

    int IdlePeasants()
    {
        int n = 0;
        foreach (var u in units) if (u.team == 0 && u.type == "peasant" && u.o == null && u.hp > 0) n++;
        return n;
    }
    void SelectIdlePeasant()
    {
        var idle = units.FindAll(u => u.team == 0 && u.type == "peasant" && u.o == null && u.hp > 0);
        if (idle.Count == 0) { Say("No idle peasants."); return; }
        idleI = (idleI + 1) % idle.Count;
        sel.Clear(); sel.Add(idle[idleI]); camFocus = ToWorld(idle[idleI].pos); Sfx("select", -6f);
    }

    void ControlGroup(int i, bool set)
    {
        if (i < 1 || i > 9) return;
        if (set)
        {
            if (sel.Count == 0) return;
            groups[i] = new List<E>(sel); Say("Control group " + i + " set."); Sfx("click", -8f); return;
        }
        var g = groups[i]; if (g == null) return;
        g.RemoveAll(x => x.hp <= 0);
        if (g.Count == 0) return;
        sel.Clear(); sel.AddRange(g);
        if (lastGroupI == i && Time.unscaledTime - lastGroupT < 0.4f) camFocus = ToWorld(g[0].pos);
        lastGroupI = i; lastGroupT = Time.unscaledTime; Sfx("select", -6f);
    }

    void SelectSameType(string type)
    {
        if (rtsCam == null) return;
        foreach (var u in units)
        {
            if (u.team != 0 || u.type != type || u.hp <= 0 || sel.Contains(u)) continue;
            Vector3 sp = rtsCam.WorldToScreenPoint(ToWorld(u.pos, AirHeight(u)));
            if (sp.z > 0f && sp.x >= 0f && sp.x <= Screen.width && sp.y >= 0f && sp.y <= Screen.height) sel.Add(u);
        }
    }

    void NoteAlert(Vector2 p)
    {
        alertPos = p; alertT = 240;
        if (alertCd <= 0) { alertCd = 900; Sfx("alert", -4f); Say("Your forces are under attack!"); }
    }
    void FloatText(Vector2 pos, string s, Color col)
    {
        floats.Add(new FloatT { pos = pos, s = s, col = col, t0 = Time.unscaledTime });
        if (floats.Count > 40) floats.RemoveAt(0);
    }
    void SpawnRing(Vector2 p, float big)
    {
        var rf = new Fx { ring = true, a = p, l = 14, m = 14, big = big };
        rf.go = InstantiateVisual("ring", ToWorld(p, 0.08f), Quaternion.identity);
        fx.Add(rf);
    }
    static bool IsErr(string s)
    {
        return s.StartsWith("Not enough") || s.StartsWith("Cannot") || s.StartsWith("Queue") || s.StartsWith("Army") || s.Contains(" costs ") || s.StartsWith("Your forces");
    }

    void AutoWork(E u)
    {
        var n = NearNode(u, u.lastRes);
        if (n == null) n = NearNode(u, u.lastRes == "gold" ? "tree" : "gold");
        if (n != null) u.o = new Order { k = "gather", n = n, m = u.carry > 0 ? "ret" : "go" };
    }

    void AddPing(Vector2 p, int kind)
    {
        pings.Add(new Ping { pos = p, kind = kind, t0 = Time.unscaledTime });
        if (pings.Count > 30) pings.RemoveAt(0);
    }

    bool ToScr(Vector2 mapPos, float y, out Vector2 o)
    {
        Vector3 p = rtsCam.WorldToScreenPoint(ToWorld(mapPos, y));
        o = new Vector2(p.x, Screen.height - p.y);
        return p.z > 0f;
    }
    static Vector2 Rot(Vector2 v, float deg)
    {
        float r = deg * Mathf.Deg2Rad, cs = Mathf.Cos(r), sn = Mathf.Sin(r);
        return new Vector2(v.x * cs - v.y * sn, v.x * sn + v.y * cs);
    }
    void Line(Vector2 a, Vector2 b, Color c, float w)
    {
        float len = Vector2.Distance(a, b); if (len < 1f) return;
        Matrix4x4 m = GUI.matrix;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg, a);
        Fill(new Rect(a.x, a.y - w * 0.5f, len, w), c);
        GUI.matrix = m;
    }
    void Arrow(Vector2 a, Vector2 b, Color c, float w, float head)
    {
        Line(a, b, c, w);
        Vector2 back = (a - b).normalized * head;
        Line(b, b + Rot(back, 28f), c, w); Line(b, b + Rot(back, -28f), c, w);
    }
    void CrossX(Vector2 c, float r, Color col, float w)
    {
        Line(c + new Vector2(-r, -r), c + new Vector2(r, r), col, w);
        Line(c + new Vector2(r, -r), c + new Vector2(-r, r), col, w);
    }
    void Brackets(Vector2 c, float r, Color col, float w)
    {
        float l = r * 0.45f;
        for (int i = 0; i < 4; i++)
        {
            float sx = (i == 0 || i == 3) ? -1f : 1f, sy = i < 2 ? -1f : 1f;
            Vector2 p = c + new Vector2(sx * r, sy * r);
            Line(p, p + new Vector2(-sx * l, 0f), col, w); Line(p, p + new Vector2(0f, -sy * l), col, w);
        }
    }
    void Marker(Vector2 s, int kind, float k, float bob, float alpha)
    {
        Color green = C("5cff6a", alpha), red = C("ff4a3a", alpha), goldCol = C("ffd24a", alpha);
        switch (kind)
        {
            case 0: Arrow(s + new Vector2(0f, -26f * k - bob), s + new Vector2(0f, -5f * k), green, 2.5f * k, 8f * k); break;
            case 1: Dot(s.x, s.y, (11f + bob * 0.4f) * k, new Color(1f, 0.25f, 0.2f, 0.22f * alpha)); CrossX(s, 7f * k, red, 2.5f * k); break;
            case 2: Brackets(s, (15f + bob * 0.5f) * k, red, 2.2f * k); break;
            case 3: Arrow(s + new Vector2(0f, -26f * k - bob), s + new Vector2(0f, -5f * k), goldCol, 2.5f * k, 8f * k); break;
        }
    }

    void DrawOrderOverlays()
    {
        float k = Mathf.Max(1f, scale);
        float bob = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f)) * 5f * k;

        int count = 0;
        foreach (var u in sel)
        {
            if (!u.isu || u.hp <= 0 || u.o == null) continue;
            if (++count > 40) break;
            var o = u.o; Vector2 dest; Color col; int kind;
            switch (o.k)
            {
                case "move": dest = o.pos; col = C("5cff6a"); kind = 0; break;
                case "amove": dest = o.pos; col = C("ff5a3a"); kind = 1; break;
                case "ground": dest = o.pos; col = C("ff9a3a"); kind = 1; break;
                case "atk": if (o.t == null || o.t.hp <= 0) continue; dest = o.t.pos; col = C("ff4a3a"); kind = 2; break;
                case "gather":
                    if (o.m == "ret") { var bs = DropOff(u); if (bs == null) continue; dest = bs.pos; col = C("ffd24a"); kind = -1; }
                    else { if (o.n == null) continue; dest = o.n.pos; col = C("ffd24a"); kind = 3; }
                    break;
                default: continue;
            }
            Vector2 a, b;
            if (!ToScr(u.pos, u.air ? AirHeight(u) : 0.3f, out a) || !ToScr(dest, 0.2f, out b)) continue;
            col.a = 0.55f; Arrow(a, b, col, 1.6f * k, 9f * k);
            if (kind >= 0) Marker(b, kind, k, bob, 0.95f);
        }

        if (sel.Count > 0 && !sel[0].isu && sel[0].team == 0 && sel[0].rally.HasValue)
        {
            Vector2 a, b;
            if (ToScr(sel[0].pos, 0.4f, out a) && ToScr(sel[0].rally.Value, 0.2f, out b)) Arrow(a, b, C("6f9bff", 0.6f), 1.6f * k, 9f * k);
        }

        for (int i = 0; i < pings.Count; i++)
        {
            var pg = pings[i]; float age = Time.unscaledTime - pg.t0; if (age > 0.9f) continue;
            Vector2 s; if (!ToScr(pg.pos, 0.1f, out s)) continue;
            float f = age / 0.9f, al = 1f - f;
            if (pg.kind == 1) { Dot(s.x, s.y, (10f + f * 34f) * k, new Color(1f, 0.25f, 0.2f, 0.28f * al)); CrossX(s, (7f + f * 6f) * k, C("ff4a3a", al), 3f * k); }
            else if (pg.kind == 2) Brackets(s, (30f - f * 16f) * k, C("ff4a3a", al), 2.5f * k);
            else Marker(s, pg.kind == 3 ? 3 : 0, k, f * 10f * k, al);
        }

        if (!inMenu && (mode == "amove" || mode == "move" || mode == "agnd"))
        {
            Vector2 mp = vmouse * scale;
            if (!OverHud(mp))
            {
                if (mode == "agnd") { Dot(mp.x, mp.y, 22f * k, new Color(1f, 0.6f, 0.2f, 0.25f)); Brackets(mp, 18f * k, C("ffa040"), 2.5f * k); Txt(new Rect(mp.x + 22f * k, mp.y - 8f * k, 160f, 20f), "Attack ground", sSmall, C("ffc890")); }
                else if (mode == "amove") { Dot(mp.x, mp.y, 15f * k, new Color(1f, 0.25f, 0.2f, 0.25f)); CrossX(mp, 9f * k, C("ff4a3a"), 2.5f * k); Txt(new Rect(mp.x + 16f * k, mp.y - 8f * k, 140f, 20f), "Attack-move", sSmall, C("ff9a8a")); }
                else { Arrow(mp + new Vector2(0f, -28f * k), mp + new Vector2(0f, -6f * k), C("5cff6a"), 2.5f * k, 8f * k); Txt(new Rect(mp.x + 14f * k, mp.y - 22f * k, 140f, 20f), "Move", sSmall, C("9cffa4")); }
            }
        }

        foreach (var u in units)
        {
            Vector2 at;
            if (u.type == "hero" && u.hp > 0 && ToScr(u.pos, 3.3f, out at)) Txt(new Rect(at.x - 40f, at.y - 10f, 80f, 20f), "Lv " + HeroLevel(u.team), sBar, C("ffd23f"));
            if (u.stun > 0 && ToScr(u.pos, AirHeight(u) + 2.2f, out at)) Txt(new Rect(at.x - 30f, at.y - 10f, 60f, 20f), "* * *", sBar, C("9fd8ff"));
            if (u.team != 0 || u.type != "peasant" || u.o != null || u.hp <= 0 || u.idleT < 45) continue;
            Vector2 s; if (!ToScr(u.pos, 1.5f, out s)) continue;
            Txt(new Rect(s.x - 20f, s.y - 10f, 40f, 20f), "zZ", sBar, C("ffd24a"));
        }
    }

    bool OkSpot(Vector2 p, string type, int team = 0)
    {
        float mine = BLD[type].r;
        if (p.x < 30 || p.x > W - 30 || p.y < 30 || p.y > MAP_H - 30) return false;
        foreach (var b in blds) if (Vector2.Distance(b.pos, p) < b.r + mine + 22 || (b.team != team && Vector2.Distance(b.pos, p) < 170)) return false;
        foreach (var n in nodes) if (Vector2.Distance(n.pos, p) < n.r + mine + 6) return false;
        return true;
    }
    void StartBuild(string type)
    {
        var c = BLD[type];
        if (!AnyPeasant()) { Say("You need a Peasant to build."); return; }
        if (gold < c.g || wood < c.w) { Say(NAMES[type] + " costs " + c.g + " gold and " + c.w + " wood."); return; }
        buildType = type; mode = "build"; buildMenu = false; Say("Click ground to place " + NAMES[type].ToLower() + ". Esc cancels.");
    }
    void StartAM() { foreach (var s in sel) if (s.isu) { mode = "amove"; Say("Click where to attack-move."); return; } }

    // filter: a team number, -1 anyone, -2 anyone who is not yours
    static bool Picks(int filter, int team) { return filter == -1 || (filter == -2 ? team != 0 : team == filter); }

    E RayPickEntity(int teamFilter)
    {
        if (rtsCam == null) return null;
        Ray ray = rtsCam.ScreenPointToRay(GetMouseScreenPos());
        RaycastHit hit;
        if (Physics.Raycast(ray, out hit, 250f))
        {
            E found;
            if (colliderToEntity.TryGetValue(hit.collider, out found) && Picks(teamFilter, found.team) && found.hp > 0)
                return found;
        }
        E best = null;
        float bestDist = float.MaxValue;
        foreach (var u in units)
        {
            if (!Picks(teamFilter, u.team) || u.hp <= 0) continue;
            float d = Vector2.Distance(u.pos, mouseMap);
            if (d < u.r + 12f && d < bestDist) { bestDist = d; best = u; }
        }
        foreach (var b in blds)
        {
            if (!Picks(teamFilter, b.team) || b.hp <= 0) continue;
            float d = Vector2.Distance(b.pos, mouseMap);
            if (d < b.r + 6f && d < bestDist) { bestDist = d; best = b; }
        }
        return best;
    }

    N RayPickNode()
    {
        if (rtsCam != null)
        {
            Ray ray = rtsCam.ScreenPointToRay(GetMouseScreenPos());
            RaycastHit hit;
            if (Physics.Raycast(ray, out hit, 250f))
            {
                N found;
                if (colliderToNode.TryGetValue(hit.collider, out found) && found.amt > 0) return found;
            }
        }
        N best = null;
        float bestScore = float.MaxValue;
        Vector2 scrMouse = GetMouseScreenPos();
        scrMouse.y = Screen.height - scrMouse.y;
        float scrPad = 26f * Mathf.Max(1f, scale);

        foreach (var m in nodes)
        {
            if (m.amt <= 0) continue;
            float mapDist = Vector2.Distance(m.pos, mouseMap);
            bool inMap = mapDist <= m.r + 26f;
            bool inScr = false;
            if (rtsCam != null)
            {
                Vector2 sp;
                if (ToScr(m.pos, 0.8f, out sp) && Vector2.Distance(sp, scrMouse) <= scrPad)
                    inScr = true;
            }
            if ((inMap || inScr) && mapDist < bestScore)
            {
                bestScore = mapDist;
                best = m;
            }
        }
        return best;
    }

    void OrderTo(Vector2 p, bool am, bool pick = true)
    {
        var us = sel.FindAll(s => s.isu);
        if (us.Count == 0)
        {
            var sb = sel.Count > 0 && sel[0].team == 0 && !sel[0].isu && TRAINS[sel[0].type].Length > 0 ? sel[0] : null;
            if (sb == null) return;
            sb.rally = p; sb.rallyNode = pick ? RayPickNode() : null;
            Say(sb.rallyNode != null ? "Rally point set on resource." : "Rally point set.");
            SpawnRing(p, 0f);
            Sfx("order", -6f);
            return;
        }
        if (!am && pick)
        {
            var site = RayPickEntity(0);
            var workers = us.FindAll(x => x.type == "peasant");
            if (site != null && !site.isu && ReturnCargo(workers, site)) { SpawnRing(site.pos, 0f); Sfx("order", -6f); return; }
            if (site != null && !site.isu && workers.Count > 0 && (site.build > 0 || site.hp < site.mhp))
            {
                SendToBuild(workers, site); SpawnRing(site.pos, 0f); Sfx("order", -6f);
                Say(site.build > 0 ? "Resuming construction." : "Repairing. Costs lumber.");
                return;
            }
        }
        E t = (am || !pick) ? null : RayPickEntity(-2);
        bool queued = Event.current != null && Event.current.shift;
        N n = (!am && pick && t == null) ? RayPickNode() : null;
        int rows = (us.Count + 4) / 5;
        for (int i = 0; i < us.Count; i++)
        {
            var u = us[i]; var before = u.o; var beforeAm = u.am; u.am = null; u.hold = false; u.stuckT = 0; u.resume = null;
            int col = i % 5 - Mathf.Min(us.Count, 5) / 2;
            int row = i / 5 - rows / 2;
            Vector2 tp = p + new Vector2(col, row) * 16f;
            tp = new Vector2(Mathf.Clamp(tp.x, u.r, W - u.r), Mathf.Clamp(tp.y, u.r, MAP_H - u.r));
            if (u.type == "priest") u.o = new Order { k = am ? "amove" : "move", pos = tp };
            else if (t != null && (!t.air || T[u.type].aa)) u.o = new Order { k = "atk", t = t };
            else if (n != null && u.type == "peasant") { u.gt = 0; u.o = new Order { k = "gather", n = n, m = u.carry > 0 ? "ret" : "go" }; }
            else u.o = new Order { k = am || t != null ? "amove" : "move", pos = tp }; // cannot hit flyers: advance ready to fight
            u.autoWork = u.type == "peasant" && u.o.k == "gather";
            if (queued && before != null) { u.next.Add(u.o); u.o = before; u.am = beforeAm; }
            else u.next.Clear();
        }
        int pk = 0; Vector2 pp = p;
        if (am) pk = 1; else if (t != null) { pk = 2; pp = t.pos; } else if (n != null) { pk = 3; pp = n.pos; }
        AddPing(pp, pk);
        SpawnRing(p, 0f);
        Sfx("order", -6f);
    }

    void ShowMenu(string m) { menuMode = m; inMenu = true; showSettings = false; if (console) ToggleConsole(); if (m == "main") over = false; }
    void CloseMenu() { inMenu = false; simSpeed = gameSpeed; }
    void StartGame() { StartMatch(mapIndex, campaign); }
    void MenuBack()
    {
        if (menuMode == "load") return;
        if (showSettings) showSettings = false;
        else if (menuMode == "pause") CloseMenu();
        else if (menuMode == "campaign" || menuMode == "skirmish") menuMode = "single";
        else menuMode = "main";
    }
    void ToggleConsole()
    {
        if (Time.unscaledTime - lastToggle < 0.2f) return; lastToggle = Time.unscaledTime;
        console = !console; if (console) { conText = ""; focusCon = true; } else GUI.FocusControl("");
    }

    float hudY, cardX;
    string tipText = "";

    void Fit()
    {
        scale = Mathf.Max(0.5f, Mathf.Min(Screen.height / BASE_H, Screen.width / BASE_W));
        UW = Screen.width / scale; UH = Screen.height / scale;
    }
    Matrix4x4 UiMat() { return Matrix4x4.Scale(new Vector3(scale, scale, 1f)); }

    static Texture2D MakeTex(int w, int h, Func<int, int, Color> f)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
        var px = new Color[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = f(x, y);
        t.SetPixels(px); t.Apply(); return t;
    }
    static float Hs(int x, int y, int s)
    {
        int h = x * 374761393 + y * 668265263 + s * 144665;
        h = (h ^ (h >> 13)) * 1274126177; h ^= h >> 16;
        return (h & 0xffff) / 65535f;
    }
    static Texture2D Bevel(Color fill, Color hi, Color lo, Color edge)
    {
        return MakeTex(12, 12, (x, y) =>
        {
            if (x == 0 || y == 0 || x == 11 || y == 11) return edge;
            if (y == 10 || x == 1) return hi;
            if (y == 1 || x == 10) return lo;
            return fill;
        });
    }

    void Styles()
    {
        if (sLbl != null) return;
        sLbl = new GUIStyle(GUI.skin.label) { fontSize = 13, richText = true }; sLbl.normal.textColor = C("e8e3d2");
        sSmall = new GUIStyle(sLbl) { fontSize = 11 };
        sWrap = new GUIStyle(sLbl) { fontSize = 12, wordWrap = true };
        sWrapC = new GUIStyle(sWrap) { alignment = TextAnchor.UpperCenter };
        sCtr = new GUIStyle(sLbl) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        sHot = new GUIStyle(sLbl) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerRight };
        sBar = new GUIStyle(sLbl) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        sRes = new GUIStyle(sLbl) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
        sFloat = new GUIStyle(sLbl) { fontSize = 17, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        sTitle = new GUIStyle(sLbl) { fontSize = 17, fontStyle = FontStyle.Bold };
        sBig = new GUIStyle(GUI.skin.label) { fontSize = 72, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, richText = true };
        sHuge = new GUIStyle(sBig) { fontSize = 46 };
        sCon = new GUIStyle(sLbl) { fontSize = 13 };
        sNone = new GUIStyle();

        texStone = MakeTex(64, 64, (x, y) =>
        {
            float n = Hs(x, y, 1) * 0.05f + Hs(x / 4, y / 4, 2) * 0.05f + Hs(x / 16, y / 16, 5) * 0.04f;
            float seam = (x % 32 == 0 || y % 16 == 0) ? -0.04f : 0f;
            float b = 0.16f + n + seam;
            return new Color(b * 1.05f, b, b * 0.88f, 1f);
        });
        texDark = MakeTex(64, 64, (x, y) => { float b = 0.065f + Hs(x, y, 3) * 0.035f; return new Color(b * 1.06f, b, b * 0.88f, 1f); });
        texGoldTrim = MakeTex(32, 8, (x, y) =>
        {
            float shine = 1f - Mathf.Abs(y - 3.5f) / 4f;
            return Color.Lerp(C("6e4e18"), C("f5cf6b"), shine * 0.85f);
        });
        texDot = MakeTex(32, 32, (x, y) => { float dx = x - 15.5f, dy = y - 15.5f; return new Color(1f, 1f, 1f, Mathf.Clamp01(16f - Mathf.Sqrt(dx * dx + dy * dy))); });
        texBtn = Bevel(C("3b3322"), C("7a6740"), C("1b160d"), C("0a0805"));
        texBtnHi = Bevel(C("5a4b2c"), C("b09554"), C("2a2314"), C("0a0805"));
        texBtnDn = Bevel(C("2a2417"), C("15110a"), C("4a3f26"), C("0a0805"));
        texBtnOn = Bevel(C("6b5218"), C("e0b858"), C("3a2c0c"), C("0a0805"));

        sBtn = new GUIStyle(GUI.skin.button) { fontSize = 14, fontStyle = FontStyle.Bold, border = new RectOffset(2, 2, 2, 2) };
        sBtn.normal.background = texBtn; sBtn.hover.background = texBtnHi; sBtn.active.background = texBtnDn; sBtn.focused.background = texBtn;
        sBtn.onNormal.background = texBtnOn; sBtn.onHover.background = texBtnOn; sBtn.onActive.background = texBtnDn; sBtn.onFocused.background = texBtnOn;
        sBtn.normal.textColor = C("f2e4b0"); sBtn.hover.textColor = Color.white; sBtn.active.textColor = C("c9b070"); sBtn.focused.textColor = C("f2e4b0");
        sBtn.onNormal.textColor = Color.white; sBtn.onHover.textColor = Color.white; sBtn.onActive.textColor = Color.white; sBtn.onFocused.textColor = Color.white;
    }

    void Fill(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = Color.white; }
    void Frame(Rect r, Color c, float t)
    {
        Fill(new Rect(r.x, r.y, r.width, t), c); Fill(new Rect(r.x, r.yMax - t, r.width, t), c);
        Fill(new Rect(r.x, r.y, t, r.height), c); Fill(new Rect(r.xMax - t, r.y, t, r.height), c);
    }
    void Tile(Rect r, Texture2D tex, Color tint)
    {
        GUI.color = tint; GUI.DrawTextureWithTexCoords(r, tex, new Rect(0f, 0f, r.width / tex.width, r.height / tex.height)); GUI.color = Color.white;
    }
    void Dot(float cx, float cy, float rad, Color c)
    {
        GUI.color = c; GUI.DrawTexture(new Rect(cx - rad, cy - rad, rad * 2f, rad * 2f), texDot); GUI.color = Color.white;
    }
    void Panel(Rect r)
    {
        Tile(r, texStone, Color.white);
        Frame(r, C("0a0805"), 2f);
        Frame(new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f), C("a88338"), 1.5f);
        Fill(new Rect(r.x + 3f, r.y + 3f, r.width - 6f, 2f), C("e6c16a", 0.35f));
    }
    void Inset(Rect r) { Fill(r, C("060807")); Frame(r, C("7a5d28"), 1.5f); }
    void Txt(Rect r, string s, GUIStyle st, Color col, bool shadow = true)
    {
        Color old = st.normal.textColor;
        if (shadow) { st.normal.textColor = new Color(0f, 0f, 0f, 0.90f * col.a); GUI.Label(new Rect(r.x + 1.2f, r.y + 1.2f, r.width, r.height), s, st); }
        st.normal.textColor = col; GUI.Label(r, s, st); st.normal.textColor = old;
    }
    void Bar(Rect r, float ratio, Color c, string label)
    {
        Fill(r, C("060807"));
        float w = (r.width - 2f) * Mathf.Clamp01(ratio);
        Fill(new Rect(r.x + 1f, r.y + 1f, w, r.height - 2f), c);
        Fill(new Rect(r.x + 1f, r.y + 1f, w, (r.height - 2f) * 0.42f), new Color(1f, 1f, 1f, 0.22f));
        Frame(r, C("000000"), 1f);
        if (label != null) Txt(r, label, sBar, Color.white);
    }
    void Lbl(Rect r, string s, GUIStyle st = null) { GUI.Label(r, s, st ?? sLbl); }
    bool Btn(float x, float y, float w, float h, string t) { if (GUI.Button(new Rect(x, y, w, h), t, sBtn)) { Sfx("click", -6f); return true; } return false; }
    bool ShowBar(E e) { return hbMode == 0 ? e.hp < e.mhp : hbMode == 1; }
    static Color HpCol(float r) { return r > 0.5f ? new Color(0.25f, 0.85f, 0.3f) : r > 0.25f ? new Color(0.95f, 0.8f, 0.2f) : new Color(0.9f, 0.2f, 0.18f); }
    Color TeamCol(int t)
    {
        if (t == 2) return C("8c8c84");
        if (theme != null && theme.teamColors != null && t < theme.teamColors.Length) return theme.teamColors[t];
        return t == 0 ? C("2b63d1") : C("cc2e29");
    }

    Texture2D GenerateProceduralIcon(string k)
    {
        Color bg = IconCol(k);
        Color hi = Color.Lerp(bg, Color.white, 0.35f);
        Color lo = Color.Lerp(bg, Color.black, 0.52f);
        Color accent = C("f5d26b");

        return MakeTex(48, 48, (x, y) =>
        {
            float nx = (x - 23.5f) / 23.5f;
            float ny = (y - 23.5f) / 23.5f;
            float dist = Mathf.Sqrt(nx * nx + ny * ny);
            Color c = Color.Lerp(hi, lo, Mathf.Clamp01(dist * 0.85f));
            c *= 0.94f + Hs(x, y, 7) * 0.12f;

            if (x <= 1 || y <= 1 || x >= 46 || y >= 46) return C("1a1409");
            if (x == 2 || y == 2 || x == 45 || y == 45) return C("b58c38");

            switch (k)
            {
                case "hero": // a crown
                    if (Mathf.Abs(nx) < 0.5f && ny > -0.3f && ny < 0.05f + (Mathf.Abs(nx) < 0.1f || Mathf.Abs(nx) > 0.35f ? 0.4f : 0f)) c = accent;
                    break;
                case "peasant":
                    if (Mathf.Abs(nx + ny) < 0.11f && Mathf.Abs(nx) < 0.55f) c = C("8a5a2b");
                    if (ny > 0.22f && ny < 0.55f && Mathf.Abs(nx) < 0.52f) c = C("c8d2dc");
                    break;
                case "footman":
                    if (Mathf.Abs(nx) < 0.44f && ny > -0.52f && ny < 0.48f - Mathf.Abs(nx) * 0.5f)
                        c = (Mathf.Abs(nx) < 0.08f || Mathf.Abs(ny) < 0.08f) ? accent : C("3868c8");
                    break;
                case "rifleman":
                    if (Mathf.Abs(nx - ny * 0.9f) < 0.09f && Mathf.Abs(nx) < 0.62f) c = C("5a381d");
                    if (nx > 0.30f && ny > 0.30f && dist < 0.72f) c = C("ffcf56");
                    break;
                case "sorceress":
                    if (dist < 0.44f) c = C("a84dff");
                    if (dist < 0.24f) c = C("f2d6ff");
                    break;
                case "priest":
                    if ((Mathf.Abs(nx) < 0.13f && Mathf.Abs(ny) < 0.56f) || (Mathf.Abs(ny - 0.12f) < 0.13f && Mathf.Abs(nx) < 0.44f))
                        c = C("ffe97a");
                    break;
                case "mortar":
                    if (dist < 0.46f && ny < 0.15f) c = C("2d3138");
                    if (Mathf.Abs(nx - 0.24f) < 0.14f && ny > 0.15f && ny < 0.52f) c = C("ff7b24");
                    break;
                case "gryphon":
                    if (Mathf.Abs(ny - Mathf.Abs(nx) * 0.45f) < 0.18f && Mathf.Abs(nx) < 0.66f) c = C("e8f2ff");
                    if (Mathf.Abs(nx) < 0.14f && Mathf.Abs(ny) < 0.48f) c = C("5ce1ff");
                    break;
                case "dragonhawk":
                    if (Mathf.Abs(ny + Mathf.Abs(nx) * 0.35f) < 0.22f && Mathf.Abs(nx) < 0.68f) c = C("ff5a2a");
                    if (dist < 0.26f) c = C("ffd24a");
                    break;
                case "townhall":
                    if (Mathf.Abs(nx) < 0.52f && ny > -0.52f && ny < 0.18f) c = C("b5afa2");
                    if (ny >= 0.18f && ny < 0.58f && Mathf.Abs(nx) < (0.62f - (ny - 0.18f) * 1.4f)) c = C("3a6cd4");
                    break;
                case "barracks":
                    if (Mathf.Abs(nx) < 0.54f && ny > -0.52f && ny < 0.12f) c = C("8a8f96");
                    if (ny >= 0.12f && ny < 0.44f && Mathf.Abs(nx) < 0.60f) c = C("4a3219");
                    break;
                case "aviary":
                    if (Mathf.Abs(nx) < 0.28f && ny > -0.52f && ny < 0.26f) c = C("c4beb0");
                    if (ny >= 0.26f && ny < 0.64f && Mathf.Abs(nx) < (0.44f - (ny - 0.26f))) c = C("4eb8e8");
                    break;
                case "farm": case "lumbermill": case "tower": case "smithy": case "chapel":
                    if (Mathf.Abs(nx) < (k == "tower" ? 0.22f : 0.45f) && ny > -0.52f && ny < 0.15f) c = C(k == "farm" ? "d8b25a" : k == "smithy" ? "60646c" : "b5afa2");
                    if (ny >= 0.15f && ny < 0.55f && Mathf.Abs(nx) < 0.56f - (ny - 0.15f) * (k == "tower" ? 0.4f : 1.3f)) c = C(k == "lumbermill" ? "8a5a2e" : k == "smithy" ? "ff8a2a" : "3a6cd4");
                    break;
                case "build":
                    if (Mathf.Abs(nx + ny) < 0.09f && Mathf.Abs(nx) < 0.45f) c = C("c9965a");
                    if (Mathf.Abs(nx - ny) < 0.2f && nx > 0.08f && nx < 0.42f) c = C("d8dee8");
                    break;
                case "weapons":
                    if (Mathf.Abs(nx - ny) < 0.1f && Mathf.Abs(nx) < 0.52f) c = C("e8eef8");
                    if (Mathf.Abs(nx + ny + 0.45f) < 0.09f && Mathf.Abs(nx - ny) < 0.4f) c = C("f4bc38");
                    break;
                case "armor":
                    if (ny > -0.52f && ny < 0.45f && Mathf.Abs(nx) < 0.45f - Mathf.Max(0f, -ny - 0.05f)) c = C("c3ccd8");
                    break;
                case "move":
                    if (Mathf.Abs(nx) < 0.12f && ny > -0.45f && ny < 0.35f) c = C("7aff86");
                    if (ny >= 0.05f && ny < 0.48f && Mathf.Abs(nx) < (0.46f - ny)) c = C("7aff86");
                    break;
                case "stop":
                    if (Mathf.Abs(nx) < 0.38f && Mathf.Abs(ny) < 0.38f) c = C("ff6b5e");
                    break;
                case "hold":
                    if (Mathf.Abs(nx) < 0.40f && ny > -0.46f && ny < 0.44f - Mathf.Abs(nx) * 0.45f) c = C("8bb8ff");
                    break;
                case "attack":
                    if ((Mathf.Abs(nx - ny) < 0.11f || Mathf.Abs(nx + ny) < 0.11f) && Mathf.Abs(nx) < 0.54f && Mathf.Abs(ny) < 0.54f)
                        c = C("ffe48a");
                    break;
            }
            c.a = 1f;
            return c;
        });
    }

    Texture2D IconTex(string key)
    {
        Texture2D t;
        if (!icons.TryGetValue(key, out t))
        {
            t = Resources.Load<Texture2D>("HollowmereIcons/" + key);
            if (t == null) t = GenerateProceduralIcon(key);
            icons[key] = t;
        }
        return t;
    }
    static string Glyph(string k)
    {
        switch (k)
        {
            case "peasant": return "Pe"; case "hero": return "Ch"; case "footman": return "Fm"; case "rifleman": return "Rf"; case "sorceress": return "So";
            case "priest": return "Pr"; case "mortar": return "Mt"; case "gryphon": return "Gr"; case "dragonhawk": return "Dh";
            case "farm": return "Fa"; case "lumbermill": return "Lm"; case "tower": return "Tw"; case "smithy": return "Bs"; case "chapel": return "Ch"; case "build": return "Bd"; case "weapons": return "Wp"; case "armor": return "Ar"; case "barracks": return "Ba"; case "aviary": return "Av"; case "townhall": return "TH";
            case "move": return "Mv"; case "stop": return "St"; case "hold": return "Hd"; case "attack": return "At"; case "ground": return "Ag";
            default: return "?";
        }
    }
    static Color IconCol(string k)
    {
        switch (k)
        {
            case "peasant": return C("6e522b"); case "hero": return C("8a6a12"); case "footman": return C("325382"); case "rifleman": return C("386134"); case "sorceress": return C("5b358a");
            case "priest": return C("8c7d3b"); case "mortar": return C("6e441e"); case "gryphon": return C("2d6d8c"); case "dragonhawk": return C("8c2d1c");
            case "farm": return C("6a5a22"); case "lumbermill": return C("54381c"); case "tower": return C("45506a"); case "smithy": return C("4a3a36"); case "chapel": return C("5a5474"); case "build": return C("5a4420"); case "weapons": return C("6a2a2a"); case "armor": return C("2e4666"); case "barracks": return C("4c525c"); case "aviary": return C("5e6873"); case "townhall": return C("66553b");
            case "move": return C("265226"); case "stop": return C("662222"); case "hold": return C("2e3a66"); case "attack": return C("732a1d"); case "ground": return C("8a4a14");
            default: return C("444444");
        }
    }
    void DrawIcon(Rect r, string key, bool on)
    {
        var t = IconTex(key);
        if (t != null)
        {
            GUI.color = on ? Color.white : new Color(.42f, .42f, .42f, 1f);
            GUI.DrawTexture(r, t, ScaleMode.StretchToFill, true);
            GUI.color = Color.white;
            return;
        }
        Color c = IconCol(key); if (!on) c *= 0.4f; c.a = 1f;
        Fill(r, c);
        Txt(r, Glyph(key), sCtr, on ? C("fff4cc") : C("8a8a80"));
    }

    void OnGUI()
    {
        var e = Event.current; Fit(); Styles();
        vmouse = e.mousePosition / scale;
        if (dragOn) dragB = e.mousePosition;

        if (e.type == EventType.KeyDown)
        {
            if (e.character == '`') e.Use();
            if (inMenu) { if (e.keyCode == KeyCode.Escape) { MenuBack(); e.Use(); } }
            else if (consoleOk && (e.keyCode == KeyCode.BackQuote || e.keyCode == KeyCode.F1)) { ToggleConsole(); e.Use(); }
            else if (console && e.keyCode == KeyCode.Escape) { ToggleConsole(); e.Use(); }
        }

        if (!inMenu) DrawWorldOverlays();

        if (dragOn && Vector2.Distance(dragA, dragB) >= 6f)
        {
            Vector2 mn = Vector2.Min(dragA, dragB), mx = Vector2.Max(dragA, dragB);
            Rect box = new Rect(mn.x, mn.y, mx.x - mn.x, mx.y - mn.y);
            Fill(box, new Color(0.45f, 1f, 0.55f, 0.14f));
            Frame(box, C("7aff8c"), 1.5f);
        }

        DrawUI(e);
        if (e.type == EventType.Used || inMenu || over) return;
        if (e.type == EventType.MouseDown || e.type == EventType.MouseUp) HandleMouse(e);
        else if (e.type == EventType.KeyDown && !(console && GUI.GetNameOfFocusedControl() == "con")) HandleKey(e);
    }

    bool OverHud(Vector2 screenGuiPos)
    {
        Vector2 g = screenGuiPos / scale;
        return g.y >= UH - HUD_H || g.y < TOP_H || (console && g.y < 214f);
    }

    void HandleMouse(Event e)
    {
        if (e.type == EventType.MouseDown)
        {
            if (OverHud(e.mousePosition)) return;
            if (e.button == 1)
            {
                if (mode != "") { mode = ""; Say(""); }
                else OrderTo(mouseMap, false);
                e.Use();
            }
            else if (e.button == 0)
            {
                if (mode == "build")
                {
                    PlaceBuilding(mouseMap);
                }
                else if (mode == "amove") { OrderTo(mouseMap, true); mode = ""; Say(""); }
                else if (mode == "agnd") { OrderGround(mouseMap); mode = ""; }
                else if (mode == "bolt") TargetBolt();
                else if (mode == "patrol") { Patrol(mouseMap); mode = ""; Say(""); }
                else if (mode == "move") { OrderTo(mouseMap, false, false); mode = ""; Say(""); }
                else { dragOn = true; dragA = dragB = e.mousePosition; }
                e.Use();
            }
        }
        else if (e.button == 0 && dragOn)
        {
            dragOn = false; dragB = e.mousePosition;
            if (!e.shift) sel.Clear();
            if (Vector2.Distance(dragA, dragB) < 6f)
            {
                var hit = RayPickEntity(0);
                if (hit != null)
                {
                    bool dbl = lastClickType == hit.type && Time.unscaledTime - lastClickT < 0.35f;
                    lastClickT = Time.unscaledTime; lastClickType = hit.type;
                    if (dbl && hit.isu) SelectSameType(hit.type);
                    else if (dbl) { sel.Clear(); sel.AddRange(blds.FindAll(x => x.team == 0 && x.type == hit.type)); }
                    else if (e.shift && sel.Contains(hit)) sel.Remove(hit);
                    else sel.Add(hit);
                }
                else lastClickType = "";
            }
            else if (rtsCam != null)
            {
                var rc = Rect.MinMaxRect(Mathf.Min(dragA.x, dragB.x), Mathf.Min(dragA.y, dragB.y), Mathf.Max(dragA.x, dragB.x), Mathf.Max(dragA.y, dragB.y));
                foreach (var u in units)
                {
                    if (u.team != 0 || sel.Contains(u)) continue;
                    Vector3 sp = rtsCam.WorldToScreenPoint(ToWorld(u.pos, AirHeight(u)));
                    if (sp.z > 0f && rc.Contains(new Vector2(sp.x, Screen.height - sp.y))) sel.Add(u);
                }
            }
            if (sel.Count > 0) Sfx("select", -6f);
            e.Use();
        }
    }

    void HandleKey(Event e)
    {
        bool ctl = e.control || e.command;
        if (BuildMenuKey(e.keyCode)) { e.Use(); return; }
        if (e.keyCode >= KeyCode.Alpha1 && e.keyCode <= KeyCode.Alpha9) { ControlGroup(e.keyCode - KeyCode.Alpha0, ctl); e.Use(); return; }
        switch (e.keyCode)
        {
            case KeyCode.Period: SelectIdlePeasant(); break;
            case KeyCode.Backspace: if (alertPos != Vector2.zero) camFocus = ToWorld(alertPos); break;
            case KeyCode.F4: hbMode = (hbMode + 1) % 3; SaveSettings(); break;
            case KeyCode.Q: Hotkey(0); break; case KeyCode.W: Hotkey(1); break; case KeyCode.E: Hotkey(2); break;
            case KeyCode.R: Hotkey(3); break; case KeyCode.T: Hotkey(4); break;
            case KeyCode.B: buildMenu = true; mode = ""; break;
            case KeyCode.A: StartAM(); break; case KeyCode.M: StartMove(); break; case KeyCode.G: StartGround(); break;
            case KeyCode.S: StopSel(); break; case KeyCode.H: HoldSel(); break;
            case KeyCode.F8: SelectIdlePeasant(); break;
            case KeyCode.F2: SelectArmy(); break;
            case KeyCode.P: if (sel.Exists(s => s.isu)) { mode = "patrol"; Say("Click the far end of the patrol."); } break;
            case KeyCode.Escape: if (mode != "") { mode = ""; Say(""); } else ShowMenu("pause"); break;
        }
    }

    void DrawWorldOverlays()
    {
        if (rtsCam == null) return;
        DrawOrderOverlays();
        DrawIndicators();
        if (sel.Count > 0 && !sel[0].isu && sel[0].team == 0 && sel[0].rally.HasValue)
        {
            Vector3 rp = rtsCam.WorldToScreenPoint(ToWorld(sel[0].rally.Value, 0f));
            if (rp.z > 0f)
            {
                float x = rp.x, y = Screen.height - rp.y, k = Mathf.Max(1f, scale);
                Fill(new Rect(x - k, y - 22f * k, 2f * k, 22f * k), C("e8e3d2"));
                Fill(new Rect(x + k, y - 22f * k, 13f * k, 9f * k), TeamCol(0));
            }
        }
        for (int i = 0; i < floats.Count; i++)
        {
            var f = floats[i]; float age = Time.unscaledTime - f.t0;
            Vector3 fp = rtsCam.WorldToScreenPoint(ToWorld(f.pos, 1.8f + age * 0.9f));
            if (fp.z <= 0f) continue;
            Color fc = f.col; fc.a = Mathf.Clamp01(1.3f - age);
            Txt(new Rect(fp.x - 50f, Screen.height - fp.y - 12f, 100f, 24f), f.s, sFloat, fc);
        }
    }

    void DrawUI(Event e)
    {
        GUI.matrix = UiMat();
        hudY = UH - HUD_H; cardX = UW - 270f; tipText = "";

        if (!inMenu || menuMode == "pause")
        {
            if (!inMenu) DrawStatus();
            DrawHud(e);
            DrawTopBar();
            if (!inMenu) DrawTip();
        }

        if (over && !inMenu) DrawEnd();
        if (console) DrawConsole(e);
        if (inMenu) DrawMenu();
        GUI.matrix = Matrix4x4.identity;
    }

    void DrawStatus()
    {
        if (status == "") return;
        float w = Mathf.Min(UW - 40f, 520f);
        Rect pill = new Rect((UW - w) * 0.5f, hudY - 40f, w, 28f);
        Fill(pill, new Color(0.04f, 0.04f, 0.03f, 0.84f));
        Frame(pill, IsErr(status) ? C("c94438") : C("9e7b34"), 1.5f);
        Txt(pill, status, sCtr, IsErr(status) ? C("ff857a") : C("f5dc88"));
    }

    void ResIcon(float x, string kind)
    {
        if (kind == "gold") { Dot(x + 9f, 14f, 8.5f, C("6a4c0c")); Dot(x + 9f, 14f, 6.5f, C("f2c744")); Dot(x + 7f, 12f, 2f, C("fff0a8")); }
        else if (kind == "wood") { Fill(new Rect(x + 1f, 7f, 17f, 11f), C("6b4423")); Fill(new Rect(x + 1f, 7f, 4f, 11f), C("c9965a")); Fill(new Rect(x + 7f, 10f, 9f, 1.5f), C("4a2d14")); Fill(new Rect(x + 7f, 14f, 9f, 1.5f), C("4a2d14")); }
        else { Fill(new Rect(x + 3f, 12f, 13f, 8f), C("d7c08a")); Fill(new Rect(x + 1f, 7f, 17f, 6f), C("a33b2e")); Fill(new Rect(x + 8f, 15f, 3f, 5f), C("5a3a1a")); }
    }
    void ResChip(Rect r, string accent)
    {
        Fill(r, C("050607", 0.72f));
        Frame(r, C("6b5426"), 1f);
        Fill(new Rect(r.x + 1f, r.y + 1f, 2f, r.height - 2f), C(accent));
    }
    void DrawTopBar()
    {
        Tile(new Rect(0f, 0f, UW, TOP_H), texDark, Color.white);
        GUI.DrawTexture(new Rect(0f, TOP_H - 2f, UW, 2f), texGoldTrim);
        if (!inMenu)
        {
            if (Btn(6f, 3f, 66f, 22f, "Menu")) ShowMenu("pause");
            int idle = IdlePeasants();
            if (idle > 0 && Btn(78f, 3f, 154f, 22f, "Idle Peasants: " + idle)) SelectIdlePeasant();
        }
        int food = Food(), cap = FoodCap();
        float x = UW - 396f;
        for (int i = 0; i < 3; i++) ResChip(new Rect(x - 6f + i * 112f, 2f, i == 2 ? 130f : 106f, TOP_H - 6f), i == 0 ? "f2c744" : i == 1 ? "7fbf5a" : "c9584a");
        ResIcon(x, "gold"); Txt(new Rect(x + 24f, 3f, 84f, 22f), gold.ToString(), sRes, C("f5d77f")); x += 112f;
        ResIcon(x, "wood"); Txt(new Rect(x + 24f, 3f, 84f, 22f), wood.ToString(), sRes, C("9bd777")); x += 112f;
        ResIcon(x, "food"); Txt(new Rect(x + 24f, 3f, 104f, 22f), food + " / " + cap + (UpkeepPct(0) < 100 ? "  " + UpkeepPct(0) + "%" : ""), sRes, food >= cap ? C("ff7a6e") : C("e8e3d2"));
        Fill(new Rect(x + 24f, TOP_H - 6f, 90f * Mathf.Clamp01(food / (float)Mathf.Max(1, cap)), 1.5f), food >= cap ? C("ff5a4c") : C("8fd46a"));
        int secs = frame / 60;
        Txt(new Rect(UW * 0.5f - 95f, 3f, 190f, 22f), (secs / 60).ToString("00") + ":" + (secs % 60).ToString("00") + "    Slain " + kills, sCtr, C("d4c494"));
    }

    void DrawHud(Event e)
    {
        Tile(new Rect(0f, hudY, UW, HUD_H), texStone, Color.white);
        GUI.DrawTexture(new Rect(0f, hudY, UW, 3f), texGoldTrim);
        Fill(new Rect(0f, hudY + 3f, UW, 2f), C("0a0805"));

        Panel(new Rect(4f, hudY + 7f, 206f, 141f));
        DrawMinimap(new Rect(11f, hudY + 14f, 192f, 120f), e);

        float ix = 216f, iw = cardX - 6f - ix;
        Panel(new Rect(ix, hudY + 7f, iw, 141f));
        DrawInfo(ix, iw);

        Panel(new Rect(cardX - 6f, hudY + 7f, 270f, 141f));
        DrawCommandCard();
    }

    void DrawMinimap(Rect mr, Event e)
    {
        Inset(mr);
        if (env != null && env.MinimapTexture != null) GUI.DrawTexture(new Rect(mr.x + 1f, mr.y + 1f, mr.width - 2f, mr.height - 2f), env.MinimapTexture);
        float sx = mr.width / W, sy = mr.height / MAP_H;


        foreach (var n in nodes)
        {
            float px = mr.x + n.pos.x * sx, py = mr.y + n.pos.y * sy;
            if (n.type == "gold") Dot(px, py, 3.4f, C("ffd24a"));
            else Fill(new Rect(px - 1.2f, py - 1.2f, 2.4f, 2.4f), C("0c240f"));
        }
        foreach (var b in blds)
        {
            float px = mr.x + b.pos.x * sx, py = mr.y + b.pos.y * sy, h = b.type == "townhall" ? 4.8f : 3.2f;
            Fill(new Rect(px - h - 1f, py - h - 1f, h * 2f + 2f, h * 2f + 2f), C("000000"));
            Fill(new Rect(px - h, py - h, h * 2f, h * 2f), TeamCol(b.team));
        }
        foreach (var u in units)
        {
            float px = mr.x + u.pos.x * sx, py = mr.y + u.pos.y * sy;
            Fill(new Rect(px - 1.4f, py - 1.4f, 2.8f, 2.8f), (u.team == 0 && sel.Contains(u)) ? Color.white : TeamCol(u.team));
        }

        if (alertT > 0)
        {
            float ar = 5f + (alertT % 30) / 3f; float ax = mr.x + alertPos.x * sx, ay = mr.y + alertPos.y * sy;
            Frame(new Rect(ax - ar, ay - ar, ar * 2f, ar * 2f), C("ff3b30"), 1.5f);
        }

        if (rtsCam != null)
        {
            bool ok = true;
            Plane gp = new Plane(Vector3.up, Vector3.zero);
            float sw = Screen.width, sh = Screen.height;
            Vector2[] corners = { new Vector2(0f, 0f), new Vector2(sw, 0f), new Vector2(sw, sh), new Vector2(0f, sh) };
            var quad = new Vector2[4];
            for (int i = 0; i < 4; i++)
            {
                Ray ry = rtsCam.ScreenPointToRay(corners[i]); float en;
                if (!gp.Raycast(ry, out en)) { ok = false; break; }
                Vector2 mp = FromWorld(ry.GetPoint(en));
                quad[i] = new Vector2(mr.x + Mathf.Clamp(mp.x, 0f, W) * sx, mr.y + Mathf.Clamp(mp.y, 0f, MAP_H) * sy);
            }
            if (ok) for (int i = 0; i < 4; i++) Line(quad[i], quad[(i + 1) % 4], C("ffffff", 0.92f), 1.2f);
        }

        Vector2 mm = new Vector2(Mathf.Clamp((vmouse.x - mr.x) / sx, 0f, W), Mathf.Clamp((vmouse.y - mr.y) / sy, 0f, MAP_H));
        if (e.type == EventType.MouseDown && mr.Contains(vmouse))
        {
            if (e.button == 0) { miniDrag = true; camFocus = ToWorld(mm); }
            else if (e.button == 1) { if (mode == "agnd") OrderGround(mm); else OrderTo(mm, mode == "amove", false); mode = ""; }
            e.Use();
        }
        else if (e.type == EventType.MouseDrag && miniDrag) { camFocus = ToWorld(mm); e.Use(); }
        else if (e.type == EventType.MouseUp && e.button == 0) miniDrag = false;
    }

    void DrawInfo(float ix, float iw)
    {
        var s0 = sel.Count > 0 ? sel[0] : null;
        var port = new Rect(ix + 10f, hudY + 18f, 104f, 104f);
        Inset(port);
        float x0 = port.xMax + 14f, w0 = ix + iw - x0 - 10f;

        if (s0 == null)
        {
            Txt(new Rect(x0, hudY + 15f, w0, 24f), "Hollowmere", sTitle, C("f5d77f"));
            Txt(new Rect(x0, hudY + 45f, w0, 94f),
                "Drag a box or click to select. Right-click to move, attack or gather.\nA attack-move   M move   S stop   H hold   1-9 groups   P patrol   F2 army   Shift queues orders\nB Barracks   V Aviary   Right-click ground with a building selected to set its rally point.",
                sWrap, C("c4bfa8"));
            return;
        }

        if (portCam != null && portCam.enabled && portRT != null)
            GUI.DrawTexture(new Rect(port.x + 2f, port.y + 2f, port.width - 4f, port.height - 4f), portRT, ScaleMode.StretchToFill, false);
        Frame(port, TeamCol(s0.team), 2f);

        if (sel.Count > 1)
        {
            int cols = Mathf.Max(1, (int)(w0 / 34f)), shown = Mathf.Min(sel.Count, cols * 3);
            Txt(new Rect(x0, hudY + 14f, w0, 24f), sel.Count + " selected" + (sel.Count > shown ? "  (showing " + shown + ")" : ""), sTitle, C("f5d77f"));
            for (int i = 0; i < shown; i++)
            {
                var u = sel[i]; float ur = Mathf.Clamp01(u.hp / u.mhp);
                var r = new Rect(x0 + (i % cols) * 34f, hudY + 44f + (i / cols) * 34f, 30f, 30f);
                DrawIcon(r, u.type, true);
                Frame(r, i == 0 ? C("ffe08a") : C("6e5524"), 1f);
                Fill(new Rect(r.x, r.yMax - 3f, r.width, 3f), C("0b0d0b"));
                Fill(new Rect(r.x, r.yMax - 3f, r.width * ur, 3f), HpCol(ur));
                if (r.Contains(vmouse)) tipText = NAMES[u.type] + "\n" + Mathf.CeilToInt(u.hp) + " / " + (int)u.mhp + " HP\nClick to select only this unit.";
                if (GUI.Button(r, GUIContent.none, sNone)) { sel.Clear(); sel.Add(u); Sfx("select", -6f); break; }
            }
            return;
        }

        float hr = Mathf.Clamp01(s0.hp / s0.mhp);
        Txt(new Rect(x0, hudY + 14f, w0, 24f), (s0.team == 2 ? "Bandit " : "") + NAMES[s0.type], sTitle, C("f5d77f"));
        Bar(new Rect(x0, hudY + 40f, Mathf.Min(w0, 220f), 14f), hr, HpCol(hr), Mathf.CeilToInt(s0.hp) + " / " + (int)s0.mhp);

        if (s0.isu)
        {
            var d = T[s0.type];
            string atk = d.kind == "heal" ? "Heals nearby allies" : d.dmg + " damage    " + (d.rng <= 6f ? "Melee" : "Range " + (int)d.rng) + (d.splash > 0f ? "    Splash" : "");
            Txt(new Rect(x0, hudY + 60f, w0, 20f), atk, sLbl, C("e8e3d2"));
            string extra = (d.air ? "Flying    " : "") + (d.aa ? "Anti-air    " : "") + (ArmorOf(s0) > 0 ? "Armor " + ArmorOf(s0) + "    " : "") + (s0.rank > 0 ? "Rank " + s0.rank + "    " : "") + "Food " + FOOD[s0.type];
            if (s0.carry > 0) extra += "    Carrying " + s0.carry + (s0.ct == "gold" ? " gold" : " lumber");
            Txt(new Rect(x0, hudY + 80f, w0, 20f), extra, sLbl, C("b9b49e"));
            if (s0.type == "hero" && s0.team != 2)
            {
                int lv = HeroLevel(s0.team);
                Txt(new Rect(x0, hudY + 100f, w0, 20f), "Level " + lv + (lv < HERO_MAX ? "    XP " + heroXp[s0.team] % XP_PER_LEVEL + "/" + XP_PER_LEVEL : "    Max"), sLbl, C("f5d77f"));
                Bar(new Rect(x0, hudY + 122f, Mathf.Min(w0, 220f), 12f), s0.mana / MANA_MAX, C("3a6cff"), (int)s0.mana + " mana");
            }
            else Txt(new Rect(x0, hudY + 100f, w0, 36f), (s0.hold ? "Holding. " : "") + AttackOf(s0.type) + " attack, " + ArmorType(s0) + " armor. " + Matchup(s0.type), sWrap, C("f5d77f"));
            return;
        }

        if (s0.build > 0)
        {
            float pct = 1f - s0.build / (float)BLD[s0.type].ticks;
            Txt(new Rect(x0, hudY + 62f, w0, 20f), "Under construction. Needs a Peasant.", sLbl, C("e8e3d2"));
            Bar(new Rect(x0, hudY + 88f, Mathf.Min(w0, 220f), 14f), pct, C("e8b923"), Mathf.RoundToInt(pct * 100f) + "%");
            return;
        }

        string trains = ""; foreach (var k in TRAINS[s0.type]) trains += (trains == "" ? "" : ", ") + NAMES[k];
        string info = s0.type == "smithy" ? "Weapons " + weaponLevel[s0.team] + "/3    Armor " + armorLevel[s0.team] + "/3"
            : trains != "" ? "Trains: " + trains : BLD[s0.type].desc;
        Txt(new Rect(x0, hudY + 58f, w0, 34f), info, sWrap, C("b9b49e"));
        if (TRAINS[s0.type].Length == 0) return;
        if (s0.team != 0) return;
        for (int i = 0; i < 5; i++)
        {
            var sl = new Rect(x0 + i * 46f, hudY + 96f, 42f, 42f);
            Inset(sl);
            if (i < s0.q.Count)
            {
                DrawIcon(new Rect(sl.x + 2f, sl.y + 2f, sl.width - 4f, sl.height - 4f), s0.q[i], true);
                if (i == 0)
                {
                    float qp = Mathf.Clamp01((float)s0.p / T[s0.q[0]].tt);
                    Fill(new Rect(sl.x + 2f, sl.yMax - 7f, sl.width - 4f, 5f), C("070908"));
                    Fill(new Rect(sl.x + 2f, sl.yMax - 7f, (sl.width - 4f) * qp, 5f), C("e8b923"));
                }
                if (sl.Contains(vmouse)) tipText = "Cancel " + NAMES[s0.q[i]] + "\nRefunds the full cost.";
                if (GUI.Button(sl, GUIContent.none, sNone)) { CancelQueue(s0, i); break; }
            }
        }
        if (s0.rally.HasValue) Txt(new Rect(x0 + 238f, hudY + 108f, Mathf.Max(10f, w0 - 238f), 20f), "Rally set", sSmall, C("9bb7ff"));
    }

    bool CmdBtn(int slot, string icon, string hot, bool enabled, string tip)
    {
        var r = new Rect(cardX + (slot % 4) * 64f, hudY + 15f + (slot / 4) * 42f, 60f, 38f);
        bool hov = r.Contains(vmouse);
        Fill(r, enabled ? (hov ? C("665428") : C("3a2f16")) : C("1c1913"));
        DrawIcon(new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f), icon, enabled);
        Frame(r, hov && enabled ? C("ffe494") : C("9c7830"), 1.5f);
        if (hot != "") Txt(new Rect(r.x, r.y, r.width - 4f, r.height - 1f), hot, sHot, C("fff0b8"));
        if (hov) tipText = tip;
        bool clicked = GUI.Button(r, GUIContent.none, sNone) && enabled;
        if (clicked) Sfx("click", -6f);
        return clicked;
    }
    string UnitTip(string k, string hot)
    {
        var d = T[k];
        return NAMES[k] + "  [" + hot + "]\nGold " + d.g + (d.w > 0 ? "    Lumber " + d.w : "") + (FOOD[k] > 0 ? "    Food " + FOOD[k] : "") + "\n" + DESC[k] + (Matchup(k) != "" ? "\n" + Matchup(k) : "");
    }
    string BuildTip(string k, string hot)
    {
        var c = BLD[k];
        return c.name + "  [" + hot + "]\nGold " + c.g + "    Lumber " + c.w + "\n" + c.desc + " " + (c.ticks / 60) + "s with one Peasant.";
    }
    void DrawCommandCard()
    {
        if (inMenu) return;
        var s0 = sel.Count > 0 ? sel[0] : null;
        bool anyUnit = sel.Exists(x => x.isu);

        if (buildMenu && (s0 == null || (s0.isu && s0.type == "peasant"))) { DrawBuildMenu(); return; }
        buildMenu = false;

        if (s0 != null && !s0.isu && s0.team == 0)
        {
            if (s0.build > 0)
            {
                if (CmdBtn(0, "stop", "", true, "Cancel construction\nRefunds 75%.")) CancelConstruction(s0);
                return;
            }
            var tl = TRAINS[s0.type];
            for (int i = 0; i < tl.Length; i++)
            {
                string k = tl[i]; var d = T[k]; string hot = "QWERT"[i].ToString();
                if (CmdBtn(i, k, hot, gold >= d.g && wood >= d.w && (d.kind != "research" || CanResearch(s0, k)), UnitTip(k, hot))) Train(k);
            }
            return;
        }
        if (anyUnit)
        {
            if (CmdBtn(0, "move", "M", true, "Move  [M]\nMove to a location, ignoring enemies. Right-click does this too.")) StartMove();
            if (CmdBtn(1, "stop", "S", true, "Stop  [S]\nCancel the current order.")) StopSel();
            if (CmdBtn(2, "hold", "H", true, "Hold Position  [H]\nStand ground and only attack enemies in range.")) HoldSel();
            if (CmdBtn(3, "attack", "A", true, "Attack-Move  [A]\nMove, engaging any enemy met on the way.")) StartAM();
            if (CmdBtn(4, "ground", "G", sel.Exists(CanGround), "Attack Ground  [G]\nBombard a spot with splash weapons. Mortars, sorceresses and flyers only.")) StartGround();
            if (CmdBtn(9, "patrol", "P", true, "Patrol  [P]\nWalk back and forth, engaging enemies.")) { mode = "patrol"; Say("Click the far end of the patrol."); }
            if (s0.type == "hero" && s0.team == 0)
                for (int i = 0; i < 3; i++)
                    if (CmdBtn(5 + i, i == 0 ? "bolt" : i == 1 ? "holylight" : "warstomp", "QWE"[i].ToString(), CanCast(s0, i),
                        ABILITY[i] + "  [" + "QWE"[i] + "]\nMana " + MANA_COST[i] + "    Level " + UNLOCK[i] + "\n" + (i == 0 ? "Damages and stuns one enemy unit." : i == 1 ? "Heals all your units nearby." : "Damages and stuns ground enemies around the Champion."))) UseAbility(i);
        }
        if (s0 == null || (s0.isu && s0.type == "peasant"))
        {
            if (CmdBtn(8, "build", "B", AnyPeasant(), "Build  [B]\nPeasants construct and repair buildings. Right-click a site or damaged building to work on it.")) buildMenu = true;
        }
    }

    void DrawTip()
    {
        if (tipText == "") return;
        var lines = tipText.Split('\n');
        float w = 264f, h = 30f;
        for (int i = 1; i < lines.Length; i++) h += i == 1 ? 18f : sWrap.CalcHeight(new GUIContent(lines[i]), w - 16f) + 2f;
        h += 8f;
        var r = new Rect(cardX - 6f, hudY - h - 6f, w + 6f, h);
        Fill(r, C("0c0a07", 0.96f)); Frame(r, C("d4ad50"), 1.5f);
        Txt(new Rect(r.x + 8f, r.y + 5f, r.width - 16f, 22f), lines[0], sTitle, C("f5d77f"));
        float y = r.y + 30f;
        for (int i = 1; i < lines.Length; i++)
        {
            if (i == 1) { Txt(new Rect(r.x + 8f, y, r.width - 16f, 18f), lines[i], sLbl, C("f5d77f")); y += 18f; }
            else { float lh = sWrap.CalcHeight(new GUIContent(lines[i]), w - 16f); Txt(new Rect(r.x + 8f, y, w - 16f, lh), lines[i], sWrap, C("e0dbc8")); y += lh + 2f; }
        }
    }

    void DrawEnd()
    {
        bool won = endText == "Victory";
        Fill(new Rect(0f, 0f, UW, hudY), new Color(.04f, .05f, .04f, .74f));
        float cx0 = UW * 0.5f;
        Txt(new Rect(0f, 110f, UW, 90f), won ? "VICTORY" : "DEFEAT", sBig, won ? C("f5d77f") : C("e0574d"));
        var pr = new Rect(cx0 - 170f, 215f, 340f, 120f); Panel(pr);
        int secs = frame / 60;
        Txt(new Rect(pr.x + 24f, pr.y + 14f, 300f, 24f), "Time played:  " + (secs / 60).ToString("00") + ":" + (secs % 60).ToString("00"), sLbl, C("e8e3d2"));
        Txt(new Rect(pr.x + 24f, pr.y + 44f, 300f, 24f), "Enemy units slain:  " + kills, sLbl, C("e8e3d2"));
        Txt(new Rect(pr.x + 24f, pr.y + 74f, 300f, 24f), "Your units lost:  " + losses, sLbl, C("e8e3d2"));
        bool next = campaign && won && mapIndex + 1 < HollowmereMap.All.Length;
        if (Btn(cx0 - 130f, 355f, 120f, 38f, next ? "Next mission" : "Play again")) { if (next) { picked = mapIndex + 1; ShowMenu("campaign"); } else InitGame(); }
        if (Btn(cx0 + 10f, 355f, 120f, 38f, "Main menu")) ShowMenu("main");
    }

    void DrawConsole(Event e)
    {
        Fill(new Rect(0, 0, UW, 214), new Color(.02f, .04f, .03f, .88f));
        for (int i = 0; i < 9; i++) { int idx = log.Count - 9 + i; if (idx >= 0) Lbl(new Rect(10, 4 + i * 18, UW - 20f, 20), log[idx], sCon); }
        if (e.type == EventType.KeyDown && GUI.GetNameOfFocusedControl() == "con")
        {
            if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) { string l = conText; conText = ""; RunCmd(l); e.Use(); }
            else if ((e.keyCode == KeyCode.UpArrow || e.keyCode == KeyCode.DownArrow) && hist.Count > 0)
            { histI = Mathf.Clamp(histI + (e.keyCode == KeyCode.UpArrow ? -1 : 1), 0, hist.Count); conText = histI == hist.Count ? "" : hist[histI]; e.Use(); }
        }
        GUI.SetNextControlName("con"); conText = GUI.TextField(new Rect(8, 180, UW - 16f, 28), conText);
        if (focusCon) { GUI.FocusControl("con"); focusCon = false; }
    }

    void DrawMenu()
    {
        float cx0 = UW * 0.5f;
        if (!showSettings) { DrawMenuScreen(); return; }
        Fill(new Rect(0, 0, UW, UH), new Color(.03f, .035f, .03f, .82f));

        var sp = new Rect(cx0 - 290f, 24f, 580f, UH - 48f); Panel(sp);
        Txt(new Rect(sp.x, sp.y + 14f, sp.width, 50f), "SETTINGS", sHuge, C("f5d77f"));
        float ry = sp.y + 84f, lx = cx0 - 250f, cx = cx0 + 20f;
        int d0 = diff, h0 = hbMode; float s0 = gameSpeed, m0 = masterVol, f0 = sfxVol, u0 = musicVol; bool fs0 = fullscreen, c0 = consoleOk, mu0 = muteAll, ed0 = edgeScroll;
        Color lc = C("e8e3d2");
        Txt(new Rect(lx, ry, 220, 28), "Difficulty (next game)", sLbl, lc); diff = GUI.Toolbar(new Rect(cx, ry, 240, 28), diff, new[] { "Easy", "Normal", "Hard" }, sBtn); ry += 40;
        Txt(new Rect(lx, ry, 220, 28), "Game speed", sLbl, lc); gameSpeed = Mathf.Round(GUI.HorizontalSlider(new Rect(cx, ry + 8, 170, 20), gameSpeed, 0.5f, 2f) * 4f) / 4f; Txt(new Rect(cx + 180, ry, 60, 28), "x" + gameSpeed.ToString("0.00"), sLbl, lc); ry += 40;
        Txt(new Rect(lx, ry, 220, 28), "Health bars", sLbl, lc); hbMode = GUI.Toolbar(new Rect(cx, ry, 240, 28), hbMode, new[] { "Damaged", "Always", "Never" }, sBtn); ry += 40;
        Txt(new Rect(lx, ry, 220, 28), "Fullscreen", sLbl, lc); fullscreen = GUI.Toggle(new Rect(cx, ry, 60, 28), fullscreen, ""); ry += 40;
        Txt(new Rect(lx, ry, 220, 28), "Edge scrolling", sLbl, lc); edgeScroll = GUI.Toggle(new Rect(cx, ry, 60, 28), edgeScroll, ""); ry += 40;
        Txt(new Rect(lx, ry, 220, 28), "Dev console (` or F1)", sLbl, lc); consoleOk = GUI.Toggle(new Rect(cx, ry, 60, 28), consoleOk, ""); ry += 40;
        Txt(new Rect(lx, ry, 220, 28), "Master volume", sLbl, lc); masterVol = GUI.HorizontalSlider(new Rect(cx, ry + 8, 170, 20), masterVol, 0f, 1f); Txt(new Rect(cx + 180, ry, 60, 28), Mathf.RoundToInt(masterVol * 100) + "%", sLbl, lc); ry += 40;
        Txt(new Rect(lx, ry, 220, 28), "Effects volume", sLbl, lc); sfxVol = GUI.HorizontalSlider(new Rect(cx, ry + 8, 170, 20), sfxVol, 0f, 1f); Txt(new Rect(cx + 180, ry, 60, 28), Mathf.RoundToInt(sfxVol * 100) + "%", sLbl, lc); ry += 40;
        Txt(new Rect(lx, ry, 220, 28), "Music volume", sLbl, lc); musicVol = GUI.HorizontalSlider(new Rect(cx, ry + 8, 170, 20), musicVol, 0f, 1f); Txt(new Rect(cx + 180, ry, 60, 28), Mathf.RoundToInt(musicVol * 100) + "%", sLbl, lc); ry += 40;
        Txt(new Rect(lx, ry, 220, 28), "Mute all", sLbl, lc); muteAll = GUI.Toggle(new Rect(cx, ry, 60, 28), muteAll, ""); ry += 52;
        if (Btn(cx0 - 80f, ry, 160, 40, "Back")) showSettings = false;
        if (d0 != diff || h0 != hbMode || s0 != gameSpeed || m0 != masterVol || f0 != sfxVol || u0 != musicVol || fs0 != fullscreen || c0 != consoleOk || mu0 != muteAll || ed0 != edgeScroll) { ApplySettings(); SaveSettings(); }
    }

    void UpdatePortrait()
    {
        E s = sel.Count > 0 ? sel[0] : null;
        bool want = s != null && s.go != null && s.hp > 0 && !inMenu;
        if (!want)
        {
            if (portCam != null && portCam.enabled) portCam.enabled = false;
            if (portLight != null && portLight.enabled) portLight.enabled = false;
            return;
        }
        if (portCam == null)
        {
            var g = new GameObject("PortraitCam"); g.transform.SetParent(transform);
            portCam = g.AddComponent<Camera>();
            portRT = new RenderTexture(192, 192, 16);
            portCam.targetTexture = portRT; portCam.clearFlags = CameraClearFlags.SolidColor; portCam.backgroundColor = C("19261f");
            portCam.nearClipPlane = 0.1f; portCam.farClipPlane = 80f; portCam.depth = -10f;

            portLight = g.AddComponent<Light>();
            portLight.type = LightType.Point;
            portLight.range = 16f;
            portLight.intensity = 1.4f;
            portLight.color = new Color(1f, 0.94f, 0.84f, 1f);
        }
        portCam.enabled = true;
        if (portLight != null) portLight.enabled = true;
        var tr = s.go.transform;
        float h = s.isu ? (s.air ? 1.1f : 0.92f) : 2.3f, dist = s.isu ? 2.85f : 11f;
        if (s.type == "dragonhawk") { h = 1.5f; dist = 17f; }
        Vector3 c = tr.position + Vector3.up * h;
        Quaternion q = Quaternion.Euler(-12f, tr.eulerAngles.y + 26f, 0f);
        portCam.transform.position = c + q * Vector3.forward * dist;
        portCam.transform.LookAt(c);
        portCam.fieldOfView = s.isu ? 30f : 32f;
    }

    void OnDestroy()
    {
        if (portRT != null) portRT.Release();
        if (runtimeGhostValid != null) Destroy(runtimeGhostValid);
        if (runtimeGhostInvalid != null) Destroy(runtimeGhostInvalid);
    }

    static string ResolveUnitAlias(string s)
    {
        switch (s.ToLower())
        {
            case "worker": return "peasant";
            case "soldier": return "footman";
            case "archer": return "rifleman";
            case "wizard": return "sorceress";
            case "healer": return "priest";
            case "catapult": return "mortar";
            case "dragon": return "dragonhawk";
            default: return s.ToLower();
        }
    }
    static string ResolveBuildingAlias(string s)
    {
        switch (s.ToLower())
        {
            case "aerie": return "aviary";
            default: return s.ToLower();
        }
    }

    static int I(string s, int def) { int v; return int.TryParse(s, out v) ? v : def; }
    void RunCmd(string line)
    {
        line = line.Trim(); var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); if (parts.Length == 0) return;
        hist.Add(line); histI = hist.Count; Log("<color=#99ddbb>> " + line + "</color>");
        string c = parts[0].ToLower(); int na = parts.Length - 1; Func<int, string> A = i => parts[i + 1];
        switch (c)
        {
            case "help":
                Log("gold N | wood N | rich | spawn TYPE [count] [team 0/1] | build TYPE [team]");
                Log("kill enemy/all/sel | heal | god | freeze | speed X | ai | wave | win | lose | reset | stats | clear");
                Log("Keys: A attack-move, M move, S stop, H hold, 1-9 groups (Ctrl+N sets), F8 idle peasant, RMB w/ building = rally"); break;
            case "gold": { int n = na > 0 ? I(A(0), 1000) : 1000; gold += n; Log("gold " + n.ToString("+#;-#")); break; }
            case "wood": { int n = na > 0 ? I(A(0), 1000) : 1000; wood += n; Log("wood " + n.ToString("+#;-#")); break; }
            case "rich": gold = 9999; wood = 9999; Log("resources set to 9999"); break;
            case "spawn":
                {
                    string uType = na > 0 ? ResolveUnitAlias(A(0)) : "";
                    if (na < 1 || System.Array.IndexOf(TRAINABLE, uType) < 0) { Log("<color=#ee6666>types: " + string.Join(", ", TRAINABLE) + "</color>"); break; }
                    int n = na > 1 ? Mathf.Clamp(I(A(1), 1), 1, 50) : 1, tm = na > 2 ? Mathf.Clamp(I(A(2), 0), 0, 1) : 0;
                    for (int i = 0; i < n; i++) MkU(uType, mouseMap + V(i % 5 - 2, i / 5) * 16f, tm);
                    Log("spawned " + n + " " + uType + " for team " + tm); break;
                }
            case "build":
                {
                    string bType = na > 0 ? ResolveBuildingAlias(A(0)) : "";
                    if (na < 1 || !BLD.ContainsKey(bType)) { Log("<color=#ee6666>usage: build farm|barracks|lumbermill|tower|smithy|chapel|aviary|townhall [team]</color>"); break; }
                    int tm = na > 1 ? Mathf.Clamp(I(A(1), 0), 0, 1) : 0; MkB(bType, mouseMap, tm); Log("built " + bType + " for team " + tm); break;
                }
            case "kill":
                {
                    string what = na > 0 ? A(0) : "sel";
                    if (what == "enemy") { foreach (var u in units) if (u.team == 1) u.hp = 0; }
                    else if (what == "all") { foreach (var u in units) u.hp = 0; }
                    else foreach (var s in sel) s.hp = 0;
                    Log("killed: " + what); break;
                }
            case "heal": foreach (var u in units) if (u.team == 0) u.hp = u.mhp; foreach (var b in blds) if (b.team == 0) b.hp = b.mhp; Log("healed everything"); break;
            case "god": god = !god; Log("god mode: " + (god ? "on" : "off")); break;
            case "freeze": frozen = !frozen; Log("simulation frozen: " + (frozen ? "yes" : "no")); break;
            case "speed": { float v; simSpeed = Mathf.Clamp(na > 0 && float.TryParse(A(0), out v) ? v : 1f, 0.1f, 8f); Log("speed x" + simSpeed.ToString("0.0")); break; }
            case "ai": aiOn = !aiOn; Log("enemy AI: " + (aiOn ? "on" : "off")); break;
            case "wave":
                {
                    E pc = null; int n = 0; foreach (var b in blds) if (b.team == 0 && b.type == "townhall") pc = b;
                    if (pc != null) foreach (var u in units) if (u.team == 1 && u.type != "peasant") { u.am = AttackPoint(pc.pos, n); u.o = new Order { k = "amove", pos = u.am.Value }; n++; }
                    Log("sent " + n + " enemy units"); break;
                }
            case "win": Finish("Victory"); break;
            case "lose": Finish("Defeat"); break;
            case "reset": InitGame(); Log("game reset"); break;
            case "stats":
                {
                    int mine = 0, theirs = 0; foreach (var u in units) { if (u.team == 0) mine++; else theirs++; }
                    Log("your units " + mine + ", enemy units " + theirs + ", buildings " + blds.Count + ", tick " + frame); break;
                }
            case "clear": log.Clear(); break;
            default: Log("<color=#ee6666>unknown command: " + c + " (try help)</color>"); break;
        }
    }

}