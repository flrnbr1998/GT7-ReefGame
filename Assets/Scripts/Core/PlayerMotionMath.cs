using System;
using UnityEngine;

// The player's swimming as pure math: look, velocity, body tilt and the ground rule. Angles follow Unity's
// Euler convention (pitch > 0 = nose down; applied Z, then X, then Y), but rotations are computed by hand so the
// tests need no native Quaternion. Yaw is in radians (PlayerController._angle and the save's heading).
public static class PlayerMotionMath
{
    // ── Look ──────────────────────────────────────────────────────────────────

    // delta in degrees: x = right, y = up (already scaled and inverted by the input service).
    public static void ApplyLook(ref float yawRad, ref float pitchDeg, Vector2 delta, float maxPitch)
    {
        yawRad = WrapRadians(yawRad + delta.x * Mathf.Deg2Rad);
        pitchDeg = Mathf.Clamp(pitchDeg - delta.y, -maxPitch, maxPitch);
    }

    public static float WrapRadians(float angle) => Mathf.Repeat(angle + Mathf.PI, 2f * Mathf.PI) - Mathf.PI;

    public static Vector3 FlatForward(float yawRad) => new Vector3(Mathf.Sin(yawRad), 0f, Mathf.Cos(yawRad));

    public static Vector3 FlatRight(float yawRad) => new Vector3(Mathf.Cos(yawRad), 0f, -Mathf.Sin(yawRad));

    public static Vector3 LookDirection(float yawRad, float pitchDeg) =>
        Rotate(Vector3.forward, pitchDeg, yawRad * Mathf.Rad2Deg, 0f);

    // ── Velocity ──────────────────────────────────────────────────────────────

    // move: x = sideways (A/D), y = forward/back (W/S). Grounded animals move flat; swimmers follow the look pitch
    // and also rise or sink with the vertical axis (Space / Ctrl).
    public static Vector3 DesiredVelocity(Vector2 move, float verticalAxis, float yawRad, float pitchDeg, bool grounded,
        PlayerMotionSettings settings)
    {
        if (move.sqrMagnitude > 1f) move.Normalize();
        Vector3 forward = grounded ? FlatForward(yawRad) : LookDirection(yawRad, pitchDeg);
        float forwardAmount = move.y < 0f ? move.y * settings.backwardFactor : move.y;
        Vector3 velocity = (forward * forwardAmount + FlatRight(yawRad) * (move.x * settings.strafeFactor)) * settings.swimSpeed;
        if (!grounded) velocity.y += Mathf.Clamp(verticalAxis, -1f, 1f) * settings.verticalSpeed;
        return velocity;
    }

    // Critically damped like Mathf.SmoothDamp, per axis, never past the target.
    public static Vector3 SmoothVelocity(Vector3 current, Vector3 target, ref Vector3 change, PlayerMotionSettings settings, float deltaTime)
    {
        float smoothTime = target.sqrMagnitude < current.sqrMagnitude ? settings.decelerationTime : settings.accelerationTime;
        return new Vector3(
            SmoothDamp(current.x, target.x, ref change.x, smoothTime, deltaTime),
            SmoothDamp(current.y, target.y, ref change.y, smoothTime, deltaTime),
            SmoothDamp(current.z, target.z, ref change.z, smoothTime, deltaTime));
    }

    public static float SmoothDamp(float current, float target, ref float velocity, float smoothTime, float deltaTime)
    {
        if (deltaTime <= 0f) return current;
        smoothTime = Mathf.Max(0.0001f, smoothTime);
        float omega = 2f / smoothTime;
        float x = omega * deltaTime;
        float exp = 1f / (1f + x + 0.48f * x * x + 0.235f * x * x * x);
        float change = current - target;
        float temp = (velocity + omega * change) * deltaTime;
        velocity = (velocity - omega * temp) * exp;
        float output = target + (change + temp) * exp;
        if (target - current > 0f == output > target)
        {
            output = target;
            velocity = 0f;
        }
        return output;
    }

    public static float Approach(float current, float target, float sharpness, float deltaTime) =>
        Mathf.Lerp(current, target, 1f - Mathf.Exp(-sharpness * deltaTime));

    // ── Body tilt ─────────────────────────────────────────────────────────────

    public static float SwimBodyPitch(float lookPitch, PlayerMotionSettings settings) =>
        Mathf.Clamp(lookPitch * settings.bodyPitchFactor, -settings.maxBodyPitch, settings.maxBodyPitch);

    // Pitch and roll that lay a grounded animal onto the slope under it, limited to maxSlopeTilt.
    public static Vector2 SlopeTilt(Vector3 pivot, float yawRad, Bounds localBounds, Func<float, float, float> groundHeight,
        float maxTilt)
    {
        Vector3 forward = FlatForward(yawRad), right = FlatRight(yawRad);
        float halfLength = Mathf.Max(0.05f, localBounds.extents.z);
        float halfWidth = Mathf.Max(0.05f, localBounds.extents.x);
        Vector3 centre = pivot + forward * localBounds.center.z + right * localBounds.center.x;
        float front = Height(groundHeight, centre + forward * halfLength);
        float back = Height(groundHeight, centre - forward * halfLength);
        float rightHeight = Height(groundHeight, centre + right * halfWidth);
        float left = Height(groundHeight, centre - right * halfWidth);
        float pitch = -Mathf.Atan2(front - back, 2f * halfLength) * Mathf.Rad2Deg;
        float roll = Mathf.Atan2(rightHeight - left, 2f * halfWidth) * Mathf.Rad2Deg;
        return new Vector2(Mathf.Clamp(pitch, -maxTilt, maxTilt), Mathf.Clamp(roll, -maxTilt, maxTilt));
    }

    // ── Ground and ceiling ────────────────────────────────────────────────────

    // Lowest pivot height at which no sample of the model's underside (bounds bottom face, rotated with the body)
    // is closer than clearance to the ground under it. The pivot itself may sit anywhere inside the model.
    public static float MinPivotHeight(Vector3 pivot, Bounds localBounds, float pitchDeg, float yawDeg, float rollDeg,
        Func<float, float, float> groundHeight, float clearance, int samplesPerAxis)
    {
        int n = Mathf.Max(2, samplesPerAxis);
        Vector3 min = localBounds.min, max = localBounds.max;
        float best = float.NegativeInfinity;
        for (int ix = 0; ix < n; ix++)
        for (int iz = 0; iz < n; iz++)
        {
            var local = new Vector3(Mathf.Lerp(min.x, max.x, ix / (n - 1f)), min.y, Mathf.Lerp(min.z, max.z, iz / (n - 1f)));
            Vector3 offset = Rotate(local, pitchDeg, yawDeg, rollDeg);
            float ground = groundHeight(pivot.x + offset.x, pivot.z + offset.z);
            best = Mathf.Max(best, ground + clearance - offset.y);
        }
        return best;
    }

    // Highest point of the rotated model above the pivot.
    public static float TopOffset(Bounds localBounds, float pitchDeg, float yawDeg, float rollDeg)
    {
        Vector3 min = localBounds.min, max = localBounds.max;
        float top = float.NegativeInfinity;
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
            top = Mathf.Max(top, Rotate(corner, pitchDeg, yawDeg, rollDeg).y);
        }
        return top;
    }

    // Ceiling for the pivot: the model's top stays below the surface (minus margin) and, if set, within
    // maxHeightAboveGround of the ground. surfaceHeight = NaN when unknown → fallback ceiling above the ground.
    public static float MaxPivotHeight(float topOffset, float groundUnderPlayer, float surfaceHeight, PlayerMotionSettings settings)
    {
        float ceiling = float.IsNaN(surfaceHeight)
            ? groundUnderPlayer + settings.fallbackCeilingAboveGround
            : surfaceHeight - settings.surfaceMargin;
        if (settings.maxHeightAboveGround > 0f) ceiling = Mathf.Min(ceiling, groundUnderPlayer + settings.maxHeightAboveGround);
        return ceiling - topOffset;
    }

    // The ground rule wins when water is too shallow for the model: never in the ground, if need be out at the top.
    public static float ClampPivotHeight(float y, float minPivot, float maxPivot, bool grounded)
    {
        if (grounded) return minPivot;
        return Mathf.Max(minPivot, Mathf.Min(y, maxPivot));
    }

    // ── Rotation ──────────────────────────────────────────────────────────────

    // Same as Quaternion.Euler(pitch, yaw, roll) * v.
    public static Vector3 Rotate(Vector3 v, float pitchDeg, float yawDeg, float rollDeg)
    {
        float r = rollDeg * Mathf.Deg2Rad, p = pitchDeg * Mathf.Deg2Rad, y = yawDeg * Mathf.Deg2Rad;
        float cr = Mathf.Cos(r), sr = Mathf.Sin(r);
        var a = new Vector3(v.x * cr - v.y * sr, v.x * sr + v.y * cr, v.z);
        float cp = Mathf.Cos(p), sp = Mathf.Sin(p);
        var b = new Vector3(a.x, a.y * cp - a.z * sp, a.y * sp + a.z * cp);
        float cy = Mathf.Cos(y), sy = Mathf.Sin(y);
        return new Vector3(b.x * cy + b.z * sy, b.y, -b.x * sy + b.z * cy);
    }

    private static float Height(Func<float, float, float> groundHeight, Vector3 point) => groundHeight(point.x, point.z);
}
