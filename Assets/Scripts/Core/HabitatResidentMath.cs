using UnityEngine;

// Rules for the residents of a habitat (HabitatResidentDirector): deterministic group dice, the space they stay in
// (home disc + height band), targets per movement style, move-in start and move-out target, the squid glow and the
// distance LOD. No scene access and no native-only Unity calls, so it runs in EditMode tests.
public static class HabitatResidentMath
{
    // Beyond this camera distance a group is neither simulated nor drawn (habitat state keeps running in the service).
    public const float LodDistance = 70f;
    public const float LodHysteresis = 5f;
    public const float LodCheckInterval = 0.3f;
    // Player farther from the habitat than this: residents appear in place instead of swimming in.
    public const float AppearInPlaceDistance = 60f;
    public const float MoveInDistanceMin = 20f;
    public const float MoveInDistanceMax = 30f;
    // Spread of the move-in start points around the direction away from the player.
    public const float MoveInSpreadDegrees = 40f;
    public const float MoveOutDistance = 25f;
    public const float FadeInSeconds = 1f;
    public const float LeaveSeconds = 3f;
    // Residents keep this far below the water surface.
    public const float SurfaceMargin = 1f;
    // Family: share of homeRadius the parents keep to between excursions.
    public const float FamilyHomeShare = 0.35f;
    public const float GlideRadiusShare = 0.7f;
    public const float PatrolEdgeShare = 0.85f;
    public const float FleeRadius = 4f;
    // Glow: lowest share of the pulse, period, and how much brighter in fully murky water.
    public const float GlowMinShare = 0.35f;
    public const float GlowPeriod = 3f;
    public const float GlowMurkyBoost = 1.6f;

    // Same garden, same dice — also after loading (the habitat id is not stable across saves, the anchor pose is).
    public static int Seed(HabitatSpecies species, Vector3 anchorPosition)
    {
        unchecked
        {
            int x = Mathf.RoundToInt(anchorPosition.x * 2f);
            int z = Mathf.RoundToInt(anchorPosition.z * 2f);
            int hash = (int)2166136261u;
            hash = (hash ^ (int)species) * 16777619;
            hash = (hash ^ x) * 16777619;
            hash = (hash ^ z) * 16777619;
            return hash;
        }
    }

    // Deterministic value in [0, 1) for one resident (index) and one purpose (salt).
    public static float Random01(int seed, int index, int salt)
    {
        unchecked
        {
            uint h = (uint)seed * 2654435761u;
            h ^= (uint)(index + 1) * 2246822519u;
            h ^= (uint)(salt + 1) * 3266489917u;
            h ^= h >> 15;
            h *= 2246822519u;
            h ^= h >> 13;
            h *= 3266489917u;
            h ^= h >> 16;
            return (h & 0xFFFFFFu) / 16777216f;
        }
    }

    // In [min, max], never above cap (Habitat.Residents, what the residents limit counted) when cap > 0.
    public static int GroupSize(int seed, int min, int max, int cap)
    {
        int low = Mathf.Max(1, min);
        int high = Mathf.Max(low, max);
        int size = low + Mathf.Min(high - low, (int)(Random01(seed, 0, 1) * (high - low + 1)));
        return cap > 0 ? Mathf.Min(size, cap) : size;
    }

    public static bool UseAlternate(int seed, int index, float chance) =>
        chance > 0f && Random01(seed, index, 2) < Mathf.Clamp01(chance);

    public static float SizeFactor(int seed, int index, float variance) =>
        1f + (Random01(seed, index, 3) * 2f - 1f) * Mathf.Clamp(variance, 0f, 0.9f);

    // Swimming band: minAbove..maxAbove over the ground, below surface − margin (NaN = no surface). Too shallow water:
    // the surface wins, the band collapses below it.
    public static void HeightBand(float ground, float surface, float minAbove, float maxAbove, float margin,
                                  out float low, out float high)
    {
        float min = Mathf.Max(0f, Mathf.Min(minAbove, maxAbove));
        float max = Mathf.Max(minAbove, maxAbove);
        low = ground + min;
        high = ground + max;
        if (float.IsNaN(surface)) return;
        float ceiling = surface - Mathf.Max(0f, margin);
        high = Mathf.Min(high, ceiling);
        low = Mathf.Min(low, high);
    }

    public static float BandHeight(float low, float high, float t) => Mathf.Lerp(low, high, Mathf.Clamp01(t));

    // Horizontal clamp onto the home disc; the height is left to the band.
    public static Vector3 ClampToHome(Vector3 position, Vector3 center, float radius)
    {
        float dx = position.x - center.x;
        float dz = position.z - center.z;
        float distance = Mathf.Sqrt(dx * dx + dz * dz);
        float r = Mathf.Max(0f, radius);
        if (distance <= r || distance < 1e-6f) return position;
        float k = r / distance;
        return new Vector3(center.x + dx * k, position.y, center.z + dz * k);
    }

    public static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    // u, v in [0, 1): uniform point on the horizontal disc, y = center.y.
    public static Vector3 PointInHome(Vector3 center, float radius, float u, float v)
    {
        float angle = u * Mathf.PI * 2f;
        float distance = Mathf.Sqrt(Mathf.Clamp01(v)) * Mathf.Max(0f, radius);
        return new Vector3(center.x + Mathf.Cos(angle) * distance, center.y, center.z + Mathf.Sin(angle) * distance);
    }

    // Parents stay close to the host decor; an excursion may use the whole home radius.
    public static Vector3 FamilyTarget(Vector3 anchor, float homeRadius, bool excursion, float u, float v) =>
        PointInHome(anchor, excursion ? homeRadius : homeRadius * FamilyHomeShare, u, v);

    // Point on the glide circle (horizontal, y = center.y) at angle (radians, counter-clockwise seen from above).
    public static Vector3 GlidePoint(Vector3 center, float homeRadius, float angle)
    {
        float r = Mathf.Max(0f, homeRadius) * GlideRadiusShare;
        return new Vector3(center.x + Mathf.Cos(angle) * r, center.y, center.z + Mathf.Sin(angle) * r);
    }

    // Angular speed (rad/s) to fly the glide circle at speed.
    public static float GlideAngularSpeed(float speed, float homeRadius) =>
        speed / Mathf.Max(0.5f, homeRadius * GlideRadiusShare);

    // Roll in degrees from the yaw rate (deg/s, positive = turning right): leans into the turn.
    public static float GlideBank(float yawRateDegrees, float maxBankDegrees, float degreesPerYawRate = 0.6f)
    {
        float max = Mathf.Abs(maxBankDegrees);
        return Mathf.Clamp(-yawRateDegrees * degreesPerYawRate, -max, max);
    }

    // Patrol along the edge; the animals of one group are spread evenly over the circle (two = opposite sides).
    public static float PatrolAngle(float time, float speed, float homeRadius, int index, int count)
    {
        float edge = Mathf.Max(0.5f, homeRadius * PatrolEdgeShare);
        return index * Mathf.PI * 2f / Mathf.Max(1, count) + time * speed / edge;
    }

    public static Vector3 PatrolPoint(Vector3 center, float homeRadius, float angle)
    {
        float r = Mathf.Max(0f, homeRadius) * PatrolEdgeShare;
        return new Vector3(center.x + Mathf.Cos(angle) * r, center.y, center.z + Mathf.Sin(angle) * r);
    }

    public static bool AppearsInPlace(bool restored, bool hasPlayer, Vector3 center, Vector3 player) =>
        restored || !hasPlayer || HorizontalDistance(center, player) > AppearInPlaceDistance;

    // Outside the home disc on the side away from the player (y = center.y; the caller lifts it over the ground).
    public static Vector3 MoveInStart(Vector3 center, float homeRadius, Vector3 player, int index, int count, float u)
    {
        Vector3 away = new Vector3(center.x - player.x, 0f, center.z - player.z);
        Vector3 direction = away.sqrMagnitude < 1e-4f ? Vector3.forward : away.normalized;
        float spread = count > 1 ? (index / (float)(count - 1) - 0.5f) * MoveInSpreadDegrees : 0f;
        direction = RotateYaw(direction, spread);
        float distance = Mathf.Max(0f, homeRadius) + Mathf.Lerp(MoveInDistanceMin, MoveInDistanceMax, Mathf.Clamp01(u));
        return center + direction * distance;
    }

    // Straight out of the habitat, away from its centre.
    public static Vector3 MoveOutTarget(Vector3 position, Vector3 center, float distance)
    {
        Vector3 outward = new Vector3(position.x - center.x, 0f, position.z - center.z);
        Vector3 direction = outward.sqrMagnitude < 1e-4f ? Vector3.forward : outward.normalized;
        return position + direction * Mathf.Max(0f, distance);
    }

    // Smooth seek: towards target at maxSpeed, slowing inside arriveDistance (0 = never slows), the velocity eases in
    // with responsiveness (1/s) instead of snapping, so turns stay soft.
    public static Vector3 Seek(Vector3 velocity, Vector3 position, Vector3 target, float maxSpeed, float arriveDistance,
                               float responsiveness, float deltaTime)
    {
        Vector3 to = target - position;
        float distance = to.magnitude;
        float speed = arriveDistance > 0f ? maxSpeed * Mathf.Clamp01(distance / arriveDistance) : maxSpeed;
        Vector3 desired = distance > 1e-4f ? to / distance * speed : Vector3.zero;
        float t = 1f - Mathf.Exp(-Mathf.Max(0f, responsiveness) * Mathf.Max(0f, deltaTime));
        return Vector3.Lerp(velocity, desired, t);
    }

    // Emission multiplier of a glowing resident: pulse between GlowMinShare and 1 (phase per resident), brighter in
    // murky water (clarity 0 = murky, 1 = clear, UnderwaterCameraEffect.Clarity).
    public static float GlowIntensity(float time, float phase01, float glowIntensity, float clarity)
    {
        if (glowIntensity <= 0f) return 0f;
        float wave = 0.5f + 0.5f * Mathf.Sin((time / GlowPeriod + phase01) * Mathf.PI * 2f);
        float pulse = Mathf.Lerp(GlowMinShare, 1f, wave * wave);
        return glowIntensity * pulse * Mathf.Lerp(GlowMurkyBoost, 1f, Mathf.Clamp01(clarity));
    }

    // Simulated + drawn, with the same hysteresis as the trash locator (only its far border is used).
    public static bool IsSimulated(float cameraDistance, bool current) =>
        TrashLocatorMath.Lod(cameraDistance, current ? TrashLocatorLod.Mid : TrashLocatorLod.Off,
            0f, LodDistance, LodHysteresis) != TrashLocatorLod.Off;

    // Playback speed of the swim clip, proportional to the swimming speed.
    public static float AnimationSpeed(float speed, float swimSpeed) =>
        Mathf.Clamp(speed / Mathf.Max(0.01f, swimSpeed), 0.4f, 2.5f);

    // Procedural tail wag (yaw of the body in degrees) for models without a swim clip.
    public static float WagYaw(float time, float phase01, float speed, float swimSpeed, float amplitudeDegrees = 12f)
    {
        float effort = Mathf.Clamp01(speed / Mathf.Max(0.01f, swimSpeed));
        float frequency = 1f + 2f * effort;
        return Mathf.Sin((time * frequency + phase01) * Mathf.PI * 2f) * amplitudeDegrees * (0.4f + 0.6f * effort);
    }

    // 0 → 1 with soft ends (move-in fade, move-out shrink).
    public static float FadeScale(float t)
    {
        float x = Mathf.Clamp01(t);
        return x * x * (3f - 2f * x);
    }

    // Positive degrees turn clockwise seen from above.
    public static Vector3 RotateYaw(Vector3 direction, float degrees)
    {
        float radians = degrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(radians);
        float sin = Mathf.Sin(radians);
        return new Vector3(direction.x * cos + direction.z * sin, direction.y, -direction.x * sin + direction.z * cos);
    }
}
