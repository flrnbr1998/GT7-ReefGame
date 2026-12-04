using System;
using System.Collections.Generic;
using UnityEngine;

public static class WildCoralSkeleton
{
    // Breadth-first by level: the growth animation reveals levels in list order.
    public static List<CoralBranch> Generate(WildCoralShape s, int seed)
    {
        var rng = new System.Random(seed);
        int levels = rng.Next(s.minLevels, s.maxLevels + 1);
        float k = s.overallScale;
        var list = new List<CoralBranch>();

        float trunkLen = (s.trunkLength + ((float)rng.NextDouble() * 2f - 1f) * s.trunkLengthJitter) * k;
        float r0 = s.trunkRadius * k;
        list.Add(new CoralBranch(new Vector3(0f, -s.sinkDepth * k, 0f), Vector3.up, trunkLen, r0, r0 * s.taper,
            0, -1, levels == 0));

        for (int i = 0; i < list.Count; i++)
        {
            CoralBranch parent = list[i];
            if (parent.Level >= levels) continue;

            int children = rng.NextDouble() < s.threeWayChance ? 3 : 2;
            float twist = (float)rng.NextDouble() * 360f;
            ProceduralCoralMath.PerpendicularBasis(parent.Direction, out Vector3 u, out Vector3 v);
            int childLevel = parent.Level + 1;

            for (int c = 0; c < children; c++)
            {
                float az = (twist + c * 360f / children + ((float)rng.NextDouble() * 2f - 1f) * s.azimuthJitter) * Mathf.Deg2Rad;
                float tilt = Mathf.Lerp(s.spreadMin, s.spreadMax, (float)rng.NextDouble()) * Mathf.Deg2Rad;
                Vector3 radial = u * Mathf.Cos(az) + v * Mathf.Sin(az);
                Vector3 dir = parent.Direction * Mathf.Cos(tilt) + radial * Mathf.Sin(tilt);
                dir = ApplyUpward(dir, s.upwardBias, s.minUp);

                float len = Mathf.Lerp(s.branchLengthMin, s.branchLengthMax, (float)rng.NextDouble())
                    * Mathf.Pow(s.lengthFalloff, childLevel - 1) * k;
                float startR = parent.EndRadius * s.radiusFalloff;
                list.Add(new CoralBranch(parent.End, dir, len, startR, startR * s.taper,
                    childLevel, i, childLevel == levels));
            }
        }
        return list;
    }

    private static Vector3 ApplyUpward(Vector3 d, float bias, float minUp)
    {
        d = Normalize(new Vector3(d.x * (1f - bias), d.y * (1f - bias) + bias, d.z * (1f - bias)));
        if (d.y >= minUp) return d;
        float h = Mathf.Sqrt(d.x * d.x + d.z * d.z);
        if (h < 1e-6f) return Vector3.up;
        float xz = Mathf.Sqrt(1f - minUp * minUp);
        return new Vector3(d.x / h * xz, minUp, d.z / h * xz);
    }

    private static Vector3 Normalize(Vector3 d)
    {
        float m = Mathf.Sqrt(d.x * d.x + d.y * d.y + d.z * d.z);
        return m < 1e-6f ? Vector3.up : new Vector3(d.x / m, d.y / m, d.z / m);
    }
}
