using UnityEngine;

// One baked reef zone at runtime: static geology from the ReefZoneMap plus the live trash count.
public interface IReefZone
{
    // Stable across re-bakes (geology + compass direction), compare case-insensitively.
    string ZoneId { get; }
    string DisplayName { get; }
    ReefGeology Geology { get; }
    // "Felsplateau", "Tiefe Rinne" … (ReefGeologyNames.DisplayName).
    string GeologyName { get; }

    // Area centroid, y = mean floor height. May lie outside a concave zone — use LabelPosition to point at it.
    Vector3 Center { get; }
    Vector3 LabelPosition { get; }
    // m².
    float Area { get; }
    // Mean meters below the water surface.
    float AverageDepth { get; }
    Color MapColor { get; }

    // Trash lying in the zone (TrashPickupHandler.Active), recounted when trash spawns, sinks or is collected.
    int TrashCount { get; }
    // 0..1, ReefZoneCleanliness.FromTrash(TrashCount, Area).
    float Cleanliness { get; }
    ReefZoneCleanlinessLevel CleanlinessLevel { get; }
}
