using System;
using System.Collections.Generic;
using UnityEngine;

// Read side of the reef zones. Without a baked ReefZoneMap the service has no zones: lookups fail,
// PlayerZone stays null and no event fires — callers treat that as "no zone filter".
public interface IReefZoneService
{
    bool HasZones { get; }
    // Largest first, index order of the baked map.
    IReadOnlyList<IReefZone> Zones { get; }

    // Only XZ is used, so falling or floating objects count for the zone below them.
    bool TryGetZoneAt(Vector3 worldPosition, out IReefZone zone);
    // string.Empty outside every zone (the same "no zone" as an empty QuestDefinition.zoneId).
    string GetZoneIdAt(Vector3 worldPosition);
    // null for unknown or empty ids; case-insensitive.
    IReefZone GetZone(string zoneId);

    // With hysteresis: changes only after the player stayed in the new zone for a moment or swam a few meters into it.
    IReefZone PlayerZone { get; }
    // (previous, current); either can be null (start of the game, leaving the terrain).
    event Action<IReefZone, IReefZone> OnPlayerZoneChanged;

    // Fires per zone whose TrashCount (and so Cleanliness) changed.
    event Action<IReefZone> OnZoneCleanlinessChanged;
}
