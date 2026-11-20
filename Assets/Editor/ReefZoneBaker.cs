using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Riff → Bake Reef Zones: samples height, slope, rock weight and distance to the MapLandmark reefs from the
// open scene's terrain into a coarse grid, lets ReefZoneBuilder (pure, EditMode-tested) form and name the zones
// and writes Assets/Settings/ReefZoneMap.asset. Re-baking updates the asset in place, so scene references hold.
public static class ReefZoneBaker
{
    public const string MapPath = "Assets/Settings/ReefZoneMap.asset";
    private const string SettingsPath = "Assets/Settings/ReefZoneBakeSettings.asset";
    private const string UnderwaterConfigPath = "Assets/Settings/UnderwaterConfig.asset";
    // Same default as Riff → Setup Underwater when no UnderwaterConfig exists yet.
    private const float SurfaceMarginAboveTerrain = 10f;

    [MenuItem("Riff/Bake Reef Zones")]
    public static void Bake()
    {
        Terrain terrain = Object.FindObjectOfType<Terrain>();
        if (terrain == null || terrain.terrainData == null)
        {
            Debug.LogError("[ReefZoneBaker] No Terrain in the open scene — open Riff.unity first.");
            return;
        }

        ReefZoneBakeSettings settings = LoadOrCreateSettings();
        var existing = AssetDatabase.LoadAssetAtPath<ReefZoneMap>(MapPath);
        var report = new List<string>();

        try
        {
            EditorUtility.DisplayProgressBar("Bake Reef Zones", "Sampling terrain…", 0.1f);
            ReefZoneBakeInput input = Sample(terrain, settings.cellSize, report);

            EditorUtility.DisplayProgressBar("Bake Reef Zones", "Forming zones…", 0.5f);
            ReefZoneBakeResult result = ReefZoneBuilder.Build(input, settings.rules);
            if (result.zones.Count > ReefZoneMap.MaxZoneCount)
            {
                Debug.LogError($"[ReefZoneBaker] {result.zones.Count} zones do not fit the byte grid — lower rules.maxZones.");
                return;
            }

            EditorUtility.DisplayProgressBar("Bake Reef Zones", "Writing zone map…", 0.9f);
            int keptNames = AdoptNamesEditedOnMap(existing, settings);
            float surface = ResolveSurfaceHeight(terrain, out string surfaceSource);
            ReefZoneMap map = existing != null ? existing : CreateMap();
            Write(map, input, result, settings, surface, report);

            EditorUtility.SetDirty(map);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();

            ReportOrphanedOverrides(settings, result, report);
            if (keptNames > 0) report.Add($"{keptNames} name(s) edited on the map asset moved to the settings overrides");
            if (result.zones.Count < settings.rules.minZones)
                report.Add($"only {result.zones.Count} zones (< minZones {settings.rules.minZones}) — lower minZoneArea or widen the geology thresholds");

            Debug.Log($"[ReefZoneBaker] {result.zones.Count} zones from {result.initialRegionCount} raw regions on a " +
                      $"{result.width}×{result.height} grid ({settings.cellSize:0.#} m cells, depth below {surface:0.#} m from {surfaceSource}):\n  " +
                      string.Join("\n  ", report) +
                      "\nNext: Riff → Bake Reef Map (zone borders), Riff → Setup Inventory Panel, Riff → Setup Zone UI.", map);
            Selection.activeObject = map;
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    private static ReefZoneBakeSettings LoadOrCreateSettings()
    {
        var settings = AssetDatabase.LoadAssetAtPath<ReefZoneBakeSettings>(SettingsPath);
        if (settings != null) return settings;

        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
        settings = ScriptableObject.CreateInstance<ReefZoneBakeSettings>();
        AssetDatabase.CreateAsset(settings, SettingsPath);
        AssetDatabase.SaveAssets();
        return settings;
    }

    private static ReefZoneMap CreateMap()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(MapPath));
        var map = ScriptableObject.CreateInstance<ReefZoneMap>();
        AssetDatabase.CreateAsset(map, MapPath);
        return map;
    }

    // ── Sampling ──────────────────────────────────────────────────────────────

    private static ReefZoneBakeInput Sample(Terrain terrain, float cellSize, List<string> report)
    {
        TerrainData data = terrain.terrainData;
        Vector3 origin = terrain.transform.position;
        Vector3 size = data.size;
        int width = Mathf.Max(1, Mathf.CeilToInt(size.x / cellSize));
        int height = Mathf.Max(1, Mathf.CeilToInt(size.z / cellSize));
        var input = new ReefZoneBakeInput(width, height, cellSize, new Vector2(origin.x, origin.z));

        int rockLayer = ReefMapBaker.FindRockLayer(data);
        int aw = data.alphamapWidth, ah = data.alphamapHeight;
        float[,,] alphas = rockLayer >= 0 ? data.GetAlphamaps(0, 0, aw, ah) : null;
        if (rockLayer < 0) report.Add("no terrain layer named *rock* — every cell counts as sand");

        float min = float.MaxValue, max = float.MinValue;
        var local = new float[input.Count];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int i = y * width + x;
            float u = Mathf.Clamp01((x + 0.5f) * cellSize / size.x);
            float v = Mathf.Clamp01((y + 0.5f) * cellSize / size.z);
            local[i] = data.GetInterpolatedHeight(u, v);
            min = Mathf.Min(min, local[i]);
            max = Mathf.Max(max, local[i]);

            input.floorHeight[i] = origin.y + local[i];
            input.slopeDegrees[i] = data.GetSteepness(u, v);
            if (alphas != null)
            {
                // GetAlphamaps is indexed [z, x, layer].
                int ax = Mathf.Clamp(Mathf.FloorToInt(u * aw), 0, aw - 1);
                int az = Mathf.Clamp(Mathf.FloorToInt(v * ah), 0, ah - 1);
                input.rockWeight[i] = alphas[az, ax, rockLayer];
            }
        }

        float range = Mathf.Max(max - min, 1e-4f);
        for (int i = 0; i < input.Count; i++) input.relativeHeight[i] = (local[i] - min) / range;

        SampleLandmarkDistance(input, report);
        return input;
    }

    // Footprint = union of the silhouette renderers' XZ bounds (or the hand-set outline circle), then a chamfer
    // distance transform gives meters to the nearest reef for every cell.
    private static void SampleLandmarkDistance(ReefZoneBakeInput input, List<string> report)
    {
        MapLandmark[] landmarks = Object.FindObjectsOfType<MapLandmark>();
        if (landmarks.Length == 0)
        {
            report.Add("no MapLandmark in the scene — no Riffsaum zones (run Riff → Setup Map Landmarks)");
            return;
        }

        var inside = new bool[input.Count];
        foreach (MapLandmark landmark in landmarks)
        {
            if (landmark.OutlineRadius > 0f)
            {
                Vector3 center = landmark.CalculateBounds().center;
                MarkCircle(input, inside, new Vector2(center.x, center.z), landmark.OutlineRadius);
                continue;
            }
            foreach (Renderer renderer in landmark.GetComponentsInChildren<Renderer>())
                if (MapLandmark.IsPartOfSilhouette(renderer)) MarkRect(input, inside, renderer.bounds);
        }

        const float Diagonal = 1.4142f;
        int width = input.width, height = input.height;
        float[] distance = input.landmarkDistance;
        for (int i = 0; i < distance.Length; i++) distance[i] = inside[i] ? 0f : float.PositiveInfinity;

        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int i = y * width + x;
            float d = distance[i];
            if (x > 0) d = Mathf.Min(d, distance[i - 1] + 1f);
            if (y > 0) d = Mathf.Min(d, distance[i - width] + 1f);
            if (x > 0 && y > 0) d = Mathf.Min(d, distance[i - width - 1] + Diagonal);
            if (x < width - 1 && y > 0) d = Mathf.Min(d, distance[i - width + 1] + Diagonal);
            distance[i] = d;
        }
        for (int y = height - 1; y >= 0; y--)
        for (int x = width - 1; x >= 0; x--)
        {
            int i = y * width + x;
            float d = distance[i];
            if (x < width - 1) d = Mathf.Min(d, distance[i + 1] + 1f);
            if (y < height - 1) d = Mathf.Min(d, distance[i + width] + 1f);
            if (x < width - 1 && y < height - 1) d = Mathf.Min(d, distance[i + width + 1] + Diagonal);
            if (x > 0 && y < height - 1) d = Mathf.Min(d, distance[i + width - 1] + Diagonal);
            distance[i] = d;
        }
        for (int i = 0; i < distance.Length; i++) distance[i] *= input.cellSize;

        report.Add($"{landmarks.Length} landmark reef(s) as Riffsaum seeds");
    }

    private static void MarkRect(ReefZoneBakeInput input, bool[] inside, Bounds bounds)
    {
        int minX = Mathf.Max(0, Mathf.FloorToInt((bounds.min.x - input.origin.x) / input.cellSize));
        int maxX = Mathf.Min(input.width - 1, Mathf.FloorToInt((bounds.max.x - input.origin.x) / input.cellSize));
        int minY = Mathf.Max(0, Mathf.FloorToInt((bounds.min.z - input.origin.y) / input.cellSize));
        int maxY = Mathf.Min(input.height - 1, Mathf.FloorToInt((bounds.max.z - input.origin.y) / input.cellSize));
        for (int y = minY; y <= maxY; y++)
        for (int x = minX; x <= maxX; x++)
            inside[y * input.width + x] = true;
    }

    private static void MarkCircle(ReefZoneBakeInput input, bool[] inside, Vector2 center, float radius)
    {
        for (int y = 0; y < input.height; y++)
        for (int x = 0; x < input.width; x++)
            if ((input.CellCenter(x, y) - center).sqrMagnitude <= radius * radius) inside[y * input.width + x] = true;
    }

    private static float ResolveSurfaceHeight(Terrain terrain, out string source)
    {
        var config = AssetDatabase.LoadAssetAtPath<UnderwaterConfig>(UnderwaterConfigPath);
        if (config != null)
        {
            source = "UnderwaterConfig";
            return config.surfaceHeight;
        }
        source = "terrain top + 10 m (no UnderwaterConfig)";
        return terrain.transform.position.y + terrain.terrainData.bounds.max.y + SurfaceMarginAboveTerrain;
    }

    // ── Output ────────────────────────────────────────────────────────────────

    private static void Write(ReefZoneMap map, ReefZoneBakeInput input, ReefZoneBakeResult result,
        ReefZoneBakeSettings settings, float surface, List<string> report)
    {
        map.origin = input.origin;
        map.cellSize = input.cellSize;
        map.width = result.width;
        map.height = result.height;
        map.cells = new byte[result.cells.Length];
        for (int i = 0; i < result.cells.Length; i++) map.cells[i] = (byte)result.cells[i];

        map.zones = new List<ReefZoneDefinition>(result.zones.Count);
        foreach (ReefZoneSeed seed in result.zones)
        {
            string overrideName = settings.OverrideFor(seed.zoneId);
            float labelFloor = SampleFloor(input, seed.labelPoint, seed.averageFloorHeight);
            map.zones.Add(new ReefZoneDefinition
            {
                zoneId = seed.zoneId,
                autoName = seed.autoName,
                displayName = overrideName ?? seed.autoName,
                geology = seed.geology,
                center = new Vector3(seed.centroid.x, seed.averageFloorHeight, seed.centroid.y),
                labelPosition = new Vector3(seed.labelPoint.x, labelFloor, seed.labelPoint.y),
                area = seed.area,
                averageDepth = Mathf.Max(0f, surface - seed.averageFloorHeight),
                mapColor = settings.ColorFor(seed.geology),
            });

            string name = overrideName != null ? $"{overrideName} (auto: {seed.autoName})" : seed.autoName;
            report.Add($"{seed.zoneId,-18} {name} · {ReefGeologyNames.DisplayName(seed.geology)} · {seed.area / 10000f:0.0} ha");
        }
    }

    private static float SampleFloor(ReefZoneBakeInput input, Vector2 world, float fallback)
    {
        int x = Mathf.FloorToInt((world.x - input.origin.x) / input.cellSize);
        int y = Mathf.FloorToInt((world.y - input.origin.y) / input.cellSize);
        if (x < 0 || y < 0 || x >= input.width || y >= input.height) return fallback;
        return input.floorHeight[y * input.width + x];
    }

    // A name typed straight into the map asset would be overwritten by the bake; moving it into the settings
    // overrides first keeps it — the zoneId is the stable key. An existing settings override always wins, so a
    // name changed in the settings is not undone by the stale copy the last bake wrote into the map.
    private static int AdoptNamesEditedOnMap(ReefZoneMap existing, ReefZoneBakeSettings settings)
    {
        if (existing == null || existing.zones == null) return 0;
        int adopted = 0;
        foreach (ReefZoneDefinition zone in existing.zones)
        {
            if (string.IsNullOrWhiteSpace(zone.zoneId) || string.IsNullOrWhiteSpace(zone.displayName)) continue;
            string name = zone.displayName.Trim();
            if (name == zone.autoName || settings.OverrideFor(zone.zoneId) != null) continue;
            settings.SetOverride(zone.zoneId, name);
            adopted++;
        }
        return adopted;
    }

    // Overrides are never deleted: a zone can come back with the same id after the thresholds are tuned back.
    private static void ReportOrphanedOverrides(ReefZoneBakeSettings settings, ReefZoneBakeResult result, List<string> report)
    {
        var ids = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        foreach (ReefZoneSeed seed in result.zones) ids.Add(seed.zoneId);
        foreach (ReefZoneBakeSettings.NameOverride entry in settings.nameOverrides)
            if (!string.IsNullOrWhiteSpace(entry.zoneId) && !ids.Contains(entry.zoneId))
                report.Add($"name override for '{entry.zoneId}' (\"{entry.displayName}\") matches no zone in this bake — kept");
    }
}
