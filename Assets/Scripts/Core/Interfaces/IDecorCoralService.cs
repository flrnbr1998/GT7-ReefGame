using System;
using System.Collections.Generic;
using UnityEngine;

// Decor corals: crafted stock per id, the ones placed in the reef, and taking them back. Pure decoration —
// nothing here reaches the coral registry or the coral collection; the wellness score only through the capped bonus
// of the habitats the placed decor forms (IHabitatService).
public interface IDecorCoralService
{
    int TotalCount { get; }
    IReadOnlyList<DecorPlacement> Placements { get; }

    // (id, new stock)
    event Action<string, int> OnDecorCountChanged;
    event Action<DecorPlacement> OnDecorPlaced;
    event Action<DecorPlacement> OnDecorRemoved;
    // The record now at its new pose (same handle as before).
    event Action<DecorPlacement> OnDecorMoved;
    // A save game replaced every placement.
    event Action OnPlacementsRestored;

    int GetCount(string id);
    // Lifetime crafted (collection tab); never goes down.
    int GetCrafted(string id);
    // Crafting result: adds stock and the lifetime count.
    void Add(string id, int amount);
    // Spends one of the stock; null when there is none.
    DecorPlacement TryPlace(string id, Vector3 position, Quaternion rotation, float scale);
    // Back into the stock (not counted as crafted again).
    bool TakeBack(DecorPlacement placement);
    // Sets a placed decor down elsewhere: same handle, stock untouched. Null when it is not placed.
    DecorPlacement Move(DecorPlacement placement, Vector3 position, Quaternion rotation, float scale);
    DecorPlacement Find(int handle);
}
