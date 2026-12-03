using System;
using System.Collections.Generic;
using UnityEngine;

// Appended only: the values are serialized in the offer assets.
public enum TradeConditionType { CoralUnlocked, WellnessAtLeast, ReefStateAtLeast }

// What a recipe makes. Seedlings go to ICoralSeedlingService, decor corals to IDecorCoralService.
public enum TradeRewardKind { CoralSeedling, Decor }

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
    [Tooltip("ReefStateAtLeast only: the recipe stays hidden at the station until the reef reached this state.")]
    public ReefState reefState = ReefState.Recovering;
}

// A crafting recipe of a station: trash in (1–3 items) → coral seedlings or a decor coral out. Kept under its old
// name (TradeOffer) so the offer assets stay valid; the player sees "Craften". Balance values live in the assets.
[Serializable]
public class TradeOffer
{
    [Tooltip("Stable per station; keys the per-session stock.")]
    public string offerId;
    public List<TradeInput> inputs = new List<TradeInput>();
    public TradeRewardKind rewardKind = TradeRewardKind.CoralSeedling;
    [Tooltip("CoralSeedling only.")]
    public CoralType rewardType = CoralType.BubbleCoral;
    [Tooltip("Decor only: id in the DecorCoralCatalog.")]
    public string rewardDecorId;
    [Min(1)] public int rewardAmount = 1;
    [Tooltip("All must hold.")]
    public List<TradeCondition> conditions = new List<TradeCondition>();
    [Tooltip("Trades per session; 0 = unlimited.")]
    [Min(0)] public int stockPerSession;

    public bool HasLimitedStock => stockPerSession > 0;
    public bool IsDecor => rewardKind == TradeRewardKind.Decor;

    public IReadOnlyList<(string trashId, int amount)> Cost()
    {
        var cost = new List<(string, int)>(inputs != null ? inputs.Count : 0);
        if (inputs != null)
            foreach (TradeInput input in inputs)
                if (input != null) cost.Add((input.trashId, input.amount));
        return cost;
    }
}

// The recipes of one reef station (the player calls it a workbench) (one asset per MapLandmark reef, created by Riff → Setup Reef Trade).
[CreateAssetMenu(fileName = "ReefTradeOffers", menuName = "Riff/Reef Trade Offers")]
public class ReefTradeOffers : ScriptableObject
{
    [Tooltip("Stable id of the station; keys the per-session stock.")]
    public string stationId;
    [Tooltip("Shown under the reef name in the trade menu.")]
    public string tagline;
    public List<TradeOffer> offers = new List<TradeOffer>();
}
