using System;
using System.Collections.Generic;

// Passive view of the trade menu at a reef; ReefTradePresenter drives it.
public interface IReefTradeView
{
    event Action<int> OnOfferHovered;
    event Action<int> OnTradeClicked;
    event Action OnCloseClicked;

    void SetVisible(bool visible);
    void SetTitle(string title, string tagline);
    void SetOffers(IReadOnlyList<TradeOfferLine> offers);
    void SetSelectedOffer(int index);
}
