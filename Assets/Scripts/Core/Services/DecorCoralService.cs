using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class DecorCoralService : IDecorCoralService, ISaveContributor
{
    // Keyed by DecorId.Normalize, so "Seefaecher" and "seefaecher" are one kind.
    private readonly Dictionary<string, int> _stock = new Dictionary<string, int>();
    private readonly Dictionary<string, int> _crafted = new Dictionary<string, int>();
    private readonly List<DecorPlacement> _placements = new List<DecorPlacement>();
    private int _nextHandle = 1;

    public int TotalCount { get; private set; }
    public IReadOnlyList<DecorPlacement> Placements => _placements;

    public event Action<string, int> OnDecorCountChanged;
    public event Action<DecorPlacement> OnDecorPlaced;
    public event Action<DecorPlacement> OnDecorRemoved;
    public event Action<DecorPlacement> OnDecorMoved;
    public event Action OnPlacementsRestored;

    public int GetCount(string id) => _stock.TryGetValue(DecorId.Normalize(id), out int count) ? count : 0;

    public int GetCrafted(string id) => _crafted.TryGetValue(DecorId.Normalize(id), out int count) ? count : 0;

    public void Add(string id, int amount)
    {
        string key = DecorId.Normalize(id);
        if (amount <= 0 || key.Length == 0) return;
        _crafted[key] = GetCrafted(key) + amount;
        SetStock(key, GetCount(key) + amount);
    }

    public DecorPlacement TryPlace(string id, Vector3 position, Quaternion rotation, float scale)
    {
        string key = DecorId.Normalize(id);
        int count = GetCount(key);
        if (count <= 0) return null;
        var placement = new DecorPlacement(_nextHandle++, key, position, rotation, Mathf.Max(0.05f, scale));
        _placements.Add(placement);
        SetStock(key, count - 1);
        OnDecorPlaced?.Invoke(placement);
        return placement;
    }

    public bool TakeBack(DecorPlacement placement)
    {
        if (placement == null || !_placements.Remove(placement)) return false;
        SetStock(placement.Id, GetCount(placement.Id) + 1);
        OnDecorRemoved?.Invoke(placement);
        return true;
    }

    public DecorPlacement Move(DecorPlacement placement, Vector3 position, Quaternion rotation, float scale)
    {
        int index = placement != null ? _placements.IndexOf(placement) : -1;
        if (index < 0) return null;
        var moved = new DecorPlacement(placement.Handle, placement.Id, position, rotation, Mathf.Max(0.05f, scale));
        _placements[index] = moved;
        OnDecorMoved?.Invoke(moved);
        return moved;
    }

    public DecorPlacement Find(int handle)
    {
        foreach (DecorPlacement placement in _placements)
            if (placement.Handle == handle) return placement;
        return null;
    }

    public void Capture(SaveGameData data)
    {
        data.decorStock = ToList(_stock);
        data.decorCrafted = ToList(_crafted);
        data.decorPlaced = new List<DecorSaveData>(_placements.Count);
        foreach (DecorPlacement placement in _placements) data.decorPlaced.Add(placement.ToSave());
    }

    public void Restore(SaveGameData data)
    {
        foreach (string key in new List<string>(_stock.Keys)) SetStock(key, 0);
        _stock.Clear();
        _crafted.Clear();
        TotalCount = 0;
        if (data.decorStock != null)
            foreach (CountSaveData entry in data.decorStock)
                if (entry != null && entry.count > 0 && DecorId.Normalize(entry.id).Length > 0)
                    SetStock(DecorId.Normalize(entry.id), GetCount(entry.id) + entry.count);
        if (data.decorCrafted != null)
            foreach (CountSaveData entry in data.decorCrafted)
                if (entry != null && entry.count > 0 && DecorId.Normalize(entry.id).Length > 0)
                    _crafted[DecorId.Normalize(entry.id)] = GetCrafted(entry.id) + entry.count;

        _placements.Clear();
        if (data.decorPlaced != null)
            foreach (DecorSaveData saved in data.decorPlaced)
                if (saved != null && DecorId.Normalize(saved.id).Length > 0)
                    _placements.Add(new DecorPlacement(_nextHandle++, DecorId.Normalize(saved.id), saved.position,
                        saved.rotation, Mathf.Max(0.05f, saved.scale)));
        OnPlacementsRestored?.Invoke();
    }

    private void SetStock(string key, int count)
    {
        TotalCount += count - GetCount(key);
        if (count > 0) _stock[key] = count;
        else _stock.Remove(key);
        OnDecorCountChanged?.Invoke(key, count);
    }

    private static List<CountSaveData> ToList(Dictionary<string, int> counts)
    {
        var list = new List<CountSaveData>(counts.Count);
        foreach (KeyValuePair<string, int> pair in counts)
            if (pair.Value > 0) list.Add(new CountSaveData(pair.Key, pair.Value));
        list.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
        return list;
    }
}
