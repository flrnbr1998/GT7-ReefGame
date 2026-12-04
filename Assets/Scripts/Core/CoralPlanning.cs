using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// Tuning of the planning view (H), the radius at the plant cursor and the decompose stream. Part of
// CoralEcologySettings, so it lives in the coral ecology asset; assets from before it get these defaults.
[Serializable]
public class CoralPlanningSettings
{
    [Header("Which corals get a ring (H)")]
    [Tooltip("Horizontal distance player → coral up to which a ring is shown (m).")]
    public float ringDistance = 60f;
    [Tooltip("A shown ring stays until the coral is this much farther away (m) — no flicker at the edge.")]
    public float ringHysteresis = 5f;
    [Min(1)] public int maxRings = 24;
    [Tooltip("Seconds between two updates of rings and trash marks.")]
    [Min(0.05f)] public float refreshInterval = 0.4f;

    [Header("Ring on the ground")]
    [Tooltip("Height of the ring above the terrain (m).")]
    public float groundOffset = 0.35f;
    [Tooltip("Length of one ring segment (m); more radius → more segments.")]
    [Min(0.1f)] public float segmentLength = 1.5f;
    [Min(3)] public int minSegments = 24;
    [Min(3)] public int maxSegments = 128;
    public float lineWidth = 0.2f;
    [Range(0f, 1f)] public float ringAlpha = 0.75f;
    [Tooltip("Not yet grown corals: dashed and fainter (they decompose only once grown).")]
    [Range(0f, 1f)] public float growingAlpha = 0.35f;
    [Tooltip("Length of one dash of the dashed ring (m).")]
    [Min(0.1f)] public float dashLength = 1.2f;

    [Header("Plant cursor")]
    [Tooltip("Ring of the cursor when it overlaps a coral of the same type: alpha and width ×.")]
    [Range(0f, 1f)] public float overlapAlpha = 1f;
    public float overlapWidthScale = 1.6f;

    [Header("Trash of a coral (H)")]
    public float trashMarkRadius = 0.6f;
    public float trashMarkWidth = 0.08f;
    [Range(0f, 1f)] public float trashMarkAlpha = 0.85f;
    [Min(0)] public int maxTrashMarks = 60;

    [Header("Decompose stream (always)")]
    [Tooltip("Seconds a speck flies from the piece to the coral.")]
    [Min(0.1f)] public float streamFlightSeconds = 1.4f;
    [Range(0f, 1f)] public float streamAlpha = 0.5f;
    public float streamRate = 9f;
}

// What a coral type decomposes and how far, as the UI shows it. Built from CoralEcologySettings.Find — the one
// place of that rule.
public readonly struct CoralDecomposeInfo
{
    public readonly CoralType Type;
    public readonly IReadOnlyList<string> TrashIds;
    public readonly IReadOnlyList<string> TrashNames;
    public readonly float Radius;

    public CoralDecomposeInfo(CoralType type, IReadOnlyList<string> trashIds, IReadOnlyList<string> trashNames, float radius)
    {
        Type = type;
        TrashIds = trashIds;
        TrashNames = trashNames;
        Radius = radius;
    }

    // No ecology entry for the type: nothing to show.
    public bool IsEmpty => TrashIds == null;

    public List<Sprite> Icons(TrashCatalog catalog)
    {
        var icons = new List<Sprite>();
        if (TrashIds == null || catalog == null) return icons;
        foreach (string id in TrashIds)
        {
            Sprite icon = catalog.Find(id)?.icon;
            if (icon != null) icons.Add(icon);
        }
        return icons;
    }
}

// Texts of the planning info: "zersetzt: Strohhalm · 14 m".
public static class CoralPlanningText
{
    public const string Prefix = "zersetzt:";

    public static CoralDecomposeInfo Describe(CoralEcologySettings settings, CoralType type, Func<string, string> trashName)
    {
        CoralEcologyEntry entry = settings?.Find(type);
        if (entry == null) return new CoralDecomposeInfo(type, null, null, 0f);
        var ids = new List<string>();
        var names = new List<string>();
        if (entry.trashIds != null)
            foreach (string id in entry.trashIds)
            {
                if (string.IsNullOrWhiteSpace(id)) continue;
                ids.Add(id);
                string name = trashName != null ? trashName(id) : null;
                names.Add(string.IsNullOrEmpty(name) ? id : name);
            }
        return new CoralDecomposeInfo(type, ids, names, entry.radius);
    }

    public static CoralDecomposeInfo Describe(CoralEcologySettings settings, CoralType type, TrashCatalog catalog) =>
        Describe(settings, type, id => TrashName(catalog, id));

    // "Strohhalm · 14 m"; a coral without sorts: "nichts · 14 m". Empty for an empty info.
    public static string Detail(CoralDecomposeInfo info)
    {
        if (info.IsEmpty) return string.Empty;
        string names = info.TrashNames != null && info.TrashNames.Count > 0 ? string.Join(", ", info.TrashNames) : "nichts";
        return names + " · " + RadiusText(info.Radius);
    }

    public static string Line(CoralDecomposeInfo info) => info.IsEmpty ? string.Empty : Prefix + " " + Detail(info);

    public static string RadiusText(float radius) =>
        Mathf.RoundToInt(Mathf.Max(0f, radius)).ToString(CultureInfo.InvariantCulture) + " m";

    public static string TrashName(TrashCatalog catalog, string trashId)
    {
        TrashCatalog.Entry entry = catalog != null ? catalog.Find(trashId) : null;
        return entry != null && !string.IsNullOrEmpty(entry.displayName) ? entry.displayName : trashId;
    }

    public static string OverlapText(int overlaps)
    {
        if (overlaps <= 0) return string.Empty;
        return overlaps == 1 ? "überlappt 1 gleichartige Koralle" : $"überlappt {overlaps} gleichartige Korallen";
    }
}

// Geometry and choices of the planning view, without any scene.
public static class CoralPlanning
{
    public static int SegmentCount(float radius, CoralPlanningSettings settings)
    {
        int min = Mathf.Max(3, settings.minSegments);
        int max = Mathf.Max(min, settings.maxSegments);
        float circumference = 2f * Mathf.PI * Mathf.Max(0f, radius);
        return Mathf.Clamp(Mathf.CeilToInt(circumference / Mathf.Max(0.1f, settings.segmentLength)), min, max);
    }

    // segments + 1 points on a horizontal circle, the last equal to the first (closed). groundHeight(x, z) → floor
    // height; null = the centre's height. Each point sits offset above it.
    public static void RingPoints(Vector3 center, float radius, int segments, Func<float, float, float> groundHeight,
                                  float offset, List<Vector3> points)
    {
        points.Clear();
        segments = Mathf.Max(3, segments);
        for (int i = 0; i <= segments; i++)
        {
            float angle = (i % segments) * (2f * Mathf.PI / segments);
            float x = center.x + Mathf.Cos(angle) * radius;
            float z = center.z + Mathf.Sin(angle) * radius;
            float y = (groundHeight != null ? groundHeight(x, z) : center.y) + offset;
            points.Add(new Vector3(x, y, z));
        }
    }

    // Corals within ringDistance of the viewer (horizontal), nearest first, at most maxRings. A coral shown before
    // (id in shown) stays up to ringDistance + ringHysteresis and is ranked that much closer, so neither the edge
    // nor two corals at the same distance make rings flicker.
    public static void SelectRings(Vector3 viewer, IReadOnlyList<PlantedCoral> corals, CoralPlanningSettings settings,
                                   ICollection<int> shown, List<PlantedCoral> result)
    {
        result.Clear();
        if (corals == null || settings == null) return;
        float hysteresis = Mathf.Max(0f, settings.ringHysteresis);
        var ranked = new List<KeyValuePair<float, PlantedCoral>>();
        foreach (PlantedCoral coral in corals)
        {
            if (coral == null) continue;
            float distance = HorizontalDistance(viewer, coral.Position);
            bool wasShown = shown != null && shown.Contains(coral.Id);
            if (distance > settings.ringDistance + (wasShown ? hysteresis : 0f)) continue;
            ranked.Add(new KeyValuePair<float, PlantedCoral>(wasShown ? distance - hysteresis : distance, coral));
        }
        ranked.Sort((a, b) => a.Key != b.Key ? a.Key.CompareTo(b.Key) : a.Value.Id.CompareTo(b.Value.Id));
        int max = Mathf.Max(0, settings.maxRings);
        for (int i = 0; i < ranked.Count && i < max; i++) result.Add(ranked[i].Value);
    }

    // Corals of the same type whose radius overlaps the one of a new coral at position (grown or not).
    public static int CountOverlaps(Vector3 position, CoralType type, IReadOnlyList<PlantedCoral> corals,
                                    CoralEcologySettings settings)
    {
        CoralEcologyEntry entry = settings?.Find(type);
        if (entry == null || corals == null) return 0;
        int count = 0;
        foreach (PlantedCoral coral in corals)
        {
            if (coral == null || coral.Type != type) continue;
            if (HorizontalDistance(position, coral.Position) < entry.radius * 2f) count++;
        }
        return count;
    }

    public static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
