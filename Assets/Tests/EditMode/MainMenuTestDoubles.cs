using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed class FakeMenuInput : IInputService
{
    public int Vertical;
    public int Horizontal;
    public int Rotate;
    public float Zoom;
    public bool Confirm;
    public bool Back;
    public bool Delete;
    public bool LettersAllowed;

    // Every value counts for exactly one Tick, like GetKeyDown.
    public void Clear()
    {
        Vertical = Horizontal = Rotate = 0;
        Zoom = 0f;
        Confirm = Back = Delete = false;
    }

    public int GetMenuVertical(bool allowLetters)
    {
        LettersAllowed = allowLetters;
        return Vertical;
    }

    public int GetMenuHorizontal() => Horizontal;
    public int GetMenuRotate(bool allowLetters) => allowLetters ? Rotate : 0;
    public float GetMenuZoom() => Zoom;
    public bool IsMenuConfirmTriggered() => Confirm;
    public bool IsMenuBackTriggered() => Back;
    public bool IsMenuDeleteTriggered() => Delete;

    public bool IsPickupTriggered() => false;
    public Ray GetPointerRay() => default;
    public bool IsMovementEnabled { get; private set; } = true;
    public void SetMovementEnabled(bool enabled) => IsMovementEnabled = enabled;
    public Vector2 GetMovementAxis() => Vector2.zero;
    public Vector2 GetLookDelta() => Vector2.zero;
    public float GetVerticalSwimAxis() => 0f;
    public float GetCameraZoom() => 0f;
    public bool IsInventoryToggleTriggered() => false;
    public bool IsInventoryTabNextTriggered() => false;
    public bool IsInventoryTabPreviousTriggered() => false;
    public bool IsInteractTriggered() => false;
    public bool IsMapTrashLayerToggleTriggered() => false;
    public bool IsMapZoneLayerToggleTriggered() => false;
    public bool IsMapWindowToggleTriggered() => false;
    public bool IsMapWindowCloseTriggered() => false;
    public bool IsDialogAdvanceTriggered() => false;
    public int GetDialogOptionNavigation() => 0;
    public bool IsDialogOptionConfirmed() => false;
    public int GetDialogOptionNumber() => -1;
    public bool IsDialogCancelTriggered() => false;
    public int GetTradeOfferNavigation() => 0;
    public bool IsTradeConfirmTriggered() => false;
    public bool IsTradeCloseTriggered() => false;
    public bool IsPauseTriggered() => false;
    public bool IsPauseCloseTriggered() => false;
    public bool IsPlaceTriggered() => false;
    public bool IsDecorModeToggleTriggered() => false;
    public int GetDecorSelectionNumber() => -1;
    public int GetDecorCycle() => 0;
    public float GetDecorRotateAxis() => 0f;
    public float GetDecorTiltAxis() => 0f;
    public float GetDecorScaleAxis() => 0f;
    public bool IsDecorAlignToggleTriggered() => false;
    public bool IsDecorTakeBackTriggered() => false;
    public bool IsPlanningViewToggleTriggered() => false;
}

internal sealed class FakeMenuView : IMainMenuView
{
    public event Action<int> OnItemHovered;
    public event Action<int> OnItemClicked;
    public event Action<int> OnSlotHovered;
    public event Action<int> OnSlotClicked;
    public event Action<int> OnSlotDeleteClicked;
    public event Action<int> OnRowHovered;
    public event Action<int> OnRowClicked;
    public event Action<int, int> OnRowStepClicked;
    public event Action<string> OnNameChanged;
    public event Action<bool> OnConfirmAnswered;
    public event Action OnBackClicked;
    public event Action OnStartClicked;
    public event Action<float> OnPreviewDragged;
    public event Action<float> OnPreviewScrolled;

    public bool IsTextInputFocused { get; set; }
    public MenuScreen Screen;
    public List<MenuItemLine> Items = new List<MenuItemLine>();
    public int SelectedItem = -1;
    public List<SaveSlotLine> Slots = new List<SaveSlotLine>();
    public int SelectedSlot = -1;
    public List<MenuRowLine> Rows = new List<MenuRowLine>();
    public int SelectedRow = -1;
    public string Confirm;
    public string Status = string.Empty;
    public PlayerAnimal PreviewAnimal;
    public PlayerLook PreviewLook;
    public float Rotation;
    public float Zoom;
    public int Transitions;
    public bool NameFocused;

    public void ShowScreen(MenuScreen screen) => Screen = screen;
    public void SetItems(IReadOnlyList<MenuItemLine> items) => Items = new List<MenuItemLine>(items);
    public void SelectItem(int index) => SelectedItem = index;
    public void SetSlots(IReadOnlyList<SaveSlotLine> slots) => Slots = new List<SaveSlotLine>(slots);
    public void SelectSlot(int index) => SelectedSlot = index;
    public void SetRows(IReadOnlyList<MenuRowLine> rows) => Rows = new List<MenuRowLine>(rows);
    public void SelectRow(int index) => SelectedRow = index;
    public void SetNameInput(string name) { }
    public void FocusNameInput(bool focused) => NameFocused = focused;
    public void ShowConfirm(string question) => Confirm = question;
    public void HideConfirm() => Confirm = null;
    public void SetStatus(string text) => Status = text ?? string.Empty;
    public void ShowPreview(PlayerAnimal animal, PlayerLook look)
    {
        PreviewAnimal = animal;
        PreviewLook = look;
    }
    public void RotatePreview(float degrees) => Rotation += degrees;
    public void ZoomPreview(float steps) => Zoom += steps;

    public void PlayTransition(Action whenDark)
    {
        Transitions++;
        whenDark?.Invoke();
    }

    public void ClickItem(int index) => OnItemClicked?.Invoke(index);
    public void HoverItem(int index) => OnItemHovered?.Invoke(index);
    public void ClickSlot(int index) => OnSlotClicked?.Invoke(index);
    public void ClickDelete(int index) => OnSlotDeleteClicked?.Invoke(index);
    public void ClickRow(int index) => OnRowClicked?.Invoke(index);
    public void StepRow(int index, int direction) => OnRowStepClicked?.Invoke(index, direction);
    public void TypeName(string name) => OnNameChanged?.Invoke(name);
    public void Answer(bool yes) => OnConfirmAnswered?.Invoke(yes);
    public void ClickBack() => OnBackClicked?.Invoke();
    public void ClickStart() => OnStartClicked?.Invoke();
    public void Drag(float degrees) => OnPreviewDragged?.Invoke(degrees);
    public void Hover(int row) => OnRowHovered?.Invoke(row);
    public void HoverSlot(int slot) => OnSlotHovered?.Invoke(slot);
    public void Scroll(float steps) => OnPreviewScrolled?.Invoke(steps);
}

internal sealed class FakeSceneFlow : ISceneFlow
{
    public int Started;
    public int Quits;
    public bool CanReturnToMainMenu => true;
    public void StartGame() => Started++;
    public void ReturnToMainMenu() { }
    public void Quit() => Quits++;
}

internal sealed class FakeSettings : ISettingsStore
{
    public float MasterVolume { get; set; } = 1f;
    public float MusicVolume { get; set; } = 0.8f;
    public bool Fullscreen { get; set; } = true;
    public float MouseSensitivity { get; set; } = 1f;
    public bool InvertY { get; set; }
    public int Saves;
    public void Save() => Saves++;
}
