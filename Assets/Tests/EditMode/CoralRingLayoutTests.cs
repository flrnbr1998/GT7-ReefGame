using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class CoralRingLayoutTests
{
    private readonly CoralRingSettings _s = new CoralRingSettings();

    [Test]
    public void SelectedSlot_HasAngleZero_AndOffsetPointsAtCameraHorizontally()
    {
        Assert.AreEqual(0f, CoralRingLayout.SlotAngle(2, 2f, 5), 1e-4f);
        Vector3 toCamera = new Vector3(3f, 10f, 4f);
        Vector3 offset = CoralRingLayout.SlotOffset(0f, toCamera, 5f);

        Assert.AreEqual(0f, offset.y, 1e-4f);
        Assert.AreEqual(5f, offset.magnitude, 1e-4f);
        Assert.AreEqual(3f / 5f * 5f, offset.x, 1e-4f);
        Assert.AreEqual(4f / 5f * 5f, offset.z, 1e-4f);
    }

    [Test]
    public void Angles_AreEvenlySpaced_AndWrappedToHalfOpenRange()
    {
        const int count = 5;
        for (int i = 0; i < count; i++)
        {
            float a = CoralRingLayout.SlotAngle(i, 0f, count);
            Assert.GreaterOrEqual(a, -180f);
            Assert.Less(a, 180f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(a, i * 72f), 1e-3f);
        }
        Assert.AreEqual(-180f, CoralRingLayout.SlotAngle(1, 0f, 2), 1e-3f);
    }

    [Test]
    public void VerticalTowardCamera_FallsBackToForward()
    {
        Vector3 offset = CoralRingLayout.SlotOffset(0f, new Vector3(0f, 7f, 0f), 3f);
        Assert.AreEqual(0f, offset.x, 1e-4f);
        Assert.AreEqual(3f, offset.z, 1e-4f);
    }

    [Test]
    public void Frontness_IsOneInFront_ZeroBehind()
    {
        Assert.AreEqual(1f, CoralRingLayout.Frontness(0f), 1e-4f);
        Assert.AreEqual(0f, CoralRingLayout.Frontness(180f), 1e-4f);
        Assert.AreEqual(0.5f, CoralRingLayout.Frontness(90f), 1e-4f);
    }

    [Test]
    public void ScaleAndAlpha_AreMonotonicInFrontness_SelectedIsLarger()
    {
        float prevScale = -1f, prevAlpha = -1f;
        for (float f = 0f; f <= 1.0001f; f += 0.1f)
        {
            float scale = CoralRingLayout.SlotScale(f, false, _s);
            float alpha = CoralRingLayout.SlotAlpha(f, _s);
            Assert.GreaterOrEqual(scale, prevScale);
            Assert.GreaterOrEqual(alpha, prevAlpha);
            prevScale = scale;
            prevAlpha = alpha;
        }
        Assert.AreEqual(_s.backScale, CoralRingLayout.SlotScale(0f, false, _s), 1e-4f);
        Assert.AreEqual(_s.backAlpha, CoralRingLayout.SlotAlpha(0f, _s), 1e-4f);
        Assert.AreEqual(_s.selectedScale, CoralRingLayout.SlotScale(1f, true, _s), 1e-4f);
    }

    [Test]
    public void RingRadius_ClampsAndScalesBetween()
    {
        Assert.AreEqual(_s.minRadius, CoralRingLayout.RingRadius(0.1f, _s), 1e-4f);
        Assert.AreEqual(_s.maxRadius, CoralRingLayout.RingRadius(100f, _s), 1e-4f);
        Assert.AreEqual(5f * _s.radiusFactor, CoralRingLayout.RingRadius(5f, _s), 1e-4f);
    }

    [Test]
    public void StepSelection_WrapsOverTheSeam_AndConvergesWithoutOvershoot()
    {
        float shown = 4f, velocity = 0f;
        float prevDistance = 1f;
        for (int frame = 0; frame < 60; frame++)
        {
            shown = CoralRingLayout.StepSelection(shown, 0, 5, ref velocity, 0.12f, 1f / 60f);
            Assert.GreaterOrEqual(shown, 0f);
            Assert.Less(shown, 5f);
            Assert.IsFalse(shown > 3f && shown < 4f, "must not run the long way round");
            float distance = Mathf.Min(shown, 5f - shown);
            Assert.LessOrEqual(distance, prevDistance + 1e-4f, "no overshoot");
            prevDistance = distance;
        }
        Assert.AreEqual(0f, Mathf.Min(shown, 5f - shown), 0.02f);
    }

    [Test]
    public void StepSelection_SingleSlotReturnsTarget()
    {
        float velocity = 0f;
        Assert.AreEqual(0f, CoralRingLayout.StepSelection(0.4f, 0, 1, ref velocity, 0.12f, 0.016f));
    }

    [Test]
    public void OrderBackToFront_BackFirst_SelectedLast_TiesByIndex()
    {
        var angles = new List<float>();
        for (int i = 0; i < 5; i++) angles.Add(CoralRingLayout.SlotAngle(i, 0f, 5));
        var order = new List<int>();
        CoralRingLayout.OrderBackToFront(angles, order);

        Assert.AreEqual(5, order.Count);
        Assert.AreEqual(0, order[4]);
        CollectionAssert.AreEquivalent(new[] { 2, 3 }, order.GetRange(0, 2));
        CollectionAssert.AreEquivalent(new[] { 1, 4 }, order.GetRange(2, 2));

        var ties = new List<float> { 90f, -90f, 90f };
        CoralRingLayout.OrderBackToFront(ties, order);
        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, order);
    }
}
