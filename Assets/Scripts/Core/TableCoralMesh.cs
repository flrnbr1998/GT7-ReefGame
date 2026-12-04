using System.Collections.Generic;
using UnityEngine;

// Feeds Riff/Table Coral. Vertex colors: r = body brightness (dark stalk and underside, 1 on top), g = 1 on the top
// surface and the rim twigs (corallite tips), b = share of the pale growth rim. UV: u = arc length at the plate rim,
// v = distance from the plate centre in metres (radial branch streaks); stalk, joints and twigs have UV (0,0).
public static class TableCoralMesh
{
    private const float StalkGrowthEnd = 0.25f;
    private const float PlateGrowthStart = 0.25f;
    private const float PlateGrowthSpread = 0.6f;
    private const float PlateGrowthLength = 0.15f;
    private const float FringeStart = 0.6f;
    private const float FlareLength = 0.3f;
    private const float StalkRingSpacing = 0.12f;
    private const int JointStacks = 6;
    private const int FringeSides = 4;
    private const int OutlineSamples = 180;
    private const float FringeYawMax = 15f;

    public static void Build(TableCoralLayoutResult layout, TableCoralShape s, float growth, List<Vector3> v,
        List<Vector3> n, List<Color> c, List<Vector2> uv, List<int> t)
    {
        v.Clear();
        n.Clear();
        c.Clear();
        uv.Clear();
        t.Clear();

        float k0 = Mathf.SmoothStep(0f, 1f, growth / StalkGrowthEnd);
        if (k0 <= 0f) return;

        CoralBranch stalk = layout.Stalk;
        float radiusGrowth = 0.35f + 0.65f * k0;
        AddStalk(stalk, s, k0, radiusGrowth, v, n, c, t, out Vector3 stalkEnd);
        Pad(v, uv);

        var plates = layout.Plates;
        for (int i = 0; i < plates.Count; i++)
        {
            CoralTable p = plates[i];
            float ki = Mathf.SmoothStep(0f, 1f, (growth - (PlateGrowthStart + PlateGrowthSpread * p.Order)) / PlateGrowthLength);
            if (ki <= 0f) continue;
            AddConnection(stalk, s, p, ki, radiusGrowth, stalkEnd, v, n, c, t);
            Pad(v, uv);
            AddPlate(p, s, ki, v, n, c, uv, t);
            if (ki >= FringeStart) AddFringe(p, s, ki, v, n, c, t);
            Pad(v, uv);
        }
    }

    private static void Pad(List<Vector3> v, List<Vector2> uv)
    {
        while (uv.Count < v.Count) uv.Add(Vector2.zero);
    }

    private static void AddStalk(CoralBranch stalk, TableCoralShape s, float k0, float radiusGrowth, List<Vector3> v,
        List<Vector3> n, List<Color> c, List<int> t, out Vector3 end)
    {
        float k = s.overallScale;
        float length = stalk.Length * k0;
        int sides = Mathf.Max(3, s.stalkRadialSegments);
        int rings = Mathf.Max(3, Mathf.CeilToInt(length / (StalkRingSpacing * k)) + 1);
        ProceduralCoralMath.PerpendicularBasis(stalk.Direction, out Vector3 u, out Vector3 w);

        int first = v.Count;
        float lastRadius = 0f;
        for (int r = 0; r < rings; r++)
        {
            float d = length * r / (rings - 1);
            float along = stalk.Length > 1e-5f ? d / stalk.Length : 0f;
            float flare = 1f + (s.stalkFlare - 1f) * Mathf.Clamp01(1f - d / (FlareLength * k));
            float radius = Mathf.Lerp(stalk.StartRadius, stalk.EndRadius, along) * flare * radiusGrowth;
            Vector3 center = stalk.Start + stalk.Direction * d;
            var color = new Color(Mathf.Lerp(0.45f, 0.7f, along), 0f, 0f, 1f);
            for (int j = 0; j < sides; j++)
            {
                float a = j * 2f * Mathf.PI / sides;
                Vector3 radial = u * Mathf.Cos(a) + w * Mathf.Sin(a);
                v.Add(center + radial * radius);
                n.Add(radial);
                c.Add(color);
            }
            lastRadius = radius;
        }
        CoralTubeMesh.AddStrips(first, rings, sides, t);

        end = stalk.Start + stalk.Direction * length;
        var jointColor = new Color(0.7f, 0f, 0f, 1f);
        CoralTubeMesh.AddCap(end, stalk.Direction, u, w, lastRadius, -1f, 1f, JointStacks, sides, v, n, t, c, _ => jointColor);
    }

    private static void AddConnection(CoralBranch stalk, TableCoralShape s, CoralTable p, float ki, float radiusGrowth,
        Vector3 stalkEnd, List<Vector3> v, List<Vector3> n, List<Color> c, List<int> t)
    {
        float thickness = p.ThicknessCenter * (0.5f + 0.5f * ki);
        Vector3 target = new Vector3(p.Center.x, p.Center.y - thickness * 0.5f, p.Center.z);
        Vector3 end = Vector3.Lerp(stalkEnd, target, ki);
        Vector3 delta = end - stalkEnd;
        float length = delta.magnitude;
        if (length < 1e-4f) return;
        Vector3 dir = delta / length;
        int sides = Mathf.Max(3, s.stalkRadialSegments);
        ProceduralCoralMath.PerpendicularBasis(dir, out Vector3 u, out Vector3 w);
        float r0 = stalk.StartRadius * 0.8f * radiusGrowth;
        float r1 = stalk.StartRadius * 0.5f * radiusGrowth;
        var color = new Color(0.7f, 0f, 0f, 1f);

        int first = v.Count;
        for (int r = 0; r < 2; r++)
        {
            Vector3 center = r == 0 ? stalkEnd : end;
            float radius = r == 0 ? r0 : r1;
            for (int j = 0; j < sides; j++)
            {
                float a = j * 2f * Mathf.PI / sides;
                Vector3 radial = u * Mathf.Cos(a) + w * Mathf.Sin(a);
                v.Add(center + radial * radius);
                n.Add(radial);
                c.Add(color);
            }
        }
        CoralTubeMesh.AddStrips(first, 2, sides, t);
    }

    private static float TopHeight(CoralTable p, TableCoralShape s, float ki, float x, float z, float rho)
    {
        float k = s.overallScale;
        float bump = s.noiseAmplitude * k * ProceduralCoralMath.Noise3D(
            new Vector3(x * s.noiseFrequency, p.Index * 3.7f, z * s.noiseFrequency));
        return p.Center.y + s.rimLift * k * ki * rho * rho * rho + bump;
    }

    private static float Thickness(CoralTable p, float rho, float ki) =>
        Mathf.Lerp(p.ThicknessCenter, p.ThicknessEdge, Mathf.Pow(rho, 0.7f)) * (0.5f + 0.5f * ki);

    private static Vector3 SafeNormalize(Vector3 vec, Vector3 fallback)
    {
        float m = vec.magnitude;
        return m > 1e-9f ? vec / m : fallback;
    }

    private static void AddPlate(CoralTable p, TableCoralShape s, float ki, List<Vector3> v, List<Vector3> n,
        List<Color> c, List<Vector2> uv, List<int> t)
    {
        int rings = Mathf.Max(2, s.plateRings);
        int m = Mathf.Max(6, s.plateSegments);
        var top = new Vector3[(rings + 1) * m];
        var bottom = new Vector3[(rings + 1) * m];
        var rhoAt = new float[rings + 1];
        for (int r = 0; r <= rings; r++)
        {
            float rho = (float)r / rings;
            rhoAt[r] = rho;
            for (int j = 0; j < m; j++)
            {
                float a = j * 2f * Mathf.PI / m;
                float radius = rho * TableCoralLayout.OutlineRadius(p, a, s.lobeAmplitude) * ki;
                float x = p.Center.x + Mathf.Cos(a) * radius;
                float z = p.Center.z + Mathf.Sin(a) * radius;
                float y = TopHeight(p, s, ki, x, z, rho);
                top[r * m + j] = new Vector3(x, y, z);
                bottom[r * m + j] = new Vector3(x, y - Thickness(p, rho, ki), z);
            }
        }

        int topFirst = v.Count;
        AddSurface(top, p, s, ki, rings, m, rhoAt, true, v, n, c, uv);
        int bottomFirst = v.Count;
        AddSurface(bottom, p, s, ki, rings, m, rhoAt, false, v, n, c, uv);

        for (int r = 0; r < rings; r++)
        {
            for (int j = 0; j < m; j++)
            {
                int a = topFirst + r * (m + 1) + j;
                int b = a + 1;
                int cc = a + m + 1;
                int d = cc + 1;
                t.Add(a); t.Add(b); t.Add(cc);
                t.Add(b); t.Add(d); t.Add(cc);

                int ba = bottomFirst + r * (m + 1) + j;
                int bb = ba + 1;
                int bc = ba + m + 1;
                int bd = bc + 1;
                t.Add(ba); t.Add(bc); t.Add(bb);
                t.Add(bb); t.Add(bc); t.Add(bd);
            }
        }

        int rimFirst = v.Count;
        var rimColor = new Color(0.8f, 0f, 1f, 1f);
        for (int row = 0; row < 2; row++)
        {
            Vector3[] source = row == 0 ? top : bottom;
            for (int j = 0; j <= m; j++)
            {
                float a = j * 2f * Mathf.PI / m;
                v.Add(source[rings * m + j % m]);
                n.Add(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)));
                c.Add(rimColor);
                uv.Add(Vector2.zero);
            }
        }
        for (int j = 0; j < m; j++)
        {
            int a = rimFirst + j;
            int b = a + 1;
            int cc = a + m + 1;
            int d = cc + 1;
            t.Add(a); t.Add(b); t.Add(cc);
            t.Add(b); t.Add(d); t.Add(cc);
        }
    }

    private static void AddSurface(Vector3[] pos, CoralTable p, TableCoralShape s, float ki, int rings, int m,
        float[] rhoAt, bool upward, List<Vector3> v, List<Vector3> n, List<Color> c, List<Vector2> uv)
    {
        Vector3 fallback = upward ? Vector3.up : Vector3.down;
        for (int r = 0; r <= rings; r++)
        {
            float rho = rhoAt[r];
            int rPrev = Mathf.Max(r - 1, 0);
            int rNext = Mathf.Min(r + 1, rings);
            float rim = upward ? Mathf.Clamp01((rho - (1f - s.rimBand)) / s.rimBand) : 0f;
            var color = upward ? new Color(1f, 1f, rim, 1f) : new Color(0.45f, 0f, 0f, 1f);
            for (int j = 0; j <= m; j++)
            {
                int jj = j % m;
                Vector3 du = pos[rNext * m + jj] - pos[rPrev * m + jj];
                Vector3 dv = pos[r * m + (jj + 1) % m] - pos[r * m + (jj + m - 1) % m];
                Vector3 normal = r == 0 ? fallback : SafeNormalize(upward ? Vector3.Cross(dv, du) : Vector3.Cross(du, dv), fallback);
                float a = j * 2f * Mathf.PI / m;
                float outline = TableCoralLayout.OutlineRadius(p, jj * 2f * Mathf.PI / m, s.lobeAmplitude) * ki;
                v.Add(pos[r * m + jj]);
                n.Add(normal);
                c.Add(color);
                uv.Add(new Vector2(a * p.Radius, rho * outline));
            }
        }
    }

    private static void AddFringe(CoralTable p, TableCoralShape s, float ki, List<Vector3> v, List<Vector3> n,
        List<Color> c, List<int> t)
    {
        float k = s.overallScale;
        float lengthFactor = (ki - FringeStart) / (1f - FringeStart);
        if (lengthFactor <= 0f) return;

        float total = 0f;
        Vector2 previous = OutlinePoint(p, s, 0f);
        for (int i = 1; i <= OutlineSamples; i++)
        {
            Vector2 point = OutlinePoint(p, s, i * 2f * Mathf.PI / OutlineSamples);
            total += (point - previous).magnitude;
            previous = point;
        }
        int count = Mathf.Max(6, Mathf.RoundToInt(total / Mathf.Max(0.01f, s.fringeSpacing * k)));
        float phase = Hash01(p.FringeSeed, -1, 0);

        int index = 0;
        float cumulative = 0f;
        float target = phase * total / count;
        previous = OutlinePoint(p, s, 0f);
        for (int i = 1; i <= OutlineSamples && index < count; i++)
        {
            float a0 = (i - 1) * 2f * Mathf.PI / OutlineSamples;
            float a1 = i * 2f * Mathf.PI / OutlineSamples;
            Vector2 point = OutlinePoint(p, s, a1);
            float segment = (point - previous).magnitude;
            while (index < count && target <= cumulative + segment)
            {
                float f = segment > 1e-6f ? (target - cumulative) / segment : 0f;
                AddFringeTwig(p, s, ki, lengthFactor, Mathf.Lerp(a0, a1, f), index, v, n, c, t);
                index++;
                target = (index + phase) * total / count;
            }
            cumulative += segment;
            previous = point;
        }
    }

    private static Vector2 OutlinePoint(CoralTable p, TableCoralShape s, float angle)
    {
        float r = TableCoralLayout.OutlineRadius(p, angle, s.lobeAmplitude);
        return new Vector2(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r);
    }

    private static void AddFringeTwig(CoralTable p, TableCoralShape s, float ki, float lengthFactor, float angle,
        int index, List<Vector3> v, List<Vector3> n, List<Color> c, List<int> t)
    {
        float k = s.overallScale;
        float outline = TableCoralLayout.OutlineRadius(p, angle, s.lobeAmplitude) * ki;
        var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        float x = p.Center.x + outward.x * outline;
        float z = p.Center.z + outward.z * outline;
        float y = TopHeight(p, s, ki, x, z, 1f) - Thickness(p, 1f, ki) * 0.5f;

        float length = Mathf.Lerp(s.fringeLengthMin, s.fringeLengthMax, Hash01(p.FringeSeed, index, 1)) * k * lengthFactor;
        float yaw = (Hash01(p.FringeSeed, index, 2) * 2f - 1f) * FringeYawMax;
        float up = s.fringeUpAngle * Mathf.Deg2Rad;
        Vector3 dir = outward * Mathf.Cos(up) + Vector3.up * Mathf.Sin(up);
        dir = ProceduralCoralMath.RotateAround(dir, Vector3.up, yaw).normalized;

        float radius = s.fringeRadius * k;
        Vector3 baseCenter = new Vector3(x, y, z) - outward * radius;
        ProceduralCoralMath.PerpendicularBasis(dir, out Vector3 u, out Vector3 w);
        var white = Color.white;

        int first = v.Count;
        for (int j = 0; j < FringeSides; j++)
        {
            float a = j * 2f * Mathf.PI / FringeSides;
            Vector3 radial = u * Mathf.Cos(a) + w * Mathf.Sin(a);
            v.Add(baseCenter + radial * radius);
            n.Add(SafeNormalize(radial * length + dir * radius, radial));
            c.Add(white);
        }
        int tip = v.Count;
        v.Add(baseCenter + dir * length);
        n.Add(dir);
        c.Add(white);
        for (int j = 0; j < FringeSides; j++)
        {
            t.Add(first + j);
            t.Add(first + (j + 1) % FringeSides);
            t.Add(tip);
        }
    }

    // Deterministic per twig: the same seed and index always give the same value, no System.Random per rebuild.
    private static float Hash01(float seed, int index, int salt)
    {
        unchecked
        {
            int h = (int)(seed * 7919f) * 73856093 ^ index * 19349663 ^ salt * 83492791;
            h ^= h >> 13;
            h *= 1274126177;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / (float)0x1000000;
        }
    }
}
