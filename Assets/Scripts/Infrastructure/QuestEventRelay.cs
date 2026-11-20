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

    public QuestEventRelay(IQuestService quests, ITrashCollectionService trashCollection,
        ICoralCollectionService coralCollection)
    {
        _quests = quests;
        _trashCollection = trashCollection;
        _coralCollection = coralCollection;
    }

    public void Start()
    {
        TrashPickupHandler.OnTrashCollected += _quests.NotifyTrashCollected;
        TrashPickupHandler.OnTrashCollected += _trashCollection.NotifyTrashCollected;
        CoralPlantHandler.OnCoralPlanted += _quests.NotifyCoralPlanted;
        CoralPlantHandler.OnCoralPlanted += _coralCollection.NotifyCoralPlanted;
    }

    public void Tick() => _quests.Tick(Time.deltaTime);

    public void Dispose()
    {
        TrashPickupHandler.OnTrashCollected -= _quests.NotifyTrashCollected;
        TrashPickupHandler.OnTrashCollected -= _trashCollection.NotifyTrashCollected;
        CoralPlantHandler.OnCoralPlanted -= _quests.NotifyCoralPlanted;
        CoralPlantHandler.OnCoralPlanted -= _coralCollection.NotifyCoralPlanted;
    }
}
