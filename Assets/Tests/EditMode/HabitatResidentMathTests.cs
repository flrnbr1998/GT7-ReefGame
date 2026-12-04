using NUnit.Framework;
using UnityEngine;

public class HabitatResidentMathTests
{
    private static readonly Vector3 Center = new Vector3(100f, 5f, 200f);

    [Test]
    public void GroupSize_IsDeterministicPerGarden_AndInRange()
    {
        Vector3 anchor = new Vector3(512.3f, 4f, 471.8f);
        int seed = HabitatResidentMath.Seed(HabitatSpecies.Bluegill, anchor);
        Assert.AreEqual(seed, HabitatResidentMath.Seed(HabitatSpecies.Bluegill, anchor + new Vector3(0.05f, 3f, 0.05f)),
            "same garden after loading (height and float noise do not matter)");
        Assert.AreNotEqual(seed, HabitatResidentMath.Seed(HabitatSpecies.Clownfish, anchor));

        int size = HabitatResidentMath.GroupSize(seed, 8, 12, 0);
        Assert.AreEqual(size, HabitatResidentMath.GroupSize(seed, 8, 12, 0));
        bool varies = false;
        for (int x = 0; x < 200; x++)
        {
            int s = HabitatResidentMath.GroupSize(HabitatResidentMath.Seed(HabitatSpecies.Bluegill, new Vector3(x * 7f, 0f, 3f)), 8, 12, 0);
            Assert.That(s, Is.InRange(8, 12));
            if (s != size) varies = true;
        }
        Assert.IsTrue(varies);
    }

    [Test]
    public void GroupSize_NeverAboveTheResidentsCap()
    {
        for (int seed = 0; seed < 100; seed++)
            Assert.That(HabitatResidentMath.GroupSize(seed, 3, 5, 4), Is.InRange(3, 4));
        Assert.AreEqual(1, HabitatResidentMath.GroupSize(7, 1, 1, 0));
    }

    [Test]
    public void Random_Alternate_SizeFactor_AreStableAndBounded()
    {
        int alternates = 0;
        for (int i = 0; i < 1000; i++)
        {
            float r = HabitatResidentMath.Random01(42, i, 3);
            Assert.That(r, Is.GreaterThanOrEqualTo(0f).And.LessThan(1f));
            Assert.AreEqual(r, HabitatResidentMath.Random01(42, i, 3));
            if (HabitatResidentMath.UseAlternate(42, i, 0.5f)) alternates++;
            Assert.That(HabitatResidentMath.SizeFactor(42, i, 0.1f), Is.InRange(0.9f, 1.1f));
        }
        Assert.That(alternates, Is.InRange(400, 600));
        Assert.IsFalse(HabitatResidentMath.UseAlternate(42, 1, 0f));
    }

    [Test]
    public void HeightBand_OverGround_BelowSurface()
    {
        HabitatResidentMath.HeightBand(10f, 50f, 0.5f, 3f, 1f, out float low, out float high);
        Assert.AreEqual(10.5f, low, 1e-4f);
        Assert.AreEqual(13f, high, 1e-4f);

        HabitatResidentMath.HeightBand(10f, 12f, 0.5f, 3f, 1f, out low, out high);
        Assert.AreEqual(11f, high, 1e-4f, "surface − margin caps the band");
        Assert.LessOrEqual(low, high);

        HabitatResidentMath.HeightBand(10f, 10.5f, 0.5f, 3f, 1f, out low, out high);
        Assert.AreEqual(9.5f, high, 1e-4f, "too shallow: the surface wins");
        Assert.AreEqual(high, low, 1e-4f);

        HabitatResidentMath.HeightBand(10f, float.NaN, 4f, 9f, 1f, out low, out high);
        Assert.AreEqual(14f, low, 1e-4f);
        Assert.AreEqual(19f, high, 1e-4f);
    }

    [Test]
    public void Targets_StayInTheHomeDisc()
    {
        for (int i = 0; i < 500; i++)
        {
            float u = HabitatResidentMath.Random01(1, i, 0), v = HabitatResidentMath.Random01(1, i, 1);
            Assert.LessOrEqual(HabitatResidentMath.HorizontalDistance(HabitatResidentMath.PointInHome(Center, 8f, u, v), Center), 8f + 1e-3f);
        }
        Vector3 outside = Center + new Vector3(30f, 7f, -40f);
        Vector3 clamped = HabitatResidentMath.ClampToHome(outside, Center, 10f);
        Assert.AreEqual(10f, HabitatResidentMath.HorizontalDistance(clamped, Center), 1e-3f);
        Assert.AreEqual(outside.y, clamped.y, "height is the band's business");
        Vector3 inside = Center + new Vector3(1f, 0f, 1f);
        Assert.AreEqual(inside, HabitatResidentMath.ClampToHome(inside, Center, 10f));
    }

    [Test]
    public void Family_StaysCloseToTheAnchor_ExcursionUsesTheRadius()
    {
        float farthestHome = 0f, farthestExcursion = 0f;
        for (int i = 0; i < 500; i++)
        {
            float u = HabitatResidentMath.Random01(2, i, 0), v = HabitatResidentMath.Random01(2, i, 1);
            farthestHome = Mathf.Max(farthestHome, HabitatResidentMath.HorizontalDistance(
                HabitatResidentMath.FamilyTarget(Center, 3f, false, u, v), Center));
            farthestExcursion = Mathf.Max(farthestExcursion, HabitatResidentMath.HorizontalDistance(
                HabitatResidentMath.FamilyTarget(Center, 3f, true, u, v), Center));
        }
        Assert.LessOrEqual(farthestHome, 3f * HabitatResidentMath.FamilyHomeShare + 1e-3f);
        Assert.Greater(farthestExcursion, 3f * HabitatResidentMath.FamilyHomeShare);
        Assert.LessOrEqual(farthestExcursion, 3f + 1e-3f);
    }

    [Test]
    public void Glide_FliesACircleInsideTheRadius_AndBanksIntoTheTurn()
    {
        for (int k = 0; k < 16; k++)
        {
            Vector3 p = HabitatResidentMath.GlidePoint(Center, 14f, k * 0.4f);
            Assert.AreEqual(14f * HabitatResidentMath.GlideRadiusShare, HabitatResidentMath.HorizontalDistance(p, Center), 1e-3f);
        }
        float omega = HabitatResidentMath.GlideAngularSpeed(2f, 14f);
        Assert.AreEqual(2f, omega * 14f * HabitatResidentMath.GlideRadiusShare, 1e-4f, "angular speed matches the swim speed");

        Assert.Less(HabitatResidentMath.GlideBank(30f, 25f), 0f, "right turn rolls right (negative z)");
        Assert.Greater(HabitatResidentMath.GlideBank(-30f, 25f), 0f);
        Assert.AreEqual(-25f, HabitatResidentMath.GlideBank(1000f, 25f), 1e-4f);
    }

    [Test]
    public void Patrol_PairIsOffsetOnTheEdge()
    {
        for (float t = 0f; t < 20f; t += 2.5f)
        {
            float a0 = HabitatResidentMath.PatrolAngle(t, 2.5f, 22f, 0, 2);
            float a1 = HabitatResidentMath.PatrolAngle(t, 2.5f, 22f, 1, 2);
            Vector3 p0 = HabitatResidentMath.PatrolPoint(Center, 22f, a0);
            Vector3 p1 = HabitatResidentMath.PatrolPoint(Center, 22f, a1);
            Assert.AreEqual(22f * HabitatResidentMath.PatrolEdgeShare, HabitatResidentMath.HorizontalDistance(p0, Center), 1e-3f);
            Assert.AreEqual(2f * 22f * HabitatResidentMath.PatrolEdgeShare, HabitatResidentMath.HorizontalDistance(p0, p1), 1e-2f,
                "the two are on opposite sides");
        }
        Assert.Greater(HabitatResidentMath.PatrolAngle(1f, 2.5f, 22f, 0, 2), HabitatResidentMath.PatrolAngle(0f, 2.5f, 22f, 0, 2));
    }

    [Test]
    public void MoveIn_StartsOutsideAndAwayFromThePlayer()
    {
        Vector3 player = Center + new Vector3(-15f, 0f, 5f);
        Vector3 away = (Center - player).normalized;
        for (int i = 0; i < 6; i++)
        {
            Vector3 start = HabitatResidentMath.MoveInStart(Center, 6f, player, i, 6, HabitatResidentMath.Random01(3, i, 8));
            float distance = HabitatResidentMath.HorizontalDistance(start, Center);
            Assert.That(distance, Is.InRange(6f + HabitatResidentMath.MoveInDistanceMin - 1e-3f, 6f + HabitatResidentMath.MoveInDistanceMax + 1e-3f));
            Vector3 direction = (start - Center).normalized;
            Assert.Greater(Vector3.Dot(direction, away), Mathf.Cos((HabitatResidentMath.MoveInSpreadDegrees * 0.5f + 1f) * Mathf.Deg2Rad));
            Assert.Greater(HabitatResidentMath.HorizontalDistance(start, player), HabitatResidentMath.HorizontalDistance(Center, player));
        }
        Assert.AreNotEqual(HabitatResidentMath.MoveInStart(Center, 6f, player, 0, 6, 0.5f),
                           HabitatResidentMath.MoveInStart(Center, 6f, player, 5, 6, 0.5f), "spread around the direction");
    }

    [Test]
    public void MoveIn_AppearsInPlace_WhenRestoredOrPlayerFar()
    {
        Assert.IsTrue(HabitatResidentMath.AppearsInPlace(true, true, Center, Center));
        Assert.IsFalse(HabitatResidentMath.AppearsInPlace(false, true, Center, Center + new Vector3(30f, 0f, 0f)));
        Assert.IsTrue(HabitatResidentMath.AppearsInPlace(false, true, Center, Center + new Vector3(61f, 0f, 0f)));
        Assert.IsTrue(HabitatResidentMath.AppearsInPlace(false, false, Center, Vector3.zero));
    }

    [Test]
    public void MoveOut_GoesOutward()
    {
        Vector3 position = Center + new Vector3(2f, 1f, 0f);
        Vector3 target = HabitatResidentMath.MoveOutTarget(position, Center, 25f);
        Assert.AreEqual(27f, HabitatResidentMath.HorizontalDistance(target, Center), 1e-3f);
        Assert.AreEqual(position.y, target.y);
    }

    [Test]
    public void Seek_ReachesTheTargetWithoutOvershooting_AndStaysInTheDisc()
    {
        Vector3 position = Center + new Vector3(5f, 0f, 0f);
        Vector3 velocity = Vector3.zero;
        Vector3 target = Center;
        for (int frame = 0; frame < 600; frame++)
        {
            velocity = HabitatResidentMath.Seek(velocity, position, target, 1.5f, 1f, 4f, 1f / 30f);
            Assert.LessOrEqual(velocity.magnitude, 1.5f + 1e-3f);
            position = HabitatResidentMath.ClampToHome(position + velocity / 30f, Center, 6f);
            Assert.Greater(position.x, Center.x - 0.3f, "does not overshoot");
        }
        Assert.Less(Vector3.Distance(position, target), 0.1f);
    }

    [Test]
    public void Glow_PulsesAndIsBrighterInMurkyWater()
    {
        float min = float.MaxValue, max = 0f;
        for (float t = 0f; t < HabitatResidentMath.GlowPeriod; t += 0.05f)
        {
            float g = HabitatResidentMath.GlowIntensity(t, 0f, 2f, 1f);
            min = Mathf.Min(min, g);
            max = Mathf.Max(max, g);
        }
        Assert.AreEqual(2f * HabitatResidentMath.GlowMinShare, min, 0.02f);
        Assert.AreEqual(2f, max, 0.02f);
        Assert.AreNotEqual(HabitatResidentMath.GlowIntensity(1f, 0f, 2f, 1f), HabitatResidentMath.GlowIntensity(1f, 0.3f, 2f, 1f),
            "phase per resident");

        float clear = HabitatResidentMath.GlowIntensity(1f, 0.2f, 2f, 1f);
        float half = HabitatResidentMath.GlowIntensity(1f, 0.2f, 2f, 0.5f);
        float murky = HabitatResidentMath.GlowIntensity(1f, 0.2f, 2f, 0f);
        Assert.Less(clear, half);
        Assert.Less(half, murky);
        Assert.AreEqual(clear * HabitatResidentMath.GlowMurkyBoost, murky, 1e-4f);
        Assert.AreEqual(0f, HabitatResidentMath.GlowIntensity(1f, 0f, 0f, 0f));
    }

    [Test]
    public void Lod_OffBeyond70m_WithHysteresis()
    {
        Assert.IsTrue(HabitatResidentMath.IsSimulated(20f, false));
        Assert.IsTrue(HabitatResidentMath.IsSimulated(72f, true), "stays on just past the border");
        Assert.IsFalse(HabitatResidentMath.IsSimulated(76f, true));
        Assert.IsFalse(HabitatResidentMath.IsSimulated(68f, false), "comes back only clearly inside");
        Assert.IsTrue(HabitatResidentMath.IsSimulated(64f, false));

        bool on = true;
        for (int k = 0; k < 50; k++)
        {
            bool next = HabitatResidentMath.IsSimulated(70f + (k % 2 == 0 ? 1f : -1f), on);
            Assert.AreEqual(on, next, "no flicker around the border");
        }
    }

    [Test]
    public void Animation_And_Wag_FollowTheSpeed()
    {
        Assert.AreEqual(1f, HabitatResidentMath.AnimationSpeed(1.2f, 1.2f), 1e-4f);
        Assert.Less(HabitatResidentMath.AnimationSpeed(0.6f, 1.2f), HabitatResidentMath.AnimationSpeed(1.2f, 1.2f));
        Assert.AreEqual(0.4f, HabitatResidentMath.AnimationSpeed(0f, 1.2f), 1e-4f);
        Assert.AreEqual(2.5f, HabitatResidentMath.AnimationSpeed(100f, 1.2f), 1e-4f);

        float slow = 0f, fast = 0f;
        for (float t = 0f; t < 2f; t += 0.01f)
        {
            slow = Mathf.Max(slow, Mathf.Abs(HabitatResidentMath.WagYaw(t, 0f, 0f, 2f)));
            fast = Mathf.Max(fast, Mathf.Abs(HabitatResidentMath.WagYaw(t, 0f, 2f, 2f)));
        }
        Assert.Less(slow, fast);
        Assert.LessOrEqual(fast, 12f + 1e-3f);
    }

    [Test]
    public void FadeScale_IsSmoothFromZeroToOne()
    {
        Assert.AreEqual(0f, HabitatResidentMath.FadeScale(-1f));
        Assert.AreEqual(1f, HabitatResidentMath.FadeScale(2f));
        Assert.AreEqual(0.5f, HabitatResidentMath.FadeScale(0.5f), 1e-4f);
    }
}
