// How a piece of trash leaves the reef. Only collected trash is the player's: decomposed trash (eaten by a grown
// coral) lowers the trash score like collected trash, but adds no stock, no statistic and no quest progress.
public enum TrashRemoval { Collected, Decomposed }

public static class TrashRemovalRules
{
    public static bool CountsForPlayer(TrashRemoval removal) => removal == TrashRemoval.Collected;
}
