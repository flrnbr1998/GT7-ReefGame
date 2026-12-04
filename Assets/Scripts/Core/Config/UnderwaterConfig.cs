using System;
using UnityEngine;

[CreateAssetMenu(fileName = "UnderwaterConfig", menuName = "ReefGame/UnderwaterConfig")]
public class UnderwaterConfig : ScriptableObject
{
    // Water optics, grading and vignette at one end of the wellness range; the camera effect blends between
    // murky and clear. Everything that should change with the reef's health lives here, the rest below.
    [Serializable]
    public struct WaterLook
    {
        [Header("Water")]
        [Tooltip("Extinction per metre and colour channel (Beer-Lambert). Red should be largest so it vanishes first.")]
        public Vector3 extinction;
        [Tooltip("Colour the water scatters towards the eye, before depth darkening.")]
        [ColorUsage(false, true)] public Color scatterColor;

        [Header("Caustics")]
        [Tooltip("Overall strength of the caustics; values above 1 let the lines overshoot like the reference.")]
        [Min(0f)] public float causticsIntensity;
        [Tooltip("Colour of the caustic light. Multiplied by the intensity.")]
        [ColorUsage(false, true)] public Color causticsColor;
        [Tooltip("World size of one caustics cell in metres.")]
        [Min(0.1f)] public float causticsScale;
        [Tooltip("Glow width around each cell border, in cell widths, before sharpening.")]
        [Range(0.02f, 0.5f)] public float causticsLineWidth;
        [Tooltip("Exponent applied to the combined web; higher = thinner, harder lines.")]
        [Range(1f, 16f)] public float causticsSharpness;
        [Tooltip("Amplitude of the slow UV warp in metres that makes the web breathe.")]
        [Min(0f)] public float causticsDistortion;
        [Tooltip("Drift speed of the two layers in metres per second.")]
        [Min(0f)] public float causticsSpeed;

        [Header("Grading")]
        [Tooltip("Per-channel multiplier (applied first).")]
        public Vector3 gradingGain;
        [Tooltip("Photographic contrast around the pivot; 1 = unchanged.")]
        [Range(0.5f, 2f)] public float gradingContrast;
        [Tooltip("0 = greyscale, 1 = unchanged.")]
        [Range(0f, 2f)] public float gradingSaturation;
        [Tooltip("Per-channel gamma; above 1 brightens the mid tones of that channel.")]
        public Vector3 gradingGamma;
        [Tooltip("Colour added to the shadows (linear), so they stay blue instead of black.")]
        [ColorUsage(false, true)] public Color gradingLift;

        [Header("Vignette")]
        [Range(0f, 1f)] public float vignetteIntensity;
        [Tooltip("Distance from the centre (1 = screen edge) where darkening starts.")]
        [Range(0f, 1.5f)] public float vignetteRadius;
        [Range(0.01f, 2f)] public float vignetteSoftness;
        [Tooltip("Colour the corners fade towards (linear).")]
        [ColorUsage(false, true)] public Color vignetteColor;

        [Header("Suspended particles")]
        [Tooltip("Share of the fine marine-snow budget that is drawn (0–1 of snowMaxParticles).")]
        [Range(0f, 1f)] public float snowDensity;
        [Tooltip("Diameter of one marine-snow speck in metres.")]
        [Min(0f)] public float snowSize;
        [Tooltip("Share of the large-flake budget that is drawn (0–1 of flakeMaxParticles).")]
        [Range(0f, 1f)] public float flakeDensity;
        [Min(0f)] public float flakeSize;
        [Tooltip("Colour of the particles before water absorption (linear).")]
        [ColorUsage(false, true)] public Color particleColor;
        [Min(0f)] public float particleBrightness;
        [Tooltip("Strength of the slow twinkle of single specks; clear water glitters, murky water does not.")]
        [Range(0f, 2f)] public float particleSparkle;

        [Header("God rays")]
        [Min(0f)] public float godRayIntensity;
        [Tooltip("Metres the light travels down from the surface until the shafts have faded to a third.")]
        [Min(0.1f)] public float godRayLength;
        [Tooltip("Contrast of the shaft mask; low = diffuse haze, high = crisp separate shafts.")]
        [Range(0.5f, 8f)] public float godRaySharpness;

        [Header("Surface from below")]
        [Tooltip("Sky seen through Snell's window (linear, HDR), before the sun and the wave highlights.")]
        [ColorUsage(false, true)] public Color surfaceSkyColor;
        [Tooltip("Multiplies the deep water mirrored by the surface outside the window (total internal reflection).")]
        [ColorUsage(false, true)] public Color surfaceReflectionTint;
        [Tooltip("Brightness of the sun's core and glow seen through the surface; murky water shows only a shimmer.")]
        [Min(0f)] public float surfaceSunIntensity;
        [Tooltip("Strength of the bright streaks where the waves focus the sunlight.")]
        [Min(0f)] public float surfaceHighlightIntensity;
        [Tooltip("Multiplies the wave slopes; 0 = mirror-flat surface.")]
        [Range(0f, 2f)] public float surfaceWaveStrength;
        // Stylised, not physical: the reef is played 40–50 m below the surface, so these are long enough to keep it readable there.
        [Tooltip("Path length in metres from the eye to the surface at which only 10 % of it is left in the veil.")]
        [Min(1f)] public float surfaceVisibleDepth;

        public static WaterLook Lerp(WaterLook a, WaterLook b, float t) => new WaterLook
        {
            extinction         = Vector3.Lerp(a.extinction, b.extinction, t),
            scatterColor       = Color.Lerp(a.scatterColor, b.scatterColor, t),
            causticsIntensity  = Mathf.Lerp(a.causticsIntensity, b.causticsIntensity, t),
            causticsColor      = Color.Lerp(a.causticsColor, b.causticsColor, t),
            causticsScale      = Mathf.Lerp(a.causticsScale, b.causticsScale, t),
            causticsLineWidth  = Mathf.Lerp(a.causticsLineWidth, b.causticsLineWidth, t),
            causticsSharpness  = Mathf.Lerp(a.causticsSharpness, b.causticsSharpness, t),
            causticsDistortion = Mathf.Lerp(a.causticsDistortion, b.causticsDistortion, t),
            causticsSpeed      = Mathf.Lerp(a.causticsSpeed, b.causticsSpeed, t),
            gradingGain        = Vector3.Lerp(a.gradingGain, b.gradingGain, t),
            gradingContrast    = Mathf.Lerp(a.gradingContrast, b.gradingContrast, t),
            gradingSaturation  = Mathf.Lerp(a.gradingSaturation, b.gradingSaturation, t),
            gradingGamma       = Vector3.Lerp(a.gradingGamma, b.gradingGamma, t),
            gradingLift        = Color.Lerp(a.gradingLift, b.gradingLift, t),
            vignetteIntensity  = Mathf.Lerp(a.vignetteIntensity, b.vignetteIntensity, t),
            vignetteRadius     = Mathf.Lerp(a.vignetteRadius, b.vignetteRadius, t),
            vignetteSoftness   = Mathf.Lerp(a.vignetteSoftness, b.vignetteSoftness, t),
            vignetteColor      = Color.Lerp(a.vignetteColor, b.vignetteColor, t),
            snowDensity        = Mathf.Lerp(a.snowDensity, b.snowDensity, t),
            snowSize           = Mathf.Lerp(a.snowSize, b.snowSize, t),
            flakeDensity       = Mathf.Lerp(a.flakeDensity, b.flakeDensity, t),
            flakeSize          = Mathf.Lerp(a.flakeSize, b.flakeSize, t),
            particleColor      = Color.Lerp(a.particleColor, b.particleColor, t),
            particleBrightness = Mathf.Lerp(a.particleBrightness, b.particleBrightness, t),
            particleSparkle    = Mathf.Lerp(a.particleSparkle, b.particleSparkle, t),
            godRayIntensity    = Mathf.Lerp(a.godRayIntensity, b.godRayIntensity, t),
            godRayLength       = Mathf.Lerp(a.godRayLength, b.godRayLength, t),
            godRaySharpness    = Mathf.Lerp(a.godRaySharpness, b.godRaySharpness, t),
            surfaceSkyColor           = Color.Lerp(a.surfaceSkyColor, b.surfaceSkyColor, t),
            surfaceReflectionTint     = Color.Lerp(a.surfaceReflectionTint, b.surfaceReflectionTint, t),
            surfaceSunIntensity       = Mathf.Lerp(a.surfaceSunIntensity, b.surfaceSunIntensity, t),
            surfaceHighlightIntensity = Mathf.Lerp(a.surfaceHighlightIntensity, b.surfaceHighlightIntensity, t),
            surfaceWaveStrength       = Mathf.Lerp(a.surfaceWaveStrength, b.surfaceWaveStrength, t),
            surfaceVisibleDepth       = Mathf.Lerp(a.surfaceVisibleDepth, b.surfaceVisibleDepth, t),
        };

        // Murky, green water of a degraded reef: short sight, flat and desaturated, caustics barely there.
        public static WaterLook Murky => new WaterLook
        {
            extinction         = new Vector3(0.32f, 0.17f, 0.20f),
            scatterColor       = new Color(0.12f, 0.17f, 0.10f),
            causticsIntensity  = 0.35f,
            causticsColor      = new Color(0.60f, 0.85f, 0.65f),
            causticsScale      = 1.1f,
            causticsLineWidth  = 0.30f,
            causticsSharpness  = 2f,
            causticsDistortion = 0.35f,
            causticsSpeed      = 0.10f,
            gradingGain        = new Vector3(0.90f, 1f, 0.82f),
            gradingContrast    = 0.85f,
            gradingSaturation  = 0.55f,
            gradingGamma       = Vector3.one,
            gradingLift        = new Color(0.012f, 0.020f, 0.010f),
            vignetteIntensity  = 0.45f,
            vignetteRadius     = 0.50f,
            vignetteSoftness   = 0.80f,
            vignetteColor      = new Color(0.004f, 0.008f, 0.004f),
            // Silt everywhere: many, large, brownish-green specks; short, hazy shafts.
            snowDensity        = 1f,
            snowSize           = 0.035f,
            flakeDensity       = 1f,
            flakeSize          = 0.16f,
            particleColor      = new Color(0.42f, 0.40f, 0.24f),
            particleBrightness = 0.55f,
            particleSparkle    = 0f,
            godRayIntensity    = 0.35f,
            godRayLength       = 10f,
            godRaySharpness    = 1.2f,
            // Same structure, but dull, green and diffuse: the sun is only a shimmer, the waves soft.
            surfaceSkyColor           = new Color(0.30f, 0.46f, 0.30f),
            surfaceReflectionTint     = new Color(0.55f, 0.70f, 0.45f),
            surfaceSunIntensity       = 0.15f,
            surfaceHighlightIntensity = 0.5f,
            surfaceWaveStrength       = 0.6f,
            surfaceVisibleDepth       = 40f,
        };

        // Tuned to the reference screenshot: dark desaturated petrol, sharp near-white caustics net with
        // ~1 m cells, a grey-blue veil that swallows everything beyond ~30 m, blue-lifted shadows, oval vignette.
        public static WaterLook Reference => new WaterLook
        {
            extinction         = new Vector3(0.20f, 0.10f, 0.085f),
            scatterColor       = new Color(0.12f, 0.17f, 0.19f),
            causticsIntensity  = 2.2f,
            causticsColor      = new Color(0.75f, 1f, 1f),
            causticsScale      = 0.9f,
            causticsLineWidth  = 0.22f,
            causticsSharpness  = 3.5f,
            causticsDistortion = 0.25f,
            causticsSpeed      = 0.12f,
            gradingGain        = new Vector3(0.85f, 1f, 1.05f),
            gradingContrast    = 1.1f,
            gradingSaturation  = 0.70f,
            gradingGamma       = Vector3.one,
            gradingLift        = new Color(0.006f, 0.018f, 0.026f),
            vignetteIntensity  = 0.55f,
            vignetteRadius     = 0.55f,
            vignetteSoftness   = 0.75f,
            vignetteColor      = new Color(0.002f, 0.008f, 0.012f),
            // Few, fine, bright specks that glint in the sun; long, separate shafts.
            snowDensity        = 0.35f,
            snowSize           = 0.018f,
            flakeDensity       = 0.2f,
            flakeSize          = 0.08f,
            particleColor      = new Color(0.80f, 0.92f, 1f),
            particleBrightness = 1.1f,
            particleSparkle    = 0.8f,
            godRayIntensity    = 0.6f,
            godRayLength       = 35f,
            godRaySharpness    = 4f,
            // The look-up photo: cyan window, dazzling sun, strong streaks, petrol mirror outside the window.
            surfaceSkyColor           = new Color(0.40f, 0.95f, 1.05f),
            surfaceReflectionTint     = new Color(0.35f, 0.75f, 0.85f),
            surfaceSunIntensity       = 1f,
            surfaceHighlightIntensity = 2.5f,
            surfaceWaveStrength       = 1f,
            surfaceVisibleDepth       = 70f,
        };
    }

    // Bumped whenever WaterLook gains fields. Assets saved before that carry an older revision (0 if the field
    // is missing), and Riff -> Setup Underwater resets both presets to the current defaults.
    public const int CurrentLookRevision = 4;
    [HideInInspector] public int lookRevision;

    public bool LooksAreOutdated => lookRevision < CurrentLookRevision;

    // Called when the asset is created from the Create menu; those start with the current defaults.
    private void Reset() => lookRevision = CurrentLookRevision;

    [Header("Absorption")]
    public bool absorptionEnabled = true;

    public WaterLook murky = WaterLook.Murky;
    [Tooltip("Defaults to the reference look (WaterLook.Reference).")]
    public WaterLook clear = WaterLook.Reference;

    [ContextMenu("Reset Presets To Defaults")]
    public void ResetLooks()
    {
        murky = WaterLook.Murky;
        clear = WaterLook.Reference;
        lookRevision = CurrentLookRevision;
    }

    // Revision 3 added the particle and god ray fields, revision 4 the surface seen from below: an asset keeps
    // everything it already had and only gets the fields added after its revision. Before revision 2 it resets fully.
    public void UpgradeLooks()
    {
        if (!LooksAreOutdated) return;
        if (lookRevision < 2)
        {
            ResetLooks();
            return;
        }
        if (lookRevision < 3)
        {
            murky = WithParticlesAndRaysOf(murky, WaterLook.Murky);
            clear = WithParticlesAndRaysOf(clear, WaterLook.Reference);
        }
        murky = WithSurfaceOf(murky, WaterLook.Murky);
        clear = WithSurfaceOf(clear, WaterLook.Reference);
        lookRevision = CurrentLookRevision;
    }

    private static WaterLook WithSurfaceOf(WaterLook look, WaterLook source)
    {
        look.surfaceSkyColor = source.surfaceSkyColor;
        look.surfaceReflectionTint = source.surfaceReflectionTint;
        look.surfaceSunIntensity = source.surfaceSunIntensity;
        look.surfaceHighlightIntensity = source.surfaceHighlightIntensity;
        look.surfaceWaveStrength = source.surfaceWaveStrength;
        look.surfaceVisibleDepth = source.surfaceVisibleDepth;
        return look;
    }

    private static WaterLook WithParticlesAndRaysOf(WaterLook look, WaterLook source)
    {
        look.snowDensity = source.snowDensity;
        look.snowSize = source.snowSize;
        look.flakeDensity = source.flakeDensity;
        look.flakeSize = source.flakeSize;
        look.particleColor = source.particleColor;
        look.particleBrightness = source.particleBrightness;
        look.particleSparkle = source.particleSparkle;
        look.godRayIntensity = source.godRayIntensity;
        look.godRayLength = source.godRayLength;
        look.godRaySharpness = source.godRaySharpness;
        return look;
    }

    [Tooltip("Fraction of the camera far plane at which geometry starts fading fully into water. " +
             "Guarantees nothing pops in at the far plane, whatever the extinction values are.")]
    [Range(0.3f, 1f)] public float farFadeStart = 0.75f;

    [Header("Depth")]
    [Tooltip("World height of the imagined water surface. The scene has none; this only drives the light falloff with depth.")]
    public float surfaceHeight = 40f;
    [Tooltip("How fast sunlight fades per metre below the surface, per colour channel.")]
    public Vector3 depthAttenuation = new Vector3(0.035f, 0.014f, 0.008f);
    [Tooltip("0 = depth has no effect on lit geometry, 1 = full Beer-Lambert falloff from the surface.")]
    [Range(0f, 1f)] public float depthDarkening = 0.6f;

    [Header("Looking up")]
    [Tooltip("Direction-dependent open water: bright, diffuse Snell's window overhead, darker scattered blue below. " +
             "Off = open water is one flat colour.")]
    public bool lookUpEnabled = true;
    [Tooltip("Sun height above the horizon, in air. The scene has no directional light, so the sun is defined here.")]
    [Range(5f, 90f)] public float sunElevation = 60f;
    [Range(0f, 360f)] public float sunAzimuth = 35f;
    public Color surfaceLightColor = new Color(1f, 0.98f, 0.92f);
    [Tooltip("Brightness of the sky seen through the surface, before the water column above the camera absorbs it.")]
    [Min(0f)] public float surfaceLightIntensity = 3f;
    [Tooltip("Blur of the window edge in degrees. Large values keep the surface from ever looking sharp.")]
    [Range(0f, 30f)] public float windowSoftness = 14f;
    [Tooltip("Higher = tighter glow around the refracted sun.")]
    [Range(1f, 128f)] public float sunHaloSharpness = 12f;
    [Min(0f)] public float sunHaloIntensity = 0.8f;
    [Tooltip("Brightness of open water straight down, relative to the horizon.")]
    [Range(0f, 1f)] public float nadirBrightness = 0.35f;
    [Range(0f, 1f)] public float rippleStrength = 0.25f;
    [Tooltip("Size of the ripples on the imagined surface; higher = smaller waves.")]
    [Min(0.01f)] public float rippleScale = 1.5f;
    [Min(0f)] public float rippleSpeed = 0.6f;

    [Header("Surface from below")]
    [Tooltip("Draws the water surface overhead: refracting window with sun, wave highlights, mirrored deep water " +
             "outside the window. Off = only the soft window glow of the look-up view.")]
    public bool surfaceEnabled = true;
    [Tooltip("Height of the main swell in metres; the shorter components scale with it.")]
    [Min(0f)] public float waveAmplitude = 0.12f;
    [Tooltip("Wavelength of the main swell in metres. Waves have a fixed world size and are filtered with distance.")]
    [Min(0.1f)] public float waveLength = 6f;
    [Tooltip("Multiplies the deep-water wave speed (longer waves travel faster).")]
    [Min(0f)] public float waveSpeed = 0.5f;
    [Tooltip("Direction the main swell travels, degrees from +X towards +Z.")]
    [Range(0f, 360f)] public float waveDirection = 30f;
    [Tooltip("Width of the window edge (in sin² of the angle in air); wider = the edge frays more softly.")]
    [Range(0.01f, 0.5f)] public float surfaceEdgeSoftness = 0.12f;
    [Tooltip("Higher = smaller, more dazzling sun core.")]
    [Range(100f, 20000f)] public float sunCoreSharpness = 4000f;
    [Min(0f)] public float sunCoreIntensity = 30f;
    [Range(2f, 500f)] public float sunGlowSharpness = 60f;
    [Min(0f)] public float sunGlowIntensity = 2.5f;
    [Tooltip("Contrast of the wave highlights; high = thin streaks only where the waves focus the most.")]
    [Range(0.5f, 8f)] public float highlightSharpness = 2.5f;
    [Tooltip("Faint radial rays around the sun.")]
    public bool sunStreaks = true;
    [Min(0f)] public float sunStreakIntensity = 0.35f;
    [Range(4, 32)] public int sunStreakCount = 14;

    // Light from the whole sky enters the water inside this cone (critical angle for n = 1.333).
    public const float SnellWindowHalfAngle = 48.6f;
    private const float WaterRefractiveIndex = UnderwaterSurfaceMath.WaterRefractiveIndex;

    public UnderwaterSurfaceMath.WaveSettings Waves =>
        new UnderwaterSurfaceMath.WaveSettings(waveAmplitude, waveLength, waveSpeed, waveDirection);

    // Direction towards the sun in air (above the surface).
    public Vector3 SunDirectionInAir()
    {
        float elevation = sunElevation * Mathf.Deg2Rad;
        float azimuth = sunAzimuth * Mathf.Deg2Rad;
        float horizontal = Mathf.Cos(elevation);
        return new Vector3(horizontal * Mathf.Cos(azimuth), Mathf.Sin(elevation), horizontal * Mathf.Sin(azimuth));
    }

    // Direction from the eye towards the sun as seen underwater: refraction pulls it towards the zenith.
    public Vector3 SunDirectionUnderwater()
    {
        float zenithInAir = (90f - sunElevation) * Mathf.Deg2Rad;
        float zenithInWater = Mathf.Asin(Mathf.Sin(zenithInAir) / WaterRefractiveIndex);
        float azimuth = sunAzimuth * Mathf.Deg2Rad;
        float horizontal = Mathf.Sin(zenithInWater);
        return new Vector3(horizontal * Mathf.Cos(azimuth), Mathf.Cos(zenithInWater), horizontal * Mathf.Sin(azimuth));
    }

    // Cosine of the view-to-zenith angle where the window starts and where it is fully bright.
    public Vector2 WindowCosineRange() => new Vector2(
        Mathf.Cos(Mathf.Min(90f, SnellWindowHalfAngle + windowSoftness) * Mathf.Deg2Rad),
        Mathf.Cos(Mathf.Max(0f, SnellWindowHalfAngle - windowSoftness) * Mathf.Deg2Rad));

    [Header("Caustics")]
    public bool causticsEnabled = true;
    [Tooltip("Tileable edge-distance field, generated by Riff -> Setup Underwater.")]
    public Texture2D causticsTexture;
    [Tooltip("Voronoi cells per texture tile. Changing it needs Riff -> Setup Underwater to regenerate the texture.")]
    [Range(2, 16)] public int causticsCellsPerTile = 8;
    [Tooltip("Scale of the second layer relative to the first; close to but not 1, so the two webs never line up.")]
    [Range(0.5f, 2f)] public float causticsLayerScale = 0.93f;
    [Tooltip("Spatial frequency of the UV warp, per metre.")]
    [Min(0f)] public float causticsDistortionFrequency = 0.6f;
    [Tooltip("UV offset between the red and blue sample; a hint of the rainbow fringes real caustics have.")]
    [Range(0f, 0.02f)] public float causticsChromaticSplit = 0.003f;
    [Tooltip("0 = caustics only on surfaces facing the sun, 1 = on every surface regardless of its normal.")]
    [Range(0f, 1f)] public float causticsNormalBias = 0.45f;
    [Tooltip("0 = caustics only brighten the surface colour, 1 = they add their own light on top, " +
             "so lines stay bright on dark rock and plants.")]
    [Range(0f, 1f)] public float causticsAdditive = 0.4f;
    [Tooltip("How fast caustics fade per metre below the surface (they focus less the deeper the light travels).")]
    [Min(0f)] public float causticsDepthFade = 0.015f;
    [Tooltip("Distance from the camera where caustics start to fade.")]
    [Min(0f)] public float causticsFadeStart = 15f;
    [Tooltip("Distance from the camera where caustics are gone, so distant ground does not shimmer.")]
    [Min(0f)] public float causticsFadeEnd = 25f;

    // Edge distance (in cell widths) that maps to 1 in the caustics texture; shared by generator and shader.
    public const float CausticsEdgeFieldRange = 0.5f;
    private const float MinCausticsScale = 0.1f;

    // World size of one texture tile in metres for a given look.
    public float CausticsTileSize(WaterLook look) =>
        Mathf.Max(MinCausticsScale, look.causticsScale) * Mathf.Max(1, causticsCellsPerTile);

    [Header("Grading")]
    [Tooltip("Linear value the contrast pivots around; the scene is dark, so this sits well below mid grey.")]
    [Min(0.001f)] public float gradingContrastPivot = 0.06f;

    [Header("Distance blur")]
    [Tooltip("Softens distant geometry with a half-resolution blur mixed in by distance. Costs two small extra passes.")]
    public bool distanceBlurEnabled = true;
    [Min(0f)] public float distanceBlurStart = 12f;
    [Min(0f)] public float distanceBlurEnd = 35f;
    [Tooltip("How much of the blurred image replaces the sharp one at and beyond distanceBlurEnd.")]
    [Range(0f, 1f)] public float distanceBlurStrength = 0.8f;
    [Tooltip("Sample spread of the blur in half-resolution texels.")]
    [Range(0.5f, 4f)] public float distanceBlurRadius = 1.5f;

    [Header("Suspended particles")]
    public bool particlesEnabled = true;
    [Tooltip("Upper bound of fine marine-snow specks; the look's snowDensity picks a share of it.")]
    [Range(0, MarineSnowMath.MaxParticlesPerMesh)] public int snowMaxParticles = 2500;
    [Tooltip("Upper bound of large soft flakes.")]
    [Range(0, MarineSnowMath.MaxParticlesPerMesh)] public int flakeMaxParticles = 160;
    [Tooltip("Size of the box around the camera the particles live in. They wrap around inside it in world space.")]
    public Vector3 particleVolume = new Vector3(30f, 20f, 30f);
    [Tooltip("Particles closer than this are invisible, so none sticks to the lens.")]
    [Min(0f)] public float particleNearFadeStart = 0.4f;
    [Tooltip("From here on particles are fully visible (before the water swallows them).")]
    [Min(0f)] public float particleNearFadeEnd = 2f;
    [Tooltip("Metres per second the particles sink.")]
    [Min(0f)] public float particleSinkSpeed = 0.03f;
    [Tooltip("Slow current all particles drift with, metres per second.")]
    public Vector3 particleCurrent = new Vector3(0.05f, 0f, 0.02f);
    [Tooltip("Amplitude in metres of the swirling drift around the straight current.")]
    [Min(0f)] public float particleWander = 0.35f;
    [Tooltip("Extra brightness when looking towards the sun through a particle (forward scattering).")]
    [Min(0f)] public float particleSunGlow = 1.5f;
    [Range(1f, 32f)] public float particleSunGlowSharpness = 6f;

    [Header("God rays")]
    [Tooltip("Light shafts from the imagined surface along the refracted sun. Off for weak machines.")]
    public bool godRaysEnabled = true;
    [Tooltip("Multiplies the look's god ray intensity.")]
    [Min(0f)] public float godRayIntensity = 1f;
    [Tooltip("Raymarch steps per half-resolution pixel.")]
    [Range(MarineSnowMath.MinGodRaySteps, MarineSnowMath.MaxGodRaySteps)] public int godRaySteps = 12;
    [Tooltip("The march ends here even when nothing is hit; also where the shafts have faded out.")]
    [Min(1f)] public float godRayMaxDistance = 40f;

    [Header("Wellness")]
    [Tooltip("At or below this score the water looks fully murky.")]
    [Range(0f, 2f)] public float murkyAtScore = 0.6f;
    [Tooltip("At or above this score the water looks fully clear.")]
    [Range(0f, 2f)] public float clearAtScore = ReefStateThresholds.Restored;
    [Tooltip("Seconds the water needs to settle into a new clarity.")]
    [Min(0f)] public float clarityBlendTime = 3f;

    public float ClarityFor(float wellnessScore) => Mathf.InverseLerp(murkyAtScore, clearAtScore, wellnessScore);

    public WaterLook LookAt(float clarity) => WaterLook.Lerp(murky, clear, Mathf.Clamp01(clarity));
}
