using System;

public interface ICoralCollectionService
{
    int TotalCount { get; }
    event Action<CoralType, int> OnCoralCountChanged;

    int GetCount(CoralType coralType);
    void NotifyCoralPlanted(CoralType coralType);
    void Reset();
}
