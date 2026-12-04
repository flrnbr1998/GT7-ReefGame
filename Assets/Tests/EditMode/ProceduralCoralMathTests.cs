using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class ProceduralCoralMathTests
{
    [Test]
    public void SeedFrom_IgnoresY_AndIsStable()
    {
        Assert.AreEqual(ProceduralCoralMath.SeedFrom(new Vector3(12.34f, 1f, 56.78f)),
            ProceduralCoralMath.SeedFrom(new Vector3(12.34f, 40f, 56.78f)));
        Assert.AreNotEqual(ProceduralCoralMath.SeedFrom(new Vector3(3f, 0f, 4f)), ProceduralCoralMath.SeedFrom(new Vector3(30f, 0f, 4f)));
    }

    [Test]
    public void PerpendicularBasis_IsOrthonormalAndRightHanded()
    {
        var axes = new[]
        {
            Vector3.up, Vector3.down, Vector3.right, new Vector3(1f, 2f, 3f).normalized,
            new Vector3(-0.3f, 0.95f, 0.1f).normalized, new Vector3(0f, 0f, -1f)
        };
        foreach (Vector3 dir in axes)
        {
            ProceduralCoralMath.PerpendicularBasis(dir, out Vector3 u, out Vector3 v);
            Assert.AreEqual(1f, u.magnitude, 1e-4f);
            Assert.AreEqual(1f, v.magnitude, 1e-4f);
            Assert.AreEqual(0f, Vector3.Dot(u, v), 1e-4f);
            Assert.AreEqual(0f, Vector3.Dot(u, dir), 1e-4f);
            Assert.AreEqual(0f, Vector3.Dot(v, dir), 1e-4f);
            Assert.AreEqual(0f, (ProceduralCoralMath.Cross(u, v) - dir).magnitude, 1e-4f);
        }
    }

    [Test]
    public void RotateAround_Y90_MapsXToMinusZ_AndKeepsLength()
    {
        Vector3 r = ProceduralCoralMath.RotateAround(Vector3.right, Vector3.up, 90f);
        Assert.AreEqual(0f, (r - new Vector3(0f, 0f, -1f)).magnitude, 1e-4f);

        var v = new Vector3(0.4f, -1.2f, 2.5f);
        Vector3 w = ProceduralCoralMath.RotateAround(v, new Vector3(1f, 2f, -0.5f), 37f);
        Assert.AreEqual(v.magnitude, w.magnitude, 1e-4f);
    }

    [Test]
    public void Noise3D_IsDeterministicAndBounded()
    {
        var p = new Vector3(1.3f, -4.2f, 9.9f);
        Assert.AreEqual(ProceduralCoralMath.Noise3D(p), ProceduralCoralMath.Noise3D(p));
        for (int i = 0; i < 100; i++)
        {
            float n = ProceduralCoralMath.Noise3D(new Vector3(i * 0.37f, i * 0.11f, -i * 0.23f));
            Assert.GreaterOrEqual(n, -1.0001f);
            Assert.LessOrEqual(n, 1.0001f);
        }
    }

    [Test]
    public void Tangents_AreUnitPerpendicularToTheNormal()
    {
        var normals = new List<Vector3>
        {
            Vector3.up, Vector3.right, Vector3.down, new Vector3(1f, 2f, 3f).normalized, new Vector3(0f, 0f, -1f)
        };
        var tangents = new List<Vector4> { Vector4.one };
        ProceduralCoralMath.Tangents(normals, tangents);
        Assert.AreEqual(normals.Count, tangents.Count);
        for (int i = 0; i < normals.Count; i++)
        {
            var t = new Vector3(tangents[i].x, tangents[i].y, tangents[i].z);
            Assert.AreEqual(1f, t.magnitude, 1e-4f);
            Assert.AreEqual(0f, Vector3.Dot(t, normals[i]), 1e-4f);
            Assert.AreEqual(1f, tangents[i].w);
        }
    }
}
