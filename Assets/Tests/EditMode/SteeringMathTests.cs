using NUnit.Framework;
using UnityEngine;

public class SteeringMathTests
{
    private static readonly int[] AllThree = { 0, 1, 2 };

    [Test]
    public void Separation_PushesAwayFromCloseNeighbour()
    {
        var positions = new[] { Vector3.zero, new Vector3(0.5f, 0f, 0f), new Vector3(10f, 0f, 0f) };

        Vector3 push = SteeringMath.Separation(0, positions, AllThree, 3, 1f);

        Assert.Less(push.x, 0f);
        Assert.AreEqual(0f, push.y, 1e-5f);
        Assert.AreEqual(0f, push.z, 1e-5f);
    }

    [Test]
    public void Separation_IgnoresNeighboursOutsideRadius()
    {
        var positions = new[] { Vector3.zero, new Vector3(5f, 0f, 0f), new Vector3(0f, 0f, 7f) };

        Assert.AreEqual(Vector3.zero, SteeringMath.Separation(0, positions, AllThree, 3, 1f));
    }

    [Test]
    public void Cohesion_PointsToNeighbourCentre()
    {
        var positions = new[] { Vector3.zero, new Vector3(2f, 0f, 0f), new Vector3(0f, 0f, 2f) };

        Vector3 pull = SteeringMath.Cohesion(0, positions, AllThree, 3);

        Assert.AreEqual(1f, pull.x, 1e-5f);
        Assert.AreEqual(1f, pull.z, 1e-5f);
    }

    [Test]
    public void Alignment_SteersTowardsAverageNeighbourVelocity()
    {
        var velocities = new[] { Vector3.zero, Vector3.forward, Vector3.forward };

        Assert.AreEqual(Vector3.forward, SteeringMath.Alignment(0, velocities, AllThree, 3));
    }

    [Test]
    public void BoxBounds_ZeroInsideSoftZone_PushesBackOutside()
    {
        Vector3 center = new Vector3(500f, 20f, 500f);
        Vector3 halfExtents = new Vector3(10f, 5f, 10f);

        Assert.AreEqual(Vector3.zero, SteeringMath.BoxBounds(center + new Vector3(3f, 1f, -3f), center, halfExtents, 2f));

        Vector3 push = SteeringMath.BoxBounds(center + new Vector3(12f, 0f, -12f), center, halfExtents, 2f);
        Assert.Less(push.x, 0f);
        Assert.Greater(push.z, 0f);
    }

    [Test]
    public void SphereBounds_PushesTowardsCentreWhenOutside()
    {
        Vector3 push = SteeringMath.SphereBounds(new Vector3(0f, 0f, 20f), Vector3.zero, 10f, 2f);

        Assert.Less(push.z, 0f);
        Assert.AreEqual(Vector3.zero, SteeringMath.SphereBounds(new Vector3(0f, 0f, 5f), Vector3.zero, 10f, 2f));
    }

    [TestCase(0.1f)]
    [TestCase(3f)]
    [TestCase(50f)]
    public void ClampSpeed_StaysWithinMinMax(float inputSpeed)
    {
        Vector3 clamped = SteeringMath.ClampSpeed(new Vector3(1f, 1f, 0f).normalized * inputSpeed, 1f, 4f);

        Assert.GreaterOrEqual(clamped.magnitude, 1f - 1e-4f);
        Assert.LessOrEqual(clamped.magnitude, 4f + 1e-4f);
    }

    [Test]
    public void ClampSpeed_ZeroVelocity_ReturnsMinSpeed()
    {
        Assert.AreEqual(2f, SteeringMath.ClampSpeed(Vector3.zero, 2f, 4f).magnitude, 1e-5f);
    }

    [Test]
    public void ClampPitch_LimitsSteepDirection_KeepsHeading()
    {
        Vector3 clamped = SteeringMath.ClampPitch(new Vector3(1f, 10f, 0f), 30f);

        Assert.AreEqual(30f, Mathf.Asin(clamped.y) * Mathf.Rad2Deg, 0.01f);
        Assert.Greater(clamped.x, 0f);
        Assert.AreEqual(1f, clamped.magnitude, 1e-4f);
    }

    [Test]
    public void ClampPitch_StraightDown_NeverFlipsOverhead()
    {
        Vector3 clamped = SteeringMath.ClampPitch(Vector3.down, 20f);

        Assert.AreEqual(-20f, Mathf.Asin(clamped.y) * Mathf.Rad2Deg, 0.01f);
    }

    [Test]
    public void Flee_StrongerWhenCloser_ZeroOutsideRadius()
    {
        Vector3 near = SteeringMath.Flee(new Vector3(1f, 0f, 0f), Vector3.zero, 10f);
        Vector3 far = SteeringMath.Flee(new Vector3(8f, 0f, 0f), Vector3.zero, 10f);

        Assert.Greater(near.x, far.x);
        Assert.Greater(far.x, 0f);
        Assert.AreEqual(Vector3.zero, SteeringMath.Flee(new Vector3(12f, 0f, 0f), Vector3.zero, 10f));
    }

    [Test]
    public void GroundClearance_ZeroAboveMinimum_OneAtGround()
    {
        Assert.AreEqual(0f, SteeringMath.GroundClearance(10f, 2f, 3f));
        Assert.AreEqual(1f, SteeringMath.GroundClearance(2f, 2f, 3f), 1e-5f);
        Assert.AreEqual(1f / 3f, SteeringMath.GroundClearance(4f, 2f, 3f), 1e-4f);
    }

    [Test]
    public void LeashStrength_RisesOnlyInsideSoftZone()
    {
        Assert.AreEqual(0f, SteeringMath.LeashStrength(new Vector3(5f, 0f, 0f), Vector3.zero, 20f, 5f));
        Assert.AreEqual(0.5f, SteeringMath.LeashStrength(new Vector3(17.5f, 30f, 0f), Vector3.zero, 20f, 5f), 1e-4f);
        Assert.AreEqual(1f, SteeringMath.LeashStrength(new Vector3(40f, 0f, 0f), Vector3.zero, 20f, 5f));
    }

    [Test]
    public void PointInDisc_StaysWithinRadius()
    {
        Vector3 home = new Vector3(500f, 3f, 500f);
        for (int i = 0; i < 20; i++)
        {
            Vector3 point = SteeringMath.PointInDisc(home, 15f, i / 20f, (i * 7 % 20) / 20f);
            Assert.LessOrEqual(Vector3.Distance(point, home), 15f + 1e-3f);
            Assert.AreEqual(home.y, point.y);
        }
    }

    [Test]
    public void YawRate_TurningRight_IsPositive()
    {
        Assert.Greater(SteeringMath.YawRate(Vector3.forward, Vector3.right, 1f), 0f);
        Assert.Less(SteeringMath.YawRate(Vector3.forward, Vector3.left, 1f), 0f);
    }

    [Test]
    public void JellyPulse_RisesDuringStroke_SinksAfterwards()
    {
        Assert.Greater(SteeringMath.JellyPulse(0.15f, 0.3f, 1f, 0.2f), 0f);
        Assert.AreEqual(-0.2f, SteeringMath.JellyPulse(0.6f, 0.3f, 1f, 0.2f), 1e-5f);
        Assert.AreEqual(SteeringMath.JellyPulse(0.15f, 0.3f, 1f, 0.2f), SteeringMath.JellyPulse(1.15f, 0.3f, 1f, 0.2f), 1e-5f);
    }
}
