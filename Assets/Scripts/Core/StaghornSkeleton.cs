using System;
using System.Collections.Generic;
using UnityEngine;

// One CoralBranch per segment. Level = segments from the ground (first stem segment 0); the list is sorted by level,
// so the growth animation reveals the antlers segment by segment.
public static class StaghornSkeleton
{
    private struct Pending
    {
        public Vector3 Start;
        public Vector3 Direction;
        public float StartRadius;
        public int Segments;
        public int Depth;
        public int ParentIndex;
        public int FirstLevel;
    }

    public static List<CoralBranch> Generate(StaghornCoralShape s, int seed)
    {
        var rng = new System.Random(seed);
        float k = s.overallScale;
        var raw = new List<CoralBranch>();
        var queue = new Queue<Pending>();

        int stems = rng.Next(s.stemCountMin, s.stemCountMax + 1);
        float azimuthBase = (float)rng.NextDouble() * 360f;
        for (int i = 0; i < stems; i++)
        {
            float az = (azimuthBase + i * 360f / stems + ((float)rng.NextDouble() * 2f - 1f) * 20f) * Mathf.Deg2Rad;
            float polar = Mathf.Lerp(s.stemPolarMin, s.stemPolarMax, (float)rng.NextDouble()) * Mathf.Deg2Rad;
            var outward = new Vector3(Mathf.Cos(az), 0f, Mathf.Sin(az));
            queue.Enqueue(new Pending
            {
                Start = new Vector3(outward.x * s.baseSpread * k, -s.sinkDepth * k, outward.z * s.baseSpread * k),
                Direction = new Vector3(outward.x * Mathf.Sin(polar), Mathf.Cos(polar), outward.z * Mathf.Sin(polar)),
                StartRadius = s.stemRadius * k,
                Segments = rng.Next(s.stemSegmentsMin, s.stemSegmentsMax + 1),
                Depth = 0,
                ParentIndex = -1,
                FirstLevel = 0,
            });
        }

        while (queue.Count > 0) GrowBranch(queue.Dequeue(), s, rng, raw, queue);
        return SortByLevel(raw);
    }

    private static void GrowBranch(Pending p, StaghornCoralShape s, System.Random rng, List<CoralBranch> raw,
        Queue<Pending> queue)
    {
        float k = s.overallScale;
        float endRadius = Mathf.Min(s.tipRadius * k, p.StartRadius);
        float falloff = Mathf.Pow(s.segmentFalloff, p.Depth);
        Vector3 start = p.Start;
        Vector3 dir = p.Direction;
        int parent = p.ParentIndex;

        for (int j = 0; j < p.Segments; j++)
        {
            float length = Mathf.Lerp(s.segmentLengthMin, s.segmentLengthMax, (float)rng.NextDouble()) * falloff * k;
            if (j > 0) dir = Wander(dir, s.wander, rng);
            dir = Constrain(dir, start, length, s, k);

            float r0 = Mathf.Lerp(p.StartRadius, endRadius, (float)j / p.Segments);
            float r1 = Mathf.Lerp(p.StartRadius, endRadius, (float)(j + 1) / p.Segments);
            bool tip = j == p.Segments - 1;
            int level = p.FirstLevel + j;
            int index = raw.Count;
            raw.Add(new CoralBranch(start, dir, length, r0, r1, level, parent, tip));
            Vector3 end = start + dir * length;

            if (!tip && p.Depth < s.maxDepth && rng.NextDouble() < s.sideChance)
            {
                ProceduralCoralMath.PerpendicularBasis(dir, out Vector3 u, out Vector3 v);
                float az = (float)rng.NextDouble() * 2f * Mathf.PI;
                float angle = Mathf.Lerp(s.sideAngleMin, s.sideAngleMax, (float)rng.NextDouble());
                Vector3 axis = u * Mathf.Cos(az) + v * Mathf.Sin(az);
                queue.Enqueue(new Pending
                {
                    Start = end,
                    Direction = ProceduralCoralMath.RotateAround(dir, axis, angle),
                    StartRadius = r1 * s.sideRadiusFactor,
                    Segments = rng.Next(s.sideSegmentsMin, s.sideSegmentsMax + 1),
                    Depth = p.Depth + 1,
                    ParentIndex = index,
                    FirstLevel = level + 1,
                });
            }

            start = end;
            parent = index;
        }
    }

    private static Vector3 Wander(Vector3 dir, float degrees, System.Random rng)
    {
        ProceduralCoralMath.PerpendicularBasis(dir, out Vector3 u, out Vector3 v);
        dir = ProceduralCoralMath.RotateAround(dir, u, ((float)rng.NextDouble() * 2f - 1f) * degrees);
        return ProceduralCoralMath.RotateAround(dir, v, ((float)rng.NextDouble() * 2f - 1f) * degrees);
    }

    // Upward bias, then the minimum slope, then the rule that the segment end stays above the ground.
    private static Vector3 Constrain(Vector3 d, Vector3 start, float length, StaghornCoralShape s, float k)
    {
        d = Normalize(new Vector3(d.x * (1f - s.upwardBias), d.y * (1f - s.upwardBias) + s.upwardBias, d.z * (1f - s.upwardBias)));
        float minY = s.minUp;
        float needed = length > 1e-5f ? (s.minEndHeight * k - start.y) / length : 1f;
        if (needed > minY) minY = needed;
        if (d.y >= minY) return d;
        if (minY >= 1f) return Vector3.up;
        float h = Mathf.Sqrt(d.x * d.x + d.z * d.z);
        if (h < 1e-6f) return Vector3.up;
        float xz = Mathf.Sqrt(1f - minY * minY);
        return new Vector3(d.x / h * xz, minY, d.z / h * xz);
    }

    private static Vector3 Normalize(Vector3 d)
    {
        float m = Mathf.Sqrt(d.x * d.x + d.y * d.y + d.z * d.z);
        return m < 1e-6f ? Vector3.up : new Vector3(d.x / m, d.y / m, d.z / m);
    }

    private static List<CoralBranch> SortByLevel(List<CoralBranch> raw)
    {
        var order = new int[raw.Count];
        for (int i = 0; i < order.Length; i++) order[i] = i;
        Array.Sort(order, (a, b) =>
        {
            int c = raw[a].Level.CompareTo(raw[b].Level);
            return c != 0 ? c : a.CompareTo(b);
        });

        var newIndex = new int[raw.Count];
        for (int i = 0; i < order.Length; i++) newIndex[order[i]] = i;

        var sorted = new List<CoralBranch>(raw.Count);
        for (int i = 0; i < order.Length; i++)
        {
            CoralBranch b = raw[order[i]];
            sorted.Add(new CoralBranch(b.Start, b.Direction, b.Length, b.StartRadius, b.EndRadius, b.Level,
                b.ParentIndex < 0 ? -1 : newIndex[b.ParentIndex], b.IsTip));
        }
        return sorted;
    }
}
