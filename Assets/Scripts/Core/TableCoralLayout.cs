using System.Collections.Generic;
using UnityEngine;

// One tabular plate. Center = middle of the top surface; the plate hangs below it by Thickness.
public readonly struct CoralTable
{
    public readonly Vector3 Center;
    public readonly float Radius;
    public readonly float ThicknessCenter;
    public readonly float ThicknessEdge;
    public readonly float LobePhase1;
    public readonly float LobePhase2;
    public readonly float LobePhase3;
    public readonly int Index;
    public readonly float Order;
    public readonly float FringeSeed;

    public CoralTable(Vector3 center, float radius, float thicknessCenter, float thicknessEdge, float lobePhase1,
        float lobePhase2, float lobePhase3, int index, float order, float fringeSeed)
    {
        Center = center;
        Radius = radius;
        ThicknessCenter = thicknessCenter;
        ThicknessEdge = thicknessEdge;
        LobePhase1 = lobePhase1;
        LobePhase2 = lobePhase2;
        LobePhase3 = lobePhase3;
        Index = index;
        Order = order;
        FringeSeed = fringeSeed;
    }
}

public readonly struct TableCoralLayoutResult
{
    public readonly CoralBranch Stalk;
    public readonly IReadOnlyList<CoralTable> Plates;

    public TableCoralLayoutResult(CoralBranch stalk, IReadOnlyList<CoralTable> plates)
    {
        Stalk = stalk;
        Plates = plates;
    }
}

public static class TableCoralLayout
{
    public static TableCoralLayoutResult Generate(TableCoralShape s, int seed)
    {
        var rng = new System.Random(seed);
        float k = s.overallScale;

        float height = Mathf.Lerp(s.stalkHeightMin, s.stalkHeightMax, (float)rng.NextDouble()) * k;
        float tilt = (float)rng.NextDouble() * s.stalkTiltMax * Mathf.Deg2Rad;
        float tiltAzimuth = (float)rng.NextDouble() * 2f * Mathf.PI;
        var dir = new Vector3(Mathf.Sin(tilt) * Mathf.Cos(tiltAzimuth), Mathf.Cos(tilt), Mathf.Sin(tilt) * Mathf.Sin(tiltAzimuth));
        var start = new Vector3(0f, -s.sinkDepth * k, 0f);
        var stalk = new CoralBranch(start, dir, height, s.stalkRadius * k, s.stalkRadius * k * 0.8f, 0, -1, false);

        Vector3 top = stalk.End;
        int count = rng.Next(s.plateCountMin, s.plateCountMax + 1);
        float azimuth0 = (float)rng.NextDouble() * 2f * Mathf.PI;
        var plates = new List<CoralTable>(count);
        float y = top.y;
        for (int i = 0; i < count; i++)
        {
            y += Mathf.Lerp(s.tierSpacingMin, s.tierSpacingMax, (float)rng.NextDouble()) * k;
            float az = azimuth0 + ((float)rng.NextDouble() * 2f - 1f) * s.tierAzimuthJitter * Mathf.Deg2Rad;
            float offset = (s.tierStepOffset + s.tierStepGrowth * i) * k;
            float radius = Mathf.Lerp(s.plateRadiusMin, s.plateRadiusMax, (float)rng.NextDouble())
                * (1f - s.plateRadiusFalloff * i) * k;
            plates.Add(new CoralTable(
                new Vector3(top.x + Mathf.Cos(az) * offset, y, top.z + Mathf.Sin(az) * offset),
                radius,
                s.plateThicknessCenter * k,
                s.plateThicknessEdge * k,
                (float)rng.NextDouble() * 2f * Mathf.PI,
                (float)rng.NextDouble() * 2f * Mathf.PI,
                (float)rng.NextDouble() * 2f * Mathf.PI,
                i,
                i / (float)Mathf.Max(1, count - 1),
                (float)rng.NextDouble() * 1000f));
        }
        return new TableCoralLayoutResult(stalk, plates);
    }

    public static float OutlineRadius(CoralTable t, float angle, float lobeAmplitude) =>
        t.Radius * (1f + lobeAmplitude * (0.5f * Mathf.Sin(2f * angle + t.LobePhase1)
            + 0.3f * Mathf.Sin(3f * angle + t.LobePhase2)
            + 0.2f * Mathf.Sin(5f * angle + t.LobePhase3)));
}
