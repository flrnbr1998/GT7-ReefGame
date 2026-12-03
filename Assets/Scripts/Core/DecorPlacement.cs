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

// Size, turn and tilt of a decor coral being placed — one place for the limits and the orientation.
public static class DecorPlacementMath
{
    public const float MaxTilt = 35f;
    public const float RotateDegreesPerSecond = 90f;
    public const float TiltDegreesPerSecond = 40f;
    // Scale changes by this factor per second of holding + / −.
    public const float ScaleFactorPerSecond = 1.6f;

    public static float ClampScale(float scale, float min, float max)
    {
        float low = Mathf.Max(0.05f, Mathf.Min(min, max));
        float high = Mathf.Max(low, Mathf.Max(min, max));
        return Mathf.Clamp(scale, low, high);
    }

    public static float ClampTilt(float tilt) => Mathf.Clamp(tilt, -MaxTilt, MaxTilt);

    // axis −1…+1 held for deltaTime: multiplicative, so 0,5× → 1× takes as long as 1× → 2×.
    public static float StepScale(float scale, float axis, float deltaTime, float min, float max) =>
        ClampScale(scale * Mathf.Pow(ScaleFactorPerSecond, axis * deltaTime), min, max);

    public static float WrapYaw(float yaw) => Mathf.Repeat(yaw, 360f);

    // Yaw around the up axis (the ground normal when aligned), then the tilt around the decor's own right axis.
    public static Quaternion Orientation(float yawDegrees, float tiltDegrees, Vector3 groundNormal, bool alignToGround)
    {
        Quaternion ground = alignToGround && groundNormal.sqrMagnitude > 1e-6f
            ? Quaternion.FromToRotation(Vector3.up, groundNormal.normalized)
            : Quaternion.identity;
        return ground * Quaternion.Euler(0f, yawDegrees, 0f) * Quaternion.Euler(ClampTilt(tiltDegrees), 0f, 0f);
    }
}
