using System;
using System.IO;
using UnityEditor;
using UnityEngine;

// Draws every inventory ornament procedurally (signed distance fields, anti-aliased) so the project needs no
// external asset pack. Most sprites are white and tinted by the InventoryTheme colours at runtime; the few
// two-tone ones (panel gradient, key cap) bake the theme colours in — re-run after changing those.
public static class InventoryUISprites
{
    public const string Folder    = "Assets/Sprites/InventoryUI";
    public const string ThemePath = "Assets/Settings/InventoryTheme.asset";

    [MenuItem("Riff/Generate Inventory UI Sprites")]
    public static void GenerateFromMenu()
    {
        InventoryTheme theme = Generate();
        Selection.activeObject = theme;
        Debug.Log($"[InventoryUISprites] Sprites written to {Folder}, theme at {ThemePath}.");
    }

    public static InventoryTheme Generate()
    {
        Directory.CreateDirectory(Folder);
        InventoryTheme theme = LoadOrCreateTheme();

        theme.frame            = Save("Frame", DrawFrame(), 24);
        theme.card9            = Save("Card", DrawRounded(32, 8f), 10);
        theme.fill             = Save("Fill", Solid(8, 8), 0);
        theme.keyCapSprite     = Save("KeyCap", DrawKeyCap(theme), 10);
        theme.dividerLine      = Save("DividerLine", DrawPearlString(), 0, TextureWrapMode.Repeat);
        theme.dividerOrnament  = Save("DividerOrnament", DrawDividerOrnament(), 0);
        theme.kelp             = Save("Kelp", DrawKelp(), 0);
        theme.bubble           = Save("Bubble", DrawBubble(), 0);
        theme.worldShadeSprite = Save("WorldShade", DrawWorldShade(), 0);
        theme.panelGradient    = Save("PanelGradient", DrawPanelGradient(theme), 0);
        theme.iconOverview     = Save("Icon_Shell", DrawShell(128), 0);
        theme.iconReef         = Save("Icon_Coral", DrawCoral(128), 0);
        theme.iconMap          = Save("Icon_Compass", DrawCompass(128), 0);
        theme.iconQuestLog     = Save("Icon_Scroll", DrawScroll(128), 0);
        theme.iconUnlock       = Save("Icon_Unlock", DrawPadlock(64), 0);
        theme.iconCheck        = Save("Icon_Check", DrawCheck(64), 0);
        theme.iconCollection   = Save("Icon_NetBag", DrawNetBag(128), 0);
        theme.iconCategoryAll  = Save("Icon_All", DrawAllTiles(64), 0);
        theme.iconCategoryTrash = Save("Icon_Bottle", DrawBottle(64), 0);
        theme.slotBackgroundSprite = Save("SlotBackground", DrawRounded(32, 6f), 10);
        theme.slotFrame        = Save("SlotFrame", DrawSlotFrame(), 12);
        theme.badge            = Save("Badge", DrawBadge(), 10);
        theme.categoryDisc     = Save("CategoryDisc", DrawCategoryDisc(64), 0);
        theme.categoryRing     = Save("CategoryRing", DrawCategoryRing(64), 0);
        theme.diamondOrnament  = Save("DiamondOrnament", DrawDiamond(32), 0);
        theme.iconExpand       = Save("Icon_Expand", DrawExpand(64), 0);
        theme.compassBar       = Save("CompassBar", DrawCompassBar(false), new Vector4(CompassBarPoint, 0f, CompassBarPoint, 0f));
        theme.compassBarFrame  = Save("CompassBarFrame", DrawCompassBar(true), new Vector4(CompassBarPoint, 0f, CompassBarPoint, 0f));
        theme.compassDot       = Save("CompassDot", DrawCompassDot(32), 0);
        theme.compassTriangle  = Save("CompassTriangle", DrawCompassTriangle(32), 0);
        theme.compassQuestActive = Save("CompassQuestActive", DrawCompassQuestActive(64), 0);
        theme.compassQuestZone = Save("CompassQuestZone", DrawCompassQuestZone(64), 0);
        theme.iconCoral        = theme.iconReef;
        theme.iconQuest        = theme.iconQuestLog;
        theme.caustics         = SaveTexture("Caustics", DrawCaustics(256));

        EditorUtility.SetDirty(theme);
        AssetDatabase.SaveAssets();
        return theme;
    }

    private static InventoryTheme LoadOrCreateTheme()
    {
        var theme = AssetDatabase.LoadAssetAtPath<InventoryTheme>(ThemePath);
        if (theme != null) return theme;

        Directory.CreateDirectory(Path.GetDirectoryName(ThemePath));
        theme = ScriptableObject.CreateInstance<InventoryTheme>();
        AssetDatabase.CreateAsset(theme, ThemePath);
        return theme;
    }

    // ── Drawing surface ───────────────────────────────────────────────────────

    private sealed class Surface
    {
        public readonly int width, height;
        public readonly Color[] pixels;

        public Surface(int width, int height)
        {
            this.width = width;
            this.height = height;
            pixels = new Color[width * height];
        }

        // Coverage = how much of the pixel lies inside the shape; 0.5 px of falloff gives clean edges.
        public void Paint(Func<Vector2, float> sdf, Color color)
        {
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float coverage = Mathf.Clamp01(0.5f - sdf(new Vector2(x + 0.5f, y + 0.5f)));
                if (coverage <= 0f) continue;
                int i = y * width + x;
                pixels[i] = Over(new Color(color.r, color.g, color.b, color.a * coverage), pixels[i]);
            }
        }

        public void Erase(Func<Vector2, float> sdf, float strength = 1f)
        {
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float coverage = Mathf.Clamp01(0.5f - sdf(new Vector2(x + 0.5f, y + 0.5f))) * strength;
                if (coverage <= 0f) continue;
                pixels[y * width + x].a *= 1f - coverage;
            }
        }
    }

    private static Color Over(Color top, Color bottom)
    {
        float alpha = top.a + bottom.a * (1f - top.a);
        if (alpha <= 0f) return Color.clear;
        Color rgb = (top * top.a + bottom * bottom.a * (1f - top.a)) / alpha;
        rgb.a = alpha;
        return rgb;
    }

    private static readonly Color White = Color.white;
    private static Color Grey(float value, float alpha = 1f) => new Color(value, value, value, alpha);

    // ── Signed distance functions (negative inside) ──────────────────────────

    private static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

    private static float Ring(Vector2 p, Vector2 c, float r, float thickness) =>
        Mathf.Abs((p - c).magnitude - r) - thickness * 0.5f;

    private static float Segment(Vector2 p, Vector2 a, Vector2 b, float thickness)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-5f));
        return (p - (a + ab * t)).magnitude - thickness * 0.5f;
    }

    // Tapered capsule: thickness interpolates from a to b.
    private static float Taper(Vector2 p, Vector2 a, Vector2 b, float thicknessA, float thicknessB)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-5f));
        return (p - (a + ab * t)).magnitude - Mathf.Lerp(thicknessA, thicknessB, t) * 0.5f;
    }

    private static float RoundRect(Vector2 p, Vector2 center, Vector2 half, float radius)
    {
        Vector2 q = new Vector2(Mathf.Abs(p.x - center.x), Mathf.Abs(p.y - center.y)) - half + Vector2.one * radius;
        Vector2 outside = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f));
        return outside.magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
    }

    private static float Rhombus(Vector2 p, Vector2 center, float halfWidth, float halfHeight)
    {
        float x = Mathf.Abs(p.x - center.x), y = Mathf.Abs(p.y - center.y);
        return (x * halfHeight + y * halfWidth - halfWidth * halfHeight) / Mathf.Sqrt(halfWidth * halfWidth + halfHeight * halfHeight);
    }

    private static Vector2 Rotate(Vector2 p, Vector2 center, float degrees)
    {
        float rad = degrees * Mathf.Deg2Rad, cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
        Vector2 d = p - center;
        return center + new Vector2(d.x * cos - d.y * sin, d.x * sin + d.y * cos);
    }

    // ── Frame, cards, key cap ─────────────────────────────────────────────────

    // Brass line with a fainter inner line and diving-helmet rivets in the 9-slice corners.
    private static Surface DrawFrame()
    {
        var s = new Surface(64, 64);
        Vector2 c = new Vector2(32f, 32f);
        s.Paint(p => Mathf.Abs(RoundRect(p, c, new Vector2(26f, 26f), 5f)) - 1.1f, White);
        s.Paint(p => Mathf.Abs(RoundRect(p, c, new Vector2(22f, 22f), 3f)) - 0.5f, Grey(1f, 0.35f));

        foreach (Vector2 corner in new[] { new Vector2(10f, 10f), new Vector2(54f, 10f), new Vector2(10f, 54f), new Vector2(54f, 54f) })
        {
            s.Paint(p => Circle(p, corner, 4.2f), Grey(0.55f));
            s.Paint(p => Circle(p, corner, 3.2f), Grey(0.85f));
            s.Paint(p => Circle(p, corner + new Vector2(-1f, 1f), 1.3f), White);
        }
        return s;
    }

    private static Surface DrawRounded(int size, float radius)
    {
        var s = new Surface(size, size);
        float half = size * 0.5f;
        s.Paint(p => RoundRect(p, new Vector2(half, half), new Vector2(half - 1f, half - 1f), radius), White);
        return s;
    }

    private static Surface Solid(int width, int height)
    {
        var s = new Surface(width, height);
        for (int i = 0; i < s.pixels.Length; i++) s.pixels[i] = White;
        return s;
    }

    private static Surface DrawKeyCap(InventoryTheme theme)
    {
        var s = new Surface(32, 32);
        Vector2 c = new Vector2(16f, 16f);
        s.Paint(p => RoundRect(p, c, new Vector2(15f, 15f), 6f), theme.keyCap);
        s.Paint(p => Mathf.Abs(RoundRect(p, c, new Vector2(14.5f, 14.5f), 6f)) - 0.7f, theme.brass);
        return s;
    }

    // ── Dividers ──────────────────────────────────────────────────────────────

    // One tile of a pearl string; the Image repeats it horizontally.
    private static Surface DrawPearlString()
    {
        var s = new Surface(24, 16);
        s.Paint(p => Mathf.Abs(p.y - 8f) - 0.5f, Grey(1f, 0.55f));
        Vector2 pearl = new Vector2(12f, 8f);
        s.Paint(p => Circle(p, pearl, 3.2f), Grey(0.8f));
        s.Paint(p => Circle(p, pearl + new Vector2(-1f, 1.2f), 1.1f), White);
        return s;
    }

    private static Surface DrawDividerOrnament()
    {
        var s = new Surface(96, 40);
        PaintShell(s, new Vector2(48f, 4f), 20f);
        foreach (float x in new[] { 14f, 82f })
        {
            s.Paint(p => Circle(p, new Vector2(x, 12f), 3.4f), Grey(0.8f));
            s.Paint(p => Circle(p, new Vector2(x - 1f, 13.2f), 1.1f), White);
        }
        return s;
    }

    // ── Icons ─────────────────────────────────────────────────────────────────

    // Scallop: a fan of rounded ribs above a small hinge.
    private static void PaintShell(Surface s, Vector2 hinge, float radius)
    {
        // Upper half: scalloped disk. Lower half: a wedge narrowing to the hinge.
        Vector2 center = hinge + new Vector2(0f, radius * 0.55f);
        s.Paint(p =>
        {
            Vector2 d = p - center;
            if (d.y < 0f) return Rhombus(p, center, radius, radius * 0.55f);
            float scallop = Mathf.Abs(Mathf.Sin(Mathf.Atan2(d.y, d.x) * 4.5f)) * radius * 0.06f;
            return d.magnitude - (radius - scallop);
        }, White);
        s.Paint(p => RoundRect(p, hinge + new Vector2(0f, radius * 0.08f), new Vector2(radius * 0.32f, radius * 0.12f), radius * 0.05f), White);

        for (int i = 0; i < 7; i++)
        {
            float angle = Mathf.Lerp(20f, 160f, i / 6f) * Mathf.Deg2Rad;
            Vector2 tip = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius * 0.92f;
            s.Erase(p => Segment(p, center + (tip - center) * 0.25f, tip, radius * 0.06f), 0.75f);
        }
    }

    private static Surface DrawShell(int size)
    {
        var s = new Surface(size, size);
        PaintShell(s, new Vector2(size * 0.5f, size * 0.14f), size * 0.42f);
        return s;
    }

    private static Surface DrawCoral(int size)
    {
        var s = new Surface(size, size);
        float k = size / 128f;
        Vector2 P(float x, float y) => new Vector2(x * k, y * k);
        (Vector2 a, Vector2 b, float ta, float tb)[] branches =
        {
            (P(64, 10), P(64, 58), 14, 11),
            (P(64, 58), P(40, 82), 10, 8),
            (P(40, 82), P(30, 112), 8, 6),
            (P(40, 82), P(54, 104), 7, 5),
            (P(64, 58), P(90, 88), 10, 8),
            (P(90, 88), P(98, 114), 8, 6),
            (P(90, 88), P(76, 108), 7, 5),
            (P(64, 58), P(64, 100), 8, 6),
            (P(64, 100), P(60, 118), 6, 5),
        };
        foreach ((Vector2 a, Vector2 b, float ta, float tb) in branches)
            s.Paint(p => Taper(p, a, b, ta * k, tb * k), White);
        foreach (Vector2 tip in new[] { P(30, 112), P(54, 104), P(98, 114), P(76, 108), P(60, 118) })
            s.Paint(p => Circle(p, tip, 4.5f * k), White);
        s.Paint(p => RoundRect(p, P(64, 9), P(15, 5), 5f * k), White);
        return s;
    }

    private static Surface DrawCompass(int size)
    {
        var s = new Surface(size, size);
        Vector2 c = new Vector2(size * 0.5f, size * 0.5f);
        float k = size / 128f;
        s.Paint(p => Ring(p, c, 52f * k, 5f * k), White);
        s.Paint(p => Ring(p, c, 44f * k, 1.5f * k), Grey(1f, 0.6f));
        s.Paint(p => Rhombus(Rotate(p, c, 45f), c, 6f * k, 34f * k), Grey(1f, 0.7f));
        s.Paint(p => Rhombus(Rotate(p, c, 45f), c, 34f * k, 6f * k), Grey(1f, 0.7f));
        s.Paint(p => Rhombus(p, c, 10f * k, 50f * k), White);
        s.Paint(p => Rhombus(p, c, 50f * k, 10f * k), White);
        // Northern half of the north needle hollowed so the rose reads its orientation.
        s.Erase(p => Mathf.Max(Rhombus(p, c, 6f * k, 40f * k), c.y + 6f * k - p.y), 0.8f);
        s.Erase(p => Circle(p, c, 4f * k));
        return s;
    }

    private static Surface DrawScroll(int size)
    {
        var s = new Surface(size, size);
        float k = size / 128f;
        Vector2 c = new Vector2(size * 0.5f, size * 0.5f);
        s.Paint(p => RoundRect(p, c, new Vector2(36f * k, 42f * k), 4f * k), White);
        s.Paint(p => Segment(p, new Vector2(20f * k, 106f * k), new Vector2(108f * k, 106f * k), 16f * k), White);
        s.Paint(p => Segment(p, new Vector2(20f * k, 22f * k), new Vector2(108f * k, 22f * k), 16f * k), White);
        s.Erase(p => Segment(p, new Vector2(20f * k, 106f * k), new Vector2(108f * k, 106f * k), 3f * k), 0.6f);
        s.Erase(p => Segment(p, new Vector2(20f * k, 22f * k), new Vector2(108f * k, 22f * k), 3f * k), 0.6f);
        foreach (float y in new[] { 82f, 70f, 58f, 46f })
        {
            float end = y == 46f ? 70f : 86f;
            s.Erase(p => Segment(p, new Vector2(42f * k, y * k), new Vector2(end * k, y * k), 4f * k), 0.85f);
        }
        return s;
    }

    private static Surface DrawPadlock(int size)
    {
        var s = new Surface(size, size);
        float k = size / 64f;
        s.Paint(p => RoundRect(p, new Vector2(32f * k, 22f * k), new Vector2(20f * k, 16f * k), 4f * k), White);
        // Open shackle: the right leg lifts out of the body.
        s.Paint(p => Mathf.Max(Ring(p, new Vector2(26f * k, 44f * k), 12f * k, 5f * k), 44f * k - p.y), White);
        s.Paint(p => Segment(p, new Vector2(14f * k, 44f * k), new Vector2(14f * k, 34f * k), 5f * k), White);
        s.Paint(p => Segment(p, new Vector2(38f * k, 44f * k), new Vector2(38f * k, 40f * k), 5f * k), White);
        s.Erase(p => Circle(p, new Vector2(32f * k, 24f * k), 3.5f * k));
        s.Erase(p => Segment(p, new Vector2(32f * k, 24f * k), new Vector2(32f * k, 15f * k), 3f * k));
        return s;
    }

    private static Surface DrawCheck(int size)
    {
        var s = new Surface(size, size);
        float k = size / 64f;
        s.Paint(p => Segment(p, new Vector2(12f * k, 32f * k), new Vector2(26f * k, 17f * k), 8f * k), White);
        s.Paint(p => Segment(p, new Vector2(26f * k, 17f * k), new Vector2(52f * k, 48f * k), 8f * k), White);
        return s;
    }

    // Fishing net bag: a round body with a diagonal mesh, cinched neck and a carrying loop.
    private static Surface DrawNetBag(int size)
    {
        var s = new Surface(size, size);
        float k = size / 128f;
        Vector2 body = new Vector2(64f * k, 50f * k);
        s.Paint(p => Mathf.Min(Circle(p, body, 40f * k), Rhombus(p, new Vector2(64f * k, 78f * k), 30f * k, 22f * k)), White);
        for (float offset = -120f; offset <= 120f; offset += 17f)
        {
            float o = offset * k;
            s.Erase(p => Segment(p, new Vector2(64f * k + o - 60f * k, -10f * k), new Vector2(64f * k + o + 60f * k, 110f * k), 3.2f * k), 0.85f);
            s.Erase(p => Segment(p, new Vector2(64f * k + o + 60f * k, -10f * k), new Vector2(64f * k + o - 60f * k, 110f * k), 3.2f * k), 0.85f);
        }
        s.Paint(p => Ring(p, body, 39f * k, 4f * k), White);
        s.Paint(p => RoundRect(p, new Vector2(64f * k, 92f * k), new Vector2(18f * k, 5f * k), 4f * k), White);
        s.Paint(p => Mathf.Max(Ring(p, new Vector2(64f * k, 100f * k), 16f * k, 5f * k), 100f * k - p.y), White);
        return s;
    }

    // "Enlarge": two arrows from the centre out to opposite corners, each ending in an L-shaped head.
    private static Surface DrawExpand(int size)
    {
        var s = new Surface(size, size);
        float k = size / 64f;
        float stroke = 6f * k, head = 16f * k;
        foreach ((Vector2 from, Vector2 tip) in new[]
                 {
                     (new Vector2(37f, 37f), new Vector2(54f, 54f)),
                     (new Vector2(27f, 27f), new Vector2(10f, 10f)),
                 })
        {
            Vector2 a = from * k, t = tip * k;
            float sx = Mathf.Sign(t.x - a.x), sy = Mathf.Sign(t.y - a.y);
            s.Paint(p => Segment(p, a, t, stroke), White);
            s.Paint(p => Segment(p, t, t - new Vector2(sx * head, 0f), stroke), White);
            s.Paint(p => Segment(p, t, t - new Vector2(0f, sy * head), stroke), White);
        }
        return s;
    }

    private static Surface DrawAllTiles(int size)
    {
        var s = new Surface(size, size);
        float k = size / 64f;
        foreach (Vector2 c in new[] { new Vector2(20f, 20f), new Vector2(44f, 20f), new Vector2(20f, 44f), new Vector2(44f, 44f) })
            s.Paint(p => RoundRect(p, c * k, new Vector2(9f * k, 9f * k), 3f * k), White);
        return s;
    }

    private static Surface DrawBottle(int size)
    {
        var s = new Surface(size, size);
        float k = size / 64f;
        s.Paint(p => RoundRect(p, new Vector2(32f * k, 22f * k), new Vector2(12f * k, 17f * k), 5f * k), White);
        s.Paint(p => Taper(p, new Vector2(32f * k, 38f * k), new Vector2(32f * k, 52f * k), 18f * k, 9f * k), White);
        s.Paint(p => RoundRect(p, new Vector2(32f * k, 56f * k), new Vector2(6f * k, 3.5f * k), 1.5f * k), White);
        s.Erase(p => RoundRect(p, new Vector2(32f * k, 22f * k), new Vector2(12.5f * k, 5f * k), 1f * k), 0.55f);
        return s;
    }

    // ── Collection slots, badge, category buttons ────────────────────────────

    // Thin brass line with tiny rivets in the 9-slice corners; drawn over the dark slot background.
    private static Surface DrawSlotFrame()
    {
        var s = new Surface(48, 48);
        Vector2 c = new Vector2(24f, 24f);
        s.Paint(p => Mathf.Abs(RoundRect(p, c, new Vector2(22.5f, 22.5f), 6f)) - 0.7f, White);
        foreach (Vector2 corner in new[] { new Vector2(6.5f, 6.5f), new Vector2(41.5f, 6.5f), new Vector2(6.5f, 41.5f), new Vector2(41.5f, 41.5f) })
            s.Paint(p => Circle(p, corner, 1.6f), Grey(1f, 0.8f));
        return s;
    }

    // Coin-like pill: darker inside, full-strength rim, so one tint colour reads as brass on brass.
    private static Surface DrawBadge()
    {
        var s = new Surface(32, 24);
        Vector2 c = new Vector2(16f, 12f);
        s.Paint(p => RoundRect(p, c, new Vector2(15f, 11f), 10f), White);
        s.Paint(p => RoundRect(p, c, new Vector2(13.6f, 9.6f), 8.6f), Grey(0.42f));
        return s;
    }

    private static Surface DrawCategoryDisc(int size)
    {
        var s = new Surface(size, size);
        Vector2 c = new Vector2(size * 0.5f, size * 0.5f);
        s.Paint(p => Circle(p, c, size * 0.5f - 1f), White);
        return s;
    }

    // Brass ring with four pearls at the compass points, like the porthole of a diving helmet.
    private static Surface DrawCategoryRing(int size)
    {
        var s = new Surface(size, size);
        float k = size / 64f;
        Vector2 c = new Vector2(size * 0.5f, size * 0.5f);
        s.Paint(p => Ring(p, c, 28.5f * k, 2.2f * k), White);
        s.Paint(p => Ring(p, c, 25f * k, 0.8f * k), Grey(1f, 0.4f));
        foreach (Vector2 dir in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right })
        {
            Vector2 pearl = c + dir * 28.5f * k;
            s.Paint(p => Circle(p, pearl, 2.6f * k), Grey(0.85f));
            s.Paint(p => Circle(p, pearl + new Vector2(-0.6f, 0.6f) * k, 0.9f * k), White);
        }
        return s;
    }

    // Hollow rhombus with a centre pearl, flanking the category title.
    private static Surface DrawDiamond(int size)
    {
        var s = new Surface(size, size);
        float k = size / 32f;
        Vector2 c = new Vector2(size * 0.5f, size * 0.5f);
        s.Paint(p => Rhombus(p, c, 13f * k, 9f * k), White);
        s.Erase(p => Rhombus(p, c, 9.5f * k, 6f * k));
        s.Paint(p => Circle(p, c, 2.4f * k), White);
        return s;
    }

    // ── Compass bar ───────────────────────────────────────────────────────────

    // Pixels of each pointed end; the 9-slice border, so the points never stretch with the bar width.
    private const int CompassBarPoint = 26;

    // Dark bar with pointed ends (fill) or its brass outline (frame); two sprites so each takes its own tint.
    private static Surface DrawCompassBar(bool frame)
    {
        var s = new Surface(160, 40);
        Vector2 c = new Vector2(80f, 20f);
        const float halfLength = 78f, halfHeight = 14f, point = CompassBarPoint - 4f;
        float norm = Mathf.Sqrt(point * point + halfHeight * halfHeight);
        Func<Vector2, float> bar = p =>
        {
            float dx = Mathf.Abs(p.x - c.x), dy = Mathf.Abs(p.y - c.y);
            float taper = (dy * point + (dx - halfLength + point) * halfHeight - halfHeight * point) / norm;
            return Mathf.Max(dy - halfHeight, taper);
        };
        if (frame)
        {
            s.Paint(p => Mathf.Abs(bar(p)) - 0.8f, White);
            s.Paint(p => Mathf.Abs(bar(p) + 3f) - 0.4f, Grey(1f, 0.35f));
        }
        else
        {
            s.Paint(bar, White);
        }
        return s;
    }

    private static Surface DrawCompassDot(int size)
    {
        var s = new Surface(size, size);
        Vector2 c = new Vector2(size * 0.5f, size * 0.5f);
        s.Paint(p => Circle(p, c, size * 0.45f), Grey(1f, 0.25f));
        s.Paint(p => Circle(p, c, size * 0.3f), White);
        return s;
    }

    // Points up; the view mirrors it for "below".
    private static Surface DrawCompassTriangle(int size)
    {
        var s = new Surface(size, size);
        float k = size / 32f;
        Vector2 a = new Vector2(16f, 27f) * k, b = new Vector2(4f, 7f) * k, d = new Vector2(28f, 7f) * k;
        s.Paint(p => Mathf.Max(Mathf.Max(Edge(p, a, b), Edge(p, b, d)), Edge(p, d, a)), White);
        return s;
    }

    // Signed distance to the line through a → b, negative on its left (inside a counter-clockwise triangle).
    private static float Edge(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = (b - a).normalized;
        return (p.x - a.x) * ab.y - (p.y - a.y) * ab.x;
    }

    // A quest runs with this giver: a ring with a small check inside.
    private static Surface DrawCompassQuestActive(int size)
    {
        var s = new Surface(size, size);
        float k = size / 64f;
        Vector2 c = new Vector2(32f, 32f) * k;
        s.Paint(p => Ring(p, c, 24f * k, 5f * k), White);
        s.Paint(p => Segment(p, new Vector2(21f, 32f) * k, new Vector2(29f, 24f) * k, 5f * k), White);
        s.Paint(p => Segment(p, new Vector2(29f, 24f) * k, new Vector2(44f, 41f) * k, 5f * k), White);
        return s;
    }

    // Target zone of a quest: a hollow rhombus around a solid centre, like a chart waypoint.
    private static Surface DrawCompassQuestZone(int size)
    {
        var s = new Surface(size, size);
        float k = size / 64f;
        Vector2 c = new Vector2(32f, 32f) * k;
        s.Paint(p => Rhombus(p, c, 28f * k, 28f * k), White);
        s.Erase(p => Rhombus(p, c, 20f * k, 20f * k));
        s.Paint(p => Circle(p, c, 7f * k), White);
        return s;
    }

    // ── Accent, bubbles, backgrounds ──────────────────────────────────────────

    // Kelp strand hanging from the top edge: a swaying stem that tapers to the tip, blades alternating sides.
    private static Surface DrawKelp()
    {
        const int width = 96, height = 512;
        var s = new Surface(width, height);
        float StemX(float y) => width * 0.5f + 9f * Mathf.Sin(y * 0.022f) + 4f * Mathf.Sin(y * 0.061f);

        for (int y = 0; y < height; y += 4)
        {
            Vector2 a = new Vector2(StemX(y), y), b = new Vector2(StemX(y + 4), y + 4);
            float t = y / (float)height;
            s.Paint(p => Taper(p, a, b, Mathf.Lerp(3f, 9f, t), Mathf.Lerp(3f, 9f, (y + 4f) / height)), White);
        }

        int side = 1;
        for (float y = height - 70f; y > 40f; y -= 46f, side = -side)
        {
            Vector2 root = new Vector2(StemX(y), y);
            Vector2 mid = root + new Vector2(side * 18f, -14f);
            Vector2 tip = root + new Vector2(side * 34f, -40f);
            float scale = Mathf.Lerp(0.6f, 1f, y / height);
            s.Paint(p => Taper(p, root, mid, 8f * scale, 20f * scale), Grey(0.9f));
            s.Paint(p => Taper(p, mid, tip, 20f * scale, 3f), Grey(0.9f));
            s.Erase(p => Segment(p, root, tip, 1.2f), 0.45f);
        }

        s.Paint(p => Circle(p, new Vector2(StemX(4f), 6f), 4.5f), White);
        s.Paint(p => RoundRect(p, new Vector2(StemX(height), height - 6f), new Vector2(10f, 6f), 3f), White);
        return s;
    }

    private static Surface DrawBubble()
    {
        var s = new Surface(32, 32);
        Vector2 c = new Vector2(16f, 16f);
        s.Paint(p => Circle(p, c, 13.5f), Grey(1f, 0.12f));
        s.Paint(p => Ring(p, c, 13f, 1.6f), Grey(1f, 0.9f));
        s.Paint(p => Circle(p, c + new Vector2(-4.5f, 5f), 3f), Grey(1f, 0.9f));
        return s;
    }

    // White with alpha falling off to the right; the Image colour supplies tint and strength.
    private static Surface DrawWorldShade()
    {
        var s = new Surface(256, 4);
        for (int x = 0; x < s.width; x++)
        {
            float t = x / (float)(s.width - 1);
            float alpha = Mathf.Pow(1f - t, 1.6f);
            for (int y = 0; y < s.height; y++) s.pixels[y * s.width + x] = Grey(1f, alpha);
        }
        return s;
    }

    private static Surface DrawPanelGradient(InventoryTheme theme)
    {
        var s = new Surface(4, 256);
        for (int y = 0; y < s.height; y++)
        {
            Color color = Color.Lerp(theme.deepBottom, theme.deepTop, Smooth(0f, 1f, y / (float)(s.height - 1)));
            for (int x = 0; x < s.width; x++) s.pixels[y * s.width + x] = color;
        }
        return s;
    }

    private static Surface DrawCaustics(int size)
    {
        var s = new Surface(size, size);
        float[] values = CausticsPattern.Draw(size);
        for (int i = 0; i < values.Length; i++) s.pixels[i] = Grey(1f, values[i]);
        return s;
    }

    // Classic smoothstep; Mathf.SmoothStep is a smoothed lerp between its first two arguments instead.
    private static float Smooth(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    // ── Saving ────────────────────────────────────────────────────────────────

    private static Sprite Save(string name, Surface surface, int border, TextureWrapMode wrap = TextureWrapMode.Clamp) =>
        Save(name, surface, new Vector4(border, border, border, border), wrap);

    // border = left, bottom, right, top (TextureImporter.spriteBorder).
    private static Sprite Save(string name, Surface surface, Vector4 border, TextureWrapMode wrap = TextureWrapMode.Clamp)
    {
        string path = WritePng(name, surface);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spriteBorder = border;
        importer.spritePixelsPerUnit = 100f;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.wrapMode = wrap;
        importer.filterMode = FilterMode.Bilinear;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.textureCompression = TextureImporterCompression.Uncompressed;

        // Sliced and tiled UI images need the full-rect mesh; tight meshes break the 9-slice.
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static Texture2D SaveTexture(string name, Surface surface)
    {
        string path = WritePng(name, surface);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Default;
        importer.alphaIsTransparency = true;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.filterMode = FilterMode.Bilinear;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static string WritePng(string name, Surface surface)
    {
        string path = $"{Folder}/{name}.png";
        var texture = new Texture2D(surface.width, surface.height, TextureFormat.RGBA32, false);
        try
        {
            texture.SetPixels(surface.pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(texture);
        }
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        return path;
    }
}
