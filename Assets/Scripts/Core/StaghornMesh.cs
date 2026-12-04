using System.Collections.Generic;
using UnityEngine;

// Vertex colors feed Riff/Staghorn Coral: r = darkening towards the base, g unused, b = share of the pale branch tip.
public static class StaghornMesh
{
    private const int HemisphereStacks = 4;
    private const int SphereStacks = 8;
    private const float BaseDarkenMin = 0.55f;
    private const float BaseDarkenHeight = 1.2f;

    public static void Build(IReadOnlyList<CoralBranch> segments, StaghornCoralShape s, float growth,
        List<Vector3> vertices, List<Vector3> normals, List<Color> colors, List<int> triangles)
    {
        vertices.Clear();
        normals.Clear();
        colors.Clear();
        triangles.Clear();

        int maxLevel = 0;
        for (int i = 0; i < segments.Count; i++) if (segments[i].Level > maxLevel) maxLevel = segments[i].Level;

        float radiusGrowth = 0.35f + 0.65f * Mathf.Clamp01(growth);
        for (int i = 0; i < segments.Count; i++)
        {
            CoralBranch b = segments[i];
            float progress = Mathf.Clamp01(growth * (maxLevel + 1) - b.Level);
            if (progress <= 0f) continue;
            AddSegment(b, s, progress * b.Length, radiusGrowth, vertices, normals, colors, triangles);
        }
    }

    private static void AddSegment(CoralBranch b, StaghornCoralShape s, float length, float radiusGrowth,
        List<Vector3> vertices, List<Vector3> normals, List<Color> colors, List<int> triangles)
    {
        float k = s.overallScale;
        float r0 = b.StartRadius * radiusGrowth;
        float r1 = b.EndRadius * radiusGrowth;
        float back = b.Level > 0 ? 0.5f * r0 : 0f;
        float total = length + back;
        float tipLength = b.IsTip ? Mathf.Min(s.tipLength * k, total) : 0f;
        float tipPoint = Mathf.Min(s.tipPointRadius * k * radiusGrowth, r1);
        float spacing = Mathf.Max(0.01f, s.ringSpacing * k);
        float bodyLength = total - tipLength;
        int bodyRings = Mathf.Max(2, Mathf.CeilToInt(bodyLength / spacing) + 1);
        int rings = bodyRings + (tipLength > 1e-5f ? 1 : 0);
        int n = Mathf.Max(3, s.radialSegments);
        ProceduralCoralMath.PerpendicularBasis(b.Direction, out Vector3 u, out Vector3 v);
        Vector3 origin = b.Start - b.Direction * back;
        Vector3 end = origin + b.Direction * total;
        Vector3 pole = end + b.Direction * tipPoint;
        float tipColorLength = Mathf.Max(1e-4f, s.tipColorLength * k);
        bool isTip = b.IsTip;

        Color ColorAt(Vector3 p)
        {
            float darken = BaseDarkenMin + (1f - BaseDarkenMin) * Mathf.Clamp01(p.y / (BaseDarkenHeight * k));
            float tip = 0f;
            if (isTip)
            {
                float d = Mathf.Max(0f, Vector3.Dot(pole - p, b.Direction));
                tip = 1f - Mathf.Clamp01(d / tipColorLength);
            }
            return new Color(darken, 0f, tip, 1f);
        }

        int first = vertices.Count;
        for (int r = 0; r < rings; r++)
        {
            float dist = r < bodyRings ? bodyLength * r / (bodyRings - 1) : total;
            float t = length > 1e-5f ? Mathf.Clamp01((dist - back) / length) : 1f;
            Vector3 center = origin + b.Direction * dist;
            float radius = Mathf.Lerp(r0, r1, t);
            if (tipLength > 1e-5f && dist > bodyLength)
                radius = Mathf.Lerp(radius, tipPoint, Mathf.Clamp01((dist - bodyLength) / tipLength));
            radius = Noisy(radius, center, s);
            for (int j = 0; j < n; j++)
            {
                float a = j * 2f * Mathf.PI / n;
                Vector3 radial = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                Vector3 p = center + radial * radius;
                vertices.Add(p);
                normals.Add(radial);
                colors.Add(ColorAt(p));
            }
        }
        CoralTubeMesh.AddStrips(first, rings, n, triangles);

        if (isTip)
            CoralTubeMesh.AddCap(end, b.Direction, u, v, Noisy(tipPoint, end, s), 0f, 1f, HemisphereStacks, n,
                vertices, normals, triangles, colors, ColorAt);
        else
            CoralTubeMesh.AddCap(end, b.Direction, u, v, Noisy(r1 * s.jointScale, end, s), -1f, 1f, SphereStacks, n,
                vertices, normals, triangles, colors, ColorAt);
    }

    private static float Noisy(float radius, Vector3 p, StaghornCoralShape s) =>
        radius * (1f + s.noiseAmplitude * ProceduralCoralMath.Noise3D(p * s.noiseFrequency));
}
