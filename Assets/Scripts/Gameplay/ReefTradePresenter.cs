using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// Turns IReefTradeService state into the passive IReefTradeView (the crafting menu of a reef) and menu input into
// service calls. Shows only revealed recipes (IReefTradeService.IsRevealed) and how many are still hidden; rebuilds
// whenever something a row shows changes (held trash, seedlings, decor stock, wellness, reef state, unlocks, stock).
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
    private readonly IDecorCoralService _decor;
    private readonly DecorCoralCatalog _decorCatalog;
    private readonly IReefStateService _reefState;
    private readonly CoralEcologySettings _ecology;
    private readonly List<TradeOfferLine> _lines = new List<TradeOfferLine>();
    // The recipe behind each visible line.
    private readonly List<TradeOffer> _offers = new List<TradeOffer>();

    private int _selected;
    // The key that opened the menu must not also navigate or trade in the same frame.
    private bool _ignoreInputOnce;

    public IReadOnlyList<TradeOfferLine> Lines => _lines;
    public int Selected => _selected;
    public int HiddenCount { get; private set; }

    public ReefTradePresenter(IReefTradeView view, IReefTradeService trade, ITrashCollectionService trash,
                              ICoralSeedlingService seedlings, IWellnessService wellness, ICoralUnlockService unlocks,
                              IInputService input, TrashCatalog trashCatalog, CoralCatalog coralCatalog,
                              IDecorCoralService decor = null, DecorCoralCatalog decorCatalog = null,
                              IReefStateService reefState = null, CoralEcologySettings ecology = null)
    {
        _ecology = ecology;
        _view = view;
        _trade = trade;
        _trash = trash;
        _seedlings = seedlings;
        _wellness = wellness;
        _unlocks = unlocks;
        _input = input;
        _trashCatalog = trashCatalog;
        _coralCatalog = coralCatalog;
        _decor = decor;
        _decorCatalog = decorCatalog;
        _reefState = reefState;

        _trade.OnTradeOpened += HandleOpened;
        _trade.OnTradeClosed += HandleClosed;
        _trade.OnTradeCompleted += HandleTradeCompleted;
        _trash.OnHeldCountChanged += HandleHeldChanged;
        _seedlings.OnSeedlingsChanged += HandleSeedlingsChanged;
        _wellness.OnScoreChanged += HandleScoreChanged;
        _unlocks.OnCoralUnlocked += HandleCoralUnlocked;
        if (_decor != null) _decor.OnDecorCountChanged += HandleDecorChanged;
        if (_reefState != null) _reefState.OnReefStateChanged += HandleReefStateChanged;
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
        if (_decor != null) _decor.OnDecorCountChanged -= HandleDecorChanged;
        if (_reefState != null) _reefState.OnReefStateChanged -= HandleReefStateChanged;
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
        if (station == null || _selected < 0 || _selected >= _offers.Count) return false;
        return _trade.TryTrade(station, _offers[_selected]);
    }

    // ── Rows ──────────────────────────────────────────────────────────────────

    private void Rebuild()
    {
        _lines.Clear();
        _offers.Clear();
        HiddenCount = 0;
        IReefTradeStation station = _trade.CurrentStation;
        if (station == null) return;

        foreach (TradeOffer offer in station.Offers)
        {
            if (!_trade.IsRevealed(station, offer))
            {
                HiddenCount++;
                continue;
            }
            _offers.Add(offer);
            _lines.Add(BuildLine(station, offer));
        }
        if (_selected >= _lines.Count) _selected = Math.Max(0, _lines.Count - 1);
        _view.SetTitle(station.DisplayName, TaglineText(station.Tagline, HiddenCount));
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
        if (offer.IsDecor)
            return new TradeOfferLine(inputs, DecorName(offer.rewardDecorId), DecorIcon(offer.rewardDecorId), offer.rewardAmount,
                _decor != null ? _decor.GetCount(offer.rewardDecorId) : 0, availability.CanTrade, ReasonText(availability),
                StockText(remaining));
        CoralDecomposeInfo decomposes = _ecology != null
            ? CoralPlanningText.Describe(_ecology, offer.rewardType, _trashCatalog)
            : default;
        return new TradeOfferLine(inputs, CoralName(offer.rewardType), CoralIcon(offer.rewardType), offer.rewardAmount,
            _seedlings.GetCount(offer.rewardType), availability.CanTrade, ReasonText(availability), StockText(remaining),
            decomposes, decomposes.Icons(_trashCatalog));
    }

    public static string TaglineText(string tagline, int hidden)
    {
        if (hidden <= 0) return tagline;
        string hint = hidden == 1 ? "1 Rezept noch verborgen" : hidden + " Rezepte noch verborgen";
        return string.IsNullOrEmpty(tagline) ? hint : tagline + " · " + hint;
    }

    public string ReasonText(TradeOfferAvailability availability)
    {
        switch (availability.Reason)
        {
            case TradeBlockReason.SoldOut:        return "Ausverkauft";
            case TradeBlockReason.CoralLocked:    return "Noch nicht freigeschaltet";
            case TradeBlockReason.WellnessTooLow: return "Ab Wellness " + FormatWellness(availability.RequiredWellness);
            case TradeBlockReason.ReefStateTooLow: return "Ab Riff-Zustand „" + ReefStateLabels.Name(availability.RequiredState) + "“";
            case TradeBlockReason.NotEnoughTrash: return "Zu wenig " + TrashName(availability.MissingTrashId);
            default:                              return string.Empty;
        }
    }

    public static string StockText(int remaining) => remaining < 0 ? string.Empty : "Noch " + remaining + "×";

    // German decimal comma; string replace instead of a de-DE culture, which is not guaranteed on every player.
    public static string FormatWellness(float value) =>
        value.ToString("0.0#", CultureInfo.InvariantCulture).Replace('.', ',');

    private string TrashName(string trashId) => CoralPlanningText.TrashName(_trashCatalog, trashId);

    private string CoralName(CoralType type)
    {
        CoralCatalog.Entry entry = _coralCatalog != null ? _coralCatalog.Find(type) : null;
        return entry != null && !string.IsNullOrEmpty(entry.displayName) ? entry.displayName : type.ToString();
    }

    private Sprite CoralIcon(CoralType type) => _coralCatalog != null ? _coralCatalog.Find(type)?.icon : null;

    private string DecorName(string id)
    {
        DecorCoralCatalog.Entry entry = _decorCatalog != null ? _decorCatalog.Find(id) : null;
        return entry != null && !string.IsNullOrEmpty(entry.displayName) ? entry.displayName : id;
    }

    private Sprite DecorIcon(string id) => _decorCatalog != null ? _decorCatalog.Find(id)?.icon : null;

    // ── Events ────────────────────────────────────────────────────────────────

    private void HandleOpened(IReefTradeStation station)
    {
        _ignoreInputOnce = true;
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
    private void HandleDecorChanged(string id, int count) => RefreshIfOpen();
    private void HandleReefStateChanged(ReefState previous, ReefState current) => RefreshIfOpen();

    private void RefreshIfOpen()
    {
        if (_trade.IsOpen) Rebuild();
    }
}
