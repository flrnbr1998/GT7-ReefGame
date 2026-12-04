using UnityEngine;
using VContainer;
using VContainer.Unity;

public class GameLifetimeScope : LifetimeScope
{
    [SerializeField] private WellnessConfig wellnessConfig;
    [SerializeField] private TrashCatalog _trashCatalog;
    [SerializeField] private CoralCatalog _coralCatalog;
    [Tooltip("Baked by Riff → Bake Reef Zones, assigned by Riff → Setup Zone UI. Without it the game runs without zones.")]
    [SerializeField] private ReefZoneMap _zoneMap;
    [Tooltip("Start stock of coral seedlings (Riff → Setup Reef Trade). Without it: none.")]
    [SerializeField] private CoralSeedlingConfig _seedlingConfig;
    [Tooltip("Rules for quests generated from the reef state (Riff → Setup Procedural Quests). Without it: defaults.")]
    [SerializeField] private ProceduralQuestConfig _proceduralQuestConfig;
    [Tooltip("How courier animals approach the player with offers (Riff → Setup Animal Quest Givers). Without it: defaults.")]
    [SerializeField] private QuestCourierConfig _questCourierConfig;
    [Tooltip("All story quests by id, so a save restores them before their giver spawns (Riff → Setup Save System). " +
             "Without it, saved quests come back once their giver registers them.")]
    [SerializeField] private QuestCatalog _questCatalog;
    [Tooltip("Particle effect on lying trash so it is found in grass (Riff → Setup Trash Locator). Without it: built in code.")]
    [SerializeField] private TrashLocatorConfig _trashLocatorConfig;
    [Tooltip("Swimming, ground rule and follow camera of the player (Riff → Setup Player Controls). Without it: defaults.")]
    [SerializeField] private PlayerControlConfig _playerControlConfig;
    [Tooltip("Which trash each coral decomposes and how fast it forms seeds (Riff → Setup Coral Ecology). Without it: defaults.")]
    [SerializeField] private CoralEcologyConfig _coralEcologyConfig;
    [Tooltip("Craftable decor corals (Riff → Setup Decor Corals). Without it decor recipes stay hidden and nothing can be placed.")]
    [SerializeField] private DecorCoralCatalog _decorCatalog;
    [Tooltip("Compass bar at the top of the screen (Riff → Setup Compass Bar). Without it: defaults.")]
    [SerializeField] private CompassBarConfig _compassBarConfig;
    [Tooltip("Look and movement of the animals that move into decor gardens (Riff → Setup Habitat Animals). " +
             "Without it the residents cap counts one animal per habitat and no residents are shown.")]
    [SerializeField] private HabitatSpeciesCatalog _habitatSpeciesCatalog;
    [Tooltip("When which species moves into a decor garden (Riff → Setup Habitats). Without it: defaults.")]
    [SerializeField] private HabitatRuleConfig _habitatRuleConfig;

    // Child of the project-wide scope (save slots, player profile, scene flow); created on demand when the game
    // scene is started directly.
    protected override void Awake()
    {
        parentReference.Object = ProjectLifetimeScope.Ensure();
        base.Awake();
    }

    protected override void Configure(IContainerBuilder builder)
    {
        // Config
        builder.RegisterInstance(wellnessConfig);
        if (_trashCatalog != null) builder.RegisterInstance(_trashCatalog);
        if (_coralCatalog != null) builder.RegisterInstance(_coralCatalog);
        builder.RegisterInstance(QuestCourierConfig.OrDefault(_questCourierConfig));
        builder.RegisterInstance(TrashLocatorConfig.OrDefault(_trashLocatorConfig));
        if (_playerControlConfig == null)
            Debug.LogWarning("[GameLifetimeScope] No PlayerControlConfig assigned — player movement and camera use the " +
                             "defaults. Run Riff → Setup Player Controls.", this);
        builder.RegisterInstance(PlayerControlConfig.OrDefault(_playerControlConfig));
        if (_coralEcologyConfig == null)
            Debug.LogWarning("[GameLifetimeScope] No CoralEcologyConfig assigned — corals decompose with the default " +
                             "sorts and times. Run Riff → Setup Coral Ecology.", this);
        builder.RegisterInstance(CoralEcologyConfig.SettingsOrDefault(_coralEcologyConfig));
        if (_decorCatalog != null) builder.RegisterInstance(_decorCatalog);
        if (_compassBarConfig == null)
            Debug.LogWarning("[GameLifetimeScope] No CompassBarConfig assigned — the compass bar uses the defaults. " +
                             "Run Riff → Setup Compass Bar.", this);
        builder.RegisterInstance(CompassBarConfig.OrDefault(_compassBarConfig));
        if (_habitatRuleConfig == null)
            Debug.LogWarning("[GameLifetimeScope] No HabitatRuleConfig assigned — decor habitats use the default " +
                             "recipes. Run Riff → Setup Habitats.", this);
        builder.RegisterInstance(HabitatRuleConfig.SettingsOrDefault(_habitatRuleConfig));
        if (_habitatSpeciesCatalog != null) builder.RegisterInstance(_habitatSpeciesCatalog);

        // Pure C# services
        builder.Register<WellnessService>(Lifetime.Singleton).AsImplementedInterfaces();
        builder.Register<PCInputService>(Lifetime.Singleton).AsImplementedInterfaces();
        builder.Register<ReefStateService>(Lifetime.Singleton).AsImplementedInterfaces();
        builder.Register<CoralUnlockService>(Lifetime.Singleton).AsImplementedInterfaces();
        builder.Register<QuestService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
        builder.Register<PlayTimeService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
        builder.Register<TrashCollectionService>(Lifetime.Singleton).AsImplementedInterfaces();
        builder.Register<CoralCollectionService>(Lifetime.Singleton).AsImplementedInterfaces();
        builder.Register<DialogService>(Lifetime.Singleton).AsImplementedInterfaces();
        builder.RegisterInstance(new CoralSeedlingService(CoralSeedlingConfig.StartStockOrDefault(_seedlingConfig)))
            .AsImplementedInterfaces();
        builder.Register<DecorCoralService>(Lifetime.Singleton).AsImplementedInterfaces();
        // Rules of the decor build mode (B); ticked by DecorBuildModeController, read through IDecorBuildMode.
        builder.Register<DecorBuildState>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
        builder.Register<CoralEcologyService>(Lifetime.Singleton).AsImplementedInterfaces();
        // Built by hand: the catalogs are optional and reach the pure service only as lookups. Registered after the
        // wellness and decor services, so a save restores them first and the habitats come back at once.
        builder.Register<HabitatService>(resolver =>
        {
            resolver.TryResolve(out DecorCoralCatalog decorCatalog);
            resolver.TryResolve(out HabitatSpeciesCatalog speciesCatalog);
            System.Func<string, string> categoryOf = null, displayName = null;
            if (decorCatalog != null)
            {
                categoryOf = id => decorCatalog.Find(id)?.category;
                displayName = decorCatalog.DisplayName;
            }
            System.Func<HabitatSpecies, int> residents = null;
            if (speciesCatalog != null) residents = species => speciesCatalog.Find(species)?.groupSizeMax ?? 1;
            return new HabitatService(resolver.Resolve<HabitatRuleSettings>(), resolver.Resolve<IDecorCoralService>(),
                resolver.Resolve<IReefStateService>(), categoryOf, displayName, residents);
        }, Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
        // Built by hand: ReefTradeService has two constructors (the short one is kept for tests).
        builder.Register<ReefTradeService>(resolver => new ReefTradeService(
            resolver.Resolve<ITrashCollectionService>(), resolver.Resolve<ICoralSeedlingService>(),
            resolver.Resolve<ICoralUnlockService>(), resolver.Resolve<IWellnessService>(),
            resolver.Resolve<IReefStateService>(), resolver.Resolve<IDecorCoralService>()),
            Lifetime.Singleton).AsImplementedInterfaces();
        builder.Register<InteractionService>(Lifetime.Singleton).AsImplementedInterfaces();
        // Built by hand so a missing map still gives a (zone-less) service instead of a resolve exception.
        if (_zoneMap == null)
            Debug.LogWarning("[GameLifetimeScope] No ReefZoneMap assigned — running without zones. " +
                             "Run Riff → Bake Reef Zones, then Riff → Setup Zone UI.", this);
        builder.RegisterInstance(new ReefZoneService(_zoneMap)).AsImplementedInterfaces();
        builder.Register<ReefConditionSampler>(Lifetime.Singleton).AsImplementedInterfaces();
        // Quest givers, reefs, quest zones and trash for the compass bar and the parchment map (one highlight rule).
        builder.Register<WorldMarkerCollector>(Lifetime.Singleton).AsImplementedInterfaces();
        if (_proceduralQuestConfig == null)
            Debug.LogWarning("[GameLifetimeScope] No ProceduralQuestConfig assigned — procedural quests use the defaults. " +
                             "Run Riff → Setup Procedural Quests to tune them.", this);
        // Built by hand: the catalogs are optional registrations, and the relay ticks the concrete director.
        builder.Register<ProceduralQuestDirector>(resolver =>
        {
            ProceduralQuestConfig config = ProceduralQuestConfig.OrDefault(_proceduralQuestConfig);
            resolver.TryResolve(out TrashCatalog trashCatalog);
            resolver.TryResolve(out CoralCatalog coralCatalog);
            var generator = new ProceduralQuestGenerator(config, resolver.Resolve<ICoralUnlockService>(),
                trashCatalog, coralCatalog);
            return new ProceduralQuestDirector(config, generator, resolver.Resolve<IQuestService>(),
                resolver.Resolve<IReefConditionSource>());
        }, Lifetime.Singleton).As<IProceduralQuestService>().AsSelf();
        builder.RegisterEntryPoint<QuestEventRelay>();
        // Procedural offers are delivered by courier animals (AnimalQuestGiver), who swim to the player and talk.
        builder.RegisterEntryPoint<QuestCourierDispatcher>();
        // The only reader of E: picks between quest NPCs, courier animals and reef trade stations.
        builder.RegisterEntryPoint<InteractionDirector>();
        // Saves: restores the active slot (or the dev slot) in the build callback below, autosaves, pause menu.
        builder.RegisterEntryPoint<SaveGameDirector>().AsSelf();
        // AsSelf: the compass bar fades out while the pause menu is open.
        builder.RegisterEntryPoint<PauseMenuController>().AsSelf();
        // Locks the cursor for mouse look while the player can move, frees it for every menu.
        builder.RegisterEntryPoint<CursorLockDirector>();
        // Grown corals decompose nearby trash into their harvest stash; left click on a coral harvests it (CoralEcologyService).
        builder.RegisterEntryPoint<CoralEcologyDirector>();
        // Decor gardens: ticks the move-in/move-out timers of the habitats (HabitatService).
        builder.RegisterEntryPoint<HabitatDirector>();
        // Move-in / discovery / move-out notifications of the habitats (HabitatText, throttled).
        builder.RegisterEntryPoint<HabitatAnnouncer>();
        // H: radius rings around corals + trash marked for the coral that will decompose it (CoralPlanning).
        builder.RegisterEntryPoint<PlanningViewController>().AsSelf();

        // MonoBehaviour services (must exist in scene)
        builder.RegisterComponentInHierarchy<AudioManager>().AsImplementedInterfaces();
        builder.RegisterComponentInHierarchy<CoralColorEffectService>().AsImplementedInterfaces();
        builder.RegisterComponentInHierarchy<TerrainSpawner>().AsImplementedInterfaces();
        builder.RegisterComponentInHierarchy<TrashSpawnerScript>().AsImplementedInterfaces();
        builder.RegisterComponentInHierarchy<PickupFeedbackService>().AsImplementedInterfaces();
        builder.RegisterComponentInHierarchy<AnimalSpawnService>().AsImplementedInterfaces();
        builder.RegisterComponentInHierarchy<HUDController>().AsImplementedInterfaces().AsSelf();

        // MonoBehaviours that receive injection
        builder.RegisterComponentInHierarchy<RiffGameLoop>();
        builder.RegisterComponentInHierarchy<PlayerController>().AsSelf().As<ISaveContributor>();
        builder.RegisterComponentInHierarchy<PickupInputHandler>();
        builder.RegisterComponentInHierarchy<CoralPlantHandler>();
        builder.RegisterComponentInHierarchy<CoralRingInventory>();
        builder.RegisterComponentInHierarchy<TrashHighlightHandler>();
        builder.RegisterComponentInHierarchy<SharkMovement>();

        // Zero or many quest NPCs may be in the scene — RegisterComponentInHierarchy would require exactly one.
        builder.RegisterBuildCallback(resolver =>
        {
            // The player's own model can be a quest animal's prefab instance; strip it before animals are injected.
            PlayerController player = FindObjectOfType<PlayerController>();
            if (player != null) PlayerAvatar.StripGameplayFromOwnModel(player.transform);

            foreach (QuestNpcHandler npc in FindObjectsOfType<QuestNpcHandler>())
                resolver.Inject(npc);
            // Scene animals (the shark, the story crab); spawned ones are injected by AnimalSpawnService.
            foreach (AnimalQuestGiver courier in FindObjectsOfType<AnimalQuestGiver>())
                resolver.Inject(courier);

            // Optional until Riff → Setup Dialog UI has been run.
            foreach (DialogController controller in FindObjectsOfType<DialogController>())
                resolver.Inject(controller);
            foreach (DialogCameraDirector director in FindObjectsOfType<DialogCameraDirector>())
                resolver.Inject(director);

            // Optional until Riff → Setup Underwater has been run.
            foreach (UnderwaterCameraEffect effect in FindObjectsOfType<UnderwaterCameraEffect>())
                resolver.Inject(effect);

            // Optional until Riff → Setup Zone UI has been run.
            foreach (ReefZoneManager manager in FindObjectsOfType<ReefZoneManager>())
                resolver.Inject(manager);
            foreach (ZoneEntryBannerController banner in FindObjectsOfType<ZoneEntryBannerController>())
                resolver.Inject(banner);

            // Built by Riff → Setup Player Controls; without it the build callback adds one to the HUD canvas.
            CrosshairView[] crosshairs = FindObjectsOfType<CrosshairView>(true);
            if (crosshairs.Length == 0)
            {
                HUDController hud = FindObjectOfType<HUDController>(true);
                Canvas hudCanvas = hud != null ? hud.GetComponentInParent<Canvas>(true) : null;
                if (hudCanvas == null && hud != null) hudCanvas = hud.GetComponentInChildren<Canvas>(true);
                crosshairs = new[] { CrosshairView.CreateRuntime(hudCanvas) };
            }
            foreach (CrosshairView crosshair in crosshairs)
                resolver.Inject(crosshair);

            // Optional until Riff → Setup Compass Bar has been run.
            foreach (CompassBarController compass in FindObjectsOfType<CompassBarController>())
                resolver.Inject(compass);

            // Optional until Riff → Setup Reef Trade has been run.
            foreach (ReefTradeStation station in FindObjectsOfType<ReefTradeStation>())
                resolver.Inject(station);
            foreach (ReefTradeController controller in FindObjectsOfType<ReefTradeController>())
                resolver.Inject(controller);

            // The player's animal is pure look on top of the player (no scene setup step needed).
            if (player != null)
            {
                PlayerAvatar avatar = player.GetComponent<PlayerAvatar>();
                if (avatar == null) avatar = player.gameObject.AddComponent<PlayerAvatar>();
                resolver.Inject(avatar);
            }

            // Follow camera on the main camera; added here when Riff → Setup Player Controls has not been run yet.
            Camera mainCamera = PS_TiltFive.Core.CameraHelper.Main;
            if (mainCamera != null && player != null)
            {
                PlayerCameraRig rig = mainCamera.GetComponent<PlayerCameraRig>();
                if (rig == null) rig = mainCamera.gameObject.AddComponent<PlayerCameraRig>();
                resolver.Inject(rig);
            }

            // Decor build mode, its HUD and the placed decor; built here, no scene setup step.
            var decorSystem = new GameObject("DecorSystem");
            resolver.Inject(decorSystem.AddComponent<DecorGardenView>());
            resolver.Inject(decorSystem.AddComponent<DecorBuildHudView>());
            resolver.Inject(decorSystem.AddComponent<DecorBuildModeController>());

            // Without a catalog the panel's injection would throw and take the whole scope down.
            if (_trashCatalog != null)
                foreach (TrashCollectionPanel panel in FindObjectsOfType<TrashCollectionPanel>())
                    resolver.Inject(panel);

            // Last: everything is injected, no MonoBehaviour has run Start yet — restore the save now.
            if (_questCatalog != null) resolver.Resolve<QuestService>().SetQuestLookup(_questCatalog.Find);
            else Debug.LogWarning("[GameLifetimeScope] No QuestCatalog assigned — saved story quests come back only " +
                                  "once their giver is in the scene. Run Riff → Setup Save System.", this);
            resolver.Resolve<SaveGameDirector>().Initialize();

            // Residents of the decor habitats; after the restore, so the habitats of the save are read and placed
            // without a move-in. Pure look: without a catalog the habitats still work, just without animals.
            var habitatSystem = new GameObject("HabitatSystem");
            resolver.TryResolve(out HabitatSpeciesCatalog habitatSpecies);
            habitatSystem.AddComponent<HabitatResidentDirector>().Construct(resolver.Resolve<IHabitatService>(),
                resolver.Resolve<IDecorCoralService>(), habitatSpecies, player != null ? player.transform : null);
        });
        // TrashPickupHandler is runtime-instantiated — injected via container.InjectGameObject() in TrashSpawnerScript
    }
}
