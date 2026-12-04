using UnityEngine;

// Rendered item icons are cropped to their visible pixels and centred in a square, so thin or
// small objects fill the icon instead of floating in a frame sized for their bounding sphere.
// Pure pixel maths so the editor icon renderer stays thin and this part is testable.
public static class IconFraming
{
    public const byte DefaultAlphaThreshold = 8;

    public static bool TryFindAlphaBounds(Color32[] pixels, int width, int height, byte threshold, out RectInt bounds)
    {
        int minX = width, minY = height, maxX = -1, maxY = -1;
        for (int y = 0; y < height; y++)
        {
            int row = y * width;
            for (int x = 0; x < width; x++)
            {
                if (pixels[row + x].a <= threshold) continue;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }

        if (maxX < 0)
        {
            bounds = default;
            return false;
        }
        bounds = new RectInt(minX, minY, maxX - minX + 1, maxY - minY + 1);
        return true;
    }

    public static bool IsBlank(Color32[] pixels, byte threshold)
    {
        if (pixels == null) return true;
        for (int i = 0; i < pixels.Length; i++)
            if (pixels[i].a > threshold) return false;
        return true;
    }

    // Opaque geometry on two backgrounds: where the colour does not change, the pixel is covered.
    // Colour comes from the black render (coverage-weighted), so it is divided by coverage again.
    public static Color32[] RecoverAlpha(Color32[] onBlack, Color32[] onWhite)
    {
        var result = new Color32[onBlack.Length];
        for (int i = 0; i < onBlack.Length; i++)
        {
            Color32 b = onBlack[i], w = onWhite[i];
            int diff = Mathf.Max(w.r - b.r, Mathf.Max(w.g - b.g, w.b - b.b));
            float coverage = Mathf.Clamp01(1f - diff / 255f);
            if (coverage <= 0.01f)
            {
                result[i] = new Color32(0, 0, 0, 0);
                continue;
            }
            result[i] = new Color(
                Mathf.Clamp01(b.r / 255f / coverage), Mathf.Clamp01(b.g / 255f / coverage), Mathf.Clamp01(b.b / 255f / coverage), coverage);
        }
        return result;
    }

    // margin is the share of the side left empty on each edge; the square may reach past the image.
    public static Rect SquareAround(RectInt content, float margin)
    {
        float fill = Mathf.Max(1f - 2f * Mathf.Clamp01(margin), 0.01f);
        float side = Mathf.Max(content.width, content.height) / fill;
        Vector2 center = content.center;
        return new Rect(center.x - side * 0.5f, center.y - side * 0.5f, side, side);
    }

    // Averages premultiplied taps (no dark fringes at the silhouette); outside the image is transparent.
    public static Color32[] Resample(Color32[] pixels, int width, int height, Rect source, int resolution)
    {
        var result = new Color32[resolution * resolution];
        float step = source.width / resolution;
        int taps = Mathf.Clamp(Mathf.CeilToInt(step), 1, 8);

        for (int y = 0; y < resolution; y++)
        for (int x = 0; x < resolution; x++)
        {
            Vector4 sum = Vector4.zero;
            for (int ty = 0; ty < taps; ty++)
            for (int tx = 0; tx < taps; tx++)
            {
                float sx = source.x + (x + (tx + 0.5f) / taps) * step;
                float sy = source.y + (y + (ty + 0.5f) / taps) * step;
                sum += SampleBilinearPremultiplied(pixels, width, height, sx, sy);
            }
            sum /= taps * taps;
            result[y * resolution + x] = Unpremultiply(sum);
        }
        return result;
    }

    private static Vector4 SampleBilinearPremultiplied(Color32[] pixels, int width, int height, float x, float y)
    {
        float fx = x - 0.5f, fy = y - 0.5f;
        int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
        float wx = fx - x0, wy = fy - y0;
        return Vector4.Lerp(
            Vector4.Lerp(Fetch(pixels, width, height, x0, y0), Fetch(pixels, width, height, x0 + 1, y0), wx),
            Vector4.Lerp(Fetch(pixels, width, height, x0, y0 + 1), Fetch(pixels, width, height, x0 + 1, y0 + 1), wx),
            wy);
    }

    private static Vector4 Fetch(Color32[] pixels, int width, int height, int x, int y)
    {
        if (x < 0 || y < 0 || x >= width || y >= height) return Vector4.zero;
        Color32 c = pixels[y * width + x];
        float a = c.a / 255f;
        return new Vector4(c.r / 255f * a, c.g / 255f * a, c.b / 255f * a, a);
    }

    private static Color32 Unpremultiply(Vector4 c)
    {
        if (c.w <= 0f) return new Color32(0, 0, 0, 0);
        return new Color(c.x / c.w, c.y / c.w, c.z / c.w, c.w);
    }
}
