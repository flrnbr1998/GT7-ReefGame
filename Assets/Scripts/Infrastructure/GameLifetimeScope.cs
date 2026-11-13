using UnityEngine;
using VContainer;
using VContainer.Unity;

public class GameLifetimeScope : LifetimeScope
{
    [SerializeField] private WellnessConfig wellnessConfig;
    [SerializeField] private TrashCatalog _trashCatalog;

    protected override void Configure(IContainerBuilder builder)
    {
        // Config
        builder.RegisterInstance(wellnessConfig);
        if (_trashCatalog != null) builder.RegisterInstance(_trashCatalog);

        // Pure C# services
        builder.Register<WellnessService>(Lifetime.Singleton).AsImplementedInterfaces();
        builder.Register<PCInputService>(Lifetime.Singleton).AsImplementedInterfaces();
        builder.Register<ReefStateService>(Lifetime.Singleton).AsImplementedInterfaces();
        builder.Register<CoralUnlockService>(Lifetime.Singleton).AsImplementedInterfaces();
        builder.Register<QuestService>(Lifetime.Singleton).AsImplementedInterfaces();
        builder.Register<TrashCollectionService>(Lifetime.Singleton).AsImplementedInterfaces();
        builder.RegisterEntryPoint<QuestEventRelay>();

        // MonoBehaviour services (must exist in scene)
        builder.RegisterComponentInHierarchy<AudioManager>().AsImplementedInterfaces();
        builder.RegisterComponentInHierarchy<CoralColorEffectService>().AsImplementedInterfaces();
        builder.RegisterComponentInHierarchy<TerrainSpawner>().AsImplementedInterfaces();
        builder.RegisterComponentInHierarchy<TrashSpawnerScript>().AsImplementedInterfaces();
        builder.RegisterComponentInHierarchy<PickupFeedbackService>().AsImplementedInterfaces();
        builder.RegisterComponentInHierarchy<AnimalSpawnService>().AsImplementedInterfaces();
        builder.RegisterComponentInHierarchy<HUDController>().AsImplementedInterfaces();

        // MonoBehaviours that receive injection
        builder.RegisterComponentInHierarchy<RiffGameLoop>();
        builder.RegisterComponentInHierarchy<PlayerController>();
        builder.RegisterComponentInHierarchy<PickupInputHandler>();
        builder.RegisterComponentInHierarchy<CoralPlantHandler>();
        builder.RegisterComponentInHierarchy<CoralRingInventory>();
        builder.RegisterComponentInHierarchy<TrashHighlightHandler>();
        builder.RegisterComponentInHierarchy<GameSessionController>();
        builder.RegisterComponentInHierarchy<SharkMovement>();

        // Zero or many quest NPCs may be in the scene — RegisterComponentInHierarchy would require exactly one.
        builder.RegisterBuildCallback(resolver =>
        {
            foreach (QuestNpcHandler npc in FindObjectsOfType<QuestNpcHandler>())
                resolver.Inject(npc);

            // Without a catalog the panel's injection would throw and take the whole scope down.
            if (_trashCatalog == null) return;
            foreach (TrashCollectionPanel panel in FindObjectsOfType<TrashCollectionPanel>())
                resolver.Inject(panel);
        });
        // TrashPickupHandler is runtime-instantiated — injected via container.InjectGameObject() in TrashSpawnerScript
    }
}
