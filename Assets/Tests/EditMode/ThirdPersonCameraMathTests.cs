using NUnit.Framework;
using UnityEngine;

public class ThirdPersonCameraMathTests
{
    private static PlayerCameraSettings Settings() => new PlayerCameraSettings();

    [Test]
    public void Distance_GrowsWithModelSize_WithinLimits()
    {
        PlayerCameraSettings settings = Settings();
        float small = ThirdPersonCameraMath.Distance(0.1f, 1f, 1f, settings);
        float shark = ThirdPersonCameraMath.Distance(1.2f, 1f, 1f, settings);
        float turtle = ThirdPersonCameraMath.Distance(6f, 1f, 1f, settings);
        Assert.That(small, Is.EqualTo(settings.minDistance).Within(1e-4f), "tiny animals keep a usable distance");
        Assert.That(shark, Is.GreaterThan(small));
        Assert.That(turtle, Is.EqualTo(6f * settings.distanceFactor + settings.baseDistance).Within(1e-4f));
        Assert.That(ThirdPersonCameraMath.Distance(100f, 1f, 1f, settings), Is.EqualTo(settings.maxDistance).Within(1e-4f));
    }

    [Test]
    public void Distance_ScalesWithZoomAndCatalogFactor()
    {
        PlayerCameraSettings settings = Settings();
        float baseDistance = ThirdPersonCameraMath.Distance(4f, 1f, 1f, settings);
        Assert.That(ThirdPersonCameraMath.Distance(4f, 1.5f, 1f, settings), Is.EqualTo(baseDistance * 1.5f).Within(1e-4f));
        Assert.That(ThirdPersonCameraMath.Distance(4f, 1f, 1.2f, settings), Is.EqualTo(baseDistance * 1.2f).Within(1e-4f));
        Assert.That(ThirdPersonCameraMath.Distance(4f, 99f, 1f, settings), Is.EqualTo(baseDistance * settings.maxZoom).Within(1e-4f));
    }

    [Test]
    public void Zoom_WheelTowardsScreen_MovesCloser_Clamped()
    {
        PlayerCameraSettings settings = Settings();
        Assert.That(ThirdPersonCameraMath.StepZoom(1f, 1f, settings), Is.EqualTo(1f - settings.zoomStep).Within(1e-4f));
        Assert.That(ThirdPersonCameraMath.StepZoom(1f, 100f, settings), Is.EqualTo(settings.minZoom));
        Assert.That(ThirdPersonCameraMath.StepZoom(1f, -100f, settings), Is.EqualTo(settings.maxZoom));
    }

    [Test]
    public void Framing_AimAboveFocus_CharacterBelowCentre()
    {
        PlayerCameraSettings settings = Settings();
        Vector3 focus = ThirdPersonCameraMath.Focus(new Vector3(0f, 10f, 0f), 2f, settings);
        Vector3 aim = ThirdPersonCameraMath.AimPoint(focus, 2f, settings);
        Assert.That(focus.y, Is.EqualTo(10f + 2f * settings.focusHeightFactor).Within(1e-4f));
        Assert.That(aim.y, Is.GreaterThan(focus.y));
        Vector3 camera = ThirdPersonCameraMath.Position(aim, Vector3.forward, 8f);
        Assert.That(camera, Is.EqualTo(aim - Vector3.forward * 8f));
    }

    [Test]
    public void Obstacle_PullsIn_ToHitDistance_NotCloserThanMinimum()
    {
        PlayerCameraSettings settings = Settings();
        Assert.That(ThirdPersonCameraMath.ClearDistance(10f, false, 0f, settings.minCameraDistance), Is.EqualTo(10f));
        Assert.That(ThirdPersonCameraMath.ClearDistance(10f, true, 3f, settings.minCameraDistance), Is.EqualTo(3f));
        Assert.That(ThirdPersonCameraMath.ClearDistance(10f, true, 0.01f, settings.minCameraDistance),
            Is.EqualTo(settings.minCameraDistance));
    }

    [Test]
    public void Smoothing_PullsInAtOnce_EasesOutWithoutOvershoot()
    {
        Assert.That(ThirdPersonCameraMath.SmoothDistance(10f, 3f, 3f, 1f / 30f), Is.EqualTo(3f), "never a frame inside a rock");
        Assert.That(ThirdPersonCameraMath.SmoothDistance(float.NaN, 7f, 3f, 1f / 30f), Is.EqualTo(7f), "first frame");

        float distance = 3f, previous = 3f;
        for (int frame = 0; frame < 120; frame++)
        {
            distance = ThirdPersonCameraMath.SmoothDistance(distance, 10f, 3f, 1f / 30f);
            Assert.That(distance, Is.LessThanOrEqualTo(10f));
            Assert.That(distance, Is.GreaterThanOrEqualTo(previous));
            previous = distance;
        }
        Assert.That(distance, Is.EqualTo(10f).Within(0.01f));
        Assert.That(ThirdPersonCameraMath.SmoothDistance(3f, 10f, 3f, 1f / 30f), Is.LessThan(4f), "slow out");
    }

    [Test]
    public void MinimumHeight_AboveTerrain()
    {
        Vector3 below = ThirdPersonCameraMath.KeepAbove(new Vector3(1f, 4f, 2f), 5f, 0.8f);
        Assert.That(below, Is.EqualTo(new Vector3(1f, 5.8f, 2f)));
        Vector3 above = ThirdPersonCameraMath.KeepAbove(new Vector3(1f, 9f, 2f), 5f, 0.8f);
        Assert.That(above.y, Is.EqualTo(9f));
    }

    [Test]
    public void HideModel_OnlyWhenCameraInsideTheBody()
    {
        PlayerCameraSettings settings = Settings();
        Assert.That(ThirdPersonCameraMath.HideModel(10f, 2f, settings), Is.False);
        Assert.That(ThirdPersonCameraMath.HideModel(1f, 2f, settings), Is.True);
    }
}
