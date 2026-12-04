using System;
using UnityEngine;

// Where the next piece of trash spawns: anywhere on the reef, never in front of the player.
// With zones, points are drawn uniformly over the area and kept only inside a zone, so every zone gets trash
// in proportion to its area (times the littered bias) and concave zones need no special case.
public sealed class TrashSpawnPlacement
{
    // spawnPoint, floor height below it → false when something other than the floor would catch the trash.
    public delegate bool DropProbe(Vector3 spawnPoint, float groundHeight);

    private readonly TrashSpawnPlacementSettings _settings;
    private readonly IReefZoneService _zones;
    private readonly Func<float, float, float> _groundHeight;
    private readonly Func<float> _random01;
    private readonly DropProbe _isClearDrop;

    // area: XZ extent of the terrain (x = world X, y = world Z). groundHeight: (x, z) → floor height.
    // zones and isClearDrop are optional; without zones the whole area (minus the edge margin) is used.
    public TrashSpawnPlacement(TrashSpawnPlacementSettings settings, Rect area, IReefZoneService zones,
        Func<float, float, float> groundHeight, Func<float> random01, DropProbe isClearDrop = null)
    {
        _settings = settings;
        _zones = zones;
        _groundHeight = groundHeight ?? throw new ArgumentNullException(nameof(groundHeight));
        _random01 = random01 ?? throw new ArgumentNullException(nameof(random01));
        _isClearDrop = isClearDrop;
        Area = Inset(area, Mathf.Clamp(settings.edgeMarginFraction, 0f, 0.45f));
    }

    // The sampled rectangle, edge margin already removed.
    public Rect Area { get; }
    public bool UsesZones => _zones != null && _zones.HasZones;

    // Best effort: when no point satisfies every rule within maxAttempts, the valid point farthest from the
    // player wins, and without any valid point a plain point in the area — a spawn is never skipped.
    public Vector3 FindPosition(Vector3? playerPosition)
    {
        bool useZones = UsesZones;
        float bias = Mathf.Max(0f, _settings.litteredZoneBias);
        float minDistanceSqr = _settings.minPlayerDistance * _settings.minPlayerDistance;
        int attempts = Mathf.Max(1, _settings.maxAttempts);

        Vector3 best = default;
        float bestDistanceSqr = -1f;
        Vector3 anyPoint = default;

        for (int i = 0; i < attempts; i++)
        {
            Vector3 point = SamplePoint(out float ground);
            if (i == 0) anyPoint = point;

            if (useZones)
            {
                if (!_zones.TryGetZoneAt(point, out IReefZone zone)) continue;
                float weight = 1f + bias * (1f - Mathf.Clamp01(zone.Cleanliness));
                if (_random01() * (1f + bias) > weight) continue;
            }
            if (_isClearDrop != null && !_isClearDrop(point, ground)) continue;

            float distanceSqr = playerPosition.HasValue ? DistanceSqrXZ(point, playerPosition.Value) : float.PositiveInfinity;
            if (distanceSqr >= minDistanceSqr) return point;
            if (distanceSqr > bestDistanceSqr)
            {
                bestDistanceSqr = distanceSqr;
                best = point;
            }
        }
        return bestDistanceSqr >= 0f ? best : anyPoint;
    }

    // A point within radius of center (the current carrying trash to a grown coral): no zone rule, same height,
    // drop probe and player distance (best effort) as FindPosition; kept inside the area.
    public Vector3 FindPositionNear(Vector3 center, float radius, Vector3? playerPosition)
    {
        float minDistanceSqr = _settings.minPlayerDistance * _settings.minPlayerDistance;
        int attempts = Mathf.Max(1, _settings.maxAttempts);
        Vector3 best = default;
        float bestDistanceSqr = -1f;
        Vector3 anyPoint = default;

        for (int i = 0; i < attempts; i++)
        {
            float angle = _random01() * Mathf.PI * 2f;
            float distance = Mathf.Sqrt(_random01()) * Mathf.Max(0f, radius);
            float x = Mathf.Clamp(center.x + Mathf.Cos(angle) * distance, Area.xMin, Area.xMax);
            float z = Mathf.Clamp(center.z + Mathf.Sin(angle) * distance, Area.yMin, Area.yMax);
            Vector3 point = PointAbove(x, z, out float ground);
            if (i == 0) anyPoint = point;
            if (_isClearDrop != null && !_isClearDrop(point, ground)) continue;

            float distanceSqr = playerPosition.HasValue ? DistanceSqrXZ(point, playerPosition.Value) : float.PositiveInfinity;
            if (distanceSqr >= minDistanceSqr) return point;
            if (distanceSqr > bestDistanceSqr)
            {
                bestDistanceSqr = distanceSqr;
                best = point;
            }
        }
        return bestDistanceSqr >= 0f ? best : anyPoint;
    }

    private Vector3 SamplePoint(out float ground)
    {
        float x = Area.xMin + _random01() * Area.width;
        float z = Area.yMin + _random01() * Area.height;
        return PointAbove(x, z, out ground);
    }

    private Vector3 PointAbove(float x, float z, out float ground)
    {
        ground = _groundHeight(x, z);
        float low = Mathf.Min(_settings.heightAboveGroundMin, _settings.heightAboveGroundMax);
        float high = Mathf.Max(_settings.heightAboveGroundMin, _settings.heightAboveGroundMax);
        return new Vector3(x, ground + Mathf.Lerp(low, high, _random01()), z);
    }

    private static float DistanceSqrXZ(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return dx * dx + dz * dz;
    }

    private static Rect Inset(Rect area, float fraction)
    {
        float dx = area.width * fraction;
        float dz = area.height * fraction;
        return new Rect(area.xMin + dx, area.yMin + dz, area.width - 2f * dx, area.height - 2f * dz);
    }
}
