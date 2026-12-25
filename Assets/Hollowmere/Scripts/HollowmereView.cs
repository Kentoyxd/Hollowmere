using System.Collections.Generic;
using UnityEngine;

public class HollowmereView : MonoBehaviour
{
    public string unitType = "";
    public bool isBuilding = false;
    public bool isFlying = false;
    public float barHeight = 2.1f;
    public float ringRadius = 0.85f;

    Transform bodyTr;
    Transform headTr;
    Transform armLTr;
    Transform armRTr;
    Transform weaponTr;
    Transform legLTr;
    Transform legRTr;
    Transform wingLTr;
    Transform wingRTr;
    Transform turretTr;
    Transform flagTr;
    Transform glowTr;
    GameObject carryGoldGo;
    GameObject carryWoodGo;

    Vector3 bodyBasePos;
    Quaternion bodyBaseRot;
    Quaternion headBaseRot;
    Quaternion armLBaseRot;
    Quaternion armRBaseRot;
    Quaternion weaponBaseRot;
    Quaternion legLBaseRot;
    Quaternion legRBaseRot;
    Quaternion wingLBaseRot;
    Quaternion wingRBaseRot;
    Quaternion turretBaseRot;
    Quaternion flagBaseRot;
    Vector3 glowBaseScale;

    readonly List<Renderer> teamRenderers = new List<Renderer>();
    readonly List<Renderer> allRenderers = new List<Renderer>();
    readonly List<Material> dynamicMaterials = new List<Material>();
    readonly Dictionary<Renderer, Color> baseColors = new Dictionary<Renderer, Color>();

    GameObject ringGo;
    Material ringMat;
    Transform barRoot;
    Transform hpFillTr;
    Material hpFillMat;
    GameObject qBarGo;
    Transform qFillTr;

    Color teamColor = new Color(0.18f, 0.42f, 0.85f, 1f);
    bool initialized;
    bool isSelected;
    bool isWorking;
    bool catapultFired;
    float catapultAngle;
    float animTime;
    float attackTimer;
    float attackDuration = 0.36f;
    float hitTimer;
    float lastHpRatio = 1f;
    Vector3 prevWorldPos;
    bool hasPrevPos;
    float smoothedSpeed;
    float stride, age;
    Vector3 bodyBaseScale = Vector3.one;

    static Mesh sharedQuadMesh;
    static Mesh sharedRingMesh;

    void Awake()
    {
        EnsureInitialized();
    }

    void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;
        animTime = Random.Range(0f, 12f);

        CacheHierarchy();
        CreateSelectionRing();
        CreateWorldBars();
    }

    /// <summary>Call after swapping or adding meshes so animation nodes and team-colour parts are found again.</summary>
    public void Rescan()
    {
        EnsureInitialized();
        foreach (var m in dynamicMaterials)
        {
            if (m == null || m == hpFillMat || !m.name.EndsWith("(Instance)")) continue;
            if (Application.isPlaying) Destroy(m);
        }
        dynamicMaterials.RemoveAll(m => m == null);
        teamRenderers.Clear(); allRenderers.Clear(); baseColors.Clear();
        CacheHierarchy();
        SetTeamColor(teamColor);
    }

    static Transform FindDeepChild(Transform parent, string targetName)
    {
        if (parent == null) return null;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (string.Equals(child.name, targetName, System.StringComparison.OrdinalIgnoreCase))
                return child;
            Transform nested = FindDeepChild(child, targetName);
            if (nested != null) return nested;
        }
        return null;
    }

    static bool TryGetMatColor(Material m, out Color col)
    {
        col = Color.white;
        if (m == null) return false;
        if (m.HasProperty("_BaseColor"))
        {
            col = m.GetColor("_BaseColor");
            return true;
        }
        if (m.HasProperty("_Color"))
        {
            col = m.GetColor("_Color");
            return true;
        }
        return false;
    }

    static void SetMatColor(Material m, Color col)
    {
        if (m == null) return;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
        if (m.HasProperty("_Color")) m.SetColor("_Color", col);
    }

    void CacheHierarchy()
    {
        bodyTr = FindDeepChild(transform, "Body");
        headTr = FindDeepChild(transform, "Head");
        armLTr = FindDeepChild(transform, "ArmL");
        armRTr = FindDeepChild(transform, "ArmR");
        weaponTr = FindDeepChild(transform, "Weapon");
        legLTr = FindDeepChild(transform, "LegL");
        legRTr = FindDeepChild(transform, "LegR");
        wingLTr = FindDeepChild(transform, "WingL");
        wingRTr = FindDeepChild(transform, "WingR");
        turretTr = FindDeepChild(transform, "Turret");
        flagTr = FindDeepChild(transform, "Flag");
        glowTr = FindDeepChild(transform, "Glow");

        elbowL = FindDeepChild(transform, "ElbowL"); elbowR = FindDeepChild(transform, "ElbowR");
        kneeL = FindDeepChild(transform, "KneeL"); kneeR = FindDeepChild(transform, "KneeR");
        if (elbowL != null) elbowLBase = elbowL.localRotation;
        if (elbowR != null) elbowRBase = elbowR.localRotation;
        if (kneeL != null) kneeLBase = kneeL.localRotation;
        if (kneeR != null) kneeRBase = kneeR.localRotation;

        Transform cg = FindDeepChild(transform, "CarryGold");
        if (cg != null) { carryGoldGo = cg.gameObject; carryGoldGo.SetActive(false); }
        Transform cw = FindDeepChild(transform, "CarryWood");
        if (cw != null) { carryWoodGo = cw.gameObject; carryWoodGo.SetActive(false); }

        if (bodyTr != null) { bodyBasePos = bodyTr.localPosition; bodyBaseRot = bodyTr.localRotation; bodyBaseScale = bodyTr.localScale; }
        if (headTr != null) headBaseRot = headTr.localRotation;
        if (armLTr != null) armLBaseRot = armLTr.localRotation;
        if (armRTr != null) armRBaseRot = armRTr.localRotation;
        if (weaponTr != null) weaponBaseRot = weaponTr.localRotation;
        if (legLTr != null) legLBaseRot = legLTr.localRotation;
        if (legRTr != null) legRBaseRot = legRTr.localRotation;
        if (wingLTr != null) wingLBaseRot = wingLTr.localRotation;
        if (wingRTr != null) wingRBaseRot = wingRTr.localRotation;
        if (turretTr != null) turretBaseRot = turretTr.localRotation;
        if (flagTr != null) flagBaseRot = flagTr.localRotation;
        if (glowTr != null) glowBaseScale = glowTr.localScale;

        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null || !r.enabled) continue;
            if (r.gameObject.name == "SelectionRing" || r.gameObject.name.StartsWith("WorldBar")) continue;

            Material mat = Application.isPlaying ? r.material : r.sharedMaterial;
            if (mat != null)
            {
                if (Application.isPlaying) dynamicMaterials.Add(mat);
                allRenderers.Add(r);

                Color initialCol;
                if (TryGetMatColor(mat, out initialCol))
                    baseColors[r] = initialCol;
            }

            string n = r.gameObject.name.ToLowerInvariant();
            if (n.Contains("team") || n.Contains("banner") || n.Contains("cape") || n.Contains("shield") || n.Contains("roof") || n.Contains("crest") || n.Contains("tunic") || n.Contains("flag"))
                teamRenderers.Add(r);
        }
    }

    static Shader ResolveUnlitShader()
    {
        Shader s = Shader.Find("Universal Render Pipeline/Unlit");
        if (s == null) s = Shader.Find("Unlit/Color");
        if (s == null) s = Shader.Find("Sprites/Default");
        if (s == null) s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Standard");
        return s;
    }

    static Mesh GetQuadMesh()
    {
        if (sharedQuadMesh != null) return sharedQuadMesh;
        sharedQuadMesh = new Mesh();
        sharedQuadMesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3(0.5f, -0.5f, 0f),
            new Vector3(0.5f, 0.5f, 0f),
            new Vector3(-0.5f, 0.5f, 0f)
        };
        sharedQuadMesh.uv = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(1f, 1f),
            new Vector2(0f, 1f)
        };
        sharedQuadMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        sharedQuadMesh.RecalculateNormals();
        return sharedQuadMesh;
    }

    static Mesh GetRingMesh()
    {
        if (sharedRingMesh != null) return sharedRingMesh;
        const int segs = 48;
        const float inner = 0.80f;
        const float outer = 1.00f;

        Vector3[] verts = new Vector3[segs * 2];
        Color[] cols = new Color[segs * 2];
        int[] tris = new int[segs * 6];

        for (int i = 0; i < segs; i++)
        {
            float a = (i / (float)segs) * Mathf.PI * 2f;
            float cs = Mathf.Cos(a);
            float sn = Mathf.Sin(a);
            verts[i * 2] = new Vector3(cs * inner, 0f, sn * inner);
            verts[i * 2 + 1] = new Vector3(cs * outer, 0f, sn * outer);
            cols[i * 2] = new Color(1f, 1f, 1f, 0.35f);
            cols[i * 2 + 1] = new Color(1f, 1f, 1f, 0.95f);

            int next = (i + 1) % segs;
            int ti = i * 6;
            tris[ti] = i * 2;
            tris[ti + 1] = next * 2 + 1;
            tris[ti + 2] = i * 2 + 1;
            tris[ti + 3] = i * 2;
            tris[ti + 4] = next * 2;
            tris[ti + 5] = next * 2 + 1;
        }

        sharedRingMesh = new Mesh();
        sharedRingMesh.vertices = verts;
        sharedRingMesh.colors = cols;
        sharedRingMesh.triangles = tris;
        sharedRingMesh.RecalculateNormals();
        return sharedRingMesh;
    }

    void CreateSelectionRing()
    {
        ringGo = new GameObject("SelectionRing");
        ringGo.transform.SetParent(transform, false);
        ringGo.transform.localPosition = new Vector3(0f, 0.04f, 0f);
        ringGo.transform.localScale = Vector3.one * ringRadius;

        MeshFilter mf = ringGo.AddComponent<MeshFilter>();
        mf.sharedMesh = GetRingMesh();
        MeshRenderer mr = ringGo.AddComponent<MeshRenderer>();
        ringMat = new Material(ResolveUnlitShader());
        SetMatColor(ringMat, new Color(0.35f, 1f, 0.45f, 0.9f));
        mr.sharedMaterial = ringMat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        ringGo.SetActive(false);
    }

    GameObject CreateBarQuad(Transform parent, string quadName, Vector3 localPos, Vector3 localScale, Color color, out Material mat)
    {
        GameObject go = new GameObject(quadName);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;

        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = GetQuadMesh();
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mat = new Material(ResolveUnlitShader());
        SetMatColor(mat, color);
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return go;
    }

    void CreateWorldBars()
    {
        GameObject rootGo = new GameObject("WorldBarRoot");
        barRoot = rootGo.transform;
        barRoot.SetParent(transform, false);
        barRoot.localPosition = new Vector3(0f, barHeight, 0f);

        float width = isBuilding ? 2.4f : 1.15f;
        float height = isBuilding ? 0.22f : 0.14f;

        Material borderMat;
        CreateBarQuad(barRoot, "WorldBarBorder", new Vector3(0f, 0f, 0.01f), new Vector3(width + 0.08f, height + 0.07f, 1f), new Color(0.04f, 0.04f, 0.03f, 0.92f), out borderMat);
        if (Application.isPlaying) dynamicMaterials.Add(borderMat);

        CreateBarQuad(barRoot, "WorldBarHpFill", Vector3.zero, new Vector3(width, height, 1f), new Color(0.25f, 0.88f, 0.32f, 1f), out hpFillMat);
        hpFillTr = barRoot.Find("WorldBarHpFill");
        if (Application.isPlaying) dynamicMaterials.Add(hpFillMat);

        qBarGo = new GameObject("WorldBarQueue");
        qBarGo.transform.SetParent(barRoot, false);
        qBarGo.transform.localPosition = new Vector3(0f, -(height + 0.06f), 0f);

        Material qBgMat;
        CreateBarQuad(qBarGo.transform, "WorldBarQBg", new Vector3(0f, 0f, 0.01f), new Vector3(width + 0.08f, height * 0.8f + 0.05f, 1f), new Color(0.04f, 0.04f, 0.03f, 0.92f), out qBgMat);
        if (Application.isPlaying) dynamicMaterials.Add(qBgMat);

        Material qFillMat;
        GameObject qFillGo = CreateBarQuad(qBarGo.transform, "WorldBarQFill", Vector3.zero, new Vector3(width, height * 0.8f, 1f), new Color(0.95f, 0.76f, 0.18f, 1f), out qFillMat);
        qFillTr = qFillGo.transform;
        if (Application.isPlaying) dynamicMaterials.Add(qFillMat);

        barRoot.gameObject.SetActive(false);
    }

    public void Configure(string type, bool building, bool flying, float customBarHeight, float customRingRadius)
    {
        unitType = type;
        isBuilding = building;
        isFlying = flying;
        barHeight = customBarHeight;
        ringRadius = customRingRadius;

        EnsureInitialized();
        if (ringGo != null) ringGo.transform.localScale = Vector3.one * ringRadius;
        if (barRoot != null) barRoot.localPosition = new Vector3(0f, barHeight, 0f);
    }

    public void SetTeamColor(Color col)
    {
        EnsureInitialized();
        teamColor = col;
        for (int i = 0; i < teamRenderers.Count; i++)
        {
            Renderer r = teamRenderers[i];
            if (r == null) continue;
            Material m = Application.isPlaying ? r.material : r.sharedMaterial;
            if (m != null)
            {
                SetMatColor(m, col);
                baseColors[r] = col;
            }
        }
        UpdateRingColor();
    }

    void UpdateRingColor()
    {
        if (ringMat == null) return;
        bool isPlayer = teamColor.b > teamColor.r;
        SetMatColor(ringMat, isPlayer ? new Color(0.32f, 1f, 0.45f, 0.92f) : new Color(1f, 0.28f, 0.24f, 0.92f));
    }

    public void SetSelected(bool selected)
    {
        EnsureInitialized();
        isSelected = selected;
        if (ringGo != null && ringGo.activeSelf != selected) ringGo.SetActive(selected);
    }

    public void SetCarry(string carryType, int amount)
    {
        EnsureInitialized();
        bool hasCarry = amount > 0;
        if (carryGoldGo != null) carryGoldGo.SetActive(hasCarry && carryType == "gold");
        if (carryWoodGo != null) carryWoodGo.SetActive(hasCarry && carryType == "tree");
    }

    public void SetCatapultFired(bool fired)
    {
        catapultFired = fired;
    }

    public void SetWorking(bool working)
    {
        isWorking = working;
    }

    public void TriggerAttack()
    {
        attackDuration = (unitType == "mortar" || unitType == "sorceress") ? 0.6f : 0.5f;
        attackTimer = attackDuration;
        swings++;
    }

    public void TriggerHit()
    {
        hitTimer = 0.14f;
    }

    public void UpdateBars(bool showHp, float hpRatio, bool showQueue, float queuePct)
    {
        EnsureInitialized();
        hpRatio = Mathf.Clamp01(hpRatio);
        if (hpRatio < lastHpRatio - 0.002f) hitTimer = 0.14f;
        lastHpRatio = hpRatio;

        bool visible = showHp || showQueue;
        if (barRoot == null) return;
        if (barRoot.gameObject.activeSelf != visible) barRoot.gameObject.SetActive(visible);
        if (!visible) return;

        float width = isBuilding ? 2.4f : 1.15f;
        float height = isBuilding ? 0.22f : 0.14f;

        if (hpFillTr != null)
        {
            hpFillTr.gameObject.SetActive(showHp);
            if (showHp)
            {
                float w = Mathf.Max(0.001f, width * hpRatio);
                hpFillTr.localScale = new Vector3(w, height, 1f);
                hpFillTr.localPosition = new Vector3(-(width - w) * 0.5f, 0f, 0f);
                if (hpFillMat != null)
                {
                    Color c = hpRatio > 0.5f
                        ? new Color(0.24f, 0.86f, 0.30f, 1f)
                        : (hpRatio > 0.25f ? new Color(0.95f, 0.78f, 0.18f, 1f) : new Color(0.92f, 0.22f, 0.18f, 1f));
                    SetMatColor(hpFillMat, c);
                }
            }
        }

        if (qBarGo != null)
        {
            qBarGo.SetActive(showQueue);
            if (showQueue && qFillTr != null)
            {
                float qp = Mathf.Clamp01(queuePct);
                float qw = Mathf.Max(0.001f, width * qp);
                qFillTr.localScale = new Vector3(qw, height * 0.8f, 1f);
                qFillTr.localPosition = new Vector3(-(width - qw) * 0.5f, showHp ? 0f : (height + 0.06f), 0f);
                Transform qBg = qBarGo.transform.Find("WorldBarQBg");
                if (qBg != null) qBg.localPosition = new Vector3(0f, showHp ? 0f : (height + 0.06f), 0.01f);
            }
        }
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        animTime += dt;

        Vector3 curPos = transform.position;
        if (hasPrevPos && dt > 0.0001f)
        {
            Vector3 flatDelta = curPos - prevWorldPos;
            flatDelta.y = 0f;
            float instantSpeed = flatDelta.magnitude / dt;
            smoothedSpeed = Mathf.Lerp(smoothedSpeed, instantSpeed, Mathf.Clamp01(dt * 12f));
        }
        prevWorldPos = curPos;
        hasPrevPos = true;

        if (attackTimer > 0f) attackTimer = Mathf.Max(0f, attackTimer - dt);
        if (hitTimer > 0f)
        {
            hitTimer = Mathf.Max(0f, hitTimer - dt);
            ApplyHitFlash(hitTimer / 0.14f);
        }

        if (isSelected && ringGo != null)
        {
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 4.5f) * 0.045f;
            ringGo.transform.localScale = Vector3.one * (ringRadius * pulse);
        }

        if (barRoot != null && barRoot.gameObject.activeSelf && Camera.main != null)
            barRoot.rotation = Camera.main.transform.rotation;

        if (isBuilding) AnimateBuilding();
        else AnimateUnit(dt);
    }

    void ApplyHitFlash(float intensity)
    {
        for (int i = 0; i < allRenderers.Count; i++)
        {
            Renderer r = allRenderers[i];
            if (r == null) continue;
            Color orig;
            if (!baseColors.TryGetValue(r, out orig)) continue;
            Material m = Application.isPlaying ? r.material : r.sharedMaterial;
            SetMatColor(m, Color.Lerp(orig, new Color(1f, 0.35f, 0.28f, orig.a), intensity * 0.75f));
        }
    }

    void AnimateBuilding()
    {
        if (flagTr != null)
        {
            float waveY = Mathf.Sin(animTime * 4.4f) * 18f;
            float waveZ = Mathf.Cos(animTime * 3.1f) * 6f;
            flagTr.localRotation = flagBaseRot * Quaternion.Euler(0f, waveY, waveZ);
        }
        if (glowTr != null)
        {
            float s = 1f + Mathf.Sin(animTime * 3.6f) * 0.12f;
            glowTr.localScale = glowBaseScale * s;
            glowTr.Rotate(0f, 45f * Time.deltaTime, 0f, Space.Self);
        }
    }

    bool dead;
    Transform elbowL, elbowR, kneeL, kneeR;
    Quaternion elbowLBase, elbowRBase, kneeLBase, kneeRBase;
    static float blend = 1f; // eases every joint towards its pose
    float deadT;
    int swings;

    /// <summary>Call when the unit dies: limbs go limp while the corpse falls.</summary>
    public void Die()
    {
        dead = true; deadT = 0f; attackTimer = 0f; isWorking = false;
    }

    static void Pose(Transform t, Quaternion rest, float x, float y = 0f, float z = 0f)
    {
        if (t != null) t.localRotation = Quaternion.Slerp(t.localRotation, rest * Quaternion.Euler(x, y, z), blend);
    }

    void AnimateUnit(float dt)
    {
        float speed = dead ? 0f : Mathf.Clamp01(smoothedSpeed / 4.5f);
        float still = 1f - speed;
        float hurt = lastHpRatio < 0.35f ? 1f : 0f;              // badly wounded
        float flinch = Mathf.Sin(hitTimer / 0.14f * Mathf.PI);   // just struck
        float breath = Mathf.Sin(animTime * (hurt > 0f ? 5.5f : 2.4f));
        bool busy = attackTimer > 0f || isWorking || dead;

        // every few seconds an idle unit does something: 0..1..0
        float cycle = Mathf.Repeat(animTime, 6f);
        float fidget = !busy && cycle < 1.8f ? Mathf.Sin(cycle / 1.8f * Mathf.PI) * still : 0f;
        bool alt = ((int)(animTime / 6f) & 1) == 1;

        // ---- locomotion and idle: the base pose ----
        stride += dt * (6f + 1.3f * Mathf.Min(smoothedSpeed, 6f)) * (hurt > 0f ? 0.8f : 1f);
        float walk = Mathf.Sin(stride) * speed;
        float bob = Mathf.Abs(Mathf.Cos(stride)) * 0.09f * speed;

        float bodyX = speed * 8f + hurt * 14f + breath * 1.5f * still;
        float bodyY = walk * 6f, bodyZ = walk * 4f + Mathf.Sin(animTime * 0.9f) * 3f * still;
        float bodyUp = bob + breath * 0.02f * still - hurt * 0.05f, bodyFwd = 0f;
        float headX = breath * 2.5f + hurt * 18f, headY = -walk * 3f + Mathf.Sin(animTime * 0.8f) * 14f * still, headZ = 0f;
        float armLX = -walk * 30f + breath * 3f * still, armRX = walk * 26f - breath * 3f * still;
        float armLZ = -4f - breath * 2f, armRZ = 4f + breath * 2f;
        float weaponX = breath * 3f * still;
        float legL = walk * 36f, legR = -walk * 36f * (hurt > 0f ? 0.45f : 1f); // limp

        blend = 1f - Mathf.Exp(-28f * dt);
        // elbows bend forwards (negative), knees backwards (positive)
        float elL = -16f - breath * 4f * still - Mathf.Max(0f, walk) * 35f;
        float elR = -16f - breath * 4f * still - Mathf.Max(0f, -walk) * 35f;
        float knL = 4f + Mathf.Max(0f, -Mathf.Cos(stride)) * 65f * speed + hurt * 10f;
        float knR = 4f + Mathf.Max(0f, Mathf.Cos(stride)) * 65f * speed + hurt * 16f;
        elL -= 75f * fidget; elR -= (unitType == "hero" || unitType == "footman" ? 15f : 70f) * fidget;

        switch (unitType)
        {
            case "peasant": // wipes brow, or stretches his back
                if (alt) { armLX -= 125f * fidget; armLZ += 25f * fidget; headX += 10f * fidget; }
                else { bodyX -= 16f * fidget; armLX += 30f * fidget; armRX += 30f * fidget; headX -= 12f * fidget; }
                break;
            case "footman": case "bandit": // practice flourish, or shield check
                if (alt) { armRX -= 75f * fidget; weaponX += Mathf.Sin(animTime * 9f) * 35f * fidget; }
                else { armLX -= 55f * fidget; headY -= 30f * fidget; headX += 8f * fidget; }
                break;
            case "rifleman": case "banditarcher": // sights down the barrel
                armRX -= 70f * fidget; armLX -= 60f * fidget; headZ += 12f * fidget; headX += 6f * fidget;
                break;
            case "sorceress": // hovers and weaves a charm
                bodyUp += (0.05f + Mathf.Sin(animTime * 2f) * 0.05f) * still;
                armLX -= 80f * fidget; armLZ -= (25f + Mathf.Sin(animTime * 7f) * 20f) * fidget;
                armRX -= 80f * fidget; armRZ += (25f + Mathf.Cos(animTime * 7f) * 20f) * fidget;
                break;
            case "priest": // bows in prayer
                headX += 28f * fidget; bodyX += 10f * fidget; armLX -= 65f * fidget; armRX -= 65f * fidget; armLZ += 22f * fidget; armRZ -= 22f * fidget;
                break;
            case "hero": // raises the weapon
                armRX -= 150f * fidget; headX -= 14f * fidget; bodyX -= 8f * fidget;
                break;
            case "mortar": // crew checks the barrel
                bodyX += 14f * fidget; headY += 35f * fidget;
                break;
        }

        // ---- attack ----
        if (attackTimer > 0f && !dead)
        {
            float p = 1f - attackTimer / Mathf.Max(0.01f, attackDuration);
            float wind = p < 0.3f ? Mathf.SmoothStep(0f, 1f, p / 0.3f) : p < 0.48f ? 1f - (p - 0.3f) / 0.18f : 0f;
            float strike = p < 0.3f ? 0f : p < 0.48f ? (p - 0.3f) / 0.18f : 1f - Mathf.SmoothStep(0f, 1f, (p - 0.48f) / 0.52f);
            if (unitType == "rifleman" || unitType == "banditarcher")
            {
                float aim = Mathf.Clamp01(Mathf.Sin(p * Mathf.PI) * 2f);
                float kick = p < 0.15f ? p / 0.15f : Mathf.Clamp01(1f - (p - 0.15f) / 0.45f);
                armRX = -35f * aim - 18f * kick; elR = -45f * aim; armLX = -55f * aim; elL = -25f * aim; headZ = 10f * aim;
                bodyX -= 12f * kick; bodyFwd -= 0.14f * kick;
            }
            else if (unitType == "sorceress" || unitType == "priest")
            {
                armLX = -150f * wind - 70f * strike; armRX = -150f * wind - 85f * strike;
                armLZ = -35f * wind; armRZ = 35f * wind;
                elL = -70f * wind - 8f; elR = -70f * wind - 8f;
                bodyUp += 0.12f * wind; bodyX += -12f * wind + 16f * strike; headX += -15f * wind;
            }
            else if (unitType == "mortar") { bodyX += 18f * wind - 14f * strike; bodyFwd -= 0.2f * strike; }
            else if (isFlying)
            {
                bodyX += -18f * wind + 30f * strike; bodyFwd += -0.15f * wind + 0.4f * strike;
                headX = unitType == "dragonhawk" ? -30f * wind + 30f * strike : -15f * wind + 25f * strike;
            }
            else if ((swings & 1) == 0) // overhead chop
            {
                armRX = -135f * wind + 75f * strike; weaponX = 25f * strike;
                armLX = -30f * strike; bodyX += -12f * wind + 22f * strike; bodyFwd += 0.2f * strike;
                legL -= 25f * strike; legR += 18f * strike;
                elR = -105f * wind - 5f * strike; elL = -40f * wind - 20f;
                knL += 30f * strike; knR += 8f * strike;
            }
            else // sideways slash
            {
                armRX = -85f * (wind + strike); armRZ = 75f * wind - 45f * strike;
                bodyY = 40f * wind - 45f * strike; bodyFwd += 0.18f * strike;
                legR -= 22f * strike;
                elR = -80f * wind - 10f * strike; knR += 28f * strike;
            }
        }
        else if (isWorking && !dead)
        {
            float t = Mathf.Repeat(animTime * 1.4f, 1f);
            float raise = t < 0.65f ? Mathf.SmoothStep(0f, 1f, t / 0.65f) : 1f - (t - 0.65f) / 0.12f;
            raise = Mathf.Clamp01(raise);
            armRX = -115f * raise + 25f; armLX = -85f * raise + 15f;
            bodyX += 22f * (1f - raise); headX += 8f; bodyUp -= 0.04f * (1f - raise);
            elR = -80f * raise - 8f; elL = -65f * raise - 15f;
            knL += 18f * (1f - raise); knR += 18f * (1f - raise);
        }

        // ---- injured: snap back when struck ----
        bodyX -= 18f * flinch; headX -= 22f * flinch; bodyFwd -= 0.1f * flinch;
        armLZ -= 25f * flinch; armRZ += 25f * flinch;

        // ---- death: everything goes limp ----
        if (dead)
        {
            deadT += dt;
            float k = Mathf.SmoothStep(0f, 1f, deadT / 0.5f);
            float twitch = Mathf.Sin(deadT * 30f) * Mathf.Clamp01(1f - deadT) * 8f;
            armLX = -150f * k + twitch; armRX = -120f * k - twitch; armLZ = -45f * k; armRZ = 55f * k;
            headX = -35f * k; headZ = 25f * k; bodyX = -8f * k; bodyY = 0f; bodyZ = 10f * k;
            legL = -35f * k + twitch; legR = 20f * k; weaponX = 60f * k;
            bodyUp = -0.08f * k; bodyFwd = 0f;
            elL = -35f * k; elR = -55f * k; knL = 65f * k; knR = 30f * k;
        }

        Pose(headTr, headBaseRot, headX, headY, headZ);
        Pose(armLTr, armLBaseRot, armLX, 0f, armLZ);
        Pose(armRTr, armRBaseRot, armRX, 0f, armRZ);
        Pose(weaponTr, weaponBaseRot, weaponX);
        Pose(legLTr, legLBaseRot, legL);
        Pose(legRTr, legRBaseRot, legR);
        Pose(elbowL, elbowLBase, elL); Pose(elbowR, elbowRBase, elR);
        Pose(kneeL, kneeLBase, knL); Pose(kneeR, kneeRBase, knR);

        if (isFlying)
        {
            bool dragon = unitType == "dragonhawk";
            float freq = dragon ? Mathf.Lerp(2.4f, 3.8f, speed) : Mathf.Lerp(5.8f, 11.5f, speed);
            float flap = Mathf.Sin(animTime * freq);
            float amp = dragon ? 28f : 38f;
            if (!dead) bodyUp = -flap * (dragon ? 0.22f : 0.09f) + Mathf.Sin(animTime * 1.3f) * 0.08f * still - hurt * 0.15f;
            float wing = dead ? -65f : flap * amp * (1f - hurt * 0.3f) + 8f + fidget * 22f;
            Pose(wingLTr, wingLBaseRot, 0f, 0f, wing);
            Pose(wingRTr, wingRBaseRot, 0f, 0f, -wing);
            bodyZ += Mathf.Sin(animTime * 1.1f) * 5f + hurt * Mathf.Sin(animTime * 4f) * 9f;
        }

        if (bodyTr != null)
        {
            bodyTr.localPosition = bodyBasePos + new Vector3(0f, bodyUp, bodyFwd);
            bodyTr.localRotation = bodyBaseRot * Quaternion.Euler(bodyX, bodyY, bodyZ);
            // pop in on spawn, squash when struck
            age += dt;
            float a = Mathf.Clamp01(age / 0.35f) - 1f;
            float pop = 1f + a * a * (2.7f * a + 1.7f);
            float squash = flinch * 0.14f;
            bodyTr.localScale = Vector3.Scale(bodyBaseScale, new Vector3(1f + squash, 1f - squash, 1f + squash)) * Mathf.Lerp(0.2f, 1f, pop);
        }

        if (turretTr != null)
        {
            catapultAngle = Mathf.Lerp(catapultAngle, catapultFired ? 44f : -30f, Mathf.Clamp01(dt * 12f));
            Pose(turretTr, turretBaseRot, catapultAngle);
        }
    }

    void OnDestroy()
    {
        for (int i = 0; i < dynamicMaterials.Count; i++)
        {
            if (dynamicMaterials[i] != null) Destroy(dynamicMaterials[i]);
        }
        if (ringMat != null) Destroy(ringMat);
    }
}