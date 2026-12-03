using UnityEngine;

public class PCInputService : IInputService
{
    public bool IsMovementEnabled { get; private set; } = true;

    public void SetMovementEnabled(bool enabled) => IsMovementEnabled = enabled;

    // Pickup is gated with movement so clicks on an open panel never reach trash behind it.
    public bool IsPickupTriggered() => IsMovementEnabled && Input.GetMouseButtonDown(0);

    public Ray GetPointerRay()
    {
        Camera cam = PS_TiltFive.Core.CameraHelper.Main;
        if (cam == null) return default;
        return cam.ScreenPointToRay(Input.mousePosition);
    }

    public Vector2 GetMovementAxis() =>
        IsMovementEnabled
            ? new Vector2(Input.GetAxis("Horizontal"), Input.GetAxis("Vertical"))
            : Vector2.zero;

    public bool IsInventoryToggleTriggered() =>
        Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.I);

    public bool IsInventoryTabNextTriggered() => Input.GetKeyDown(KeyCode.E);

    public bool IsInventoryTabPreviousTriggered() => Input.GetKeyDown(KeyCode.Q);

    public bool IsInteractTriggered() => IsMovementEnabled && Input.GetKeyDown(KeyCode.E);

    public bool IsMapTrashLayerToggleTriggered() => Input.GetKeyDown(KeyCode.M);

    public bool IsMapZoneLayerToggleTriggered() => Input.GetKeyDown(KeyCode.Z);

    public bool IsMapWindowToggleTriggered() => Input.GetKeyDown(KeyCode.V);

    public bool IsMapWindowCloseTriggered() => Input.GetKeyDown(KeyCode.Escape);

    // Mouse clicks on options go through uGUI events; here the left click only advances lines without options.
    public bool IsDialogAdvanceTriggered() =>
        Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) ||
        Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Return);

    public int GetDialogOptionNavigation()
    {
        if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) return -1;
        if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) return 1;
        float wheel = Input.mouseScrollDelta.y;
        if (wheel > 0.01f) return -1;
        if (wheel < -0.01f) return 1;
        return 0;
    }

    public bool IsDialogOptionConfirmed() =>
        Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.E) ||
        Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);

    public int GetDialogOptionNumber()
    {
        for (int i = 0; i < 9; i++)
            if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) return i;
        return -1;
    }

    public bool IsDialogCancelTriggered() => Input.GetKeyDown(KeyCode.Escape);

    public int GetTradeOfferNavigation()
    {
        if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) return -1;
        if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow)) return 1;
        return 0;
    }

    // Not E: the E that opened the menu must not also trade.
    public bool IsTradeConfirmTriggered() =>
        Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);

    public bool IsTradeCloseTriggered() =>
        Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.I);

    public bool IsPauseTriggered() => IsMovementEnabled && Input.GetKeyDown(KeyCode.Escape);

    public bool IsPauseCloseTriggered() => Input.GetKeyDown(KeyCode.Escape);

    public int GetMenuVertical(bool allowLetters)
    {
        if (Input.GetKeyDown(KeyCode.UpArrow) || (allowLetters && Input.GetKeyDown(KeyCode.W))) return -1;
        if (Input.GetKeyDown(KeyCode.DownArrow) || (allowLetters && Input.GetKeyDown(KeyCode.S))) return 1;
        return 0;
    }

    public int GetMenuHorizontal()
    {
        if (Input.GetKeyDown(KeyCode.LeftArrow)) return -1;
        if (Input.GetKeyDown(KeyCode.RightArrow)) return 1;
        return 0;
    }

    // Held, not pressed: the preview turns while the key is down.
    public int GetMenuRotate(bool allowLetters)
    {
        if (!allowLetters) return 0;
        return (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0);
    }

    public float GetMenuZoom() => Input.mouseScrollDelta.y;

    public bool IsMenuConfirmTriggered() => Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);

    public bool IsMenuBackTriggered() => Input.GetKeyDown(KeyCode.Escape);

    public bool IsMenuDeleteTriggered() => Input.GetKeyDown(KeyCode.Delete) || Input.GetKeyDown(KeyCode.X);
}
