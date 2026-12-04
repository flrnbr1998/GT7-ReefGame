using System;
using System.Collections.Generic;

// Queue and timing of the notification toast: one at a time, at most MaxWaiting more behind it, identical
// messages merged. While blocked (dialog, trade menu) the running notification pauses hidden and starts again
// afterwards, nothing is dropped — unlike the zone banner, a notification carries news the player should not miss.
public sealed class NotificationPresenter
{
    public const int MaxWaiting = 3;

    private readonly INotificationView _view;
    private readonly NotificationTiming _timing;
    private readonly List<NotificationLine> _waiting = new List<NotificationLine>();

    private bool _showing;
    private NotificationLine _current;
    private float _elapsed;
    private float _holdEnd;
    private bool _wasBlocked;
    private float _savedRemaining;

    public NotificationPresenter(INotificationView view, NotificationTiming timing = null)
    {
        _view = view;
        _timing = timing ?? new NotificationTiming();
        _view.SetVisual(0f, 0f);
        _view.SetSavedAlpha(0f);
    }

    public bool IsShowing => _showing;
    public int WaitingCount => _waiting.Count;
    public NotificationLine Current => _current;

    public void Enqueue(string message, NotificationKind kind)
    {
        NotificationLine line = NotificationLine.From(message, kind);
        if (line.IsEmpty) return;

        if (_showing && _current.Equals(line))
        {
            // Same news again: keep it on screen for another full hold instead of showing it twice.
            _elapsed = Math.Min(_elapsed, _timing.fadeInSeconds);
            _holdEnd = _timing.fadeInSeconds + HoldFor(line);
            return;
        }
        if (_waiting.Contains(line)) return;

        if (_waiting.Count >= MaxWaiting) _waiting.RemoveAt(0);
        _waiting.Add(line);
    }

    public void ShowSaved() => _savedRemaining = Math.Max(0.01f, _timing.savedHintSeconds);

    // Unscaled delta: notifications also run while the game is paused.
    public void Tick(float deltaTime, bool blocked)
    {
        TickSaved(deltaTime);

        if (blocked)
        {
            if (_showing && !_wasBlocked) _view.SetVisual(0f, 0f);
            _wasBlocked = true;
            return;
        }
        if (_wasBlocked)
        {
            _wasBlocked = false;
            _elapsed = 0f;
        }

        if (!_showing && !StartNext()) return;

        _elapsed += deltaTime;
        // Someone is waiting: the running one only gets its minimum hold.
        if (_waiting.Count > 0)
            _holdEnd = Math.Min(_holdEnd, Math.Max(_elapsed, _timing.fadeInSeconds + _timing.minHoldSeconds));

        if (_elapsed >= _holdEnd + _timing.fadeOutSeconds)
        {
            _showing = false;
            _view.SetVisual(0f, 0f);
            if (StartNext()) Apply();
            return;
        }
        Apply();
    }

    private bool StartNext()
    {
        if (_waiting.Count == 0) return false;
        _current = _waiting[0];
        _waiting.RemoveAt(0);
        _showing = true;
        _elapsed = 0f;
        _holdEnd = _timing.fadeInSeconds + HoldFor(_current);
        _view.Present(_current);
        return true;
    }

    private float HoldFor(NotificationLine line) => _timing.HoldFor(line.Length);

    private void Apply()
    {
        float fadeIn = Math.Max(0.0001f, _timing.fadeInSeconds);
        float fadeOut = Math.Max(0.0001f, _timing.fadeOutSeconds);
        float alpha;
        float slide = 1f;
        if (_elapsed < fadeIn)
        {
            alpha = _elapsed / fadeIn;
            slide = 1f - (1f - alpha) * (1f - alpha);
        }
        else if (_elapsed < _holdEnd) alpha = 1f;
        else alpha = Math.Max(0f, 1f - (_elapsed - _holdEnd) / fadeOut);
        _view.SetVisual(alpha, slide);
    }

    private void TickSaved(float deltaTime)
    {
        if (_savedRemaining <= 0f) return;
        _savedRemaining = Math.Max(0f, _savedRemaining - deltaTime);
        const float edge = 0.25f;
        _view.SetSavedAlpha(Math.Min(1f, _savedRemaining / edge));
    }
}
