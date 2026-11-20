using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public struct SeedlingStock
{
    public CoralType coralType;
    [Min(0)] public int amount;

    public SeedlingStock(CoralType coralType, int amount)
    {
        this.coralType = coralType;
        this.amount = amount;
    }
}

// Start stock of coral seedlings. Without the asset the game starts with DefaultStartStock.
[CreateAssetMenu(fileName = "CoralSeedlingConfig", menuName = "Riff/Coral Seedling Config")]
public class CoralSeedlingConfig : ScriptableObject
{
    public static readonly IReadOnlyList<SeedlingStock> DefaultStartStock =
        new[] { new SeedlingStock(CoralType.BubbleCoral, 5) };

    public List<SeedlingStock> startStock = new List<SeedlingStock>(DefaultStartStock);

    public static IReadOnlyList<SeedlingStock> StartStockOrDefault(CoralSeedlingConfig config) =>
        config != null && config.startStock != null ? (IReadOnlyList<SeedlingStock>)config.startStock : DefaultStartStock;
}
