using UnityEngine;

public interface IInputService
{
    bool IsPickupTriggered();
    // Through the crosshair (screen centre) while the cursor is locked, else through the mouse pointer.
    Ray GetPointerRay();

    bool IsMovementEnabled { get; }
    void SetMovementEnabled(bool enabled);
    // x = sideways (A/D), y = forward/back (W/S); zero while movement is disabled.
    Vector2 GetMovementAxis();
    // Mouse look in degrees this frame (x = right, y = up), sensitivity and invert-Y applied. Zero while movement
    // is disabled or the cursor is free.
    Vector2 GetLookDelta();
    // Space = +1 (up), Ctrl / C = -1 (down); zero while movement is disabled.
    float GetVerticalSwimAxis();
    // Mouse wheel steps for the follow camera's zoom (positive = towards the screen); zero while movement is disabled.
    float GetCameraZoom();

    // Right click: plant the selected coral (ring open); gated with movement.
    bool IsPlaceTriggered();

    // Decor build mode. The mode locks movement, so none of these are gated with it; the mode's controller reads
    // them, the rest only while the mode is open.
    // B: open (only taken while movement is free, DecorBuildState decides) / close.
    bool IsDecorBuildToggleTriggered();
    // All keys of the open mode (DecorBuildInput); mouse look and zoom only while the cursor is locked (Shift +
    // wheel steps the piece instead of zooming).
    DecorBuildInput GetDecorBuildInput();

    // H: planning view (radius rings around corals, trash marked for its coral) on/off; gated with movement.
    bool IsPlanningViewToggleTriggered();

    bool IsInventoryToggleTriggered();
    bool IsInventoryTabNextTriggered();
    bool IsInventoryTabPreviousTriggered();

    // Talking to an NPC; gated with movement so the same key can switch tabs while the inventory is open.
    bool IsInteractTriggered();
    bool IsMapTrashLayerToggleTriggered();
    bool IsMapZoneLayerToggleTriggered();
    // L on the map: decor habitats layer on/off.
    bool IsMapHabitatLayerToggleTriggered();
    // V on the map tab of the open inventory: opens / closes the pop-out map window.
    bool IsMapWindowToggleTriggered();
    // Escape while the pop-out map window is open.
    bool IsMapWindowCloseTriggered();

    // Dialog input is read only by the dialog presenter, which runs while movement is disabled.
    bool IsDialogAdvanceTriggered();
    // -1 = up / previous, +1 = down / next, 0 = none.
    int GetDialogOptionNavigation();
    bool IsDialogOptionConfirmed();
    // 0-based index for the number keys 1–9, -1 when none was pressed.
    int GetDialogOptionNumber();
    bool IsDialogCancelTriggered();

    // Trade menu input, read only by the trade presenter while movement is disabled.
    // -1 = up / previous, +1 = down / next, 0 = none.
    int GetTradeOfferNavigation();
    bool IsTradeConfirmTriggered();
    bool IsTradeCloseTriggered();

    // Escape opens the pause menu only while movement is free; dialogs and the trade menu keep their own Escape.
    bool IsPauseTriggered();
    // Escape (or the same key again) while the pause menu is open.
    bool IsPauseCloseTriggered();

    // Main menu, read only by MainMenuPresenter. While a text field has focus the letter keys belong to it,
    // so only the arrow keys navigate then.
    // -1 = up, +1 = down, 0 = none.
    int GetMenuVertical(bool allowLetters);
    // Arrow keys: change the value of the selected row. -1 = left, +1 = right.
    int GetMenuHorizontal();
    // A / D: turn the character preview. -1 = left, +1 = right.
    int GetMenuRotate(bool allowLetters);
    // Mouse wheel steps, positive = towards the screen.
    float GetMenuZoom();
    bool IsMenuConfirmTriggered();
    bool IsMenuBackTriggered();
    bool IsMenuDeleteTriggered();
}
