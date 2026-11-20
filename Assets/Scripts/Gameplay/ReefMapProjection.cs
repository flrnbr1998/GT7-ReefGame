using UnityEngine;

// The single world → map conversion. Map space is normalized (0..1) over the terrain footprint,
// x = world X (east), y = world Z (north) — the same orientation the baked map texture uses.
public readonly struct ReefMapProjection
{
    private readonly Vector2 _origin;
    private readonly Vector2 _size;

    public ReefMapProjection(Vector3 terrainPosition, Vector3 terrainSize)
    {
        _origin = new Vector2(terrainPosition.x, terrainPosition.z);
        _size = new Vector2(Mathf.Max(terrainSize.x, 0.0001f), Mathf.Max(terrainSize.z, 0.0001f));
    }

    public static ReefMapProjection FromTerrain(Terrain terrain) =>
        terrain != null && terrain.terrainData != null
            ? new ReefMapProjection(terrain.transform.position, terrain.terrainData.size)
            : new ReefMapProjection(Vector3.zero, new Vector3(100f, 0f, 100f));

    public float Aspect => _size.x / _size.y;

    public Vector2 WorldToMap(Vector3 world) => new Vector2(
        Mathf.Clamp01((world.x - _origin.x) / _size.x),
        Mathf.Clamp01((world.z - _origin.y) / _size.y));

    public Vector3 MapToWorld(Vector2 map, float height = 0f) =>
        new Vector3(_origin.x + map.x * _size.x, height, _origin.y + map.y * _size.y);

    // World yaw (0 = north/+Z, clockwise) → UI rotation (counter-clockwise around the screen normal).
    public static float HeadingToMapRotation(float worldYaw) => -worldYaw;
}
