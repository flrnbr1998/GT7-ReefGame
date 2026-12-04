using System;
using System.Collections.Generic;

// Passive view of the main menu (title list, load list, settings, character creation, confirm box, preview).
// Mouse input arrives as events; keyboard input is read by the presenter through IInputService.
public interface IMainMenuView
{
    event Action<int> OnItemHovered;
    event Action<int> OnItemClicked;
    event Action<int> OnSlotHovered;
    event Action<int> OnSlotClicked;
    event Action<int> OnSlotDeleteClicked;
    event Action<int> OnRowHovered;
    event Action<int> OnRowClicked;
    event Action<int, int> OnRowStepClicked;   // (row, direction)
    event Action<string> OnNameChanged;
    event Action<bool> OnConfirmAnswered;
    event Action OnBackClicked;
    event Action OnStartClicked;               // "Ins Riff"
    event Action<float> OnPreviewDragged;      // degrees
    event Action<float> OnPreviewScrolled;     // zoom steps, positive = closer

    bool IsTextInputFocused { get; }

    void ShowScreen(MenuScreen screen);
    void SetItems(IReadOnlyList<MenuItemLine> items);
    void SelectItem(int index);
    void SetSlots(IReadOnlyList<SaveSlotLine> slots);
    void SelectSlot(int index);
    void SetRows(IReadOnlyList<MenuRowLine> rows);
    void SelectRow(int index);
    void SetNameInput(string name);
    void FocusNameInput(bool focused);
    void ShowConfirm(string question);
    void HideConfirm();
    void SetStatus(string text);

    void ShowPreview(PlayerAnimal animal, PlayerLook look);
    void RotatePreview(float degrees);
    void ZoomPreview(float steps);

    // Fade to black (with bubbles), then call whenDark; unscaled time.
    void PlayTransition(Action whenDark);
}
