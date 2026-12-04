// Passive view of the notification toast (card under the compass bar) and the small "saved" hint.
public interface INotificationView
{
    void Present(NotificationLine line);
    // alpha 0..1; slide 0 = just arrived above its place, 1 = in place.
    void SetVisual(float alpha, float slide);
    void SetSavedAlpha(float alpha);
}
