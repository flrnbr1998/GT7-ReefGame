using System.Collections.Generic;
using UnityEngine;

// Shared by the procedural corals (WildCoral, BubbleCoral). Pure math, no scene access.
public static class ProceduralCoralMath
{
    // Only x/z: the same spot always grows the same coral, whatever height the terrain sample returns.
    public static int SeedFrom(Vector3 p)
    {
        unchecked
        {
            int hx = Mathf.RoundToInt(p.x * 10f);
            int hz = Mathf.RoundToInt(p.z * 10f);
            int h = hx * 73856093 ^ hz * 19349663;
            return h ^ (h >> 13);
        }
    }

    // Right-handed with u x v = dir.
    public static void PerpendicularBasis(Vector3 dir, out Vector3 u, out Vector3 v)
    {
        Vector3 helper = Mathf.Abs(dir.y) < 0.9f ? Vector3.up : Vector3.right;
        u = Cross(helper, dir);
        float m = Mathf.Sqrt(u.x * u.x + u.y * u.y + u.z * u.z);
        u = new Vector3(u.x / m, u.y / m, u.z / m);
        v = Cross(dir, u);
    }

    // The tube meshes have no UVs, so the tangent is only a stable frame for the shader's tangent-space output.
    public static void Tangents(IReadOnlyList<Vector3> normals, List<Vector4> result)
    {
        result.Clear();
        for (int i = 0; i < normals.Count; i++)
        {
            PerpendicularBasis(normals[i], out Vector3 u, out _);
            result.Add(new Vector4(u.x, u.y, u.z, 1f));
        }
    }

    public static Vector3 Cross(Vector3 a, Vector3 b) =>
        new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);

    // Rodrigues; same convention as Quaternion.AngleAxis (+X about +Y by +90 degrees ends at -Z).
    public static Vector3 RotateAround(Vector3 v, Vector3 axis, float degrees)
    {
        float m = Mathf.Sqrt(axis.x * axis.x + axis.y * axis.y + axis.z * axis.z);
        if (m < 1e-6f) return v;
        Vector3 k = new Vector3(axis.x / m, axis.y / m, axis.z / m);
        float rad = degrees * Mathf.Deg2Rad;
        float c = Mathf.Cos(rad);
        float s = Mathf.Sin(rad);
        float dot = k.x * v.x + k.y * v.y + k.z * v.z;
        Vector3 kxv = Cross(k, v);
        return new Vector3(
            v.x * c + kxv.x * s + k.x * dot * (1f - c),
            v.y * c + kxv.y * s + k.y * dot * (1f - c),
            v.z * c + kxv.z * s + k.z * dot * (1f - c));
    }

    // Deterministic value noise in [-1, 1].
    public static float Noise3D(Vector3 p)
    {
        int x0 = Mathf.FloorToInt(p.x), y0 = Mathf.FloorToInt(p.y), z0 = Mathf.FloorToInt(p.z);
        float fx = Smooth(p.x - x0), fy = Smooth(p.y - y0), fz = Smooth(p.z - z0);
        float c00 = Mathf.Lerp(Hash(x0, y0, z0), Hash(x0 + 1, y0, z0), fx);
        float c10 = Mathf.Lerp(Hash(x0, y0 + 1, z0), Hash(x0 + 1, y0 + 1, z0), fx);
        float c01 = Mathf.Lerp(Hash(x0, y0, z0 + 1), Hash(x0 + 1, y0, z0 + 1), fx);
        float c11 = Mathf.Lerp(Hash(x0, y0 + 1, z0 + 1), Hash(x0 + 1, y0 + 1, z0 + 1), fx);
        return Mathf.Lerp(Mathf.Lerp(c00, c10, fy), Mathf.Lerp(c01, c11, fy), fz);
    }

    private static float Smooth(float t) => t * t * (3f - 2f * t);

    private static float Hash(int x, int y, int z)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177);
            h = (h ^ (h >> 13)) * 1103515245u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / (float)0x7FFFFF - 1f;
        }
    }
}
