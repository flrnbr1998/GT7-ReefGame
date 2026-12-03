using UnityEngine;

// The faint puff of a piece of trash a coral decomposes: small specks in the coral's seed colour drift up while the
// piece shrinks, then the effect removes itself. Built in code (no prefab, no setup step), world space, so the
// specks stay where the piece was.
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
}
