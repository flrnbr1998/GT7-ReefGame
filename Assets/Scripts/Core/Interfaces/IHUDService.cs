using System;

public interface IHUDService
{
    bool IsVisible { get; }
    event Action<bool> OnVisibilityChanged;

    void Toggle();
    void ShowNotification(string message);

    void ShowEndScreen(bool won, float sessionTime, int animalsReturned);
    void HideEndScreen();
}
