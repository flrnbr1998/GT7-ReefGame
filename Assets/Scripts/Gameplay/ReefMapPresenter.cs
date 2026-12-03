using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

// Map logic split out of HUDController, which is already the presenter for four overview panels:
// marker collection runs every frame while a map is shown and owns its own quest subscriptions.
// Two views exist (the inventory page and the pop-out window); only the active one is drawn, and the layer
// switches are one state for both.
public sealed class ReefMapPresenter : IDisposable
{
    private static readonly AnimalType[] AllAnimals = (AnimalType[])Enum.GetValues(typeof(AnimalType));

    // Cluster radii in map canvas units, the same units as the marker sizes in ReefMapPanel.
    private const float CoralClusterRadius = 26f;
    private const float TrashClusterRadius = 34f;
    private const int MaxCountLabel = 99;

    private static readonly string[] CoralCountLabels = BuildCountLabels("×");
    private static readonly string[] TrashCountLabels = BuildCountLabels(string.Empty);

    private ReefMapPanel _view;
    private readonly IQuestService _quests;
    private readonly IAnimalSpawnService _animals;
    private readonly ICoralRegistry _corals;
    private readonly IReefZoneService _zones;
    private readonly IInputService _input;
    private readonly QuestObjectiveFormatter _formatter;
    private readonly Transform _player;
    private readonly ReefMapProjection _projection;

    private readonly List<MapMarker> _markers = new List<MapMarker>();
    private readonly List<MapMarker> _coralMarkers = new List<MapMarker>();
    private readonly List<Vector2> _points = new List<Vector2>();
    private readonly List<MapCluster> _clusters = new List<MapCluster>();
    private readonly MapMarkerClusterer _clusterer = new MapMarkerClusterer();
    private readonly StringBuilder _notes = new StringBuilder();
    private readonly bool[] _layerVisible = { true, false, true }; // indexed by MapLayer: corals on, trash off, zones on
    private bool _visible;
    private bool _notesDirty = true;
    private bool _coralsDirty = true;
    private Vector2 _clusteredMapSize;

    public ReefMapPresenter(ReefMapPanel view, IQuestService quests, IAnimalSpawnService animals, ICoralRegistry corals,
        IReefZoneService zones, IInputService input, QuestObjectiveFormatter formatter, Transform player,
        ReefMapProjection projection)
    {
        _quests = quests;
        _animals = animals;
        _corals = corals;
        _zones = zones;
        _input = input;
        _formatter = formatter;
        _player = player;
        _projection = projection;

        _quests.OnQuestRegistered += HandleQuestRegistered;
        _quests.OnQuestStarted += HandleQuestChanged;
        _quests.OnQuestProgressChanged += HandleQuestProgressChanged;
        _quests.OnQuestCompleted += HandleQuestChanged;
        _quests.OnQuestWithdrawn += HandleQuestChanged;
        if (_corals != null) _corals.OnCoralsChanged += HandleCoralsChanged;
        if (_zones != null)
        {
            _zones.OnPlayerZoneChanged += HandlePlayerZoneChanged;
            _zones.OnZoneCleanlinessChanged += HandleZoneCleanlinessChanged;
        }
        Attach(view);
    }

    public void Dispose()
    {
        _quests.OnQuestRegistered -= HandleQuestRegistered;
        _quests.OnQuestStarted -= HandleQuestChanged;
        _quests.OnQuestProgressChanged -= HandleQuestProgressChanged;
        _quests.OnQuestCompleted -= HandleQuestChanged;
        _quests.OnQuestWithdrawn -= HandleQuestChanged;
        if (_corals != null) _corals.OnCoralsChanged -= HandleCoralsChanged;
        if (_zones != null)
        {
            _zones.OnPlayerZoneChanged -= HandlePlayerZoneChanged;
            _zones.OnZoneCleanlinessChanged -= HandleZoneCleanlinessChanged;
        }
        Detach();
    }

    // Switches drawing to another map view; the one left behind gets nothing more (no double marker work).
    public void SetActiveView(ReefMapPanel view)
    {
        if (view == null || view == _view) return;
        Detach();
        Attach(view);
        if (_visible) Tick();
    }

    private void Attach(ReefMapPanel view)
    {
        _view = view;
        _view.OnMapScaleChanged += HandleCoralsChanged;
        _view.OnLayerToggleRequested += ToggleLayer;

        _view.SetAspectRatio(_projection.Aspect);
        foreach (MapLayer layer in Enum.GetValues(typeof(MapLayer)))
            _view.SetLayerVisible(layer, _layerVisible[(int)layer]);
        _view.SetVisible(_visible);
        _notesDirty = true;
        _coralsDirty = true;
    }

    private void Detach()
    {
        if (_view == null) return;
        _view.OnMapScaleChanged -= HandleCoralsChanged;
        _view.OnLayerToggleRequested -= ToggleLayer;
        _view.SetVisible(false);
        _view = null;
    }

    public void SetVisible(bool visible)
    {
        if (visible == _visible) return;
        _visible = visible;
        _view.SetVisible(visible);
        if (!visible) return;

        _notesDirty = true;
        _coralsDirty = true; // dropped corals are only pruned on read, so re-read once per opening
        Tick();
    }

    // Player, animals, NPCs and sinking trash move, so they are re-read every frame — but only while the map
    // is on screen. Corals are static: they are re-clustered only when they change or the zoom does.
    public void Tick()
    {
        if (!_visible) return;

        if (_input != null && _input.IsMapTrashLayerToggleTriggered()) ToggleLayer(MapLayer.Trash);
        if (_input != null && _input.IsMapZoneLayerToggleTriggered()) ToggleLayer(MapLayer.Zones);

        if (_player != null)
            _view.SetPlayerPosition(_projection.WorldToMap(_player.position),
                ReefMapProjection.HeadingToMapRotation(_player.eulerAngles.y));

        // Clustering works in on-screen map pixels; a view that was just laid out (window opened) re-clusters.
        if (_view.MapSize != _clusteredMapSize) _coralsDirty = true;

        CollectMarkers();
        _view.SetMarkers(_markers);

        // The inventory page has no notes any more; they stay dirty until a view with a notes field shows.
        if (!_notesDirty || !_view.HasNotes) return;
        _view.SetNotes(BuildNotes());
        _notesDirty = false;
    }

    private void ToggleLayer(MapLayer layer)
    {
        bool visible = !_layerVisible[(int)layer];
        _layerVisible[(int)layer] = visible;
        _view.SetLayerVisible(layer, visible);
    }

    private void CollectMarkers()
    {
        _markers.Clear();

        // Quest target zones stay on the map with the zone layer off — they are where the player should go.
        if (_zones != null)
            foreach (IReefZone zone in _zones.Zones)
            {
                bool target = IsQuestTarget(zone);
                if (target || _layerVisible[(int)MapLayer.Zones])
                    _markers.Add(MapMarker.Zone(_projection.WorldToMap(zone.LabelPosition), zone.DisplayName,
                        zone == _zones.PlayerZone, target));
            }

        foreach (MapLandmark landmark in MapLandmark.Active)
            _markers.Add(MapMarker.Landmark(_projection.WorldToMap(landmark.LabelPosition), landmark.DisplayName, landmark.MapColor));

        foreach (ReefTradeStation station in ReefTradeStation.Active)
            if (station.Landmark != null && station.Offers.Count > 0)
                _markers.Add(MapMarker.TradeStation(_projection.WorldToMap(station.Landmark.LabelPosition)));

        if (_layerVisible[(int)MapLayer.Corals])
        {
            if (_coralsDirty) RebuildCoralMarkers();
            _markers.AddRange(_coralMarkers);
        }

        if (_layerVisible[(int)MapLayer.Trash]) AddTrashClusters();

        foreach (QuestNpcHandler npc in QuestNpcHandler.Active)
            _markers.Add(MapMarker.QuestGiver(_projection.WorldToMap(npc.transform.position), HasAvailableQuest(npc.GiverName)));

        // Courier animals with an offer waiting for the player are highlighted wherever they swim.
        foreach (AnimalQuestGiver courier in AnimalQuestGiver.Active)
            if (courier.HasPendingOffer)
                _markers.Add(MapMarker.QuestGiver(_projection.WorldToMap(courier.Position), true));

        foreach (AnimalType animal in AllAnimals)
            if (_animals.TryGetPosition(animal, out Vector3 position))
                _markers.Add(MapMarker.Animal(animal, _projection.WorldToMap(position)));
    }

    private void RebuildCoralMarkers()
    {
        _coralsDirty = false;
        _coralMarkers.Clear();
        if (_corals == null) return;

        _clusteredMapSize = _view.MapSize;
        _points.Clear();
        foreach (CoralSite site in _corals.Corals)
            _points.Add(_projection.WorldToMap(site.Position));

        _clusterer.Cluster(_points, _view.MapSize, CoralClusterRadius, _clusters);
        foreach (MapCluster cluster in _clusters)
            _coralMarkers.Add(MapMarker.Coral(cluster.position, cluster.count, CountLabel(CoralCountLabels, cluster.count)));
    }

    private void AddTrashClusters()
    {
        _points.Clear();
        foreach (TrashPickupHandler trash in TrashPickupHandler.Active)
            _points.Add(_projection.WorldToMap(trash.transform.position));

        _clusterer.Cluster(_points, _view.MapSize, TrashClusterRadius, _clusters);
        foreach (MapCluster cluster in _clusters)
            _markers.Add(MapMarker.TrashCluster(cluster.position, cluster.count, CountLabel(TrashCountLabels, cluster.count)));
    }

    // Cached so the per-frame trash clusters allocate no strings; a single item needs no number.
    private static string CountLabel(string[] labels, int count) =>
        count <= 1 ? null : labels[Mathf.Min(count, labels.Length - 1)];

    private static string[] BuildCountLabels(string prefix)
    {
        var labels = new string[MaxCountLabel + 2];
        for (int i = 2; i <= MaxCountLabel; i++) labels[i] = prefix + i;
        labels[MaxCountLabel + 1] = prefix + MaxCountLabel + "+";
        return labels;
    }

    private bool IsQuestTarget(IReefZone zone)
    {
        foreach (QuestDefinition quest in _quests.ActiveQuests)
            if (quest.HasZone && string.Equals(quest.zoneId, zone.ZoneId, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private bool HasAvailableQuest(string giverId)
    {
        foreach (QuestLogEntry entry in _quests.Entries)
            if (entry.Status == QuestStatus.Available && entry.GiverId == giverId) return true;
        return false;
    }

    private string BuildNotes()
    {
        _notes.Clear();
        AppendPlayerZone();
        int questStart = _notes.Length;

        foreach (QuestDefinition quest in _quests.ActiveQuests)
        {
            QuestLogEntry active = _quests.GetEntry(quest);
            if (active == null) continue;
            QuestLogItem item = _formatter.Format(active);
            if (_notes.Length > questStart) _notes.Append('\n');
            _notes.Append("■ ").Append(item.description).Append('\n');
            _notes.Append("    ").Append(item.objectiveLabel);
        }
        if (_notes.Length > questStart) return _notes.ToString();

        foreach (QuestLogEntry entry in _quests.Entries)
        {
            if (entry.Status != QuestStatus.Available) continue;
            QuestLogItem item = _formatter.Format(entry);
            if (_notes.Length > questStart) _notes.Append('\n');
            _notes.Append("□ ").Append(item.giverName).Append(": ").Append(item.description);
        }

        if (_notes.Length == questStart) _notes.Append("Keine offenen Aufgaben.");
        return _notes.ToString();
    }

    // "Nördliche Abbruchkante: stark vermüllt" above the quests, so the note also says where the player is.
    private void AppendPlayerZone()
    {
        IReefZone zone = _zones?.PlayerZone;
        if (zone == null) return;
        _notes.Append("<b>").Append(zone.DisplayName).Append("</b>: ")
              .Append(ReefZoneCleanliness.Describe(zone.CleanlinessLevel)).Append('\n');
    }

    private void HandleQuestRegistered(QuestLogEntry entry) => _notesDirty = true;

    private void HandleQuestChanged(QuestDefinition quest) => _notesDirty = true;

    private void HandleQuestProgressChanged(QuestDefinition quest, int progress) => _notesDirty = true;

    private void HandleCoralsChanged() => _coralsDirty = true;

    private void HandlePlayerZoneChanged(IReefZone previous, IReefZone current) => _notesDirty = true;

    private void HandleZoneCleanlinessChanged(IReefZone zone)
    {
        if (zone == _zones.PlayerZone) _notesDirty = true;
    }
}
