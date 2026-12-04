using System.Collections.Generic;
using UnityEngine;

public static class WildCoralMesh
{
    private const float ClubStart = 0.7f;
    private const float FlareHeight = 0.3f;
    private const int HemisphereStacks = 4;
    private const int SphereStacks = 8;

    public static void Build(IReadOnlyList<CoralBranch> branches, WildCoralShape s, float growth,
        List<Vector3> vertices, List<Vector3> normals, List<int> triangles)
    {
        vertices.Clear();
        normals.Clear();
        triangles.Clear();

        int maxLevel = 0;
        for (int i = 0; i < branches.Count; i++) if (branches[i].Level > maxLevel) maxLevel = branches[i].Level;

        float radiusGrowth = 0.35f + 0.65f * Mathf.Clamp01(growth);
        for (int i = 0; i < branches.Count; i++)
        {
            CoralBranch b = branches[i];
            float progress = Mathf.Clamp01(growth * (maxLevel + 1) - b.Level);
            if (progress <= 0f) continue;
            AddBranch(b, s, progress * b.Length, radiusGrowth, vertices, normals, triangles);
        }
    }

    private static void AddBranch(CoralBranch b, WildCoralShape s, float length, float radiusGrowth,
        List<Vector3> vertices, List<Vector3> normals, List<int> triangles)
    {
        float r0 = b.StartRadius * radiusGrowth;
        float r1 = b.EndRadius * radiusGrowth;
        float back = b.Level > 0 ? 0.5f * r0 : 0f;
        float total = length + back;
        float spacing = Mathf.Max(0.01f, s.ringSpacing * s.overallScale);
        int rings = Mathf.Max(3, Mathf.CeilToInt(total / spacing) + 1);
        int n = Mathf.Max(3, s.radialSegments);
        ProceduralCoralMath.PerpendicularBasis(b.Direction, out Vector3 u, out Vector3 v);
        Vector3 origin = b.Start - b.Direction * back;

        int first = vertices.Count;
        for (int r = 0; r < rings; r++)
        {
            float dist = total * r / (rings - 1);
            float t = length > 1e-5f ? Mathf.Clamp01((dist - back) / length) : 1f;
            Vector3 center = origin + b.Direction * dist;
            float radius = RadiusAt(b, s, Mathf.Lerp(r0, r1, t), t, dist - back, center);
            for (int k = 0; k < n; k++)
            {
                float a = k * 2f * Mathf.PI / n;
                Vector3 radial = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                vertices.Add(center + radial * radius);
                normals.Add(radial);
            }
        }
        CoralTubeMesh.AddStrips(first, rings, n, triangles);

        Vector3 end = origin + b.Direction * total;
        float endRadius = RadiusAt(b, s, r1, 1f, length, end);
        if (b.IsTip)
            CoralTubeMesh.AddCap(end, b.Direction, u, v, endRadius, 0f, 1f, HemisphereStacks, n, vertices, normals, triangles);
        else
            CoralTubeMesh.AddCap(end, b.Direction, u, v, r1 * s.jointScale, -1f, 1f, SphereStacks, n, vertices, normals, triangles);
    }

    private static float RadiusAt(CoralBranch b, WildCoralShape s, float baseRadius, float t, float distFromStart,
        Vector3 p)
    {
        float radius = baseRadius;
        if (b.Level == 0)
        {
            float flare = 1f - Mathf.Clamp01(distFromStart / (FlareHeight * s.overallScale));
            radius *= 1f + (s.baseFlare - 1f) * flare;
        }
        if (b.IsTip && t > ClubStart)
        {
            float c = Mathf.Clamp01((t - ClubStart) / (1f - ClubStart));
            c = c * c * (3f - 2f * c);
            radius *= Mathf.Lerp(1f, s.tipClub, c);
        }
        return radius * (1f + s.noiseAmplitude * ProceduralCoralMath.Noise3D(p * s.noiseFrequency));
    }
}
