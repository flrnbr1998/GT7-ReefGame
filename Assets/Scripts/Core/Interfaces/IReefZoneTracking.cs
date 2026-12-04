using System.Collections.Generic;
using UnityEngine;

// Write side of the zone service, fed by ReefZoneManager (Core cannot see the player or TrashPickupHandler).
// Kept apart from IReefZoneService so readers cannot move the player or recount trash.
public interface IReefZoneTracking
{
    void TrackPlayer(Vector3 playerPosition, float deltaTime);
    // Positions of every trash piece lying in the reef; replaces the previous count.
    void TrackTrash(IReadOnlyList<Vector3> trashPositions);
}
