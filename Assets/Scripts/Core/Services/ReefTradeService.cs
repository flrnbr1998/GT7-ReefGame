using System;
using System.Collections.Generic;

// The crafting rules of the reef stations (kept under the trade name so assets and scene references stay valid).
public class ReefTradeService : IReefTradeService, ISaveContributor
{
    private readonly ITrashCollectionService _trash;
    private readonly ICoralSeedlingService _seedlings;
    private readonly ICoralUnlockService _unlocks;
    private readonly IWellnessService _wellness;
    private readonly IReefStateService _reefState;
    private readonly IDecorCoralService _decor;
    // Trades done per "stationId/offerId"; saved with the slot, so limited offers stay sold out.
    private readonly Dictionary<string, int> _traded = new Dictionary<string, int>();

    public bool IsOpen => CurrentStation != null;
    public IReefTradeStation CurrentStation { get; private set; }

    public event Action<IReefTradeStation> OnTradeOpened;
    public event Action<IReefTradeStation> OnTradeClosed;
    public event Action<IReefTradeStation, TradeOffer> OnTradeCompleted;

    public ReefTradeService(ITrashCollectionService trash, ICoralSeedlingService seedlings,
                            ICoralUnlockService unlocks, IWellnessService wellness,
                            IReefStateService reefState, IDecorCoralService decor)
    {
        _trash = trash;
        _seedlings = seedlings;
        _unlocks = unlocks;
        _wellness = wellness;
        _reefState = reefState;
        _decor = decor;
    }

    // Without reef state or decor (older tests): ReefStateAtLeast never holds, decor recipes stay hidden.
    public ReefTradeService(ITrashCollectionService trash, ICoralSeedlingService seedlings,
                            ICoralUnlockService unlocks, IWellnessService wellness)
        : this(trash, seedlings, unlocks, wellness, null, null) { }

    public bool Open(IReefTradeStation station)
    {
        if (station == null || IsOpen) return false;
        CurrentStation = station;
        OnTradeOpened?.Invoke(station);
        return true;
    }

    public void Close()
    {
        if (!IsOpen) return;
        IReefTradeStation station = CurrentStation;
        CurrentStation = null;
        OnTradeClosed?.Invoke(station);
    }

    public TradeOfferAvailability Evaluate(IReefTradeStation station, TradeOffer offer)
    {
        if (offer == null) return TradeOfferAvailability.SoldOut;
        if (GetRemainingStock(station, offer) == 0) return TradeOfferAvailability.SoldOut;

        if (offer.conditions != null)
        {
            foreach (TradeCondition condition in offer.conditions)
                if (condition != null && condition.type == TradeConditionType.WellnessAtLeast && _wellness.Score < condition.wellness)
                    return TradeOfferAvailability.Wellness(condition.wellness);
            foreach (TradeCondition condition in offer.conditions)
                if (condition != null && condition.type == TradeConditionType.ReefStateAtLeast && !ReefStateReached(condition.reefState))
                    return TradeOfferAvailability.State(condition.reefState);
            foreach (TradeCondition condition in offer.conditions)
                if (condition != null && condition.type == TradeConditionType.CoralUnlocked && !_unlocks.IsUnlocked(condition.coralType))
                    return TradeOfferAvailability.Locked(condition.coralType);
        }
        // A coral recipe is only craftable once its coral is unlocked, with or without an explicit condition.
        if (!offer.IsDecor && !_unlocks.IsUnlocked(offer.rewardType)) return TradeOfferAvailability.Locked(offer.rewardType);
        if (offer.IsDecor && (_decor == null || string.IsNullOrWhiteSpace(offer.rewardDecorId))) return TradeOfferAvailability.SoldOut;

        IReadOnlyList<(string trashId, int amount)> cost = offer.Cost();
        if (!_trash.CanSpend(cost))
            foreach ((string trashId, int amount) in cost)
                if (amount > 0 && _trash.GetHeld(trashId) < RequiredTotal(cost, trashId))
                    return TradeOfferAvailability.Trash(trashId);

        return TradeOfferAvailability.Available;
    }

    // Locked coral recipes and recipes waiting for a better reef state are not shown at the station at all; the
    // reasons the player can act on (wellness, trash, sold out) stay visible.
    public bool IsRevealed(IReefTradeStation station, TradeOffer offer)
    {
        if (offer == null) return false;
        if (offer.IsDecor && (_decor == null || string.IsNullOrWhiteSpace(offer.rewardDecorId))) return false;
        if (!offer.IsDecor && !_unlocks.IsUnlocked(offer.rewardType)) return false;
        if (offer.conditions == null) return true;
        foreach (TradeCondition condition in offer.conditions)
        {
            if (condition == null) continue;
            if (condition.type == TradeConditionType.CoralUnlocked && !_unlocks.IsUnlocked(condition.coralType)) return false;
            if (condition.type == TradeConditionType.ReefStateAtLeast && !ReefStateReached(condition.reefState)) return false;
        }
        return true;
    }

    private bool ReefStateReached(ReefState required) => _reefState != null && _reefState.CurrentState >= required;

    public int GetRemainingStock(IReefTradeStation station, TradeOffer offer)
    {
        if (offer == null || !offer.HasLimitedStock) return -1;
        _traded.TryGetValue(StockKey(station, offer), out int traded);
        return Math.Max(0, offer.stockPerSession - traded);
    }

    public void Capture(SaveGameData data)
    {
        data.tradesDone = new List<CountSaveData>(_traded.Count);
        foreach (KeyValuePair<string, int> pair in _traded)
            if (pair.Value > 0) data.tradesDone.Add(new CountSaveData(pair.Key, pair.Value));
    }

    public void Restore(SaveGameData data)
    {
        _traded.Clear();
        if (data.tradesDone == null) return;
        foreach (CountSaveData entry in data.tradesDone)
            if (entry != null && !string.IsNullOrEmpty(entry.id) && entry.count > 0) _traded[entry.id] = entry.count;
    }

    public bool TryTrade(IReefTradeStation station, TradeOffer offer)
    {
        if (!Evaluate(station, offer).CanTrade) return false;
        if (!_trash.TrySpend(offer.Cost())) return false;

        if (offer.HasLimitedStock)
        {
            string key = StockKey(station, offer);
            _traded.TryGetValue(key, out int traded);
            _traded[key] = traded + 1;
        }
        if (offer.IsDecor) _decor.Add(offer.rewardDecorId, offer.rewardAmount);
        else _seedlings.Add(offer.rewardType, offer.rewardAmount);
        OnTradeCompleted?.Invoke(station, offer);
        return true;
    }

    private static int RequiredTotal(IReadOnlyList<(string trashId, int amount)> cost, string trashId)
    {
        int total = 0;
        foreach ((string id, int amount) in cost)
            if (amount > 0 && TrashId.Matches(id, trashId)) total += amount;
        return total;
    }

    // Offers without an id fall back to their position in the list, which is stable within a session.
    private static string StockKey(IReefTradeStation station, TradeOffer offer)
    {
        string stationId = station != null ? station.StationId : string.Empty;
        string offerId = !string.IsNullOrEmpty(offer.offerId)
            ? offer.offerId
            : station?.Offers != null ? "#" + IndexOf(station.Offers, offer) : "#";
        return stationId + "/" + offerId;
    }

    private static int IndexOf(IReadOnlyList<TradeOffer> offers, TradeOffer offer)
    {
        for (int i = 0; i < offers.Count; i++)
            if (ReferenceEquals(offers[i], offer)) return i;
        return -1;
    }
}
