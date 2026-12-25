using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "HollowmereTheme", menuName = "Hollowmere/Theme")]
public class HollowmereTheme : ScriptableObject
{
    public Color[] teamColors = new[]
    {
        new Color(0.18f, 0.44f, 0.88f, 1f),
        new Color(0.84f, 0.18f, 0.18f, 1f)
    };

    public Material ghostValidMat;
    public Material ghostInvalidMat;

    public GameObject peasantPrefab;
    public GameObject footmanPrefab;
    public GameObject riflemanPrefab;
    public GameObject sorceressPrefab;
    public GameObject priestPrefab;
    public GameObject mortarPrefab;
    public GameObject gryphonPrefab;
    public GameObject dragonhawkPrefab;
    public GameObject heroPrefab;

    public GameObject townhallPrefab;
    public GameObject barracksPrefab;
    public GameObject aviaryPrefab;

    public GameObject goldPrefab;
    public GameObject treePrefab;

    public GameObject bulletPrefab;
    public GameObject orbPrefab;
    public GameObject shellPrefab;
    public GameObject hammerPrefab;
    public GameObject firePrefab;

    public GameObject ringFxPrefab;
    public GameObject beamFxPrefab;

    readonly Dictionary<string, GameObject> runtimePrefabs = new Dictionary<string, GameObject>();
    Transform templateRoot;

    public void EnsurePopulated()
    {
        if (teamColors == null || teamColors.Length < 2)
        {
            teamColors = new[]
            {
                new Color(0.18f, 0.44f, 0.88f, 1f),
                new Color(0.84f, 0.18f, 0.18f, 1f)
            };
        }
        if (ghostValidMat == null)
            ghostValidMat = HollowmereModelFactory.CreateGhostMaterial(true);
        if (ghostInvalidMat == null)
            ghostInvalidMat = HollowmereModelFactory.CreateGhostMaterial(false);
    }

    public void SetPrefab(string key, GameObject prefab)
    {
        if (string.IsNullOrEmpty(key) || prefab == null) return;
        switch (key)
        {
            case "peasant": peasantPrefab = prefab; break;
            case "footman": footmanPrefab = prefab; break;
            case "rifleman": riflemanPrefab = prefab; break;
            case "sorceress": sorceressPrefab = prefab; break;
            case "priest": priestPrefab = prefab; break;
            case "mortar": mortarPrefab = prefab; break;
            case "gryphon": gryphonPrefab = prefab; break;
            case "dragonhawk": dragonhawkPrefab = prefab; break;
            case "hero": heroPrefab = prefab; break;
            case "townhall": townhallPrefab = prefab; break;
            case "barracks": barracksPrefab = prefab; break;
            case "aviary": aviaryPrefab = prefab; break;
            case "gold": goldPrefab = prefab; break;
            case "tree": treePrefab = prefab; break;
            case "bullet": bulletPrefab = prefab; break;
            case "orb": orbPrefab = prefab; break;
            case "shell": shellPrefab = prefab; break;
            case "hammer": hammerPrefab = prefab; break;
            case "fire": firePrefab = prefab; break;
            case "ring": ringFxPrefab = prefab; break;
            case "beam": beamFxPrefab = prefab; break;
        }
        runtimePrefabs[key] = prefab;
    }

    public GameObject GetPrefab(string key)
    {
        EnsurePopulated();
        GameObject direct = GetSerializedPrefab(key);
        if (direct != null) return direct;

        GameObject cached;
        if (runtimePrefabs.TryGetValue(key, out cached) && cached != null)
            return cached;

        if (templateRoot == null)
        {
            var rootGo = new GameObject("HollowmereRuntimeTemplates");
            rootGo.SetActive(false);
            DontDestroyOnLoad(rootGo);
            templateRoot = rootGo.transform;
        }

        // Prefer the articulated FBX in Resources/HollowmereModels, fall back to the procedural factory.
        GameObject built = HollowmereFbx.Build(key);
        if (built == null) built = HollowmereModelFactory.Build(key);
        if (built != null)
        {
            built.transform.SetParent(templateRoot, false);
            built.SetActive(false);
            runtimePrefabs[key] = built;
        }
        return built;
    }

    GameObject GetSerializedPrefab(string key)
    {
        switch (key)
        {
            case "peasant": return peasantPrefab;
            case "footman": return footmanPrefab;
            case "rifleman": return riflemanPrefab;
            case "sorceress": return sorceressPrefab;
            case "priest": return priestPrefab;
            case "mortar": return mortarPrefab;
            case "gryphon": return gryphonPrefab;
            case "dragonhawk": return dragonhawkPrefab;
            case "hero": return heroPrefab;
            case "townhall": return townhallPrefab;
            case "barracks": return barracksPrefab;
            case "aviary": return aviaryPrefab;
            case "gold": return goldPrefab;
            case "tree": return treePrefab;
            case "bullet": return bulletPrefab;
            case "orb": return orbPrefab;
            case "shell": return shellPrefab;
            case "hammer": return hammerPrefab;
            case "fire": return firePrefab;
            case "ring": return ringFxPrefab;
            case "beam": return beamFxPrefab;
            default: return null;
        }
    }
}