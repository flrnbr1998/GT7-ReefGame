using UnityEngine;

public enum ReefZoneCleanlinessLevel
{
    Clean,
    LightlyLittered,
    Littered,
    HeavilyLittered
}

// Single source for how trash in a zone turns into Cleanliness (0..1) and the words for it.
public static class ReefZoneCleanliness
{
    // Normalizing by area keeps a wide sand plain with five bottles cleaner than a narrow channel with five.
    // At this many pieces per hectare a zone is exactly half clean.
    public const float HalfCleanTrashPerHectare = 0.5f;
    public const float LightlyLitteredFrom = 0.75f;
    public const float LitteredFrom = 0.45f;

    private const float SquareMetersPerHectare = 10000f;

    // 1 = no trash; falls towards 0 with trash density but never reaches it.
    public static float FromTrash(int trashCount, float areaSquareMeters)
    {
        if (trashCount <= 0) return 1f;
        float hectares = Mathf.Max(areaSquareMeters, 1f) / SquareMetersPerHectare;
        return 1f / (1f + trashCount / hectares / HalfCleanTrashPerHectare);
    }

    public static ReefZoneCleanlinessLevel Level(float cleanliness, int trashCount) =>
        trashCount <= 0                    ? ReefZoneCleanlinessLevel.Clean
      : cleanliness >= LightlyLitteredFrom ? ReefZoneCleanlinessLevel.LightlyLittered
      : cleanliness >= LitteredFrom        ? ReefZoneCleanlinessLevel.Littered
      : ReefZoneCleanlinessLevel.HeavilyLittered;

    public static string Describe(ReefZoneCleanlinessLevel level) => level switch
    {
        ReefZoneCleanlinessLevel.Clean           => "sauber",
        ReefZoneCleanlinessLevel.LightlyLittered => "leicht vermüllt",
        ReefZoneCleanlinessLevel.Littered        => "vermüllt",
        _                                        => "stark vermüllt",
    };
}
