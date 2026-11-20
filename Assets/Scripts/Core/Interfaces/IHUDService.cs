using System;

public interface IHUDService
{
    bool IsVisible { get; }
    event Action<bool> OnVisibilityChanged;

    void Toggle();
    void ShowNotification(string message);
    // Small, unobtrusive "saved" hint in a corner; does not replace a running notification.
    void ShowSavedHint();
}
