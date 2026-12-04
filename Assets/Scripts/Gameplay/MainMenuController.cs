using System;
using UnityEngine;
using VContainer.Unity;

// Entry point of MainMenu.unity: builds the presenter once the view is there and ticks it on unscaled time.
public class MainMenuController : IStartable, ITickable, IDisposable
{
    private readonly IMainMenuView _view;
    private readonly IInputService _input;
    private readonly ISaveGameService _saves;
    private readonly ISceneFlow _flow;
    private readonly ISettingsStore _settings;
    private MainMenuPresenter _presenter;

    public MainMenuController(IMainMenuView view, IInputService input, ISaveGameService saves, ISceneFlow flow,
                              ISettingsStore settings)
    {
        _view = view;
        _input = input;
        _saves = saves;
        _flow = flow;
        _settings = settings;
    }

    public void Start()
    {
        // The game locks the cursor for mouse look; the menu always needs it.
        CursorLockDirector.Release();
        // Coming back from the game: the pause menu left the game paused only until the scene switch.
        Time.timeScale = 1f;
        _input.SetMovementEnabled(false);
        _presenter = new MainMenuPresenter(_view, _input, _saves, _flow, _settings);
    }

    public void Tick() => _presenter?.Tick(Time.unscaledDeltaTime);

    public void Dispose() => _presenter?.Dispose();
}
