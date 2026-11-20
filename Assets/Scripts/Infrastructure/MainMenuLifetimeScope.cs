using VContainer;
using VContainer.Unity;

// Composition root of MainMenu.unity, child of the project scope (ISaveGameService, ISceneFlow and the animal
// catalog come from there). Scene and view are built by Riff → Setup Main Menu.
public class MainMenuLifetimeScope : LifetimeScope
{
    protected override void Awake()
    {
        parentReference.Object = ProjectLifetimeScope.Ensure();
        base.Awake();
    }

    protected override void Configure(IContainerBuilder builder)
    {
        builder.Register<PCInputService>(Lifetime.Singleton).AsImplementedInterfaces();
        builder.RegisterComponentInHierarchy<MainMenuView>().As<IMainMenuView>().AsSelf();
        builder.RegisterEntryPoint<MainMenuController>();
    }
}
