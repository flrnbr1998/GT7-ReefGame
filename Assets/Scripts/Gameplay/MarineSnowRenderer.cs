using System.Collections.Generic;
using UnityEngine;

// Draws the suspended particles around the main camera: one static mesh of quads, animated and wrapped
// entirely in Riff/MarineSnow (see MarineSnowMath for why). Reads the current water look from the
// UnderwaterCameraEffect next to it, so density, size and colour follow the wellness blend automatically.
[ExecuteAlways]
[RequireComponent(typeof(Camera), typeof(UnderwaterCameraEffect))]
public class MarineSnowRenderer : MonoBehaviour
{
    private const int Seed = 1723;
    // Big enough that the displaced quads are never frustum-culled; the camera far plane is only 70 m.
    private const float CullingBoundsSize = 100000f;
    private const float MaxSpinSpeed = 0.6f;

    private static readonly int VolumeId           = Shader.PropertyToID("_Volume");
    private static readonly int NearFadeStartId    = Shader.PropertyToID("_NearFadeStart");
    private static readonly int NearFadeEndId      = Shader.PropertyToID("_NearFadeEnd");
    private static readonly int SinkSpeedId        = Shader.PropertyToID("_SinkSpeed");
    private static readonly int CurrentId          = Shader.PropertyToID("_Current");
    private static readonly int WanderId           = Shader.PropertyToID("_Wander");
    private static readonly int SnowDensityId      = Shader.PropertyToID("_SnowDensity");
    private static readonly int SnowSizeId         = Shader.PropertyToID("_SnowSize");
    private static readonly int FlakeDensityId     = Shader.PropertyToID("_FlakeDensity");
    private static readonly int FlakeSizeId        = Shader.PropertyToID("_FlakeSize");
    private static readonly int ParticleColorId    = Shader.PropertyToID("_ParticleColor");
    private static readonly int SparkleId          = Shader.PropertyToID("_Sparkle");
    private static readonly int ExtinctionId       = Shader.PropertyToID("_Extinction");
    private static readonly int ScatterColorId     = Shader.PropertyToID("_ScatterColor");
    private static readonly int DepthAttenuationId = Shader.PropertyToID("_DepthAttenuation");
    private static readonly int DepthDarkeningId   = Shader.PropertyToID("_DepthDarkening");
    private static readonly int SurfaceHeightId    = Shader.PropertyToID("_SurfaceHeight");
    private static readonly int SunDirId           = Shader.PropertyToID("_SunDir");
    private static readonly int SunGlowId          = Shader.PropertyToID("_SunGlow");
    private static readonly int SunGlowSharpnessId = Shader.PropertyToID("_SunGlowSharpness");

    [Tooltip("Material with Riff/MarineSnow, created by Riff → Setup Underwater.")]
    [SerializeField] private Material _material;

    private Camera _camera;
    private UnderwaterCameraEffect _effect;
    private MaterialPropertyBlock _properties;
    private Mesh _mesh;
    private int _builtSnow = -1;
    private int _builtFlakes = -1;

    public void SetMaterial(Material material) => _material = material;

    private void OnEnable()
    {
        _camera = GetComponent<Camera>();
        _effect = GetComponent<UnderwaterCameraEffect>();
        _properties ??= new MaterialPropertyBlock();
    }

    private void OnDisable() => DestroyMesh();

    private void LateUpdate()
    {
        UnderwaterConfig config = _effect != null ? _effect.Config : null;
        if (config == null || !config.particlesEnabled || _material == null) return;
        if (!EnsureMesh(config)) return;

        UnderwaterConfig.WaterLook look = _effect.CurrentLook;
        _properties.SetVector(VolumeId, Vector3.Max(config.particleVolume, Vector3.one));
        _properties.SetFloat(NearFadeStartId, config.particleNearFadeStart);
        _properties.SetFloat(NearFadeEndId, config.particleNearFadeEnd);
        _properties.SetFloat(SinkSpeedId, config.particleSinkSpeed);
        _properties.SetVector(CurrentId, config.particleCurrent);
        _properties.SetFloat(WanderId, config.particleWander);
        _properties.SetFloat(SnowDensityId, look.snowDensity);
        _properties.SetFloat(SnowSizeId, look.snowSize);
        _properties.SetFloat(FlakeDensityId, look.flakeDensity);
        _properties.SetFloat(FlakeSizeId, look.flakeSize);
        _properties.SetColor(ParticleColorId, look.particleColor * look.particleBrightness);
        _properties.SetFloat(SparkleId, look.particleSparkle);
        _properties.SetVector(ExtinctionId, look.extinction);
        _properties.SetColor(ScatterColorId, look.scatterColor);
        _properties.SetVector(DepthAttenuationId, config.depthAttenuation);
        _properties.SetFloat(DepthDarkeningId, config.depthDarkening);
        _properties.SetFloat(SurfaceHeightId, config.surfaceHeight);
        _properties.SetVector(SunDirId, config.SunDirectionUnderwater());
        _properties.SetFloat(SunGlowId, config.particleSunGlow);
        _properties.SetFloat(SunGlowSharpnessId, config.particleSunGlowSharpness);

        Graphics.DrawMesh(_mesh, Matrix4x4.identity, _material, gameObject.layer, _camera, 0, _properties,
                          false, false, false);
    }

    private bool EnsureMesh(UnderwaterConfig config)
    {
        int snow = MarineSnowMath.ClampParticleCount(config.snowMaxParticles);
        int flakes = MarineSnowMath.ClampParticleCount(config.flakeMaxParticles);
        if (snow + flakes > MarineSnowMath.MaxParticlesPerMesh) flakes = MarineSnowMath.MaxParticlesPerMesh - snow;
        if (snow + flakes == 0) return false;
        if (_mesh != null && snow == _builtSnow && flakes == _builtFlakes) return true;

        DestroyMesh();
        _mesh = BuildMesh(snow, flakes);
        _builtSnow = snow;
        _builtFlakes = flakes;
        return true;
    }

    private static Mesh BuildMesh(int snow, int flakes)
    {
        int count = snow + flakes;
        var random = new System.Random(Seed);
        var positions = new List<Vector3>(count * 4);
        var corners = new List<Vector4>(count * 4);
        var data = new List<Vector4>(count * 4);
        var indices = new int[count * 6];

        for (int p = 0; p < count; p++)
        {
            bool flake = p >= snow;
            var seed = new Vector3(Next(random), Next(random), Next(random));
            // Ranks are spread evenly per class, so density × budget is exactly the number drawn.
            float rank = flake ? (p - snow + Next(random)) / flakes : (p + Next(random)) / snow;
            float rotation = Next(random);
            float spin = (Next(random) * 2f - 1f) * MaxSpinSpeed;
            var particle = new Vector4(rank, flake ? 1f : 0f, Next(random), Next(random));

            for (int c = 0; c < 4; c++)
            {
                positions.Add(seed);
                corners.Add(new Vector4(c == 1 || c == 2 ? 1f : -1f, c >= 2 ? 1f : -1f, rotation, spin));
                data.Add(particle);
            }
            int v = p * 4, i = p * 6;
            indices[i] = v; indices[i + 1] = v + 1; indices[i + 2] = v + 2;
            indices[i + 3] = v; indices[i + 4] = v + 2; indices[i + 5] = v + 3;
        }

        var mesh = new Mesh { name = "MarineSnow", hideFlags = HideFlags.HideAndDontSave };
        mesh.SetVertices(positions);
        mesh.SetUVs(0, corners);
        mesh.SetUVs(1, data);
        mesh.SetTriangles(indices, 0, false);
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * CullingBoundsSize);
        mesh.UploadMeshData(true);
        return mesh;
    }

    private static float Next(System.Random random) => (float)random.NextDouble();

    private void DestroyMesh()
    {
        if (_mesh == null) return;
        if (Application.isPlaying) Destroy(_mesh);
        else DestroyImmediate(_mesh);
        _mesh = null;
        _builtSnow = _builtFlakes = -1;
    }
}
