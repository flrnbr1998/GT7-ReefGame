using System;
using NUnit.Framework;
using UnityEngine;

public class PlayerMotionMathTests
{
    private const float Clearance = 0.25f;
    private const int Samples = 5;
    private static readonly Func<float, float, float> Flat = (x, z) => 10f;

    private static PlayerMotionSettings Settings() => new PlayerMotionSettings();

    // A model of size × (1, 0.6, 2) metres, as PlayerAvatar reports it: centred over the pivot, underside on it.
    private static Bounds BottomOnPivot(float size) =>
        new Bounds(new Vector3(0f, 0.3f * size, 0f), new Vector3(1f, 0.6f, 2f) * size);

    // The same model centred on the pivot (as PlayerAvatarFactory did before).
    private static Bounds Centred(float size) => new Bounds(Vector3.zero, new Vector3(1f, 0.6f, 2f) * size);

    private static float LowestPoint(Vector3 pivot, Bounds bounds, float pitch, float yaw, float roll)
    {
        float lowest = float.PositiveInfinity;
        Vector3 min = bounds.min, max = bounds.max;
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
            lowest = Mathf.Min(lowest, pivot.y + PlayerMotionMath.Rotate(corner, pitch, yaw, roll).y);
        }
        return lowest;
    }

    // ── Ground rule ───────────────────────────────────────────────────────────

    [Test]
    public void MinPivot_FlatGround_UndersideOnPivot_IsGroundPlusClearance()
    {
        float min = PlayerMotionMath.MinPivotHeight(new Vector3(3f, 0f, 4f), BottomOnPivot(1f), 0f, 0f, 0f, Flat, Clearance, Samples);
        Assert.That(min, Is.EqualTo(10f + Clearance).Within(1e-4f));
    }

    [Test]
    public void MinPivot_CentredModel_LiftsPivotByHalfHeight()
    {
        float min = PlayerMotionMath.MinPivotHeight(Vector3.zero, Centred(1f), 0f, 0f, 0f, Flat, Clearance, Samples);
        Assert.That(min, Is.EqualTo(10f + Clearance + 0.3f).Within(1e-4f), "the pivot itself is not what must clear the ground");
    }

    [TestCase(0.8f)]
    [TestCase(1f)]
    [TestCase(1.25f)]
    public void MinPivot_EveryLookScale_KeepsUndersideAboveGround(float lookScale)
    {
        foreach (float size in new[] { 0.8f, 1.4f, 2f, 10f })
        foreach (Bounds bounds in new[] { BottomOnPivot(size * lookScale), Centred(size * lookScale) })
        {
            float min = PlayerMotionMath.MinPivotHeight(Vector3.zero, bounds, 0f, 37f, 0f, Flat, Clearance, Samples);
            Assert.That(min + bounds.min.y, Is.GreaterThanOrEqualTo(10f + Clearance - 1e-4f), $"size {size} × {lookScale}");
        }
    }

    [Test]
    public void MinPivot_Slope_UsesHighestSampleUnderTheModel()
    {
        // Ground rises 0.5 m per metre towards +z; the bow (z = +1) sits 0.5 m higher than the centre.
        Func<float, float, float> slope = (x, z) => 10f + 0.5f * z;
        float min = PlayerMotionMath.MinPivotHeight(Vector3.zero, BottomOnPivot(1f), 0f, 0f, 0f, slope, Clearance, Samples);
        Assert.That(min, Is.EqualTo(10.5f + Clearance).Within(1e-4f));
    }

    [Test]
    public void MinPivot_StepUnderStern_AndUnderBow_IsCaught()
    {
        Func<float, float, float> stepBehind = (x, z) => z < -0.9f ? 12f : 10f;
        Func<float, float, float> stepAhead = (x, z) => z > 0.9f ? 12f : 10f;
        Bounds bounds = BottomOnPivot(1f);
        Assert.That(PlayerMotionMath.MinPivotHeight(Vector3.zero, bounds, 0f, 0f, 0f, stepBehind, Clearance, Samples),
            Is.EqualTo(12f + Clearance).Within(1e-4f), "stern");
        Assert.That(PlayerMotionMath.MinPivotHeight(Vector3.zero, bounds, 0f, 0f, 0f, stepAhead, Clearance, Samples),
            Is.EqualTo(12f + Clearance).Within(1e-4f), "bow");
    }

    [Test]
    public void MinPivot_FootprintTurnsWithYaw()
    {
        // A rock 0.9 m to the right (+x): under the flank at yaw 0, under the bow at yaw 90° (forward = +x).
        Func<float, float, float> rockRight = (x, z) => x > 0.9f ? 13f : 10f;
        Bounds bounds = BottomOnPivot(1f);
        float facingForward = PlayerMotionMath.MinPivotHeight(Vector3.zero, bounds, 0f, 0f, 0f, rockRight, Clearance, Samples);
        float facingRock = PlayerMotionMath.MinPivotHeight(Vector3.zero, bounds, 0f, 90f, 0f, rockRight, Clearance, Samples);
        Assert.That(facingForward, Is.EqualTo(10f + Clearance).Within(1e-4f), "half-width 0.5 m does not reach the rock");
        Assert.That(facingRock, Is.EqualTo(13f + Clearance).Within(1e-4f), "the bow (1 m) does");
    }

    [Test]
    public void MinPivot_PitchedBody_SternNeverDips()
    {
        Bounds bounds = BottomOnPivot(2f);
        foreach (float pitch in new[] { -30f, -15f, 0f, 15f, 30f })
        {
            float min = PlayerMotionMath.MinPivotHeight(Vector3.zero, bounds, pitch, 20f, 0f, Flat, Clearance, Samples);
            Assert.That(LowestPoint(new Vector3(0f, min, 0f), bounds, pitch, 20f, 0f), Is.GreaterThanOrEqualTo(10f + Clearance - 1e-3f),
                $"pitch {pitch}");
        }
    }

    [Test]
    public void SlopeTilt_FollowsSlopeAndIsLimited()
    {
        Func<float, float, float> gentle = (x, z) => 10f + 0.2f * z;
        Func<float, float, float> steep = (x, z) => 10f + 3f * z;
        Vector2 tilt = PlayerMotionMath.SlopeTilt(Vector3.zero, 0f, BottomOnPivot(1f), gentle, 18f);
        Assert.That(tilt.x, Is.EqualTo(-Mathf.Atan(0.2f) * Mathf.Rad2Deg).Within(1e-3f), "nose up on a rising slope");
        Assert.That(tilt.y, Is.EqualTo(0f).Within(1e-4f));
        Assert.That(PlayerMotionMath.SlopeTilt(Vector3.zero, 0f, BottomOnPivot(1f), steep, 18f).x, Is.EqualTo(-18f).Within(1e-4f));
    }

    // ── Ceiling ───────────────────────────────────────────────────────────────

    [Test]
    public void Ceiling_ModelTopStaysBelowSurfaceMinusMargin()
    {
        PlayerMotionSettings settings = Settings();
        Bounds bounds = BottomOnPivot(2f);
        float top = PlayerMotionMath.TopOffset(bounds, 0f, 0f, 0f);
        float max = PlayerMotionMath.MaxPivotHeight(top, 10f, 50f, settings);
        Assert.That(max + top, Is.EqualTo(50f - settings.surfaceMargin).Within(1e-4f));
        Assert.That(PlayerMotionMath.ClampPivotHeight(80f, 10.25f, max, false), Is.EqualTo(max).Within(1e-4f));
    }

    [Test]
    public void Ceiling_WithoutSurface_UsesFallbackAboveGround_AndOptionalLimit()
    {
        PlayerMotionSettings settings = Settings();
        Assert.That(PlayerMotionMath.MaxPivotHeight(0f, 10f, float.NaN, settings),
            Is.EqualTo(10f + settings.fallbackCeilingAboveGround).Within(1e-4f));
        settings.maxHeightAboveGround = 5f;
        Assert.That(PlayerMotionMath.MaxPivotHeight(0f, 10f, 50f, settings), Is.EqualTo(15f).Within(1e-4f));
    }

    [Test]
    public void Clamp_ShallowWater_GroundWins_GroundedSticksToGround()
    {
        Assert.That(PlayerMotionMath.ClampPivotHeight(5f, 12f, 11f, false), Is.EqualTo(12f), "never in the ground");
        Assert.That(PlayerMotionMath.ClampPivotHeight(20f, 12f, 30f, true), Is.EqualTo(12f), "the crab stays down");
        Assert.That(PlayerMotionMath.ClampPivotHeight(20f, 12f, 30f, false), Is.EqualTo(20f), "a swimmer keeps its height");
    }

    // ── Look + movement ───────────────────────────────────────────────────────

    [Test]
    public void Look_PitchIsClamped_YawWraps()
    {
        float yaw = 0f, pitch = 0f;
        PlayerMotionMath.ApplyLook(ref yaw, ref pitch, new Vector2(0f, 500f), 70f);
        Assert.That(pitch, Is.EqualTo(-70f), "mouse up = look up = negative pitch");
        PlayerMotionMath.ApplyLook(ref yaw, ref pitch, new Vector2(0f, -1000f), 70f);
        Assert.That(pitch, Is.EqualTo(70f));
        PlayerMotionMath.ApplyLook(ref yaw, ref pitch, new Vector2(270f, 0f), 70f);
        Assert.That(yaw, Is.EqualTo(-90f * Mathf.Deg2Rad).Within(1e-4f));
    }

    [Test]
    public void Velocity_WForwardAlongView_ADStrafeWithoutTurning()
    {
        PlayerMotionSettings settings = Settings();
        float yaw = 90f * Mathf.Deg2Rad;
        Vector3 forward = PlayerMotionMath.DesiredVelocity(new Vector2(0f, 1f), 0f, yaw, 0f, false, settings);
        Assert.That(forward.x, Is.EqualTo(settings.swimSpeed).Within(1e-3f), "W swims along the view (+x at yaw 90°)");
        Assert.That(Mathf.Abs(forward.z), Is.LessThan(1e-3f));

        Vector3 right = PlayerMotionMath.DesiredVelocity(new Vector2(1f, 0f), 0f, yaw, 0f, false, settings);
        Assert.That(right.z, Is.EqualTo(-settings.swimSpeed * settings.strafeFactor).Within(1e-3f), "D = right of the view (−z)");
        Assert.That(Mathf.Abs(right.x), Is.LessThan(1e-3f));

        Vector3 back = PlayerMotionMath.DesiredVelocity(new Vector2(0f, -1f), 0f, yaw, 0f, false, settings);
        Assert.That(back.x, Is.EqualTo(-settings.swimSpeed * settings.backwardFactor).Within(1e-3f));
    }

    [Test]
    public void Velocity_LookingUpAndW_Rises_GroundedStaysFlat()
    {
        PlayerMotionSettings settings = Settings();
        Vector3 swim = PlayerMotionMath.DesiredVelocity(new Vector2(0f, 1f), 0f, 0f, -45f, false, settings);
        Assert.That(swim.y, Is.EqualTo(settings.swimSpeed * Mathf.Sin(45f * Mathf.Deg2Rad)).Within(1e-3f));
        Vector3 crab = PlayerMotionMath.DesiredVelocity(new Vector2(0f, 1f), 1f, 0f, -45f, true, settings);
        Assert.That(crab.y, Is.EqualTo(0f));
        Assert.That(crab.z, Is.EqualTo(settings.swimSpeed).Within(1e-3f));
    }

    [Test]
    public void Velocity_VerticalAxis_OnlyForSwimmers()
    {
        PlayerMotionSettings settings = Settings();
        Assert.That(PlayerMotionMath.DesiredVelocity(Vector2.zero, 1f, 0f, 0f, false, settings).y, Is.EqualTo(settings.verticalSpeed));
        Assert.That(PlayerMotionMath.DesiredVelocity(Vector2.zero, -1f, 0f, 0f, true, settings).y, Is.EqualTo(0f));
    }

    [Test]
    public void Velocity_DiagonalIsNotFaster()
    {
        PlayerMotionSettings settings = Settings();
        settings.strafeFactor = 1f;
        Vector3 diagonal = PlayerMotionMath.DesiredVelocity(new Vector2(1f, 1f), 0f, 0f, 0f, false, settings);
        Assert.That(diagonal.magnitude, Is.EqualTo(settings.swimSpeed).Within(1e-3f));
    }

    [Test]
    public void Smoothing_At30Fps_ReachesTargetWithoutOvershoot()
    {
        PlayerMotionSettings settings = Settings();
        var target = new Vector3(0f, 0f, 12f);
        Vector3 velocity = Vector3.zero, change = Vector3.zero;
        float previous = 0f;
        for (int frame = 0; frame < 60; frame++)
        {
            velocity = PlayerMotionMath.SmoothVelocity(velocity, target, ref change, settings, 1f / 30f);
            Assert.That(velocity.z, Is.LessThanOrEqualTo(12f + 1e-4f), "no overshoot");
            Assert.That(velocity.z, Is.GreaterThanOrEqualTo(previous - 1e-5f), "monotonic, no jitter");
            previous = velocity.z;
        }
        Assert.That(velocity.z, Is.EqualTo(12f).Within(0.05f));
    }

    [Test]
    public void Rotate_MatchesUnityEulerConvention()
    {
        AssertVector(PlayerMotionMath.Rotate(Vector3.forward, 0f, 90f, 0f), Vector3.right);
        AssertVector(PlayerMotionMath.Rotate(Vector3.forward, 90f, 0f, 0f), Vector3.down);
        AssertVector(PlayerMotionMath.Rotate(Vector3.right, 0f, 0f, 90f), Vector3.up);
        AssertVector(PlayerMotionMath.LookDirection(0f, -30f), new Vector3(0f, 0.5f, Mathf.Sqrt(3f) / 2f));
    }

    private static void AssertVector(Vector3 actual, Vector3 expected)
    {
        Assert.That(actual.x, Is.EqualTo(expected.x).Within(1e-4f));
        Assert.That(actual.y, Is.EqualTo(expected.y).Within(1e-4f));
        Assert.That(actual.z, Is.EqualTo(expected.z).Within(1e-4f));
    }
}

public class MouseSensitivityTests
{
    [Test]
    public void Step_StaysInRange_FormatUsesDecimalComma()
    {
        Assert.That(MouseSensitivity.Step(MouseSensitivity.Max, 1), Is.EqualTo(MouseSensitivity.Max));
        Assert.That(MouseSensitivity.Step(MouseSensitivity.Min, -1), Is.EqualTo(MouseSensitivity.Min));
        Assert.That(MouseSensitivity.Format(1f), Is.EqualTo("1,0×"));
        Assert.That(MouseSensitivity.Format(1.25f), Is.EqualTo("1,25×"));
    }

    [Test]
    public void Cycle_GoesUpThroughPresetsAndWraps()
    {
        Assert.That(MouseSensitivity.Cycle(1f), Is.EqualTo(1.25f));
        Assert.That(MouseSensitivity.Cycle(1.1f), Is.EqualTo(1.25f));
        Assert.That(MouseSensitivity.Cycle(3f), Is.EqualTo(0.5f));
    }
}
