using System;
using System.Collections.Generic;

public class ReefStateService : IReefStateService, IDisposable
{
    private static readonly AnimalType[] ReturningAnimals = { AnimalType.Crab, AnimalType.Turtle, AnimalType.MantaRay };

    private readonly IWellnessService _wellness;
    private readonly HashSet<AnimalType> _returned = new HashSet<AnimalType>();

    public ReefState CurrentState { get; private set; }
    public event Action<ReefState, ReefState> OnReefStateChanged;
    public event Action<AnimalType, bool> OnAnimalReturnChanged;

    public ReefStateService(IWellnessService wellness)
    {
        _wellness = wellness;
        CurrentState = ReefStateThresholds.FromScore(wellness.Score);
        foreach (AnimalType animal in ReturningAnimals)
            if (ReefStateThresholds.IsAnimalReturned(animal, wellness.Score, false)) _returned.Add(animal);
        _wellness.OnScoreChanged += OnScoreChanged;
    }

    public bool IsAnimalReturned(AnimalType type) => _returned.Contains(type);

    public void Dispose() => _wellness.OnScoreChanged -= OnScoreChanged;

    private void OnScoreChanged(float score)
    {
        ReefState next = ReefStateThresholds.FromScore(score, CurrentState);
        if (next != CurrentState)
        {
            ReefState previous = CurrentState;
            CurrentState = next;
            OnReefStateChanged?.Invoke(previous, next);
        }

        foreach (AnimalType animal in ReturningAnimals)
        {
            bool was = _returned.Contains(animal);
            bool now = ReefStateThresholds.IsAnimalReturned(animal, score, was);
            if (now == was) continue;
            if (now) _returned.Add(animal);
            else _returned.Remove(animal);
            OnAnimalReturnChanged?.Invoke(animal, now);
        }
    }
}
