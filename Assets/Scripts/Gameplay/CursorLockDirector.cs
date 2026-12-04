using System;
using UnityEngine;
using VContainer.Unity;

// The one place that sets the cursor in game: locked and hidden for mouse look while the player can move,
// free and visible as soon as the inventory, a dialog, the trade menu or the pause menu takes movement away
// (they all do through IInputService.SetMovementEnabled). The decor build mode locks movement but keeps the cursor
// locked: the mouse orbits its camera; only its picking state (Tab, clicking the item strip) frees it. The main menu
// frees it through Release.
public sealed class CursorLockDirector : ITickable, IDisposable
{
    private readonly IInputService _input;
    private readonly IDecorBuildMode _decorBuild;

    public CursorLockDirector(IInputService input, IDecorBuildMode decorBuild)
    {
        _input = input;
        _decorBuild = decorBuild;
    }

    public void Tick() => Apply(WantsLock(_input.IsMovementEnabled, _decorBuild, Application.isFocused));

    public static bool WantsLock(bool movementEnabled, IDecorBuildMode decorBuild, bool focused) =>
        focused && (movementEnabled || (decorBuild != null && decorBuild.IsOpen && !decorBuild.IsPicking));

    public void Dispose() => Release();

    public static void Release() => Apply(false);

    private static void Apply(bool locked)
    {
        CursorLockMode mode = locked ? CursorLockMode.Locked : CursorLockMode.None;
        if (Cursor.lockState != mode) Cursor.lockState = mode;
        if (Cursor.visible == locked) Cursor.visible = !locked;
    }
}
