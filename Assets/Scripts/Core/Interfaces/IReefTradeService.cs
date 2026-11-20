using System;

// Trade session + rules: which station is open, whether an offer is affordable (and why not), the trade itself.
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
    // -1 = unlimited.
    int GetRemainingStock(IReefTradeStation station, TradeOffer offer);
    bool TryTrade(IReefTradeStation station, TradeOffer offer);
}
