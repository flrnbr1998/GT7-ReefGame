using System;
using System.Collections.Generic;
using UnityEngine;

// Pure C# core of the reef zones: lookup over the baked ReefZoneMap, the player's zone with hysteresis and
// trash per zone. A null or invalid map gives a service without zones, so the game runs on without them.
public sealed class ReefZoneService : IReefZoneService, IReefZoneTracking
{
    // Without hysteresis the zone name flickers while the player swims along a border.
    public const float PlayerZoneDwellSeconds = 1.5f;
    public const float PlayerZoneDwellDistance = 4f;

    private sealed class Zone : IReefZone
    {
        private readonly ReefZoneDefinition _definition;

        public Zone(ReefZoneDefinition definition)
        {
            _definition = definition;
            GeologyName = ReefGeologyNames.DisplayName(definition.geology);
            DisplayName = string.IsNullOrWhiteSpace(definition.displayName)
                ? (string.IsNullOrWhiteSpace(definition.autoName) ? GeologyName : definition.autoName)
                : definition.displayName;
        }

        public string ZoneId => _definition.zoneId;
        public string DisplayName { get; }
        public ReefGeology Geology => _definition.geology;
        public string GeologyName { get; }
        public Vector3 Center => _definition.center;
        public Vector3 LabelPosition => _definition.labelPosition;
        public float Area => _definition.area;
        public float AverageDepth => _definition.averageDepth;
        public Color MapColor => _definition.mapColor;
        public int TrashCount { get; private set; }
        public float Cleanliness { get; private set; } = 1f;
        public ReefZoneCleanlinessLevel CleanlinessLevel { get; private set; } = ReefZoneCleanlinessLevel.Clean;

        public bool SetTrashCount(int count)
        {
            if (count == TrashCount) return false;
            TrashCount = count;
            Cleanliness = ReefZoneCleanliness.FromTrash(count, Area);
            CleanlinessLevel = ReefZoneCleanliness.Level(Cleanliness, count);
            return true;
        }
    }

    private readonly ReefZoneMap _map;
    private readonly Zone[] _zones;
    private readonly Dictionary<string, Zone> _byId = new Dictionary<string, Zone>(StringComparer.OrdinalIgnoreCase);
    private readonly int[] _trashCounts;
    private readonly float _dwellSeconds;
    private readonly float _dwellDistance;

    private bool _hasPlayerSample;
    private bool _hasCandidate;
    private Zone _candidate;
    private Vector3 _candidateEntry;
    private float _candidateSeconds;

    public event Action<IReefZone, IReefZone> OnPlayerZoneChanged;
    public event Action<IReefZone> OnZoneCleanlinessChanged;

    public ReefZoneService(ReefZoneMap map,
        float dwellSeconds = PlayerZoneDwellSeconds, float dwellDistance = PlayerZoneDwellDistance)
    {
        _dwellSeconds = dwellSeconds;
        _dwellDistance = dwellDistance;
        _map = map != null && map.IsValid ? map : null;

        int count = _map != null ? Mathf.Min(_map.zones.Count, ReefZoneMap.MaxZoneCount) : 0;
        _zones = new Zone[count];
        for (int i = 0; i < count; i++)
        {
            _zones[i] = new Zone(_map.zones[i]);
            string id = _zones[i].ZoneId;
            if (!string.IsNullOrEmpty(id) && !_byId.ContainsKey(id)) _byId.Add(id, _zones[i]);
        }
        _trashCounts = new int[count];
    }

    public bool HasZones => _zones.Length > 0;
    public IReadOnlyList<IReefZone> Zones => _zones;
    public IReefZone PlayerZone { get; private set; }

    public bool TryGetZoneAt(Vector3 worldPosition, out IReefZone zone)
    {
        zone = ZoneAt(worldPosition);
        return zone != null;
    }

    public string GetZoneIdAt(Vector3 worldPosition) => ZoneAt(worldPosition)?.ZoneId ?? string.Empty;

    public IReefZone GetZone(string zoneId) =>
        !string.IsNullOrWhiteSpace(zoneId) && _byId.TryGetValue(zoneId.Trim(), out Zone zone) ? zone : null;

    public void TrackPlayer(Vector3 playerPosition, float deltaTime)
    {
        if (!HasZones) return;
        Zone here = ZoneAt(playerPosition);

        // The start zone needs no confirmation.
        if (!_hasPlayerSample)
        {
            _hasPlayerSample = true;
            SetPlayerZone(here);
            return;
        }

        if (here == PlayerZone)
        {
            _hasCandidate = false;
            return;
        }

        if (!_hasCandidate || here != _candidate)
        {
            _hasCandidate = true;
            _candidate = here;
            _candidateEntry = playerPosition;
            _candidateSeconds = 0f;
            return;
        }

        _candidateSeconds += Mathf.Max(deltaTime, 0f);
        Vector2 travelled = new Vector2(playerPosition.x - _candidateEntry.x, playerPosition.z - _candidateEntry.z);
        if (_candidateSeconds >= _dwellSeconds || travelled.magnitude >= _dwellDistance) SetPlayerZone(here);
    }

    public void TrackTrash(IReadOnlyList<Vector3> trashPositions)
    {
        if (!HasZones) return;

        Array.Clear(_trashCounts, 0, _trashCounts.Length);
        if (trashPositions != null)
            foreach (Vector3 position in trashPositions)
            {
                int index = _map.ZoneIndexAt(position);
                if (index >= 0 && index < _trashCounts.Length) _trashCounts[index]++;
            }

        for (int i = 0; i < _zones.Length; i++)
            if (_zones[i].SetTrashCount(_trashCounts[i])) OnZoneCleanlinessChanged?.Invoke(_zones[i]);
    }

    private Zone ZoneAt(Vector3 worldPosition)
    {
        if (_map == null) return null;
        int index = _map.ZoneIndexAt(worldPosition);
        return index >= 0 && index < _zones.Length ? _zones[index] : null;
    }

    private void SetPlayerZone(Zone zone)
    {
        _hasCandidate = false;
        if (zone == PlayerZone) return;
        IReefZone previous = PlayerZone;
        PlayerZone = zone;
        OnPlayerZoneChanged?.Invoke(previous, zone);
    }
}
