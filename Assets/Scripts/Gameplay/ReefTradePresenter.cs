using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// Turns IReefTradeService state into the passive IReefTradeView and trade-menu input into service calls.
// Rebuilds the rows whenever something they show changes (held trash, seedlings, wellness, unlocks, stock).
public sealed class ReefTradePresenter : IDisposable
{
    private readonly IReefTradeView _view;
    private readonly IReefTradeService _trade;
    private readonly ITrashCollectionService _trash;
    private readonly ICoralSeedlingService _seedlings;
    private readonly IWellnessService _wellness;
    private readonly ICoralUnlockService _unlocks;
    private readonly IInputService _input;
    private readonly TrashCatalog _trashCatalog;
    private readonly CoralCatalog _coralCatalog;
    private readonly List<TradeOfferLine> _lines = new List<TradeOfferLine>();

    private int _selected;
    // The key that opened the menu must not also navigate or trade in the same frame.
    private bool _ignoreInputOnce;

    public IReadOnlyList<TradeOfferLine> Lines => _lines;
    public int Selected => _selected;

    public ReefTradePresenter(IReefTradeView view, IReefTradeService trade, ITrashCollectionService trash,
                              ICoralSeedlingService seedlings, IWellnessService wellness, ICoralUnlockService unlocks,
                              IInputService input, TrashCatalog trashCatalog, CoralCatalog coralCatalog)
    {
        _view = view;
        _trade = trade;
        _trash = trash;
        _seedlings = seedlings;
        _wellness = wellness;
        _unlocks = unlocks;
        _input = input;
        _trashCatalog = trashCatalog;
        _coralCatalog = coralCatalog;

        _trade.OnTradeOpened += HandleOpened;
        _trade.OnTradeClosed += HandleClosed;
        _trade.OnTradeCompleted += HandleTradeCompleted;
        _trash.OnHeldCountChanged += HandleHeldChanged;
        _seedlings.OnSeedlingsChanged += HandleSeedlingsChanged;
        _wellness.OnScoreChanged += HandleScoreChanged;
        _unlocks.OnCoralUnlocked += HandleCoralUnlocked;
        _view.OnOfferHovered += Select;
        _view.OnTradeClicked += HandleTradeClicked;
        _view.OnCloseClicked += HandleCloseClicked;
        _view.SetVisible(false);
    }

    public void Dispose()
    {
        _trade.OnTradeOpened -= HandleOpened;
        _trade.OnTradeClosed -= HandleClosed;
        _trade.OnTradeCompleted -= HandleTradeCompleted;
        _trash.OnHeldCountChanged -= HandleHeldChanged;
        _seedlings.OnSeedlingsChanged -= HandleSeedlingsChanged;
        _wellness.OnScoreChanged -= HandleScoreChanged;
        _unlocks.OnCoralUnlocked -= HandleCoralUnlocked;
        _view.OnOfferHovered -= Select;
        _view.OnTradeClicked -= HandleTradeClicked;
        _view.OnCloseClicked -= HandleCloseClicked;
    }

    public void Tick()
    {
        if (!_trade.IsOpen) return;
        if (_ignoreInputOnce)
        {
            _ignoreInputOnce = false;
            return;
        }

        if (_input.IsTradeCloseTriggered())
        {
            _trade.Close();
            return;
        }

        int step = _input.GetTradeOfferNavigation();
        if (step != 0 && _lines.Count > 0) Select((_selected + step + _lines.Count) % _lines.Count);
        if (_input.IsTradeConfirmTriggered()) TryTradeSelected();
    }

    public bool TryTradeSelected()
    {
        IReefTradeStation station = _trade.CurrentStation;
        if (station == null || _selected < 0 || _selected >= station.Offers.Count) return false;
        return _trade.TryTrade(station, station.Offers[_selected]);
    }

    // ── Rows ──────────────────────────────────────────────────────────────────

    private void Rebuild()
    {
        _lines.Clear();
        IReefTradeStation station = _trade.CurrentStation;
        if (station == null) return;

        foreach (TradeOffer offer in station.Offers)
            _lines.Add(BuildLine(station, offer));
        _view.SetOffers(_lines);
        _view.SetSelectedOffer(_selected);
    }

    private TradeOfferLine BuildLine(IReefTradeStation station, TradeOffer offer)
    {
        var inputs = new List<TradeInputLine>();
        if (offer.inputs != null)
            foreach (TradeInput input in offer.inputs)
            {
                if (input == null) continue;
                TrashCatalog.Entry entry = _trashCatalog != null ? _trashCatalog.Find(input.trashId) : null;
                inputs.Add(new TradeInputLine(TrashName(input.trashId), entry?.icon, _trash.GetHeld(input.trashId), input.amount));
            }

        TradeOfferAvailability availability = _trade.Evaluate(station, offer);
        int remaining = _trade.GetRemainingStock(station, offer);
        return new TradeOfferLine(inputs, CoralName(offer.rewardType), CoralIcon(offer.rewardType), offer.rewardAmount,
            _seedlings.GetCount(offer.rewardType), availability.CanTrade, ReasonText(availability), StockText(remaining));
    }

    public string ReasonText(TradeOfferAvailability availability)
    {
        switch (availability.Reason)
        {
            case TradeBlockReason.SoldOut:        return "Ausverkauft";
            case TradeBlockReason.CoralLocked:    return "Noch nicht freigeschaltet";
            case TradeBlockReason.WellnessTooLow: return "Ab Wellness " + FormatWellness(availability.RequiredWellness);
            case TradeBlockReason.NotEnoughTrash: return "Zu wenig " + TrashName(availability.MissingTrashId);
            default:                              return string.Empty;
        }
    }

    public static string StockText(int remaining) => remaining < 0 ? string.Empty : "Noch " + remaining + "×";

    // German decimal comma; string replace instead of a de-DE culture, which is not guaranteed on every player.
    public static string FormatWellness(float value) =>
        value.ToString("0.0#", CultureInfo.InvariantCulture).Replace('.', ',');

    private string TrashName(string trashId)
    {
        TrashCatalog.Entry entry = _trashCatalog != null ? _trashCatalog.Find(trashId) : null;
        return entry != null && !string.IsNullOrEmpty(entry.displayName) ? entry.displayName : trashId;
    }

    private string CoralName(CoralType type)
    {
        CoralCatalog.Entry entry = _coralCatalog != null ? _coralCatalog.Find(type) : null;
        return entry != null && !string.IsNullOrEmpty(entry.displayName) ? entry.displayName : type.ToString();
    }

    private Sprite CoralIcon(CoralType type) => _coralCatalog != null ? _coralCatalog.Find(type)?.icon : null;

    // ── Events ────────────────────────────────────────────────────────────────

    private void HandleOpened(IReefTradeStation station)
    {
        _ignoreInputOnce = true;
        _view.SetTitle(station.DisplayName, station.Tagline);
        _selected = 0;
        Rebuild();
        for (int i = 0; i < _lines.Count; i++)
        {
            if (!_lines[i].CanTrade) continue;
            _selected = i;
            break;
        }
        _view.SetSelectedOffer(_selected);
        _view.SetVisible(true);
    }

    private void HandleClosed(IReefTradeStation station)
    {
        _lines.Clear();
        _view.SetVisible(false);
    }

    private void HandleCloseClicked() => _trade.Close();

    private void Select(int index)
    {
        if (index < 0 || index >= _lines.Count || index == _selected) return;
        _selected = index;
        _view.SetSelectedOffer(index);
    }

    private void HandleTradeClicked(int index)
    {
        if (!_trade.IsOpen || index < 0 || index >= _lines.Count) return;
        Select(index);
        TryTradeSelected();
    }

    private void HandleTradeCompleted(IReefTradeStation station, TradeOffer offer) => RefreshIfOpen();
    private void HandleHeldChanged(string trashId, int count) => RefreshIfOpen();
    private void HandleSeedlingsChanged(CoralType type, int count) => RefreshIfOpen();
    private void HandleScoreChanged(float score) => RefreshIfOpen();
    private void HandleCoralUnlocked(CoralType type) => RefreshIfOpen();

    private void RefreshIfOpen()
    {
        if (_trade.IsOpen) Rebuild();
    }
}
