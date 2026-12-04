using NUnit.Framework;
using UnityEngine;

public class UnderwaterConfigTests
{
    private UnderwaterConfig _config;

    [SetUp]
    public void SetUp()
    {
        _config = ScriptableObject.CreateInstance<UnderwaterConfig>();
        _config.murkyAtScore = 0.6f;
        _config.clearAtScore = 1.6f;
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(_config);

    [TestCase(0f, 0f)]
    [TestCase(0.6f, 0f)]
    [TestCase(1.1f, 0.5f)]
    [TestCase(1.6f, 1f)]
    [TestCase(2f, 1f)]
    public void ClarityFor_MapsWellnessIntoClampedRange(float score, float expected)
    {
        Assert.That(_config.ClarityFor(score), Is.EqualTo(expected).Within(1e-5f));
    }

    [Test]
    public void LookAt_EndsMatchPresets()
    {
        Assert.That(_config.LookAt(0f).extinction, Is.EqualTo(_config.murky.extinction));
        Assert.That(_config.LookAt(1f).extinction, Is.EqualTo(_config.clear.extinction));
    }

    [Test]
    public void SunDirectionUnderwater_SunOverheadPointsStraightUp()
    {
        _config.sunElevation = 90f;
        Assert.That(Vector3.Angle(_config.SunDirectionUnderwater(), Vector3.up), Is.LessThan(0.01f));
    }

    [TestCase(5f)]
    [TestCase(30f)]
    [TestCase(60f)]
    public void SunDirectionUnderwater_IsRefractedIntoSnellsWindow(float elevation)
    {
        _config.sunElevation = elevation;
        Vector3 sun = _config.SunDirectionUnderwater();

        Assert.That(sun.magnitude, Is.EqualTo(1f).Within(1e-4f));
        Assert.That(Vector3.Angle(sun, Vector3.up), Is.LessThan(UnderwaterConfig.SnellWindowHalfAngle));
        Assert.That(Vector3.Angle(sun, Vector3.up), Is.LessThan(90f - elevation));
    }

    [Test]
    public void WindowCosineRange_StartsOutsideAndEndsInsideTheWindow()
    {
        _config.windowSoftness = 14f;
        Vector2 range = _config.WindowCosineRange();
        float edge = Mathf.Cos(UnderwaterConfig.SnellWindowHalfAngle * Mathf.Deg2Rad);

        Assert.That(range.x, Is.LessThan(edge));
        Assert.That(range.y, Is.GreaterThan(edge));
    }

    [Test]
    public void DefaultPresets_AbsorbRedFastestAndClearWaterIsClearer()
    {
        foreach (UnderwaterConfig.WaterLook look in new[] { _config.murky, _config.clear })
        {
            Assert.That(look.extinction.x, Is.GreaterThan(look.extinction.y));
            Assert.That(look.extinction.x, Is.GreaterThan(look.extinction.z));
        }
        Assert.That(_config.clear.extinction.magnitude, Is.LessThan(_config.murky.extinction.magnitude));
        Assert.That(_config.clear.causticsIntensity, Is.GreaterThan(_config.murky.causticsIntensity));
    }

    [Test]
    public void LookAt_BlendsCausticsIntensity()
    {
        float halfway = (_config.murky.causticsIntensity + _config.clear.causticsIntensity) * 0.5f;
        Assert.That(_config.LookAt(0.5f).causticsIntensity, Is.EqualTo(halfway).Within(1e-5f));
    }

    [Test]
    public void LookAt_BlendsEveryField()
    {
        UnderwaterConfig.WaterLook a = _config.murky, b = _config.clear, mid = _config.LookAt(0.5f);

        AssertMid(a.causticsScale, b.causticsScale, mid.causticsScale);
        AssertMid(a.causticsLineWidth, b.causticsLineWidth, mid.causticsLineWidth);
        AssertMid(a.causticsSharpness, b.causticsSharpness, mid.causticsSharpness);
        AssertMid(a.causticsDistortion, b.causticsDistortion, mid.causticsDistortion);
        AssertMid(a.causticsSpeed, b.causticsSpeed, mid.causticsSpeed);
        AssertMid(a.causticsColor, b.causticsColor, mid.causticsColor);
        AssertMid(a.gradingGain, b.gradingGain, mid.gradingGain);
        AssertMid(a.gradingContrast, b.gradingContrast, mid.gradingContrast);
        AssertMid(a.gradingSaturation, b.gradingSaturation, mid.gradingSaturation);
        AssertMid(a.gradingGamma, b.gradingGamma, mid.gradingGamma);
        AssertMid(a.gradingLift, b.gradingLift, mid.gradingLift);
        AssertMid(a.vignetteIntensity, b.vignetteIntensity, mid.vignetteIntensity);
        AssertMid(a.vignetteRadius, b.vignetteRadius, mid.vignetteRadius);
        AssertMid(a.vignetteSoftness, b.vignetteSoftness, mid.vignetteSoftness);
        AssertMid(a.vignetteColor, b.vignetteColor, mid.vignetteColor);
        AssertMid(a.scatterColor, b.scatterColor, mid.scatterColor);
        AssertMid(a.snowDensity, b.snowDensity, mid.snowDensity);
        AssertMid(a.snowSize, b.snowSize, mid.snowSize);
        AssertMid(a.flakeDensity, b.flakeDensity, mid.flakeDensity);
        AssertMid(a.flakeSize, b.flakeSize, mid.flakeSize);
        AssertMid(a.particleColor, b.particleColor, mid.particleColor);
        AssertMid(a.particleBrightness, b.particleBrightness, mid.particleBrightness);
        AssertMid(a.particleSparkle, b.particleSparkle, mid.particleSparkle);
        AssertMid(a.godRayIntensity, b.godRayIntensity, mid.godRayIntensity);
        AssertMid(a.godRayLength, b.godRayLength, mid.godRayLength);
        AssertMid(a.godRaySharpness, b.godRaySharpness, mid.godRaySharpness);
        AssertMid(a.surfaceSkyColor, b.surfaceSkyColor, mid.surfaceSkyColor);
        AssertMid(a.surfaceReflectionTint, b.surfaceReflectionTint, mid.surfaceReflectionTint);
        AssertMid(a.surfaceSunIntensity, b.surfaceSunIntensity, mid.surfaceSunIntensity);
        AssertMid(a.surfaceHighlightIntensity, b.surfaceHighlightIntensity, mid.surfaceHighlightIntensity);
        AssertMid(a.surfaceWaveStrength, b.surfaceWaveStrength, mid.surfaceWaveStrength);
        AssertMid(a.surfaceVisibleDepth, b.surfaceVisibleDepth, mid.surfaceVisibleDepth);
    }

    [Test]
    public void UpgradeLooks_FromRevisionThreeKeepsTuningAndFillsSurface()
    {
        _config.lookRevision = 3;
        _config.clear.causticsIntensity = 9f;
        _config.clear.godRayLength = 77f;
        _config.murky.snowDensity = 0.123f;
        _config.clear.surfaceVisibleDepth = 0f;
        _config.murky.surfaceSkyColor = Color.black;

        _config.UpgradeLooks();

        Assert.That(_config.clear.causticsIntensity, Is.EqualTo(9f));
        Assert.That(_config.clear.godRayLength, Is.EqualTo(77f));
        Assert.That(_config.murky.snowDensity, Is.EqualTo(0.123f));
        Assert.That(_config.clear.surfaceVisibleDepth, Is.EqualTo(UnderwaterConfig.WaterLook.Reference.surfaceVisibleDepth));
        Assert.That(_config.murky.surfaceSkyColor, Is.EqualTo(UnderwaterConfig.WaterLook.Murky.surfaceSkyColor));
        Assert.That(_config.lookRevision, Is.EqualTo(UnderwaterConfig.CurrentLookRevision));
    }

    [Test]
    public void UpgradeLooks_FromRevisionTwoAlsoFillsSurface()
    {
        _config.lookRevision = 2;
        _config.clear.surfaceHighlightIntensity = 0f;

        _config.UpgradeLooks();

        Assert.That(_config.clear.surfaceHighlightIntensity, Is.EqualTo(UnderwaterConfig.WaterLook.Reference.surfaceHighlightIntensity));
    }

    [Test]
    public void DefaultPresets_ClearSurfaceIsCyanAndBrightMurkyIsGreenAndDull()
    {
        UnderwaterConfig.WaterLook murky = _config.murky, clear = _config.clear;

        Assert.That(clear.surfaceSkyColor.b, Is.GreaterThan(clear.surfaceSkyColor.r), "clear window is cyan");
        Assert.That(clear.surfaceSkyColor.g, Is.GreaterThan(clear.surfaceSkyColor.r));
        Assert.That(murky.surfaceSkyColor.g, Is.GreaterThan(murky.surfaceSkyColor.b), "murky window leans green");
        Assert.That(clear.surfaceSunIntensity, Is.GreaterThan(murky.surfaceSunIntensity));
        Assert.That(clear.surfaceHighlightIntensity, Is.GreaterThan(murky.surfaceHighlightIntensity));
        Assert.That(clear.surfaceVisibleDepth, Is.GreaterThan(murky.surfaceVisibleDepth));
        Assert.That(murky.surfaceSunIntensity, Is.GreaterThan(0f), "murky still shows a shimmer of the sun");
    }

    [TestCase(5f)]
    [TestCase(30f)]
    [TestCase(60f)]
    public void SunDirectionUnderwater_RefractsBackToTheSunInAir(float elevation)
    {
        _config.sunElevation = elevation;
        Assert.That(UnderwaterSurfaceMath.TryRefractToAir(_config.SunDirectionUnderwater(), Vector3.up, out Vector3 air), Is.True);
        Assert.That(Vector3.Angle(air, _config.SunDirectionInAir()), Is.LessThan(0.05f));
    }

    [Test]
    public void DefaultPresets_MurkyHasMoreLargerBrownerParticlesAndShorterDiffuserRays()
    {
        UnderwaterConfig.WaterLook murky = _config.murky, clear = _config.clear;

        Assert.That(murky.snowDensity, Is.GreaterThan(clear.snowDensity));
        Assert.That(murky.flakeDensity, Is.GreaterThan(clear.flakeDensity));
        Assert.That(murky.snowSize, Is.GreaterThan(clear.snowSize));
        Assert.That(murky.flakeSize, Is.GreaterThan(clear.flakeSize));
        Assert.That(murky.particleColor.b, Is.LessThan(murky.particleColor.g), "murky silt is brownish green");
        Assert.That(clear.particleColor.b, Is.GreaterThan(murky.particleColor.b), "clear specks are bright and cool");
        Assert.That(clear.particleSparkle, Is.GreaterThan(murky.particleSparkle));
        Assert.That(clear.godRayLength, Is.GreaterThan(murky.godRayLength));
        Assert.That(clear.godRaySharpness, Is.GreaterThan(murky.godRaySharpness));
    }

    [Test]
    public void UpgradeLooks_FromRevisionTwoKeepsTuningAndFillsParticlesAndRays()
    {
        _config.lookRevision = 2;
        _config.clear.causticsIntensity = 9f;
        _config.clear.snowDensity = 0f;
        _config.clear.godRayLength = 0f;

        _config.UpgradeLooks();

        Assert.That(_config.clear.causticsIntensity, Is.EqualTo(9f));
        Assert.That(_config.clear.snowDensity, Is.EqualTo(UnderwaterConfig.WaterLook.Reference.snowDensity));
        Assert.That(_config.clear.godRayLength, Is.EqualTo(UnderwaterConfig.WaterLook.Reference.godRayLength));
        Assert.That(_config.LooksAreOutdated, Is.False);
    }

    [Test]
    public void UpgradeLooks_FromRevisionZeroResetsEverything()
    {
        _config.lookRevision = 0;
        _config.clear.causticsIntensity = 9f;

        _config.UpgradeLooks();

        Assert.That(_config.clear.causticsIntensity, Is.EqualTo(UnderwaterConfig.WaterLook.Reference.causticsIntensity));
    }

    [Test]
    public void LookAt_ClampsClarityOutsideZeroToOne()
    {
        Assert.That(_config.LookAt(-1f).gradingSaturation, Is.EqualTo(_config.murky.gradingSaturation));
        Assert.That(_config.LookAt(2f).vignetteIntensity, Is.EqualTo(_config.clear.vignetteIntensity));
    }

    [Test]
    public void DefaultPresets_ClearIsTheReferenceLookAndMurkyIsFlatterAndGreener()
    {
        UnderwaterConfig.WaterLook murky = _config.murky, clear = _config.clear;

        Assert.That(clear.causticsSharpness, Is.EqualTo(UnderwaterConfig.WaterLook.Reference.causticsSharpness));
        Assert.That(clear.causticsIntensity, Is.GreaterThan(1f), "reference caustics overshoot (HDR)");
        Assert.That(clear.causticsSharpness, Is.GreaterThan(murky.causticsSharpness));
        Assert.That(clear.gradingContrast, Is.GreaterThan(murky.gradingContrast));
        Assert.That(clear.gradingSaturation, Is.GreaterThan(murky.gradingSaturation));
        Assert.That(murky.gradingGain.y, Is.GreaterThan(murky.gradingGain.z), "murky water leans green");
        Assert.That(clear.gradingLift.b, Is.GreaterThan(clear.gradingLift.r), "clear shadows are lifted towards blue");
        Assert.That(clear.vignetteColor.b, Is.GreaterThan(clear.vignetteColor.r), "vignette is blue, not black");
    }

    [Test]
    public void DefaultPresets_ReferenceVeilIsNearlyOpaqueAtThirtyMetres()
    {
        Vector3 e = _config.clear.extinction;
        float greenBlue = Mathf.Max(Mathf.Exp(-e.y * 30f), Mathf.Exp(-e.z * 30f));
        Assert.That(greenBlue, Is.LessThan(0.1f));
    }

    [Test]
    public void CausticsTileSize_IsCellSizeTimesCellsPerTile()
    {
        _config.causticsCellsPerTile = 8;
        var look = _config.clear;
        look.causticsScale = 0.9f;
        Assert.That(_config.CausticsTileSize(look), Is.EqualTo(7.2f).Within(1e-4f));

        look.causticsScale = 0f;
        Assert.That(_config.CausticsTileSize(look), Is.GreaterThan(0f), "a zero scale must not divide by zero in the shader");
    }

    [Test]
    public void LooksAreOutdated_TrueForMissingRevisionAndClearedByReset()
    {
        _config.lookRevision = 0;
        Assert.That(_config.LooksAreOutdated, Is.True);

        _config.ResetLooks();
        Assert.That(_config.LooksAreOutdated, Is.False);
    }

    private static void AssertMid(float a, float b, float actual) =>
        Assert.That(actual, Is.EqualTo((a + b) * 0.5f).Within(1e-5f));

    private static void AssertMid(Vector3 a, Vector3 b, Vector3 actual) =>
        Assert.That(Vector3.Distance(actual, (a + b) * 0.5f), Is.LessThan(1e-5f));

    private static void AssertMid(Color a, Color b, Color actual)
    {
        Color expected = (a + b) * 0.5f;
        Assert.That(actual.r, Is.EqualTo(expected.r).Within(1e-5f));
        Assert.That(actual.g, Is.EqualTo(expected.g).Within(1e-5f));
        Assert.That(actual.b, Is.EqualTo(expected.b).Within(1e-5f));
    }
}
