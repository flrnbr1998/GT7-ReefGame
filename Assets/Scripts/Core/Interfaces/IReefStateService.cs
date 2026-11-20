using System;

// The reef's state and which animals have returned, both derived from the wellness score with hysteresis
// (ReefStateThresholds). Events fire only on an actual change.
public interface IReefStateService
{
    ReefState CurrentState { get; }
    event Action<ReefState, ReefState> OnReefStateChanged;   // (previous, current)

    bool IsAnimalReturned(AnimalType type);
    event Action<AnimalType, bool> OnAnimalReturnChanged;    // (animal, returned)
}
