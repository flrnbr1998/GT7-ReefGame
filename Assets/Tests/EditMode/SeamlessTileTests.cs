using System;
using NUnit.Framework;
using UnityEngine;

public class SeamlessTileTests
{
    private static Color[] TestImage(int w, int h)
    {
        var rng = new System.Random(7);
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float r = x / (float)(w - 1);
                float g = y / (float)(h - 1);
                float n = (float)rng.NextDouble() * 0.03f;
                px[y * w + x] = new Color(Mathf.Clamp01(r + n), Mathf.Clamp01(g + n), Mathf.Clamp01(0.5f + n), 1f);
            }
        return px;
    }

    [Test]
    public void Crop_ReturnsTheRequestedPixels()
    {
        var px = new Color[4 * 3];
        for (int i = 0; i < px.Length; i++) px[i] = new Color(i, 0f, 0f, 1f);
        Color[] c = SeamlessTile.Crop(px, 4, 3, 1, 1, 2, 2);
        Assert.AreEqual(4, c.Length);
        Assert.AreEqual(5f, c[0].r);
        Assert.AreEqual(6f, c[1].r);
        Assert.AreEqual(9f, c[2].r);
        Assert.AreEqual(10f, c[3].r);
    }

    [Test]
    public void Crop_OutsideTheImage_Throws()
    {
        var px = new Color[16];
        Assert.Throws<ArgumentOutOfRangeException>(() => SeamlessTile.Crop(px, 4, 4, 3, 0, 2, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => SeamlessTile.Crop(px, 4, 4, 0, 3, 2, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => SeamlessTile.Crop(px, 4, 4, -1, 0, 2, 2));
    }

    [Test]
    public void Resample_HasTheNewSize_AndKeepsTheCorners()
    {
        var px = TestImage(10, 6);
        Color[] r = SeamlessTile.Resample(px, 10, 6, 7, 9);
        Assert.AreEqual(63, r.Length);
        Assert.AreEqual(px[0].r, r[0].r, 1e-5f);
        Assert.AreEqual(px[9].r, r[6].r, 1e-5f);
        Assert.AreEqual(px[5 * 10].g, r[8 * 7].g, 1e-5f);
        Assert.AreEqual(px[5 * 10 + 9].g, r[8 * 7 + 6].g, 1e-5f);
    }

    [Test]
    public void MakeSeamless_OppositeEdgesMatch()
    {
        const int w = 64, h = 64;
        Color[] s = SeamlessTile.MakeSeamless(TestImage(w, h), w, h, 0.25f);
        for (int y = 0; y < h; y++)
            AssertClose(s[y * w], s[y * w + w - 1]);
        for (int x = 0; x < w; x++)
            AssertClose(s[x], s[(h - 1) * w + x]);
    }

    [Test]
    public void MakeSeamless_KeepsTheOriginalInTheMiddle()
    {
        const int w = 64, h = 64;
        Color[] px = TestImage(w, h);
        Color[] s = SeamlessTile.MakeSeamless(px, w, h, 0.25f);
        AssertClose(px[(h / 2) * w + w / 2], s[(h / 2) * w + w / 2], 1e-5f);
    }

    [Test]
    public void MakeSeamless_InvalidBlend_Throws()
    {
        var px = TestImage(8, 8);
        Assert.Throws<ArgumentOutOfRangeException>(() => SeamlessTile.MakeSeamless(px, 8, 8, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => SeamlessTile.MakeSeamless(px, 8, 8, 0.5f));
    }

    [Test]
    public void ToDetail_IsCenteredAndInRange()
    {
        Color[] d = SeamlessTile.ToDetail(TestImage(32, 32));
        float sum = 0f;
        foreach (Color c in d)
        {
            Assert.GreaterOrEqual(c.r, 0f);
            Assert.LessOrEqual(c.r, 1f);
            Assert.AreEqual(c.r, c.g);
            Assert.AreEqual(c.r, c.b);
            sum += c.r;
        }
        Assert.AreEqual(0.5f, sum / d.Length, 0.02f);
    }

    [Test]
    public void ToDetail_ConstantImage_IsMiddleGrey()
    {
        var px = new Color[16];
        for (int i = 0; i < px.Length; i++) px[i] = new Color(0.3f, 0.6f, 0.9f, 1f);
        foreach (Color c in SeamlessTile.ToDetail(px)) Assert.AreEqual(0.5f, c.r, 1e-4f);
    }

    [Test]
    public void RenormalizeNormals_ProducesUnitVectors()
    {
        var px = new[] { new Color(0.8f, 0.3f, 0.6f, 1f), new Color(0.5f, 0.5f, 0.5f, 1f), new Color(0.2f, 0.9f, 0.9f, 1f) };
        Color[] r = SeamlessTile.RenormalizeNormals(px);
        foreach (Color c in r)
        {
            var n = new Vector3(c.r * 2f - 1f, c.g * 2f - 1f, c.b * 2f - 1f);
            Assert.AreEqual(1f, n.magnitude, 1e-3f);
        }
        Assert.AreEqual(0.5f, r[1].r, 1e-4f);
        Assert.AreEqual(0.5f, r[1].g, 1e-4f);
        Assert.AreEqual(1f, r[1].b, 1e-4f);
    }

    private static void AssertClose(Color a, Color b, float tolerance = 0.05f)
    {
        Assert.AreEqual(a.r, b.r, tolerance);
        Assert.AreEqual(a.g, b.g, tolerance);
        Assert.AreEqual(a.b, b.b, tolerance);
    }
}
