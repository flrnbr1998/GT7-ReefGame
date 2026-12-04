using System;

public interface IHUDService
{
    bool IsVisible { get; }
    // The pop-out map window keeps Escape while it is open and in the frame Escape closed it.
    bool HoldsEscape { get; }
    event Action<bool> OnVisibilityChanged;

    void Toggle();
    // Shown as Info. A line break in the message splits a headline from a detail line.
    void ShowNotification(string message);
    void ShowNotification(string message, NotificationKind kind);
    // Small, unobtrusive "saved" hint in a corner; does not replace a running notification.
    void ShowSavedHint();
}
