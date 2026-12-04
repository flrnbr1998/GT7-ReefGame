using UnityEngine;

public enum TrashLocatorLod { Off, Near, Mid }

// Rules of the trash locator effect (TrashLocatorEffect): distance level with hysteresis, scale from the trash
// bounds, emission/brightness per level and water clarity, and the procedural soft dot texture.
public static class TrashLocatorMath
{
    public static TrashLocatorLod Lod(float distance, TrashLocatorLod current, TrashLocatorSettings settings) =>
        Lod(distance, current, settings.nearDistance, settings.farDistance, settings.distanceHysteresis);

    // Shared with the coral harvest glow (CoralHarvestGlow.Lod).
    public static TrashLocatorLod Lod(float distance, TrashLocatorLod current, float nearDistance, float farDistance,
                                      float hysteresis)
    {
        float near = Mathf.Max(0f, nearDistance);
        float far = Mathf.Max(near, farDistance);
        float h = Mathf.Max(0f, hysteresis);

        // Borders move away from the current level, so it is only left once clearly past them.
        float nearBorder = current == TrashLocatorLod.Near ? near + h
                         : current == TrashLocatorLod.Mid ? Mathf.Max(0f, near - h)
                         : near;
        float farBorder = current == TrashLocatorLod.Off ? Mathf.Max(nearBorder, far - h)
                        : current == TrashLocatorLod.Mid ? far + h
                        : far;

        if (distance < nearBorder) return TrashLocatorLod.Near;
        if (distance <= farBorder) return TrashLocatorLod.Mid;
        return TrashLocatorLod.Off;
    }

    // (largest side of the visible mesh bounds / reference size) ^ exponent, clamped. Sublinear with a floor:
    // small trash is the hardest to find, so it never gets a smaller effect than a reference-sized piece, and big
    // trash (tables, barriers) is easy to see anyway and only grows moderately.
    public static float SizeScale(Vector3 boundsSize, TrashLocatorSettings settings)
    {
        float largest = Mathf.Max(0f, Mathf.Max(boundsSize.x, Mathf.Max(boundsSize.y, boundsSize.z)));
        float reference = settings.referenceSize > 0f ? settings.referenceSize : 1f;
        float exponent = settings.sizeExponent > 0f ? settings.sizeExponent : 1f;
        float min = Mathf.Max(0f, settings.minSizeScale);
        float max = Mathf.Max(min, settings.maxSizeScale);
        return Mathf.Clamp(Mathf.Pow(largest / reference, exponent), min, max);
    }

    public static float SizeMultiplier(TrashLocatorLod lod, TrashLocatorSettings settings) =>
        lod == TrashLocatorLod.Mid ? settings.midSizeBoost : 1f;

    // On-screen height in pixels of an object of worldSize at distance (pinhole camera, vertical FOV in degrees).
    public static float ScreenPixels(float worldSize, float distance, float verticalFovDegrees, float screenHeight)
    {
        float viewHeight = 2f * Mathf.Max(1e-4f, distance) * Mathf.Tan(verticalFovDegrees * 0.5f * Mathf.Deg2Rad);
        return worldSize / viewHeight * screenHeight;
    }

    public static float Emission(TrashLocatorLod lod, TrashLocatorSettings settings) => lod switch
    {
        TrashLocatorLod.Near => settings.nearEmission,
        TrashLocatorLod.Mid => settings.midEmission,
        _ => 0f,
    };

    // clarity 0 = murky (UnderwaterConfig), 1 = clear.
    public static float Intensity(TrashLocatorLod lod, float clarity, TrashLocatorSettings settings)
    {
        float level = lod switch
        {
            TrashLocatorLod.Near => settings.nearIntensity,
            TrashLocatorLod.Mid => settings.midIntensity,
            _ => 0f,
        };
        return level * Mathf.Lerp(settings.murkyBrightness, 1f, Mathf.Clamp01(clarity));
    }

    public static Vector3 EmitterPosition(Bounds bounds, TrashLocatorSettings settings) =>
        new Vector3(bounds.center.x, bounds.max.y + settings.topOffset, bounds.center.z);

    public static Vector3 GroundPosition(Bounds bounds) =>
        new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);

    // Alpha of a soft round dot, u/v in [0,1]: 1 in the middle, smooth to 0 at the rim.
    public static float SoftDot(float u, float v)
    {
        float dx = u * 2f - 1f;
        float dy = v * 2f - 1f;
        float t = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
        return t * t * (3f - 2f * t);
    }
}
