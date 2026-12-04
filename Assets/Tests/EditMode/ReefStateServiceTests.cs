using System;
using System.Collections.Generic;
using NUnit.Framework;

public class ReefStateServiceTests
{
    private sealed class FakeWellness : IWellnessService
    {
        public float Score { get; set; } = 1f;
        public event Action<float> OnScoreChanged;
        public void Recalculate(float coralCount, float trashCount, float habitatBonus) { }

        public void Set(float score)
        {
            Score = score;
            OnScoreChanged?.Invoke(score);
        }
    }

    private FakeWellness _wellness;
    private ReefStateService _service;
    private readonly List<(ReefState previous, ReefState current)> _changes = new List<(ReefState, ReefState)>();
    private readonly List<(AnimalType animal, bool returned)> _animals = new List<(AnimalType, bool)>();

    [SetUp]
    public void SetUp()
    {
        _wellness = new FakeWellness();
        _service = new ReefStateService(_wellness);
        _changes.Clear();
        _animals.Clear();
        _service.OnReefStateChanged += (p, c) => _changes.Add((p, c));
        _service.OnAnimalReturnChanged += (a, r) => _animals.Add((a, r));
    }

    [TearDown]
    public void TearDown() => _service.Dispose();

    [TestCase(0f, ReefState.Degraded)]
    [TestCase(1.19f, ReefState.Degraded)]
    [TestCase(1.2f, ReefState.Recovering)]
    [TestCase(1.59f, ReefState.Recovering)]
    [TestCase(1.6f, ReefState.Restored)]
    [TestCase(2f, ReefState.Restored)]
    public void Rising_UsesThePlainThresholds(float score, ReefState expected)
    {
        _wellness.Set(score);
        Assert.That(_service.CurrentState, Is.EqualTo(expected));
    }

    [Test]
    public void StartsInTheStateOfTheCurrentScore()
    {
        var service = new ReefStateService(new FakeWellness { Score = 1.7f });
        Assert.That(service.CurrentState, Is.EqualTo(ReefState.Restored));
        Assert.That(service.IsAnimalReturned(AnimalType.MantaRay), Is.True);
        service.Dispose();
    }

    [Test]
    public void Falling_NeedsToDropBelowTheHysteresis()
    {
        _wellness.Set(1.6f);
        _wellness.Set(1.6f - ReefStateThresholds.Hysteresis * 0.5f);
        Assert.That(_service.CurrentState, Is.EqualTo(ReefState.Restored), "inside the hysteresis band");

        _wellness.Set(1.6f - ReefStateThresholds.Hysteresis - 0.01f);
        Assert.That(_service.CurrentState, Is.EqualTo(ReefState.Recovering));
    }

    [Test]
    public void ScoreHoveringAtTheThreshold_DoesNotFlicker()
    {
        for (int i = 0; i < 10; i++) _wellness.Set(i % 2 == 0 ? 1.21f : 1.18f);
        Assert.That(_changes, Is.EqualTo(new[] { (ReefState.Degraded, ReefState.Recovering) }));
    }

    [Test]
    public void FallingStraightThroughTwoStates_JumpsDirectly()
    {
        _wellness.Set(1.8f);
        _changes.Clear();
        _wellness.Set(0.5f);
        Assert.That(_changes, Is.EqualTo(new[] { (ReefState.Restored, ReefState.Degraded) }));
    }

    [Test]
    public void Event_FiresOnlyOnAChangeWithPreviousAndCurrent()
    {
        _wellness.Set(1.1f);
        _wellness.Set(1.3f);
        _wellness.Set(1.35f);
        _wellness.Set(1.7f);
        Assert.That(_changes, Is.EqualTo(new[]
        {
            (ReefState.Degraded, ReefState.Recovering),
            (ReefState.Recovering, ReefState.Restored),
        }));
    }

    [Test]
    public void Animals_ReturnAtTheirThresholdsInOrder()
    {
        _wellness.Set(1.25f);
        _wellness.Set(1.45f);
        _wellness.Set(1.65f);
        Assert.That(_animals, Is.EqualTo(new[]
        {
            (AnimalType.Crab, true), (AnimalType.Turtle, true), (AnimalType.MantaRay, true),
        }));
        Assert.That(_service.IsAnimalReturned(AnimalType.Shark), Is.False, "the shark is never spawned by score");
    }

    [Test]
    public void Animals_LeaveOnlyBelowTheHysteresis()
    {
        _wellness.Set(1.45f);
        _animals.Clear();
        _wellness.Set(1.38f);
        Assert.That(_service.IsAnimalReturned(AnimalType.Turtle), Is.True);
        Assert.That(_animals, Is.Empty);

        _wellness.Set(1.3f);
        Assert.That(_service.IsAnimalReturned(AnimalType.Turtle), Is.False);
        Assert.That(_animals, Is.EqualTo(new[] { (AnimalType.Turtle, false) }));
    }

    [Test]
    public void FromScoreWithCurrent_MatchesPlainThresholdsWhenRising()
    {
        foreach (ReefState current in (ReefState[])Enum.GetValues(typeof(ReefState)))
        foreach (float score in new[] { 0f, 1.2f, 1.6f, 2f })
            if (ReefStateThresholds.FromScore(score) >= current)
                Assert.That(ReefStateThresholds.FromScore(score, current), Is.EqualTo(ReefStateThresholds.FromScore(score)));
    }
}
