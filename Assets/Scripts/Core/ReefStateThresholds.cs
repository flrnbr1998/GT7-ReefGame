// Single source for the wellness scores at which the reef changes state.
public static class ReefStateThresholds
{
    public const float Recovering = 1.2f;
    public const float Restored   = 1.6f;
    public const float TurtleReturn = 1.4f;

    public static ReefState FromScore(float score) =>
        score >= Restored   ? ReefState.Restored
      : score >= Recovering ? ReefState.Recovering
      : ReefState.Degraded;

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
}
