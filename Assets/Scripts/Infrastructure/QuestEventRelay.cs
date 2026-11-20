using System;
using UnityEngine;
using VContainer.Unity;

// Core cannot reference the Gameplay assembly, so the handlers' static events
// and the frame tick are forwarded to the Core services from the composition root.
public class QuestEventRelay : IStartable, ITickable, IDisposable
{
    private readonly IQuestService _quests;
    private readonly ITrashCollectionService _trashCollection;
    private readonly ICoralCollectionService _coralCollection;
    private readonly IReefZoneService _zones;
    private readonly ProceduralQuestDirector _proceduralQuests;

    public QuestEventRelay(IQuestService quests, ITrashCollectionService trashCollection,
        ICoralCollectionService coralCollection, IReefZoneService zones, ProceduralQuestDirector proceduralQuests)
    {
        _quests = quests;
        _trashCollection = trashCollection;
        _coralCollection = coralCollection;
        _zones = zones;
        _proceduralQuests = proceduralQuests;
    }

    public void Start()
    {
        TrashPickupHandler.OnTrashCollected += HandleTrashCollected;
        CoralPlantHandler.OnCoralPlanted += _quests.NotifyCoralPlanted;
        CoralPlantHandler.OnCoralPlanted += _coralCollection.NotifyCoralPlanted;
    }

    public void Tick()
    {
        _quests.Tick(Time.deltaTime);
        _proceduralQuests.Tick(Time.deltaTime);
    }

    public void Dispose()
    {
        TrashPickupHandler.OnTrashCollected -= HandleTrashCollected;
        CoralPlantHandler.OnCoralPlanted -= _quests.NotifyCoralPlanted;
        CoralPlantHandler.OnCoralPlanted -= _coralCollection.NotifyCoralPlanted;
    }

    private void HandleTrashCollected(string trashId, Vector3 position)
    {
        _quests.NotifyTrashCollected(trashId, _zones.GetZoneIdAt(position));
        _trashCollection.NotifyTrashCollected(trashId);
    }
}
