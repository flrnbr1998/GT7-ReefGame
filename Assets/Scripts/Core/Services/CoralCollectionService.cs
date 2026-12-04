using System;
using System.Collections.Generic;

public class CoralCollectionService : ICoralCollectionService, ISaveContributor
{
    public int TotalCount { get; private set; }
    public event Action<CoralType, int> OnCoralCountChanged;

    private readonly int[] _counts = new int[Enum.GetValues(typeof(CoralType)).Length];

    public int GetCount(CoralType coralType) => _counts[(int)coralType];

    public void NotifyCoralPlanted(CoralType coralType)
    {
        int count = ++_counts[(int)coralType];
        TotalCount++;
        OnCoralCountChanged?.Invoke(coralType, count);
    }

    public void Capture(SaveGameData data)
    {
        data.coralsPlanted = new List<CoralCountSaveData>();
        for (int i = 0; i < _counts.Length; i++)
            if (_counts[i] > 0) data.coralsPlanted.Add(new CoralCountSaveData((CoralType)i, _counts[i]));
    }

    public void Restore(SaveGameData data)
    {
        Reset();
        if (data.coralsPlanted == null) return;
        foreach (CoralCountSaveData entry in data.coralsPlanted)
        {
            if (entry == null || entry.count <= 0 || (int)entry.type < 0 || (int)entry.type >= _counts.Length) continue;
            _counts[(int)entry.type] += entry.count;
            TotalCount += entry.count;
            OnCoralCountChanged?.Invoke(entry.type, _counts[(int)entry.type]);
        }
    }

    public void Reset()
    {
        TotalCount = 0;
        for (int i = 0; i < _counts.Length; i++)
        {
            if (_counts[i] == 0) continue;
            _counts[i] = 0;
            OnCoralCountChanged?.Invoke((CoralType)i, 0);
        }
    }
}
