using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class CompassBarMathTests
{
    private const float Fov = 160f;

    [TestCase(0f, 0f, 1f, 0f)]     // north = +Z
    [TestCase(1f, 0f, 0f, 90f)]    // east = +X
    [TestCase(0f, 0f, -1f, 180f)]
    [TestCase(-1f, 0f, 0f, 270f)]
    [TestCase(1f, 0f, 1f, 45f)]
    public void Yaw_CompassDirections(float x, float y, float z, float expected)
    {
        Assert.AreEqual(expected, CompassBarMath.Yaw(new Vector3(x, y, z)), 0.01f);
    }

    [Test]
    public void Yaw_IgnoresPitch_AndStraightUpKeepsNoHeading()
    {
        Assert.AreEqual(90f, CompassBarMath.Yaw(new Vector3(1f, 5f, 0f)), 0.01f);
        Assert.IsFalse(CompassBarMath.TryYaw(Vector3.up, out _));
    }

    [Test]
    public void DeltaAngle_WrapsOver180()
    {
        Assert.AreEqual(20f, CompassBarMath.DeltaAngle(350f, 10f), 0.01f);
        Assert.AreEqual(-20f, CompassBarMath.DeltaAngle(10f, 350f), 0.01f);
        Assert.AreEqual(10f, CompassBarMath.DeltaAngle(-175f, 195f), 0.01f);
        Assert.LessOrEqual(Mathf.Abs(CompassBarMath.DeltaAngle(0f, 180f)), 180f);
    }

    [Test]
    public void Bearing_UsesOnlyXz()
    {
        Assert.AreEqual(90f, CompassBarMath.Bearing(new Vector3(0f, 10f, 0f), new Vector3(5f, -30f, 0f)), 0.01f);
    }

    [Test]
    public void BarPosition_AheadIsCentre_EdgeIsHalfWidth()
    {
        Assert.AreEqual(0f, CompassBarMath.BarPosition(0f, Fov, 300f), 1e-4f);
        Assert.AreEqual(300f, CompassBarMath.BarPosition(80f, Fov, 300f), 1e-3f);
        Assert.AreEqual(-150f, CompassBarMath.BarPosition(-40f, Fov, 300f), 1e-3f);
    }

    [Test]
    public void IsInView_NinetyDegreesRightIsOutsideAt160()
    {
        Assert.IsTrue(CompassBarMath.IsInView(0f, Fov));
        Assert.IsTrue(CompassBarMath.IsInView(80f, Fov));
        Assert.IsFalse(CompassBarMath.IsInView(90f, Fov));
        Assert.IsFalse(CompassBarMath.IsInView(-90f, Fov));
    }

    [Test]
    public void EdgeFade_IsOneInTheMiddle_MonotonicToZeroAtTheEdge()
    {
        Assert.AreEqual(1f, CompassBarMath.EdgeFade(0f, Fov, 0.25f));
        Assert.AreEqual(1f, CompassBarMath.EdgeFade(50f, Fov, 0.25f));
        Assert.AreEqual(0f, CompassBarMath.EdgeFade(80f, Fov, 0.25f));
        Assert.AreEqual(0f, CompassBarMath.EdgeFade(120f, Fov, 0.25f));

        float previous = 1f;
        for (float delta = 0f; delta <= 80f; delta += 0.5f)
        {
            float fade = CompassBarMath.EdgeFade(-delta, Fov, 0.25f);
            Assert.LessOrEqual(fade, previous + 1e-6f, $"not monotonic at {delta}");
            previous = fade;
        }
    }

    [Test]
    public void ClampToEdge_KeepsTargetsBehindAtTheNearerEnd()
    {
        Assert.AreEqual(76f, CompassBarMath.ClampToEdge(120f, Fov, 4f), 1e-4f);
        Assert.AreEqual(-76f, CompassBarMath.ClampToEdge(-170f, Fov, 4f), 1e-4f);
        Assert.AreEqual(30f, CompassBarMath.ClampToEdge(30f, Fov, 4f), 1e-4f);
    }

    [Test]
    public void HeightHint_AboveBelowWithin()
    {
        Assert.AreEqual(1, CompassBarMath.HeightHint(7f, 6f));
        Assert.AreEqual(-1, CompassBarMath.HeightHint(-6.5f, 6f));
        Assert.AreEqual(0, CompassBarMath.HeightHint(6f, 6f));
        Assert.AreEqual(0, CompassBarMath.HeightHint(-2f, 6f));
    }

    [Test]
    public void SelectNearest_TakesNearestWithinRange_NearestFirst()
    {
        var points = new List<Vector3>
        {
            new Vector3(0f, 0f, 40f), new Vector3(0f, 0f, 5f), new Vector3(0f, 0f, 60f),
            new Vector3(0f, 0f, 20f), new Vector3(0f, 0f, 10f), new Vector3(0f, 30f, 30f), // 42 m in 3D
        };
        var result = new List<int>();
        CompassBarMath.SelectNearest(points, Vector3.zero, 50f, 3, result);
        CollectionAssert.AreEqual(new[] { 1, 4, 3 }, result);

        CompassBarMath.SelectNearest(points, Vector3.zero, 50f, 10, result);
        CollectionAssert.AreEqual(new[] { 1, 4, 3, 0, 5 }, result, "60 m is out of range, 3D distance counts");

        CompassBarMath.SelectNearest(points, Vector3.zero, 50f, 0, result);
        Assert.AreEqual(0, result.Count);
    }

    [Test]
    public void MergeByAngle_CombinesCloseTrash_WithCount()
    {
        var lines = new List<CompassMarkerLine>
        {
            Line(CompassMarkerKind.Landmark, 10f),
            Trash(20f, 30f), Trash(-5f, 12f), Trash(22f, 15f), Trash(23f, 40f), Trash(-30f, 8f),
        };
        CompassBarMath.MergeByAngle(lines, 1, 4f);

        Assert.AreEqual(4, lines.Count);
        Assert.AreEqual(CompassMarkerKind.Landmark, lines[0].kind, "lines before start untouched");
        Assert.AreEqual(-30f, lines[1].delta, 1e-4f);
        Assert.AreEqual(-5f, lines[2].delta, 1e-4f);
        CompassMarkerLine merged = lines[3];
        Assert.AreEqual(3, merged.count);
        Assert.AreEqual(15f, merged.distance, 1e-4f, "nearest member's distance");
        Assert.AreEqual((20f + 22f + 23f) / 3f, merged.delta, 1e-4f);
        Assert.AreEqual("×3", CompassBarPresenter.CountLabel(merged.count));
    }

    [Test]
    public void ResolveOverlaps_HigherPriorityStays_LowerMovesDownOrHides()
    {
        var lines = new List<CompassMarkerLine>
        {
            Line(CompassMarkerKind.Trash, 0f, 100f),
            Line(CompassMarkerKind.QuestZone, 0f, 105f),
            Line(CompassMarkerKind.Landmark, 0f, 95f),
            Line(CompassMarkerKind.QuestGiver, 0f, -200f),
        };
        CompassBarMath.ResolveOverlaps(lines, 22f, 2);

        Assert.AreEqual(0, lines[1].row, "quest zone keeps the bar");
        Assert.AreEqual(1, lines[2].row, "reef moves down a row");
        Assert.AreEqual(-1, lines[0].row, "trash has no free row left");
        Assert.IsFalse(lines[0].Visible);
        Assert.AreEqual(0, lines[3].row, "far apart = no overlap");
    }

    [Test]
    public void CenterMostIndex_OnlyNearestVisibleWithinAngle()
    {
        var lines = new List<CompassMarkerLine>
        {
            Line(CompassMarkerKind.Landmark, 6f),
            Line(CompassMarkerKind.Trash, -3f),
            Line(CompassMarkerKind.QuestGiver, 1f),
        };
        CompassMarkerLine hidden = lines[2];
        hidden.row = -1;
        lines[2] = hidden;
        Assert.AreEqual(1, CompassBarMath.CenterMostIndex(lines, 8f));

        var far = new List<CompassMarkerLine> { Line(CompassMarkerKind.Landmark, 12f) };
        Assert.AreEqual(-1, CompassBarMath.CenterMostIndex(far, 8f));

        CompassMarkerLine clamped = Line(CompassMarkerKind.QuestZone, 0f);
        clamped.clamped = true;
        Assert.AreEqual(-1, CompassBarMath.CenterMostIndex(new List<CompassMarkerLine> { clamped }, 8f));
    }

    [Test]
    public void Priority_QuestZoneOverGiverOverReefOverTrash()
    {
        Assert.Greater(CompassBarMath.Priority(CompassMarkerKind.QuestZone), CompassBarMath.Priority(CompassMarkerKind.QuestGiver));
        Assert.Greater(CompassBarMath.Priority(CompassMarkerKind.QuestGiver), CompassBarMath.Priority(CompassMarkerKind.Landmark));
        Assert.Greater(CompassBarMath.Priority(CompassMarkerKind.Landmark), CompassBarMath.Priority(CompassMarkerKind.Trash));
    }

    [Test]
    public void DistanceAlpha_FadesWithDistance()
    {
        Assert.AreEqual(1f, CompassBarMath.DistanceAlpha(0f, 50f, 0.35f), 1e-4f);
        Assert.AreEqual(0.35f, CompassBarMath.DistanceAlpha(50f, 50f, 0.35f), 1e-4f);
        Assert.Greater(CompassBarMath.DistanceAlpha(10f, 50f, 0.35f), CompassBarMath.DistanceAlpha(40f, 50f, 0.35f));
    }

    private static CompassMarkerLine Line(CompassMarkerKind kind, float delta, float x = 0f) =>
        new CompassMarkerLine { kind = kind, delta = delta, x = x, alpha = 1f, count = 1 };

    private static CompassMarkerLine Trash(float delta, float distance) =>
        new CompassMarkerLine { kind = CompassMarkerKind.Trash, delta = delta, distance = distance, alpha = 1f, count = 1 };
}
