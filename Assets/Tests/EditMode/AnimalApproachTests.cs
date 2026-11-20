using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Courier animals swimming to the player (AnimalSteering approach mode + QuestCourierApproach), simulated like
// AnimalSteeringTests with the scene's species values.
public class AnimalApproachTests
{
    private const float Dt = AnimalSteeringSimulation.Dt;

    private sealed class Run
    {
        public readonly List<Vector3> Positions = new List<Vector3>();
        public readonly List<bool> Arrived = new List<bool>();
        public float FirstArrival = float.PositiveInfinity;
        public float GaveUpAt = float.PositiveInfinity;
        public AnimalSteering Steering;
        public QuestCourierApproach Approach;

        public float MinDistanceAfter(System.Func<float, Vector3> player, float fromTime)
        {
            float min = float.PositiveInfinity;
            for (int i = Mathf.RoundToInt(fromTime / Dt); i < Positions.Count; i++)
                min = Mathf.Min(min, Flat(Positions[i] - player(i * Dt)));
            return min;
        }
    }

    private static float Flat(Vector3 v)
    {
        v.y = 0f;
        return v.magnitude;
    }

    private static AnimalSteeringSettings Crab()
    {
        AnimalSteeringSettings crab = AnimalSteeringSimulation.Shark();
        crab.MovementRadius = 12f;
        crab.BoundarySoftZone = 3f;
        crab.ArriveDistance = 1f;
        crab.MoveSpeed = 1f;
        crab.SmoothTime = 0.8f;
        crab.DetectionDistance = 3f;
        return crab;
    }

    // busy(time): the player is in a dialog / the inventory — the give-up clock pauses and the animal waits.
    private static Run Simulate(AnimalSteeringSettings settings, AnimalApproach approach, List<AnimalSteeringSimulation.Box> boxes,
                                Vector3 start, System.Func<float, Vector3> player, float seconds,
                                QuestCourierApproach courier = null, System.Func<float, bool> busy = null)
    {
        var run = new Run { Approach = courier };
        var steering = new AnimalSteering(settings,
            (Vector3 p, Vector3 d, float dist, out ObstacleHit hit) => AnimalSteeringSimulation.Probe(boxes, p, d, dist, out hit), 11);
        run.Steering = steering;
        Vector3 position = start;
        Vector3 facing = Vector3.forward;
        steering.Begin(position, start, facing, 0f);
        courier?.Begin();

        int steps = Mathf.RoundToInt(seconds / Dt);
        for (int i = 0; i <= steps; i++)
        {
            float time = i * Dt;
            Vector3 target = player(time);
            bool playerBusy = busy != null && busy(time);
            bool approaching = true;
            if (courier != null)
            {
                approaching = courier.Tick(Dt, Flat(target - position), playerBusy);
                if (courier.State == CourierApproachState.GaveUp && float.IsPositiveInfinity(run.GaveUpAt)) run.GaveUpAt = time;
            }

            if (approaching)
            {
                approach.Target = target;
                steering.SetApproach(approach);
            }
            else steering.ClearApproach();

            // Like AnimalQuestGiver: while the player is busy the animal holds where it is.
            Vector3 velocity = steering.Step(position, start, facing, playerBusy, 1f, time, Dt);
            position += velocity * Dt;
            facing = SteeringMath.FlatDirection(velocity, facing);
            run.Positions.Add(position);
            run.Arrived.Add(steering.ApproachArrived);
            if (steering.ApproachArrived && float.IsPositiveInfinity(run.FirstArrival)) run.FirstArrival = time;
        }
        return run;
    }

    [Test]
    public void Shark_ReachesItsHoldDistance_WithoutOvershooting()
    {
        var approach = new AnimalApproach { HoldDistance = 9f, SpeedFactor = 0.6f };
        System.Func<float, Vector3> player = _ => new Vector3(0f, 0f, 40f);

        Run run = Simulate(AnimalSteeringSimulation.Shark(), approach, new List<AnimalSteeringSimulation.Box>(),
            Vector3.zero, player, 30f);

        Assert.Less(run.FirstArrival, 15f, "arrives");
        Assert.IsTrue(run.Arrived[run.Arrived.Count - 1], "stays arrived");
        float final = Flat(run.Positions[run.Positions.Count - 1] - player(0f));
        Assert.AreEqual(approach.HoldDistance, final, 1.5f, "waits at the hold distance");
        Assert.Greater(run.MinDistanceAfter(player, 0f), approach.HoldDistance - 1.5f, "never overshoots towards the player");
        Assert.Less(run.Steering.Velocity.magnitude, 0.2f, "holds still");
    }

    [Test]
    public void Crab_WalksUpToTheShortHoldDistance()
    {
        var approach = new AnimalApproach { HoldDistance = 1.5f, SpeedFactor = 1.5f };
        System.Func<float, Vector3> player = _ => new Vector3(14f, 0f, 14f);

        Run run = Simulate(Crab(), approach, new List<AnimalSteeringSimulation.Box>(), Vector3.zero, player, 40f);

        Assert.Less(run.FirstArrival, 30f);
        float final = Flat(run.Positions[run.Positions.Count - 1] - player(0f));
        Assert.AreEqual(approach.HoldDistance, final, 0.75f);
        Assert.Greater(run.MinDistanceAfter(player, 0f), 0.75f, "does not walk into the player");
    }

    [Test]
    public void MantaRay_CirclesSlowlyAtTheHoldDistance()
    {
        AnimalSteeringSettings manta = AnimalSteeringSimulation.Shark();
        manta.MoveSpeed = 4f;
        manta.SmoothTime = 1f;
        var approach = new AnimalApproach { HoldDistance = 6f, SpeedFactor = 0.8f, Circle = true };
        System.Func<float, Vector3> player = _ => new Vector3(-30f, 0f, 10f);

        Run run = Simulate(manta, approach, new List<AnimalSteeringSimulation.Box>(), Vector3.zero, player, 60f);

        Assert.Less(run.FirstArrival, 25f);
        float from = run.FirstArrival + 5f;
        Assert.Greater(run.MinDistanceAfter(player, from), approach.HoldDistance * 0.5f);
        for (int i = Mathf.RoundToInt(from / Dt); i < run.Positions.Count; i++)
            Assert.Less(Flat(run.Positions[i] - player(0f)), approach.HoldDistance * 2f, "stays near while circling");
        Vector3 moved = run.Positions[run.Positions.Count - 1] - run.Positions[run.Positions.Count - 1 - Mathf.RoundToInt(5f / Dt)];
        Assert.Greater(Flat(moved), 1f, "keeps moving instead of stopping");
    }

    [Test]
    public void AWallInBetween_IsSwumAround_NotThrough()
    {
        var boxes = new List<AnimalSteeringSimulation.Box>
        {
            new AnimalSteeringSimulation.Box(new Vector3(0f, 0f, 20f), new Vector3(12f, 10f, 1f)),
        };
        var approach = new AnimalApproach { HoldDistance = 9f, SpeedFactor = 0.6f };
        System.Func<float, Vector3> player = _ => new Vector3(0f, 0f, 45f);

        Run run = Simulate(AnimalSteeringSimulation.Shark(), approach, boxes, Vector3.zero, player, 60f);

        foreach (Vector3 position in run.Positions)
            Assert.Less(AnimalSteeringSimulation.Inside(boxes, position, 0f), 0, $"inside the wall at {position}");
        Assert.Less(run.FirstArrival, 60f, "gets there around the wall");
    }

    [Test]
    public void GivesUp_WhenNotSpokenToWithinTheTimeLimit()
    {
        var courier = new QuestCourierApproach(startRange: 45f, giveUpSeconds: 45f, giveUpDistance: 60f);
        var approach = new AnimalApproach { HoldDistance = 9f, SpeedFactor = 0.6f };
        System.Func<float, Vector3> player = _ => new Vector3(0f, 0f, 30f);

        Run run = Simulate(AnimalSteeringSimulation.Shark(), approach, new List<AnimalSteeringSimulation.Box>(),
            Vector3.zero, player, 60f, courier);

        Assert.Less(run.FirstArrival, 45f, "waited at the player first");
        Assert.AreEqual(45f, run.GaveUpAt, 0.05f);
        Assert.AreEqual(CourierApproachState.GaveUp, courier.State);
        Assert.IsFalse(run.Steering.IsApproaching, "back to wandering");
    }

    [Test]
    public void GivesUp_WhenThePlayerSwimsAway()
    {
        var courier = new QuestCourierApproach(startRange: 45f, giveUpSeconds: 45f, giveUpDistance: 60f);
        var approach = new AnimalApproach { HoldDistance = 2f, SpeedFactor = 1.5f };
        System.Func<float, Vector3> player = t => new Vector3(0f, 0f, 30f + 4f * t);

        Run run = Simulate(Crab(), approach, new List<AnimalSteeringSimulation.Box>(), Vector3.zero, player, 30f, courier);

        Assert.Less(run.GaveUpAt, 15f);
        Assert.AreEqual(CourierApproachState.GaveUp, courier.State);
    }

    [Test]
    public void BusyPlayer_PausesTheClock_AndTheAnimalWaits()
    {
        var courier = new QuestCourierApproach(startRange: 45f, giveUpSeconds: 45f, giveUpDistance: 60f);
        var approach = new AnimalApproach { HoldDistance = 9f, SpeedFactor = 0.6f };
        System.Func<float, Vector3> player = _ => new Vector3(0f, 0f, 35f);

        Run run = Simulate(AnimalSteeringSimulation.Shark(), approach, new List<AnimalSteeringSimulation.Box>(),
            Vector3.zero, player, 70f, courier, busy: t => t < 20f);

        Assert.AreEqual(65f, run.GaveUpAt, 0.05f, "20 s busy + 45 s");
        Assert.Greater(run.FirstArrival, 20f, "did not approach while the player was busy");
    }

    [Test]
    public void FarAway_WaitsForThePlayerToComeIntoRange()
    {
        var courier = new QuestCourierApproach(startRange: 45f, giveUpSeconds: 45f, giveUpDistance: 60f);

        Assert.IsFalse(courier.Tick(1f, 50f, false));
        courier.Begin();
        Assert.IsFalse(courier.Tick(1f, 50f, false));
        Assert.AreEqual(CourierApproachState.WaitingForRange, courier.State);
        Assert.IsTrue(courier.Tick(1f, 40f, false));
        Assert.AreEqual(CourierApproachState.Approaching, courier.State);
        courier.Stop();
        Assert.IsFalse(courier.Tick(1f, 10f, false));
    }
}
