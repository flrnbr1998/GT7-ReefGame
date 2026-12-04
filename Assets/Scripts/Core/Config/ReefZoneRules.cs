using System;
using UnityEngine;

// Classification and region rules for the zone bake. Lives in the editor bake settings asset; a plain class
// so ReefZoneBuilder can be tested without an asset.
[Serializable]
public class ReefZoneRules
{
    [Header("Geology (height 0 = deepest, 1 = highest terrain point)")]
    [Tooltip("At or below this relative height: Tiefe Rinne.")]
    [Range(0f, 1f)] public float channelHeight = 0.18f;
    [Tooltip("Sand at or above this relative height: Sandbank instead of Sandebene.")]
    [Range(0f, 1f)] public float sandbankHeight = 0.6f;
    [Tooltip("Rock alphamap weight from which a cell counts as rock.")]
    [Range(0f, 1f)] public float rockWeight = 0.5f;
    [Tooltip("Degrees. Steeper than this: Abbruchkante.")]
    [Range(0f, 90f)] public float escarpmentSlope = 28f;
    [Tooltip("Degrees. Rock steeper than this (but below the escarpment slope): Geröllfeld; flatter rock: Felsplateau.")]
    [Range(0f, 90f)] public float rubbleSlope = 12f;
    [Tooltip("Meters around a MapLandmark reef's footprint that form its Riffsaum.")]
    [Min(0f)] public float fringeWidth = 15f;

    [Header("Regions")]
    [Tooltip("3×3 majority filter passes on the geology classes before regions are formed.")]
    [Min(0)] public int smoothingPasses = 3;
    [Tooltip("m². Regions below this are absorbed by their largest neighbour.")]
    [Min(0f)] public float minZoneArea = 4000f;
    [Tooltip("The smallest regions keep being absorbed until at most this many remain.")]
    [Min(1)] public int maxZones = 10;
    [Tooltip("Only reported: fewer zones than this means the thresholds above are too coarse for the terrain.")]
    [Min(1)] public int minZones = 6;

    [Header("Names")]
    [Tooltip("Zones whose centre lies within this fraction of the half terrain size from the middle are named Mittlere/Mittleres/Mittlerer.")]
    [Range(0f, 1f)] public float centerFraction = 0.25f;
}
