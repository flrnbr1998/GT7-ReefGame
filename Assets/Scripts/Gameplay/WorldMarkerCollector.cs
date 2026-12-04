using System;
using System.Collections.Generic;
using UnityEngine;

// Collects the places HUD markers point at from the scene registries (QuestNpcHandler.Active,
// AnimalQuestGiver.Active, MapLandmark.Active, TrashPickupHandler.Active) and the quest/zone services.
// Shared by the compass bar and the parchment map (ReefMapPresenter); the highlight rule itself is
// QuestGiverMarkerRules.
public sealed class WorldMarkerCollector : IWorldMarkerSource, IDisposable
{
    private readonly IQuestService _quests;
    private readonly IReefZoneService _zones;
    private readonly IProceduralQuestService _offers;

    public event Action OnMarkersChanged;
    public event Action OnTrashChanged;

    public WorldMarkerCollector(IQuestService quests, IReefZoneService zones, IProceduralQuestService offers)
    {
        _quests = quests;
        _zones = zones;
        _offers = offers;

        _quests.OnQuestRegistered += HandleEntry;
        _quests.OnQuestStarted += HandleQuest;
        _quests.OnQuestCompleted += HandleQuest;
        _quests.OnQuestWithdrawn += HandleQuest;
        if (_offers != null)
        {
            _offers.OnQuestOffered += HandleOffer;
            _offers.OnOfferAccepted += HandleOffer;
            _offers.OnOfferWithdrawn += HandleOffer;
            _offers.OnOfferCompleted += HandleOffer;
        }
        TrashPickupHandler.OnActiveChanged += HandleTrashChanged;
    }

    public void Dispose()
    {
        _quests.OnQuestRegistered -= HandleEntry;
        _quests.OnQuestStarted -= HandleQuest;
        _quests.OnQuestCompleted -= HandleQuest;
        _quests.OnQuestWithdrawn -= HandleQuest;
        if (_offers != null)
        {
            _offers.OnQuestOffered -= HandleOffer;
            _offers.OnOfferAccepted -= HandleOffer;
            _offers.OnOfferWithdrawn -= HandleOffer;
            _offers.OnOfferCompleted -= HandleOffer;
        }
        TrashPickupHandler.OnActiveChanged -= HandleTrashChanged;
    }

    public void CollectQuestGivers(List<CompassMarker> into)
    {
        foreach (QuestNpcHandler npc in QuestNpcHandler.Active)
        {
            if (npc == null) continue;
            QuestGiverMarkerState state = QuestGiverMarkerRules.ForGiver(_quests.Entries, npc.GiverName);
            // A story animal that also carries an offer (the crab) is one marker, not two on the same spot.
            AnimalQuestGiver courier = npc.GetComponent<AnimalQuestGiver>();
            if (courier != null) state = QuestGiverMarkerRules.Combine(state, QuestGiverMarkerRules.ForOffer(courier.Offer));
            into.Add(CompassMarker.QuestGiver(npc.transform, state, true));
        }

        foreach (AnimalQuestGiver courier in AnimalQuestGiver.Active)
        {
            if (courier == null || courier.GetComponent<QuestNpcHandler>() != null) continue;
            QuestGiverMarkerState state = QuestGiverMarkerRules.ForOffer(courier.Offer);
            if (state != QuestGiverMarkerState.None) into.Add(CompassMarker.QuestGiver(courier.transform, state, false));
        }
    }

    public void CollectLandmarks(List<CompassMarker> into)
    {
        foreach (MapLandmark landmark in MapLandmark.Active)
            if (landmark != null)
                into.Add(CompassMarker.Landmark(landmark.LabelPosition, landmark.DisplayName, landmark.MapColor));
    }

    public void CollectQuestZones(List<CompassMarker> into)
    {
        if (_zones == null) return;
        foreach (IReefZone zone in _zones.Zones)
            if (QuestGiverMarkerRules.IsQuestTargetZone(_quests.ActiveQuests, zone.ZoneId))
                into.Add(CompassMarker.QuestZone(zone.LabelPosition, zone.DisplayName));
    }

    public void CollectTrash(List<Vector3> into)
    {
        foreach (TrashPickupHandler trash in TrashPickupHandler.Active)
            if (trash != null && trash.CanBePickedUp) into.Add(trash.transform.position);
    }

    private void HandleEntry(QuestLogEntry entry) => OnMarkersChanged?.Invoke();

    private void HandleQuest(QuestDefinition quest) => OnMarkersChanged?.Invoke();

    private void HandleOffer(QuestOffer offer) => OnMarkersChanged?.Invoke();

    private void HandleTrashChanged() => OnTrashChanged?.Invoke();
}
