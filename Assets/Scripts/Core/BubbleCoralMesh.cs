using System.Collections.Generic;
using UnityEngine;

// Vertex colors feed Riff/Bubble Coral: r = crevice darkening, g = per-bubble shade, b = share of the bubble top.
public static class BubbleCoralMesh
{
    private static readonly Color CoreColor = new Color(0.15f, 0.5f, 0f, 1f);
    private const float CoreGrowthMin = 0.4f;

    public static void Build(IReadOnlyList<CoralBubble> bubbles, BubbleCoralShape s, float growth,
        List<Vector3> vertices, List<Vector3> normals, List<Color> colors, List<int> triangles)
    {
        vertices.Clear();
        normals.Clear();
        colors.Clear();
        triangles.Clear();

        growth = Mathf.Clamp01(growth);
        float domeScale = CoreGrowthMin + (1f - CoreGrowthMin) * growth;
        AddCore(s, domeScale, vertices, normals, colors, triangles);

        float stagger = Mathf.Clamp(s.growStagger, 0f, 0.95f);
        for (int i = 0; i < bubbles.Count; i++)
        {
            CoralBubble b = bubbles[i];
            float start = b.Order * stagger;
            float t = Mathf.Clamp01((growth - start) / (1f - stagger));
            float k = Mathf.SmoothStep(0f, 1f, t);
            if (k <= 0f) continue;
            AddBubble(b, s, k, domeScale, vertices, normals, colors, triangles);
        }
    }

    private static void AddCore(BubbleCoralShape s, float scale, List<Vector3> vertices, List<Vector3> normals,
        List<Color> colors, List<int> triangles)
    {
        float rx = Mathf.Max(1e-4f, s.domeRadius * s.coreScale * s.overallScale);
        float ry = Mathf.Max(1e-4f, s.domeHeight * s.coreScale * s.overallScale);
        int lon = Mathf.Max(3, s.coreLongitudeSegments);
        int lat = Mathf.Max(1, s.coreLatitudeSegments);
        int first = vertices.Count;
        for (int j = 0; j <= lat; j++)
        {
            float theta = (float)j / lat * Mathf.PI * 0.5f;
            float sinT = Mathf.Sin(theta), cosT = Mathf.Cos(theta);
            for (int k = 0; k < lon; k++)
            {
                float phi = k * 2f * Mathf.PI / lon;
                float dx = sinT * Mathf.Cos(phi), dy = cosT, dz = sinT * Mathf.Sin(phi);
                vertices.Add(new Vector3(dx * rx, dy * ry, dz * rx) * scale);
                normals.Add(Normalize(new Vector3(dx / rx, dy / ry, dz / rx)));
                colors.Add(CoreColor);
            }
        }
        AddStrips(first, lat + 1, lon, triangles);
    }

    private static void AddBubble(CoralBubble b, BubbleCoralShape s, float grow, float domeScale,
        List<Vector3> vertices, List<Vector3> normals, List<Color> colors, List<int> triangles)
    {
        float rl = Mathf.Max(1e-4f, b.RadiusLong), rs = Mathf.Max(1e-4f, b.RadiusShort), ro = Mathf.Max(1e-4f, b.RadiusOut);
        int lon = Mathf.Max(3, s.bubbleLongitudeSegments);
        int lat = Mathf.Max(2, s.bubbleLatitudeSegments);
        Vector3 center = b.Center * domeScale;
        int first = vertices.Count;
        for (int j = 0; j <= lat; j++)
        {
            float theta = (float)j / lat * Mathf.PI;
            float sinT = Mathf.Sin(theta), cosT = Mathf.Cos(theta);
            for (int k = 0; k < lon; k++)
            {
                float phi = k * 2f * Mathf.PI / lon;
                float dx = sinT * Mathf.Cos(phi), dy = cosT, dz = sinT * Mathf.Sin(phi);
                Vector3 offset = b.AxisLong * (dx * rl) + b.AxisOut * (dy * ro) + b.AxisShort * (dz * rs);

                // Object-space sample (not bubble-local) so neighbours do not share one bulge pattern.
                float bulge = 1f + s.bulgeNoise * ProceduralCoralMath.Noise3D((b.Center + offset) * s.noiseFrequency);
                vertices.Add(center + offset * (grow * bulge));

                Vector3 normal = Normalize(b.AxisLong * (dx / rl) + b.AxisOut * (dy / ro) + b.AxisShort * (dz / rs));
                normals.Add(normal);

                float crevice = 0.3f + 0.7f * Mathf.Clamp01(0.5f + 0.5f * Vector3.Dot(normal, b.AxisOut));
                colors.Add(new Color(crevice, b.Shade, Mathf.Clamp01(dy), 1f));
            }
        }
        AddStrips(first, lat + 1, lon, triangles);
    }

    private static void AddStrips(int first, int rings, int n, List<int> tris)
    {
        for (int r = 0; r < rings - 1; r++)
        {
            for (int k = 0; k < n; k++)
            {
                int a = first + r * n + k;
                int b = first + r * n + (k + 1) % n;
                int c = a + n;
                int d = b + n;
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(b); tris.Add(d); tris.Add(c);
            }
        }
    }

    private static Vector3 Normalize(Vector3 v)
    {
        float m = Mathf.Sqrt(v.x * v.x + v.y * v.y + v.z * v.z);
        return m < 1e-6f ? Vector3.up : new Vector3(v.x / m, v.y / m, v.z / m);
    }
}
