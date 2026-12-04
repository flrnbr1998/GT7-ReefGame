using System;

// Crafting session + rules at the reef stations (named "trade" in code since Prompt 4, "Craften" for the player):
// which station is open, whether a recipe is shown and craftable (and why not), the craft itself.
// Knows neither UI nor scene; the station opens it, ReefTradeController/-Presenter show it.
public interface IReefTradeService
{
    bool IsOpen { get; }
    IReefTradeStation CurrentStation { get; }

    event Action<IReefTradeStation> OnTradeOpened;
    event Action<IReefTradeStation> OnTradeClosed;
    event Action<IReefTradeStation, TradeOffer> OnTradeCompleted;

    bool Open(IReefTradeStation station);
    void Close();

    TradeOfferAvailability Evaluate(IReefTradeStation station, TradeOffer offer);
    // False for locked coral recipes and recipes waiting for a reef state: the station does not list them.
    bool IsRevealed(IReefTradeStation station, TradeOffer offer);
    // -1 = unlimited.
    int GetRemainingStock(IReefTradeStation station, TradeOffer offer);
    bool TryTrade(IReefTradeStation station, TradeOffer offer);
}
