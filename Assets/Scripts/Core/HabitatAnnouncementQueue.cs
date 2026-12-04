using System.Collections.Generic;

// Throttles the habitat notifications (pure, ticked by HabitatAnnouncer). The HUD shows one notification at a time
// and a new one replaces the old, so messages are spaced; move-ins queue up (a few at most, the oldest is dropped),
// move-outs are quiet: at most one per VacateInterval, the rest is dropped.
public sealed class HabitatAnnouncementQueue
{
    public const float DefaultSpacing = 4f;
    public const float DefaultVacateInterval = 20f;
    public const int MaxQueued = 3;

    private readonly Queue<string> _queue = new Queue<string>();
    private readonly float _spacing;
    private readonly float _vacateInterval;
    private float _time;
    private float _nextShow;
    private float _nextVacate;

    public int Count => _queue.Count;

    public HabitatAnnouncementQueue(float spacing = DefaultSpacing, float vacateInterval = DefaultVacateInterval)
    {
        _spacing = spacing < 0f ? 0f : spacing;
        _vacateInterval = vacateInterval < 0f ? 0f : vacateInterval;
    }

    public void MovedIn(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        while (_queue.Count >= MaxQueued) _queue.Dequeue();
        _queue.Enqueue(text);
    }

    // False when dropped (another move-out was announced less than VacateInterval ago).
    public bool Vacated(string text)
    {
        if (string.IsNullOrEmpty(text) || _time < _nextVacate) return false;
        _nextVacate = _time + _vacateInterval;
        if (_queue.Count >= MaxQueued) return false;
        _queue.Enqueue(text);
        return true;
    }

    // The next message to show, or null while spacing or nothing is queued.
    public string Tick(float deltaTime)
    {
        if (deltaTime > 0f) _time += deltaTime;
        if (_queue.Count == 0 || _time < _nextShow) return null;
        _nextShow = _time + _spacing;
        return _queue.Dequeue();
    }
}
