using System;
using System.Collections.Generic;
using UnityEngine;

// Tube and cap building blocks shared by the branching procedural corals (WildCoralMesh, StaghornMesh).
// colors/colorAt are optional: with colors == null no vertex colors are written.
public static class CoralTubeMesh
{
    public static void AddStrips(int first, int rings, int n, List<int> tris)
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

    // latitude from latFrom*90 to latTo*90 degrees around the axis dir (0 = equator, 1 = pole).
    public static void AddCap(Vector3 center, Vector3 dir, Vector3 u, Vector3 v, float radius, float latFrom,
        float latTo, int stacks, int n, List<Vector3> vertices, List<Vector3> normals, List<int> tris,
        List<Color> colors = null, Func<Vector3, Color> colorAt = null)
    {
        int first = vertices.Count;
        int rings = stacks + 1;
        for (int j = 0; j < rings; j++)
        {
            float lat = Mathf.Lerp(latFrom, latTo, (float)j / stacks) * Mathf.PI * 0.5f;
            float sin = Mathf.Sin(lat);
            float cos = Mathf.Cos(lat);
            for (int k = 0; k < n; k++)
            {
                float a = k * 2f * Mathf.PI / n;
                Vector3 radial = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                Vector3 nrm = dir * sin + radial * cos;
                Vector3 p = center + nrm * radius;
                vertices.Add(p);
                normals.Add(nrm);
                if (colors != null) colors.Add(colorAt != null ? colorAt(p) : Color.white);
            }
        }
        AddStrips(first, rings, n, tris);
    }
}
