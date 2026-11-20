// Captures the current reef state for the procedural quests; implemented in Gameplay, which knows the lying trash.
public interface IReefConditionSource
{
    ReefConditionSnapshot Capture();
}
