using System;
using System.Collections.Generic;
using UnityEngine;

// One trash sort in the spawn table; its variants share the sort's weight.
[Serializable]
public class TrashSpawnSort
{
    public string trashId;
    [Min(0f)] public float weight = 1f;
    public List<GameObject> prefabs = new List<GameObject>();

    public bool CanSpawn
    {
        get
        {
            if (weight <= 0f || prefabs == null) return false;
            foreach (GameObject prefab in prefabs)
                if (prefab != null) return true;
            return false;
        }
    }
}

[Serializable]
public struct TrashSpawnPlacementSettings
{
    [Tooltip("Trash never appears closer than this to the player (XZ, m).")]
    [Min(0f)] public float minPlayerDistance;
    [Tooltip("Spawn height above the terrain floor (m); the trash sinks from there.")]
    [Min(0f)] public float heightAboveGroundMin;
    [Min(0f)] public float heightAboveGroundMax;
    [Tooltip("Share of the terrain size kept free at every edge.")]
    [Range(0f, 0.45f)] public float edgeMarginFraction;
    [Tooltip("0 = zones get trash by area only. 1 = a heavily littered zone gets up to twice as much per m² as a clean one.")]
    [Min(0f)] public float litteredZoneBias;
    [Min(1)] public int maxAttempts;

    public static TrashSpawnPlacementSettings Default => new TrashSpawnPlacementSettings
    {
        minPlayerDistance = 15f,
        heightAboveGroundMin = 3f,
        heightAboveGroundMax = 8f,
        edgeMarginFraction = 0.05f,
        litteredZoneBias = 1f,
        maxAttempts = 48,
    };
}

// What spawns (sorts × weight) and where (placement). Created by Riff → Setup Trash Spawner.
[CreateAssetMenu(fileName = "TrashSpawnConfig", menuName = "Riff/Trash Spawn Config")]
public class TrashSpawnConfig : ScriptableObject
{
    public TrashSpawnPlacementSettings placement = TrashSpawnPlacementSettings.Default;
    public List<TrashSpawnSort> sorts = new List<TrashSpawnSort>();
    [Tooltip("Trash spread over the reef when a new save slot (or a fresh dev slot) starts.")]
    [Min(0)] public int startTrashCount = DefaultStartTrashCount;
    [Tooltip("A loaded game respawns as many pieces as lay there when it was saved, at most this many.")]
    [Min(0)] public int maxRestoredTrash = DefaultMaxRestoredTrash;

    public const int DefaultStartTrashCount = 25;
    public const int DefaultMaxRestoredTrash = 80;

    public static TrashSpawnPlacementSettings PlacementOrDefault(TrashSpawnConfig config) =>
        config != null ? config.placement : TrashSpawnPlacementSettings.Default;

    public bool CanSpawn
    {
        get
        {
            if (sorts == null) return false;
            foreach (TrashSpawnSort sort in sorts)
                if (sort != null && sort.CanSpawn) return true;
            return false;
        }
    }

    public TrashSpawnSort FindSort(string trashId)
    {
        if (sorts == null) return null;
        foreach (TrashSpawnSort sort in sorts)
            if (sort != null && TrashId.Matches(sort.trashId, trashId)) return sort;
        return null;
    }

    // Weighted by sort first, then uniform over its variants — seven barrel variants must not make barrels common.
    // Both rolls are in [0, 1]; null when nothing can spawn.
    public GameObject Pick(float sortRoll, float variantRoll)
    {
        TrashSpawnSort sort = PickSort(sortRoll);
        if (sort == null) return null;

        int count = 0;
        foreach (GameObject prefab in sort.prefabs)
            if (prefab != null) count++;

        int index = Mathf.Min((int)(Mathf.Clamp01(variantRoll) * count), count - 1);
        foreach (GameObject prefab in sort.prefabs)
        {
            if (prefab == null) continue;
            if (index-- == 0) return prefab;
        }
        return null;
    }

    private TrashSpawnSort PickSort(float roll)
    {
        if (sorts == null) return null;

        float total = 0f;
        foreach (TrashSpawnSort sort in sorts)
            if (sort != null && sort.CanSpawn) total += sort.weight;
        if (total <= 0f) return null;

        float target = Mathf.Clamp01(roll) * total;
        TrashSpawnSort last = null;
        foreach (TrashSpawnSort sort in sorts)
        {
            if (sort == null || !sort.CanSpawn) continue;
            last = sort;
            target -= sort.weight;
            if (target < 0f) return sort;
        }
        // roll == 1 lands exactly on the upper end.
        return last;
    }
}
