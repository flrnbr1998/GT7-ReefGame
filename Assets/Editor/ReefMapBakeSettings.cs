using UnityEngine;

// Editor-only tuning for Riff → Bake Reef Map. Lives in Assets/Settings/ReefMapBakeSettings.asset,
// created with defaults on the first bake.
public class ReefMapBakeSettings : ScriptableObject
{
    [Header("Output")]
    [Min(128)] public int resolution = 1024;
    public int seed = 1337;

    [Header("Contours")]
    [Tooltip("Meters between contour lines. 0 = automatic (height range / 14).")]
    [Min(0f)] public float contourInterval = 0f;
    [Min(1)] public int indexContourEvery = 5;

    [Header("Water")]
    [Tooltip("Use the top of renderers on the 'Water' layer as water level when it lies inside the terrain's height range.")]
    public bool useWaterLayer = true;
    [Tooltip("Fallback: the deepest part of the height range shown as open water (the whole reef is underwater, so this marks the deep channels).")]
    [Range(0f, 1f)] public float deepWaterFraction = 0.18f;

    [Header("Hatching")]
    [Min(2f)] public float hatchSpacing = 4f;
    [Range(0f, 2f)] public float hatchStrength = 1f;

    [Header("Landmarks")]
    [Tooltip("Blur radius in pixels at 1024 px; larger merges scattered corals into one wash.")]
    [Min(1f)] public float landmarkSoftness = 6f;
    [Range(0f, 1.5f)] public float landmarkStrength = 1f;

    [Header("Edge")]
    [Range(0.005f, 0.15f)] public float edgeMargin = 0.035f;
    [Range(0.005f, 0.2f)] public float burnWidth = 0.05f;
}
