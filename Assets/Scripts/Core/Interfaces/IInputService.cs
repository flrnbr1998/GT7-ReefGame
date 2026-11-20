using UnityEngine;

public interface IInputService
{
    bool IsPickupTriggered();
    Ray GetPointerRay();

    bool IsMovementEnabled { get; }
    void SetMovementEnabled(bool enabled);
    Vector2 GetMovementAxis();

    bool IsInventoryToggleTriggered();
    bool IsInventoryTabNextTriggered();
    bool IsInventoryTabPreviousTriggered();

    // Talking to an NPC; gated with movement so the same key can switch tabs while the inventory is open.
    bool IsInteractTriggered();
    bool IsMapTrashLayerToggleTriggered();
    bool IsMapZoneLayerToggleTriggered();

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
}
