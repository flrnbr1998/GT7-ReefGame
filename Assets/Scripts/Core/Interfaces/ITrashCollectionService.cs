using System;
using System.Collections.Generic;

public interface ITrashCollectionService
{
    int TotalCount { get; }
    // Keys are the trashIds as collected; match them with TrashId.Matches, not by key lookup.
    IReadOnlyDictionary<string, int> Counts { get; }
    event Action<string, int> OnTrashCountChanged;

    int GetCount(string trashId);
    void NotifyTrashCollected(string trashId);
    void Reset();
}
