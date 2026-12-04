using UnityEngine;

public enum DecorRotateAxis
{
    // Around world up (the ground normal when aligned to the slope); + = clockwise seen from above (E).
    Yaw,
    // Around the camera's horizontal right axis; + = the top tips away from the camera (R).
    Pitch,
    // Around the camera's horizontal forward axis; + = the top tips to the right as seen from the camera (C).
    Roll
}

// Turning a decor in the build mode: always around fixed axes the player can see, never around the decor's own
// ones — new rotation = AngleAxis(Δ, axis) * old rotation. So every key does the same on screen however the
// decor is already turned. The rotation is just a quaternion; no yaw / lean state.
public static class DecorBuildRotation
{
    public const float DegreesPerSecond = 90f;
    public const float SnapDegrees = 15f;

    // Held: continuous; fine (Shift): one snap step per press.
    public static float Degrees(float held, int pressed, bool fine, float deltaTime) =>
        fine ? pressed * SnapDegrees : held * DegreesPerSecond * deltaTime;

    public static Vector3 Axis(DecorRotateAxis axis, Vector3 cameraForward, Vector3 groundNormal, bool alignToGround)
    {
        Vector3 forward = FlatForward(cameraForward);
        switch (axis)
        {
            case DecorRotateAxis.Pitch:
                return Vector3.Cross(Vector3.up, forward);
            case DecorRotateAxis.Roll:
                // A positive turn around +forward moves the top to the left (Unity is left-handed).
                return -forward;
            default:
                return alignToGround && groundNormal.sqrMagnitude > 1e-6f ? groundNormal.normalized : Vector3.up;
        }
    }

    public static Quaternion Apply(Quaternion current, DecorRotateAxis axis, float degrees, Vector3 cameraForward,
        Vector3 groundNormal, bool alignToGround)
    {
        if (Mathf.Abs(degrees) < 1e-6f) return current;
        return Normalize(Quaternion.AngleAxis(degrees, Axis(axis, cameraForward, groundNormal, alignToGround)) * current);
    }

    // Upright (on the slope when aligned), the decor's front turned towards the camera.
    public static Quaternion Reset(Vector3 cameraForward, Vector3 groundNormal, bool alignToGround) =>
        Ground(groundNormal, alignToGround) * Quaternion.LookRotation(-FlatForward(cameraForward), Vector3.up);

    // The slope frame: the decor's rotation is kept relative to it, so it follows the ground while being moved.
    public static Quaternion Ground(Vector3 groundNormal, bool alignToGround) =>
        alignToGround && groundNormal.sqrMagnitude > 1e-6f
            ? Quaternion.FromToRotation(Vector3.up, groundNormal.normalized)
            : Quaternion.identity;

    public static Quaternion ToWorld(Quaternion local, Vector3 groundNormal, bool alignToGround) =>
        Normalize(Ground(groundNormal, alignToGround) * local);

    public static Quaternion ToLocal(Quaternion world, Vector3 groundNormal, bool alignToGround) =>
        Normalize(Quaternion.Inverse(Ground(groundNormal, alignToGround)) * world);

    public static Vector3 FlatForward(Vector3 forward)
    {
        var flat = new Vector3(forward.x, 0f, forward.z);
        return flat.sqrMagnitude > 1e-8f ? flat.normalized : Vector3.forward;
    }

    private static Quaternion Normalize(Quaternion q)
    {
        float length = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
        return length < 1e-8f ? Quaternion.identity : new Quaternion(q.x / length, q.y / length, q.z / length, q.w / length);
    }
}

// Where the decor (or the edit focus) goes and how the build camera orbits it.
public static class DecorBuildMath
{
    public const float MaxDistanceFromPlayer = 60f;
    public const float MoveSpeed = 6f;
    public const float FineFactor = 0.2f;
    // Start point in front of the player: this far beyond the player's own radius.
    public const float StartDistance = 4f;

    public const float MinPitch = 5f;
    public const float MaxPitch = 80f;
    public const float StartPitch = 30f;
    public const float MinZoom = 0.4f;
    public const float MaxZoom = 2.5f;
    public const float ZoomStep = 0.12f;
    public const float FollowSharpness = 10f;
    public const float BlendSeconds = 0.45f;

    // input: x = sideways (A/D), y = forward (W/S), relative to the camera's yaw in degrees; result on the XZ
    // plane (y kept), never further than maxDistance from the player.
    public static Vector3 MoveTarget(Vector3 position, Vector2 input, float cameraYaw, float speed, bool fine,
        float deltaTime, Vector3 playerPosition, float maxDistance)
    {
        Vector2 clamped = Vector2.ClampMagnitude(input, 1f);
        float yaw = cameraYaw * Mathf.Deg2Rad;
        var forward = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
        var right = new Vector3(forward.z, 0f, -forward.x);
        float step = speed * (fine ? FineFactor : 1f) * deltaTime;
        Vector3 moved = position + (right * clamped.x + forward * clamped.y) * step;
        return ClampToPlayer(moved, playerPosition, maxDistance);
    }

    public static Vector3 ClampToPlayer(Vector3 position, Vector3 playerPosition, float maxDistance)
    {
        var offset = new Vector2(position.x - playerPosition.x, position.z - playerPosition.z);
        if (offset.sqrMagnitude <= maxDistance * maxDistance) return position;
        offset = offset.normalized * Mathf.Max(0f, maxDistance);
        return new Vector3(playerPosition.x + offset.x, position.y, playerPosition.z + offset.y);
    }

    public static bool AtLimit(Vector3 position, Vector3 playerPosition, float maxDistance)
    {
        var offset = new Vector2(position.x - playerPosition.x, position.z - playerPosition.z);
        return offset.magnitude >= maxDistance - 0.01f;
    }

    public static Vector3 StartPoint(Vector3 playerPosition, float playerYawDegrees, float playerRadius)
    {
        float yaw = playerYawDegrees * Mathf.Deg2Rad;
        var forward = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
        return playerPosition + forward * (Mathf.Max(0f, playerRadius) + StartDistance);
    }

    public static float ClampPitch(float pitch) => Mathf.Clamp(pitch, MinPitch, MaxPitch);

    public static float StepZoom(float zoom, float wheelSteps) =>
        Mathf.Clamp(zoom - wheelSteps * ZoomStep, MinZoom, MaxZoom);

    // Far enough to see a small coral and its surroundings, close enough for a big one.
    public static float OrbitDistance(float radius, float zoom) =>
        Mathf.Clamp(Mathf.Max(0.1f, radius) * 3f + 3f, 4f, 40f) * Mathf.Clamp(zoom, MinZoom, MaxZoom);

    public static Quaternion OrbitRotation(float yaw, float pitch) => Quaternion.Euler(ClampPitch(pitch), yaw, 0f);
}

public enum DecorBuildStatus
{
    Ok,
    // No terrain under the point, or above the water.
    Blocked,
    // Pushing against the distance limit around the player; still placeable at the limit.
    TooFar,
    NoStock
}

public static class DecorBuildPlacement
{
    // The first that applies; Blocked and NoStock forbid placing.
    public static DecorBuildStatus Status(bool hasGround, bool belowSurface, bool hasStock, bool pushingAgainstLimit)
    {
        if (!hasGround || !belowSurface) return DecorBuildStatus.Blocked;
        if (!hasStock) return DecorBuildStatus.NoStock;
        return pushingAgainstLimit ? DecorBuildStatus.TooFar : DecorBuildStatus.Ok;
    }

    public static bool CanPlace(DecorBuildStatus status) =>
        status == DecorBuildStatus.Ok || status == DecorBuildStatus.TooFar;
}
