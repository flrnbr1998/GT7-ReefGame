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
