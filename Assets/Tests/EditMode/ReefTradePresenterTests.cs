using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class ReefTradePresenterTests
{
    private sealed class FakeView : IReefTradeView
    {
        public event Action<int> OnOfferHovered;
        public event Action<int> OnTradeClicked;
        public event Action OnCloseClicked;

        public bool Visible;
        public string Title;
        public string Tagline;
        public List<TradeOfferLine> Offers = new List<TradeOfferLine>();
        public int Selected = -1;

        public void SetVisible(bool visible) => Visible = visible;

        public void SetTitle(string title, string tagline)
        {
            Title = title;
            Tagline = tagline;
        }

        public void SetOffers(IReadOnlyList<TradeOfferLine> offers) => Offers = offers.ToList();
        public void SetSelectedOffer(int index) => Selected = index;

        public void Hover(int index) => OnOfferHovered?.Invoke(index);
        public void Click(int index) => OnTradeClicked?.Invoke(index);
        public void ClickClose() => OnCloseClicked?.Invoke();
    }

    private FakeView _view;
    private FakeTradeInput _input;
    private TrashCollectionService _trash;
    private CoralSeedlingService _seedlings;
    private TradeFakeUnlocks _unlocks;
    private TradeFakeWellness _wellness;
    private ReefTradeService _trade;
    private FakeTradeStation _station;
    private TrashCatalog _trashCatalog;
    private CoralCatalog _coralCatalog;
    private ReefTradePresenter _presenter;

    [SetUp]
    public void SetUp()
    {
        _view = new FakeView();
        _input = new FakeTradeInput();
        _trash = new TrashCollectionService();
        _seedlings = new CoralSeedlingService(new[] { new SeedlingStock(CoralType.BubbleCoral, 5) });
        _unlocks = new TradeFakeUnlocks();
        _unlocks.Unlock(CoralType.RedCoral);
        _wellness = new TradeFakeWellness();
        _trade = new ReefTradeService(_trash, _seedlings, _unlocks, _wellness);

        _trashCatalog = ScriptableObject.CreateInstance<TrashCatalog>();
        _trashCatalog.entries = new[]
        {
            new TrashCatalog.Entry { trashId = "becher", displayName = "Becher" },
            new TrashCatalog.Entry { trashId = "fass", displayName = "Fass" },
        };
        _coralCatalog = ScriptableObject.CreateInstance<CoralCatalog>();
        _coralCatalog.entries = new[]
        {
            new CoralCatalog.Entry { coralType = CoralType.BubbleCoral, displayName = "Blasenkoralle" },
            new CoralCatalog.Entry { coralType = CoralType.RedCoral, displayName = "Rote Koralle" },
        };

        _station = new FakeTradeStation();
        _station.OfferList.Add(TradeOffers.Offer("cups", CoralType.BubbleCoral, 1, ("becher", 2)));
        _station.OfferList.Add(TradeOffers.Offer("red", CoralType.RedCoral, 1, ("fass", 1)).Wellness(1.6f));
        _station.OfferList.Add(TradeOffers.Offer("bundle", CoralType.BubbleCoral, 3, ("becher", 1), ("fass", 1)));

        _presenter = new ReefTradePresenter(_view, _trade, _trash, _seedlings, _wellness, _unlocks, _input,
            _trashCatalog, _coralCatalog);
    }

    [TearDown]
    public void TearDown()
    {
        _presenter.Dispose();
        UnityEngine.Object.DestroyImmediate(_trashCatalog);
        UnityEngine.Object.DestroyImmediate(_coralCatalog);
    }

    [Test]
    public void Open_ShowsTitleAndOneLinePerOffer()
    {
        _trade.Open(_station);

        Assert.IsTrue(_view.Visible);
        Assert.AreEqual("Gelbes Riff", _view.Title);
        Assert.AreEqual("Testriff", _view.Tagline);
        Assert.AreEqual(3, _view.Offers.Count);
        Assert.AreEqual("Blasenkoralle", _view.Offers[0].RewardName);
        Assert.AreEqual(5, _view.Offers[0].RewardOwned, "start stock of the test");
    }

    [Test]
    public void CoralLines_ShowWhatTheCoralDecomposesAndItsRadius()
    {
        _presenter.Dispose();
        var ecology = new CoralEcologySettings
        {
            corals = new List<CoralEcologyEntry>
            {
                new CoralEcologyEntry(CoralType.BubbleCoral, 14f, 15f, 2, 2, 6, Color.white, "becher"),
                new CoralEcologyEntry(CoralType.RedCoral, 20f, 30f, 4, 2, 4, Color.red, "fass", "unbekannt"),
            },
        };
        _presenter = new ReefTradePresenter(_view, _trade, _trash, _seedlings, _wellness, _unlocks, _input,
            _trashCatalog, _coralCatalog, ecology: ecology);

        _trade.Open(_station);

        Assert.AreEqual("zersetzt: Becher · 14 m", CoralPlanningText.Line(_view.Offers[0].Decomposes));
        Assert.AreEqual("Fass, unbekannt · 20 m", CoralPlanningText.Detail(_view.Offers[1].Decomposes),
            "catalog name, else the trashId");
        Assert.IsNotNull(_view.Offers[0].DecomposeIcons);
    }

    [Test]
    public void CoralLines_WithoutEcologySettings_ShowNoDecomposeInfo()
    {
        _trade.Open(_station);

        Assert.IsTrue(_view.Offers[0].Decomposes.IsEmpty);
        Assert.AreEqual(string.Empty, CoralPlanningText.Line(_view.Offers[0].Decomposes));
    }

    [Test]
    public void Lines_ShowHeldAndNeeded_AndTheReasonWhenShort()
    {
        _trash.Collect("becher", 1);
        _trade.Open(_station);

        TradeOfferLine cups = _view.Offers[0];
        Assert.AreEqual(1, cups.Inputs[0].Held);
        Assert.AreEqual(2, cups.Inputs[0].Needed);
        Assert.IsFalse(cups.Inputs[0].Enough);
        Assert.IsFalse(cups.CanTrade);
        Assert.AreEqual("Zu wenig Becher", cups.BlockedReason);

        Assert.AreEqual("Ab Wellness 1,6", _view.Offers[1].BlockedReason);
        Assert.AreEqual("Zu wenig Fass", _view.Offers[2].BlockedReason);
    }

    [Test]
    public void Lines_Tradable_HaveNoReason()
    {
        _trash.Collect("becher", 2);
        _trade.Open(_station);

        Assert.IsTrue(_view.Offers[0].CanTrade);
        Assert.AreEqual(string.Empty, _view.Offers[0].BlockedReason);
        Assert.IsTrue(_view.Offers[0].Inputs[0].Enough);
    }

    [Test]
    public void ReasonText_ForLockedAndSoldOut()
    {
        Assert.AreEqual("Noch nicht freigeschaltet", _presenter.ReasonText(TradeOfferAvailability.Locked(CoralType.TreeCoral)));
        Assert.AreEqual("Ausverkauft", _presenter.ReasonText(TradeOfferAvailability.SoldOut));
        Assert.AreEqual(string.Empty, ReefTradePresenter.StockText(-1));
        Assert.AreEqual("Noch 2×", ReefTradePresenter.StockText(2));
    }

    [Test]
    public void Open_SelectsTheFirstTradableOffer()
    {
        _trash.Collect("becher", 1);
        _trash.Collect("fass", 1);
        _trade.Open(_station);

        Assert.AreEqual(2, _presenter.Selected, "cups needs 2 Becher, red needs wellness 1,6");
        Assert.AreEqual(2, _view.Selected);
    }

    [Test]
    public void Keys_AreIgnoredInTheFrameTheMenuOpened()
    {
        _trash.Collect("becher", 2);
        _trade.Open(_station);
        _input.Confirm = true;

        _presenter.Tick();

        Assert.AreEqual(2, _trash.GetHeld("becher"));
        Assert.IsTrue(_trade.IsOpen);
    }

    [Test]
    public void Confirm_TradesTheSelectedOffer_AndRefreshesTheLines()
    {
        _trash.Collect("becher", 2);
        _trade.Open(_station);
        _presenter.Tick();
        _input.Confirm = true;

        _presenter.Tick();

        Assert.AreEqual(0, _trash.GetHeld("becher"));
        Assert.AreEqual(6, _seedlings.GetCount(CoralType.BubbleCoral));
        Assert.AreEqual(6, _view.Offers[0].RewardOwned);
        Assert.IsFalse(_view.Offers[0].CanTrade);
    }

    [Test]
    public void Confirm_OnABlockedOffer_DoesNothing()
    {
        _trade.Open(_station);
        _presenter.Tick();
        _input.Confirm = true;

        _presenter.Tick();

        Assert.AreEqual(5, _seedlings.GetCount(CoralType.BubbleCoral));
        Assert.IsTrue(_trade.IsOpen);
    }

    [Test]
    public void Navigation_WrapsAround()
    {
        _trade.Open(_station);
        _presenter.Tick();

        _input.Navigation = -1;
        _presenter.Tick();
        Assert.AreEqual(2, _presenter.Selected);

        _input.Navigation = 1;
        _presenter.Tick();
        Assert.AreEqual(0, _presenter.Selected);
        Assert.AreEqual(0, _view.Selected);
    }

    [Test]
    public void Close_Key_ClosesTheMenu()
    {
        _trade.Open(_station);
        _presenter.Tick();
        _input.Close = true;

        _presenter.Tick();

        Assert.IsFalse(_trade.IsOpen);
        Assert.IsFalse(_view.Visible);
    }

    [Test]
    public void Mouse_HoverSelects_ClickTrades_CloseButtonCloses()
    {
        _trash.Collect("becher", 1);
        _trash.Collect("fass", 1);
        _trade.Open(_station);

        _view.Hover(0);
        Assert.AreEqual(0, _presenter.Selected);

        _view.Click(2);
        Assert.AreEqual(2, _presenter.Selected);
        Assert.AreEqual(8, _seedlings.GetCount(CoralType.BubbleCoral));

        _view.ClickClose();
        Assert.IsFalse(_trade.IsOpen);
    }

    [Test]
    public void WellnessChange_WhileOpen_UpdatesTheReason()
    {
        _trash.Collect("fass", 1);
        _trade.Open(_station);
        Assert.IsFalse(_view.Offers[1].CanTrade);

        _wellness.Score = 1.7f;

        Assert.IsTrue(_view.Offers[1].CanTrade);
    }

    [Test]
    public void FormatWellness_UsesADecimalComma()
    {
        Assert.AreEqual("1,6", ReefTradePresenter.FormatWellness(1.6f));
        Assert.AreEqual("1,25", ReefTradePresenter.FormatWellness(1.25f));
        Assert.AreEqual("2,0", ReefTradePresenter.FormatWellness(2f));
    }

    [Test]
    public void LockedRecipes_AreHidden_AndCounted()
    {
        _station.OfferList.Add(TradeOffers.Offer("tree", CoralType.TreeCoral, 1, ("fass", 1)));
        _station.OfferList.Add(TradeOffers.Offer("tree_state", CoralType.BubbleCoral, 1, ("fass", 1)).State(ReefState.Restored));
        _trade.Open(_station);

        Assert.AreEqual(3, _view.Offers.Count, "locked coral and missing reef state stay hidden");
        Assert.AreEqual(2, _presenter.HiddenCount);
        Assert.AreEqual("Testriff · 2 Rezepte noch verborgen", _view.Tagline);
    }

    [Test]
    public void HiddenLines_DoNotShiftWhichRecipeIsCrafted()
    {
        _station.OfferList.Insert(0, TradeOffers.Offer("tree", CoralType.TreeCoral, 1, ("becher", 1)));
        _trash.Collect("becher", 2);
        _trade.Open(_station);
        _presenter.Tick();
        _input.Confirm = true;

        _presenter.Tick();

        Assert.AreEqual(6, _seedlings.GetCount(CoralType.BubbleCoral), "the first visible line is the cups recipe");
        Assert.AreEqual(0, _seedlings.GetCount(CoralType.TreeCoral));
    }

    [Test]
    public void ReasonText_ForReefState()
    {
        Assert.AreEqual("Ab Riff-Zustand „Wiederhergestellt“",
            _presenter.ReasonText(TradeOfferAvailability.State(ReefState.Restored)));
    }

    [Test]
    public void TaglineText_WithoutHiddenRecipes_IsTheTagline()
    {
        Assert.AreEqual("Riff", ReefTradePresenter.TaglineText("Riff", 0));
        Assert.AreEqual("1 Rezept noch verborgen", ReefTradePresenter.TaglineText("", 1));
    }
}
