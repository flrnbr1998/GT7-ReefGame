using System;
using UnityEngine;

// A decor coral placed in the reef. Handle is unique for this session (the scene object finds its record by it).
public sealed class DecorPlacement
{
    public int Handle { get; }
    public string Id { get; }
    public Vector3 Position { get; }
    public Quaternion Rotation { get; }
    public float Scale { get; }

    public DecorPlacement(int handle, string id, Vector3 position, Quaternion rotation, float scale)
    {
        Handle = handle;
        Id = id;
        Position = position;
        Rotation = rotation;
        Scale = scale;
    }

    public DecorSaveData ToSave() => new DecorSaveData { id = Id, position = Position, rotation = Rotation, scale = Scale };
}

// Size and ground contact of a decor coral being placed — one place for the limits and where the pivot goes.
// Turning lives in DecorBuildRotation.
public static class DecorPlacementMath
{
    public const float DefaultMinScale = 0.5f;
    public const float DefaultMaxScale = 10f;
    // Catalog entries made before the 10× limit carry this maximum; Setup Decor Corals raises it to DefaultMaxScale.
    public const float LegacyMaxScale = 2f;
    // Scale changes by this factor per second of holding + / − (0,5× → 10× in about 3,3 s).
    public const float ScaleFactorPerSecond = 2.5f;

    public const int GroundSamplesPerAxis = 5;
    // Sinks the decor by this share of its height, so no gap shows under it.
    public const float SinkFraction = 0.05f;
    // On a slope the decor also sinks by this share of the height difference under it: the downhill side would
    // otherwise hang in the water by the whole difference.
    public const float SlopeSinkShare = 0.5f;
    // Never sinks deeper than this share of its height.
    public const float MaxSinkFraction = 0.35f;

    public static float ClampScale(float scale, float min, float max)
    {
        float low = Mathf.Max(0.05f, Mathf.Min(min, max));
        float high = Mathf.Max(low, Mathf.Max(min, max));
        return Mathf.Clamp(scale, low, high);
    }

    // axis −1…+1 held for deltaTime: multiplicative, so 0,5× → 1× takes as long as 1× → 2×.
    public static float StepScale(float scale, float axis, float deltaTime, float min, float max) =>
        ClampScale(scale * Mathf.Pow(ScaleFactorPerSecond, axis * deltaTime), min, max);

    // ── Ground contact ────────────────────────────────────────────────────────

    // Pivot height for a decor whose local mesh bounds (root space, unscaled) are turned by rotation and scaled by
    // scale, standing at (x, z): the bottom face of the bounds is sampled as a grid, each sample over the ground
    // under it; the sample that needs the highest pivot touches the ground, then the decor sinks in by
    // sinkFraction × height plus slopeSinkShare × the ground's height difference under its samples (capped at
    // MaxSinkFraction × height). Independent of where the pivot sits inside the model.
    public static float GroundedPivotHeight(float x, float z, Bounds localBounds, Quaternion rotation, Vector3 scale,
        Func<float, float, float> groundHeight, int samplesPerAxis = GroundSamplesPerAxis,
        float sinkFraction = SinkFraction, float slopeSinkShare = SlopeSinkShare)
    {
        int n = Mathf.Max(2, samplesPerAxis);
        Vector3 min = localBounds.min, max = localBounds.max;
        float highest = float.NegativeInfinity;
        float groundMax = float.NegativeInfinity;
        float groundMin = float.PositiveInfinity;
        for (int ix = 0; ix < n; ix++)
        for (int iz = 0; iz < n; iz++)
        {
            var local = new Vector3(Mathf.Lerp(min.x, max.x, ix / (n - 1f)), min.y, Mathf.Lerp(min.z, max.z, iz / (n - 1f)));
            Vector3 offset = rotation * Vector3.Scale(scale, local);
            float ground = groundHeight(x + offset.x, z + offset.z);
            highest = Mathf.Max(highest, ground - offset.y);
            groundMax = Mathf.Max(groundMax, ground);
            groundMin = Mathf.Min(groundMin, ground);
        }

        // Only the ground's unevenness counts for the slope share: a leaned decor on flat ground rests on its edge.
        float height = Mathf.Abs(localBounds.size.y * scale.y);
        float sink = Mathf.Max(0f, sinkFraction) * height + Mathf.Clamp01(slopeSinkShare) * (groundMax - groundMin);
        return highest - Mathf.Min(sink, MaxSinkFraction * height);
    }

    public static Vector3 GroundedPosition(Vector3 point, Bounds localBounds, Quaternion rotation, Vector3 scale,
        Func<float, float, float> groundHeight) =>
        new Vector3(point.x, GroundedPivotHeight(point.x, point.z, localBounds, rotation, scale, groundHeight), point.z);
}
