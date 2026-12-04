using System;
using System.Collections.Generic;

// The one place that decides how a quest giver or a zone is highlighted on the map and the compass bar.
public static class QuestGiverMarkerRules
{
    // Story NPC: "!" while a quest of his waits in the log (Available), ring while one of his runs (Active).
    public static QuestGiverMarkerState ForGiver(IReadOnlyList<QuestLogEntry> entries, string giverId)
    {
        if (entries == null || string.IsNullOrEmpty(giverId)) return QuestGiverMarkerState.None;
        QuestGiverMarkerState state = QuestGiverMarkerState.None;
        foreach (QuestLogEntry entry in entries)
        {
            if (entry == null || entry.GiverId != giverId) continue;
            if (entry.Status == QuestStatus.Available) return QuestGiverMarkerState.Available;
            if (entry.Status == QuestStatus.Active) state = QuestGiverMarkerState.Active;
        }
        return state;
    }

    // Courier animal: "!" while its offer waits, ring after it was accepted, nothing once done or withdrawn.
    public static QuestGiverMarkerState ForOffer(QuestOffer offer)
    {
        if (offer == null) return QuestGiverMarkerState.None;
        switch (offer.State)
        {
            case QuestOfferState.Pending:  return QuestGiverMarkerState.Available;
            case QuestOfferState.Accepted: return QuestGiverMarkerState.Active;
            default:                       return QuestGiverMarkerState.None;
        }
    }

    // Story NPC and courier on the same animal show one marker: the more urgent state wins.
    public static QuestGiverMarkerState Combine(QuestGiverMarkerState a, QuestGiverMarkerState b) => a >= b ? a : b;

    // Target zone of an active zone quest (TrashZoneClear / CoralPlant with zoneId).
    public static bool IsQuestTargetZone(IReadOnlyList<QuestDefinition> activeQuests, string zoneId)
    {
        if (activeQuests == null || string.IsNullOrEmpty(zoneId)) return false;
        foreach (QuestDefinition quest in activeQuests)
            if (quest != null && quest.HasZone && QuestZoneFilter.Matches(quest.zoneId, zoneId))
                return true;
        return false;
    }
}
