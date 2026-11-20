using System.Collections.Generic;

// A place where trash is traded for coral seedlings (the MapLandmark reefs). Implemented in the scene.
public interface IReefTradeStation
{
    string StationId { get; }
    string DisplayName { get; }
    string Tagline { get; }
    IReadOnlyList<TradeOffer> Offers { get; }
}
