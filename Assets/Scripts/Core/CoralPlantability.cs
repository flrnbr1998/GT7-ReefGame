// The one rule for which corals the coral ring offers. Unlocking gates crafting and seeds; a seedling the player
// already holds is always plantable, e.g. Mira's Staghorn reward that arrives before Selma unlocks the type.
public static class CoralPlantability
{
    public static bool CanSelect(CoralType type, ICoralUnlockService unlocks, ICoralSeedlingService seedlings) =>
        (unlocks != null && unlocks.IsUnlocked(type)) || (seedlings != null && seedlings.GetCount(type) > 0);
}
