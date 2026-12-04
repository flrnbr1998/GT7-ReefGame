public enum CoralType { BubbleCoral, RandomCoral, TreeCoral, StaghornCoral, RedCoral }

public static class CoralTypeResolver
{
    // Unknown names resolve to BubbleCoral so unmapped prefabs are never locked.
    public static CoralType FromPrefabName(string prefabName)
    {
        if (string.IsNullOrEmpty(prefabName)) return CoralType.BubbleCoral;
        if (prefabName.Contains("Random")) return CoralType.RandomCoral;
        // The staghorn prefab is spelled "StackhornCoralObject" in the project.
        if (prefabName.Contains("Staghorn") || prefabName.Contains("Stackhorn")) return CoralType.StaghornCoral;
        if (prefabName.Contains("Tree")) return CoralType.TreeCoral;
        if (prefabName.Contains("Red")) return CoralType.RedCoral;
        return CoralType.BubbleCoral;
    }
}

// German names for places without a CoralCatalog (notifications, editor content); the catalog wins where it exists.
public static class CoralTypeNames
{
    public static string DisplayName(CoralType type) => type switch
    {
        CoralType.BubbleCoral   => "Blasenkoralle",
        CoralType.RandomCoral   => "Wildkoralle",
        CoralType.TreeCoral     => "Tischkoralle",
        CoralType.StaghornCoral => "Geweihkoralle",
        CoralType.RedCoral      => "Rote Koralle",
        _                       => type.ToString(),
    };

    public static string DisplayName(CoralType type, CoralCatalog catalog)
    {
        CoralCatalog.Entry entry = catalog != null ? catalog.Find(type) : null;
        return entry != null && !string.IsNullOrEmpty(entry.displayName) ? entry.displayName : DisplayName(type);
    }
}
