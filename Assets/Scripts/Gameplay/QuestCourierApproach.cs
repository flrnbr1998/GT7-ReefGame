public enum CourierApproachState { Idle, WaitingForRange, Approaching, GaveUp }

// When a courier animal swims to the player with an offer and when it gives up. Pure, so the timing is tested
// together with AnimalSteering. The give-up clock pauses while the player is busy (dialog, inventory, trade menu).
public sealed class QuestCourierApproach
{
    private readonly float _startRange;
    private readonly float _giveUpSeconds;
    private readonly float _giveUpDistance;
    private float _elapsed;

    public QuestCourierApproach(float startRange, float giveUpSeconds, float giveUpDistance)
    {
        _startRange = startRange;
        _giveUpSeconds = giveUpSeconds;
        _giveUpDistance = giveUpDistance;
    }

    public static QuestCourierApproach From(QuestCourierConfig config) =>
        new QuestCourierApproach(config.approachStartRange, config.giveUpSeconds, config.giveUpDistance);

    public CourierApproachState State { get; private set; } = CourierApproachState.Idle;
    public float Elapsed => _elapsed;

    // A new offer: approach as soon as the player is within the start range.
    public void Begin()
    {
        State = CourierApproachState.WaitingForRange;
        _elapsed = 0f;
    }

    // Spoken to, offer gone or courier released.
    public void Stop() => State = CourierApproachState.Idle;

    // distance: flat metres to the player. Returns whether the animal should swim to the player this frame.
    public bool Tick(float deltaTime, float distance, bool paused)
    {
        if (paused) return false;

        if (State == CourierApproachState.WaitingForRange && distance <= _startRange)
        {
            State = CourierApproachState.Approaching;
            _elapsed = 0f;
        }
        if (State != CourierApproachState.Approaching) return false;

        _elapsed += deltaTime;
        if (_elapsed >= _giveUpSeconds || distance > _giveUpDistance)
        {
            State = CourierApproachState.GaveUp;
            return false;
        }
        return true;
    }
}
