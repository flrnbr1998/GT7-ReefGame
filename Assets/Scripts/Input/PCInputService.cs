using UnityEngine;

public class PCInputService : IInputService
{
    // Degrees per unit of the "Mouse X/Y" axes (InputManager sensitivity 0.1 → 0.25° per pixel at sensitivity 1).
    private const float LookDegreesPerUnit = 2.5f;

    private readonly ISettingsStore _settings;

    public PCInputService(ISettingsStore settings)
    {
        _settings = settings;
    }

    public bool IsMovementEnabled { get; private set; } = true;

    public void SetMovementEnabled(bool enabled) => IsMovementEnabled = enabled;

    // Pickup is gated with movement so clicks on an open panel never reach trash behind it.
    public bool IsPickupTriggered() => IsMovementEnabled && Input.GetMouseButtonDown(0);

    // The one place that decides where clicks aim: the crosshair while mouse look holds the cursor.
    public Ray GetPointerRay()
    {
        Camera cam = PS_TiltFive.Core.CameraHelper.Main;
        if (cam == null) return default;
        Vector3 screenPoint = Cursor.lockState == CursorLockMode.Locked
            ? new Vector3(cam.pixelWidth * 0.5f, cam.pixelHeight * 0.5f, 0f)
            : Input.mousePosition;
        return cam.ScreenPointToRay(screenPoint);
    }

    public Vector2 GetLookDelta()
    {
        if (!IsMovementEnabled || Cursor.lockState != CursorLockMode.Locked) return Vector2.zero;
        float sensitivity = _settings != null ? Mathf.Max(0.05f, _settings.MouseSensitivity) : 1f;
        var delta = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * (LookDegreesPerUnit * sensitivity);
        if (_settings != null && _settings.InvertY) delta.y = -delta.y;
        return delta;
    }

    public float GetVerticalSwimAxis()
    {
        if (!IsMovementEnabled) return 0f;
        bool up = Input.GetKey(KeyCode.Space);
        bool down = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.C);
        return (up ? 1f : 0f) - (down ? 1f : 0f);
    }

    public float GetCameraZoom() => IsMovementEnabled ? Input.mouseScrollDelta.y : 0f;

    public Vector2 GetMovementAxis() =>
        IsMovementEnabled
            ? new Vector2(Input.GetAxis("Horizontal"), Input.GetAxis("Vertical"))
            : Vector2.zero;

    public bool IsPlaceTriggered() => IsMovementEnabled && Input.GetMouseButtonDown(1);

    public bool IsDecorModeToggleTriggered() => IsMovementEnabled && Input.GetKeyDown(KeyCode.B);

    public int GetDecorSelectionNumber() => IsMovementEnabled ? GetDialogOptionNumber() : -1;

    public int GetDecorCycle()
    {
        if (!IsMovementEnabled || !Input.GetKeyDown(KeyCode.G)) return 0;
        return Shift ? -1 : 1;
    }

    public float GetDecorRotateAxis() => HeldWithShift(KeyCode.R);

    public float GetDecorTiltAxis() => HeldWithShift(KeyCode.T);

    public float GetDecorScaleAxis()
    {
        if (!IsMovementEnabled) return 0f;
        bool bigger = Input.GetKey(KeyCode.Plus) || Input.GetKey(KeyCode.Equals) || Input.GetKey(KeyCode.KeypadPlus);
        bool smaller = Input.GetKey(KeyCode.Minus) || Input.GetKey(KeyCode.KeypadMinus);
        return (bigger ? 1f : 0f) - (smaller ? 1f : 0f);
    }

    public bool IsDecorAlignToggleTriggered() => IsMovementEnabled && Input.GetKeyDown(KeyCode.N);

    public bool IsDecorTakeBackTriggered() => IsMovementEnabled && Input.GetKeyDown(KeyCode.F);

    public bool IsPlanningViewToggleTriggered() => IsMovementEnabled && Input.GetKeyDown(KeyCode.H);

    private static bool Shift => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

    private float HeldWithShift(KeyCode key)
    {
        if (!IsMovementEnabled || !Input.GetKey(key)) return 0f;
        return Shift ? -1f : 1f;
    }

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
