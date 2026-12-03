using NUnit.Framework;
using UnityEngine;

public class TrashLocatorMathTests
{
    private static TrashLocatorSettings Settings() => new TrashLocatorSettings
    {
        nearDistance = 6f,
        farDistance = 40f,
        distanceHysteresis = 2f,
        nearEmission = 0.35f,
        midEmission = 1f,
        nearIntensity = 0.5f,
        midIntensity = 1f,
        midSizeBoost = 1.6f,
        referenceSize = 1f,
        sizeExponent = 0.5f,
        minSizeScale = 1f,
        maxSizeScale = 2f,
        topOffset = 0.05f,
        murkyBrightness = 1.5f,
    };

    [Test]
    public void Lod_FromOff_PicksTheLevelOfTheDistance()
    {
        TrashLocatorSettings s = Settings();
        Assert.AreEqual(TrashLocatorLod.Near, TrashLocatorMath.Lod(2f, TrashLocatorLod.Off, s));
        Assert.AreEqual(TrashLocatorLod.Mid, TrashLocatorMath.Lod(20f, TrashLocatorLod.Off, s));
        Assert.AreEqual(TrashLocatorLod.Off, TrashLocatorMath.Lod(100f, TrashLocatorLod.Off, s));
    }

    [Test]
    public void Lod_KeepsTheCurrentLevelInsideTheHysteresis()
    {
        TrashLocatorSettings s = Settings();
        Assert.AreEqual(TrashLocatorLod.Near, TrashLocatorMath.Lod(7.5f, TrashLocatorLod.Near, s), "near is left past 6 + 2");
        Assert.AreEqual(TrashLocatorLod.Mid, TrashLocatorMath.Lod(8.5f, TrashLocatorLod.Near, s));
        Assert.AreEqual(TrashLocatorLod.Mid, TrashLocatorMath.Lod(4.5f, TrashLocatorLod.Mid, s), "mid is left below 6 − 2");
        Assert.AreEqual(TrashLocatorLod.Near, TrashLocatorMath.Lod(3.5f, TrashLocatorLod.Mid, s));
        Assert.AreEqual(TrashLocatorLod.Mid, TrashLocatorMath.Lod(41.5f, TrashLocatorLod.Mid, s), "mid is left past 40 + 2");
        Assert.AreEqual(TrashLocatorLod.Off, TrashLocatorMath.Lod(42.5f, TrashLocatorLod.Mid, s));
        Assert.AreEqual(TrashLocatorLod.Off, TrashLocatorMath.Lod(39f, TrashLocatorLod.Off, s), "off comes back on below 40 − 2");
        Assert.AreEqual(TrashLocatorLod.Mid, TrashLocatorMath.Lod(37.5f, TrashLocatorLod.Off, s));
    }

    [Test]
    public void Lod_DoesNotFlickerWhenWobblingAroundABorder()
    {
        TrashLocatorSettings s = Settings();
        TrashLocatorLod lod = TrashLocatorMath.Lod(39f, TrashLocatorLod.Mid, s);
        int changes = 0;
        for (int i = 0; i < 40; i++)
        {
            float distance = 40f + Mathf.Sin(i) * 1.5f;
            TrashLocatorLod next = TrashLocatorMath.Lod(distance, lod, s);
            if (next != lod) changes++;
            lod = next;
        }
        Assert.AreEqual(0, changes);
    }

    [Test]
    public void SizeScale_FollowsTheSquareRootOfTheLargestSide_Clamped()
    {
        TrashLocatorSettings s = Settings();
        Assert.AreEqual(1f, TrashLocatorMath.SizeScale(new Vector3(0.2f, 1f, 0.3f), s), 1e-5f, "1 m barrel = reference");
        Assert.AreEqual(1.5f, TrashLocatorMath.SizeScale(new Vector3(2.25f, 0.5f, 0.9f), s), 1e-5f, "sqrt(2.25)");
        Assert.AreEqual(2f, TrashLocatorMath.SizeScale(new Vector3(9f, 3f, 4f), s), 1e-5f, "a table does not get huge sparkles");
    }

    [TestCase(0.25f, 0.1f, 0.1f)] // cup
    [TestCase(0.2f, 0.01f, 0.01f)] // straw
    [TestCase(0.3f, 0.15f, 0.2f)] // "random"
    [TestCase(0.01f, 0.01f, 0.01f)]
    [TestCase(0f, 0f, 0f)]
    public void SizeScale_SmallTrash_GetsAtLeastTheReferenceLook(float x, float y, float z)
    {
        TrashLocatorSettings s = Settings();
        float barrel = TrashLocatorMath.SizeScale(new Vector3(0.6f, 1f, 0.6f), s);
        float small = TrashLocatorMath.SizeScale(new Vector3(x, y, z), s);
        Assert.AreEqual(s.minSizeScale, small, 1e-5f);
        Assert.GreaterOrEqual(small, barrel, "small trash is never smaller than the 1 m barrel");
    }

    [Test]
    public void SizeScale_IsMonotonic_AndStaysBelowTheMaximum()
    {
        TrashLocatorSettings s = Settings();
        float previous = 0f;
        for (float side = 0.01f; side <= 20f; side += 0.05f)
        {
            float scale = TrashLocatorMath.SizeScale(new Vector3(side, side * 0.5f, side * 0.3f), s);
            Assert.GreaterOrEqual(scale, previous - 1e-6f, $"not monotonic at {side} m");
            Assert.LessOrEqual(scale, s.maxSizeScale + 1e-6f);
            Assert.GreaterOrEqual(scale, s.minSizeScale - 1e-6f);
            previous = scale;
        }
        Assert.Less(TrashLocatorMath.SizeScale(Vector3.one * 2f, s), 2f, "sublinear: a 2 m piece gets less than 2×");
        Assert.Greater(TrashLocatorMath.SizeScale(Vector3.one * 2f, s), TrashLocatorMath.SizeScale(Vector3.one, s));
    }

    [Test]
    public void SizeScale_SurvivesBrokenSettings()
    {
        var s = new TrashLocatorSettings { referenceSize = 0f, sizeExponent = 0f, minSizeScale = 2f, maxSizeScale = 1f };
        Assert.AreEqual(2f, TrashLocatorMath.SizeScale(Vector3.one, s), 1e-5f);
        Assert.AreEqual(2f, TrashLocatorMath.SizeScale(-Vector3.one, s), 1e-5f, "negative bounds");
    }

    [Test]
    public void Defaults_SmallTrashIsNotShrunk()
    {
        var s = new TrashLocatorSettings();
        Assert.GreaterOrEqual(s.minSizeScale, 1f);
        Assert.LessOrEqual(s.maxSizeScale, 2f);
        Assert.Greater(s.sizeExponent, 0f);
        Assert.Less(s.sizeExponent, 1f, "sublinear");
        Assert.Greater(s.minParticleScreenSize, 0f);
    }

    [Test]
    public void DefaultEffect_StaysAFewPixelsBigAtMidDistance_AndRisesAboveSeagrass()
    {
        var s = new TrashLocatorSettings();
        GameObject root = TrashLocatorEffect.BuildDefault(null);
        try
        {
            ParticleSystem sparkles = root.GetComponent<ParticleSystem>();
            ParticleSystem.MainModule main = sparkles.main;
            float smallest = main.startSize.constantMin * TrashLocatorMath.SizeMultiplier(TrashLocatorLod.Mid, s);
            float largest = main.startSize.constantMax * TrashLocatorMath.SizeMultiplier(TrashLocatorLod.Mid, s);
            Assert.GreaterOrEqual(main.startSize.constantMin, 0.15f - 1e-4f);
            Assert.GreaterOrEqual(TrashLocatorMath.ScreenPixels(smallest, 15f, 60f, 1080f), 8f, "15 m, 1080p");
            Assert.GreaterOrEqual(TrashLocatorMath.ScreenPixels(largest, 40f, 60f, 1080f), 6f, "40 m, 1080p");
            Assert.GreaterOrEqual(s.minParticleScreenSize * 1080f, 2f, "floor of ≥ 2 px for fading sparkles");

            float lowestRise = main.startLifetime.constantMin * sparkles.velocityOverLifetime.y.constantMin;
            Assert.GreaterOrEqual(lowestRise, 1f, "slowest, shortest sparkle still clears 1 m of seagrass");
            float rate = sparkles.emission.rateOverTime.constant * s.midEmission;
            Assert.That(rate, Is.InRange(8f, 10f), "a beacon, not fireworks");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void ScreenPixels_HalvesWithDoubleDistance()
    {
        float near = TrashLocatorMath.ScreenPixels(1f, 10f, 60f, 1080f);
        Assert.AreEqual(near * 0.5f, TrashLocatorMath.ScreenPixels(1f, 20f, 60f, 1080f), 1e-3f);
        Assert.AreEqual(1080f / (2f * 10f * Mathf.Tan(30f * Mathf.Deg2Rad)), near, 1e-2f);
    }

    [Test]
    public void Upgrade_Revision1_ReplacesUntunedSizeFields_KeepsTunedOnes()
    {
        var config = ScriptableObject.CreateInstance<TrashLocatorConfig>();
        try
        {
            config.revision = 0;
            config.settings = new TrashLocatorSettings
            {
                minSizeScale = 0.4f, maxSizeScale = 3f, midSizeBoost = 1.4f, farDistance = 55f,
            };
            var report = config.Upgrade();

            var defaults = new TrashLocatorSettings();
            Assert.AreEqual(defaults.minSizeScale, config.settings.minSizeScale, 1e-5f, "old default replaced");
            Assert.AreEqual(defaults.midSizeBoost, config.settings.midSizeBoost, 1e-5f, "old default replaced");
            Assert.AreEqual(3f, config.settings.maxSizeScale, 1e-5f, "tuned by hand: kept");
            Assert.AreEqual(55f, config.settings.farDistance, 1e-5f, "other tuning untouched");
            Assert.AreEqual(TrashLocatorConfig.CurrentRevision, config.revision);
            Assert.IsFalse(config.IsOutdated);
            Assert.IsTrue(report.Exists(line => line.Contains("maxSizeScale") && line.Contains("kept")), "kept value is reported");
        }
        finally
        {
            Object.DestroyImmediate(config);
        }
    }

    [Test]
    public void Upgrade_CurrentRevision_ChangesNothing()
    {
        var config = ScriptableObject.CreateInstance<TrashLocatorConfig>();
        try
        {
            config.revision = TrashLocatorConfig.CurrentRevision;
            config.settings.minSizeScale = 0.4f;
            Assert.IsEmpty(config.Upgrade());
            Assert.AreEqual(0.4f, config.settings.minSizeScale, 1e-5f);
        }
        finally
        {
            Object.DestroyImmediate(config);
        }
    }

    [Test]
    public void EmissionAndSize_PerLevel_NearIsSubtler()
    {
        TrashLocatorSettings s = Settings();
        Assert.AreEqual(0f, TrashLocatorMath.Emission(TrashLocatorLod.Off, s));
        Assert.Less(TrashLocatorMath.Emission(TrashLocatorLod.Near, s), TrashLocatorMath.Emission(TrashLocatorLod.Mid, s));
        Assert.Less(TrashLocatorMath.SizeMultiplier(TrashLocatorLod.Near, s), TrashLocatorMath.SizeMultiplier(TrashLocatorLod.Mid, s));
        Assert.Less(TrashLocatorMath.Intensity(TrashLocatorLod.Near, 1f, s), TrashLocatorMath.Intensity(TrashLocatorLod.Mid, 1f, s));
        Assert.AreEqual(0f, TrashLocatorMath.Intensity(TrashLocatorLod.Off, 0f, s));
    }

    [Test]
    public void Intensity_IsBrighterInMurkyWater()
    {
        TrashLocatorSettings s = Settings();
        Assert.AreEqual(1f, TrashLocatorMath.Intensity(TrashLocatorLod.Mid, 1f, s), 1e-5f);
        Assert.AreEqual(1.5f, TrashLocatorMath.Intensity(TrashLocatorLod.Mid, 0f, s), 1e-5f);
        Assert.AreEqual(1.5f, TrashLocatorMath.Intensity(TrashLocatorLod.Mid, -3f, s), 1e-5f, "clarity is clamped");
    }

    [Test]
    public void EmitterSitsOnTopOfTheBounds_GroundAtTheBottom()
    {
        TrashLocatorSettings s = Settings();
        var bounds = new Bounds(new Vector3(10f, 2f, -4f), new Vector3(1f, 0.6f, 2f));
        Vector3 top = TrashLocatorMath.EmitterPosition(bounds, s);
        Vector3 ground = TrashLocatorMath.GroundPosition(bounds);
        Assert.AreEqual(new Vector3(10f, 2.35f, -4f).ToString("F4"), top.ToString("F4"));
        Assert.AreEqual(new Vector3(10f, 1.7f, -4f).ToString("F4"), ground.ToString("F4"));
    }

    [Test]
    public void SoftDot_IsFullInTheMiddle_AndZeroAtTheRim()
    {
        Assert.AreEqual(1f, TrashLocatorMath.SoftDot(0.5f, 0.5f), 1e-5f);
        Assert.AreEqual(0f, TrashLocatorMath.SoftDot(0f, 0.5f), 1e-5f);
        Assert.AreEqual(0f, TrashLocatorMath.SoftDot(0f, 0f), 1e-5f);
        Assert.Greater(TrashLocatorMath.SoftDot(0.5f, 0.6f), TrashLocatorMath.SoftDot(0.5f, 0.8f));
    }

    [Test]
    public void OrDefault_WithoutAsset_GivesSharedDefaults()
    {
        TrashLocatorConfig a = TrashLocatorConfig.OrDefault(null);
        Assert.IsNotNull(a);
        Assert.IsNull(a.effectPrefab, "falls back to the effect built in code");
        Assert.AreSame(a, TrashLocatorConfig.OrDefault(null));
    }
}
