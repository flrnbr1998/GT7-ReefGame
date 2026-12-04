using UnityEngine;

// The water surface seen from below, as the underwater shader draws it (Hidden/Riff/Underwater mirrors
// Intersect, the wave field, Refract/Reflectance and Visibility). There is no surface mesh: the view ray is cut
// with the plane y = surfaceHeight and the plane is bent by an analytic height field, so the waves have a fixed
// world size and move with correct perspective. Kept here so the optics are testable.
public static class UnderwaterSurfaceMath
{
    public const float WaterRefractiveIndex = 1.333f;
    // Fresnel reflectance at normal incidence for water/air: ((n - 1) / (n + 1))².
    public const float NormalReflectance = 0.0204f;
    // Rays flatter than this never reach the surface within any sensible distance.
    public const float MinUpward = 1e-3f;
    // How far below the surface the cameras stay, so the near plane never pokes through it.
    public const float CameraSurfaceMargin = 0.5f;
    // Path length at which the surface has faded to 10 % is the look's surfaceVisibleDepth.
    public const float VisibilityAtVisibleDepth = 0.1f;
    public const float Gravity = 9.81f;
    // A wave fades out while one pixel covers between these shares of its wavelength (Nyquist is 0.5),
    // so distant waves are filtered instead of aliasing into flicker.
    public const float FilterStart = 0.2f;
    public const float FilterEnd = 0.5f;

    // Six directional sines: four swell components and a fine octave. Wavelength and amplitude are relative to
    // the configured wave; ratios are irrational so the sum never repeats visibly.
    public const int WaveCount = 6;
    public const int SwellCount = 4;
    public static readonly float[] WavelengthRatio = { 1f, 0.61f, 0.37f, 0.23f, 0.113f, 0.071f };
    public static readonly float[] AmplitudeRatio = { 1f, 0.55f, 0.32f, 0.18f, 0.07f, 0.045f };
    public static readonly float[] AngleOffsetDegrees = { 0f, 38f, -47f, 101f, 64f, -23f };
    public static readonly float[] Phase = { 0f, 1.7f, 4.1f, 2.6f, 5.3f, 0.9f };

    public static float CriticalAngleDegrees => Mathf.Asin(1f / WaterRefractiveIndex) * Mathf.Rad2Deg;

    // Distance along `direction` to the surface plane; false when the ray points down, starts above the
    // surface or the hit lies beyond `maxDistance` (geometry in front hides the surface).
    public static bool TryIntersect(Vector3 origin, Vector3 direction, float surfaceHeight, float maxDistance, out float distance)
    {
        distance = 0f;
        if (direction.y < MinUpward || origin.y >= surfaceHeight) return false;
        distance = (surfaceHeight - origin.y) / direction.y;
        return distance <= maxDistance;
    }

    public struct WaveSettings
    {
        public float amplitude;
        public float wavelength;
        public float speed;
        public float directionDegrees;

        public WaveSettings(float amplitude, float wavelength, float speed, float directionDegrees)
        {
            this.amplitude = amplitude;
            this.wavelength = wavelength;
            this.speed = speed;
            this.directionDegrees = directionDegrees;
        }
    }

    // Height, slope (dh/dx, dh/dz) and Laplacian of the surface at p. `footprint` is the size of one pixel on the
    // surface in metres; waves smaller than it are faded out. Deep-water dispersion: longer waves travel faster.
    public static void Sample(Vector2 p, float time, float footprint, WaveSettings waves, int count,
                              out float height, out Vector2 slope, out float laplacian)
    {
        height = 0f;
        slope = Vector2.zero;
        laplacian = 0f;
        float wavelength = Mathf.Max(0.01f, waves.wavelength);
        for (int i = 0; i < Mathf.Min(count, WaveCount); i++)
        {
            float length = wavelength * WavelengthRatio[i];
            float weight = WaveWeight(footprint, length);
            if (weight <= 0f) continue;
            float k = 2f * Mathf.PI / length;
            float angle = (waves.directionDegrees + AngleOffsetDegrees[i]) * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float omega = Mathf.Sqrt(Gravity * k) * waves.speed;
            float a = waves.amplitude * AmplitudeRatio[i] * weight;
            float phase = k * Vector2.Dot(dir, p) - omega * time + Phase[i];
            float s = Mathf.Sin(phase), c = Mathf.Cos(phase);
            height += a * s;
            slope += dir * (a * k * c);
            laplacian -= a * k * k * s;
        }
    }

    // 1 / summed curvature amplitude (a·k²) of the first `count` waves: maps a Laplacian into roughly [-1, 1].
    public static float CurvatureScale(WaveSettings waves, int count)
    {
        float wavelength = Mathf.Max(0.01f, waves.wavelength);
        float sum = 0f;
        for (int i = 0; i < Mathf.Min(count, WaveCount); i++)
        {
            float k = 2f * Mathf.PI / (wavelength * WavelengthRatio[i]);
            sum += waves.amplitude * AmplitudeRatio[i] * k * k;
        }
        return sum > 1e-6f ? 1f / sum : 0f;
    }

    public static float WaveWeight(float footprint, float wavelength)
    {
        float ratio = Mathf.Max(0f, footprint) / Mathf.Max(1e-4f, wavelength);
        return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FilterStart, FilterEnd, ratio));
    }

    // Normal of the height field (pointing up into the air); strength scales the slopes.
    public static Vector3 Normal(Vector2 slope, float strength) =>
        new Vector3(-slope.x * strength, 1f, -slope.y * strength).normalized;

    // sin² of the angle in air for a ray leaving the water at cosine `cosIncidence` to the normal.
    // At 1 or above the ray is totally reflected.
    public static float SinSquaredInAir(float cosIncidence)
    {
        float c = Mathf.Clamp01(cosIncidence);
        return WaterRefractiveIndex * WaterRefractiveIndex * (1f - c * c);
    }

    public static bool IsTotallyReflected(float cosIncidence) => SinSquaredInAir(cosIncidence) >= 1f;

    // Share of the light that is reflected back down. Schlick on the air-side angle reaches 1 exactly at the
    // critical angle; `softness` (in sin²) widens that edge so the window frays smoothly instead of aliasing.
    public static float Reflectance(float cosIncidence, float softness)
    {
        if (cosIncidence <= 0f) return 1f;
        float s = SinSquaredInAir(cosIncidence);
        float cosAir = Mathf.Sqrt(Mathf.Max(0f, 1f - s));
        float schlick = NormalReflectance + (1f - NormalReflectance) * Mathf.Pow(1f - cosAir, 5f);
        float edge = softness > 0f ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f - softness, 1f, s)) : (s >= 1f ? 1f : 0f);
        return Mathf.Lerp(schlick, 1f, edge);
    }

    // Direction in air of a ray leaving the water along `direction` through a surface with `normal` (up).
    // Returns false under total internal reflection.
    public static bool TryRefractToAir(Vector3 direction, Vector3 normal, out Vector3 refracted)
    {
        float cosIncidence = Vector3.Dot(direction, normal);
        float s = SinSquaredInAir(cosIncidence);
        if (cosIncidence <= 0f || s >= 1f)
        {
            refracted = Vector3.zero;
            return false;
        }
        refracted = (WaterRefractiveIndex * direction
                     + (Mathf.Sqrt(1f - s) - WaterRefractiveIndex * cosIncidence) * normal).normalized;
        return true;
    }

    public static Vector3 Reflect(Vector3 direction, Vector3 normal) => Vector3.Reflect(direction, normal);

    // How much of the surface survives the water between it and the eye: 1 at the surface, 10 % after
    // `visibleDepth` metres of path, falling off smoothly (Gaussian) so it stays clear close up.
    public static float Visibility(float pathLength, float visibleDepth)
    {
        float x = Mathf.Max(0f, pathLength) / Mathf.Max(0.1f, visibleDepth);
        return Mathf.Exp(Mathf.Log(VisibilityAtVisibleDepth) * x * x);
    }

    // Surface size of one pixel at `distance`, stretched along the plane at grazing angles.
    public static float Footprint(float distance, float pixelAngle, float upward) =>
        distance * pixelAngle / Mathf.Max(upward, 0.05f);

    // Cameras stay below the surface (and NaN = no water configured, unchanged).
    public static Vector3 KeepBelowSurface(Vector3 position, float surfaceHeight, float margin = CameraSurfaceMargin)
    {
        if (float.IsNaN(surfaceHeight)) return position;
        float ceiling = surfaceHeight - margin;
        if (position.y > ceiling) position.y = ceiling;
        return position;
    }
}
