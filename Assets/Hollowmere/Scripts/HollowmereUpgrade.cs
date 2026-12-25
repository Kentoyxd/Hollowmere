using UnityEngine;

/// <summary>Swaps in the generated visuals on an instance. Colliders, stats and animation node names are untouched.</summary>
public static class HollowmereUpgrade
{
    static int treeCounter;

    public static void Apply(GameObject go, string key)
    {
        switch (key)
        {
            case "townhall": Replace(go); Building(go, key, new Vector3(0f, 5.2f, -0.3f)); break;
            case "barracks": Replace(go); Building(go, key, new Vector3(-1.9f, 2.5f, 1.9f)); break;
            case "aviary": Replace(go); Building(go, key, new Vector3(1.9f, 3.4f, 0f)); break;
            case "farm": case "lumbermill": case "tower": case "smithy": case "chapel":
                Replace(go); Building(go, key, key == "tower" ? new Vector3(0f, 5.9f, 0f) : new Vector3(-1.6f, 2.6f, -1.6f)); break;
            case "gold": Replace(go); HollowmereArchitect.Build(Holder(go, 180f), key, 7); break;
            case "tree": Replace(go); HollowmereFoliage.Attach(Holder(go, 0f), treeCounter++); break;
            case "peasant": case "footman": case "rifleman": case "sorceress": case "priest":
            case "mortar": case "gryphon": case "dragonhawk":
            case "hero": case "bandit": case "banditarcher":
                Replace(go); HollowmereUnits.Model(key).Emit(Holder(go, 0f));
                if (key == "dragonhawk") Enlarge(go, key);
                break;
            default: return;
        }
        var view = go.GetComponent<HollowmereView>();
        if (view != null) view.Rescan();
    }

    /// <summary>The dragon is far bigger than other units: resize its click target, health bar and selection ring.</summary>
    static void Enlarge(GameObject go, string key)
    {
        var col = go.GetComponent<CapsuleCollider>();
        if (col != null) { col.center = new Vector3(0f, 0.9f, 0f); col.radius = 1.7f; col.height = 4f; }
        var view = go.GetComponent<HollowmereView>();
        if (view != null) view.Configure(key, false, true, 4.4f, 2.3f);
    }

    static void Replace(GameObject go)
    {
        var own = go.GetComponent<Renderer>();
        if (own != null) own.enabled = false;
        for (int i = go.transform.childCount - 1; i >= 0; i--)
        {
            var c = go.transform.GetChild(i);
            if (c.name == "SelectionRing" || c.name.StartsWith("WorldBar")) continue;
            Object.DestroyImmediate(c.gameObject);
        }
    }

    static Transform Holder(GameObject go, float yaw)
    {
        var h = new GameObject("Generated").transform;
        h.SetParent(go.transform, false);
        h.localRotation = Quaternion.Euler(0f, yaw, 0f); // turn entrances toward the isometric camera
        return h;
    }

    static void Building(GameObject go, string key, Vector3 flag)
    {
        var h = Holder(go, 180f);
        HollowmereArchitect.Build(h, key, key.Length * 31);
        HollowmereArchitect.AddFlag(h, flag);
        if (key == "aviary")
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            g.name = "Glow";
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(h, false);
            g.transform.localPosition = new Vector3(0f, 5.65f, 0f);
            g.transform.localScale = Vector3.one * 0.34f;
            g.GetComponent<Renderer>().sharedMaterial = HollowmereModelFactory.GetMat("aviaryGlow", HollowmereModelFactory.Hex("7be3ff"), 0f, 0.5f, true, 1.7f);
        }
    }
}