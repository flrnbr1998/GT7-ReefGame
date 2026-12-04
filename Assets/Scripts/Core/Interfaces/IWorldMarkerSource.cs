using System;
using System.Collections.Generic;
using UnityEngine;

// Places the HUD points at: quest givers, the reefs, target zones of active quests and lying trash. Shared by the
// compass bar and the parchment map so "which giver is highlighted" is decided in one place
// (QuestGiverMarkerRules).
public interface IWorldMarkerSource
{
    // Quests or offers changed: givers and quest zones may have a different state.
    event Action OnMarkersChanged;
    // Trash spawned, was collected, started decomposing or was destroyed.
    event Action OnTrashChanged;

    // Every story NPC (state may be None) and every courier with an offer; one marker per animal.
    void CollectQuestGivers(List<CompassMarker> into);
    void CollectLandmarks(List<CompassMarker> into);
    void CollectQuestZones(List<CompassMarker> into);
    void CollectTrash(List<Vector3> into);
}
