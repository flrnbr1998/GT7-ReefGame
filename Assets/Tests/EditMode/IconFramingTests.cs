using NUnit.Framework;
using UnityEngine;

public class IconFramingTests
{
    private static readonly Color32 Clear = new Color32(0, 0, 0, 0);
    private static readonly Color32 Red = new Color32(255, 0, 0, 255);

    private static Color32[] Image(int width, int height, RectInt filled, Color32 color)
    {
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
            pixels[y * width + x] = filled.Contains(new Vector2Int(x, y)) ? color : Clear;
        return pixels;
    }

    [Test]
    public void TryFindAlphaBounds_FindsTinyObjectInLargeFrame()
    {
        Color32[] pixels = Image(256, 256, new RectInt(77, 143, 8, 6), Red);

        Assert.IsTrue(IconFraming.TryFindAlphaBounds(pixels, 256, 256, IconFraming.DefaultAlphaThreshold, out RectInt bounds));
        Assert.AreEqual(new RectInt(77, 143, 8, 6), bounds);
    }

    [Test]
    public void TryFindAlphaBounds_IgnoresPixelsAtOrBelowThreshold()
    {
        Color32[] pixels = Image(16, 16, new RectInt(2, 2, 4, 4), new Color32(255, 255, 255, 8));

        Assert.IsFalse(IconFraming.TryFindAlphaBounds(pixels, 16, 16, 8, out _));
    }

    [Test]
    public void SquareAround_IsSquareCentredAndKeepsMargin()
    {
        Rect square = IconFraming.SquareAround(new RectInt(10, 40, 80, 20), 0.1f);

        Assert.AreEqual(100f, square.width, 1e-4f);
        Assert.AreEqual(100f, square.height, 1e-4f);
        Assert.AreEqual(50f, square.center.x, 1e-4f);
        Assert.AreEqual(50f, square.center.y, 1e-4f);
    }

    [Test]
    public void Resample_ThinObjectFillsIconAlongItsLongSide()
    {
        // A 9×3 straw in a 256² render: after cropping it spans the icon minus the margin.
        Color32[] pixels = Image(256, 256, new RectInt(77, 145, 9, 3), Red);
        IconFraming.TryFindAlphaBounds(pixels, 256, 256, IconFraming.DefaultAlphaThreshold, out RectInt content);
        Rect crop = IconFraming.SquareAround(content, 0.08f);

        Color32[] icon = IconFraming.Resample(pixels, 256, 256, crop, 64);

        Assert.IsTrue(IconFraming.TryFindAlphaBounds(icon, 64, 64, 128, out RectInt iconBounds));
        Assert.GreaterOrEqual(iconBounds.width, 50);
        Assert.LessOrEqual(iconBounds.xMin, 8);
        Assert.GreaterOrEqual(iconBounds.xMax, 56);
    }

    [Test]
    public void Resample_OutsideTheSourceIsTransparentAndEdgesKeepColour()
    {
        Color32[] pixels = Image(8, 8, new RectInt(0, 0, 8, 8), Red);

        Color32[] icon = IconFraming.Resample(pixels, 8, 8, new Rect(-8f, 0f, 16f, 16f), 16);

        Assert.AreEqual(0, icon[4 * 16 + 1].a);
        Color32 edge = icon[4 * 16 + 8];
        Assert.Greater(edge.a, 0);
        Assert.AreEqual(255, edge.r);
        Assert.AreEqual(0, edge.g);
    }
}
