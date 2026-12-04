// The single place for when a procedural quest's cause counts as gone.
public static class ProceduralQuestRules
{
    // A zone is clean once no trash lies in it. An accepted zone cleanup whose zone is clean completes —
    // the player may have cleared it with fewer pieces than the target, or trash sank away.
    public const int CleanZoneTrashCount = 0;

    public static bool IsZoneClean(int trashCount) => trashCount <= CleanZoneTrashCount;

    // A pending offer is withdrawn once the reef no longer holds enough of its trash to finish it.
    public static bool IsOfferCauseGone(QuestOffer offer, ReefConditionSnapshot snapshot)
    {
        if (offer.Kind == ProceduralQuestKind.ZoneCleanup)
            return !snapshot.TryGetZone(offer.ZoneId, out ZoneCondition zone) || zone.TrashCount < offer.Amount;
        return snapshot.CountOf(offer.TrashId) < offer.Amount;
    }

    // Only accepted zone cleanups end early; a known zone is required, so a reef without zones never completes them.
    public static bool ShouldAutoComplete(QuestOffer offer, ReefConditionSnapshot snapshot) =>
        offer.Kind == ProceduralQuestKind.ZoneCleanup
        && snapshot.TryGetZone(offer.ZoneId, out ZoneCondition zone)
        && IsZoneClean(zone.TrashCount);
}

// German display texts of the generated quests (Core cannot use the Gameplay QuestObjectiveFormatter;
// the formatter shows them as each quest's description like any other displayText).
public static class ProceduralQuestText
{
    // Zone names come with their own adjective ending ("Westlicher Riffsaum"), so no article is put in front.
    public static string ZoneCleanup(string zoneName, int amount) =>
        $"Zone „{zoneName}“ aufräumen: sammle {amount} Müllteile dort.";

    public static string TrashFlood(string trashName, int amount) =>
        $"Sammle {amount}× {trashName} – die Strömung hat viele angespült.";

    public static string Reward(int amount, string coralName) =>
        amount > 0 ? $"{amount}× {coralName}-Setzling" : string.Empty;
}
