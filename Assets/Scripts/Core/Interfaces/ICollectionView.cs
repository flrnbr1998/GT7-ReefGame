using System;
using System.Collections.Generic;

public interface ICollectionView
{
    event Action<CollectionCategory> OnCategorySelected;

    void SetCategory(CollectionCategory category);
    void SetSummary(int discoveredKinds, int totalKinds, int collectedCount);
    void SetSlots(IReadOnlyList<CollectionSlot> slots);
}
