// Counts play time towards the next autosave. Time only runs while saving is allowed (not paused, not in a
// dialog); when it is due but blocked, the save happens as soon as it is allowed again.
public sealed class AutosaveTimer
{
    private readonly float _interval;
    private float _elapsed;

    public AutosaveTimer(float intervalSeconds)
    {
        _interval = intervalSeconds;
    }

    public bool Enabled => _interval > 0f;
    public float Elapsed => _elapsed;

    // True once per interval.
    public bool Tick(float deltaTime, bool canSave)
    {
        if (!Enabled) return false;
        if (deltaTime > 0f) _elapsed += deltaTime;
        if (_elapsed < _interval || !canSave) return false;
        _elapsed = 0f;
        return true;
    }

    // Any save (manual, quest completion) restarts the interval.
    public void Reset() => _elapsed = 0f;
}
