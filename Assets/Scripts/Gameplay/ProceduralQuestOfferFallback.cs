using System;
using VContainer.Unity;

// Stand-in presentation for procedural quest offers until courier animals deliver them (Prompt 4 replaces this
// entry point): every offer is announced as a notification, J accepts the newest pending one, completion and
// expiry are announced too. Offers are also listed in the quest log as "Verfügbar".
public sealed class ProceduralQuestOfferFallback : IStartable, ITickable, IDisposable
{
    private readonly IProceduralQuestService _offers;
    private readonly IInputService _input;
    private readonly IHUDService _hud;
    private readonly IDialogService _dialogs;
    private readonly IReefTradeService _trade;

    public ProceduralQuestOfferFallback(IProceduralQuestService offers, IInputService input, IHUDService hud,
        IDialogService dialogs, IReefTradeService trade)
    {
        _offers = offers;
        _input = input;
        _hud = hud;
        _dialogs = dialogs;
        _trade = trade;
    }

    public void Start()
    {
        _offers.OnQuestOffered += HandleOffered;
        _offers.OnOfferAccepted += HandleAccepted;
        _offers.OnOfferWithdrawn += HandleWithdrawn;
        _offers.OnOfferCompleted += HandleCompleted;
    }

    public void Dispose()
    {
        _offers.OnQuestOffered -= HandleOffered;
        _offers.OnOfferAccepted -= HandleAccepted;
        _offers.OnOfferWithdrawn -= HandleWithdrawn;
        _offers.OnOfferCompleted -= HandleCompleted;
    }

    public void Tick()
    {
        if (_offers.PendingOffers.Count == 0) return;
        if (_dialogs.IsActive || _trade.IsOpen || !_input.IsQuestOfferAcceptTriggered()) return;
        _offers.Accept(_offers.PendingOffers[_offers.PendingOffers.Count - 1]);
    }

    private void HandleOffered(QuestOffer offer) =>
        _hud.ShowNotification($"Neue Aufgabe: {offer.Quest.displayText}  [J] annehmen");

    private void HandleAccepted(QuestOffer offer) =>
        _hud.ShowNotification($"Aufgabe angenommen: {offer.Quest.displayText}");

    private void HandleWithdrawn(QuestOffer offer)
    {
        if (offer.WithdrawReason == OfferWithdrawReason.Expired)
            _hud.ShowNotification("Ein Aufgaben-Angebot ist verfallen.");
    }

    private void HandleCompleted(QuestOffer offer) =>
        _hud.ShowNotification(string.IsNullOrEmpty(offer.RewardText)
            ? "Aufgabe erledigt!"
            : $"Aufgabe erledigt: {offer.RewardText} erhalten");
}
