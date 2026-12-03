using System;
using UnityEngine;

// Tuning of the particles on corals with something to harvest (CoralHarvestGlowEffect). Part of
// CoralEcologySettings, so it lives in the coral ecology asset.
[Serializable]
public class CoralHarvestGlowSettings
{
    [Header("Distance (camera → coral)")]
    [Tooltip("Closer than this: the subtle near look.")]
    public float nearDistance = 6f;
    [Tooltip("Farther than this: off. Farther than the trash locator, corals are fewer and bigger.")]
    public float farDistance = 50f;
    public float distanceHysteresis = 2f;
    [Tooltip("Seconds between LOD checks of one coral (staggered per coral).")]
    public float checkInterval = 0.3f;

    [Header("Level from the harvest")]
    [Tooltip("Level with a single piece in the stash; it grows to 1 with a full stash.")]
    [Range(0f, 1f)] public float baseLevel = 0.35f;
    [Tooltip("Level as soon as the coral carries a seed.")]
    [Range(0f, 1f)] public float seedLevel = 0.75f;

    [Header("Look")]
    [Tooltip("Emission × at near distance (subtle up close).")]
    public float nearEmission = 0.4f;
    [Tooltip("Particle size × at level 0 … 1 (bigger with a full stash or a seed).")]
    public float minSizeScale = 1f;
    public float maxSizeScale = 1.8f;
    [Tooltip("The coral's seed colour is pulled towards this warm tint — clearly not the turquoise trash locator.")]
    public Color warmTint = new Color(1f, 0.82f, 0.5f, 1f);
    [Range(0f, 1f)] public float warmth = 0.3f;
}

// Rules of the harvest glow, without any scene: how strong it is for a stash/seed state, the distance level (same
// hysteresis rule as the trash locator), emission, size and colour.
public static class CoralHarvestGlow
{
    // 0 = nothing to harvest (effect off). A full stash is always 1, a seed at least seedLevel.
    public static float Level(int stashCount, int stashCapacity, int seeds, CoralHarvestGlowSettings settings)
    {
        stashCount = Mathf.Max(0, stashCount);
        seeds = Mathf.Max(0, seeds);
        if (stashCount == 0 && seeds == 0) return 0f;
        if (stashCapacity > 0 && stashCount >= stashCapacity) return 1f;

        float level = 0f;
        if (stashCount > 0)
        {
            float fill = stashCapacity > 0 ? Mathf.Clamp01((float)stashCount / stashCapacity) : 1f;
            float baseLevel = Mathf.Clamp01(settings.baseLevel);
            level = baseLevel + (1f - baseLevel) * fill;
        }
        if (seeds > 0) level = Mathf.Max(level, Mathf.Clamp01(settings.seedLevel));
        return Mathf.Clamp01(level);
    }

    public static float Level(PlantedCoral coral, int stashCapacity, CoralHarvestGlowSettings settings) =>
        coral == null ? 0f : Level(coral.StashCount, stashCapacity, coral.SeedCount, settings);

    public static TrashLocatorLod Lod(float distance, TrashLocatorLod current, CoralHarvestGlowSettings settings) =>
        TrashLocatorMath.Lod(distance, current, settings.nearDistance, settings.farDistance, settings.distanceHysteresis);

    public static float Emission(TrashLocatorLod lod, float level, CoralHarvestGlowSettings settings)
    {
        if (level <= 0f) return 0f;
        return lod switch
        {
            TrashLocatorLod.Near => settings.nearEmission * Mathf.Lerp(0.5f, 1f, level),
            TrashLocatorLod.Mid => Mathf.Lerp(0.5f, 1f, level),
            _ => 0f,
        };
    }

    public static float SizeScale(float level, CoralHarvestGlowSettings settings)
    {
        float min = Mathf.Max(0f, settings.minSizeScale);
        float max = Mathf.Max(min, settings.maxSizeScale);
        return Mathf.Lerp(min, max, Mathf.Clamp01(level));
    }

    public static Color Tint(Color seedColor, CoralHarvestGlowSettings settings)
    {
        Color warm = Color.Lerp(seedColor, settings.warmTint, Mathf.Clamp01(settings.warmth));
        warm.a = 1f;
        return warm;
    }
}
