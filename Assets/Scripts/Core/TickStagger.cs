// Spreads periodic per-object checks (trash ground check, trash locator LOD) over one interval, so a burst of
// spawned objects is not checked in the same frame.
public static class TickStagger
{
    // Delay in [0, interval) for the first check, stable for one seed (e.g. GetInstanceID()).
    public static float FirstDelay(int seed, float interval)
    {
        if (interval <= 0f) return 0f;
        uint hash = unchecked((uint)seed * 2654435761u);
        return (hash % 1000u) / 1000f * interval;
    }
}
