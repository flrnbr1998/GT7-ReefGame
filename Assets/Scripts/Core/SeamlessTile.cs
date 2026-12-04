using System;
using UnityEngine;

// Turns a cut-out of a baked UV atlas into a tileable detail texture. Pure pixel math, rows bottom-up like
// Texture2D.GetPixels, index y * w + x.
public static class SeamlessTile
{
    public static Color[] Crop(Color[] px, int w, int h, int x, int y, int cw, int ch)
    {
        if (cw <= 0 || ch <= 0 || x < 0 || y < 0 || x + cw > w || y + ch > h)
            throw new ArgumentOutOfRangeException(nameof(x), "Crop rectangle lies outside the image.");

        var result = new Color[cw * ch];
        for (int j = 0; j < ch; j++)
            Array.Copy(px, (y + j) * w + x, result, j * cw, cw);
        return result;
    }

    public static Color[] Resample(Color[] px, int w, int h, int nw, int nh)
    {
        var result = new Color[nw * nh];
        for (int j = 0; j < nh; j++)
        {
            float fy = nh > 1 ? j * (h - 1) / (float)(nh - 1) : 0f;
            int y0 = Mathf.Min(Mathf.FloorToInt(fy), h - 1);
            int y1 = Mathf.Min(y0 + 1, h - 1);
            float ty = fy - y0;
            for (int i = 0; i < nw; i++)
            {
                float fx = nw > 1 ? i * (w - 1) / (float)(nw - 1) : 0f;
                int x0 = Mathf.Min(Mathf.FloorToInt(fx), w - 1);
                int x1 = Mathf.Min(x0 + 1, w - 1);
                float tx = fx - x0;
                Color bottom = Color.Lerp(px[y0 * w + x0], px[y0 * w + x1], tx);
                Color top = Color.Lerp(px[y1 * w + x0], px[y1 * w + x1], tx);
                result[j * nw + i] = Color.Lerp(bottom, top, ty);
            }
        }
        return result;
    }

    // The half-shifted copy has matching opposite edges; the original is faded in towards the middle, where it is
    // clean, so the visible seam of the shifted copy lies inside the original-dominated area.
    public static Color[] MakeSeamless(Color[] px, int w, int h, float blend)
    {
        if (blend <= 0f || blend >= 0.5f)
            throw new ArgumentOutOfRangeException(nameof(blend), "blend must lie in (0, 0.5).");

        float blendPx = blend * Mathf.Min(w, h);
        var result = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            int dy = Mathf.Min(y, h - 1 - y);
            int sy = (y + h / 2) % h;
            for (int x = 0; x < w; x++)
            {
                int dx = Mathf.Min(x, w - 1 - x);
                int sx = (x + w / 2) % w;
                float m = Mathf.Clamp01(Mathf.Min(dx, dy) / blendPx);
                result[y * w + x] = Color.Lerp(px[sy * w + sx], px[y * w + x], m);
            }
        }
        return result;
    }

    public static Color[] ToDetail(Color[] px)
    {
        var lum = new float[px.Length];
        double sum = 0;
        for (int i = 0; i < px.Length; i++)
        {
            lum[i] = 0.2126f * px[i].r + 0.7152f * px[i].g + 0.0722f * px[i].b;
            sum += lum[i];
        }
        float mean = (float)(sum / px.Length);
        double variance = 0;
        for (int i = 0; i < px.Length; i++)
        {
            double d = lum[i] - mean;
            variance += d * d;
        }
        float sigma = Mathf.Sqrt((float)(variance / px.Length));

        var result = new Color[px.Length];
        for (int i = 0; i < px.Length; i++)
        {
            float d = Mathf.Clamp01(0.5f + (lum[i] - mean) * 0.25f / Mathf.Max(sigma, 1e-4f));
            result[i] = new Color(d, d, d, 1f);
        }
        return result;
    }

    public static Color[] RenormalizeNormals(Color[] px)
    {
        var result = new Color[px.Length];
        for (int i = 0; i < px.Length; i++)
        {
            float x = px[i].r * 2f - 1f, y = px[i].g * 2f - 1f, z = px[i].b * 2f - 1f;
            float len = Mathf.Sqrt(x * x + y * y + z * z);
            if (len < 1e-6f) { x = 0f; y = 0f; z = 1f; }
            else { x /= len; y /= len; z /= len; }
            result[i] = new Color(x * 0.5f + 0.5f, y * 0.5f + 0.5f, z * 0.5f + 0.5f, 1f);
        }
        return result;
    }
}
