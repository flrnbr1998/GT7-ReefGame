using System;
using System.Collections.Generic;

public class TrashCollectionService : ITrashCollectionService, ISaveContributor
{
    public const string UnknownTrashId = "unknown";

    public int TotalCount { get; private set; }
    public IReadOnlyDictionary<string, int> Counts => _counts;
    public event Action<string, int> OnTrashCountChanged;

    public int TotalHeld { get; private set; }
    public IReadOnlyDictionary<string, int> HeldCounts => _held;
    public event Action<string, int> OnHeldCountChanged;

    private readonly Dictionary<string, int> _counts = new Dictionary<string, int>();
    private readonly Dictionary<string, int> _held = new Dictionary<string, int>();
    private readonly List<string> _keyBuffer = new List<string>();

    public int GetCount(string trashId) => Sum(_counts, trashId);

    public int GetHeld(string trashId) => Sum(_held, trashId);

    public void NotifyTrashCollected(string trashId)
    {
        string id = Normalize(trashId);

        int count = (_counts.TryGetValue(id, out int previous) ? previous : 0) + 1;
        _counts[id] = count;
        TotalCount++;

        int held = (_held.TryGetValue(id, out int previousHeld) ? previousHeld : 0) + 1;
        _held[id] = held;
        TotalHeld++;

        OnTrashCountChanged?.Invoke(id, count);
        OnHeldCountChanged?.Invoke(id, held);
    }

    public void AddHeld(string trashId, int amount)
    {
        if (amount <= 0) return;
        string key = ExistingKey(_held, Normalize(trashId)) ?? ExistingKey(_counts, Normalize(trashId)) ?? Normalize(trashId);
        int held = (_held.TryGetValue(key, out int previous) ? previous : 0) + amount;
        _held[key] = held;
        TotalHeld += amount;
        OnHeldCountChanged?.Invoke(key, held);
    }

    public bool CanSpend(IReadOnlyList<(string trashId, int amount)> cost)
    {
        if (cost == null) return true;
        for (int i = 0; i < cost.Count; i++)
        {
            if (cost[i].amount <= 0) continue;
            if (GetHeld(cost[i].trashId) < RequiredTotal(cost, cost[i].trashId)) return false;
        }
        return true;
    }

    public bool TrySpend(IReadOnlyList<(string trashId, int amount)> cost)
    {
        if (!CanSpend(cost)) return false;
        if (cost == null) return true;

        foreach ((string trashId, int amount) in cost)
            if (amount > 0) Deduct(trashId, amount);
        return true;
    }

    public void Reset()
    {
        var counted = new List<string>(_counts.Keys);
        var held = new List<string>(_held.Keys);
        _counts.Clear();
        _held.Clear();
        TotalCount = 0;
        TotalHeld = 0;
        foreach (string id in counted)
            OnTrashCountChanged?.Invoke(id, 0);
        foreach (string id in held)
            OnHeldCountChanged?.Invoke(id, 0);
    }

    public void Capture(SaveGameData data)
    {
        data.trashCollected = ToList(_counts);
        data.trashHeld = ToList(_held);
    }

    public void Restore(SaveGameData data)
    {
        Reset();
        TotalCount = Fill(_counts, data.trashCollected, OnTrashCountChanged);
        TotalHeld = Fill(_held, data.trashHeld, OnHeldCountChanged);
    }

    private static List<CountSaveData> ToList(Dictionary<string, int> counts)
    {
        var list = new List<CountSaveData>(counts.Count);
        foreach (KeyValuePair<string, int> pair in counts)
            if (pair.Value > 0) list.Add(new CountSaveData(pair.Key, pair.Value));
        return list;
    }

    private static int Fill(Dictionary<string, int> counts, List<CountSaveData> saved, Action<string, int> changed)
    {
        int total = 0;
        if (saved == null) return 0;
        foreach (CountSaveData entry in saved)
        {
            if (entry == null || entry.count <= 0) continue;
            string id = Normalize(entry.id);
            counts[id] = (counts.TryGetValue(id, out int previous) ? previous : 0) + entry.count;
            total += entry.count;
            changed?.Invoke(id, counts[id]);
        }
        return total;
    }

    // The same kind may sit under several keys ("Becher", "becher"), so the amount is taken key by key.
    private void Deduct(string trashId, int amount)
    {
        _keyBuffer.Clear();
        foreach (KeyValuePair<string, int> pair in _held)
            if (pair.Value > 0 && TrashId.Matches(pair.Key, Normalize(trashId))) _keyBuffer.Add(pair.Key);

        foreach (string key in _keyBuffer)
        {
            if (amount <= 0) break;
            int take = Math.Min(amount, _held[key]);
            _held[key] -= take;
            TotalHeld -= take;
            amount -= take;
            OnHeldCountChanged?.Invoke(key, _held[key]);
        }
    }

    private static int RequiredTotal(IReadOnlyList<(string trashId, int amount)> cost, string trashId)
    {
        int total = 0;
        for (int i = 0; i < cost.Count; i++)
            if (cost[i].amount > 0 && TrashId.Matches(Normalize(cost[i].trashId), Normalize(trashId))) total += cost[i].amount;
        return total;
    }

    // The key a sort is already stored under, so harvested pieces join the collected ones ("Becher" stays "Becher").
    private static string ExistingKey(Dictionary<string, int> counts, string trashId)
    {
        foreach (string key in counts.Keys)
            if (TrashId.Matches(key, trashId)) return key;
        return null;
    }

    private static int Sum(Dictionary<string, int> counts, string trashId)
    {
        string id = Normalize(trashId);
        int total = 0;
        foreach (KeyValuePair<string, int> pair in counts)
            if (TrashId.Matches(pair.Key, id)) total += pair.Value;
        return total;
    }

    private static string Normalize(string trashId) =>
        string.IsNullOrEmpty(trashId) ? UnknownTrashId : trashId;
}
