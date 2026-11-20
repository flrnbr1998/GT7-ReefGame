using System.Collections.Generic;
using NUnit.Framework;

public class ReefTradeServiceTests
{
    private TrashCollectionService _trash;
    private CoralSeedlingService _seedlings;
    private TradeFakeUnlocks _unlocks;
    private TradeFakeWellness _wellness;
    private ReefTradeService _trade;
    private FakeTradeStation _station;

    [SetUp]
    public void SetUp()
    {
        _trash = new TrashCollectionService();
        _seedlings = new CoralSeedlingService(null);
        _unlocks = new TradeFakeUnlocks();
        _wellness = new TradeFakeWellness();
        _trade = new ReefTradeService(_trash, _seedlings, _unlocks, _wellness);
        _station = new FakeTradeStation();
    }

    [Test]
    public void Evaluate_NotEnoughTrash_NamesTheFirstShortInput()
    {
        TradeOffer offer = TradeOffers.Offer("o", CoralType.BubbleCoral, 1, ("becher", 2), ("strohhalm", 1));
        _trash.Collect("becher", 2);

        TradeOfferAvailability availability = _trade.Evaluate(_station, offer);

        Assert.AreEqual(TradeBlockReason.NotEnoughTrash, availability.Reason);
        Assert.AreEqual("strohhalm", availability.MissingTrashId);
        Assert.IsFalse(availability.CanTrade);
    }

    [Test]
    public void Evaluate_EnoughTrash_IsAvailable_EvenWithDifferentCapitalisation()
    {
        TradeOffer offer = TradeOffers.Offer("o", CoralType.BubbleCoral, 1, ("Becher", 2));
        _trash.Collect("becher", 2);

        Assert.IsTrue(_trade.Evaluate(_station, offer).CanTrade);
    }

    [Test]
    public void Evaluate_Conditions_WellnessComesBeforeUnlock_ThenTrash()
    {
        TradeOffer offer = TradeOffers.Offer("o", CoralType.RedCoral, 1, ("fass", 1))
            .Wellness(1.6f).Unlocked(CoralType.RedCoral);

        _wellness.Score = 1.2f;
        TradeOfferAvailability low = _trade.Evaluate(_station, offer);
        Assert.AreEqual(TradeBlockReason.WellnessTooLow, low.Reason);
        Assert.AreEqual(1.6f, low.RequiredWellness, 1e-5f);

        _wellness.Score = 1.6f;
        TradeOfferAvailability locked = _trade.Evaluate(_station, offer);
        Assert.AreEqual(TradeBlockReason.CoralLocked, locked.Reason);
        Assert.AreEqual(CoralType.RedCoral, locked.LockedCoral);

        _unlocks.Unlock(CoralType.RedCoral);
        Assert.AreEqual(TradeBlockReason.NotEnoughTrash, _trade.Evaluate(_station, offer).Reason);

        _trash.Collect("fass", 1);
        Assert.IsTrue(_trade.Evaluate(_station, offer).CanTrade);
    }

    [Test]
    public void TryTrade_SpendsTrashAndAddsSeedlings()
    {
        TradeOffer offer = TradeOffers.Offer("o", CoralType.BubbleCoral, 2, ("becher", 2), ("strohhalm", 1));
        _station.OfferList.Add(offer);
        _trash.Collect("becher", 3);
        _trash.Collect("strohhalm", 1);
        var completed = new List<TradeOffer>();
        _trade.OnTradeCompleted += (station, traded) => completed.Add(traded);

        Assert.IsTrue(_trade.TryTrade(_station, offer));

        Assert.AreEqual(1, _trash.GetHeld("becher"));
        Assert.AreEqual(0, _trash.GetHeld("strohhalm"));
        Assert.AreEqual(3, _trash.GetCount("becher"), "lifetime statistic unchanged");
        Assert.AreEqual(2, _seedlings.GetCount(CoralType.BubbleCoral));
        CollectionAssert.AreEqual(new[] { offer }, completed);
    }

    [Test]
    public void TryTrade_Blocked_ChangesNothing()
    {
        TradeOffer offer = TradeOffers.Offer("o", CoralType.TreeCoral, 1, ("fass", 2)).Unlocked(CoralType.TreeCoral);
        _trash.Collect("fass", 2);
        var completed = 0;
        _trade.OnTradeCompleted += (station, traded) => completed++;

        Assert.IsFalse(_trade.TryTrade(_station, offer));

        Assert.AreEqual(2, _trash.GetHeld("fass"));
        Assert.AreEqual(0, _seedlings.GetCount(CoralType.TreeCoral));
        Assert.AreEqual(0, completed);
    }

    [Test]
    public void Stock_LimitsTradesPerSession()
    {
        TradeOffer offer = TradeOffers.Offer("red", CoralType.BubbleCoral, 1, ("becher", 1)).Stock(2);
        _trash.Collect("becher", 5);

        Assert.AreEqual(2, _trade.GetRemainingStock(_station, offer));
        Assert.IsTrue(_trade.TryTrade(_station, offer));
        Assert.IsTrue(_trade.TryTrade(_station, offer));
        Assert.AreEqual(0, _trade.GetRemainingStock(_station, offer));
        Assert.AreEqual(TradeBlockReason.SoldOut, _trade.Evaluate(_station, offer).Reason);
        Assert.IsFalse(_trade.TryTrade(_station, offer));
        Assert.AreEqual(3, _trash.GetHeld("becher"));
    }

    [Test]
    public void Stock_IsKeptPerStation()
    {
        TradeOffer offer = TradeOffers.Offer("same_id", CoralType.BubbleCoral, 1, ("becher", 1)).Stock(1);
        var other = new FakeTradeStation { StationId = "reef_other" };
        _trash.Collect("becher", 2);

        Assert.IsTrue(_trade.TryTrade(_station, offer));
        Assert.AreEqual(0, _trade.GetRemainingStock(_station, offer));
        Assert.AreEqual(1, _trade.GetRemainingStock(other, offer));
    }

    [Test]
    public void UnlimitedStock_ReportsMinusOne()
    {
        TradeOffer offer = TradeOffers.Offer("o", CoralType.BubbleCoral, 1, ("becher", 1));
        Assert.AreEqual(-1, _trade.GetRemainingStock(_station, offer));
    }

    [Test]
    public void OpenAndClose_FireOnce_AndOnlyOneStationIsOpen()
    {
        int opened = 0, closed = 0;
        _trade.OnTradeOpened += station => opened++;
        _trade.OnTradeClosed += station => closed++;

        Assert.IsTrue(_trade.Open(_station));
        Assert.IsFalse(_trade.Open(new FakeTradeStation { StationId = "other" }));
        Assert.AreSame(_station, _trade.CurrentStation);
        _trade.Close();
        _trade.Close();

        Assert.IsFalse(_trade.IsOpen);
        Assert.AreEqual(1, opened);
        Assert.AreEqual(1, closed);
    }
}
