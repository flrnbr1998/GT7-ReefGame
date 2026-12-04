using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class WildCoralTests
{
    private static readonly WildCoralShape Shape = new WildCoralShape();

    private static void Build(List<CoralBranch> sk, float growth, out List<Vector3> v, out List<Vector3> n, out List<int> t)
    {
        v = new List<Vector3>(); n = new List<Vector3>(); t = new List<int>();
        WildCoralMesh.Build(sk, Shape, growth, v, n, t);
    }

    [Test]
    public void SameSeed_SameSkeleton_OtherSeed_Differs()
    {
        var a = WildCoralSkeleton.Generate(Shape, 5);
        var b = WildCoralSkeleton.Generate(Shape, 5);
        var c = WildCoralSkeleton.Generate(Shape, 6);
        Assert.AreEqual(a.Count, b.Count);
        for (int i = 0; i < a.Count; i++)
        {
            Assert.AreEqual(a[i].Direction, b[i].Direction);
            Assert.AreEqual(a[i].Length, b[i].Length);
        }
        bool differs = a.Count != c.Count;
        for (int i = 0; !differs && i < a.Count; i++) differs = a[i].Direction != c[i].Direction;
        Assert.IsTrue(differs);
    }

    [Test]
    public void SeedFrom_IgnoresY_AndIsStable()
    {
        Assert.AreEqual(ProceduralCoralMath.SeedFrom(new Vector3(12.34f, 1f, 56.78f)),
            ProceduralCoralMath.SeedFrom(new Vector3(12.34f, 40f, 56.78f)));
        Assert.AreEqual(ProceduralCoralMath.SeedFrom(new Vector3(3f, 0f, 4f)), ProceduralCoralMath.SeedFrom(new Vector3(3f, 0f, 4f)));
        Assert.AreNotEqual(ProceduralCoralMath.SeedFrom(new Vector3(3f, 0f, 4f)), ProceduralCoralMath.SeedFrom(new Vector3(30f, 0f, 4f)));
    }

    [Test]
    public void Structure_CountsDirectionsAndLinks()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            var sk = WildCoralSkeleton.Generate(Shape, seed);
            int maxLevel = sk.Max(b => b.Level);
            int min = 1, max = 1, layerMin = 1, layerMax = 1;
            for (int l = 0; l < maxLevel; l++) { layerMin *= 2; layerMax *= 3; min += layerMin; max += layerMax; }
            Assert.GreaterOrEqual(sk.Count, min);
            Assert.LessOrEqual(sk.Count, max);
            Assert.GreaterOrEqual(maxLevel, Shape.minLevels);
            Assert.LessOrEqual(maxLevel, Shape.maxLevels);

            for (int i = 0; i < sk.Count; i++)
            {
                var b = sk[i];
                Assert.AreEqual(1f, b.Direction.magnitude, 1e-3f);
                Assert.GreaterOrEqual(b.Direction.y, Shape.minUp - 1e-4f);
                Assert.AreEqual(b.Level == maxLevel, b.IsTip);
                if (i > 0)
                {
                    Assert.Less(b.ParentIndex, i);
                    Assert.AreEqual(0f, (sk[b.ParentIndex].End - b.Start).magnitude, 1e-4f);
                    Assert.GreaterOrEqual(b.Level, sk[b.ParentIndex].Level);
                    Assert.GreaterOrEqual(b.Level, sk[i - 1].Level);
                }
            }
            for (int l = 1; l <= maxLevel; l++)
                Assert.Less(sk.Where(b => b.Level == l).Max(b => b.StartRadius), sk.Where(b => b.Level == l - 1).Max(b => b.StartRadius));
        }
    }

    [Test]
    public void Size_HeightAndWidth()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            var sk = WildCoralSkeleton.Generate(Shape, seed);
            float height = sk.Max(b => b.End.y);
            float minX = sk.Min(b => b.End.x), maxX = sk.Max(b => b.End.x);
            float minZ = sk.Min(b => b.End.z), maxZ = sk.Max(b => b.End.z);
            float width = Mathf.Max(maxX - minX, maxZ - minZ);
            Assert.GreaterOrEqual(height, 3f, "seed " + seed);
            Assert.LessOrEqual(height, 7f, "seed " + seed);
            Assert.LessOrEqual(width, 1.6f * height, "seed " + seed);
        }
    }

    [Test]
    public void Mesh_IsValid()
    {
        var sk = WildCoralSkeleton.Generate(Shape, 1234);
        Build(sk, 1f, out var v, out var n, out var t);
        Assert.Greater(v.Count, 0);
        Assert.AreEqual(v.Count, n.Count);
        Assert.AreEqual(0, t.Count % 3);
        foreach (int i in t) Assert.IsTrue(i >= 0 && i < v.Count);
        for (int i = 0; i < v.Count; i++)
        {
            Assert.IsFalse(float.IsNaN(v[i].x + v[i].y + v[i].z));
            Assert.AreEqual(1f, n[i].magnitude, 1e-3f);
        }
    }

    [Test]
    public void Mesh_WindingMatchesNormals()
    {
        var sk = WildCoralSkeleton.Generate(Shape, 7);
        Build(sk, 1f, out var v, out var n, out var t);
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
        var sk = WildCoralSkeleton.Generate(Shape, 99);
        Build(sk, 0f, out var v0, out _, out _);
        Assert.AreEqual(0, v0.Count);

        int previous = 0;
        foreach (float g in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f })
        {
            Build(sk, g, out var v, out _, out _);
            Assert.GreaterOrEqual(v.Count, previous);
            previous = v.Count;
        }
        Build(sk, 1f, out var full, out _, out _);
        Assert.Greater(full.Count, 0);
        Assert.Greater(full.Count, v0.Count);
    }

    [Test]
    public void LowestVertex_IsTrunkSinkDepth()
    {
        var sk = WildCoralSkeleton.Generate(Shape, 1234);
        Build(sk, 1f, out var v, out _, out _);
        Assert.AreEqual(-Shape.sinkDepth * Shape.overallScale, v.Min(p => p.y), 0.1f);
    }

    // Values measured before WildCoralMesh was moved onto CoralTubeMesh: the wild coral must stay bit-identical.
    [Test]
    public void Mesh_Seed1234_MatchesSnapshotBeforeTubeRefactor()
    {
        var sk = WildCoralSkeleton.Generate(Shape, 1234);
        Build(sk, 1f, out var v, out _, out var t);
        Assert.AreEqual(4140, v.Count);
        Assert.AreEqual(21672, t.Count);
        Assert.AreEqual(-663.62414448736865, v.Sum(p => (double)p.x), 0.05);
        Assert.AreEqual(13979.664300382137, v.Sum(p => (double)p.y), 0.05);
        Assert.AreEqual(-44.146756737563919, v.Sum(p => (double)p.z), 0.05);
    }
}
