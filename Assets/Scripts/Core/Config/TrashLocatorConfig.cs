using System;
using System.Collections.Generic;
using UnityEngine;

// Distance LOD, size and brightness of the locator effect on lying trash (TrashLocatorMath, TrashLocatorEffect).
// The effect prefab's own values are its look at "Mid" for a 1 m object; these settings scale them.
[Serializable]
public class TrashLocatorSettings
{
    [Header("Distance (camera → trash)")]
    [Tooltip("Closer than this: the subtle near look.")]
    public float nearDistance = 6f;
    [Tooltip("Farther than this: off (performance with 100+ pieces).")]
    public float farDistance = 40f;
    [Tooltip("A level is only left this far past its border, so it does not flicker at the border.")]
    public float distanceHysteresis = 2f;
    [Tooltip("Seconds between LOD checks of one piece (staggered per piece).")]
    public float checkInterval = 0.3f;

    [Header("Look per level (× the prefab's values)")]
    public float nearEmission = 0.35f;
    public float midEmission = 1f;
    public float nearIntensity = 0.55f;
    public float midIntensity = 1f;
    [Tooltip("Bigger particles at mid distance (15–40 m), so they still read as several pixels.")]
    public float midSizeBoost = 1.6f;
    [Tooltip("Particles never get smaller on screen than this fraction of the viewport (0.003 ≈ 3 px at 1080p).")]
    public float minParticleScreenSize = 0.003f;

    [Header("Size from the trash bounds")]
    [Tooltip("Bounds size (largest side, metres) at which the prefab's sizes apply unchanged.")]
    public float referenceSize = 1f;
    [Tooltip("Scale = (largest side / reference) ^ exponent. 0.5 = square root: big trash grows only moderately.")]
    public float sizeExponent = 0.5f;
    [Tooltip("Small trash (cup, straw) gets at least this — it is the trash that is hardest to find.")]
    public float minSizeScale = 1f;
    public float maxSizeScale = 2f;
    [Tooltip("Emitter sits this far above the top of the visible meshes.")]
    public float topOffset = 0.05f;

    [Header("Water")]
    [Tooltip("Brightness × in murky water (clarity 0), blending to 1 in clear water.")]
    public float murkyBrightness = 1.4f;
}

// Created by Riff → Setup Trash Locator; without an asset (or without a prefab) TrashLocatorEffect builds the
// default effect in code.
[CreateAssetMenu(fileName = "TrashLocatorConfig", menuName = "Riff/Trash Locator Config")]
public class TrashLocatorConfig : ScriptableObject
{
    // Bumped whenever the size defaults change. Assets saved before carry an older revision (0 if the field is
    // missing); Riff → Setup Trash Locator calls Upgrade.
    //   2: size no longer shrinks below the 1 m look (sqrt scale, min 1, max 2), mid boost 1.6, min screen size.
    public const int CurrentRevision = 2;
    [HideInInspector] public int revision;

    [Tooltip("Particle effect put on every lying trash piece: root system = rising sparkles, children named " +
             "\"Ground\" are moved to the bottom of the trash. Empty: built in code.")]
    public GameObject effectPrefab;
    public TrashLocatorSettings settings = new TrashLocatorSettings();

    private static TrashLocatorConfig _fallback;

    public bool IsOutdated => revision < CurrentRevision;

    // Called when the asset is created from the Create menu; those start with the current defaults.
    private void Reset() => revision = CurrentRevision;

    public static TrashLocatorConfig OrDefault(TrashLocatorConfig config)
    {
        if (config != null) return config;
        if (_fallback == null)
        {
            _fallback = CreateInstance<TrashLocatorConfig>();
            _fallback.revision = CurrentRevision;
            _fallback.hideFlags = HideFlags.DontSave;
        }
        return _fallback;
    }

    // Brings the size fields of an older asset to the current defaults. A field still at the default of its
    // revision is replaced; one that differs was tuned by hand and is kept — both are reported.
    public List<string> Upgrade()
    {
        var report = new List<string>();
        if (!IsOutdated) return report;
        if (settings == null) settings = new TrashLocatorSettings();

        if (revision < 2)
        {
            var defaults = new TrashLocatorSettings();
            settings.minSizeScale = UpgradeField("minSizeScale", settings.minSizeScale, 0.4f, defaults.minSizeScale, report);
            settings.maxSizeScale = UpgradeField("maxSizeScale", settings.maxSizeScale, 2.5f, defaults.maxSizeScale, report);
            settings.midSizeBoost = UpgradeField("midSizeBoost", settings.midSizeBoost, 1.4f, defaults.midSizeBoost, report);
        }
        report.Add($"revision {revision} → {CurrentRevision}");
        revision = CurrentRevision;
        return report;
    }

    private static float UpgradeField(string name, float value, float oldDefault, float newDefault, List<string> report)
    {
        if (Mathf.Abs(value - oldDefault) < 1e-4f)
        {
            report.Add($"{name} {oldDefault} → {newDefault}");
            return newDefault;
        }
        report.Add($"{name} {value} kept (tuned by hand; new default {newDefault})");
        return value;
    }
}
