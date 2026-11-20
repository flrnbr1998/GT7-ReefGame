using System;
using System.Collections.Generic;
using UnityEngine;

// Who delivers which procedural offer. Pure, so the choice is tested without a scene:
//   • the offer's PreferredGiver if such a courier is free, otherwise the free courier nearest to the player
//   • one offer per courier (pending or accepted)
//   • fair: a courier that got the last MaxConsecutive offers is skipped while another one is free
//   • no free courier: the offer waits; a courier that leaves the reef hands a pending offer back to the queue
public sealed class QuestCourierDispatch
{
    public const int MaxConsecutive = 2;

    private readonly List<QuestOffer> _waiting = new List<QuestOffer>();
    private readonly Dictionary<QuestOffer, IQuestCourier> _carriers = new Dictionary<QuestOffer, IQuestCourier>();
    private readonly List<IQuestCourier> _recent = new List<IQuestCourier>();
    private readonly List<QuestOffer> _iteration = new List<QuestOffer>();

    public IReadOnlyList<QuestOffer> Waiting => _waiting;

    public event Action<QuestOffer, IQuestCourier> OnAssigned;

    public void Enqueue(QuestOffer offer)
    {
        if (offer == null || offer.State != QuestOfferState.Pending) return;
        if (_waiting.Contains(offer) || _carriers.ContainsKey(offer)) return;
        _waiting.Add(offer);
    }

    public IQuestCourier CarrierOf(QuestOffer offer) =>
        offer != null && _carriers.TryGetValue(offer, out IQuestCourier courier) ? courier : null;

    // The offer ended (withdrawn or completed): frees its courier and returns it (null if nobody carried it).
    public IQuestCourier Remove(QuestOffer offer)
    {
        if (offer == null) return null;
        _waiting.Remove(offer);
        if (!_carriers.TryGetValue(offer, out IQuestCourier courier)) return null;

        _carriers.Remove(offer);
        if (courier.Offer == offer) courier.Release();
        return courier;
    }

    public void Tick(IReadOnlyList<IQuestCourier> couriers, Vector3 playerPosition)
    {
        ReclaimOrphans(couriers);

        _iteration.Clear();
        _iteration.AddRange(_waiting);
        foreach (QuestOffer offer in _iteration)
        {
            if (offer.State != QuestOfferState.Pending)
            {
                _waiting.Remove(offer);
                continue;
            }

            IQuestCourier courier = Select(couriers, offer.PreferredGiver, playerPosition);
            if (courier == null) return;

            _waiting.Remove(offer);
            _carriers[offer] = courier;
            courier.Carry(offer);
            Record(courier);
            OnAssigned?.Invoke(offer, courier);
        }
    }

    public IQuestCourier Select(IReadOnlyList<IQuestCourier> couriers, AnimalType preferred, Vector3 playerPosition)
    {
        if (couriers == null) return null;
        IQuestCourier overused = Overused(couriers);

        IQuestCourier bestPreferred = null, bestAny = null;
        float bestPreferredDistance = float.MaxValue, bestAnyDistance = float.MaxValue;
        foreach (IQuestCourier courier in couriers)
        {
            if (!IsFree(courier) || courier == overused) continue;
            float distance = FlatDistance(courier.Position, playerPosition);
            if (distance < bestAnyDistance)
            {
                bestAny = courier;
                bestAnyDistance = distance;
            }
            if (courier.AnimalType == preferred && distance < bestPreferredDistance)
            {
                bestPreferred = courier;
                bestPreferredDistance = distance;
            }
        }
        return bestPreferred ?? bestAny;
    }

    private bool IsFree(IQuestCourier courier) =>
        courier != null && courier.CanCarry && courier.Offer == null && !_carriers.ContainsValue(courier);

    // The courier that got the last MaxConsecutive offers — only excluded while some other courier is free.
    private IQuestCourier Overused(IReadOnlyList<IQuestCourier> couriers)
    {
        if (_recent.Count < MaxConsecutive) return null;
        IQuestCourier last = _recent[_recent.Count - 1];
        for (int i = _recent.Count - MaxConsecutive; i < _recent.Count; i++)
            if (_recent[i] != last) return null;

        foreach (IQuestCourier courier in couriers)
            if (courier != last && IsFree(courier)) return last;
        return null;
    }

    private void Record(IQuestCourier courier)
    {
        _recent.Add(courier);
        if (_recent.Count > MaxConsecutive) _recent.RemoveAt(0);
    }

    private void ReclaimOrphans(IReadOnlyList<IQuestCourier> couriers)
    {
        _iteration.Clear();
        foreach (KeyValuePair<QuestOffer, IQuestCourier> pair in _carriers)
            if (!Contains(couriers, pair.Value) || pair.Value.Offer != pair.Key) _iteration.Add(pair.Key);

        foreach (QuestOffer offer in _iteration)
        {
            _carriers.Remove(offer);
            if (offer.State == QuestOfferState.Pending) Enqueue(offer);
        }
    }

    private static bool Contains(IReadOnlyList<IQuestCourier> couriers, IQuestCourier courier)
    {
        if (couriers == null) return false;
        foreach (IQuestCourier candidate in couriers)
            if (candidate == courier) return true;
        return false;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }
}
