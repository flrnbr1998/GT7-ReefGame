// Creatures that move into decor gardens (habitats). Separate from AnimalType: those return with the reef state and
// carry quests, these live around placed decor. Append only — the values are stored in save games.
public enum HabitatSpecies
{
    Clownfish = 0,
    YellowTang = 1,
    Bluegill = 2,
    FireflySquid = 3,
    MantaRay = 4,
    Hammerhead = 5,
    Myllokunmingia = 6,
}

// How residents of a species move around their habitat.
public enum HabitatMovementStyle
{
    // Small group that stays very close to its host decor and darts back to it.
    Family = 0,
    // Boids school inside a sphere around the habitat centre.
    School = 1,
    // Single large animal gliding in wide circles above the habitat.
    Glide = 2,
    // Large animal patrolling the edge of a wide radius.
    Patrol = 3,
    // Slow, pulsing drift (squid).
    Drift = 4,
}

public static class HabitatSpeciesNames
{
    public static string DisplayName(HabitatSpecies species) => species switch
    {
        HabitatSpecies.Clownfish      => "Clownfisch",
        HabitatSpecies.YellowTang     => "Gelber Doktorfisch",
        HabitatSpecies.Bluegill       => "Sonnenbarsch",
        HabitatSpecies.FireflySquid   => "Leuchtkalmar",
        HabitatSpecies.MantaRay       => "Riffmanta",
        HabitatSpecies.Hammerhead     => "Hammerhai",
        HabitatSpecies.Myllokunmingia => "Myllokunmingia",
        _                             => species.ToString(),
    };

    // Group name for notifications ("Eine Clownfisch-Familie ist eingezogen").
    public static string GroupName(HabitatSpecies species) => species switch
    {
        HabitatSpecies.Clownfish      => "Clownfisch-Familie",
        HabitatSpecies.YellowTang     => "Doktorfisch-Schwarm",
        HabitatSpecies.Bluegill       => "Sonnenbarsch-Schwarm",
        HabitatSpecies.FireflySquid   => "Leuchtkalmar-Gruppe",
        HabitatSpecies.MantaRay       => "Riffmanta",
        HabitatSpecies.Hammerhead     => "Hammerhai-Paar",
        HabitatSpecies.Myllokunmingia => "Urzeit-Fischgruppe",
        _                             => DisplayName(species),
    };
}
