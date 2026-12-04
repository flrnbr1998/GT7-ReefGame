using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class StaghornCoralTests
{
    private static readonly StaghornCoralShape Shape = new StaghornCoralShape();

    private static void Build(List<CoralBranch> sk, float growth, out List<Vector3> v, out List<Vector3> n,
        out List<Color> c, out List<int> t)
    {
        v = new List<Vector3>(); n = new List<Vector3>(); c = new List<Color>(); t = new List<int>();
        StaghornMesh.Build(sk, Shape, growth, v, n, c, t);
    }

    [Test]
    public void SameSeed_SameSkeleton_OtherSeed_Differs()
    {
        var a = StaghornSkeleton.Generate(Shape, 5);
        var b = StaghornSkeleton.Generate(Shape, 5);
        var c = StaghornSkeleton.Generate(Shape, 6);
        Assert.AreEqual(a.Count, b.Count);
        for (int i = 0; i < a.Count; i++)
        {
            Assert.AreEqual(a[i].Direction, b[i].Direction);
            Assert.AreEqual(a[i].Length, b[i].Length);
            Assert.AreEqual(a[i].ParentIndex, b[i].ParentIndex);
        }
        bool differs = a.Count != c.Count;
        for (int i = 0; !differs && i < a.Count; i++) differs = a[i].Direction != c[i].Direction;
        Assert.IsTrue(differs);
    }

    [Test]
    public void Structure_StemsDirectionsAndLinks()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            var sk = StaghornSkeleton.Generate(Shape, seed);
            int stems = sk.Count(b => b.Level == 0);
            Assert.GreaterOrEqual(stems, Shape.stemCountMin, "seed " + seed);
            Assert.LessOrEqual(stems, Shape.stemCountMax, "seed " + seed);
            Assert.LessOrEqual(sk.Count, 400, "seed " + seed);

            for (int i = 0; i < sk.Count; i++)
            {
                var b = sk[i];
                Assert.AreEqual(1f, b.Direction.magnitude, 1e-3f);
                Assert.GreaterOrEqual(b.Direction.y, Shape.minUp - 1e-4f);
                if (i > 0) Assert.GreaterOrEqual(b.Level, sk[i - 1].Level);
                if (b.ParentIndex >= 0)
                {
                    Assert.Less(b.ParentIndex, i);
                    Assert.AreEqual(0f, (sk[b.ParentIndex].End - b.Start).magnitude, 1e-4f);
                    Assert.AreEqual(sk[b.ParentIndex].Level + 1, b.Level);
                    Assert.LessOrEqual(b.StartRadius, sk[b.ParentIndex].EndRadius + 1e-5f);
                }
                else
                {
                    Assert.AreEqual(0, b.Level);
                }
                Assert.LessOrEqual(b.EndRadius, b.StartRadius + 1e-6f);
                if (b.ParentIndex >= 0)
                    Assert.GreaterOrEqual(b.End.y, Shape.minEndHeight * Shape.overallScale - 1e-3f, "seed " + seed);
            }
        }
    }

    [Test]
    public void Size_HeightAndWidth()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            var sk = StaghornSkeleton.Generate(Shape, seed);
            float height = sk.Max(b => b.End.y);
            float width = Mathf.Max(sk.Max(b => b.End.x) - sk.Min(b => b.End.x), sk.Max(b => b.End.z) - sk.Min(b => b.End.z));
            Assert.GreaterOrEqual(height, 2.5f, "seed " + seed);
            Assert.LessOrEqual(height, 6f, "seed " + seed);
            Assert.LessOrEqual(width, 2.2f * height, "seed " + seed);
        }
    }

    [Test]
    public void Mesh_IsValid()
    {
        var sk = StaghornSkeleton.Generate(Shape, 1234);
        Build(sk, 1f, out var v, out var n, out var c, out var t);
        Assert.Greater(v.Count, 0);
        Assert.AreEqual(v.Count, n.Count);
        Assert.AreEqual(v.Count, c.Count);
        Assert.AreEqual(0, t.Count % 3);
        foreach (int i in t) Assert.IsTrue(i >= 0 && i < v.Count);
        for (int i = 0; i < v.Count; i++)
        {
            Assert.IsFalse(float.IsNaN(v[i].x + v[i].y + v[i].z));
            Assert.AreEqual(1f, n[i].magnitude, 1e-3f);
            Assert.IsTrue(c[i].r >= 0f && c[i].r <= 1f && c[i].g >= 0f && c[i].g <= 1f && c[i].b >= 0f && c[i].b <= 1f && c[i].a >= 0f && c[i].a <= 1f);
        }
        Assert.IsTrue(c.Any(x => Mathf.Approximately(x.b, 1f)), "no pale tip vertex");
        Assert.IsTrue(c.Any(x => x.b < 0.01f), "all vertices pale");
    }

    [Test]
    public void Mesh_WindingMatchesNormals()
    {
        var sk = StaghornSkeleton.Generate(Shape, 7);
        Build(sk, 1f, out var v, out var n, out _, out var t);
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
    public void Growth_VertexCountMonotonic()
    {
        var sk = StaghornSkeleton.Generate(Shape, 99);
        int previous = -1;
        foreach (float g in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f })
        {
            Build(sk, g, out var v, out _, out _, out _);
            Assert.GreaterOrEqual(v.Count, previous);
            previous = v.Count;
        }
        Assert.Greater(previous, 0);
    }
}
