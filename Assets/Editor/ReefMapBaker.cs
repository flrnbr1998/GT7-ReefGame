using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Bakes the parchment map once from TerrainData so the game only places markers at runtime.
// Everything is generated procedurally here — no external textures. MapLandmarks in the scene are painted
// as watercolour washes under the ink; their names are TMP labels placed at runtime.
public static class ReefMapBaker
{
    public const string Folder           = "Assets/Sprites/MapTextures";
    public const string MapPath          = Folder + "/ReefMap_Terrain.png";
    public const string EdgeMaskPath     = Folder + "/ReefMap_EdgeMask.png";
    public const string BurnPath         = Folder + "/ReefMap_Burn.png";
    public const string PlayerMarkerPath = Folder + "/ReefMap_Player.png";
    public const string QuestGiverPath   = Folder + "/ReefMap_QuestGiver.png";
    public const string CoralMarkerPath  = Folder + "/ReefMap_Coral.png";
    public const string TrashMarkerPath  = Folder + "/ReefMap_TrashSite.png";
    public const string TradeMarkerPath  = Folder + "/ReefMap_Trade.png";
    public const string ZoneBorderPath   = Folder + "/ReefMap_ZoneBorders.png";
    public const string ZoneLegendPath   = Folder + "/ReefMap_ZoneLegend.png";
    private const string SettingsPath    = "Assets/Settings/ReefMapBakeSettings.asset";
    private const string InventoryIconFolder = "Assets/Sprites/InventoryIcons";
    private const int MarkerResolution = 64;

    private static readonly Color PaperLight = Hex(0xD9C9A3);
    private static readonly Color PaperDark  = Hex(0xBFA878);
    private static readonly Color StainTone  = Hex(0x9C8150);
    private static readonly Color Ink        = Hex(0x5A4630);
    private static readonly Color DarkInk    = Hex(0x3E2F1F);
    private static readonly Color Water      = Hex(0x9FC7C0);
    private static readonly Color RockTint   = Hex(0xB3A27E);
    private static readonly Color Char       = Hex(0x1E120A);
    private static readonly Color Scorch     = Hex(0x5C3A1C);
    private static readonly Color AgeTone    = Hex(0x6B4A2A);
    private static readonly Color MarkerRed  = Hex(0xB3261E);

    public static string AnimalMarkerPath(AnimalType animal) => $"{Folder}/ReefMap_Animal_{animal}.png";

    [MenuItem("Riff/Bake Reef Map")]
    public static void Bake()
    {
        Terrain terrain = Object.FindObjectOfType<Terrain>();
        if (terrain == null || terrain.terrainData == null)
        {
            Debug.LogError("[ReefMapBaker] No Terrain in the open scene — open Riff.unity first.");
            return;
        }

        ReefMapBakeSettings settings = LoadOrCreateSettings();
        Directory.CreateDirectory(Folder);

        try
        {
            TerrainData data = terrain.terrainData;
            Vector3 size = data.size;
            int width, height;
            if (size.x >= size.z) { width = settings.resolution; height = Mathf.Max(1, Mathf.RoundToInt(settings.resolution * size.z / size.x)); }
            else { height = settings.resolution; width = Mathf.Max(1, Mathf.RoundToInt(settings.resolution * size.x / size.z)); }

            var noise = new Noise(settings.seed);
            EditorUtility.DisplayProgressBar("Bake Reef Map", "Sampling terrain…", 0.05f);
            float[,] heights = SampleHeights(data, width, height);
            float[,] rock = SampleRockWeight(data, width, height);
            float waterLevel = ResolveWaterLevel(terrain, heights, settings, out string waterSource);

            EditorUtility.DisplayProgressBar("Bake Reef Map", "Tracing reef landmarks…", 0.2f);
            var landmarkReport = new List<string>();
            List<LandmarkWash> washes = RasterizeLandmarks(terrain, width, height, settings, landmarkReport);

            EditorUtility.DisplayProgressBar("Bake Reef Map", "Drawing parchment…", 0.3f);
            Color[] map = DrawMap(heights, rock, waterLevel, size, width, height, settings, noise, washes);
            SavePng(map, width, height, MapPath, asSprite: false);

            EditorUtility.DisplayProgressBar("Bake Reef Map", "Tearing and burning edges…", 0.7f);
            (Color[] mask, Color[] burn) = DrawEdges(width, height, settings, noise);
            SavePng(mask, width, height, EdgeMaskPath, asSprite: true);
            SavePng(burn, width, height, BurnPath, asSprite: true);

            EditorUtility.DisplayProgressBar("Bake Reef Map", "Drawing markers…", 0.9f);
            SavePng(DrawPlayerMarker(MarkerResolution), MarkerResolution, MarkerResolution, PlayerMarkerPath, asSprite: true);
            SavePng(DrawQuestGiverMarker(MarkerResolution), MarkerResolution, MarkerResolution, QuestGiverPath, asSprite: true);
            SavePng(DrawCoralMarker(MarkerResolution), MarkerResolution, MarkerResolution, CoralMarkerPath, asSprite: true);
            SavePng(DrawTrashSiteMarker(MarkerResolution), MarkerResolution, MarkerResolution, TrashMarkerPath, asSprite: true);
            SavePng(DrawTradeMarker(MarkerResolution), MarkerResolution, MarkerResolution, TradeMarkerPath, asSprite: true);
            int animalIcons = BakeAnimalMarkers();
            SavePng(DrawZoneLegendGlyph(MarkerResolution), MarkerResolution, MarkerResolution, ZoneLegendPath, asSprite: true);

            EditorUtility.DisplayProgressBar("Bake Reef Map", "Inking zone borders…", 0.95f);
            string zones = BakeZoneBorders(terrain, width, height, noise);

            string landmarks = washes.Count > 0
                ? $"{washes.Count} landmark wash(es):\n  " + string.Join("\n  ", landmarkReport)
                : "no MapLandmark in the scene — run Riff → Setup Map Landmarks first";
            Debug.Log($"[ReefMapBaker] Baked {width}×{height} map to {Folder} (water level {waterLevel:0.0} m from {waterSource}, " +
                      $"{animalIcons} sepia animal icons, {landmarks}, {zones}). Run Riff → Setup Inventory Panel to assign the textures.");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    private static ReefMapBakeSettings LoadOrCreateSettings()
    {
        var settings = AssetDatabase.LoadAssetAtPath<ReefMapBakeSettings>(SettingsPath);
        if (settings != null) return settings;

        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
        settings = ScriptableObject.CreateInstance<ReefMapBakeSettings>();
        AssetDatabase.CreateAsset(settings, SettingsPath);
        AssetDatabase.SaveAssets();
        return settings;
    }

    // ── Terrain sampling ──────────────────────────────────────────────────────

    // Heights in meters relative to the terrain origin, one sample per map pixel, lightly blurred
    // so contours follow the landform instead of heightmap stair steps.
    private static float[,] SampleHeights(TerrainData data, int width, int height)
    {
        var raw = new float[width, height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
            raw[x, y] = data.GetInterpolatedHeight((x + 0.5f) / width, (y + 0.5f) / height);

        var blurred = new float[width, height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float sum = 0f;
            int count = 0;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int sx = x + dx, sy = y + dy;
                if (sx < 0 || sy < 0 || sx >= width || sy >= height) continue;
                sum += raw[sx, sy];
                count++;
            }
            blurred[x, y] = sum / count;
        }
        return blurred;
    }

    private static float[,] SampleRockWeight(TerrainData data, int width, int height)
    {
        var weights = new float[width, height];
        int rockLayer = FindRockLayer(data);
        if (rockLayer < 0) return weights;

        int aw = data.alphamapWidth, ah = data.alphamapHeight;
        // GetAlphamaps is indexed [z, x, layer].
        float[,,] alphas = data.GetAlphamaps(0, 0, aw, ah);
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int ax = Mathf.Clamp(Mathf.FloorToInt((x + 0.5f) / width * aw), 0, aw - 1);
            int az = Mathf.Clamp(Mathf.FloorToInt((y + 0.5f) / height * ah), 0, ah - 1);
            weights[x, y] = alphas[az, ax, rockLayer];
        }
        return weights;
    }

    // Shared with ReefZoneBaker so map and zones agree on what counts as rock.
    public static int FindRockLayer(TerrainData data)
    {
        TerrainLayer[] layers = data.terrainLayers;
        if (layers == null) return -1;
        for (int i = 0; i < layers.Length && i < data.alphamapLayers; i++)
        {
            if (layers[i] == null) continue;
            string name = layers[i].name + (layers[i].diffuseTexture != null ? layers[i].diffuseTexture.name : string.Empty);
            if (name.ToLowerInvariant().Contains("rock")) return i;
        }
        return -1;
    }

    private static float ResolveWaterLevel(Terrain terrain, float[,] heights, ReefMapBakeSettings settings, out string source)
    {
        float min = float.MaxValue, max = float.MinValue;
        foreach (float h in heights) { if (h < min) min = h; if (h > max) max = h; }

        if (settings.useWaterLayer)
        {
            int waterLayer = LayerMask.NameToLayer("Water");
            float top = float.MinValue;
            foreach (Renderer renderer in Object.FindObjectsOfType<Renderer>())
                if (renderer.gameObject.layer == waterLayer) top = Mathf.Max(top, renderer.bounds.max.y);

            float local = top - terrain.transform.position.y;
            if (waterLayer >= 0 && top > float.MinValue && local > min && local < max)
            {
                source = "'Water' layer";
                return local;
            }
        }

        source = $"deepWaterFraction {settings.deepWaterFraction:0.00} (no usable 'Water' surface inside the terrain range)";
        return Mathf.Lerp(min, max, settings.deepWaterFraction);
    }

    // ── Map drawing ───────────────────────────────────────────────────────────

    private static Color[] DrawMap(float[,] heights, float[,] rock, float waterLevel, Vector3 size,
        int width, int height, ReefMapBakeSettings settings, Noise noise, List<LandmarkWash> washes)
    {
        float metersPerPixel = 0.5f * (size.x / width + size.z / height);
        float interval = ResolveContourInterval(heights, settings);
        bool[,] water = new bool[width, height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
            water[x, y] = heights[x, y] < waterLevel;
        float[,] shoreDistance = DistanceToLand(water, width, height);

        Vector3 light = new Vector3(-1f, 1.3f, 1f).normalized; // from the north-west, cartographic convention
        float flatShade = light.y;
        float scale = 1f / Mathf.Max(width, height);
        var pixels = new Color[width * height];

        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float u = x * scale, v = y * scale;
            float h = heights[x, y];
            bool isWater = water[x, y];

            // Paper: multi-octave tone, fine grain and a few soft age stains.
            float tone = noise.Fbm(u * 4f, v * 4f, 5);
            float grain = noise.Value(x * 0.9f, y * 0.9f) - 0.5f;
            Color color = Color.Lerp(PaperLight, PaperDark, Mathf.Clamp01(tone * 1.3f - 0.15f));
            float stain = Smooth(0.6f, 0.74f, noise.Fbm(u * 2.2f + 31f, v * 2.2f + 17f, 4)) * 0.22f;
            color = Color.Lerp(color, StainTone, stain);
            color *= 1f + grain * 0.06f;

            // Rock reads slightly greyer, with sparse ink stipple like engraved rock.
            float rockWeight = rock[x, y];
            color = Color.Lerp(color, RockTint, rockWeight * 0.45f);
            if (!isWater && noise.Hash(x, y) < rockWeight * 0.05f) color = Color.Lerp(color, Ink, 0.6f);

            if (isWater) color = Color.Lerp(color, Water * (0.94f + tone * 0.12f), 0.82f);

            // Washes go under the ink so contours and hatching still read across the reefs.
            foreach (LandmarkWash wash in washes)
                color = ApplyWash(color, wash, x, y, u, v, settings, noise);

            // Gradient → slope (m/m) and normal for hillshade and contour line width.
            float gx = (heights[Mathf.Min(x + 1, width - 1), y] - heights[Mathf.Max(x - 1, 0), y]) / (2f * size.x / width);
            float gz = (heights[x, Mathf.Min(y + 1, height - 1)] - heights[x, Mathf.Max(y - 1, 0)]) / (2f * size.z / height);
            float slope = Mathf.Sqrt(gx * gx + gz * gz);
            Vector3 normal = new Vector3(-gx, 1f, -gz).normalized;

            // Hatching: strokes get thicker where the slope faces away from the light.
            float darkness = Mathf.Clamp01((flatShade - Vector3.Dot(normal, light)) * 2.2f) * Smooth(0.08f, 0.45f, slope);
            darkness *= settings.hatchStrength;
            if (darkness > 0.01f)
            {
                float wobble = (noise.Fbm(x * 0.04f, y * 0.04f, 2) - 0.5f) * 2.4f;
                float along = ((x + y) * 0.7071f + wobble) / settings.hatchSpacing;
                float stripe = (along - Mathf.Floor(along)) * settings.hatchSpacing;
                float strokeWidth = Mathf.Clamp(darkness * settings.hatchSpacing * 0.55f, 0f, settings.hatchSpacing * 0.6f);
                float stroke = 1f - Smooth(strokeWidth - 0.5f, strokeWidth + 0.5f, stripe);
                stroke *= noise.Value(x * 0.15f + 7f, y * 0.15f) > 0.25f ? 1f : 0.3f; // broken pen strokes
                color = Color.Lerp(color, Ink, stroke * (isWater ? 0.25f : 0.6f));
            }

            // Contours: distance to the nearest isoline in pixels = height offset / height change per pixel.
            float wobbleHeight = h + (noise.Value(x * 0.05f, y * 0.05f + 50f) - 0.5f) * interval * 0.12f;
            float level = wobbleHeight / interval;
            float fraction = Mathf.Abs(level - Mathf.Round(level));
            float slopePerPixel = Mathf.Max(slope * metersPerPixel, 1e-4f);
            float distancePx = fraction * interval / slopePerPixel;
            bool isIndex = Mathf.RoundToInt(level) % settings.indexContourEvery == 0;
            float lineWidth = isIndex ? 1.1f : 0.55f;
            float contour = 1f - Smooth(lineWidth - 0.5f, lineWidth + 0.6f, distancePx);
            color = Color.Lerp(color, Ink, contour * (isWater ? 0.35f : isIndex ? 0.9f : 0.7f));

            // Shoreline plus two broken ripple lines offshore.
            if (isWater)
            {
                float d = shoreDistance[x, y];
                float shore = 1f - Smooth(1f, 2f, d);
                float ripple = Mathf.Max(
                    1f - Smooth(0.3f, 0.9f, Mathf.Abs(d - 7f)),
                    1f - Smooth(0.3f, 0.9f, Mathf.Abs(d - 14f)) * 0.7f);
                ripple *= noise.Value(x * 0.08f + 90f, y * 0.08f) > 0.4f ? 1f : 0f;
                color = Color.Lerp(color, DarkInk, Mathf.Max(shore, ripple * 0.45f));
            }

            color.a = 1f;
            pixels[y * width + x] = color;
        }

        return pixels;
    }

    private static float ResolveContourInterval(float[,] heights, ReefMapBakeSettings settings)
    {
        if (settings.contourInterval > 0f) return settings.contourInterval;
        float min = float.MaxValue, max = float.MinValue;
        foreach (float h in heights) { if (h < min) min = h; if (h > max) max = h; }
        return Mathf.Max((max - min) / 14f, 0.05f);
    }

    // Two-pass chamfer distance (in pixels) from each water pixel to the nearest land pixel.
    private static float[,] DistanceToLand(bool[,] water, int width, int height)
    {
        const float Diagonal = 1.4142f;
        var distance = new float[width, height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
            distance[x, y] = water[x, y] ? float.MaxValue : 0f;

        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float d = distance[x, y];
            if (x > 0) d = Mathf.Min(d, distance[x - 1, y] + 1f);
            if (y > 0) d = Mathf.Min(d, distance[x, y - 1] + 1f);
            if (x > 0 && y > 0) d = Mathf.Min(d, distance[x - 1, y - 1] + Diagonal);
            if (x < width - 1 && y > 0) d = Mathf.Min(d, distance[x + 1, y - 1] + Diagonal);
            distance[x, y] = d;
        }

        for (int y = height - 1; y >= 0; y--)
        for (int x = width - 1; x >= 0; x--)
        {
            float d = distance[x, y];
            if (x < width - 1) d = Mathf.Min(d, distance[x + 1, y] + 1f);
            if (y < height - 1) d = Mathf.Min(d, distance[x, y + 1] + 1f);
            if (x < width - 1 && y < height - 1) d = Mathf.Min(d, distance[x + 1, y + 1] + Diagonal);
            if (x > 0 && y < height - 1) d = Mathf.Min(d, distance[x - 1, y + 1] + Diagonal);
            distance[x, y] = d;
        }

        return distance;
    }

    // ── Landmarks ─────────────────────────────────────────────────────────────

    private sealed class LandmarkWash
    {
        public Color color;
        public float[,] coverage;
        public float seed;
    }

    private static List<LandmarkWash> RasterizeLandmarks(Terrain terrain, int width, int height,
        ReefMapBakeSettings settings, List<string> report)
    {
        var washes = new List<LandmarkWash>();
        Vector3 origin = terrain.transform.position;
        Vector3 size = terrain.terrainData.size;
        var toPixel = new Vector2(width / size.x, height / size.z);
        float blurRadius = settings.landmarkSoftness * Mathf.Max(width, height) / 1024f;

        MapLandmark[] landmarks = Object.FindObjectsOfType<MapLandmark>();
        System.Array.Sort(landmarks, (a, b) => string.CompareOrdinal(a.name, b.name)); // stable seeds between bakes
        for (int i = 0; i < landmarks.Length; i++)
        {
            MapLandmark landmark = landmarks[i];
            var coverage = new float[width, height];
            int meshes = 0, boxes = 0;

            if (landmark.OutlineRadius > 0f)
            {
                Vector2 center = ToPixel(landmark.CalculateBounds().center, origin, toPixel);
                FillEllipse(coverage, center, new Vector2(landmark.OutlineRadius * toPixel.x, landmark.OutlineRadius * toPixel.y));
            }
            else
            {
                foreach (Renderer renderer in landmark.GetComponentsInChildren<Renderer>())
                {
                    if (!MapLandmark.IsPartOfSilhouette(renderer)) continue;
                    if (TryRasterizeMesh(renderer, coverage, origin, toPixel)) meshes++;
                    else
                    {
                        Bounds b = renderer.bounds;
                        FillEllipse(coverage, ToPixel(b.center, origin, toPixel), new Vector2(b.extents.x * toPixel.x, b.extents.z * toPixel.y));
                        boxes++;
                    }
                }
            }

            BoxBlur(coverage, Mathf.Max(1, Mathf.RoundToInt(blurRadius)));
            BoxBlur(coverage, Mathf.Max(1, Mathf.RoundToInt(blurRadius * 0.5f)));
            washes.Add(new LandmarkWash { color = landmark.MapColor, coverage = coverage, seed = 37f * (i + 1) });

            string shape = landmark.OutlineRadius > 0f ? $"circle r={landmark.OutlineRadius:0} m" : $"{meshes} mesh silhouettes, {boxes} bounds fallbacks";
            report.Add($"{landmark.DisplayName} ({landmark.name}): {shape}");
        }
        return washes;
    }

    private static Vector2 ToPixel(Vector3 world, Vector3 origin, Vector2 toPixel) =>
        new Vector2((world.x - origin.x) * toPixel.x, (world.z - origin.z) * toPixel.y);

    // Projects every triangle straight down onto the map: the top-down silhouette the old map camera showed.
    private static bool TryRasterizeMesh(Renderer renderer, float[,] coverage, Vector3 origin, Vector2 toPixel)
    {
        if (!(renderer is MeshRenderer)) return false;
        MeshFilter filter = renderer.GetComponent<MeshFilter>();
        Mesh mesh = filter != null ? filter.sharedMesh : null;
        if (mesh == null) return false;

        Vector3[] vertices = mesh.vertices;
        int[] triangles = mesh.triangles;
        if (vertices.Length == 0 || triangles.Length == 0) return false;

        Matrix4x4 toWorld = filter.transform.localToWorldMatrix;
        var projected = new Vector2[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
            projected[i] = ToPixel(toWorld.MultiplyPoint3x4(vertices[i]), origin, toPixel);

        for (int t = 0; t + 2 < triangles.Length; t += 3)
            FillTriangle(coverage, projected[triangles[t]], projected[triangles[t + 1]], projected[triangles[t + 2]]);
        return true;
    }

    private static void FillTriangle(float[,] coverage, Vector2 a, Vector2 b, Vector2 c)
    {
        int width = coverage.GetLength(0), height = coverage.GetLength(1);
        float area = Cross(b - a, c - a);
        if (Mathf.Abs(area) < 1e-6f)
        {
            // Edge-on faces (vertical walls) still mark the pixel they stand on.
            int px = Mathf.FloorToInt(a.x), py = Mathf.FloorToInt(a.y);
            if (px >= 0 && py >= 0 && px < width && py < height) coverage[px, py] = 1f;
            return;
        }

        int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
        int maxX = Mathf.Min(width - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
        int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
        int maxY = Mathf.Min(height - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
        float sign = Mathf.Sign(area);

        for (int y = minY; y <= maxY; y++)
        for (int x = minX; x <= maxX; x++)
        {
            var p = new Vector2(x + 0.5f, y + 0.5f);
            if (Cross(b - a, p - a) * sign < 0f || Cross(c - b, p - b) * sign < 0f || Cross(a - c, p - c) * sign < 0f) continue;
            coverage[x, y] = 1f;
        }

        // Sub-pixel triangles miss every pixel centre; mark the one they fall into.
        if (maxX - minX <= 1 && maxY - minY <= 1)
        {
            int px = Mathf.FloorToInt((a.x + b.x + c.x) / 3f), py = Mathf.FloorToInt((a.y + b.y + c.y) / 3f);
            if (px >= 0 && py >= 0 && px < width && py < height) coverage[px, py] = 1f;
        }
    }

    private static float Cross(Vector2 u, Vector2 v) => u.x * v.y - u.y * v.x;

    private static void FillEllipse(float[,] coverage, Vector2 center, Vector2 radius)
    {
        int width = coverage.GetLength(0), height = coverage.GetLength(1);
        radius = Vector2.Max(radius, Vector2.one);
        int minX = Mathf.Max(0, Mathf.FloorToInt(center.x - radius.x)), maxX = Mathf.Min(width - 1, Mathf.CeilToInt(center.x + radius.x));
        int minY = Mathf.Max(0, Mathf.FloorToInt(center.y - radius.y)), maxY = Mathf.Min(height - 1, Mathf.CeilToInt(center.y + radius.y));
        for (int y = minY; y <= maxY; y++)
        for (int x = minX; x <= maxX; x++)
        {
            float dx = (x + 0.5f - center.x) / radius.x, dy = (y + 0.5f - center.y) / radius.y;
            if (dx * dx + dy * dy <= 1f) coverage[x, y] = 1f;
        }
    }

    // Separable box blur, in place.
    private static void BoxBlur(float[,] values, int radius)
    {
        int width = values.GetLength(0), height = values.GetLength(1);
        var line = new float[Mathf.Max(width, height)];
        float norm = 1f / (2 * radius + 1);

        for (int y = 0; y < height; y++)
        {
            float sum = 0f;
            for (int x = -radius; x <= radius; x++) sum += values[Mathf.Clamp(x, 0, width - 1), y];
            for (int x = 0; x < width; x++)
            {
                line[x] = sum * norm;
                sum += values[Mathf.Min(x + radius + 1, width - 1), y] - values[Mathf.Max(x - radius, 0), y];
            }
            for (int x = 0; x < width; x++) values[x, y] = line[x];
        }

        for (int x = 0; x < width; x++)
        {
            float sum = 0f;
            for (int y = -radius; y <= radius; y++) sum += values[x, Mathf.Clamp(y, 0, height - 1)];
            for (int y = 0; y < height; y++)
            {
                line[y] = sum * norm;
                sum += values[x, Mathf.Min(y + radius + 1, height - 1)] - values[x, Mathf.Max(y - radius, 0)];
            }
            for (int y = 0; y < height; y++) values[x, y] = line[y];
        }
    }

    // Watercolour: a noisy threshold of the blurred silhouette gives the wet edge, pigment pools darker at the rim,
    // granulation breaks up the flat interior and a broken pencil line traces the outline. Multiplying keeps the paper grain.
    private static Color ApplyWash(Color color, LandmarkWash wash, int x, int y, float u, float v,
        ReefMapBakeSettings settings, Noise noise)
    {
        float m = Mathf.Clamp01(wash.coverage[x, y] * 2f);
        if (m <= 0.01f) return color;

        float t = m + (noise.Fbm(u * 9f + wash.seed, v * 9f - wash.seed, 3) - 0.5f) * 0.45f;
        float inside = Smooth(0.38f, 0.48f, t);
        if (inside <= 0f) return color;

        float rim = inside * (1f - Smooth(0.48f, 0.72f, t));
        float granulation = noise.Value(x * 0.55f + wash.seed, y * 0.55f) - 0.5f;
        float bloom = noise.Fbm(u * 3f - wash.seed, v * 3f + wash.seed, 2) - 0.5f; // uneven pigment load
        float strength = (inside * (0.42f + granulation * 0.18f + bloom * 0.25f) + rim * 0.32f) * settings.landmarkStrength;

        color *= Color.Lerp(Color.white, wash.color, Mathf.Clamp01(strength));

        float outline = 1f - Smooth(0f, 0.025f, Mathf.Abs(t - 0.43f));
        outline *= noise.Value(x * 0.09f + wash.seed, y * 0.09f) > 0.35f ? 0.4f : 0f;
        return Color.Lerp(color, DarkInk, outline * Mathf.Min(settings.landmarkStrength, 1f));
    }

    // ── Edge ──────────────────────────────────────────────────────────────────

    // Mask (alpha = inside the torn edge, used by a uGUI Mask) and a burn overlay drawn on top of the map.
    private static (Color[] mask, Color[] burn) DrawEdges(int width, int height, ReefMapBakeSettings settings, Noise noise)
    {
        var mask = new Color[width * height];
        var burn = new Color[width * height];
        float shortSide = Mathf.Min(width, height);
        float margin = settings.edgeMargin * shortSide;
        float burnWidth = settings.burnWidth * shortSide;

        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float toBorder = Mathf.Min(Mathf.Min(x, width - 1 - x), Mathf.Min(y, height - 1 - y));

            // Low frequency gives the sweeping tears, high frequency the paper fibres.
            float sweep = noise.Fbm(x * 0.006f + 200f, y * 0.006f, 3);
            float tear = Mathf.Max(0f, noise.Fbm(x * 0.011f, y * 0.011f + 300f, 2) - 0.58f) * 6f;
            float fibre = noise.Value(x * 0.35f + 400f, y * 0.35f) - 0.5f;
            float threshold = margin * (0.45f + sweep) + tear * margin + fibre * 2.2f;
            float inside = toBorder - threshold;

            int i = y * width + x;
            float maskAlpha = Mathf.Clamp01(inside);
            mask[i] = new Color(1f, 1f, 1f, maskAlpha);
            if (maskAlpha <= 0f) { burn[i] = Color.clear; continue; }

            // Aged vignette towards the corners, scorch band along the tear, charred lip at the very edge.
            float nx = (x / (float)(width - 1) - 0.5f) * 2f, ny = (y / (float)(height - 1) - 0.5f) * 2f;
            float radial = Mathf.Sqrt(nx * nx * 0.6f + ny * ny * 0.6f + Mathf.Max(nx * nx, ny * ny) * 0.4f);
            Color result = new Color(AgeTone.r, AgeTone.g, AgeTone.b, Smooth(0.55f, 1.1f, radial) * 0.32f);

            float scorchWidth = burnWidth * (0.55f + noise.Fbm(x * 0.02f + 500f, y * 0.02f, 3));
            float scorch = Mathf.Pow(1f - Smooth(0f, scorchWidth, inside), 1.6f) * 0.85f;
            result = Over(new Color(Scorch.r, Scorch.g, Scorch.b, scorch), result);

            float charred = 1f - Smooth(0.5f, 3.5f + fibre * 2f, inside);
            result = Over(new Color(Char.r, Char.g, Char.b, charred), result);

            burn[i] = result;
        }

        return (mask, burn);
    }

    // ── Markers ───────────────────────────────────────────────────────────────

    private static Color[] DrawPlayerMarker(int resolution)
    {
        var pixels = new Color[resolution * resolution];
        float aa = 1.5f / resolution;
        for (int y = 0; y < resolution; y++)
        for (int x = 0; x < resolution; x++)
        {
            Vector2 p = new Vector2((x + 0.5f) / resolution - 0.5f, (y + 0.5f) / resolution - 0.5f);
            float r = p.magnitude;

            // Heading wedge points to +Y, the UI rotation turns it into the player's facing.
            float wedge = Mathf.Max(Mathf.Abs(p.x) - (0.47f - p.y) * 0.55f, p.y - 0.47f);
            float outline = Mathf.Min(r - 0.30f, p.y > 0.1f ? wedge : float.MaxValue);
            float dark = 1f - Smooth(-aa, aa, outline);
            float red = 1f - Smooth(-aa, aa, r - 0.22f);

            Color color = Color.Lerp(new Color(DarkInk.r, DarkInk.g, DarkInk.b, dark), new Color(MarkerRed.r, MarkerRed.g, MarkerRed.b, 1f), red);
            // A highlight keeps the dot reading as a small sphere of red ink.
            float highlight = (1f - Smooth(0f, 0.09f, (p - new Vector2(-0.07f, 0.07f)).magnitude)) * red * 0.35f;
            color = Color.Lerp(color, Color.white, highlight);
            color.a = Mathf.Max(dark, red);
            pixels[y * resolution + x] = color;
        }
        return pixels;
    }

    // White glyph, tinted with ink by the view: ring, "!" and a faint fill.
    private static Color[] DrawQuestGiverMarker(int resolution)
    {
        var pixels = new Color[resolution * resolution];
        float aa = 1.5f / resolution;
        for (int y = 0; y < resolution; y++)
        for (int x = 0; x < resolution; x++)
        {
            Vector2 p = new Vector2((x + 0.5f) / resolution - 0.5f, (y + 0.5f) / resolution - 0.5f);
            float r = p.magnitude;

            float ring = 1f - Smooth(-aa, aa, Mathf.Abs(r - 0.40f) - 0.045f);
            float fill = (1f - Smooth(-aa, aa, r - 0.40f)) * 0.22f;
            Vector2 bar = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y - 0.09f));
            float barDistance = new Vector2(Mathf.Max(bar.x - 0.02f, 0f), Mathf.Max(bar.y - 0.15f, 0f)).magnitude - 0.035f;
            float exclamation = Mathf.Max(1f - Smooth(-aa, aa, barDistance),
                                          1f - Smooth(-aa, aa, (p - new Vector2(0f, -0.2f)).magnitude - 0.055f));

            pixels[y * resolution + x] = new Color(1f, 1f, 1f, Mathf.Max(fill, Mathf.Max(ring, exclamation)));
        }
        return pixels;
    }

    // White glyph tinted by the view: a small branching coral with round polyps on a base stroke.
    private static Color[] DrawCoralMarker(int resolution)
    {
        (Vector2 a, Vector2 b, float r)[] strokes =
        {
            (new Vector2(0.30f, 0.12f), new Vector2(0.70f, 0.12f), 0.035f),
            (new Vector2(0.50f, 0.12f), new Vector2(0.50f, 0.42f), 0.055f),
            (new Vector2(0.50f, 0.42f), new Vector2(0.31f, 0.66f), 0.042f),
            (new Vector2(0.31f, 0.66f), new Vector2(0.22f, 0.84f), 0.032f),
            (new Vector2(0.31f, 0.66f), new Vector2(0.40f, 0.86f), 0.032f),
            (new Vector2(0.50f, 0.42f), new Vector2(0.69f, 0.62f), 0.042f),
            (new Vector2(0.69f, 0.62f), new Vector2(0.62f, 0.82f), 0.032f),
            (new Vector2(0.69f, 0.62f), new Vector2(0.82f, 0.76f), 0.032f),
            (new Vector2(0.50f, 0.30f), new Vector2(0.74f, 0.38f), 0.030f),
        };
        Vector2[] polyps = { new Vector2(0.22f, 0.84f), new Vector2(0.40f, 0.86f), new Vector2(0.62f, 0.82f), new Vector2(0.82f, 0.76f), new Vector2(0.74f, 0.38f) };

        var pixels = new Color[resolution * resolution];
        float aa = 1.5f / resolution;
        for (int y = 0; y < resolution; y++)
        for (int x = 0; x < resolution; x++)
        {
            Vector2 p = new Vector2((x + 0.5f) / resolution, (y + 0.5f) / resolution);
            float distance = float.MaxValue;
            foreach ((Vector2 a, Vector2 b, float r) in strokes) distance = Mathf.Min(distance, SegmentDistance(p, a, b) - r);
            foreach (Vector2 polyp in polyps) distance = Mathf.Min(distance, (p - polyp).magnitude - 0.05f);
            pixels[y * resolution + x] = new Color(1f, 1f, 1f, 1f - Smooth(-aa, aa, distance));
        }
        return pixels;
    }

    // White glyph tinted by the view: a hatched find-spot circle with a cross, like a surveyor's mark.
    private static Color[] DrawTrashSiteMarker(int resolution)
    {
        var pixels = new Color[resolution * resolution];
        float aa = 1.5f / resolution;
        for (int y = 0; y < resolution; y++)
        for (int x = 0; x < resolution; x++)
        {
            Vector2 p = new Vector2((x + 0.5f) / resolution - 0.5f, (y + 0.5f) / resolution - 0.5f);
            float r = p.magnitude;

            float ring = 1f - Smooth(-aa, aa, Mathf.Abs(r - 0.42f) - 0.03f);
            float along = (p.x - p.y) * 0.7071f / 0.1f;
            float hatchDistance = Mathf.Abs(along - Mathf.Round(along)) * 0.1f - 0.012f;
            float hatch = (1f - Smooth(-aa, aa, hatchDistance)) * (1f - Smooth(-aa, aa, r - 0.40f)) * 0.45f;
            float crossDistance = Mathf.Min(
                SegmentDistance(p, new Vector2(-0.2f, -0.2f), new Vector2(0.2f, 0.2f)),
                SegmentDistance(p, new Vector2(-0.2f, 0.2f), new Vector2(0.2f, -0.2f))) - 0.05f;
            float cross = 1f - Smooth(-aa, aa, crossDistance);

            pixels[y * resolution + x] = new Color(1f, 1f, 1f, Mathf.Max(ring, Mathf.Max(hatch, cross)));
        }
        return pixels;
    }

    // White glyph tinted by the view: two half-circle arrows chasing each other inside a ring — the reef trade.
    private static Color[] DrawTradeMarker(int resolution)
    {
        var pixels = new Color[resolution * resolution];
        float aa = 1.5f / resolution;
        const float ArcRadius = 0.22f;
        const float ArcWidth = 0.035f;
        for (int y = 0; y < resolution; y++)
        for (int x = 0; x < resolution; x++)
        {
            Vector2 p = new Vector2((x + 0.5f) / resolution - 0.5f, (y + 0.5f) / resolution - 0.5f);
            float r = p.magnitude;

            float ring = 1f - Smooth(-aa, aa, Mathf.Abs(r - 0.44f) - 0.03f);
            float fill = (1f - Smooth(-aa, aa, r - 0.44f)) * 0.2f;

            // Two arcs with a gap left and right; each ends in an arrow head (counter-clockwise).
            float angle = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
            bool inGap = Mathf.Abs(Mathf.DeltaAngle(angle, 0f)) < 28f || Mathf.Abs(Mathf.DeltaAngle(angle, 180f)) < 28f;
            float arc = inGap ? 0f : 1f - Smooth(-aa, aa, Mathf.Abs(r - ArcRadius) - ArcWidth);

            float heads = 0f;
            foreach (float tipAngle in new[] { -28f, 152f })
            {
                float rad = tipAngle * Mathf.Deg2Rad;
                Vector2 tip = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * ArcRadius;
                Vector2 clockwise = new Vector2(Mathf.Sin(rad), -Mathf.Cos(rad));
                Vector2 normal = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                Vector2 back = tip + clockwise * 0.11f;
                float head = Mathf.Min(SegmentDistance(p, tip, back + normal * 0.08f), SegmentDistance(p, tip, back - normal * 0.08f)) - ArcWidth;
                heads = Mathf.Max(heads, 1f - Smooth(-aa, aa, head));
            }

            pixels[y * resolution + x] = new Color(1f, 1f, 1f, Mathf.Max(Mathf.Max(ring, fill), Mathf.Max(arc, heads)));
        }
        return pixels;
    }

    private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-8f));
        return (p - (a + ab * t)).magnitude;
    }

    // Recolours the inventory animal renders into ink tones so they sit on the parchment without neon colours.
    private static int BakeAnimalMarkers()
    {
        int baked = 0;
        foreach (AnimalType animal in System.Enum.GetValues(typeof(AnimalType)))
        {
            string source = $"{InventoryIconFolder}/{animal}.png";
            if (!File.Exists(source)) continue;

            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!texture.LoadImage(File.ReadAllBytes(source))) continue;
                Color[] pixels = texture.GetPixels();
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color c = pixels[i];
                    float luminance = Mathf.Clamp01(c.r * 0.299f + c.g * 0.587f + c.b * 0.114f);
                    Color sepia = Color.Lerp(DarkInk, PaperLight, Mathf.Pow(luminance, 0.8f) * 0.85f);
                    sepia.a = c.a;
                    pixels[i] = sepia;
                }
                SavePng(pixels, texture.width, texture.height, AnimalMarkerPath(animal), asSprite: true);
                baked++;
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }
        return baked;
    }

    // ── Zones ─────────────────────────────────────────────────────────────────

    // Dashed ink borders between the baked reef zones on a transparent overlay, so the Zonen map layer can hide
    // them. Without a ReefZoneMap an old overlay is deleted instead of showing stale borders.
    private static string BakeZoneBorders(Terrain terrain, int width, int height, Noise noise)
    {
        var zoneMap = AssetDatabase.LoadAssetAtPath<ReefZoneMap>(ReefZoneBaker.MapPath);
        if (zoneMap == null || !zoneMap.IsValid)
        {
            if (File.Exists(ZoneBorderPath)) AssetDatabase.DeleteAsset(ZoneBorderPath);
            return "no zone borders (run Riff → Bake Reef Zones first)";
        }

        Vector3 origin = terrain.transform.position;
        Vector3 size = terrain.terrainData.size;
        float metersPerPixel = 0.5f * (size.x / width + size.z / height);
        float cellPixels = zoneMap.cellSize / metersPerPixel;
        float scale = Mathf.Max(width, height) / 1024f;
        float dashPeriod = 7f * scale;
        float lineWidth = 0.8f * scale;
        // The dash checkerboard is turned so straight, diagonal and axis-aligned borders all break into dashes.
        const float DashAngle = 22.5f * Mathf.Deg2Rad;
        float cos = Mathf.Cos(DashAngle), sin = Mathf.Sin(DashAngle);

        var pixels = new Color[width * height];
        var labels = new int[4];
        var weights = new float[4];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float wx = origin.x + (x + 0.5f) / width * size.x;
            float wz = origin.z + (y + 0.5f) / height * size.z;
            float margin = BorderMargin(zoneMap, wx, wz, labels, weights);
            if (margin >= 1f) { pixels[y * width + x] = Color.clear; continue; }

            // Bilinear membership crosses 0.5 at the border and reaches 1 half a cell away.
            float distancePx = margin * cellPixels * 0.5f;
            float wobble = (noise.Value(x * 0.06f + 700f, y * 0.06f) - 0.5f) * 0.8f * scale;
            float stroke = 1f - Smooth(lineWidth - 0.6f, lineWidth + 0.6f, distancePx + wobble);
            if (stroke <= 0f) { pixels[y * width + x] = Color.clear; continue; }

            float u = (x * cos + y * sin) / dashPeriod, v = (-x * sin + y * cos) / dashPeriod;
            bool dash = ((Mathf.FloorToInt(u) + Mathf.FloorToInt(v)) & 1) == 0;
            float alpha = stroke * (dash ? 0.85f : 0f);
            pixels[y * width + x] = new Color(DarkInk.r, DarkInk.g, DarkInk.b, alpha);
        }

        SavePng(pixels, width, height, ZoneBorderPath, asSprite: false);
        return $"{zoneMap.zones.Count} zone borders";
    }

    // 1 inside a zone, falling to 0 on the border: best minus second-best bilinear weight of the four
    // surrounding zone cells. Smooths the cell staircase into diagonal runs.
    private static float BorderMargin(ReefZoneMap map, float worldX, float worldZ, int[] labels, float[] weights)
    {
        float fx = (worldX - map.origin.x) / map.cellSize - 0.5f;
        float fy = (worldZ - map.origin.y) / map.cellSize - 0.5f;
        int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
        float tx = fx - x0, ty = fy - y0;

        int distinct = 0;
        AddCorner(x0, y0, (1f - tx) * (1f - ty));
        AddCorner(x0 + 1, y0, tx * (1f - ty));
        AddCorner(x0, y0 + 1, (1f - tx) * ty);
        AddCorner(x0 + 1, y0 + 1, tx * ty);
        if (distinct <= 1) return 1f;

        float best = 0f, second = 0f;
        for (int i = 0; i < distinct; i++)
        {
            if (weights[i] > best) { second = best; best = weights[i]; }
            else if (weights[i] > second) second = weights[i];
        }
        return best - second;

        void AddCorner(int cx, int cy, float weight)
        {
            cx = Mathf.Clamp(cx, 0, map.width - 1);
            cy = Mathf.Clamp(cy, 0, map.height - 1);
            int label = map.cells[cy * map.width + cx];
            for (int i = 0; i < distinct; i++)
            {
                if (labels[i] != label) continue;
                weights[i] += weight;
                return;
            }
            labels[distinct] = label;
            weights[distinct] = weight;
            distinct++;
        }
    }

    // White glyph tinted by the legend: three dashes, like the borders on the chart.
    private static Color[] DrawZoneLegendGlyph(int resolution)
    {
        var pixels = new Color[resolution * resolution];
        float aa = 1.5f / resolution;
        for (int y = 0; y < resolution; y++)
        for (int x = 0; x < resolution; x++)
        {
            Vector2 p = new Vector2((x + 0.5f) / resolution, (y + 0.5f) / resolution);
            float distance = float.MaxValue;
            for (int i = 0; i < 3; i++)
            {
                float start = 0.08f + i * 0.31f;
                distance = Mathf.Min(distance, SegmentDistance(p, new Vector2(start, 0.5f), new Vector2(start + 0.2f, 0.5f)) - 0.045f);
            }
            pixels[y * resolution + x] = new Color(1f, 1f, 1f, 1f - Smooth(-aa, aa, distance));
        }
        return pixels;
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static void SavePng(Color[] pixels, int width, int height, string path, bool asSprite)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        try
        {
            texture.SetPixels(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
        }
        finally
        {
            Object.DestroyImmediate(texture);
        }

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = asSprite ? TextureImporterType.Sprite : TextureImporterType.Default;
        if (asSprite) importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = !asSprite;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.maxTextureSize = 2048;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
    }

    private static float Smooth(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    // Straight-alpha "over" compositing.
    private static Color Over(Color top, Color bottom)
    {
        float alpha = top.a + bottom.a * (1f - top.a);
        if (alpha <= 0f) return Color.clear;
        Color rgb = (top * top.a + bottom * bottom.a * (1f - top.a)) / alpha;
        rgb.a = alpha;
        return rgb;
    }

    private static Color Hex(int rgb) =>
        new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);

    private readonly struct Noise
    {
        private readonly float _offsetX;
        private readonly float _offsetY;
        private readonly int _seed;

        public Noise(int seed)
        {
            _seed = seed;
            var random = new System.Random(seed);
            _offsetX = (float)random.NextDouble() * 1000f;
            _offsetY = (float)random.NextDouble() * 1000f;
        }

        public float Value(float x, float y) => Mathf.PerlinNoise(x + _offsetX, y + _offsetY);

        public float Fbm(float x, float y, int octaves)
        {
            float sum = 0f, amplitude = 0.5f, frequency = 1f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Value(x * frequency, y * frequency) * amplitude;
                norm += amplitude;
                amplitude *= 0.5f;
                frequency *= 2.03f;
            }
            return sum / norm;
        }

        public float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + _seed * 2147483647);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0x1000000;
            }
        }
    }
}
