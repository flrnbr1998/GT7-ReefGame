// Ticked by SaveGameDirector with unscaled time while the game is not paused.
public class PlayTimeService : IPlayTimeService, ISaveContributor
{
    public double PlayTimeSeconds { get; private set; }

    public void Advance(float deltaTime)
    {
        if (deltaTime > 0f) PlayTimeSeconds += deltaTime;
    }

    public void Capture(SaveGameData data) => data.player.playTimeSeconds = PlayTimeSeconds;

    public void Restore(SaveGameData data) => PlayTimeSeconds = System.Math.Max(0, data.player.playTimeSeconds);
}
