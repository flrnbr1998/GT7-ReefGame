using System;
using UnityEngine;
using VContainer.Unity;

// Escape while swimming freely opens the pause menu: Weiterspielen / Speichern / mouse sensitivity / invert Y /
// Hauptmenü / Beenden.
// Dialogs, the trade menu and the inventory lock movement, so their own Escape keeps working there.
public class PauseMenuController : ITickable, IDisposable
{
    private readonly IInputService _input;
    private readonly SaveGameDirector _saving;
    private readonly ISceneFlow _flow;
    private readonly IHUDService _hud;
    private readonly IDialogService _dialogs;
    private readonly IReefTradeService _trade;
    private readonly ISettingsStore _settings;
    private PauseMenuView _view;
    private float _timeScaleBefore = 1f;
    private int _openedFrame = -1;

    public bool IsOpen { get; private set; }

    public PauseMenuController(IInputService input, SaveGameDirector saving, ISceneFlow flow, IHUDService hud,
                               IDialogService dialogs, IReefTradeService trade, ISettingsStore settings)
    {
        _settings = settings;
        _input = input;
        _saving = saving;
        _flow = flow;
        _hud = hud;
        _dialogs = dialogs;
        _trade = trade;
    }

    public void Tick()
    {
        if (!IsOpen)
        {
            if (_input.IsPauseTriggered() && !_hud.IsVisible && !_hud.HoldsEscape && !_dialogs.IsActive && !_trade.IsOpen) Open();
            return;
        }
        if (Time.frameCount != _openedFrame && _input.IsPauseCloseTriggered()) Resume();
    }

    public void Dispose()
    {
        if (IsOpen) Time.timeScale = _timeScaleBefore;
        if (_view != null) UnityEngine.Object.Destroy(_view.gameObject);
    }

    private void Open()
    {
        if (_view == null) _view = PauseMenuView.Create(Resume, Save, CycleSensitivity, ToggleInvertY, ToMainMenu, Quit);
        IsOpen = true;
        _openedFrame = Time.frameCount;
        _timeScaleBefore = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        _input.SetMovementEnabled(false);
        _view.Show(_flow.CanReturnToMainMenu);
        RefreshMouseSettings();
    }

    private void CycleSensitivity()
    {
        _settings.MouseSensitivity = MouseSensitivity.Cycle(_settings.MouseSensitivity);
        _settings.Save();
        RefreshMouseSettings();
    }

    private void ToggleInvertY()
    {
        _settings.InvertY = !_settings.InvertY;
        _settings.Save();
        RefreshMouseSettings();
    }

    private void RefreshMouseSettings() =>
        _view.SetMouseSettings("Maus: " + MouseSensitivity.Format(_settings.MouseSensitivity),
            "Maus Y invertieren: " + (_settings.InvertY ? "An" : "Aus"));

    private void Resume()
    {
        if (!IsOpen) return;
        IsOpen = false;
        Time.timeScale = _timeScaleBefore;
        _input.SetMovementEnabled(true);
        _view.Hide();
    }

    private void Save()
    {
        bool saved = _saving.SaveNow();
        _view.SetStatus(saved ? "Gespeichert." : "Speichern fehlgeschlagen.");
    }

    private void ToMainMenu()
    {
        _saving.SaveNow();
        Resume();
        _flow.ReturnToMainMenu();
    }

    private void Quit()
    {
        _saving.SaveNow();
        _flow.Quit();
    }
}
