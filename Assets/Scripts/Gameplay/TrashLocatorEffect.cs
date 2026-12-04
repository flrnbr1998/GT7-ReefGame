using System.Collections.Generic;
using UnityEngine;

// Rising sparkles + a soft pulse on the floor around one lying trash piece, so it is found in grass and murky
// water. Created at runtime by TrashPickupHandler (Attach) as a child of the trash, never on the prefab: icons
// (EditorIconRenderer) and the size normalisation of TrashCollectionSetup never see it, and every sort gets it.
// On pickup it detaches, stops emitting and destroys only itself once its particles are gone.
public class TrashLocatorEffect : MonoBehaviour
{
    public const string GroundChildName = "Ground";
    private const int IgnoreRaycastLayer = 2;
    private const float IntensityEpsilon = 0.02f;

    private struct SystemBase
    {
        public ParticleSystem system;
        public ParticleSystem.MinMaxCurve rate;
        public ParticleSystem.MinMaxCurve size;
        public float radius;
        public ParticleSystem.MinMaxGradient color;
    }

    private static Camera _camera;
    private static UnderwaterCameraEffect _water;
    private static Material _fallbackMaterial;
    private static Texture2D _fallbackTexture;

    private readonly List<Renderer> _ownerRenderers = new List<Renderer>();
    private readonly List<SystemBase> _systems = new List<SystemBase>();
    private readonly List<Transform> _groundChildren = new List<Transform>();
    private TrashLocatorSettings _settings;
    private Transform _owner;
    private TrashLocatorLod _lod = TrashLocatorLod.Off;
    private float _appliedIntensity = -1f;
    private float _sizeScale = 1f;
    private float _nextCheck;
    private bool _released;

    public static TrashLocatorEffect Attach(Transform owner, TrashLocatorConfig config)
    {
        if (owner == null) return null;
        config = TrashLocatorConfig.OrDefault(config);

        // Renderers are collected before the effect exists, so its particles never count as trash bounds.
        var renderers = new List<Renderer>();
        CollectMeshRenderers(owner, renderers);

        GameObject instance = config.effectPrefab != null
            ? Instantiate(config.effectPrefab)
            : BuildDefault(FallbackMaterial());
        instance.name = "TrashLocator";
        foreach (Transform t in instance.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = IgnoreRaycastLayer;
        foreach (Collider c in instance.GetComponentsInChildren<Collider>(true)) Destroy(c);

        instance.transform.SetParent(owner, false);
        instance.transform.localScale = Vector3.one;

        TrashLocatorEffect effect = instance.GetComponent<TrashLocatorEffect>();
        if (effect == null) effect = instance.AddComponent<TrashLocatorEffect>();
        effect.Initialize(owner, renderers, config.settings ?? new TrashLocatorSettings());
        return effect;
    }

    private void Initialize(Transform owner, List<Renderer> renderers, TrashLocatorSettings settings)
    {
        _owner = owner;
        _settings = settings;
        _ownerRenderers.AddRange(renderers);

        foreach (ParticleSystem system in GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.stopAction = ParticleSystemStopAction.None;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Local;
            ParticleSystem.CollisionModule collision = system.collision;
            collision.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            _systems.Add(new SystemBase
            {
                system = system,
                rate = system.emission.rateOverTime,
                size = main.startSize,
                radius = shape.enabled ? shape.radius : 0f,
                color = main.startColor,
            });
            if (system.transform != transform && system.name == GroundChildName) _groundChildren.Add(system.transform);

            // Keeps distant sparkles a few pixels big instead of sub-pixel (fraction of the viewport).
            ParticleSystemRenderer particleRenderer = system.GetComponent<ParticleSystemRenderer>();
            if (particleRenderer != null && settings.minParticleScreenSize > particleRenderer.minParticleSize)
                particleRenderer.minParticleSize = settings.minParticleScreenSize;
        }
        foreach (SystemBase entry in _systems) entry.system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);

        Bounds bounds = MeasureBounds();
        _sizeScale = TrashLocatorMath.SizeScale(bounds.size, _settings);
        _nextCheck = Time.time + TickStagger.FirstDelay(GetInstanceID(), _settings.checkInterval);
        Refresh();
    }

    // Pickup: the trash flies to the camera without its effect; the sparkles already emitted fade out in place.
    public void Release()
    {
        if (_released) return;
        _released = true;
        transform.SetParent(null, true);
        foreach (SystemBase entry in _systems)
            if (entry.system != null) entry.system.Stop(false, ParticleSystemStopBehavior.StopEmitting);
    }

    private void Update()
    {
        if (_released)
        {
            // Detached in Release: this only ever destroys the effect, never the trash.
            if (transform.parent == null && !AnyAlive()) Destroy(gameObject);
            return;
        }
        if (Time.time < _nextCheck) return;
        _nextCheck = Time.time + Mathf.Max(0.05f, _settings.checkInterval);
        Refresh();
    }

    private void Refresh()
    {
        Bounds bounds = MeasureBounds();
        transform.SetPositionAndRotation(TrashLocatorMath.EmitterPosition(bounds, _settings), Quaternion.identity);
        Vector3 ground = TrashLocatorMath.GroundPosition(bounds);
        foreach (Transform child in _groundChildren) child.SetPositionAndRotation(ground, Quaternion.identity);

        Camera camera = MainCamera();
        float distance = camera != null ? Vector3.Distance(camera.transform.position, transform.position) : 0f;
        TrashLocatorLod lod = TrashLocatorMath.Lod(distance, _lod, _settings);
        float intensity = TrashLocatorMath.Intensity(lod, _water != null ? _water.Clarity : 1f, _settings);

        if (lod == _lod && Mathf.Abs(intensity - _appliedIntensity) < IntensityEpsilon) return;
        bool wasOff = _lod == TrashLocatorLod.Off;
        _lod = lod;
        _appliedIntensity = intensity;
        Apply(lod, intensity, wasOff);
    }

    private void Apply(TrashLocatorLod lod, float intensity, bool wasOff)
    {
        if (lod == TrashLocatorLod.Off)
        {
            foreach (SystemBase entry in _systems) entry.system.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            return;
        }

        float emission = TrashLocatorMath.Emission(lod, _settings);
        float size = _sizeScale * TrashLocatorMath.SizeMultiplier(lod, _settings);
        foreach (SystemBase entry in _systems)
        {
            ParticleSystem.MainModule main = entry.system.main;
            main.startSize = Scale(entry.size, size);
            main.startColor = Scale(entry.color, intensity);
            ParticleSystem.EmissionModule rate = entry.system.emission;
            rate.rateOverTime = Scale(entry.rate, emission);
            if (entry.radius > 0f)
            {
                ParticleSystem.ShapeModule shape = entry.system.shape;
                shape.radius = entry.radius * _sizeScale;
            }
            if (wasOff || !entry.system.isEmitting) entry.system.Play(false);
        }
    }

    private static ParticleSystem.MinMaxCurve Scale(ParticleSystem.MinMaxCurve curve, float factor)
    {
        switch (curve.mode)
        {
            case ParticleSystemCurveMode.Constant:
                return new ParticleSystem.MinMaxCurve(curve.constant * factor);
            case ParticleSystemCurveMode.TwoConstants:
                return new ParticleSystem.MinMaxCurve(curve.constantMin * factor, curve.constantMax * factor);
            case ParticleSystemCurveMode.Curve:
                return new ParticleSystem.MinMaxCurve(curve.curveMultiplier * factor, curve.curve);
            default:
                return new ParticleSystem.MinMaxCurve(curve.curveMultiplier * factor, curve.curveMin, curve.curveMax);
        }
    }

    private static ParticleSystem.MinMaxGradient Scale(ParticleSystem.MinMaxGradient color, float intensity)
    {
        switch (color.mode)
        {
            case ParticleSystemGradientMode.Color:
                return new ParticleSystem.MinMaxGradient(Scale(color.color, intensity));
            case ParticleSystemGradientMode.TwoColors:
                return new ParticleSystem.MinMaxGradient(Scale(color.colorMin, intensity), Scale(color.colorMax, intensity));
            default:
                return color;
        }
    }

    private static Color Scale(Color color, float intensity) =>
        new Color(Mathf.Clamp01(color.r * intensity), Mathf.Clamp01(color.g * intensity),
                  Mathf.Clamp01(color.b * intensity), Mathf.Clamp01(color.a * intensity));

    private bool AnyAlive()
    {
        foreach (SystemBase entry in _systems)
            if (entry.system != null && entry.system.IsAlive(false)) return true;
        return false;
    }

    private Bounds MeasureBounds()
    {
        bool found = false;
        var bounds = new Bounds(_owner != null ? _owner.position : transform.position, Vector3.one * 0.5f);
        foreach (Renderer r in _ownerRenderers)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (!found) { bounds = r.bounds; found = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return bounds;
    }

    // Visible meshes only: particle systems, trails and lines of the prefab must not inflate the bounds.
    private static void CollectMeshRenderers(Transform owner, List<Renderer> result)
    {
        foreach (Renderer r in owner.GetComponentsInChildren<Renderer>(false))
        {
            if (r is SkinnedMeshRenderer skinned)
            {
                if (skinned.sharedMesh != null) result.Add(r);
            }
            else if (r is MeshRenderer)
            {
                MeshFilter filter = r.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null && filter.sharedMesh.vertexCount > 0) result.Add(r);
            }
        }
    }

    private static Camera MainCamera()
    {
        if (_camera == null)
        {
            _camera = PS_TiltFive.Core.CameraHelper.Main;
            _water = _camera != null ? _camera.GetComponent<UnderwaterCameraEffect>() : null;
        }
        return _camera;
    }

    // The default look, also used by Riff → Setup Trash Locator to build the prefab: root = rising sparkles,
    // child "Ground" = slow soft pulse on the floor. Additive, light turquoise; values are for a 1 m object at Mid,
    // which is also the smallest look (TrashLocatorSettings.minSizeScale 1). Sparkles rise ≈ 1–2.7 m, above seagrass.
    public static GameObject BuildDefault(Material material)
    {
        var root = new GameObject("TrashLocator") { layer = IgnoreRaycastLayer };
        ParticleSystem sparkles = root.AddComponent<ParticleSystem>();
        sparkles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = sparkles.main;
        main.duration = 4f;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 4.5f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 1f, 0.95f, 0.6f), new Color(0.85f, 1f, 1f, 0.7f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Local;
        main.maxParticles = 48;
        main.stopAction = ParticleSystemStopAction.None;

        ParticleSystem.EmissionModule emission = sparkles.emission;
        emission.rateOverTime = 9f;

        ParticleSystem.ShapeModule shape = sparkles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.35f;
        shape.radiusThickness = 1f;

        ParticleSystem.VelocityOverLifetimeModule velocity = sparkles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        // All three axes must use the same curve mode.
        velocity.x = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);
        velocity.y = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);

        ParticleSystem.NoiseModule noise = sparkles.noise;
        noise.enabled = true;
        noise.strength = 0.12f;
        noise.frequency = 0.6f;
        noise.scrollSpeed = 0.2f;
        noise.quality = ParticleSystemNoiseQuality.Low;

        ParticleSystem.ColorOverLifetimeModule fade = sparkles.colorOverLifetime;
        fade.enabled = true;
        fade.color = new ParticleSystem.MinMaxGradient(FadeGradient(new Color(1f, 1f, 1f), new Color(0.6f, 1f, 0.95f), 0.2f, 0.75f));

        ParticleSystem.SizeOverLifetimeModule grow = sparkles.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.5f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.3f)));

        ConfigureRenderer(root.GetComponent<ParticleSystemRenderer>(), material);

        var groundObject = new GameObject(GroundChildName) { layer = IgnoreRaycastLayer };
        groundObject.transform.SetParent(root.transform, false);
        ParticleSystem glow = groundObject.AddComponent<ParticleSystem>();
        glow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule glowMain = glow.main;
        glowMain.duration = 3f;
        glowMain.loop = true;
        glowMain.playOnAwake = false;
        glowMain.startLifetime = 3f;
        glowMain.startSpeed = 0f;
        glowMain.startSize = 1.5f;
        glowMain.startColor = new Color(0.5f, 1f, 0.95f, 0.42f);
        glowMain.simulationSpace = ParticleSystemSimulationSpace.World;
        glowMain.scalingMode = ParticleSystemScalingMode.Local;
        glowMain.maxParticles = 4;
        glowMain.stopAction = ParticleSystemStopAction.None;

        ParticleSystem.EmissionModule glowEmission = glow.emission;
        glowEmission.rateOverTime = 0.5f;
        ParticleSystem.ShapeModule glowShape = glow.shape;
        glowShape.enabled = false;

        ParticleSystem.ColorOverLifetimeModule glowFade = glow.colorOverLifetime;
        glowFade.enabled = true;
        glowFade.color = new ParticleSystem.MinMaxGradient(FadeGradient(Color.white, Color.white, 0.4f, 0.6f));

        ParticleSystem.SizeOverLifetimeModule glowGrow = glow.sizeOverLifetime;
        glowGrow.enabled = true;
        glowGrow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.5f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0.7f)));

        ConfigureRenderer(groundObject.GetComponent<ParticleSystemRenderer>(), material);
        return root;
    }

    private static Gradient FadeGradient(Color start, Color end, float fadeIn, float fadeOutStart)
    {
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(start, 0f), new GradientColorKey(end, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeIn),
                    new GradientAlphaKey(0.8f, fadeOutStart), new GradientAlphaKey(0f, 1f) });
        return gradient;
    }

    private static void ConfigureRenderer(ParticleSystemRenderer renderer, Material material)
    {
        if (renderer == null) return;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
    }

    // Runtime fallback without the editor-made material (Riff → Setup Trash Locator).
    // Soft additive dot, shared with the decompose puff (DecomposeEffect).
    public static Material FallbackMaterial()
    {
        if (_fallbackMaterial != null) return _fallbackMaterial;
        Shader shader = Shader.Find("Legacy Shaders/Particles/Additive");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        _fallbackMaterial = new Material(shader) { name = "TrashLocator (runtime)", hideFlags = HideFlags.DontSave };
        _fallbackMaterial.mainTexture = SoftDotTexture(64);
        if (_fallbackMaterial.HasProperty("_TintColor")) _fallbackMaterial.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
        return _fallbackMaterial;
    }

    public static Texture2D SoftDotTexture(int resolution)
    {
        if (_fallbackTexture != null && _fallbackTexture.width == resolution) return _fallbackTexture;
        var texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, true)
        {
            name = "TrashLocatorDot",
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave,
        };
        var pixels = new Color[resolution * resolution];
        for (int y = 0; y < resolution; y++)
            for (int x = 0; x < resolution; x++)
            {
                float a = TrashLocatorMath.SoftDot((x + 0.5f) / resolution, (y + 0.5f) / resolution);
                pixels[y * resolution + x] = new Color(1f, 1f, 1f, a);
            }
        texture.SetPixels(pixels);
        texture.Apply(true);
        _fallbackTexture = texture;
        return texture;
    }
}
