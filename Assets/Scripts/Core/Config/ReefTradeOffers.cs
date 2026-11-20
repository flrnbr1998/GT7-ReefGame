using System;
using System.Collections.Generic;
using UnityEngine;

public enum TradeConditionType { CoralUnlocked, WellnessAtLeast }

[Serializable]
public class TradeInput
{
    public string trashId;
    [Min(1)] public int amount = 1;
}

[Serializable]
public class TradeCondition
{
    public TradeConditionType type;
    [Tooltip("CoralUnlocked only.")]
    public CoralType coralType;
    [Tooltip("WellnessAtLeast only.")]
    public float wellness = 1.6f;
}

// Trash in (1–3 items) → coral seedlings out. Balance values live in the assets, not in code.
[Serializable]
public class TradeOffer
{
    [Tooltip("Stable per station; keys the per-session stock.")]
    public string offerId;
    public List<TradeInput> inputs = new List<TradeInput>();
    public CoralType rewardType = CoralType.BubbleCoral;
    [Min(1)] public int rewardAmount = 1;
    [Tooltip("All must hold.")]
    public List<TradeCondition> conditions = new List<TradeCondition>();
    [Tooltip("Trades per session; 0 = unlimited.")]
    [Min(0)] public int stockPerSession;

    public bool HasLimitedStock => stockPerSession > 0;

    public IReadOnlyList<(string trashId, int amount)> Cost()
    {
        var cost = new List<(string, int)>(inputs != null ? inputs.Count : 0);
        if (inputs != null)
            foreach (TradeInput input in inputs)
                if (input != null) cost.Add((input.trashId, input.amount));
        return cost;
    }
}

// The offers of one reef trade station (one asset per MapLandmark reef, created by Riff → Setup Reef Trade).
[CreateAssetMenu(fileName = "ReefTradeOffers", menuName = "Riff/Reef Trade Offers")]
public class ReefTradeOffers : ScriptableObject
{
    [Tooltip("Stable id of the station; keys the per-session stock.")]
    public string stationId;
    [Tooltip("Shown under the reef name in the trade menu.")]
    public string tagline;
    public List<TradeOffer> offers = new List<TradeOffer>();
}
