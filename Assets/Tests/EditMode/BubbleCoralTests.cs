using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class BubbleCoralTests
{
    private static readonly BubbleCoralShape Shape = new BubbleCoralShape();

    private static void Build(List<CoralBubble> bubbles, float growth, out List<Vector3> v, out List<Vector3> n,
        out List<Color> c, out List<int> t)
    {
        v = new List<Vector3>(); n = new List<Vector3>(); c = new List<Color>(); t = new List<int>();
        BubbleCoralMesh.Build(bubbles, Shape, growth, v, n, c, t);
    }

    private static Vector3 Extent(CoralBubble b) => new Vector3(
        Mathf.Sqrt(Sq(b.AxisLong.x * b.RadiusLong) + Sq(b.AxisShort.x * b.RadiusShort) + Sq(b.AxisOut.x * b.RadiusOut)),
        Mathf.Sqrt(Sq(b.AxisLong.y * b.RadiusLong) + Sq(b.AxisShort.y * b.RadiusShort) + Sq(b.AxisOut.y * b.RadiusOut)),
        Mathf.Sqrt(Sq(b.AxisLong.z * b.RadiusLong) + Sq(b.AxisShort.z * b.RadiusShort) + Sq(b.AxisOut.z * b.RadiusOut)));

    private static float Sq(float x) => x * x;

    [Test]
    public void SameSeed_SameBubbles_OtherSeed_Differs()
    {
        var a = BubbleCoralLayout.Generate(Shape, 5);
        var b = BubbleCoralLayout.Generate(Shape, 5);
        var c = BubbleCoralLayout.Generate(Shape, 6);
        Assert.AreEqual(a.Count, b.Count);
        for (int i = 0; i < a.Count; i++)
        {
            Assert.AreEqual(a[i].Center, b[i].Center);
            Assert.AreEqual(a[i].AxisLong, b[i].AxisLong);
            Assert.AreEqual(a[i].RadiusLong, b[i].RadiusLong);
        }
        bool differs = a.Count != c.Count;
        for (int i = 0; !differs && i < a.Count; i++) differs = a[i].Center != c[i].Center;
        Assert.IsTrue(differs);
    }

    [Test]
    public void Count_IsCloseToBubbleCount()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            int count = BubbleCoralLayout.Generate(Shape, seed).Count;
            Assert.LessOrEqual(count, Shape.bubbleCount, "seed " + seed);
            Assert.GreaterOrEqual(count, 0.8f * Shape.bubbleCount, "seed " + seed);
        }
    }

    [Test]
    public void Bubbles_AxesRadiiAndRanges()
    {
        for (int seed = 0; seed < 20; seed++)
        {
            foreach (CoralBubble b in BubbleCoralLayout.Generate(Shape, seed))
            {
                Assert.AreEqual(1f, b.AxisLong.magnitude, 1e-4f);
                Assert.AreEqual(1f, b.AxisShort.magnitude, 1e-4f);
                Assert.AreEqual(1f, b.AxisOut.magnitude, 1e-4f);
                Assert.AreEqual(0f, Vector3.Dot(b.AxisLong, b.AxisShort), 1e-4f);
                Assert.AreEqual(0f, Vector3.Dot(b.AxisLong, b.AxisOut), 1e-4f);
                Assert.AreEqual(0f, Vector3.Dot(b.AxisShort, b.AxisOut), 1e-4f);

                Assert.That(b.RadiusLong, Is.InRange(Shape.longRadiusMin - 1e-4f, Shape.longRadiusMax + 1e-4f));
                Assert.That(b.RadiusShort, Is.InRange(Shape.shortRadiusMin - 1e-4f, Shape.shortRadiusMax + 1e-4f));
                Assert.That(b.RadiusOut, Is.InRange(Shape.outRadiusMin - 1e-4f, Shape.outRadiusMax + 1e-4f));
                Assert.GreaterOrEqual(b.Center.y, Shape.minCenterY - 1e-4f);
                Assert.That(b.Order, Is.InRange(0f, 1f));
                Assert.That(b.Shade, Is.InRange(0f, 1f));
            }
        }
    }

    [Test]
    public void Order_IsHigherOnTheUpperHalf()
    {
        var bubbles = BubbleCoralLayout.Generate(Shape, 1234);
        float mid = bubbles.Average(b => b.Center.y);
        float upper = bubbles.Where(b => b.Center.y >= mid).Average(b => b.Order);
        float lower = bubbles.Where(b => b.Center.y < mid).Average(b => b.Order);
        Assert.Greater(upper, lower);
    }

    [Test]
    public void Size_WidthAndHeight()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            var bubbles = BubbleCoralLayout.Generate(Shape, seed);
            float minX = bubbles.Min(b => b.Center.x - Extent(b).x), maxX = bubbles.Max(b => b.Center.x + Extent(b).x);
            float minZ = bubbles.Min(b => b.Center.z - Extent(b).z), maxZ = bubbles.Max(b => b.Center.z + Extent(b).z);
            float height = bubbles.Max(b => b.Center.y + Extent(b).y) - bubbles.Min(b => b.Center.y - Extent(b).y);
            float widthLimit = 2f * (Shape.domeRadius + Shape.longRadiusMax + 0.2f);
            Assert.LessOrEqual(maxX - minX, widthLimit, "seed " + seed);
            Assert.LessOrEqual(maxZ - minZ, widthLimit, "seed " + seed);
            Assert.That(height, Is.InRange(1.8f, 3.2f), "seed " + seed);
        }
    }

    [Test]
    public void Mesh_IsValid()
    {
        Build(BubbleCoralLayout.Generate(Shape, 1234), 1f, out var v, out var n, out var c, out var t);
        Assert.Greater(v.Count, 0);
        Assert.AreEqual(v.Count, n.Count);
        Assert.AreEqual(v.Count, c.Count);
        Assert.AreEqual(0, t.Count % 3);
        foreach (int i in t) Assert.IsTrue(i >= 0 && i < v.Count);
        for (int i = 0; i < v.Count; i++)
        {
            Assert.IsFalse(float.IsNaN(v[i].x + v[i].y + v[i].z));
            Assert.AreEqual(1f, n[i].magnitude, 1e-3f);
            Assert.That(c[i].r, Is.InRange(0f, 1f));
            Assert.That(c[i].g, Is.InRange(0f, 1f));
            Assert.That(c[i].b, Is.InRange(0f, 1f));
            Assert.That(c[i].a, Is.InRange(0f, 1f));
        }
    }

    [Test]
    public void Mesh_WindingMatchesNormals()
    {
        Build(BubbleCoralLayout.Generate(Shape, 7), 1f, out var v, out var n, out _, out var t);
        int checkedCount = 0, wrong = 0;
        for (int i = 0; i < t.Count; i += 3)
        {
            Vector3 a = v[t[i]], b = v[t[i + 1]], cc = v[t[i + 2]];
            Vector3 g = ProceduralCoralMath.Cross(b - a, cc - a);
            if (g.magnitude < 1e-6f) continue;
            checkedCount++;
            if (Vector3.Dot(g, n[t[i]] + n[t[i + 1]] + n[t[i + 2]]) <= 0f) wrong++;
        }
        Assert.Greater(checkedCount, 0);
        Assert.AreEqual(0, wrong);
    }

    [Test]
    public void Growth_VertexCountMonotonic_AndOnlyCoreAtZero()
    {
        var bubbles = BubbleCoralLayout.Generate(Shape, 99);
        Build(bubbles, 0f, out var core, out _, out _, out _);
        int coreVertices = (Shape.coreLatitudeSegments + 1) * Shape.coreLongitudeSegments;
        Assert.AreEqual(coreVertices, core.Count);

        int previous = 0;
        foreach (float g in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f })
        {
            Build(bubbles, g, out var v, out _, out _, out _);
            Assert.GreaterOrEqual(v.Count, previous);
            previous = v.Count;
        }
        int perBubble = (Shape.bubbleLatitudeSegments + 1) * Shape.bubbleLongitudeSegments;
        Assert.AreEqual(coreVertices + bubbles.Count * perBubble, previous);
    }
}
