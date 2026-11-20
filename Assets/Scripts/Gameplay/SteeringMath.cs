using UnityEngine;

// Pure steering and boid math shared by AnimalMovementBase and FlockManager; no scene access, so it is EditMode-testable.
public static class SteeringMath
{
    public static Vector3 ClampSpeed(Vector3 velocity, float minSpeed, float maxSpeed)
    {
        float speed = velocity.magnitude;
        if (speed < 1e-5f) return Vector3.forward * minSpeed;
        if (speed < minSpeed) return velocity * (minSpeed / speed);
        if (speed > maxSpeed) return velocity * (maxSpeed / speed);
        return velocity;
    }

    public static Vector3 Separation(int self, Vector3[] positions, int[] neighbours, int neighbourCount, float radius)
    {
        Vector3 push = Vector3.zero;
        Vector3 position = positions[self];
        float radiusSqr = radius * radius;
        for (int n = 0; n < neighbourCount; n++)
        {
            int other = neighbours[n];
            if (other == self) continue;
            Vector3 away = position - positions[other];
            float distSqr = away.sqrMagnitude;
            if (distSqr >= radiusSqr || distSqr < 1e-6f) continue;
            push += away / distSqr;
        }
        return push;
    }

    public static Vector3 Alignment(int self, Vector3[] velocities, int[] neighbours, int neighbourCount)
    {
        Vector3 sum = Vector3.zero;
        int count = 0;
        for (int n = 0; n < neighbourCount; n++)
        {
            int other = neighbours[n];
            if (other == self) continue;
            sum += velocities[other];
            count++;
        }
        return count == 0 ? Vector3.zero : sum / count - velocities[self];
    }

    public static Vector3 Cohesion(int self, Vector3[] positions, int[] neighbours, int neighbourCount)
    {
        Vector3 sum = Vector3.zero;
        int count = 0;
        for (int n = 0; n < neighbourCount; n++)
        {
            int other = neighbours[n];
            if (other == self) continue;
            sum += positions[other];
            count++;
        }
        return count == 0 ? Vector3.zero : sum / count - positions[self];
    }

    // Zero inside the soft zone, then grows linearly with the penetration past (halfExtents - margin) on each axis.
    public static Vector3 BoxBounds(Vector3 position, Vector3 center, Vector3 halfExtents, float margin)
    {
        Vector3 local = position - center;
        return new Vector3(
            AxisPush(local.x, halfExtents.x, margin),
            AxisPush(local.y, halfExtents.y, margin),
            AxisPush(local.z, halfExtents.z, margin));
    }

    public static Vector3 SphereBounds(Vector3 position, Vector3 center, float radius, float margin)
    {
        Vector3 toCenter = center - position;
        float distance = toCenter.magnitude;
        float inner = Mathf.Max(0f, radius - margin);
        if (distance <= inner || distance < 1e-5f) return Vector3.zero;
        return toCenter / distance * ((distance - inner) / Mathf.Max(margin, 1e-3f));
    }

    public static Vector3 Flee(Vector3 position, Vector3 threat, float radius)
    {
        Vector3 away = position - threat;
        float distance = away.magnitude;
        if (distance >= radius) return Vector3.zero;
        if (distance < 1e-4f) return Vector3.up;
        return away / distance * (1f - distance / radius);
    }

    // Upward push, 0 at the preferred clearance and 1 when touching the ground.
    public static float GroundClearance(float height, float groundHeight, float minClearance)
    {
        if (minClearance <= 0f) return height < groundHeight ? 1f : 0f;
        float clearance = height - groundHeight;
        return clearance >= minClearance ? 0f : Mathf.Clamp01(1f - clearance / minClearance);
    }

    public static Vector3 ClampPitch(Vector3 direction, float maxPitchDegrees)
    {
        Vector3 flat = new Vector3(direction.x, 0f, direction.z);
        float flatLength = flat.magnitude;
        if (direction.sqrMagnitude < 1e-8f) return Vector3.forward;
        if (flatLength < 1e-5f) flat = Vector3.forward;
        else flat /= flatLength;

        float pitch = Mathf.Atan2(direction.y, flatLength) * Mathf.Rad2Deg;
        float clamped = Mathf.Clamp(pitch, -maxPitchDegrees, maxPitchDegrees) * Mathf.Deg2Rad;
        return flat * Mathf.Cos(clamped) + Vector3.up * Mathf.Sin(clamped);
    }

    // Signed yaw change in degrees per second; positive = turning right (clockwise seen from above).
    public static float YawRate(Vector3 previousDirection, Vector3 currentDirection, float deltaTime)
    {
        if (deltaTime <= 0f) return 0f;
        Vector3 a = new Vector3(previousDirection.x, 0f, previousDirection.z);
        Vector3 b = new Vector3(currentDirection.x, 0f, currentDirection.z);
        if (a.sqrMagnitude < 1e-8f || b.sqrMagnitude < 1e-8f) return 0f;
        return Vector3.SignedAngle(a, b, Vector3.up) / deltaTime;
    }

    // Soft leash: 0 inside (radius - softZone), rising to 1 at the radius and beyond.
    public static float LeashStrength(Vector3 position, Vector3 home, float radius, float softZone)
    {
        Vector3 flat = position - home;
        flat.y = 0f;
        float distance = flat.magnitude;
        float inner = Mathf.Max(0f, radius - softZone);
        if (distance <= inner) return 0f;
        return Mathf.Clamp01((distance - inner) / Mathf.Max(softZone, 1e-3f));
    }

    // u, v in [0,1): uniform point on a horizontal disc around home.
    public static Vector3 PointInDisc(Vector3 home, float radius, float u, float v)
    {
        float angle = u * Mathf.PI * 2f;
        float distance = Mathf.Sqrt(v) * radius;
        return home + new Vector3(Mathf.Cos(angle) * distance, 0f, Mathf.Sin(angle) * distance);
    }

    // Wander noise in [-1,1] per axis; seed separates individuals.
    public static Vector3 PerlinWander(float time, float seed)
    {
        return new Vector3(
            Mathf.PerlinNoise(seed, time) * 2f - 1f,
            Mathf.PerlinNoise(seed + 31.7f, time) * 2f - 1f,
            Mathf.PerlinNoise(seed + 73.1f, time) * 2f - 1f);
    }

    // Jellyfish vertical speed over one pulse cycle: a short upward stroke (sine-shaped), then slow sinking.
    public static float JellyPulse(float phase01, float strokeFraction, float riseSpeed, float sinkSpeed)
    {
        float phase = phase01 - Mathf.Floor(phase01);
        float stroke = Mathf.Clamp(strokeFraction, 0.01f, 0.99f);
        if (phase < stroke) return Mathf.Sin(phase / stroke * Mathf.PI) * riseSpeed;
        return -sinkSpeed;
    }

    public static Vector3 FlatDirection(Vector3 vector, Vector3 fallback)
    {
        vector.y = 0f;
        return vector.sqrMagnitude < 1e-6f ? fallback : vector.normalized;
    }

    // Positive degrees turn clockwise seen from above (forward towards right), matching YawRate.
    public static Vector3 RotateYaw(Vector3 direction, float degrees)
    {
        float radians = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(radians);
        float sin = Mathf.Sin(radians);
        return new Vector3(direction.x * cos + direction.z * sin, direction.y, -direction.x * sin + direction.z * cos);
    }

    // Horizontal slerp without the native Vector3.Slerp, so steering stays runnable outside the engine.
    public static Vector3 SlerpFlat(Vector3 from, Vector3 to, float t)
    {
        Vector3 a = FlatDirection(from, Vector3.forward);
        Vector3 b = FlatDirection(to, a);
        return RotateYaw(a, Vector3.SignedAngle(a, b, Vector3.up) * Mathf.Clamp01(t));
    }

    // Way out of a box the point is inside, through the nearest vertical face; animals only steer horizontally.
    public static Vector3 BoxExitDirection(Vector3 point, Vector3 center, Vector3 extents)
    {
        Vector3 local = point - center;
        float gapX = extents.x - Mathf.Abs(local.x);
        float gapZ = extents.z - Mathf.Abs(local.z);
        if (gapX < gapZ) return new Vector3(local.x < 0f ? -1f : 1f, 0f, 0f);
        return new Vector3(0f, 0f, local.z < 0f ? -1f : 1f);
    }

    private static float AxisPush(float local, float halfExtent, float margin)
    {
        float inner = Mathf.Max(0f, halfExtent - margin);
        float softness = Mathf.Max(margin, 1e-3f);
        if (local > inner) return -(local - inner) / softness;
        if (local < -inner) return (-inner - local) / softness;
        return 0f;
    }
}
