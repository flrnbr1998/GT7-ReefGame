using System.IO;
using UnityEngine;
using VContainer;
using VContainer.Unity;

// Project-wide composition root, kept across scenes (DontDestroyOnLoad): save slots, the player profile of the
// active slot and the scene flow. The menu and game scopes are its children, so the chosen slot travels with
// the container instead of a static. Created on demand by whichever scene starts first, so Riff.unity can
// still be played directly in the editor.
public class ProjectLifetimeScope : LifetimeScope
{
    public static ProjectLifetimeScope Ensure()
    {
        var existing = FindObjectOfType<ProjectLifetimeScope>();
        if (existing != null) return existing;
        var go = new GameObject(nameof(ProjectLifetimeScope));
        // AddComponent runs Awake, which builds the container right away.
        return go.AddComponent<ProjectLifetimeScope>();
    }

    protected override void Awake()
    {
        DontDestroyOnLoad(gameObject);
        base.Awake();
    }

    protected override void Configure(IContainerBuilder builder)
    {
        SaveGameConfig config = SaveGameConfig.LoadOrDefault();
        builder.RegisterInstance(config);
        PlayerAnimalCatalog animals = PlayerAnimalCatalog.Load();
        if (animals != null) builder.RegisterInstance(animals);

        string folder = Path.Combine(Application.persistentDataPath, config.folderName);
        builder.RegisterInstance(new SaveGameService(new DiskSaveFileSystem(folder), new JsonSaveSerializer(), config.maxSlots))
            .As<ISaveGameService>().As<IPlayerProfile>();
        builder.Register<SceneFlowService>(Lifetime.Singleton).As<ISceneFlow>();
        // Volume and fullscreen from PlayerPrefs apply in every scene, so the store is created right away.
        builder.Register<PlayerPrefsSettingsStore>(Lifetime.Singleton).As<ISettingsStore>();
        builder.RegisterBuildCallback(resolver => resolver.Resolve<ISettingsStore>());
    }
}
