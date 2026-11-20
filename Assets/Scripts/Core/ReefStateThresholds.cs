// Single source for the wellness scores at which the reef changes state and the animals return.
public static class ReefStateThresholds
{
    public const float Recovering = 1.2f;
    public const float Restored   = 1.6f;
    public const float TurtleReturn = 1.4f;

    // Going up switches at the threshold, going down only this far below it, so a score that hovers at a
    // threshold does not flip the state (and spawn/despawn animals) every frame.
    public const float Hysteresis = 0.05f;

    public static ReefState FromScore(float score) =>
        score >= Restored   ? ReefState.Restored
      : score >= Recovering ? ReefState.Recovering
      : ReefState.Degraded;

    // State after a score change, starting from the current one: rising uses the plain thresholds, falling
    // needs to drop Hysteresis below the threshold of the current state.
    public static ReefState FromScore(float score, ReefState current)
    {
        ReefState plain = FromScore(score);
        if (plain >= current) return plain;
        return FromScore(score + Hysteresis) < current ? FromScore(score + Hysteresis) : current;
    }

    // Score range [from, to) that belongs to a state; Restored is open-ended up to the wellness maximum of 2.
    public static (float from, float to) Range(ReefState state) => state switch
    {
        ReefState.Restored   => (Restored, 2f),
        ReefState.Recovering => (Recovering, Restored),
        _                    => (0f, Recovering),
    };

    // The shark lives in the scene from the start and is never spawned by score.
    public static float AnimalReturn(AnimalType type) => type switch
    {
        AnimalType.Crab     => Recovering,
        AnimalType.Turtle   => TurtleReturn,
        AnimalType.MantaRay => Restored,
        _                   => float.PositiveInfinity,
    };

    public static bool IsAnimalReturned(AnimalType type, float score, bool wasReturned) =>
        wasReturned ? score >= AnimalReturn(type) - Hysteresis : score >= AnimalReturn(type);
}
