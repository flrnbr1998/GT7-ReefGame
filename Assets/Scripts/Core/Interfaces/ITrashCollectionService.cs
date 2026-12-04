using System;
using System.Collections.Generic;

// Two numbers per trash kind: the lifetime statistic (Counts — what the collection tab shows as
// "n× gesammelt", never goes down) and the held stock (HeldCounts — what the reef trade spends).
public interface ITrashCollectionService
{
    int TotalCount { get; }
    // Keys are the trashIds as collected; match them with TrashId.Matches, not by key lookup.
    IReadOnlyDictionary<string, int> Counts { get; }
    event Action<string, int> OnTrashCountChanged;

    int TotalHeld { get; }
    // Same keys as Counts; an entry stays at 0 once spent.
    IReadOnlyDictionary<string, int> HeldCounts { get; }
    // (trashId as stored, new held count) — once per changed key.
    event Action<string, int> OnHeldCountChanged;

    // Both sum every key that TrashId.Matches the given id.
    int GetCount(string trashId);
    int GetHeld(string trashId);

    // Atomic: spends everything or nothing. Entries with the same id (by TrashId.Matches) add up.
    bool CanSpend(IReadOnlyList<(string trashId, int amount)> cost);
    bool TrySpend(IReadOnlyList<(string trashId, int amount)> cost);

    // Collected by the player: lifetime statistic and stock (fires OnTrashCountChanged + OnHeldCountChanged).
    void NotifyTrashCollected(string trashId);
    // Stock only, e.g. harvested from a coral that decomposed it: no statistic, no quest progress
    // (fires OnHeldCountChanged only). amount <= 0 does nothing.
    void AddHeld(string trashId, int amount);
    void Reset();
}
