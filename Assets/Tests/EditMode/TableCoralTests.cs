using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class TableCoralTests
{
    private static readonly TableCoralShape Shape = new TableCoralShape();

    private static void Build(TableCoralLayoutResult l, float growth, out List<Vector3> v, out List<Vector3> n,
        out List<Color> c, out List<Vector2> uv, out List<int> t)
    {
        v = new List<Vector3>(); n = new List<Vector3>(); c = new List<Color>(); uv = new List<Vector2>(); t = new List<int>();
        TableCoralMesh.Build(l, Shape, growth, v, n, c, uv, t);
    }

    [Test]
    public void SameSeed_SameLayout_OtherSeed_Differs()
    {
        var a = TableCoralLayout.Generate(Shape, 5);
        var b = TableCoralLayout.Generate(Shape, 5);
        var c = TableCoralLayout.Generate(Shape, 6);
        Assert.AreEqual(a.Plates.Count, b.Plates.Count);
        Assert.AreEqual(a.Stalk.Direction, b.Stalk.Direction);
        for (int i = 0; i < a.Plates.Count; i++)
        {
            Assert.AreEqual(a.Plates[i].Center, b.Plates[i].Center);
            Assert.AreEqual(a.Plates[i].Radius, b.Plates[i].Radius);
            Assert.AreEqual(a.Plates[i].FringeSeed, b.Plates[i].FringeSeed);
        }
        bool differs = a.Plates.Count != c.Plates.Count || a.Plates[0].Center != c.Plates[0].Center;
        Assert.IsTrue(differs);
    }

    [Test]
    public void Layout_PlatesRiseAndStep()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            var l = TableCoralLayout.Generate(Shape, seed);
            Assert.GreaterOrEqual(l.Plates.Count, Shape.plateCountMin, "seed " + seed);
            Assert.LessOrEqual(l.Plates.Count, Shape.plateCountMax, "seed " + seed);
            Vector3 top = l.Stalk.End;
            for (int i = 0; i < l.Plates.Count; i++)
            {
                CoralTable p = l.Plates[i];
                if (i > 0) Assert.Greater(p.Center.y, l.Plates[i - 1].Center.y, "seed " + seed);
                float factor = 1f - Shape.plateRadiusFalloff * i;
                Assert.LessOrEqual(p.Radius, Shape.plateRadiusMax * factor + 1e-4f, "seed " + seed);
                Assert.GreaterOrEqual(p.Radius, Shape.plateRadiusMin * factor - 1e-4f, "seed " + seed);
                float offset = new Vector2(p.Center.x - top.x, p.Center.z - top.z).magnitude;
                Assert.GreaterOrEqual(offset, Shape.tierStepOffset * Shape.overallScale - 1e-4f, "seed " + seed);
            }
        }
    }

    [Test]
    public void OutlineRadius_StaysWithinLobeAmplitude()
    {
        var l = TableCoralLayout.Generate(Shape, 42);
        foreach (CoralTable p in l.Plates)
        {
            for (int i = 0; i < 360; i++)
            {
                float r = TableCoralLayout.OutlineRadius(p, i * Mathf.Deg2Rad, Shape.lobeAmplitude);
                Assert.GreaterOrEqual(r, p.Radius * (1f - Shape.lobeAmplitude) - 1e-4f);
                Assert.LessOrEqual(r, p.Radius * (1f + Shape.lobeAmplitude) + 1e-4f);
            }
        }
    }

    [Test]
    public void Size_HeightAndWidth()
    {
        float maxOffset = Shape.stalkHeightMax * Mathf.Sin(Shape.stalkTiltMax * Mathf.Deg2Rad)
            + Shape.tierStepOffset + Shape.tierStepGrowth * (Shape.plateCountMax - 1);
        float maxWidth = 2f * (Shape.plateRadiusMax * (1f + Shape.lobeAmplitude) + maxOffset + Shape.fringeLengthMax);
        for (int seed = 0; seed < 50; seed++)
        {
            Build(TableCoralLayout.Generate(Shape, seed), 1f, out var v, out _, out _, out _, out _);
            float height = v.Max(p => p.y) - v.Min(p => p.y);
            float width = Mathf.Max(v.Max(p => p.x) - v.Min(p => p.x), v.Max(p => p.z) - v.Min(p => p.z));
            Assert.GreaterOrEqual(height, 1.8f, "seed " + seed);
            Assert.LessOrEqual(height, 4f, "seed " + seed);
            Assert.LessOrEqual(width, maxWidth, "seed " + seed);
        }
    }

    [Test]
    public void Mesh_IsValid()
    {
        Build(TableCoralLayout.Generate(Shape, 1234), 1f, out var v, out var n, out var c, out var uv, out var t);
        Assert.Greater(v.Count, 0);
        Assert.AreEqual(v.Count, n.Count);
        Assert.AreEqual(v.Count, c.Count);
        Assert.AreEqual(v.Count, uv.Count);
        Assert.AreEqual(0, t.Count % 3);
        foreach (int i in t) Assert.IsTrue(i >= 0 && i < v.Count);
        for (int i = 0; i < v.Count; i++)
        {
            Assert.IsFalse(float.IsNaN(v[i].x + v[i].y + v[i].z));
            Assert.IsFalse(float.IsNaN(uv[i].x + uv[i].y));
            Assert.AreEqual(1f, n[i].magnitude, 1e-3f);
            Assert.IsTrue(c[i].r >= 0f && c[i].r <= 1f && c[i].g >= 0f && c[i].g <= 1f && c[i].b >= 0f && c[i].b <= 1f && c[i].a >= 0f && c[i].a <= 1f);
        }
        Assert.IsTrue(c.Any(x => Mathf.Approximately(x.b, 1f)), "no pale rim vertex");
        Assert.IsTrue(c.Any(x => x.b < 0.01f), "all vertices pale");
    }

    [Test]
    public void Mesh_TopSurfaceFacesUp()
    {
        for (int seed = 0; seed < 10; seed++)
        {
            Build(TableCoralLayout.Generate(Shape, seed), 1f, out var v, out var n, out var c, out _, out _);
            int top = 0;
            for (int i = 0; i < v.Count; i++)
            {
                if (!Mathf.Approximately(c[i].g, 1f) || c[i].b >= 1f) continue;
                top++;
                Assert.Greater(n[i].y, 0.5f, "seed " + seed + " vertex " + i);
            }
            Assert.Greater(top, 0);
        }
    }

    [Test]
    public void Mesh_WindingMatchesNormals()
    {
        Build(TableCoralLayout.Generate(Shape, 7), 1f, out var v, out var n, out _, out _, out var t);
        int checkedCount = 0, wrong = 0;
        for (int i = 0; i < t.Count; i += 3)
        {
            Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
            Vector3 g = ProceduralCoralMath.Cross(b - a, c - a);
            if (g.magnitude < 1e-6f) continue;
            checkedCount++;
            if (Vector3.Dot(g, n[t[i]] + n[t[i + 1]] + n[t[i + 2]]) <= 0f) wrong++;
        }
        Assert.Greater(checkedCount, 0);
        Assert.AreEqual(0, wrong);
    }

    [Test]
    public void Growth_VertexCountMonotonic_AndEmptyAtZero()
    {
        var l = TableCoralLayout.Generate(Shape, 99);
        Build(l, 0f, out var v0, out _, out _, out _, out _);
        Assert.AreEqual(0, v0.Count);
        int previous = 0;
        foreach (float g in new[] { 0.25f, 0.5f, 0.75f, 1f })
        {
            Build(l, g, out var v, out _, out _, out _, out _);
            Assert.GreaterOrEqual(v.Count, previous);
            previous = v.Count;
        }
        Assert.Greater(previous, 0);
    }

    [Test]
    public void Rebuild_IsDeterministic()
    {
        var l = TableCoralLayout.Generate(Shape, 3);
        Build(l, 1f, out var v1, out _, out _, out _, out var t1);
        Build(l, 1f, out var v2, out _, out _, out _, out var t2);
        Assert.AreEqual(v1.Count, v2.Count);
        Assert.AreEqual(t1.Count, t2.Count);
        for (int i = 0; i < v1.Count; i++) Assert.AreEqual(v1[i], v2[i]);
    }

    [Test]
    public void DisplayName_IsTischkoralle()
    {
        Assert.AreEqual("Tischkoralle", CoralTypeNames.DisplayName(CoralType.TreeCoral));
    }
}
