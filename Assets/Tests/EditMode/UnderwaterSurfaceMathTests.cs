using NUnit.Framework;
using UnityEngine;

public class UnderwaterSurfaceMathTests
{
    private const float Softness = 0.12f;
    private static readonly UnderwaterSurfaceMath.WaveSettings Waves = new UnderwaterSurfaceMath.WaveSettings(0.12f, 6f, 0.5f, 30f);

    private static Vector3 FromZenith(float degrees) =>
        new Vector3(Mathf.Sin(degrees * Mathf.Deg2Rad), Mathf.Cos(degrees * Mathf.Deg2Rad), 0f);

    [Test]
    public void CriticalAngle_IsAboutFortyEightPointSixDegrees()
    {
        Assert.That(UnderwaterSurfaceMath.CriticalAngleDegrees, Is.EqualTo(48.6f).Within(0.05f));
        Assert.That(UnderwaterSurfaceMath.CriticalAngleDegrees, Is.EqualTo(UnderwaterConfig.SnellWindowHalfAngle).Within(0.05f));
    }

    [Test]
    public void StraightUp_LooksThroughTheWindow()
    {
        Assert.That(UnderwaterSurfaceMath.TryRefractToAir(Vector3.up, Vector3.up, out Vector3 air), Is.True);
        Assert.That(Vector3.Angle(air, Vector3.up), Is.LessThan(0.01f));
        Assert.That(UnderwaterSurfaceMath.Reflectance(1f, Softness), Is.EqualTo(UnderwaterSurfaceMath.NormalReflectance).Within(1e-4f));
    }

    [TestCase(60f)]
    [TestCase(75f)]
    [TestCase(89f)]
    public void FlatView_IsTotallyReflected(float zenith)
    {
        Vector3 dir = FromZenith(zenith);
        Assert.That(UnderwaterSurfaceMath.IsTotallyReflected(dir.y), Is.True);
        Assert.That(UnderwaterSurfaceMath.TryRefractToAir(dir, Vector3.up, out _), Is.False);
        Assert.That(UnderwaterSurfaceMath.Reflectance(dir.y, Softness), Is.EqualTo(1f));
    }

    [Test]
    public void Refraction_InsideWindowBendsAwayFromNormalAndReachesHorizonAtCriticalAngle()
    {
        Assert.That(UnderwaterSurfaceMath.TryRefractToAir(FromZenith(30f), Vector3.up, out Vector3 air), Is.True);
        float airZenith = Vector3.Angle(air, Vector3.up);
        Assert.That(Mathf.Sin(airZenith * Mathf.Deg2Rad), Is.EqualTo(UnderwaterSurfaceMath.WaterRefractiveIndex * 0.5f).Within(1e-3f));

        UnderwaterSurfaceMath.TryRefractToAir(FromZenith(48.5f), Vector3.up, out Vector3 grazing);
        Assert.That(grazing.y, Is.LessThan(0.1f), "just inside the critical angle the sky is seen at the horizon");
    }

    [Test]
    public void Reflectance_RisesMonotonicallyTowardsTheCriticalAngle()
    {
        float previous = 0f;
        for (float zenith = 0f; zenith <= 60f; zenith += 2f)
        {
            float r = UnderwaterSurfaceMath.Reflectance(FromZenith(zenith).y, Softness);
            Assert.That(r, Is.GreaterThanOrEqualTo(previous - 1e-5f));
            previous = r;
        }
        Assert.That(UnderwaterSurfaceMath.Reflectance(FromZenith(30f).y, Softness), Is.LessThan(0.1f));
    }

    [Test]
    public void Normal_WithZeroAmplitudeIsUp()
    {
        var flat = new UnderwaterSurfaceMath.WaveSettings(0f, 6f, 0.5f, 30f);
        UnderwaterSurfaceMath.Sample(new Vector2(3f, -7f), 2f, 0f, flat, UnderwaterSurfaceMath.WaveCount,
            out float height, out Vector2 slope, out float laplacian);

        Assert.That(height, Is.EqualTo(0f));
        Assert.That(laplacian, Is.EqualTo(0f));
        Assert.That(UnderwaterSurfaceMath.Normal(slope, 1f), Is.EqualTo(Vector3.up));
    }

    [Test]
    public void Sample_SlopeAndLaplacianMatchFiniteDifferences()
    {
        var p = new Vector2(12.3f, -4.7f);
        const float t = 1.9f, h = 1e-3f;
        float Height(Vector2 q)
        {
            UnderwaterSurfaceMath.Sample(q, t, 0f, Waves, UnderwaterSurfaceMath.WaveCount, out float y, out _, out _);
            return y;
        }
        UnderwaterSurfaceMath.Sample(p, t, 0f, Waves, UnderwaterSurfaceMath.WaveCount, out float h0, out Vector2 slope, out float lap);

        float dx = (Height(p + new Vector2(h, 0f)) - Height(p - new Vector2(h, 0f))) / (2f * h);
        float dz = (Height(p + new Vector2(0f, h)) - Height(p - new Vector2(0f, h))) / (2f * h);
        Assert.That(slope.x, Is.EqualTo(dx).Within(2e-3f));
        Assert.That(slope.y, Is.EqualTo(dz).Within(2e-3f));

        const float hl = 1e-2f;
        float numericLap = (Height(p + new Vector2(hl, 0f)) + Height(p - new Vector2(hl, 0f))
                          + Height(p + new Vector2(0f, hl)) + Height(p - new Vector2(0f, hl)) - 4f * h0) / (hl * hl);
        Assert.That(lap, Is.EqualTo(numericLap).Within(0.05f * Mathf.Max(1f, Mathf.Abs(lap))));
    }

    [Test]
    public void Waves_ShiftTheWindowEdge()
    {
        Vector3 outside = FromZenith(UnderwaterSurfaceMath.CriticalAngleDegrees + 3f);
        Vector3 inside = FromZenith(UnderwaterSurfaceMath.CriticalAngleDegrees - 3f);
        bool outsideTransmits = false, insideReflects = false;
        for (int i = 0; i < 400; i++)
        {
            var p = new Vector2(i * 0.37f, i * 0.21f);
            UnderwaterSurfaceMath.Sample(p, 0f, 0f, Waves, UnderwaterSurfaceMath.WaveCount, out _, out Vector2 slope, out _);
            Vector3 n = UnderwaterSurfaceMath.Normal(slope, 1f);
            outsideTransmits |= UnderwaterSurfaceMath.TryRefractToAir(outside, n, out _);
            insideReflects |= UnderwaterSurfaceMath.IsTotallyReflected(Vector3.Dot(inside, n));
        }
        Assert.That(outsideTransmits, Is.True, "a wave tilted towards the eye opens the window beyond the flat edge");
        Assert.That(insideReflects, Is.True, "a wave tilted away closes it inside the flat edge");
    }

    [Test]
    public void Waves_SmallerThanAPixelAreFilteredOut()
    {
        Assert.That(UnderwaterSurfaceMath.WaveWeight(0f, 1f), Is.EqualTo(1f));
        Assert.That(UnderwaterSurfaceMath.WaveWeight(0.6f, 1f), Is.EqualTo(0f));

        UnderwaterSurfaceMath.Sample(new Vector2(1f, 2f), 0f, 100f, Waves, UnderwaterSurfaceMath.WaveCount,
            out float height, out Vector2 slope, out _);
        Assert.That(height, Is.EqualTo(0f));
        Assert.That(slope, Is.EqualTo(Vector2.zero));
    }

    [Test]
    public void Visibility_FallsMonotonicallyWithDepth()
    {
        Assert.That(UnderwaterSurfaceMath.Visibility(0f, 25f), Is.EqualTo(1f));
        Assert.That(UnderwaterSurfaceMath.Visibility(25f, 25f), Is.EqualTo(UnderwaterSurfaceMath.VisibilityAtVisibleDepth).Within(1e-4f));
        float previous = 1f;
        for (float d = 1f; d <= 60f; d += 1f)
        {
            float v = UnderwaterSurfaceMath.Visibility(d, 25f);
            Assert.That(v, Is.LessThan(previous));
            previous = v;
        }
        Assert.That(UnderwaterSurfaceMath.Visibility(15f, 25f), Is.GreaterThan(UnderwaterSurfaceMath.Visibility(15f, 12f)),
            "clear water shows the surface from deeper than murky water");
    }

    [Test]
    public void Intersect_HitsThePlaneAbove()
    {
        Assert.That(UnderwaterSurfaceMath.TryIntersect(new Vector3(0f, 10f, 0f), FromZenith(60f), 20f, float.PositiveInfinity, out float t), Is.True);
        Assert.That(t, Is.EqualTo(20f).Within(1e-3f));
    }

    [Test]
    public void Intersect_BehindGeometryIsNone()
    {
        Assert.That(UnderwaterSurfaceMath.TryIntersect(new Vector3(0f, 10f, 0f), Vector3.up, 20f, 5f, out _), Is.False);
    }

    [Test]
    public void Intersect_LookingDownOrFromAboveIsNone()
    {
        Assert.That(UnderwaterSurfaceMath.TryIntersect(new Vector3(0f, 10f, 0f), Vector3.down, 20f, float.PositiveInfinity, out _), Is.False);
        Assert.That(UnderwaterSurfaceMath.TryIntersect(new Vector3(0f, 25f, 0f), Vector3.up, 20f, float.PositiveInfinity, out _), Is.False);
    }

    [Test]
    public void KeepBelowSurface_ClampsOnlyAboveTheMargin()
    {
        Assert.That(UnderwaterSurfaceMath.KeepBelowSurface(new Vector3(1f, 30f, 2f), 20f).y,
            Is.EqualTo(20f - UnderwaterSurfaceMath.CameraSurfaceMargin));
        Assert.That(UnderwaterSurfaceMath.KeepBelowSurface(new Vector3(1f, 5f, 2f), 20f).y, Is.EqualTo(5f));
        Assert.That(UnderwaterSurfaceMath.KeepBelowSurface(new Vector3(1f, 99f, 2f), float.NaN).y, Is.EqualTo(99f));
    }

    [Test]
    public void Footprint_GrowsWithDistanceAndGrazingAngle()
    {
        float near = UnderwaterSurfaceMath.Footprint(10f, 0.001f, 1f);
        Assert.That(UnderwaterSurfaceMath.Footprint(20f, 0.001f, 1f), Is.GreaterThan(near));
        Assert.That(UnderwaterSurfaceMath.Footprint(10f, 0.001f, 0.2f), Is.GreaterThan(near));
    }
}
