using System;
using System.Collections.Generic;
using UnityEngine;

// Editor-only tuning for Riff → Bake Reef Zones. Lives in Assets/Settings/ReefZoneBakeSettings.asset,
// created with defaults on the first bake.
public class ReefZoneBakeSettings : ScriptableObject
{
    [Serializable]
    public class NameOverride
    {
        public string zoneId;
        public string displayName;
    }

    [Serializable]
    public class GeologyColor
    {
        public ReefGeology geology;
        public Color color;
    }

    [Header("Grid")]
    [Tooltip("Meters per zone cell. 2–4 m: fine enough for borders, coarse enough for an O(1) lookup grid.")]
    [Range(1f, 8f)] public float cellSize = 3f;

    public ReefZoneRules rules = new ReefZoneRules();

    [Header("Names")]
    [Tooltip("Keyed by zoneId, so they survive every re-bake. Names edited on the ReefZoneMap asset are moved here automatically.")]
    public List<NameOverride> nameOverrides = new List<NameOverride>();

    [Header("Map")]
    [Tooltip("Muted parchment tones per geology, stored on each zone for map and UI.")]
    public List<GeologyColor> geologyColors = new List<GeologyColor>
    {
        new GeologyColor { geology = ReefGeology.SandPlain,   color = new Color32(0xC9, 0xB0, 0x7A, 0xFF) },
        new GeologyColor { geology = ReefGeology.Sandbank,    color = new Color32(0xD8, 0xC2, 0x8C, 0xFF) },
        new GeologyColor { geology = ReefGeology.RockPlateau, color = new Color32(0x9A, 0x8C, 0x74, 0xFF) },
        new GeologyColor { geology = ReefGeology.Escarpment,  color = new Color32(0x7E, 0x6A, 0x52, 0xFF) },
        new GeologyColor { geology = ReefGeology.DeepChannel, color = new Color32(0x6E, 0x8C, 0x8A, 0xFF) },
        new GeologyColor { geology = ReefGeology.RubbleField, color = new Color32(0x8E, 0x7E, 0x66, 0xFF) },
        new GeologyColor { geology = ReefGeology.ReefFringe,  color = new Color32(0xA4, 0x7A, 0x5C, 0xFF) },
    };

    public Color ColorFor(ReefGeology geology)
    {
        foreach (GeologyColor entry in geologyColors)
            if (entry.geology == geology) return entry.color;
        return Color.gray;
    }

    public string OverrideFor(string zoneId)
    {
        foreach (NameOverride entry in nameOverrides)
            if (string.Equals(entry.zoneId, zoneId, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(entry.displayName))
                return entry.displayName.Trim();
        return null;
    }

    public void SetOverride(string zoneId, string displayName)
    {
        foreach (NameOverride entry in nameOverrides)
        {
            if (!string.Equals(entry.zoneId, zoneId, StringComparison.OrdinalIgnoreCase)) continue;
            entry.displayName = displayName;
            return;
        }
        nameOverrides.Add(new NameOverride { zoneId = zoneId, displayName = displayName });
    }
}
