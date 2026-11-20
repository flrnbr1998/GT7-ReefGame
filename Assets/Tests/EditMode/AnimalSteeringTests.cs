using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Fixed-step simulations of the shark's scene values; obstacles are axis-aligned boxes, the probe mimics SphereCastNonAlloc.
public class AnimalSteeringTests
{
    private const float StuckYawDegrees = 3f * 360f;
    private const float StuckNetDistance = 20f;

    [Test]
    public void OpenWater_StaticHome_NeverOrbits()
    {
        var run = AnimalSteeringSimulation.Run(AnimalSteeringSimulation.Shark(), new List<AnimalSteeringSimulation.Box>(),
            Vector3.zero, _ => Vector3.zero, 300f, 1);

        Assert.AreEqual(0, run.StuckWindows(20f, StuckNetDistance, StuckYawDegrees, 0f));
    }

    [Test]
    public void OpenWater_MovingHome_NeverOrbits()
    {
        var run = AnimalSteeringSimulation.Run(AnimalSteeringSimulation.Shark(), new List<AnimalSteeringSimulation.Box>(),
            Vector3.zero, AnimalSteeringSimulation.CirclingPlayer, 300f, 2);

        Assert.AreEqual(0, run.StuckWindows(20f, StuckNetDistance, StuckYawDegrees, 0f));
    }

    [Test]
    public void StartsInsideBlocker_LeavesItAndKeepsMoving()
    {
        var boxes = new List<AnimalSteeringSimulation.Box>
        {
            new AnimalSteeringSimulation.Box(new Vector3(0f, 0f, 0f), new Vector3(40f, 10f, 40f)),
        };

        var run = AnimalSteeringSimulation.Run(AnimalSteeringSimulation.Shark(), boxes,
            new Vector3(5f, 0f, 3f), _ => new Vector3(0f, 0f, -20f), 120f, 3);

        Assert.LessOrEqual(run.FirstTimeOutside(boxes, 1.5f), 10f);
        Assert.AreEqual(0, run.StuckWindows(20f, StuckNetDistance, StuckYawDegrees, 0f));
    }

    [Test]
    public void PocketWithHomeBehindBackWall_GetsOut()
    {
        var boxes = AnimalSteeringSimulation.Pocket(new Vector3(0f, 0f, 0f), 30f, 30f);

        var run = AnimalSteeringSimulation.Run(AnimalSteeringSimulation.Shark(), boxes,
            new Vector3(0f, 0f, 5f), _ => new Vector3(0f, 0f, 60f), 180f, 4);

        Assert.AreEqual(0, run.StuckWindows(20f, StuckNetDistance, StuckYawDegrees, 0f));
        Assert.Greater(run.MaxDistanceFrom(new Vector3(0f, 0f, 5f), 60f), 25f);
    }

    [Test]
    public void Corner_TwoWalls_NoPendulum()
    {
        var boxes = new List<AnimalSteeringSimulation.Box>
        {
            new AnimalSteeringSimulation.Box(new Vector3(0f, 0f, 20f), new Vector3(30f, 10f, 1f)),
            new AnimalSteeringSimulation.Box(new Vector3(20f, 0f, 0f), new Vector3(1f, 10f, 30f)),
        };

        var run = AnimalSteeringSimulation.Run(AnimalSteeringSimulation.Shark(), boxes,
            new Vector3(5f, 0f, 5f), _ => new Vector3(50f, 0f, 50f), 180f, 5);

        Assert.AreEqual(0, run.StuckWindows(20f, StuckNetDistance, StuckYawDegrees, 0f));
    }

    [Test]
    public void Crab_SmallRadius_StillReachesTargets()
    {
        AnimalSteeringSettings crab = AnimalSteeringSimulation.Shark();
        crab.MovementRadius = 12f;
        crab.BoundarySoftZone = 3f;
        crab.ArriveDistance = 1f;
        crab.MoveSpeed = 1f;
        crab.SmoothTime = 0.8f;
        crab.DetectionDistance = 3f;

        var run = AnimalSteeringSimulation.Run(crab, new List<AnimalSteeringSimulation.Box>(),
            Vector3.zero, _ => Vector3.zero, 300f, 6);

        Assert.Greater(run.TargetsReached, 10);
        Assert.AreEqual(0, run.Escapes);
        Assert.LessOrEqual(run.MaxDistanceFrom(Vector3.zero, 0f), 12.5f);
    }

    [Test]
    public void BoxExitDirection_UsesNearestVerticalFace()
    {
        Vector3 exit = SteeringMath.BoxExitDirection(new Vector3(35f, 0f, 3f), Vector3.zero, new Vector3(40f, 5f, 40f));

        Assert.AreEqual(1f, exit.x, 1e-5f);
        Assert.AreEqual(0f, exit.z, 1e-5f);
    }

    [Test]
    public void SlerpFlat_HalfwayBetweenForwardAndRight()
    {
        Vector3 mid = SteeringMath.SlerpFlat(Vector3.forward, Vector3.right, 0.5f);

        Assert.AreEqual(Mathf.Sqrt(0.5f), mid.x, 1e-4f);
        Assert.AreEqual(Mathf.Sqrt(0.5f), mid.z, 1e-4f);
    }
}

public static class AnimalSteeringSimulation
{
    public const float Dt = 0.02f;
    private const float ProbeRadius = 1.5f;

    public struct Box
    {
        public Vector3 Center;
        public Vector3 Extents;

        public Box(Vector3 center, Vector3 extents)
        {
            Center = center;
            Extents = extents;
        }
    }

    public sealed class Trace
    {
        public readonly List<Vector3> Positions = new List<Vector3>();
        public readonly List<float> Yaw = new List<float>();
        public int TargetsReached;
        public int Escapes;

        public int StuckWindows(float windowSeconds, float maxNet, float minYaw, float fromTime)
        {
            int window = Mathf.RoundToInt(windowSeconds / Dt);
            int stride = Mathf.RoundToInt(1f / Dt);
            int stuck = 0;
            for (int start = Mathf.RoundToInt(fromTime / Dt); start + window < Positions.Count; start += stride)
            {
                Vector3 net = Positions[start + window] - Positions[start];
                net.y = 0f;
                float yaw = 0f;
                for (int i = start + 1; i <= start + window; i++) yaw += Yaw[i];
                if (net.magnitude < maxNet && Mathf.Abs(yaw) > minYaw) stuck++;
            }
            return stuck;
        }

        public float FirstTimeOutside(List<Box> boxes, float inflate)
        {
            for (int i = 0; i < Positions.Count; i++)
                if (Inside(boxes, Positions[i], inflate) < 0) return i * Dt;
            return float.PositiveInfinity;
        }

        public float MaxDistanceFrom(Vector3 point, float fromTime)
        {
            float max = 0f;
            for (int i = Mathf.RoundToInt(fromTime / Dt); i < Positions.Count; i++)
                max = Mathf.Max(max, Vector3.Distance(Positions[i], point));
            return max;
        }
    }

    public static AnimalSteeringSettings Shark() => new AnimalSteeringSettings
    {
        MovementRadius = 145.66f,
        BoundarySoftZone = 30f,
        RetargetSeconds = new Vector2(6f, 12f),
        ArriveDistance = 6f,
        MoveSpeed = 10f,
        SmoothTime = 1.2f,
        DetectionDistance = 15f,
        ObstacleCheckInterval = 0.1f,
    };

    public static Vector3 CirclingPlayer(float time) =>
        new Vector3(Mathf.Cos(time * 0.15f) * 30f, 0f, Mathf.Sin(time * 0.15f) * 30f);

    // U-shaped walls open to the south (-z): back wall at z = depth, side walls at x = +-width/2.
    public static List<Box> Pocket(Vector3 origin, float width, float depth) => new List<Box>
    {
        new Box(origin + new Vector3(0f, 0f, depth), new Vector3(width * 0.5f + 1f, 10f, 1f)),
        new Box(origin + new Vector3(-width * 0.5f, 0f, depth * 0.5f), new Vector3(1f, 10f, depth * 0.5f)),
        new Box(origin + new Vector3(width * 0.5f, 0f, depth * 0.5f), new Vector3(1f, 10f, depth * 0.5f)),
    };

    public static Trace Run(AnimalSteeringSettings settings, List<Box> boxes, Vector3 start,
        System.Func<float, Vector3> home, float seconds, int seed)
    {
        var trace = new Trace();
        AnimalSteering steering = null;
        Vector3 position = start;
        Vector3 facing = Vector3.forward;
        float time = 0f;
        steering = new AnimalSteering(settings, (Vector3 p, Vector3 d, float dist, out ObstacleHit hit) => Probe(boxes, p, d, dist, out hit),
            seed, () =>
            {
                trace.TargetsReached++;
                steering.PickWanderTarget(position, home(time), facing, time);
            });
        steering.Begin(position, home(0f), facing, 0f);

        int steps = Mathf.RoundToInt(seconds / Dt);
        for (int i = 0; i <= steps; i++)
        {
            time = i * Dt;
            Vector3 velocity = steering.Step(position, home(time), facing, false, 1f, time, Dt);
            position += velocity * Dt;
            Vector3 next = SteeringMath.FlatDirection(velocity, facing);
            trace.Yaw.Add(Vector3.SignedAngle(facing, next, Vector3.up));
            facing = next;
            trace.Positions.Add(position);
        }
        trace.Escapes = steering.EscapeCount;
        return trace;
    }

    private static int Inside(List<Box> boxes, Vector3 point, float inflate)
    {
        for (int b = 0; b < boxes.Count; b++)
        {
            Vector3 local = point - boxes[b].Center;
            if (Mathf.Abs(local.x) <= boxes[b].Extents.x + inflate && Mathf.Abs(local.z) <= boxes[b].Extents.z + inflate) return b;
        }
        return -1;
    }

    private static bool Probe(List<Box> boxes, Vector3 origin, Vector3 direction, float distance, out ObstacleHit hit)
    {
        hit = default;
        int inside = Inside(boxes, origin, ProbeRadius);
        if (inside >= 0)
        {
            Box box = boxes[inside];
            hit.Overlapping = true;
            hit.Normal = -direction;
            hit.ExitDirection = SteeringMath.BoxExitDirection(origin, box.Center, box.Extents + Vector3.one * ProbeRadius);
            return true;
        }

        float best = float.PositiveInfinity;
        Vector3 bestNormal = Vector3.zero;
        for (int b = 0; b < boxes.Count; b++)
        {
            Vector3 min = boxes[b].Center - boxes[b].Extents - Vector3.one * ProbeRadius;
            Vector3 max = boxes[b].Center + boxes[b].Extents + Vector3.one * ProbeRadius;
            if (RayBox(origin, direction, min, max, out float t, out Vector3 normal) && t <= distance && t < best)
            {
                best = t;
                bestNormal = normal;
            }
        }
        if (float.IsPositiveInfinity(best)) return false;
        hit.Distance = best;
        hit.Normal = bestNormal;
        return true;
    }

    private static bool RayBox(Vector3 origin, Vector3 direction, Vector3 min, Vector3 max, out float t, out Vector3 normal)
    {
        t = 0f;
        normal = Vector3.zero;
        float tMin = float.NegativeInfinity;
        float tMax = float.PositiveInfinity;
        Vector3 entryNormal = Vector3.zero;
        for (int axis = 0; axis < 3; axis += 2)
        {
            float o = origin[axis];
            float d = direction[axis];
            if (Mathf.Abs(d) < 1e-6f)
            {
                if (o < min[axis] || o > max[axis]) return false;
                continue;
            }
            float t1 = (min[axis] - o) / d;
            float t2 = (max[axis] - o) / d;
            Vector3 n = Vector3.zero;
            n[axis] = -Mathf.Sign(d);
            if (t1 > t2) { float swap = t1; t1 = t2; t2 = swap; }
            if (t1 > tMin) { tMin = t1; entryNormal = n; }
            tMax = Mathf.Min(tMax, t2);
        }
        if (tMin > tMax || tMax < 0f || tMin < 0f) return false;
        t = tMin;
        normal = entryNormal;
        return true;
    }
}
