using System.Collections.Generic;
using NUnit.Framework;

public class TrashCollectionServiceTests
{
    private TrashCollectionService _trash;

    [SetUp]
    public void SetUp() => _trash = new TrashCollectionService();

    [Test]
    public void Collecting_RaisesLifetimeCountAndHeldStock()
    {
        _trash.Collect("becher", 3);

        Assert.AreEqual(3, _trash.GetCount("becher"));
        Assert.AreEqual(3, _trash.GetHeld("becher"));
        Assert.AreEqual(3, _trash.TotalCount);
        Assert.AreEqual(3, _trash.TotalHeld);
    }

    [Test]
    public void AddHeld_RaisesOnlyTheStock_NotTheLifetimeStatistic()
    {
        _trash.Collect("Becher", 1);
        var countChanges = new List<string>();
        var heldChanges = new List<(string, int)>();
        _trash.OnTrashCountChanged += (id, _) => countChanges.Add(id);
        _trash.OnHeldCountChanged += (id, held) => heldChanges.Add((id, held));

        _trash.AddHeld("becher", 2);
        _trash.AddHeld("strohhalm", 3);
        _trash.AddHeld("strohhalm", 0);

        Assert.AreEqual(3, _trash.GetHeld("becher"));
        Assert.AreEqual(1, _trash.GetCount("becher"), "harvested pieces are no collected pieces");
        Assert.AreEqual(0, _trash.GetCount("strohhalm"));
        Assert.AreEqual(3, _trash.GetHeld("Strohhalm"));
        Assert.AreEqual(1, _trash.TotalCount);
        Assert.AreEqual(6, _trash.TotalHeld);
        Assert.IsEmpty(countChanges);
        CollectionAssert.AreEqual(new[] { ("Becher", 3), ("strohhalm", 3) }, heldChanges,
            "joins the key the sort is already stored under; amount 0 fires nothing");
        Assert.IsTrue(_trash.TrySpend(new[] { ("becher", 3) }), "harvested stock can be spent at the reefs");
    }

    [Test]
    public void AddHeld_RoundTripsAsStock()
    {
        _trash.AddHeld("fass", 2);
        var data = new SaveGameData();
        _trash.Capture(data);
        var restored = new TrashCollectionService();
        restored.Restore(data);

        Assert.AreEqual(2, restored.GetHeld("fass"));
        Assert.AreEqual(0, restored.GetCount("fass"));
    }

    [Test]
    public void TrySpend_LowersHeldStockButNotTheLifetimeCount()
    {
        _trash.Collect("becher", 3);

        Assert.IsTrue(_trash.TrySpend(new[] { ("becher", 2) }));

        Assert.AreEqual(1, _trash.GetHeld("becher"));
        Assert.AreEqual(3, _trash.GetCount("becher"), "the collection tab keeps showing 3× gesammelt");
        Assert.AreEqual(3, _trash.TotalCount);
        Assert.AreEqual(1, _trash.TotalHeld);
    }

    [Test]
    public void TrySpend_IsAtomic_NothingIsSpentWhenOneInputIsShort()
    {
        _trash.Collect("becher", 3);
        _trash.Collect("fass", 1);

        Assert.IsFalse(_trash.TrySpend(new[] { ("becher", 2), ("fass", 2) }));

        Assert.AreEqual(3, _trash.GetHeld("becher"));
        Assert.AreEqual(1, _trash.GetHeld("fass"));
    }

    [Test]
    public void TrySpend_MatchesTrashIdsIgnoringCaseAndWhitespace()
    {
        _trash.Collect("Becher", 1);
        _trash.Collect("becher", 2);

        Assert.AreEqual(3, _trash.GetHeld(" BECHER "));
        Assert.IsTrue(_trash.TrySpend(new[] { ("BECHER", 3) }));
        Assert.AreEqual(0, _trash.GetHeld("becher"));
        Assert.AreEqual(3, _trash.GetCount("Becher"));
    }

    [Test]
    public void TrySpend_AddsUpDuplicateInputsOfTheSameKind()
    {
        _trash.Collect("strohhalm", 3);

        Assert.IsFalse(_trash.TrySpend(new[] { ("strohhalm", 2), ("Strohhalm", 2) }), "2 + 2 > 3");
        Assert.AreEqual(3, _trash.GetHeld("strohhalm"));
        Assert.IsTrue(_trash.TrySpend(new[] { ("strohhalm", 1), ("Strohhalm", 2) }));
        Assert.AreEqual(0, _trash.GetHeld("strohhalm"));
    }

    [Test]
    public void TrySpend_UnknownKind_Fails()
    {
        _trash.Collect("becher", 5);
        Assert.IsFalse(_trash.TrySpend(new[] { ("fass", 1) }));
        Assert.AreEqual(5, _trash.GetHeld("becher"));
    }

    [Test]
    public void HeldEvent_FiresForSpendingAndCollecting_LifetimeEventOnlyForCollecting()
    {
        var held = new List<(string, int)>();
        var lifetime = new List<(string, int)>();
        _trash.OnHeldCountChanged += (id, count) => held.Add((id, count));
        _trash.OnTrashCountChanged += (id, count) => lifetime.Add((id, count));

        _trash.Collect("becher", 2);
        _trash.TrySpend(new[] { ("becher", 2) });

        CollectionAssert.AreEqual(new[] { ("becher", 1), ("becher", 2), ("becher", 0) }, held);
        CollectionAssert.AreEqual(new[] { ("becher", 1), ("becher", 2) }, lifetime);
    }

    [Test]
    public void Reset_ClearsBothNumbers()
    {
        _trash.Collect("becher", 2);
        _trash.Reset();

        Assert.AreEqual(0, _trash.GetHeld("becher"));
        Assert.AreEqual(0, _trash.GetCount("becher"));
        Assert.AreEqual(0, _trash.TotalHeld);
    }
}
