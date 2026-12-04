using UnityEngine;

// The faint puff of a piece of trash a coral decomposes: small specks in the coral's seed colour drift up while the
// piece shrinks, then the effect removes itself. Built in code (no prefab, no setup step), world space, so the
// specks stay where the piece was. PlayStream draws the thin thread of specks from the piece to its coral while it
// dissolves, so the player sees which coral eats which trash.
public static class DecomposeEffect
{
    public static void Play(Vector3 position, float size, float seconds, Color tint)
    {
        var effectObject = new GameObject("DecomposeEffect") { layer = 2 };
        effectObject.transform.position = position;
        var system = effectObject.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = system.main;
        main.duration = Mathf.Max(0.1f, seconds);
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f * Mathf.Clamp(size, 0.5f, 3f), 0.12f * Mathf.Clamp(size, 0.5f, 3f));
        main.startColor = new Color(tint.r, tint.g, tint.b, 0.55f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.05f;
        main.maxParticles = 40;
        main.stopAction = ParticleSystemStopAction.Destroy;

        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = 7f;

        ParticleSystem.ShapeModule shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = Mathf.Clamp(size * 0.4f, 0.1f, 1.2f);

        ParticleSystem.ColorOverLifetimeModule colour = system.colorOverLifetime;
        colour.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
        colour.color = fade;

        var renderer = effectObject.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = TrashLocatorEffect.FallbackMaterial();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        system.Play();
    }
    // Specks leave the piece towards the coral and fade out on arrival; emission stops with the dissolve (seconds),
    // the last specks finish their flight, then the effect removes itself.
    public static void PlayStream(Vector3 from, Vector3 to, float seconds, Color tint, CoralPlanningSettings settings)
    {
        Vector3 path = to - from;
        float distance = path.magnitude;
        if (distance < 0.5f) return;
        settings ??= new CoralPlanningSettings();
        float flight = Mathf.Max(0.1f, settings.streamFlightSeconds);

        var effectObject = new GameObject("DecomposeStream") { layer = 2 };
        effectObject.transform.SetPositionAndRotation(from, Quaternion.LookRotation(path / distance));
        var system = effectObject.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = system.main;
        main.duration = Mathf.Max(0.1f, seconds);
        main.loop = false;
        main.startLifetime = flight;
        main.startSpeed = distance / flight;
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.12f);
        main.startColor = new Color(tint.r, tint.g, tint.b, Mathf.Clamp01(settings.streamAlpha));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0f;
        main.maxParticles = 64;
        main.stopAction = ParticleSystemStopAction.Destroy;

        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = Mathf.Max(1f, settings.streamRate);

        // A narrow cone along the path: a thread, not a beam.
        ParticleSystem.ShapeModule shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 2f;
        shape.radius = 0.08f;

        ParticleSystem.NoiseModule noise = system.noise;
        noise.enabled = true;
        noise.strength = 0.15f;
        noise.frequency = 0.6f;

        ParticleSystem.ColorOverLifetimeModule colour = system.colorOverLifetime;
        colour.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.8f),
                             new GradientAlphaKey(0f, 1f) });
        colour.color = fade;

        var renderer = effectObject.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = TrashLocatorEffect.FallbackMaterial();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        system.Play();
    }
}
