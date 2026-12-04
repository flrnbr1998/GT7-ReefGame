using System.Collections.Generic;
using UnityEngine;

// One oval bubble: AxisLong x AxisOut = AxisShort, all unit length and perpendicular; AxisOut is the dome normal.
public readonly struct CoralBubble
{
    public readonly Vector3 Center;
    public readonly Vector3 AxisLong;
    public readonly Vector3 AxisShort;
    public readonly Vector3 AxisOut;
    public readonly float RadiusLong;
    public readonly float RadiusShort;
    public readonly float RadiusOut;
    public readonly float Order;
    public readonly float Shade;

    public CoralBubble(Vector3 center, Vector3 axisLong, Vector3 axisShort, Vector3 axisOut, float radiusLong,
        float radiusShort, float radiusOut, float order, float shade)
    {
        Center = center;
        AxisLong = axisLong;
        AxisShort = axisShort;
        AxisOut = axisOut;
        RadiusLong = radiusLong;
        RadiusShort = radiusShort;
        RadiusOut = radiusOut;
        Order = order;
        Shade = shade;
    }
}

public static class BubbleCoralLayout
{
    private const float GoldenAngle = 2.39996323f;
    private const float OrderNoise = 0.08f;

    // Order (0 = bottom, 1 = top) drives the growth animation: low bubbles inflate first.
    public static List<CoralBubble> Generate(BubbleCoralShape s, int seed)
    {
        var rng = new System.Random(seed);
        float k = s.overallScale;
        float radius = s.domeRadius;
        float height = s.domeHeight;
        int count = Mathf.Max(0, s.bubbleCount);
        float cosMax = Mathf.Cos(s.maxPolarAngle * Mathf.Deg2Rad);
        float spacing = Mathf.Sqrt(2f * Mathf.PI * (1f - cosMax) / Mathf.Max(1, count));
        float lowest = height * cosMax;
        var list = new List<CoralBubble>(count);

        for (int i = 0; i < count; i++)
        {
            float cosT = Mathf.Lerp(1f, cosMax, (i + 0.5f) / count);
            float sinT = Mathf.Sqrt(Mathf.Max(0f, 1f - cosT * cosT));
            float phi = i * GoldenAngle;
            Vector3 d = new Vector3(sinT * Mathf.Cos(phi), cosT, sinT * Mathf.Sin(phi));

            ProceduralCoralMath.PerpendicularBasis(d, out Vector3 ta, out Vector3 tb);
            float jitter = s.positionJitter * spacing;
            d = Normalize(d + ta * (Signed(rng) * jitter) + tb * (Signed(rng) * jitter));

            float twist = (float)rng.NextDouble() * 180f;
            float longR = Mathf.Lerp(s.longRadiusMin, s.longRadiusMax, (float)rng.NextDouble());
            float shortR = Mathf.Lerp(s.shortRadiusMin, s.shortRadiusMax, (float)rng.NextDouble());
            float outR = Mathf.Lerp(s.outRadiusMin, s.outRadiusMax, (float)rng.NextDouble());
            float orderJitter = Signed(rng) * OrderNoise;
            float shade = (float)rng.NextDouble();

            Vector3 surface = new Vector3(radius * d.x, height * d.y, radius * d.z);
            Vector3 normal = Normalize(new Vector3(surface.x / (radius * radius), surface.y / (height * height),
                surface.z / (radius * radius)));
            Vector3 center = (surface + normal * (outR * s.outwardOffset)) * k;
            if (center.y < s.minCenterY * k) continue;

            ProceduralCoralMath.PerpendicularBasis(normal, out Vector3 u, out _);
            Vector3 axisLong = Normalize(ProceduralCoralMath.RotateAround(u, normal, twist));
            Vector3 axisShort = Normalize(ProceduralCoralMath.Cross(axisLong, normal));
            float order = Mathf.Clamp01(Mathf.InverseLerp(lowest, height, surface.y) + orderJitter);

            list.Add(new CoralBubble(center, axisLong, axisShort, normal, longR * k, shortR * k, outR * k, order, shade));
        }
        return list;
    }

    private static float Signed(System.Random rng) => (float)rng.NextDouble() * 2f - 1f;

    private static Vector3 Normalize(Vector3 v)
    {
        float m = Mathf.Sqrt(v.x * v.x + v.y * v.y + v.z * v.z);
        return m < 1e-6f ? Vector3.up : new Vector3(v.x / m, v.y / m, v.z / m);
    }
}
