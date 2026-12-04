using UnityEngine;
using Random = System.Random;

// Tileable caustics from periodic Worley noise.
// Draw: soft bright webs for the inventory overlay (InventoryUISprites).
// DrawEdgeField: distance to the nearest cell border for the world caustics (UnderwaterSetup). The shader
// turns it into lines itself, so line width and sharpness stay tunable at runtime and bilinear filtering
// keeps the lines crisp at any magnification.
public static class CausticsPattern
{
    // (F2 - F1) in cell widths divided by range, clamped to [0, 1]; row-major from the bottom row.
    // Keep the range just above the widest line the shader draws, so an 8-bit texture spends its precision there.
    public static float[] DrawEdgeField(int size, int cells, int seed, float range)
    {
        Vector2[,] points = CellPoints(cells, seed);
        var values = new float[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Vector2 uv = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
            values[y * size + x] = Mathf.Clamp01(EdgeDistance(uv, points) / range);
        }
        return values;
    }

    // Brightness per pixel, row-major from the bottom row, in [0, 1].
    public static float[] Draw(int size)
    {
        Vector2[,] coarse = CellPoints(5, 11);
        Vector2[,] fine = CellPoints(8, 23);
        var values = new float[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Vector2 uv = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
            float a = Web(uv, coarse, 0.16f);
            float b = Web(uv, fine, 0.10f) * 0.6f;
            values[y * size + x] = Mathf.Clamp01(Mathf.Max(a, b) + a * b);
        }
        return values;
    }

    private static Vector2[,] CellPoints(int cells, int seed)
    {
        var random = new Random(seed);
        var points = new Vector2[cells, cells];
        for (int y = 0; y < cells; y++)
        for (int x = 0; x < cells; x++)
            points[x, y] = new Vector2((x + 0.15f + 0.7f * (float)random.NextDouble()) / cells,
                                       (y + 0.15f + 0.7f * (float)random.NextDouble()) / cells);
        return points;
    }

    private static float Web(Vector2 uv, Vector2[,] points, float width)
    {
        float line = 1f - Smooth(0f, width, EdgeDistance(uv, points));
        return line * line;
    }

    // Distance to the nearest Voronoi border in cell widths (F2 - F1, wrapped on the torus).
    private static float EdgeDistance(Vector2 uv, Vector2[,] points)
    {
        int cells = points.GetLength(0);
        int cx = Mathf.FloorToInt(uv.x * cells), cy = Mathf.FloorToInt(uv.y * cells);
        float f1 = float.MaxValue, f2 = float.MaxValue;
        for (int oy = -1; oy <= 1; oy++)
        for (int ox = -1; ox <= 1; ox++)
        {
            int gx = cx + ox, gy = cy + oy;
            int wx = ((gx % cells) + cells) % cells, wy = ((gy % cells) + cells) % cells;
            // Shift the wrapped point by whole tiles so distances are measured on the torus.
            Vector2 point = points[wx, wy] + new Vector2(Mathf.Floor((float)gx / cells), Mathf.Floor((float)gy / cells));
            float d = (point - uv).magnitude;
            if (d < f1) { f2 = f1; f1 = d; }
            else if (d < f2) f2 = d;
        }
        return (f2 - f1) * cells;
    }

    // Classic smoothstep; Mathf.SmoothStep is a smoothed lerp between its first two arguments instead.
    private static float Smooth(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }
}
