using System;

// Coral seedlings are the resource planting spends (one per coral). The reef trade stations are the main
// source; quest rewards may add more (Prompt 3: Add(type, n) on completion).
public interface ICoralSeedlingService
{
    int TotalCount { get; }
    // (coralType, new count) — fired for every change, including Reset.
    event Action<CoralType, int> OnSeedlingsChanged;

    int GetCount(CoralType coralType);
    void Add(CoralType coralType, int amount);
    bool TrySpend(CoralType coralType);
    // Back to the configured start stock.
    void Reset();
}
