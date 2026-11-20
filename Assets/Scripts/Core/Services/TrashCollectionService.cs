using System;
using System.Collections.Generic;

public class TrashCollectionService : ITrashCollectionService
{
    public const string UnknownTrashId = "unknown";

    public int TotalCount { get; private set; }
    public IReadOnlyDictionary<string, int> Counts => _counts;
    public event Action<string, int> OnTrashCountChanged;

    private readonly Dictionary<string, int> _counts = new Dictionary<string, int>();

    public int GetCount(string trashId) =>
        _counts.TryGetValue(Normalize(trashId), out int count) ? count : 0;

    public void NotifyTrashCollected(string trashId)
    {
        string id = Normalize(trashId);
        int count = GetCount(id) + 1;
        _counts[id] = count;
        TotalCount++;
        OnTrashCountChanged?.Invoke(id, count);
    }

    public void Reset()
    {
        var ids = new List<string>(_counts.Keys);
        _counts.Clear();
        TotalCount = 0;
        foreach (string id in ids)
            OnTrashCountChanged?.Invoke(id, 0);
    }

    private static string Normalize(string trashId) =>
        string.IsNullOrEmpty(trashId) ? UnknownTrashId : trashId;
}
