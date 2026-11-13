using System;

public interface ITrashCollectionService
{
    int TotalCount { get; }
    event Action<string, int> OnTrashCountChanged;

    int GetCount(string trashId);
    void NotifyTrashCollected(string trashId);
    void Reset();
}
