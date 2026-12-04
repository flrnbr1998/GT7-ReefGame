using System.Collections.Generic;
using UnityEngine;

// Declaration order = clockwise from north, after the centre; DirectionOf relies on it.
public enum CompassDirection
{
    Center,
    North,
    NorthEast,
    East,
    SouthEast,
    South,
    SouthWest,
    West,
    NorthWest
}

// Zone ids and German names from geology + compass direction of the zone centre relative to the terrain middle.
// North = +Z, east = +X, the same orientation as the parchment map.
public static class ReefZoneNaming
{
    private enum Gender { Feminine, Neuter, Masculine }

    private static readonly string[] Numerals = { "", " II", " III", " IV", " V", " VI", " VII", " VIII", " IX", " X" };

    public static CompassDirection DirectionOf(Vector2 offsetFromCenter, Vector2 halfExtent, float centerFraction)
    {
        var normalized = new Vector2(
            offsetFromCenter.x / Mathf.Max(halfExtent.x, 1e-4f),
            offsetFromCenter.y / Mathf.Max(halfExtent.y, 1e-4f));
        if (normalized.magnitude < centerFraction) return CompassDirection.Center;

        // 0° = north, clockwise.
        float angle = Mathf.Atan2(normalized.x, normalized.y) * Mathf.Rad2Deg;
        if (angle < 0f) angle += 360f;
        int sector = Mathf.RoundToInt(angle / 45f) % 8;
        return (CompassDirection)(sector + 1);
    }

    public static string DirectionKey(CompassDirection direction) => direction switch
    {
        CompassDirection.North     => "n",
        CompassDirection.NorthEast => "ne",
        CompassDirection.East      => "e",
        CompassDirection.SouthEast => "se",
        CompassDirection.South     => "s",
        CompassDirection.SouthWest => "sw",
        CompassDirection.West      => "w",
        CompassDirection.NorthWest => "nw",
        _                          => "c",
    };

    // The direction is part of the id even when the name leaves it out, so the id survives a re-bake
    // in which a second zone of the same geology appears.
    public static string ZoneId(ReefGeology geology, CompassDirection direction, int ordinal = 0) =>
        $"{ReefGeologyNames.Key(geology)}_{DirectionKey(direction)}" + (ordinal > 0 ? $"_{ordinal + 1}" : string.Empty);

    // "Tiefe Rinne" when the geology occurs once, "Nördliche Rinne" / "Mittleres Felsplateau" otherwise.
    public static string Name(ReefGeology geology, CompassDirection direction, bool withDirection, int ordinal = 0)
    {
        string name = withDirection
            ? $"{DirectionAdjective(direction)}{Ending(NounGender(geology))} {DirectionalNoun(geology)}"
            : ReefGeologyNames.DisplayName(geology);
        return name + Numeral(ordinal);
    }

    // Sets direction, zoneId and autoName on every seed. Seeds must be in a stable order (the builder sorts
    // by area, largest first): the first of two zones with the same geology and direction keeps the plain id.
    public static void Assign(IReadOnlyList<ReefZoneSeed> seeds, Vector2 terrainCenter, Vector2 halfExtent, float centerFraction)
    {
        var perGeology = new Dictionary<ReefGeology, int>();
        foreach (ReefZoneSeed seed in seeds)
        {
            seed.direction = DirectionOf(seed.centroid - terrainCenter, halfExtent, centerFraction);
            perGeology[seed.geology] = perGeology.TryGetValue(seed.geology, out int count) ? count + 1 : 1;
        }

        var ordinals = new Dictionary<(ReefGeology, CompassDirection), int>();
        foreach (ReefZoneSeed seed in seeds)
        {
            var key = (seed.geology, seed.direction);
            int ordinal = ordinals.TryGetValue(key, out int seen) ? seen : 0;
            ordinals[key] = ordinal + 1;

            seed.zoneId = ZoneId(seed.geology, seed.direction, ordinal);
            seed.autoName = Name(seed.geology, seed.direction, perGeology[seed.geology] > 1, ordinal);
        }
    }

    private static string Numeral(int ordinal) =>
        ordinal <= 0 ? string.Empty : ordinal < Numerals.Length ? Numerals[ordinal] : $" {ordinal + 1}";

    private static string DirectionAdjective(CompassDirection direction) => direction switch
    {
        CompassDirection.North     => "Nördlich",
        CompassDirection.NorthEast => "Nordöstlich",
        CompassDirection.East      => "Östlich",
        CompassDirection.SouthEast => "Südöstlich",
        CompassDirection.South     => "Südlich",
        CompassDirection.SouthWest => "Südwestlich",
        CompassDirection.West      => "Westlich",
        CompassDirection.NorthWest => "Nordwestlich",
        _                          => "Mittler",
    };

    private static string Ending(Gender gender) => gender switch
    {
        Gender.Neuter    => "es",
        Gender.Masculine => "er",
        _                => "e",
    };

    // "Tiefe Rinne" already carries an adjective; with a direction it becomes "Nördliche Rinne".
    private static string DirectionalNoun(ReefGeology geology) =>
        geology == ReefGeology.DeepChannel ? "Rinne" : ReefGeologyNames.DisplayName(geology);

    private static Gender NounGender(ReefGeology geology) => geology switch
    {
        ReefGeology.RockPlateau => Gender.Neuter,
        ReefGeology.RubbleField => Gender.Neuter,
        ReefGeology.ReefFringe  => Gender.Masculine,
        _                       => Gender.Feminine,
    };
}
