using UnityEngine;
using VContainer;

// Owns the underwater look of the main camera and replaces Unity's built-in fog, so there is exactly one
// distance-fade system. Runs in edit mode too, so the look can be tuned without entering Play Mode;
// there is no injection then and the water shows the neutral wellness score.
[ExecuteAlways]
[RequireComponent(typeof(Camera))]
public class UnderwaterCameraEffect : MonoBehaviour
{
    private const float NeutralScore = 1f;

    private const int WaterPass = 0;
    private const int BlurPass = 1;
    private const int CompositePass = 2;
    private const int GodRayPass = 3;
    private const int BlurDownsample = 2;
    private const int GodRayDownsample = 2;
    // Floors for values a half-filled preset could deserialize as 0 and that the shader divides by or uses as exponent.
    private const float MinExponent = 0.01f;
    private const float MinWidth = 0.001f;
    private const float MinFadeSpan = 0.01f;
    private const float MinWaveLength = 0.1f;
    private const float MinVisibleDepth = 1f;

    private static readonly int FrustumRaysId      = Shader.PropertyToID("_FrustumRays");
    private static readonly int ExtinctionId       = Shader.PropertyToID("_Extinction");
    private static readonly int ScatterColorId     = Shader.PropertyToID("_ScatterColor");
    private static readonly int DepthAttenuationId = Shader.PropertyToID("_DepthAttenuation");
    private static readonly int DepthDarkeningId   = Shader.PropertyToID("_DepthDarkening");
    private static readonly int SurfaceHeightId    = Shader.PropertyToID("_SurfaceHeight");
    private static readonly int FarFadeStartId     = Shader.PropertyToID("_FarFadeStart");
    private static readonly int CameraFarId        = Shader.PropertyToID("_CameraFar");
    private static readonly int LookUpEnabledId    = Shader.PropertyToID("_LookUpEnabled");
    private static readonly int SunDirId           = Shader.PropertyToID("_SunDir");
    private static readonly int SurfaceLightId     = Shader.PropertyToID("_SurfaceLight");
    private static readonly int WindowCosRangeId   = Shader.PropertyToID("_WindowCosRange");
    private static readonly int HaloSharpnessId    = Shader.PropertyToID("_HaloSharpness");
    private static readonly int HaloIntensityId    = Shader.PropertyToID("_HaloIntensity");
    private static readonly int NadirBrightnessId  = Shader.PropertyToID("_NadirBrightness");
    private static readonly int RippleStrengthId   = Shader.PropertyToID("_RippleStrength");
    private static readonly int RippleScaleId      = Shader.PropertyToID("_RippleScale");
    private static readonly int RippleSpeedId      = Shader.PropertyToID("_RippleSpeed");

    private static readonly int SurfaceEnabledId      = Shader.PropertyToID("_SurfaceEnabled");
    private static readonly int SunDirAirId           = Shader.PropertyToID("_SunDirAir");
    private static readonly int SurfaceSkyId          = Shader.PropertyToID("_SurfaceSky");
    private static readonly int SurfaceSunId          = Shader.PropertyToID("_SurfaceSun");
    private static readonly int ReflectionTintId      = Shader.PropertyToID("_ReflectionTint");
    private static readonly int HighlightIntensityId  = Shader.PropertyToID("_HighlightIntensity");
    private static readonly int HighlightSharpnessId  = Shader.PropertyToID("_HighlightSharpness");
    private static readonly int WaveStrengthId        = Shader.PropertyToID("_WaveStrength");
    private static readonly int VisibleDepthId        = Shader.PropertyToID("_VisibleDepth");
    private static readonly int WaveAmplitudeId       = Shader.PropertyToID("_WaveAmplitude");
    private static readonly int WaveLengthId          = Shader.PropertyToID("_WaveLength");
    private static readonly int WaveSpeedId           = Shader.PropertyToID("_WaveSpeed");
    private static readonly int WaveDirectionId       = Shader.PropertyToID("_WaveDirection");
    private static readonly int CurvatureScaleId      = Shader.PropertyToID("_CurvatureScale");
    private static readonly int SwellCurvatureScaleId = Shader.PropertyToID("_SwellCurvatureScale");
    private static readonly int EdgeSoftnessId        = Shader.PropertyToID("_EdgeSoftness");
    private static readonly int SunCoreSharpnessId    = Shader.PropertyToID("_SunCoreSharpness");
    private static readonly int SunCoreIntensityId    = Shader.PropertyToID("_SunCoreIntensity");
    private static readonly int SunGlowSharpnessId    = Shader.PropertyToID("_SunGlowSharpness");
    private static readonly int SunGlowIntensityId    = Shader.PropertyToID("_SunGlowIntensity");
    private static readonly int SunStreakIntensityId  = Shader.PropertyToID("_SunStreakIntensity");
    private static readonly int SunStreakCountId      = Shader.PropertyToID("_SunStreakCount");
    private static readonly int PixelAngleId          = Shader.PropertyToID("_PixelAngle");

    private static readonly int CausticsTexId          = Shader.PropertyToID("_CausticsTex");
    private static readonly int CausticsEnabledId      = Shader.PropertyToID("_CausticsEnabled");
    private static readonly int CausticsColorId        = Shader.PropertyToID("_CausticsColor");
    private static readonly int CausticsTileSizeId     = Shader.PropertyToID("_CausticsTileSize");
    private static readonly int CausticsEdgeRangeId    = Shader.PropertyToID("_CausticsEdgeRange");
    private static readonly int CausticsLineWidthId    = Shader.PropertyToID("_CausticsLineWidth");
    private static readonly int CausticsSharpnessId    = Shader.PropertyToID("_CausticsSharpness");
    private static readonly int CausticsDistortionId   = Shader.PropertyToID("_CausticsDistortion");
    private static readonly int CausticsDistortionFrequencyId = Shader.PropertyToID("_CausticsDistortionFrequency");
    private static readonly int CausticsSpeedId        = Shader.PropertyToID("_CausticsSpeed");
    private static readonly int CausticsLayerScaleId   = Shader.PropertyToID("_CausticsLayerScale");
    private static readonly int CausticsSplitId        = Shader.PropertyToID("_CausticsSplit");
    private static readonly int CausticsNormalBiasId   = Shader.PropertyToID("_CausticsNormalBias");
    private static readonly int CausticsAdditiveId     = Shader.PropertyToID("_CausticsAdditive");
    private static readonly int CausticsDepthFadeId    = Shader.PropertyToID("_CausticsDepthFade");
    private static readonly int CausticsFadeStartId    = Shader.PropertyToID("_CausticsFadeStart");
    private static readonly int CausticsFadeEndId      = Shader.PropertyToID("_CausticsFadeEnd");

    private static readonly int FinishInPassId      = Shader.PropertyToID("_FinishInPass");
    private static readonly int GradingGainId       = Shader.PropertyToID("_GradingGain");
    private static readonly int GradingContrastId   = Shader.PropertyToID("_GradingContrast");
    private static readonly int GradingPivotId      = Shader.PropertyToID("_GradingPivot");
    private static readonly int GradingSaturationId = Shader.PropertyToID("_GradingSaturation");
    private static readonly int GradingGammaId      = Shader.PropertyToID("_GradingGamma");
    private static readonly int GradingLiftId       = Shader.PropertyToID("_GradingLift");
    private static readonly int VignetteIntensityId = Shader.PropertyToID("_VignetteIntensity");
    private static readonly int VignetteRadiusId    = Shader.PropertyToID("_VignetteRadius");
    private static readonly int VignetteSoftnessId  = Shader.PropertyToID("_VignetteSoftness");
    private static readonly int VignetteColorId     = Shader.PropertyToID("_VignetteColor");

    private static readonly int SharpTexId     = Shader.PropertyToID("_SharpTex");
    private static readonly int BlurTexId      = Shader.PropertyToID("_BlurTex");
    private static readonly int BlurRadiusId   = Shader.PropertyToID("_BlurRadius");
    private static readonly int BlurStartId    = Shader.PropertyToID("_BlurStart");
    private static readonly int BlurEndId      = Shader.PropertyToID("_BlurEnd");
    private static readonly int BlurStrengthId = Shader.PropertyToID("_BlurStrength");

    private static readonly int GodRaysEnabledId   = Shader.PropertyToID("_GodRaysEnabled");
    private static readonly int GodRaysTexId       = Shader.PropertyToID("_GodRaysTex");
    private static readonly int GodRayColorId      = Shader.PropertyToID("_GodRayColor");
    private static readonly int GodRayStepsId      = Shader.PropertyToID("_GodRaySteps");
    private static readonly int GodRayMaxDistanceId = Shader.PropertyToID("_GodRayMaxDistance");
    private static readonly int GodRayLengthId     = Shader.PropertyToID("_GodRayLength");
    private static readonly int GodRaySharpnessId  = Shader.PropertyToID("_GodRaySharpness");

    [SerializeField] private UnderwaterConfig _config;
    [Tooltip("Hidden/Riff/Underwater — referenced here so it is included in builds.")]
    [SerializeField] private Shader _shader;
    [Tooltip("0–1 = fixed clarity (0 murky, 1 clear) regardless of wellness, e.g. for the main menu. Negative = follow wellness.")]
    [SerializeField] private float _fixedClarity = -1f;

    private IWellnessService _wellness;
    private Camera _camera;
    private Material _material;
    private readonly Vector3[] _corners = new Vector3[4];
    private float _score = NeutralScore;
    private float _clarity;
    private float _clarityVelocity;
    private float _vignetteOverrideIntensity;
    private float _vignetteOverrideWeight;

    [Inject]
    public void Construct(IWellnessService wellness)
    {
        _wellness = wellness;
        _wellness.OnScoreChanged += OnScoreChanged;
        _score = _wellness.Score;
        SnapClarity();
    }

    private void OnEnable()
    {
        _camera = GetComponent<Camera>();
        _camera.depthTextureMode |= DepthTextureMode.Depth;
        if (_config != null && _config.absorptionEnabled) RenderSettings.fog = false;
        if (_config != null && _config.LooksAreOutdated)
            Debug.LogWarning($"[UnderwaterCameraEffect] {_config.name} predates the current water presets. " +
                             "Run Riff → Setup Underwater to fill in the caustics, grading, vignette, particle, god ray and surface values.", _config);
        SnapClarity();
    }

    private void OnDisable() => DestroyMaterial();

    private void OnDestroy()
    {
        if (_wellness != null) _wellness.OnScoreChanged -= OnScoreChanged;
        DestroyMaterial();
    }

    private void OnScoreChanged(float score) => _score = score;

    public UnderwaterConfig Config => _config;

    // The blended look at the current clarity; MarineSnowRenderer reads it so particles follow the same blend.
    public UnderwaterConfig.WaterLook CurrentLook =>
        _config != null ? _config.LookAt(_clarity) : default;

    // 0 = murky, 1 = clear (blended like CurrentLook); 1 without a config. TrashLocatorEffect brightens in murky water.
    public float Clarity => _config != null ? _clarity : 1f;

    // Runtime-only stronger vignette (e.g. during dialogs, standing in for depth of field); weight 0 = preset value.
    public void SetVignetteOverride(float intensity, float weight)
    {
        _vignetteOverrideIntensity = intensity;
        _vignetteOverrideWeight = Mathf.Clamp01(weight);
    }

    private float TargetClarity => _fixedClarity >= 0f ? Mathf.Clamp01(_fixedClarity) : _config.ClarityFor(_score);

    public void SetFixedClarity(float clarity) => _fixedClarity = clarity;

    private void SnapClarity()
    {
        if (_config == null) return;
        _clarity = TargetClarity;
        _clarityVelocity = 0f;
    }

    private void Update()
    {
        if (_config == null) return;
        // The target is re-read every frame so config edits show up immediately while tuning.
        float target = TargetClarity;
        _clarity = Application.isPlaying && _config.clarityBlendTime > 0f
            ? Mathf.SmoothDamp(_clarity, target, ref _clarityVelocity, _config.clarityBlendTime)
            : target;
    }

    // Before transparents: particles and jellyfish write no depth and would otherwise be replaced by
    // whatever lies behind them. Consequence: grading and vignette do not reach them either.
    [ImageEffectOpaque]
    private void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        if (_config == null || !_config.absorptionEnabled || !EnsureMaterial())
        {
            Graphics.Blit(source, destination);
            return;
        }

        UnderwaterConfig.WaterLook look = _config.LookAt(_clarity);
        _material.SetMatrix(FrustumRaysId, FrustumRays());
        _material.SetVector(ExtinctionId, look.extinction);
        _material.SetColor(ScatterColorId, look.scatterColor);
        _material.SetVector(DepthAttenuationId, _config.depthAttenuation);
        _material.SetFloat(DepthDarkeningId, _config.depthDarkening);
        _material.SetFloat(SurfaceHeightId, _config.surfaceHeight);
        _material.SetFloat(FarFadeStartId, _config.farFadeStart);
        _material.SetFloat(CameraFarId, _camera.farClipPlane);
        // The caustics projection needs the sun even when the look-up view is off.
        _material.SetVector(SunDirId, _config.SunDirectionUnderwater());
        SetLookUp();
        // God rays sample the same waves, so these are set even with the surface off.
        SetWaves(look);
        SetSurface(look);
        SetCaustics(look);
        SetGrading(look);

        RenderTexture godRays = RenderGodRays(source, look);
        try
        {
            if (_config.distanceBlurEnabled && _config.distanceBlurStrength > 0f)
            {
                RenderWithDistanceBlur(source, destination);
                return;
            }
            _material.SetFloat(FinishInPassId, 1f);
            Graphics.Blit(source, destination, _material, WaterPass);
        }
        finally
        {
            _material.SetTexture(GodRaysTexId, null);
            if (godRays != null) RenderTexture.ReleaseTemporary(godRays);
        }
    }

    // Half-resolution raymarch into a two-channel target (shaft light, eye depth). The water pass upsamples it
    // depth-aware, so shafts do not bleed across silhouettes. Returns null when the rays are off.
    private RenderTexture RenderGodRays(RenderTexture source, UnderwaterConfig.WaterLook look)
    {
        float intensity = look.godRayIntensity * _config.godRayIntensity;
        bool enabled = _config.godRaysEnabled && intensity > 0f;
        _material.SetFloat(GodRaysEnabledId, enabled ? 1f : 0f);
        if (!enabled) return null;

        _material.SetColor(GodRayColorId, _config.surfaceLightColor * intensity);
        _material.SetFloat(GodRayStepsId, MarineSnowMath.ClampGodRaySteps(_config.godRaySteps));
        _material.SetFloat(GodRayMaxDistanceId, Mathf.Min(_config.godRayMaxDistance, _camera.farClipPlane));
        _material.SetFloat(GodRayLengthId, Mathf.Max(look.godRayLength, 0.1f));
        _material.SetFloat(GodRaySharpnessId, Mathf.Max(look.godRaySharpness, MinExponent));

        RenderTextureFormat format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGHalf)
            ? RenderTextureFormat.RGHalf
            : RenderTextureFormat.ARGBHalf;
        RenderTexture rays = RenderTexture.GetTemporary(Mathf.Max(1, source.width / GodRayDownsample),
                                                        Mathf.Max(1, source.height / GodRayDownsample), 0, format,
                                                        RenderTextureReadWrite.Linear);
        rays.filterMode = FilterMode.Point;
        Graphics.Blit(source, rays, _material, GodRayPass);
        _material.SetTexture(GodRaysTexId, rays);
        return rays;
    }

    // Water pass into a temporary target, two half-resolution blur taps, then a composite that mixes the
    // sharp and the blurred image by distance and grades the result.
    private void RenderWithDistanceBlur(RenderTexture source, RenderTexture destination)
    {
        RenderTextureDescriptor full = source.descriptor;
        full.msaaSamples = 1;
        full.depthBufferBits = 0;
        RenderTextureDescriptor half = full;
        half.width = Mathf.Max(1, full.width / BlurDownsample);
        half.height = Mathf.Max(1, full.height / BlurDownsample);

        RenderTexture sharp = RenderTexture.GetTemporary(full);
        RenderTexture blurA = RenderTexture.GetTemporary(half);
        RenderTexture blurB = RenderTexture.GetTemporary(half);
        try
        {
            _material.SetFloat(FinishInPassId, 0f);
            Graphics.Blit(source, sharp, _material, WaterPass);

            _material.SetFloat(BlurRadiusId, _config.distanceBlurRadius);
            Graphics.Blit(sharp, blurA, _material, BlurPass);
            Graphics.Blit(blurA, blurB, _material, BlurPass);

            _material.SetTexture(SharpTexId, sharp);
            _material.SetTexture(BlurTexId, blurB);
            _material.SetFloat(BlurStartId, _config.distanceBlurStart);
            _material.SetFloat(BlurEndId, Mathf.Max(_config.distanceBlurEnd, _config.distanceBlurStart + MinFadeSpan));
            _material.SetFloat(BlurStrengthId, _config.distanceBlurStrength);
            // The source goes in again as _MainTex only so the composite sees the same UV flip as the water pass.
            Graphics.Blit(source, destination, _material, CompositePass);
        }
        finally
        {
            _material.SetTexture(SharpTexId, null);
            _material.SetTexture(BlurTexId, null);
            RenderTexture.ReleaseTemporary(sharp);
            RenderTexture.ReleaseTemporary(blurA);
            RenderTexture.ReleaseTemporary(blurB);
        }
    }

    private void SetCaustics(UnderwaterConfig.WaterLook look)
    {
        bool enabled = _config.causticsEnabled && _config.causticsTexture != null && look.causticsIntensity > 0f;
        _material.SetFloat(CausticsEnabledId, enabled ? 1f : 0f);
        if (!enabled) return;
        _material.SetTexture(CausticsTexId, _config.causticsTexture);
        _material.SetColor(CausticsColorId, look.causticsColor * look.causticsIntensity);
        _material.SetFloat(CausticsTileSizeId, _config.CausticsTileSize(look));
        _material.SetFloat(CausticsEdgeRangeId, UnderwaterConfig.CausticsEdgeFieldRange);
        _material.SetFloat(CausticsLineWidthId, Mathf.Max(look.causticsLineWidth, MinWidth));
        _material.SetFloat(CausticsSharpnessId, Mathf.Max(look.causticsSharpness, MinExponent));
        _material.SetFloat(CausticsDistortionId, look.causticsDistortion);
        _material.SetFloat(CausticsDistortionFrequencyId, _config.causticsDistortionFrequency);
        _material.SetFloat(CausticsSpeedId, look.causticsSpeed);
        _material.SetFloat(CausticsLayerScaleId, _config.causticsLayerScale);
        _material.SetFloat(CausticsSplitId, _config.causticsChromaticSplit);
        _material.SetFloat(CausticsNormalBiasId, _config.causticsNormalBias);
        _material.SetFloat(CausticsAdditiveId, _config.causticsAdditive);
        _material.SetFloat(CausticsDepthFadeId, _config.causticsDepthFade);
        _material.SetFloat(CausticsFadeStartId, _config.causticsFadeStart);
        _material.SetFloat(CausticsFadeEndId, Mathf.Max(_config.causticsFadeEnd, _config.causticsFadeStart + MinFadeSpan));
    }

    private void SetGrading(UnderwaterConfig.WaterLook look)
    {
        _material.SetVector(GradingGainId, look.gradingGain);
        _material.SetFloat(GradingContrastId, Mathf.Max(look.gradingContrast, MinExponent));
        _material.SetFloat(GradingPivotId, Mathf.Max(_config.gradingContrastPivot, MinWidth));
        _material.SetFloat(GradingSaturationId, look.gradingSaturation);
        _material.SetVector(GradingGammaId, Vector3.Max(look.gradingGamma, Vector3.one * MinExponent));
        _material.SetColor(GradingLiftId, look.gradingLift);
        _material.SetFloat(VignetteIntensityId,
            Mathf.Lerp(look.vignetteIntensity, _vignetteOverrideIntensity, _vignetteOverrideWeight));
        _material.SetFloat(VignetteRadiusId, look.vignetteRadius);
        _material.SetFloat(VignetteSoftnessId, Mathf.Max(look.vignetteSoftness, MinFadeSpan));
        _material.SetColor(VignetteColorId, look.vignetteColor);
    }

    private void SetLookUp()
    {
        _material.SetFloat(LookUpEnabledId, _config.lookUpEnabled ? 1f : 0f);
        if (!_config.lookUpEnabled) return;
        _material.SetColor(SurfaceLightId, _config.surfaceLightColor * _config.surfaceLightIntensity);
        _material.SetVector(WindowCosRangeId, _config.WindowCosineRange());
        _material.SetFloat(HaloSharpnessId, _config.sunHaloSharpness);
        _material.SetFloat(HaloIntensityId, _config.sunHaloIntensity);
        _material.SetFloat(NadirBrightnessId, _config.nadirBrightness);
        _material.SetFloat(RippleStrengthId, _config.rippleStrength);
        _material.SetFloat(RippleScaleId, _config.rippleScale);
        _material.SetFloat(RippleSpeedId, _config.rippleSpeed);
    }

    private void SetWaves(UnderwaterConfig.WaterLook look)
    {
        UnderwaterSurfaceMath.WaveSettings waves = _config.Waves;
        float direction = waves.directionDegrees * Mathf.Deg2Rad;
        _material.SetFloat(WaveAmplitudeId, waves.amplitude);
        _material.SetFloat(WaveLengthId, Mathf.Max(waves.wavelength, MinWaveLength));
        _material.SetFloat(WaveSpeedId, waves.speed);
        _material.SetVector(WaveDirectionId, new Vector4(Mathf.Cos(direction), Mathf.Sin(direction), 0f, 0f));
        _material.SetFloat(WaveStrengthId, look.surfaceWaveStrength);
        _material.SetFloat(CurvatureScaleId, UnderwaterSurfaceMath.CurvatureScale(waves, UnderwaterSurfaceMath.WaveCount));
        _material.SetFloat(SwellCurvatureScaleId, UnderwaterSurfaceMath.CurvatureScale(waves, UnderwaterSurfaceMath.SwellCount));
    }

    private void SetSurface(UnderwaterConfig.WaterLook look)
    {
        _material.SetFloat(SurfaceEnabledId, _config.surfaceEnabled ? 1f : 0f);
        if (!_config.surfaceEnabled) return;
        Color light = _config.surfaceLightColor;
        _material.SetVector(SunDirAirId, _config.SunDirectionInAir());
        _material.SetColor(SurfaceSkyId, look.surfaceSkyColor * light);
        _material.SetColor(SurfaceSunId, light * look.surfaceSunIntensity);
        _material.SetColor(ReflectionTintId, look.surfaceReflectionTint);
        _material.SetFloat(HighlightIntensityId, look.surfaceHighlightIntensity);
        _material.SetFloat(HighlightSharpnessId, Mathf.Max(_config.highlightSharpness, MinExponent));
        _material.SetFloat(VisibleDepthId, Mathf.Max(look.surfaceVisibleDepth, MinVisibleDepth));
        _material.SetFloat(EdgeSoftnessId, Mathf.Max(_config.surfaceEdgeSoftness, MinWidth));
        _material.SetFloat(SunCoreSharpnessId, _config.sunCoreSharpness);
        _material.SetFloat(SunCoreIntensityId, _config.sunCoreIntensity);
        _material.SetFloat(SunGlowSharpnessId, _config.sunGlowSharpness);
        _material.SetFloat(SunGlowIntensityId, _config.sunGlowIntensity);
        _material.SetFloat(SunStreakIntensityId, _config.sunStreaks ? _config.sunStreakIntensity : 0f);
        _material.SetFloat(SunStreakCountId, _config.sunStreakCount);
        _material.SetFloat(PixelAngleId,
            2f * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1, _camera.pixelHeight));
    }

    // The surface height the cameras must stay below; NaN without a config.
    public float SurfaceHeight => _config != null ? _config.surfaceHeight : float.NaN;

    private Matrix4x4 FrustumRays()
    {
        float far = _camera.farClipPlane;
        // Order returned: bottom-left, top-left, top-right, bottom-right (camera space).
        _camera.CalculateFrustumCorners(new Rect(0f, 0f, 1f, 1f), far, Camera.MonoOrStereoscopicEye.Mono, _corners);

        var rays = new Matrix4x4();
        rays.SetRow(0, Ray(_corners[0], far));
        rays.SetRow(1, Ray(_corners[3], far));
        rays.SetRow(2, Ray(_corners[1], far));
        rays.SetRow(3, Ray(_corners[2], far));
        return rays;
    }

    private Vector4 Ray(Vector3 cameraSpaceCorner, float far) =>
        _camera.transform.TransformVector(cameraSpaceCorner / far);

    private bool EnsureMaterial()
    {
        if (_material != null) return true;
        Shader shader = _shader != null ? _shader : Shader.Find("Hidden/Riff/Underwater");
        if (shader == null || !shader.isSupported) return false;
        _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        return true;
    }

    private void DestroyMaterial()
    {
        if (_material == null) return;
        if (Application.isPlaying) Destroy(_material);
        else DestroyImmediate(_material);
        _material = null;
    }
}
