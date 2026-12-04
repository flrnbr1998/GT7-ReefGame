using System.Collections.Generic;
using UnityEngine;

// View model of one trash input of an offer: "held/needed", red when short.
public readonly struct TradeInputLine
{
    public readonly string DisplayName;
    public readonly Sprite Icon;
    public readonly int Held;
    public readonly int Needed;

    public TradeInputLine(string displayName, Sprite icon, int held, int needed)
    {
        DisplayName = displayName;
        Icon = icon;
        Held = held;
        Needed = needed;
    }

    public bool Enough => Held >= Needed;
}

// View model of one row in the trade menu.
public readonly struct TradeOfferLine
{
    public readonly IReadOnlyList<TradeInputLine> Inputs;
    public readonly string RewardName;
    public readonly Sprite RewardIcon;
    public readonly int RewardAmount;
    // Seedlings of the reward type the player already has.
    public readonly int RewardOwned;
    public readonly bool CanTrade;
    // Empty when CanTrade; otherwise "Zu wenig Becher", "Ab Wellness 1,6", …
    public readonly string BlockedReason;
    // Empty for unlimited stock, otherwise "Noch 2×".
    public readonly string StockText;
    // Coral seedlings: what the coral decomposes and how far ("zersetzt: Strohhalm · 14 m"); empty for decor.
    public readonly CoralDecomposeInfo Decomposes;
    public readonly IReadOnlyList<Sprite> DecomposeIcons;

    public TradeOfferLine(IReadOnlyList<TradeInputLine> inputs, string rewardName, Sprite rewardIcon, int rewardAmount,
                          int rewardOwned, bool canTrade, string blockedReason, string stockText,
                          CoralDecomposeInfo decomposes = default, IReadOnlyList<Sprite> decomposeIcons = null)
    {
        Decomposes = decomposes;
        DecomposeIcons = decomposeIcons;
        Inputs = inputs;
        RewardName = rewardName;
        RewardIcon = rewardIcon;
        RewardAmount = rewardAmount;
        RewardOwned = rewardOwned;
        CanTrade = canTrade;
        BlockedReason = blockedReason;
        StockText = stockText;
    }
}
