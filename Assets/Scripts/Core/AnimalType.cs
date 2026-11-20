public enum AnimalType
{
    Crab,
    Turtle,
    MantaRay,
    Shark
}

public static class AnimalTypeNames
{
    public static string DisplayName(AnimalType type) => type switch
    {
        AnimalType.Crab     => "Krabbe",
        AnimalType.Turtle   => "Schildkröte",
        AnimalType.MantaRay => "Mantarochen",
        AnimalType.Shark    => "Hai",
        _                   => type.ToString(),
    };
}
