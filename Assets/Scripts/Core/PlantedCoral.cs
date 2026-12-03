using System.Collections.Generic;
using UnityEngine;

// One living coral of the reef with its ecology state: the decomposed trash it holds for the harvest (stash, per
// trashId), the progress towards the next seed and the seeds it carries. Owned by the coral repository
// (TerrainSpawner), driven by CoralEcologyService.
public sealed class PlantedCoral
{
    private readonly Dictionary<string, int> _stash = new Dictionary<string, int>();

    public int Id { get; }
    public CoralType Type { get; }
    public Vector3 Position { get; }
    // L-system finished (or a coral without one); only grown corals decompose trash.
    public bool IsGrown { get; set; }

    // Decomposed pieces towards the next seed; never reaches a seed's cost while the seed maximum is held.
    public int DecomposedPieces { get; set; }
    public int SeedCount { get; set; }

    // Keys normalized with TrashId.Normalize; entries are removed when harvested.
    public IReadOnlyDictionary<string, int> Stash => _stash;
    public int StashCount { get; private set; }
    public bool HasHarvest => StashCount > 0 || SeedCount > 0;

    // Runtime only: the piece being decomposed (-1 = none), its sort and the time until the next search.
    public int DecomposingTrashKey { get; set; } = -1;
    public string DecomposingTrashId { get; set; }
    public float NextCheckIn { get; set; }
    public bool EcologyStarted { get; set; }

    public PlantedCoral(int id, CoralType type, Vector3 position)
    {
        Id = id;
        Type = type;
        Position = position;
    }

    public bool IsStashFull(int capacity) => StashCount >= capacity;

    public void AddToStash(string trashId, int amount = 1)
    {
        if (amount <= 0) return;
        string key = TrashId.Normalize(trashId);
        _stash[key] = (_stash.TryGetValue(key, out int previous) ? previous : 0) + amount;
        StashCount += amount;
    }

    public void ClearHarvest()
    {
        _stash.Clear();
        StashCount = 0;
        SeedCount = 0;
    }

    public CoralSaveData ToSave(int prefabIndex, Quaternion rotation)
    {
        var stash = new List<CountSaveData>(_stash.Count);
        foreach (KeyValuePair<string, int> pair in _stash)
            if (pair.Value > 0) stash.Add(new CountSaveData(pair.Key, pair.Value));
        return new CoralSaveData
        {
            prefabIndex = prefabIndex,
            type = Type,
            position = Position,
            rotation = rotation,
            decomposed = DecomposedPieces,
            seedCount = SeedCount,
            stash = stash,
        };
    }

    // Ecology part of a saved coral; position and type come from the constructor. Restoring pays nothing out —
    // the stash and the seeds stay at the coral until the player harvests them.
    public void ApplySave(CoralSaveData saved)
    {
        ClearHarvest();
        if (saved == null) return;
        DecomposedPieces = Mathf.Max(0, saved.decomposed);
        SeedCount = Mathf.Max(0, saved.seedCount);
        if (saved.stash == null) return;
        foreach (CountSaveData entry in saved.stash)
            if (entry != null && entry.count > 0) AddToStash(entry.id, entry.count);
    }
}
