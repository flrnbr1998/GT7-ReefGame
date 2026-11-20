using System;
using System.Collections.Generic;

// Decides when a generated quest is offered and keeps offers and accepted quests in line with the reef:
// at most QuestSlots.Procedural pending + active, one offer per check, cooldowns per zone / trash type,
// a global gap between offers, expiry, withdrawal when the cause is gone (ProceduralQuestRules) and early
// completion of zone cleanups whose zone became clean. Ticked from QuestEventRelay.
public sealed class ProceduralQuestDirector : IProceduralQuestService, IDisposable
{
    // Expiry, cause and auto-completion are checked this often; new offers only every config.checkInterval.
    public const float MaintenanceInterval = 1f;

    public IReadOnlyList<QuestOffer> PendingOffers => _pending;
    public IReadOnlyList<QuestOffer> ActiveOffers => _active;

    public event Action<QuestOffer> OnQuestOffered;
    public event Action<QuestOffer> OnOfferAccepted;
    public event Action<QuestOffer> OnOfferWithdrawn;
    public event Action<QuestOffer> OnOfferCompleted;

    private readonly ProceduralQuestConfig _config;
    private readonly ProceduralQuestGenerator _generator;
    private readonly IQuestService _quests;
    private readonly IReefConditionSource _source;

    private readonly List<QuestOffer> _pending = new List<QuestOffer>();
    private readonly List<QuestOffer> _active = new List<QuestOffer>();
    private readonly List<ProceduralQuestCandidate> _candidates = new List<ProceduralQuestCandidate>();
    private readonly List<QuestOffer> _iteration = new List<QuestOffer>();
    private readonly Dictionary<string, float> _cooldownUntil = new Dictionary<string, float>();

    private float _time;
    private float _maintenanceTimer;
    private float _checkTimer;
    private float _lastOfferTime = float.NegativeInfinity;
    private int _serial;

    public ProceduralQuestDirector(ProceduralQuestConfig config, ProceduralQuestGenerator generator,
        IQuestService quests, IReefConditionSource source)
    {
        _config = config;
        _generator = generator;
        _quests = quests;
        _source = source;
        // The first look waits a full interval, so the opening seconds belong to the story.
        _checkTimer = _config.checkInterval;
        _quests.OnQuestCompleted += HandleQuestCompleted;
    }

    public void Dispose() => _quests.OnQuestCompleted -= HandleQuestCompleted;

    public float ElapsedSeconds => _time;

    public void Tick(float deltaTime)
    {
        _time += deltaTime;
        _maintenanceTimer -= deltaTime;
        _checkTimer -= deltaTime;
        bool maintain = _maintenanceTimer <= 0f;
        bool check = _checkTimer <= 0f;
        if (!maintain && !check) return;

        ReefConditionSnapshot snapshot = _source?.Capture() ?? ReefConditionSnapshot.Empty;
        if (maintain)
        {
            _maintenanceTimer = MaintenanceInterval;
            Maintain(snapshot);
        }
        if (check)
        {
            _checkTimer = Math.Max(_config.checkInterval, MaintenanceInterval);
            TryOffer(snapshot);
        }
    }

    public bool Accept(QuestOffer offer)
    {
        if (offer == null || !_pending.Contains(offer)) return false;
        if (!_quests.StartQuest(offer.Quest)) return false;

        _pending.Remove(offer);
        _active.Add(offer);
        offer.State = QuestOfferState.Accepted;
        OnOfferAccepted?.Invoke(offer);
        return true;
    }

    public void Decline(QuestOffer offer)
    {
        if (offer == null || !_pending.Contains(offer)) return;
        Withdraw(offer, OfferWithdrawReason.Declined, _config.declineCooldown);
    }

    public QuestOffer FindOffer(QuestDefinition quest)
    {
        if (quest == null) return null;
        foreach (QuestOffer offer in _pending)
            if (offer.Quest == quest) return offer;
        foreach (QuestOffer offer in _active)
            if (offer.Quest == quest) return offer;
        return null;
    }

    // The single place for "the reef was reset": nothing pending or running may complete because the reset emptied
    // its zone, so accepted quests are abandoned (no reward) and their offers withdrawn like the pending ones.
    public void WithdrawAll(OfferWithdrawReason reason)
    {
        _iteration.Clear();
        _iteration.AddRange(_pending);
        foreach (QuestOffer offer in _iteration)
            Withdraw(offer, reason, _config.sourceCooldown);

        _iteration.Clear();
        _iteration.AddRange(_active);
        foreach (QuestOffer offer in _iteration)
        {
            _active.Remove(offer);
            offer.State = QuestOfferState.Withdrawn;
            offer.WithdrawReason = reason;
            _cooldownUntil[offer.SourceKey] = _time + _config.sourceCooldown;
            _quests.Abandon(offer.Quest);
            OnOfferWithdrawn?.Invoke(offer);
        }
    }

    public bool IsCoolingDown(string sourceKey) =>
        _cooldownUntil.TryGetValue(sourceKey, out float until) && _time < until;

    private void Maintain(ReefConditionSnapshot snapshot)
    {
        _iteration.Clear();
        _iteration.AddRange(_pending);
        foreach (QuestOffer offer in _iteration)
        {
            if (_time - offer.OfferedAt >= _config.offerLifetime)
                Withdraw(offer, OfferWithdrawReason.Expired, _config.sourceCooldown);
            else if (ProceduralQuestRules.IsOfferCauseGone(offer, snapshot))
                Withdraw(offer, OfferWithdrawReason.CauseResolved, _config.sourceCooldown);
        }

        _iteration.Clear();
        _iteration.AddRange(_active);
        foreach (QuestOffer offer in _iteration)
            if (_active.Contains(offer) && ProceduralQuestRules.ShouldAutoComplete(offer, snapshot))
                _quests.CompleteQuest(offer.Quest); // HandleQuestCompleted moves it out of _active
    }

    private void TryOffer(ReefConditionSnapshot snapshot)
    {
        if (_pending.Count + _active.Count >= QuestSlots.Procedural) return;
        if (_time - _lastOfferTime < _config.globalOfferSpacing) return;

        _generator.FindCandidates(snapshot, _candidates);
        foreach (ProceduralQuestCandidate candidate in _candidates)
        {
            if (IsCoolingDown(candidate.SourceKey) || IsBusy(candidate.SourceKey)) continue;
            Offer(candidate);
            return;
        }
    }

    private void Offer(ProceduralQuestCandidate candidate)
    {
        QuestDefinition quest = _generator.CreateQuest(candidate, ++_serial);
        var offer = new QuestOffer(quest, candidate, _time);
        _pending.Add(offer);
        _lastOfferTime = _time;
        _quests.RegisterAvailable(quest, AnimalTypeNames.DisplayName(candidate.Giver));
        OnQuestOffered?.Invoke(offer);
    }

    private bool IsBusy(string sourceKey)
    {
        foreach (QuestOffer offer in _pending)
            if (offer.SourceKey == sourceKey) return true;
        foreach (QuestOffer offer in _active)
            if (offer.SourceKey == sourceKey) return true;
        return false;
    }

    private void Withdraw(QuestOffer offer, OfferWithdrawReason reason, float cooldown)
    {
        _pending.Remove(offer);
        offer.State = QuestOfferState.Withdrawn;
        offer.WithdrawReason = reason;
        _cooldownUntil[offer.SourceKey] = _time + cooldown;
        _quests.Withdraw(offer.Quest);
        OnOfferWithdrawn?.Invoke(offer);
    }

    private void HandleQuestCompleted(QuestDefinition quest)
    {
        QuestOffer offer = null;
        foreach (QuestOffer candidate in _active)
            if (candidate.Quest == quest) offer = candidate;
        if (offer == null) return;

        _active.Remove(offer);
        offer.State = QuestOfferState.Completed;
        _cooldownUntil[offer.SourceKey] = _time + _config.sourceCooldown;
        OnOfferCompleted?.Invoke(offer);
    }
}
