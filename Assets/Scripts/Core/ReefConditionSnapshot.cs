using System;
using System.Collections.Generic;

public readonly struct ZoneCondition
{
    public readonly string ZoneId;
    public readonly string DisplayName;
    public readonly ReefGeology Geology;
    public readonly string GeologyName;
    public readonly float AverageDepth;
    public readonly int TrashCount;
    public readonly float Cleanliness;

    public ZoneCondition(string zoneId, string displayName, ReefGeology geology, string geologyName, float averageDepth,
        int trashCount, float cleanliness)
    {
        ZoneId = zoneId ?? string.Empty;
        DisplayName = displayName ?? string.Empty;
        Geology = geology;
        GeologyName = geologyName ?? string.Empty;
        AverageDepth = averageDepth;
        TrashCount = trashCount;
        Cleanliness = cleanliness;
    }

    public static ZoneCondition From(IReefZone zone) => new ZoneCondition(zone.ZoneId, zone.DisplayName, zone.Geology,
        zone.GeologyName, zone.AverageDepth, zone.TrashCount, zone.Cleanliness);
}

public readonly struct TrashTypeCondition
{
    // The spelling first seen; compare with TrashId.Matches.
    public readonly string TrashId;
    public readonly int Count;
    // The zone holding most pieces of this type (empty without zones) — "where exactly?" for flood quests.
    public readonly string HotspotZoneId;
    public readonly int HotspotCount;

    public TrashTypeCondition(string trashId, int count, string hotspotZoneId, int hotspotCount)
    {
        TrashId = trashId;
        Count = count;
        HotspotZoneId = hotspotZoneId ?? string.Empty;
        HotspotCount = hotspotCount;
    }
}

// One lying trash piece as the Gameplay adapter sees it.
public readonly struct LyingTrash
{
    public readonly string TrashId;
    // IReefZoneService.GetZoneIdAt; empty outside every zone.
    public readonly string ZoneId;

    public LyingTrash(string trashId, string zoneId)
    {
        TrashId = trashId;
        ZoneId = zoneId ?? string.Empty;
    }
}

// Value object: the reef state the procedural quests are generated from, captured at one moment.
public sealed class ReefConditionSnapshot
{
    public static readonly ReefConditionSnapshot Empty =
        new ReefConditionSnapshot(Array.Empty<ZoneCondition>(), Array.Empty<TrashTypeCondition>(), 0, 1f);

    public IReadOnlyList<ZoneCondition> Zones { get; }
    // Only trash with a trashId; ordered by count, largest first.
    public IReadOnlyList<TrashTypeCondition> TrashTypes { get; }
    // Every lying piece, with or without trashId.
    public int TotalTrash { get; }
    public float Wellness { get; }

    public ReefConditionSnapshot(IReadOnlyList<ZoneCondition> zones, IReadOnlyList<TrashTypeCondition> trashTypes,
        int totalTrash, float wellness)
    {
        Zones = zones ?? Array.Empty<ZoneCondition>();
        TrashTypes = trashTypes ?? Array.Empty<TrashTypeCondition>();
        TotalTrash = totalTrash;
        Wellness = wellness;
    }

    public static ReefConditionSnapshot Capture(IEnumerable<IReefZone> zones, IEnumerable<LyingTrash> trash, float wellness)
    {
        var zoneConditions = new List<ZoneCondition>();
        if (zones != null)
            foreach (IReefZone zone in zones)
                if (zone != null) zoneConditions.Add(ZoneCondition.From(zone));

        var types = new List<TypeCount>();
        int total = 0;
        if (trash != null)
            foreach (LyingTrash piece in trash)
            {
                total++;
                if (string.IsNullOrWhiteSpace(piece.TrashId)) continue;
                TypeCount type = types.Find(t => TrashId.Matches(t.trashId, piece.TrashId));
                if (type == null) types.Add(type = new TypeCount { trashId = piece.TrashId.Trim() });
                type.Add(piece.ZoneId);
            }

        types.Sort((a, b) => b.count != a.count
            ? b.count.CompareTo(a.count)
            : string.CompareOrdinal(a.trashId, b.trashId));

        var typeConditions = new List<TrashTypeCondition>(types.Count);
        foreach (TypeCount type in types)
        {
            type.Hotspot(out string zoneId, out int zoneCount);
            typeConditions.Add(new TrashTypeCondition(type.trashId, type.count, zoneId, zoneCount));
        }
        return new ReefConditionSnapshot(zoneConditions, typeConditions, total, wellness);
    }

    public bool TryGetZone(string zoneId, out ZoneCondition zone)
    {
        foreach (ZoneCondition candidate in Zones)
            if (string.Equals(candidate.ZoneId, zoneId, StringComparison.OrdinalIgnoreCase))
            {
                zone = candidate;
                return true;
            }
        zone = default;
        return false;
    }

    public int CountOf(string trashId)
    {
        foreach (TrashTypeCondition type in TrashTypes)
            if (TrashId.Matches(type.TrashId, trashId)) return type.Count;
        return 0;
    }

    private sealed class TypeCount
    {
        public string trashId;
        public int count;
        private readonly Dictionary<string, int> _perZone = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        public void Add(string zoneId)
        {
            count++;
            if (string.IsNullOrEmpty(zoneId)) return;
            _perZone.TryGetValue(zoneId, out int inZone);
            _perZone[zoneId] = inZone + 1;
        }

        public void Hotspot(out string zoneId, out int zoneCount)
        {
            zoneId = string.Empty;
            zoneCount = 0;
            foreach (KeyValuePair<string, int> pair in _perZone)
                if (pair.Value > zoneCount || (pair.Value == zoneCount && string.CompareOrdinal(pair.Key, zoneId) < 0))
                {
                    zoneId = pair.Key;
                    zoneCount = pair.Value;
                }
        }
    }
}
