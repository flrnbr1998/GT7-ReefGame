// What the E key talks to. Add new kinds here and rank them in InteractionPriority.
public enum InteractionKind { TradeStation, StoryQuestGiver, QuestCourier }

// The one place that decides which interactable E reaches when several are in reach.
// Higher rank wins; equal rank → the nearer one; equally near → the one whose centre is nearer (tieBreak).
// Quest animals outrank the reef trade stations: their reach is a
// few metres around the animal while a station's reach is a band around a whole reef, so being in an animal's
// reach means it is the nearer thing. Story NPC and courier animals share a rank, distance decides; an animal that is
// both (the story crab carrying an offer) registers only once, as story NPC, and offers both topics in one dialog.
public static class InteractionPriority
{
    // Distances closer than this count as equal: float noise must not decide between two reefs.
    public const float DistanceTolerance = 0.001f;

    public static int Rank(InteractionKind kind) => kind switch
    {
        InteractionKind.StoryQuestGiver => 1,
        InteractionKind.QuestCourier    => 1,
        _                               => 0,
    };

    // True when a should be chosen over b.
    public static bool Beats(InteractionKind aKind, float aDistance, InteractionKind bKind, float bDistance) =>
        Beats(aKind, aDistance, aDistance, bKind, bDistance, bDistance);

    // aTieBreak/bTieBreak: horizontal metres to the interactable's centre (or its distance, if it has none).
    public static bool Beats(InteractionKind aKind, float aDistance, float aTieBreak,
                             InteractionKind bKind, float bDistance, float bTieBreak)
    {
        int aRank = Rank(aKind), bRank = Rank(bKind);
        if (aRank != bRank) return aRank > bRank;
        if (System.Math.Abs(aDistance - bDistance) > DistanceTolerance) return aDistance < bDistance;
        return aTieBreak < bTieBreak;
    }
}
