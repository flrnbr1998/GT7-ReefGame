using System;
using System.Collections.Generic;
using UnityEngine;

// Reads a ReefConditionSnapshot and lists what deserves a quest, most pressing first; builds the QuestDefinition
// for the candidate the director picks. Pure C#: the QuestDefinition factory is injectable for tests.
public sealed class ProceduralQuestGenerator
{
    private readonly ProceduralQuestConfig _config;
    private readonly ICoralUnlockService _unlocks;
    private readonly TrashCatalog _trashCatalog;
    private readonly CoralCatalog _coralCatalog;
    private readonly Func<QuestDefinition> _questFactory;
    private readonly System.Random _random;
    private readonly List<CoralType> _rewardChoices = new List<CoralType>();

    public ProceduralQuestGenerator(ProceduralQuestConfig config, ICoralUnlockService unlocks,
        TrashCatalog trashCatalog = null, CoralCatalog coralCatalog = null,
        Func<QuestDefinition> questFactory = null, System.Random random = null)
    {
        _config = config;
        _unlocks = unlocks;
        _trashCatalog = trashCatalog;
        _coralCatalog = coralCatalog;
        _questFactory = questFactory ?? (() => ScriptableObject.CreateInstance<QuestDefinition>());
        _random = random ?? new System.Random();
    }

    public void FindCandidates(ReefConditionSnapshot snapshot, List<ProceduralQuestCandidate> results)
    {
        results.Clear();
        if (snapshot == null) return;

        foreach (ZoneCondition zone in snapshot.Zones)
            if (TryZoneCleanup(zone, out ProceduralQuestCandidate candidate)) results.Add(candidate);

        foreach (TrashTypeCondition type in snapshot.TrashTypes)
            if (TryTrashFlood(snapshot, type, out ProceduralQuestCandidate candidate)) results.Add(candidate);

        results.Sort((a, b) => b.Urgency != a.Urgency
            ? b.Urgency.CompareTo(a.Urgency)
            : string.CompareOrdinal(a.SourceKey, b.SourceKey));
    }

    // serial keeps questIds unique when the same zone or type comes up again later.
    public QuestDefinition CreateQuest(ProceduralQuestCandidate candidate, int serial)
    {
        QuestDefinition quest = _questFactory();
        bool zone = candidate.Kind == ProceduralQuestKind.ZoneCleanup;

        quest.questId = zone
            ? $"proc_zone_{candidate.ZoneId}_{serial}"
            : $"proc_trash_{candidate.TrashId.Trim().ToLowerInvariant()}_{serial}";
        quest.origin = QuestOrigin.Procedural;
        quest.questType = zone ? QuestType.TrashZoneClear : QuestType.TrashTypeCollect;
        quest.targetAmount = candidate.TargetAmount;
        quest.trashTag = zone ? string.Empty : candidate.TrashId;
        quest.zoneId = zone ? candidate.ZoneId : string.Empty;
        quest.displayText = zone
            ? ProceduralQuestText.ZoneCleanup(candidate.ZoneName, candidate.TargetAmount)
            : ProceduralQuestText.TrashFlood(candidate.TrashName, candidate.TargetAmount);
        quest.rewardSeedlingType = candidate.RewardType;
        quest.rewardSeedlingAmount = candidate.RewardAmount;
        quest.rewardText = ProceduralQuestText.Reward(candidate.RewardAmount, CoralName(candidate.RewardType));
        return quest;
    }

    private bool TryZoneCleanup(ZoneCondition zone, out ProceduralQuestCandidate candidate)
    {
        candidate = null;
        if (string.IsNullOrEmpty(zone.ZoneId)) return false;
        if (zone.TrashCount < _config.zoneMinTrash || zone.Cleanliness > _config.zoneMaxCleanliness) return false;
        if (!TryTarget(zone.TrashCount, _config.zoneTargetFraction, _config.zoneMinTarget, _config.zoneMaxTarget,
                out int target)) return false;

        candidate = new ProceduralQuestCandidate
        {
            Kind = ProceduralQuestKind.ZoneCleanup,
            SourceKey = ProceduralQuestCandidate.ZoneKey(zone.ZoneId),
            Available = zone.TrashCount,
            TargetAmount = target,
            Urgency = (1f - zone.Cleanliness) / Mathf.Max(1f - _config.zoneMaxCleanliness, 0.001f),
            Giver = _config.GiverFor(zone.Geology),
        };
        SetZone(candidate, zone);
        SetReward(candidate);
        return true;
    }

    private bool TryTrashFlood(ReefConditionSnapshot snapshot, TrashTypeCondition type, out ProceduralQuestCandidate candidate)
    {
        candidate = null;
        if (type.Count < _config.floodMinCount) return false;

        int typed = 0;
        foreach (TrashTypeCondition other in snapshot.TrashTypes) typed += other.Count;
        float share = typed > 0 ? (float)type.Count / typed : 0f;
        // The average share per type present; with a single type the share test cannot fire, only the absolute one.
        float averageShare = 1f / Mathf.Max(snapshot.TrashTypes.Count, 1);
        float shareRatio = share / Mathf.Max(averageShare * _config.floodShareFactor, 0.001f);
        float absoluteRatio = (float)type.Count / Mathf.Max(_config.floodAbsoluteCount, 1);
        bool flooded = (snapshot.TrashTypes.Count > 1 && shareRatio >= 1f) || absoluteRatio >= 1f;
        if (!flooded) return false;
        if (!TryTarget(type.Count, _config.floodTargetFraction, _config.floodMinTarget, _config.floodMaxTarget,
                out int target)) return false;

        candidate = new ProceduralQuestCandidate
        {
            Kind = ProceduralQuestKind.TrashFlood,
            SourceKey = ProceduralQuestCandidate.TrashKey(type.TrashId),
            TrashId = type.TrashId,
            TrashName = TrashName(type.TrashId),
            Available = type.Count,
            TargetAmount = target,
            Urgency = Mathf.Max(snapshot.TrashTypes.Count > 1 ? shareRatio : 0f, absoluteRatio),
            Giver = _config.floodGiver,
        };
        if (snapshot.TryGetZone(type.HotspotZoneId, out ZoneCondition hotspot)) SetZone(candidate, hotspot);
        SetReward(candidate);
        return true;
    }

    // Never more than lies there: a target the reef cannot supply would leave the quest hanging.
    private static bool TryTarget(int available, float fraction, int minTarget, int maxTarget, out int target)
    {
        int min = Mathf.Max(1, minTarget);
        target = Mathf.Min(Mathf.Clamp(Mathf.RoundToInt(available * fraction), min, Mathf.Max(min, maxTarget)), available);
        return available >= min;
    }

    private static void SetZone(ProceduralQuestCandidate candidate, ZoneCondition zone)
    {
        candidate.ZoneId = zone.ZoneId;
        candidate.ZoneName = zone.DisplayName;
        candidate.Geology = zone.Geology;
        candidate.GeologyName = zone.GeologyName;
        candidate.ZoneDepth = zone.AverageDepth;
    }

    // Only unlocked coral types: a seedling of a locked type could not be planted.
    private void SetReward(ProceduralQuestCandidate candidate)
    {
        _rewardChoices.Clear();
        if (_config.rewardCoralTypes != null)
            foreach (CoralType type in _config.rewardCoralTypes)
                if (_unlocks.IsUnlocked(type) && !_rewardChoices.Contains(type)) _rewardChoices.Add(type);

        if (_rewardChoices.Count == 0)
        {
            candidate.RewardAmount = 0;
            return;
        }
        candidate.RewardType = _rewardChoices[_random.Next(_rewardChoices.Count)];
        candidate.RewardAmount = _config.SeedlingsFor(candidate.TargetAmount);
    }

    private string TrashName(string trashId)
    {
        TrashCatalog.Entry entry = _trashCatalog != null ? _trashCatalog.Find(trashId) : null;
        return entry != null && !string.IsNullOrEmpty(entry.displayName) ? entry.displayName : trashId;
    }

    private string CoralName(CoralType type)
    {
        CoralCatalog.Entry entry = _coralCatalog != null ? _coralCatalog.Find(type) : null;
        return entry != null && !string.IsNullOrEmpty(entry.displayName) ? entry.displayName : type.ToString();
    }
}
