public enum ProceduralQuestKind
{
    // TrashZoneClear limited to one zone: much trash lies there.
    ZoneCleanup,
    // TrashTypeCollect: one trash type lies around far more than the others.
    TrashFlood,
}

public enum QuestOfferState { Pending, Accepted, Completed, Withdrawn }

// ReefReset: the wellness-0 reset cleared the reef; it withdraws accepted offers too instead of completing them.
public enum OfferWithdrawReason { None, Expired, CauseResolved, Declined, ReefReset }

// One generated quest as it is offered to the player, plus the facts a dialog needs to phrase it.
// Created by ProceduralQuestDirector; Quest is registered in the quest log (QuestStatus.Available) while pending.
public sealed class QuestOffer
{
    public QuestDefinition Quest { get; }
    public ProceduralQuestKind Kind { get; }
    // "zone:<zoneId>" or "trash:<trashId>", lower case — what cooldowns and duplicate checks compare.
    public string SourceKey { get; }

    // Zone cleanup: the target zone. Trash flood: the zone with most of the type (the quest counts everywhere);
    // empty without zones.
    public string ZoneId { get; }
    public string ZoneName { get; }
    public ReefGeology Geology { get; }
    public string GeologyName { get; }
    public float ZoneDepth { get; }

    // Trash flood only (zone cleanup counts any trash).
    public string TrashId { get; }
    public string TrashName { get; }

    public int Amount => Quest.targetAmount;
    // Lying in the zone / of the type when the offer was made.
    public int AvailableAtOffer { get; }

    public CoralType RewardType => Quest.rewardSeedlingType;
    public int RewardAmount => Quest.rewardSeedlingAmount;
    public string RewardText => Quest.rewardText;

    // Who should present the offer (ProceduralQuestConfig: by zone geology / floodGiver).
    public AnimalType PreferredGiver { get; }
    // Director time (seconds since it started).
    public float OfferedAt { get; }
    public float Urgency { get; }

    public QuestOfferState State { get; internal set; }
    public OfferWithdrawReason WithdrawReason { get; internal set; }

    public QuestOffer(QuestDefinition quest, ProceduralQuestCandidate candidate, float offeredAt)
    {
        Quest = quest;
        Kind = candidate.Kind;
        SourceKey = candidate.SourceKey;
        ZoneId = candidate.ZoneId;
        ZoneName = candidate.ZoneName;
        Geology = candidate.Geology;
        GeologyName = candidate.GeologyName;
        ZoneDepth = candidate.ZoneDepth;
        TrashId = candidate.TrashId;
        TrashName = candidate.TrashName;
        AvailableAtOffer = candidate.Available;
        PreferredGiver = candidate.Giver;
        OfferedAt = offeredAt;
        Urgency = candidate.Urgency;
        State = QuestOfferState.Pending;
    }
}

// What the generator found worth a quest; the director turns the best free one into a QuestOffer.
public sealed class ProceduralQuestCandidate
{
    public ProceduralQuestKind Kind;
    public string SourceKey = string.Empty;
    public string ZoneId = string.Empty;
    public string ZoneName = string.Empty;
    public ReefGeology Geology;
    public string GeologyName = string.Empty;
    public float ZoneDepth;
    public string TrashId = string.Empty;
    public string TrashName = string.Empty;
    public int Available;
    public int TargetAmount;
    // ≥ 1 for every candidate; higher = more pressing.
    public float Urgency;
    public CoralType RewardType = CoralType.BubbleCoral;
    public int RewardAmount;
    public AnimalType Giver;

    public static string ZoneKey(string zoneId) => "zone:" + (zoneId ?? string.Empty).Trim().ToLowerInvariant();
    public static string TrashKey(string trashId) => "trash:" + (trashId ?? string.Empty).Trim().ToLowerInvariant();
}
