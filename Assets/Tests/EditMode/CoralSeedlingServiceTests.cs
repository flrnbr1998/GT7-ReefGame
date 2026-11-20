using System.Collections.Generic;
using NUnit.Framework;

public class CoralSeedlingServiceTests
{
    [Test]
    public void DefaultStartStock_IsFiveBubbleCorals()
    {
        var seedlings = new CoralSeedlingService(CoralSeedlingConfig.StartStockOrDefault(null));

        Assert.AreEqual(5, seedlings.GetCount(CoralType.BubbleCoral));
        Assert.AreEqual(0, seedlings.GetCount(CoralType.TreeCoral));
        Assert.AreEqual(5, seedlings.TotalCount);
    }

    [Test]
    public void TrySpend_UsesOneSeedlingUntilNoneAreLeft()
    {
        var seedlings = new CoralSeedlingService(new[] { new SeedlingStock(CoralType.TreeCoral, 2) });

        Assert.IsTrue(seedlings.TrySpend(CoralType.TreeCoral));
        Assert.IsTrue(seedlings.TrySpend(CoralType.TreeCoral));
        Assert.IsFalse(seedlings.TrySpend(CoralType.TreeCoral));
        Assert.AreEqual(0, seedlings.GetCount(CoralType.TreeCoral));
        Assert.IsFalse(seedlings.TrySpend(CoralType.RedCoral), "never had any");
    }

    [Test]
    public void Add_IgnoresNonPositiveAmounts()
    {
        var seedlings = new CoralSeedlingService(null);
        seedlings.Add(CoralType.RedCoral, 0);
        seedlings.Add(CoralType.RedCoral, -3);
        seedlings.Add(CoralType.RedCoral, 2);

        Assert.AreEqual(2, seedlings.GetCount(CoralType.RedCoral));
        Assert.AreEqual(2, seedlings.TotalCount);
    }

    [Test]
    public void Events_ReportTheNewCount()
    {
        var seedlings = new CoralSeedlingService(null);
        var changes = new List<(CoralType, int)>();
        seedlings.OnSeedlingsChanged += (type, count) => changes.Add((type, count));

        seedlings.Add(CoralType.StaghornCoral, 3);
        seedlings.TrySpend(CoralType.StaghornCoral);
        seedlings.TrySpend(CoralType.BubbleCoral);

        CollectionAssert.AreEqual(new[] { (CoralType.StaghornCoral, 3), (CoralType.StaghornCoral, 2) }, changes);
    }

    [Test]
    public void Reset_RestoresTheStartStock()
    {
        var seedlings = new CoralSeedlingService(new[] { new SeedlingStock(CoralType.BubbleCoral, 5) });
        seedlings.TrySpend(CoralType.BubbleCoral);
        seedlings.Add(CoralType.TreeCoral, 4);

        seedlings.Reset();

        Assert.AreEqual(5, seedlings.GetCount(CoralType.BubbleCoral));
        Assert.AreEqual(0, seedlings.GetCount(CoralType.TreeCoral));
        Assert.AreEqual(5, seedlings.TotalCount);
    }
}
