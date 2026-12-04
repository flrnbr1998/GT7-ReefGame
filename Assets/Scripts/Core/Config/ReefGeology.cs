// Physical character of a reef zone, derived from the terrain by Riff → Bake Reef Zones.
// Append new values at the end: baked ReefZoneMap assets store the index.
public enum ReefGeology
{
    SandPlain,
    Sandbank,
    RockPlateau,
    Escarpment,
    DeepChannel,
    RubbleField,
    ReefFringe
}

public static class ReefGeologyNames
{
    public static string DisplayName(ReefGeology geology) => geology switch
    {
        ReefGeology.SandPlain   => "Sandebene",
        ReefGeology.Sandbank    => "Sandbank",
        ReefGeology.RockPlateau => "Felsplateau",
        ReefGeology.Escarpment  => "Abbruchkante",
        ReefGeology.DeepChannel => "Tiefe Rinne",
        ReefGeology.RubbleField => "Geröllfeld",
        ReefGeology.ReefFringe  => "Riffsaum",
        _                       => geology.ToString(),
    };

    // Stable lower-case key; part of every zoneId, so it must never change for an existing value.
    public static string Key(ReefGeology geology) => geology switch
    {
        ReefGeology.SandPlain   => "sandplain",
        ReefGeology.Sandbank    => "sandbank",
        ReefGeology.RockPlateau => "rockplateau",
        ReefGeology.Escarpment  => "escarpment",
        ReefGeology.DeepChannel => "channel",
        ReefGeology.RubbleField => "rubble",
        ReefGeology.ReefFringe  => "fringe",
        _                       => geology.ToString().ToLowerInvariant(),
    };
}
