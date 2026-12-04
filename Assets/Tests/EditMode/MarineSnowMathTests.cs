using NUnit.Framework;
using UnityEngine;

public class MarineSnowMathTests
{
    private static readonly Vector3 Volume = new Vector3(30f, 20f, 30f);

    [Test]
    public void WrapAroundCamera_StaysInsideTheVolumeAroundTheCamera()
    {
        var camera = new Vector3(512f, 8f, -77f);
        foreach (var p in new[] { Vector3.zero, new Vector3(1000f, -300f, 45f), new Vector3(-12.5f, 9999f, 0.1f) })
        {
            Vector3 offset = MarineSnowMath.WrapAroundCamera(p, camera, Volume) - camera;
            Assert.That(Mathf.Abs(offset.x), Is.LessThanOrEqualTo(Volume.x * 0.5f));
            Assert.That(Mathf.Abs(offset.y), Is.LessThanOrEqualTo(Volume.y * 0.5f));
            Assert.That(Mathf.Abs(offset.z), Is.LessThanOrEqualTo(Volume.z * 0.5f));
        }
    }

    [Test]
    public void WrapAroundCamera_ParticleDoesNotMoveWhenTheCameraMovesASmallStep()
    {
        var particle = new Vector3(3f, 1f, -4f);
        Vector3 before = MarineSnowMath.WrapAroundCamera(particle, Vector3.zero, Volume);
        Vector3 after = MarineSnowMath.WrapAroundCamera(particle, new Vector3(0.5f, 0f, 0.5f), Volume);
        Assert.That(Vector3.Distance(before, after), Is.LessThan(1e-4f), "particles live in world space");
    }

    [Test]
    public void WrapAroundCamera_ParticleLeftBehindReappearsOnTheOppositeSide()
    {
        var particle = new Vector3(-14f, 0f, 0f);
        var camera = new Vector3(2f, 0f, 0f);
        Vector3 wrapped = MarineSnowMath.WrapAroundCamera(particle, camera, Volume);
        Assert.That(wrapped.x, Is.EqualTo(16f).Within(1e-4f), "moved by exactly one volume width");
    }

    [Test]
    public void Wrap_ZeroSizeIsSafe() => Assert.That(MarineSnowMath.Wrap(5f, 0f), Is.EqualTo(0f));

    [TestCase(0f, 2500, 0)]
    [TestCase(0.35f, 2500, 875)]
    [TestCase(1f, 2500, 2500)]
    [TestCase(2f, 100, 100)]
    [TestCase(1f, 99999, MarineSnowMath.MaxParticlesPerMesh)]
    public void VisibleCount_IsDensityShareOfTheClampedBudget(float density, int max, int expected) =>
        Assert.That(MarineSnowMath.VisibleCount(density, max), Is.EqualTo(expected));

    [Test]
    public void DensityAlpha_FadesNearTheThresholdInsteadOfPopping()
    {
        Assert.That(MarineSnowMath.DensityAlpha(0.1f, 0.5f), Is.EqualTo(1f));
        Assert.That(MarineSnowMath.DensityAlpha(0.6f, 0.5f), Is.EqualTo(0f));
        float edge = MarineSnowMath.DensityAlpha(0.5f - MarineSnowMath.DensityFadeWidth * 0.5f, 0.5f);
        Assert.That(edge, Is.InRange(0.4f, 0.6f));
        Assert.That(MarineSnowMath.IsDrawn(0.6f, 0.5f), Is.False);
    }

    [Test]
    public void NearFade_HidesParticlesAtTheLens()
    {
        Assert.That(MarineSnowMath.NearFade(0.1f, 0.4f, 2f), Is.EqualTo(0f));
        Assert.That(MarineSnowMath.NearFade(1.2f, 0.4f, 2f), Is.EqualTo(0.5f).Within(1e-5f));
        Assert.That(MarineSnowMath.NearFade(5f, 0.4f, 2f), Is.EqualTo(1f));
        Assert.That(MarineSnowMath.NearFade(1f, 2f, 2f), Is.EqualTo(0f), "degenerate range is a hard cut, not NaN");
    }

    [Test]
    public void EdgeFade_IsZeroAtTheWrapBorderAndOneInside()
    {
        Assert.That(MarineSnowMath.EdgeFade(Vector3.zero, Volume), Is.EqualTo(1f));
        Assert.That(MarineSnowMath.EdgeFade(new Vector3(15f, 0f, 0f), Volume), Is.EqualTo(0f));
        Assert.That(MarineSnowMath.EdgeFade(new Vector3(0f, 9.5f, 0f), Volume), Is.InRange(0f, 0.5f));
    }

    [TestCase(1, MarineSnowMath.MinGodRaySteps)]
    [TestCase(12, 12)]
    [TestCase(64, MarineSnowMath.MaxGodRaySteps)]
    public void ClampGodRaySteps_StaysInTheShaderLoopBounds(int steps, int expected) =>
        Assert.That(MarineSnowMath.ClampGodRaySteps(steps), Is.EqualTo(expected));

    [Test]
    public void ShaftFalloff_LongerInClearWater()
    {
        Assert.That(MarineSnowMath.ShaftFalloff(0f, 10f), Is.EqualTo(1f));
        Assert.That(MarineSnowMath.ShaftFalloff(10f, 10f), Is.EqualTo(1f / Mathf.Exp(1f)).Within(1e-5f));
        Assert.That(MarineSnowMath.ShaftFalloff(20f, 35f), Is.GreaterThan(MarineSnowMath.ShaftFalloff(20f, 10f)));
        Assert.That(MarineSnowMath.ShaftFalloff(-5f, 10f), Is.EqualTo(1f), "above the surface nothing is absorbed");
    }

    [Test]
    public void SurfaceEntry_StraightSunEntersDirectlyAbove()
    {
        Vector2 entry = MarineSnowMath.SurfaceEntry(new Vector3(4f, -10f, 7f), Vector3.up, 40f);
        Assert.That(Vector2.Distance(entry, new Vector2(4f, 7f)), Is.LessThan(1e-5f));
    }

    [Test]
    public void SurfaceEntry_SlantedSunEntersTowardsTheSun()
    {
        var sun = new Vector3(0.5f, 0.8660254f, 0f);
        Vector2 entry = MarineSnowMath.SurfaceEntry(new Vector3(0f, 30f, 0f), sun, 40f);
        Assert.That(entry.x, Is.EqualTo(10f * 0.5f / 0.8660254f).Within(1e-4f));
        Assert.That(entry.y, Is.EqualTo(0f).Within(1e-5f));
    }
}
