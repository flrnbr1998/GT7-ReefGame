using System;
using System.Collections.Generic;

public class CoralSeedlingService : ICoralSeedlingService, ISaveContributor
{
    public int TotalCount { get; private set; }
    public event Action<CoralType, int> OnSeedlingsChanged;

    private readonly int[] _counts = new int[Enum.GetValues(typeof(CoralType)).Length];
    private readonly List<SeedlingStock> _startStock;

    public CoralSeedlingService(IReadOnlyList<SeedlingStock> startStock)
    {
        _startStock = startStock != null ? new List<SeedlingStock>(startStock) : new List<SeedlingStock>();
        ApplyStartStock();
    }

    public int GetCount(CoralType coralType) => _counts[(int)coralType];

    public void Add(CoralType coralType, int amount)
    {
        if (amount <= 0) return;
        Set(coralType, _counts[(int)coralType] + amount);
    }

    public bool TrySpend(CoralType coralType)
    {
        int count = _counts[(int)coralType];
        if (count <= 0) return false;
        Set(coralType, count - 1);
        return true;
    }

    public void Reset()
    {
        for (int i = 0; i < _counts.Length; i++)
            if (_counts[i] != 0) Set((CoralType)i, 0);
        ApplyStartStock();
    }

    public void Capture(SaveGameData data)
    {
        data.seedlings = new List<CoralCountSaveData>();
        for (int i = 0; i < _counts.Length; i++)
            if (_counts[i] > 0) data.seedlings.Add(new CoralCountSaveData((CoralType)i, _counts[i]));
    }

    // A saved game replaces the start stock entirely; zero seedlings is a valid saved state.
    public void Restore(SaveGameData data)
    {
        var restored = new int[_counts.Length];
        if (data.seedlings != null)
            foreach (CoralCountSaveData entry in data.seedlings)
                if (entry != null && (int)entry.type >= 0 && (int)entry.type < restored.Length && entry.count > 0)
                    restored[(int)entry.type] += entry.count;
        for (int i = 0; i < _counts.Length; i++)
            if (_counts[i] != restored[i]) Set((CoralType)i, restored[i]);
    }

    private void ApplyStartStock()
    {
        foreach (SeedlingStock stock in _startStock)
            Add(stock.coralType, stock.amount);
    }

    private void Set(CoralType coralType, int count)
    {
        TotalCount += count - _counts[(int)coralType];
        _counts[(int)coralType] = count;
        OnSeedlingsChanged?.Invoke(coralType, count);
    }
}
