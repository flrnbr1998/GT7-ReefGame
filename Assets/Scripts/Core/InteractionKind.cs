// What the E key talks to. Add new kinds here and rank them in InteractionPriority.
public enum InteractionKind { TradeStation, StoryQuestGiver, QuestCourier }

// The one place that decides which interactable E reaches when several are in reach.
// Higher rank wins; equal rank → the nearer one. Quest animals outrank the reef trade stations: their reach is a
// few metres around the animal while a station's reach is a band around a whole reef, so being in an animal's
// reach means it is the nearer thing. Story NPC and courier animals share a rank, distance decides; an animal that is
// both (the story crab carrying an offer) registers only once, as story NPC, and offers both topics in one dialog.
public static class InteractionPriority
{
    public static int Rank(InteractionKind kind) => kind switch
    {
        InteractionKind.StoryQuestGiver => 1,
        InteractionKind.QuestCourier    => 1,
        _                               => 0,
    };

    // True when a should be chosen over b.
    public static bool Beats(InteractionKind aKind, float aDistance, InteractionKind bKind, float bDistance)
    {
        int aRank = Rank(aKind), bRank = Rank(bKind);
        if (aRank != bRank) return aRank > bRank;
        return aDistance < bDistance;
    }
}
