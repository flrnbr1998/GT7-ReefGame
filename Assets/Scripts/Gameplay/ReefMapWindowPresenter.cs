using System;
using UnityEngine;

// Wires the pop-out map window: reads its keys, asks ReefMapWindowState what they mean, and points the one
// ReefMapPresenter at whichever map is on screen (inventory page or window). Split out of HUDController, which
// only learns what is left of the frame's keys for the inventory.
public sealed class ReefMapWindowPresenter : IDisposable
{
    private readonly ReefMapWindow _window;
    private readonly ReefMapPanel _inventoryMap;
    private readonly ReefMapPresenter _map;
    private readonly IInputService _input;
    private readonly Func<bool> _inventoryVisible;
    private readonly Func<bool> _mapTabShown;
    private readonly ReefMapWindowState _state = new ReefMapWindowState();
    private int _shownVersion = -1;

    public bool IsOpen => _state.IsOpen;
    public bool HoldsEscape => _state.HoldsEscape(Time.frameCount);

    // Raised when the window opens or closes, so the caller can re-evaluate which pages are on screen.
    public event Action OnOpenChanged;

    public ReefMapWindowPresenter(ReefMapWindow window, ReefMapPanel inventoryMap, ReefMapPresenter map, IInputService input,
                                  Func<bool> inventoryVisible, Func<bool> mapTabShown)
    {
        _window = window;
        _inventoryMap = inventoryMap;
        _map = map;
        _input = input;
        _inventoryVisible = inventoryVisible;
        _mapTabShown = mapTabShown;

        _window.OnCloseRequested += HandleCloseRequested;
        _window.OnSidebarTabClicked += HandleSidebarTabClicked;
        if (_inventoryMap != null) _inventoryMap.OnPopOutRequested += HandlePopOutRequested;

        _window.SetOpen(false);
        Apply();
    }

    public void Dispose()
    {
        _window.OnCloseRequested -= HandleCloseRequested;
        _window.OnSidebarTabClicked -= HandleSidebarTabClicked;
        if (_inventoryMap != null) _inventoryMap.OnPopOutRequested -= HandlePopOutRequested;
    }

    public ReefMapWindowStep Tick(bool inventoryToggle)
    {
        var input = new ReefMapWindowInput(
            toggle: _input.IsMapWindowToggleTriggered(),
            close: _input.IsMapWindowCloseTriggered(),
            inventoryToggle: inventoryToggle,
            tabNext: _input.IsInventoryTabNextTriggered(),
            tabPrevious: _input.IsInventoryTabPreviousTriggered());
        ReefMapWindowStep step = _state.Tick(Time.frameCount, _inventoryVisible(), _mapTabShown(), input);
        Apply();
        return step;
    }

    // The inventory closed by another path (footer ×, Tab handled elsewhere): the window goes with it.
    public void Close()
    {
        if (_state.Close(Time.frameCount)) Apply();
    }

    private void HandlePopOutRequested()
    {
        if (_state.TryOpen(Time.frameCount, _inventoryVisible(), _mapTabShown())) Apply();
    }

    private void HandleCloseRequested() => Close();

    private void HandleSidebarTabClicked(MapSidebarTab tab)
    {
        _state.ShowSidebarTab(tab);
        Apply();
    }

    private void Apply()
    {
        if (_state.Version == _shownVersion) return;
        bool openChanged = _shownVersion < 0 || _window.IsOpen != _state.IsOpen;
        _shownVersion = _state.Version;

        _window.ShowSidebarTab(_state.SidebarTab);
        if (!openChanged) return;

        _window.SetOpen(_state.IsOpen);
        _map.SetActiveView(_state.IsOpen && _window.Map != null ? _window.Map : _inventoryMap);
        OnOpenChanged?.Invoke();
    }
}
