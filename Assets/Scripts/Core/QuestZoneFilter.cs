using System;

// The one place that decides whether a zoneId satisfies a QuestDefinition.zoneId. Empty = everywhere; "geology_*" =
// every zone of that geology (zoneIds start with ReefGeologyNames.Key, so a small zone does not make a story
// quest unfinishable); anything else = exactly that zone. Comparisons ignore case.
public static class QuestZoneFilter
{
    public const string Wildcard = "*";

    public static bool Matches(string filter, string zoneId)
    {
        if (string.IsNullOrEmpty(filter)) return true;
        if (string.IsNullOrEmpty(zoneId)) return false;
        if (!IsGeologyFilter(filter)) return string.Equals(filter, zoneId, StringComparison.OrdinalIgnoreCase);

        string prefix = filter.Substring(0, filter.Length - Wildcard.Length);
        return zoneId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsGeologyFilter(string filter) =>
        !string.IsNullOrEmpty(filter) && filter.Length > Wildcard.Length && filter.EndsWith(Wildcard, StringComparison.Ordinal);

    public static string ForGeology(ReefGeology geology) => ReefGeologyNames.Key(geology) + "_" + Wildcard;

    // Display name of a geology filter ("Riffsaum"); null if the filter is not one or names no known geology.
    public static string GeologyName(string filter)
    {
        if (!IsGeologyFilter(filter)) return null;
        foreach (ReefGeology geology in Enum.GetValues(typeof(ReefGeology)))
            if (string.Equals(ForGeology(geology), filter, StringComparison.OrdinalIgnoreCase))
                return ReefGeologyNames.DisplayName(geology);
        return null;
    }
}
