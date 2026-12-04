using UnityEngine;

// The math of the suspended particles and god rays that is shared between C# and the shaders
// (Riff/MarineSnow mirrors WrapAroundCamera, IsDrawn and the fades). Kept here so it is testable.
//
// Why GPU wrap-around instead of a ParticleSystem: the volume follows the camera without any particle
// moving with it, because every particle keeps a fixed world position plus a time-based drift and only its
// position *modulo the volume* is taken around the camera. No CPU work per frame, no respawn pops, and the
// count can change smoothly with wellness by cutting particles on a per-particle rank instead of re-emitting.
public static class MarineSnowMath
{
    // Four vertices per particle with 16-bit indices.
    public const int MaxParticlesPerMesh = 16383;
    public const int MinGodRaySteps = 4;
    public const int MaxGodRaySteps = 16;
    // Particles this close to their rank threshold fade instead of popping when the density changes.
    public const float DensityFadeWidth = 0.05f;
    // Share of the half volume over which particles fade in at the wrap border.
    public const float EdgeFadeWidth = 0.2f;

    public static int ClampParticleCount(int count) => Mathf.Clamp(count, 0, MaxParticlesPerMesh);

    public static int ClampGodRaySteps(int steps) => Mathf.Clamp(steps, MinGodRaySteps, MaxGodRaySteps);

    // Number of particles a density draws out of a budget; the shader draws exactly those with rank < density.
    public static int VisibleCount(float density, int maxParticles) =>
        Mathf.RoundToInt(Mathf.Clamp01(density) * ClampParticleCount(maxParticles));

    public static float DensityAlpha(float rank, float density) =>
        Mathf.Clamp01((Mathf.Clamp01(density) - rank) / DensityFadeWidth);

    public static bool IsDrawn(float rank, float density) => DensityAlpha(rank, density) > 0f;

    // Maps a world position into the box of size `volume` centred on the camera, repeating every `volume`.
    public static Vector3 WrapAroundCamera(Vector3 position, Vector3 camera, Vector3 volume) => camera + new Vector3(
        Wrap(position.x - camera.x, volume.x),
        Wrap(position.y - camera.y, volume.y),
        Wrap(position.z - camera.z, volume.z));

    // Offset in [-size/2, size/2).
    public static float Wrap(float offset, float size)
    {
        if (size <= 0f) return 0f;
        float t = offset / size + 0.5f;
        return (t - Mathf.Floor(t) - 0.5f) * size;
    }

    public static float NearFade(float distance, float start, float end) =>
        end <= start ? (distance >= start ? 1f : 0f) : Mathf.Clamp01((distance - start) / (end - start));

    // 1 well inside the volume, 0 at its border, so a particle never pops when it wraps to the other side.
    public static float EdgeFade(Vector3 offsetFromCamera, Vector3 volume)
    {
        float worst = 0f;
        for (int axis = 0; axis < 3; axis++)
        {
            float half = volume[axis] * 0.5f;
            if (half <= 0f) return 0f;
            worst = Mathf.Max(worst, Mathf.Abs(offsetFromCamera[axis]) / half);
        }
        return Mathf.Clamp01((1f - worst) / EdgeFadeWidth);
    }

    // Light reaching a point after travelling `metresBelowSurface` down along the sun: the god ray falloff.
    // godRayLength is where it has dropped to 1/e.
    public static float ShaftFalloff(float metresBelowSurface, float godRayLength) =>
        Mathf.Exp(-Mathf.Max(0f, metresBelowSurface) / Mathf.Max(0.1f, godRayLength));

    // Point on the surface plane where the refracted sun ray through `position` enters the water.
    public static Vector2 SurfaceEntry(Vector3 position, Vector3 sunDirection, float surfaceHeight)
    {
        float up = Mathf.Max(sunDirection.y, 0.01f);
        float rise = surfaceHeight - position.y;
        return new Vector2(position.x + sunDirection.x / up * rise, position.z + sunDirection.z / up * rise);
    }
}
