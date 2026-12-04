using System;
using NUnit.Framework;
using UnityEngine;

// Size and ground contact of decor corals being placed (DecorPlacementMath).
public class DecorPlacementMathTests
{
    private const float Eps = 1e-3f;

    // A 1 m cube-ish decor with its pivot at the bottom centre, like the prefabs from Setup Decor Corals.
    private static readonly Bounds Unit = new Bounds(new Vector3(0f, 0.5f, 0f), Vector3.one);

    private static readonly Func<float, float, float> Flat = (x, z) => 2f;

    private static float Sink(float height) => DecorPlacementMath.SinkFraction * height;

    // Lowest point of the decor's bounds bottom face above the ground under it (negative = in the ground).
    private static float LowestGap(Vector3 pivot, Bounds bounds, Quaternion rotation, Vector3 scale, Func<float, float, float> ground)
    {
        float gap = float.PositiveInfinity;
        for (int ix = 0; ix <= 4; ix++)
        for (int iz = 0; iz <= 4; iz++)
        {
            var local = new Vector3(Mathf.Lerp(bounds.min.x, bounds.max.x, ix / 4f), bounds.min.y, Mathf.Lerp(bounds.min.z, bounds.max.z, iz / 4f));
            Vector3 world = pivot + rotation * Vector3.Scale(scale, local);
            gap = Mathf.Min(gap, world.y - ground(world.x, world.z));
        }
        return gap;
    }

    // ── Size ──────────────────────────────────────────────────────────────────

    [Test]
    public void Scale_DefaultLimitsReachTenTimes()
    {
        Assert.AreEqual(10f, DecorPlacementMath.DefaultMaxScale, 1e-5f);
        Assert.AreEqual(10f, DecorPlacementMath.ClampScale(25f, DecorPlacementMath.DefaultMinScale, DecorPlacementMath.DefaultMaxScale), 1e-5f);
        Assert.AreEqual(0.5f, DecorPlacementMath.ClampScale(0.1f, DecorPlacementMath.DefaultMinScale, DecorPlacementMath.DefaultMaxScale), 1e-5f);
        Assert.AreEqual(7.3f, DecorPlacementMath.ClampScale(7.3f, DecorPlacementMath.DefaultMinScale, DecorPlacementMath.DefaultMaxScale), 1e-5f);
    }

    [Test]
    public void Scale_OldSavedValuesStayValid()
    {
        foreach (float saved in new[] { 0.5f, 1f, 1.37f, 2f })
            Assert.AreEqual(saved, DecorPlacementMath.ClampScale(saved, DecorPlacementMath.DefaultMinScale, DecorPlacementMath.DefaultMaxScale), 1e-5f);
    }

    [Test]
    public void Scale_StepIsMultiplicativeAndQuickEnoughForTenTimes()
    {
        float scale = DecorPlacementMath.DefaultMinScale;
        float seconds = 0f;
        while (scale < DecorPlacementMath.DefaultMaxScale - 1e-4f && seconds < 30f)
        {
            scale = DecorPlacementMath.StepScale(scale, 1f, 0.02f, DecorPlacementMath.DefaultMinScale, DecorPlacementMath.DefaultMaxScale);
            seconds += 0.02f;
        }
        Assert.Less(seconds, 4f, "0,5× → 10× must not take longer than a few seconds");
        Assert.AreEqual(DecorPlacementMath.ScaleFactorPerSecond, DecorPlacementMath.StepScale(1f, 1f, 1f, 0.5f, 10f), 1e-4f);
        Assert.AreEqual(2f / DecorPlacementMath.ScaleFactorPerSecond, DecorPlacementMath.StepScale(2f, -1f, 1f, 0.5f, 10f), 1e-4f);
    }

    // ── Ground contact ────────────────────────────────────────────────────────

    [Test]
    public void Ground_FlatSitsOnTheGroundSunkSlightly()
    {
        foreach (float scale in new[] { 0.5f, 1f, 10f })
        {
            float y = DecorPlacementMath.GroundedPivotHeight(4f, 7f, Unit, Quaternion.identity, Vector3.one * scale, Flat);
            Assert.AreEqual(2f - Sink(scale), y, Eps, $"scale {scale}");
        }
    }

    [Test]
    public void Ground_PivotOffsetInTheModelDoesNotMatter()
    {
        // Mesh bottom 0,4 m above the pivot (a prefab whose pivot is not at the bottom): lowered so it still touches.
        var raised = new Bounds(new Vector3(0.3f, 0.9f, -0.2f), Vector3.one);
        float y = DecorPlacementMath.GroundedPivotHeight(0f, 0f, raised, Quaternion.identity, Vector3.one, Flat);
        Assert.AreEqual(2f - 0.4f - Sink(1f), y, Eps);
    }

    [Test]
    public void Ground_ScaledByPrefabAndSizeTogether()
    {
        var raised = new Bounds(new Vector3(0f, 0.9f, 0f), Vector3.one);
        float y = DecorPlacementMath.GroundedPivotHeight(0f, 0f, raised, Quaternion.identity, Vector3.one * 10f, Flat);
        Assert.AreEqual(2f - 4f - Sink(10f), y, Eps, "bottom 0,4 m above the pivot becomes 4 m at 10×");
    }

    [Test]
    public void Ground_SlopeNeverHangsInTheWaterByTheWholeDifference()
    {
        Func<float, float, float> slope = (x, z) => 0.5f * x; // ≈ 27°
        foreach (float scale in new[] { 0.5f, 1f, 10f })
        {
            Vector3 size = Vector3.one * scale;
            float y = DecorPlacementMath.GroundedPivotHeight(0f, 0f, Unit, Quaternion.identity, size, slope);
            var pivot = new Vector3(0f, y, 0f);
            float difference = 0.5f * scale; // across the 1 m footprint
            float uphillDepth = slope(0.5f * scale, 0f) - y;
            float downhillGap = y - slope(-0.5f * scale, 0f);
            Assert.Less(downhillGap, difference, $"scale {scale}: less floating than resting on the highest contact alone");
            Assert.LessOrEqual(uphillDepth, DecorPlacementMath.MaxSinkFraction * scale + Eps, $"scale {scale}: sinks at most the cap");
            Assert.LessOrEqual(LowestGap(pivot, Unit, Quaternion.identity, size, slope), 0f, "some part touches the ground");
        }
    }

    [Test]
    public void Ground_StepUnderOneSideRestsOnTheStep()
    {
        Func<float, float, float> step = (x, z) => x > 0.2f ? 3f : 2f;
        float y = DecorPlacementMath.GroundedPivotHeight(0f, 0f, Unit, Quaternion.identity, Vector3.one, step);
        Assert.AreEqual(3f - DecorPlacementMath.MaxSinkFraction, y, Eps, "a 1 m step sinks only up to the cap");

        Func<float, float, float> small = (x, z) => x > 0.2f ? 2.1f : 2f;
        float y2 = DecorPlacementMath.GroundedPivotHeight(0f, 0f, Unit, Quaternion.identity, Vector3.one, small);
        Assert.AreEqual(2.1f - Sink(1f) - DecorPlacementMath.SlopeSinkShare * 0.1f, y2, Eps);
    }

    [Test]
    public void Ground_LeanedDecorRestsOnItsLowestEdge()
    {
        Quaternion rotation = DecorBuildRotation.Apply(Quaternion.identity, DecorRotateAxis.Roll, 40f, Vector3.forward,
            Vector3.up, false);
        float y = DecorPlacementMath.GroundedPivotHeight(0f, 0f, Unit, rotation, Vector3.one, Flat);
        var pivot = new Vector3(0f, y, 0f);
        Assert.AreEqual(-Sink(1f), LowestGap(pivot, Unit, rotation, Vector3.one, Flat), Eps, "the lowest edge touches, minus the sink");
        Assert.Greater(y, 2f - Sink(1f), "the pivot rises so the lowered edge does not dig in");
    }

    [Test]
    public void Ground_ChangesAfterEveryTurnOnUnevenGround()
    {
        var wide = new Bounds(new Vector3(0f, 0.25f, 0f), new Vector3(3f, 0.5f, 0.4f));
        Func<float, float, float> slope = (x, z) => 0.3f * x;
        float a = DecorPlacementMath.GroundedPivotHeight(0f, 0f, wide, Quaternion.Euler(0f, 0f, 0f), Vector3.one, slope);
        float b = DecorPlacementMath.GroundedPivotHeight(0f, 0f, wide, Quaternion.Euler(0f, 90f, 0f), Vector3.one, slope);
        Assert.Greater(a, b + 0.1f, "a long decor across the slope reaches higher ground than along the contour");
    }

    [Test]
    public void Ground_PositionKeepsXZ()
    {
        Vector3 position = DecorPlacementMath.GroundedPosition(new Vector3(5f, 99f, -3f), Unit, Quaternion.identity, Vector3.one, Flat);
        Assert.AreEqual(5f, position.x, 1e-5f);
        Assert.AreEqual(-3f, position.z, 1e-5f);
        Assert.AreEqual(2f - Sink(1f), position.y, Eps);
    }
}
