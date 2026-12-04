using System;

// Trash ids are typed by hand in prefabs, quest assets and the catalog, so a capitalisation
// slip ("Becher" vs "becher") must not silently break the match.
public static class TrashId
{
    public static bool Matches(string a, string b) =>
        string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);

    // One spelling per sort, for dictionary keys: Normalize(a) == Normalize(b) exactly when Matches(a, b).
    public static string Normalize(string trashId) =>
        string.IsNullOrWhiteSpace(trashId) ? string.Empty : trashId.Trim().ToLowerInvariant();
}
