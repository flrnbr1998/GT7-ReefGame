using System;
using UnityEngine;
using VContainer.Unity;

// Core cannot reference the Gameplay assembly, so the handlers' static events
// and the frame tick are forwarded to IQuestService from the composition root.
public class QuestEventRelay : IStartable, ITickable, IDisposable
{
    private readonly IQuestService _quests;

    public QuestEventRelay(IQuestService quests)
    {
        _quests = quests;
    }

    public void Start()
    {
        TrashPickupHandler.OnTrashCollected += _quests.NotifyTrashCollected;
        CoralPlantHandler.OnCoralPlanted += _quests.NotifyCoralPlanted;
    }

    public void Tick() => _quests.Tick(Time.deltaTime);

    public void Dispose()
    {
        TrashPickupHandler.OnTrashCollected -= _quests.NotifyTrashCollected;
        CoralPlantHandler.OnCoralPlanted -= _quests.NotifyCoralPlanted;
    }
}
