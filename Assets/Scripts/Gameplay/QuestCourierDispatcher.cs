using System;
using UnityEngine;
using VContainer.Unity;

// Presents procedural quest offers through courier animals (AnimalQuestGiver.Active): every new offer is queued,
// QuestCourierDispatch picks the animal, the quest log shows it as giver, and a notification announces it.
// Completion is thanked by the animal when it is near, otherwise by notification.
public sealed class QuestCourierDispatcher : IStartable, ITickable, IDisposable
{
    private readonly IProceduralQuestService _offers;
    private readonly IQuestService _quests;
    private readonly IHUDService _hud;
    private readonly QuestCourierConfig _config;
    private readonly PlayerController _player;
    private readonly QuestCourierDispatch _dispatch = new QuestCourierDispatch();
    private int _resetNoticeFrame = -1;

    public QuestCourierDispatcher(IProceduralQuestService offers, IQuestService quests, IHUDService hud,
                                  QuestCourierConfig config, PlayerController player)
    {
        _offers = offers;
        _quests = quests;
        _hud = hud;
        _config = config;
        _player = player;
    }

    public void Start()
    {
        _offers.OnQuestOffered += HandleOffered;
        _offers.OnOfferWithdrawn += HandleWithdrawn;
        _offers.OnOfferCompleted += HandleCompleted;
        _dispatch.OnAssigned += HandleAssigned;
        foreach (QuestOffer offer in _offers.PendingOffers) _dispatch.Enqueue(offer);
    }

    public void Dispose()
    {
        _offers.OnQuestOffered -= HandleOffered;
        _offers.OnOfferWithdrawn -= HandleWithdrawn;
        _offers.OnOfferCompleted -= HandleCompleted;
        _dispatch.OnAssigned -= HandleAssigned;
    }

    public void Tick()
    {
        if (_player == null) return;
        _dispatch.Tick(AnimalQuestGiver.Active, _player.transform.position);
    }

    private void HandleOffered(QuestOffer offer) => _dispatch.Enqueue(offer);

    private void HandleAssigned(QuestOffer offer, IQuestCourier courier)
    {
        _quests.AssignGiver(offer.Quest, courier.DisplayName);
        _hud.ShowNotification($"{courier.DisplayName} möchte mit dir sprechen");
    }

    private void HandleWithdrawn(QuestOffer offer)
    {
        IQuestCourier courier = _dispatch.Remove(offer);
        switch (offer.WithdrawReason)
        {
            case OfferWithdrawReason.Expired:
                _hud.ShowNotification(courier != null
                    ? $"{courier.DisplayName} ist weitergezogen – das Angebot ist verfallen."
                    : "Ein Aufgaben-Angebot ist verfallen.");
                break;
            // One reset withdraws every offer at once; one notice is enough.
            case OfferWithdrawReason.ReefReset when _resetNoticeFrame != Time.frameCount:
                _resetNoticeFrame = Time.frameCount;
                _hud.ShowNotification("Das Riff wurde zurückgesetzt – offene Aufgaben sind verfallen.");
                break;
        }
    }

    private void HandleCompleted(QuestOffer offer)
    {
        IQuestCourier courier = _dispatch.Remove(offer);
        if (courier == null)
        {
            _hud.ShowNotification(string.IsNullOrEmpty(offer.RewardText)
                ? "Aufgabe erledigt!"
                : $"Aufgabe erledigt: {offer.RewardText} erhalten");
            return;
        }

        string line = courier.ThanksLine(offer);
        if (IsNear(courier) && courier.Say(line)) return;
        _hud.ShowNotification($"{courier.DisplayName}: {line}");
    }

    private bool IsNear(IQuestCourier courier)
    {
        if (_player == null) return false;
        Vector3 offset = courier.Position - _player.transform.position;
        offset.y = 0f;
        return offset.magnitude <= _config.thanksNearDistance;
    }
}
