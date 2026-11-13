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
