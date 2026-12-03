using System;
using UnityEngine;
using VContainer.Unity;

// The one place that sets the cursor in game: locked and hidden for mouse look while the player can move,
// free and visible as soon as the inventory, a dialog, the trade menu or the pause menu takes movement away
// (they all do through IInputService.SetMovementEnabled). The main menu frees it through Release.
public sealed class CursorLockDirector : ITickable, IDisposable
{
    private readonly IInputService _input;

    public CursorLockDirector(IInputService input)
    {
        _input = input;
    }

    public void Tick() => Apply(_input.IsMovementEnabled && Application.isFocused);

    public void Dispose() => Release();

    public static void Release() => Apply(false);

    private static void Apply(bool locked)
    {
        CursorLockMode mode = locked ? CursorLockMode.Locked : CursorLockMode.None;
        if (Cursor.lockState != mode) Cursor.lockState = mode;
        if (Cursor.visible == locked) Cursor.visible = !locked;
    }
}
