using NUnit.Framework;
using UnityEngine;

public class TrashGroundRuleTests
{
    [Test]
    public void Resting_OnOrAboveTheFloor_IsLeftAlone()
    {
        Assert.IsFalse(TrashGroundRule.IsBelowGround(10f, 10f));
        Assert.IsFalse(TrashGroundRule.IsBelowGround(14f, 10f));
        Assert.AreEqual(14f, TrashGroundRule.Corrected(14f, 10f));
    }

    [Test]
    public void SlightlyBelowTheSampledHeight_IsTolerated()
    {
        float y = 10f - TrashGroundRule.FallThroughTolerance * 0.5f;
        Assert.IsFalse(TrashGroundRule.IsBelowGround(y, 10f));
        Assert.AreEqual(y, TrashGroundRule.Corrected(y, 10f));
    }

    [Test]
    public void FallenThrough_IsPutBackAboveTheFloor()
    {
        Assert.IsTrue(TrashGroundRule.IsBelowGround(-50f, 10f));
        Assert.AreEqual(10f + TrashGroundRule.LiftAboveGround, TrashGroundRule.Corrected(-50f, 10f));
    }

    [Test]
    public void InsideArea_LeavesPointsOnTheTerrain_AndPullsOffEdgePointsBack()
    {
        var area = new Rect(100f, 200f, 50f, 80f);
        Assert.AreEqual(new Vector2(120f, 230f), TrashGroundRule.InsideArea(new Vector2(120f, 230f), area));
        Vector2 off = TrashGroundRule.InsideArea(new Vector2(170f, 150f), area);
        Assert.AreEqual(150f - TrashGroundRule.EdgeInset, off.x, 1e-4f);
        Assert.AreEqual(200f + TrashGroundRule.EdgeInset, off.y, 1e-4f);
    }

    [Test]
    public void InsideArea_TinyArea_StaysInside()
    {
        var area = new Rect(0f, 0f, 1f, 1f);
        Vector2 p = TrashGroundRule.InsideArea(new Vector2(5f, -5f), area);
        Assert.IsTrue(area.Contains(p));
    }

    [Test]
    public void TickStagger_StaysInsideTheInterval_AndIsStablePerSeed()
    {
        for (int seed = -500; seed < 500; seed += 7)
        {
            float delay = TickStagger.FirstDelay(seed, 0.4f);
            Assert.That(delay, Is.GreaterThanOrEqualTo(0f).And.LessThan(0.4f));
            Assert.AreEqual(delay, TickStagger.FirstDelay(seed, 0.4f));
        }
        Assert.AreEqual(0f, TickStagger.FirstDelay(42, 0f));
    }

    [Test]
    public void TickStagger_SpreadsConsecutiveIds()
    {
        var seen = new System.Collections.Generic.HashSet<float>();
        for (int seed = 0; seed < 50; seed++) seen.Add(TickStagger.FirstDelay(seed, 1f));
        Assert.That(seen.Count, Is.GreaterThan(25));
    }
}
