using System.Collections.Generic;
using UnityEngine;

// Warm, slowly rising glitter + a pulsing glow around a coral with something to harvest, in the coral's seed colour
// pulled towards a warm tint (CoralHarvestGlow) — bigger and denser than the turquoise trash locator, stronger with
// a full stash or a seed. Built in code and put on the coral at runtime by CoralHarvestTarget, never on a prefab.
// Distance LOD with hysteresis and staggered checks like TrashLocatorEffect.
public class CoralHarvestGlowEffect : MonoBehaviour
{
    private const string PulseChildName = "Pulse";
    private const int IgnoreRaycastLayer = 2;
    private const float BaseRate = 7f;
    private const float BasePulseRate = 0.8f;

    private static Camera _camera;

    private readonly List<Renderer> _coralRenderers = new List<Renderer>();
    private CoralHarvestGlowSettings _settings;
    private Transform _coral;
    private ParticleSystem _sparkles;
    private ParticleSystem _pulse;
    private TrashLocatorLod _lod = TrashLocatorLod.Off;
    private float _level;
    private Color _tint = Color.white;
    private float _nextCheck;
    private bool _dirty = true;

    public static CoralHarvestGlowEffect Attach(Transform coral, CoralHarvestGlowSettings settings)
    {
        GameObject root = BuildDefault(TrashLocatorEffect.FallbackMaterial());
        root.name = "CoralHarvestGlow";
        root.transform.SetParent(coral, false);
        root.transform.localScale = Vector3.one;
        var effect = root.AddComponent<CoralHarvestGlowEffect>();
        effect._coral = coral;
        effect._settings = settings ?? new CoralHarvestGlowSettings();
        effect._sparkles = root.GetComponent<ParticleSystem>();
        effect._pulse = root.transform.Find(PulseChildName).GetComponent<ParticleSystem>();
        effect._nextCheck = Time.time + TickStagger.FirstDelay(coral.GetInstanceID(), effect._settings.checkInterval);
        return effect;
    }

    public void SetLevel(float level, Color tint)
    {
        _level = Mathf.Clamp01(level);
        _tint = tint;
        _dirty = true;
        // The L-system may have rebuilt its meshes since; measured again on the next refresh.
        _coralRenderers.Clear();
        Refresh();
    }

    private void Update()
    {
        if (Time.time < _nextCheck) return;
        _nextCheck = Time.time + Mathf.Max(0.05f, _settings.checkInterval);
        Refresh();
    }

    private void Refresh()
    {
        if (_coral == null) return;
        Bounds bounds = MeasureBounds();
        transform.SetPositionAndRotation(new Vector3(bounds.center.x, bounds.min.y + bounds.size.y * 0.35f, bounds.center.z),
                                         Quaternion.identity);
        _pulse.transform.SetPositionAndRotation(bounds.center, Quaternion.identity);

        Camera camera = MainCamera();
        float distance = camera != null ? Vector3.Distance(camera.transform.position, bounds.center) : 0f;
        TrashLocatorLod lod = _level > 0f ? CoralHarvestGlow.Lod(distance, _lod, _settings) : TrashLocatorLod.Off;
        if (lod == _lod && !_dirty) return;
        bool wasOff = _lod == TrashLocatorLod.Off;
        _lod = lod;
        _dirty = false;
        Apply(bounds, wasOff);
    }

    private void Apply(Bounds bounds, bool wasOff)
    {
        float emission = CoralHarvestGlow.Emission(_lod, _level, _settings);
        if (emission <= 0f)
        {
            _sparkles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            return;
        }

        float size = CoralHarvestGlow.SizeScale(_level, _settings);
        float spread = Mathf.Clamp(Mathf.Max(bounds.extents.x, bounds.extents.z), 0.4f, 3f);

        ParticleSystem.MainModule main = _sparkles.main;
        main.startSize = new ParticleSystem.MinMaxCurve(0.22f * size, 0.42f * size);
        main.startColor = new ParticleSystem.MinMaxGradient(WithAlpha(_tint, 0.75f), WithAlpha(Color.Lerp(_tint, Color.white, 0.45f), 0.85f));
        ParticleSystem.EmissionModule rate = _sparkles.emission;
        rate.rateOverTime = BaseRate * emission;
        ParticleSystem.ShapeModule shape = _sparkles.shape;
        shape.radius = spread * 0.8f;

        ParticleSystem.MainModule pulseMain = _pulse.main;
        pulseMain.startSize = Mathf.Max(1.5f, spread * 2.2f) * size;
        pulseMain.startColor = WithAlpha(_tint, 0.35f + 0.25f * _level);
        ParticleSystem.EmissionModule pulseRate = _pulse.emission;
        pulseRate.rateOverTime = BasePulseRate * Mathf.Lerp(0.6f, 1.4f, _level);

        if (wasOff || !_sparkles.isEmitting) _sparkles.Play(true);
    }

    private static Color WithAlpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

    private Bounds MeasureBounds()
    {
        if (_coralRenderers.Count == 0) CollectMeshRenderers();
        bool found = false;
        var bounds = new Bounds(_coral.position + Vector3.up, Vector3.one * 2f);
        foreach (Renderer r in _coralRenderers)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (!found) { bounds = r.bounds; found = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return bounds;
    }

    // Visible meshes of the coral only — never its own particles.
    private void CollectMeshRenderers()
    {
        foreach (Renderer r in _coral.GetComponentsInChildren<Renderer>(false))
        {
            if (r.transform.IsChildOf(transform)) continue;
            if (r is SkinnedMeshRenderer || r is MeshRenderer) _coralRenderers.Add(r);
        }
    }

    private static Camera MainCamera()
    {
        if (_camera == null) _camera = PS_TiltFive.Core.CameraHelper.Main;
        return _camera;
    }

    // Root = warm glitter rising slowly from the coral, child "Pulse" = a big soft glow breathing in and out.
    // Values are the level-0 look; Apply scales size and rate with the level.
    private static GameObject BuildDefault(Material material)
    {
        var root = new GameObject("CoralHarvestGlow") { layer = IgnoreRaycastLayer };
        ParticleSystem sparkles = root.AddComponent<ParticleSystem>();
        sparkles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = sparkles.main;
        main.duration = 5f;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Local;
        main.maxParticles = 60;
        main.stopAction = ParticleSystemStopAction.None;

        ParticleSystem.ShapeModule shape = sparkles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 1f;
        shape.radiusThickness = 1f;

        ParticleSystem.VelocityOverLifetimeModule velocity = sparkles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
        velocity.y = new ParticleSystem.MinMaxCurve(0.18f, 0.35f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);

        ParticleSystem.NoiseModule noise = sparkles.noise;
        noise.enabled = true;
        noise.strength = 0.18f;
        noise.frequency = 0.4f;
        noise.scrollSpeed = 0.15f;
        noise.quality = ParticleSystemNoiseQuality.Low;

        // Twinkle: brightness pulses over the lifetime instead of a plain fade.
        ParticleSystem.ColorOverLifetimeModule twinkle = sparkles.colorOverLifetime;
        twinkle.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.45f, 0.35f),
                    new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0.4f, 0.8f), new GradientAlphaKey(0f, 1f) });
        twinkle.color = new ParticleSystem.MinMaxGradient(gradient);

        ParticleSystem.SizeOverLifetimeModule grow = sparkles.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.4f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.5f)));

        ConfigureRenderer(root.GetComponent<ParticleSystemRenderer>(), material);

        var pulseObject = new GameObject(PulseChildName) { layer = IgnoreRaycastLayer };
        pulseObject.transform.SetParent(root.transform, false);
        ParticleSystem pulse = pulseObject.AddComponent<ParticleSystem>();
        pulse.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule pulseMain = pulse.main;
        pulseMain.duration = 2.5f;
        pulseMain.loop = true;
        pulseMain.playOnAwake = false;
        pulseMain.startLifetime = 2.5f;
        pulseMain.startSpeed = 0f;
        pulseMain.startSize = 2.5f;
        pulseMain.simulationSpace = ParticleSystemSimulationSpace.World;
        pulseMain.scalingMode = ParticleSystemScalingMode.Local;
        pulseMain.maxParticles = 4;
        pulseMain.stopAction = ParticleSystemStopAction.None;
        ParticleSystem.ShapeModule pulseShape = pulse.shape;
        pulseShape.enabled = false;

        ParticleSystem.ColorOverLifetimeModule breathe = pulse.colorOverLifetime;
        breathe.enabled = true;
        var breath = new Gradient();
        breath.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.45f), new GradientAlphaKey(0f, 1f) });
        breathe.color = new ParticleSystem.MinMaxGradient(breath);

        ParticleSystem.SizeOverLifetimeModule swell = pulse.sizeOverLifetime;
        swell.enabled = true;
        swell.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.6f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0.85f)));

        ConfigureRenderer(pulseObject.GetComponent<ParticleSystemRenderer>(), material);
        return root;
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
        renderer.minParticleSize = 0.003f;
    }
}
