using VContainer;
using VContainer.Unity;

// Composition root of MainMenu.unity, child of the project scope (ISaveGameService, ISceneFlow, the animal
// catalog come from there). The menu UI itself is built by prompt 04 and registered here.
public class MainMenuLifetimeScope : LifetimeScope
{
    protected override void Awake()
    {
        parentReference.Object = ProjectLifetimeScope.Ensure();
        base.Awake();
    }

    protected override void Configure(IContainerBuilder builder)
    {
    }
}
