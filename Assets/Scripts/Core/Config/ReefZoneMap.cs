using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class ReefZoneDefinition
{
    [Tooltip("Stable id (geology + compass direction of the centre). Quests refer to this, never to the name.")]
    public string zoneId;
    [Tooltip("Shown in game. Edits here are moved to ReefZoneBakeSettings → Name Overrides on the next bake, so they survive it.")]
    public string displayName;
    [Tooltip("Name the bake generated; any displayName that differs from it counts as an override.")]
    public string autoName;
    public ReefGeology geology;
    [Tooltip("World position of the area centroid, y = mean floor height. Can lie outside a concave zone.")]
    public Vector3 center;
    [Tooltip("Point deepest inside the zone, used for map labels and directions.")]
    public Vector3 labelPosition;
    [Tooltip("m².")]
    public float area;
    [Tooltip("Mean meters below the water surface at bake time.")]
    public float averageDepth;
    public Color mapColor = Color.white;
}

// Baked by Riff → Bake Reef Zones: a coarse grid of zone indices over the terrain plus one definition per zone.
// Lookup world position → zone is a single array read.
[CreateAssetMenu(fileName = "ReefZoneMap", menuName = "Riff/Reef Zone Map")]
public class ReefZoneMap : ScriptableObject
{
    public const byte NoZone = byte.MaxValue;
    public const int MaxZoneCount = NoZone;

    [Tooltip("World XZ of the grid's lower-left corner.")]
    public Vector2 origin;
    [Min(0.01f)] public float cellSize = 3f;
    public int width;
    public int height;
    [HideInInspector] public byte[] cells;
    public List<ReefZoneDefinition> zones = new List<ReefZoneDefinition>();

    public bool IsValid => cells != null && width > 0 && height > 0 && cells.Length == width * height && zones != null;

    // -1 outside the grid or on a cell without zone.
    public int ZoneIndexAt(Vector3 worldPosition)
    {
        if (!IsValid) return -1;
        int x = Mathf.FloorToInt((worldPosition.x - origin.x) / cellSize);
        int y = Mathf.FloorToInt((worldPosition.z - origin.y) / cellSize);
        if (x < 0 || y < 0 || x >= width || y >= height) return -1;
        byte value = cells[y * width + x];
        return value == NoZone || value >= zones.Count ? -1 : value;
    }
}
