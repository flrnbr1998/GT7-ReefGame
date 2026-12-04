using System;
using System.Collections.Generic;
using UnityEngine;

// What covers the top of the screen; the bar fades out while any of it is open.
public struct CompassBarCover
{
    public bool dialog;
    // Also covers the pop-out map: it is a view of the open inventory and closes with it.
    public bool inventory;
    public bool trade;
    public bool pause;
    public bool decorBuild;

    public bool Any => dialog || inventory || trade || pause || decorBuild;
}

// Compass bar logic (pure C#): heading, which markers, where on the bar, fading and overlaps. Ticked by
// CompassBarController; the view only draws what it gets.
public sealed class CompassBarPresenter : IDisposable
{
    private const int MaxCachedNumber = 1000;

    private readonly ICompassBarView _view;
    private readonly IWorldMarkerSource _source;
    private readonly CompassBarConfig _config;

    private readonly List<CompassMarker> _sites = new List<CompassMarker>();
    private readonly List<Vector3> _trashPoints = new List<Vector3>();
    private readonly List<int> _nearestIndices = new List<int>();
    private readonly List<Vector3> _nearestTrash = new List<Vector3>();
    private readonly List<CompassMarkerLine> _lines = new List<CompassMarkerLine>();

    private static readonly string[] DistanceLabels = new string[MaxCachedNumber];
    private static readonly string[] CountLabels = new string[MaxCachedNumber];
    private static readonly string FarLabel = ">" + (MaxCachedNumber - 1) + " m";

    private float _alpha;
    private bool _shown;
    private float _heading;
    private bool _sitesDirty = true;
    private bool _trashDirty = true;
    private float _siteTimer;
    private float _trashTimer;

    public float Alpha => _alpha;
    public float Heading => _heading;
    public IReadOnlyList<CompassMarkerLine> Lines => _lines;

    public CompassBarPresenter(ICompassBarView view, IWorldMarkerSource source, CompassBarConfig config)
    {
        _view = view;
        _source = source;
        _config = CompassBarConfig.OrDefault(config);

        _source.OnMarkersChanged += HandleMarkersChanged;
        _source.OnTrashChanged += HandleTrashChanged;
        _view.Configure(_config.tickSpacing, _config.edgeFadeFraction);
        _view.SetAlpha(0f);
        _view.SetVisible(false);
    }

    public void Dispose()
    {
        _source.OnMarkersChanged -= HandleMarkersChanged;
        _source.OnTrashChanged -= HandleTrashChanged;
    }

    // deltaTime is unscaled (the pause menu stops time but the bar still has to fade out).
    public void Tick(float deltaTime, CompassBarCover cover, Vector3 viewForward, Vector3 playerPosition)
    {
        UpdateFade(deltaTime, cover.Any);

        _siteTimer -= deltaTime;
        _trashTimer -= deltaTime;
        if (!_shown) return; // nothing to draw; dirty flags and timers wait for the next time it shows

        if (_sitesDirty || _siteTimer <= 0f) RefreshSites();
        if (_trashDirty || _trashTimer <= 0f) RefreshTrash(playerPosition);

        if (CompassBarMath.TryYaw(viewForward, out float heading)) _heading = heading;
        _view.SetHeading(_heading, _config.fieldOfView);

        BuildLines(playerPosition);
        _view.SetMarkers(_lines);
    }

    private void UpdateFade(float deltaTime, bool covered)
    {
        float target = covered ? 0f : 1f;
        float seconds = covered ? _config.fadeOutSeconds : _config.fadeInSeconds;
        float alpha = seconds <= 0f ? target : Mathf.MoveTowards(_alpha, target, deltaTime / seconds);
        if (Mathf.Approximately(alpha, _alpha) && _shown == alpha > 0f) return;

        _alpha = alpha;
        bool shown = alpha > 0f;
        if (shown != _shown)
        {
            _shown = shown;
            _view.SetVisible(shown);
        }
        _view.SetAlpha(alpha);
    }

    private void RefreshSites()
    {
        _sitesDirty = false;
        _siteTimer = _config.siteRefreshSeconds;
        _sites.Clear();
        _source.CollectQuestZones(_sites);
        _source.CollectQuestGivers(_sites);
        _source.CollectLandmarks(_sites);
    }

    private void RefreshTrash(Vector3 playerPosition)
    {
        _trashDirty = false;
        _trashTimer = _config.trashRefreshSeconds;
        _nearestTrash.Clear();
        if (!_config.showTrash || _config.maxTrashMarkers <= 0) return;

        _trashPoints.Clear();
        _source.CollectTrash(_trashPoints);
        CompassBarMath.SelectNearest(_trashPoints, playerPosition, _config.trashRange, _config.maxTrashMarkers, _nearestIndices);
        foreach (int index in _nearestIndices) _nearestTrash.Add(_trashPoints[index]);
    }

    private void BuildLines(Vector3 player)
    {
        _lines.Clear();
        float fov = _config.fieldOfView;

        foreach (CompassMarker site in _sites)
        {
            // Story NPCs without a quest are only drawn on the map.
            if (site.kind == CompassMarkerKind.QuestGiver && site.giverState == QuestGiverMarkerState.None) continue;
            if (!ReferenceEquals(site.anchor, null) && site.anchor == null) continue; // animal destroyed since the refresh

            Vector3 position = site.WorldPosition;
            float delta = CompassBarMath.DeltaAngle(_heading, CompassBarMath.Bearing(player, position));
            bool clamped = false;
            float alpha;
            if (CompassBarMath.IsInView(delta, fov))
            {
                alpha = CompassBarMath.EdgeFade(delta, fov, _config.edgeFadeFraction);
                // Inside the fade zone a clamping marker stays visible instead of fading to nothing.
                if (site.clampToEdge && Mathf.Abs(delta) > fov * 0.5f - _config.edgeClampInset)
                {
                    delta = CompassBarMath.ClampToEdge(delta, fov, _config.edgeClampInset);
                    alpha = _config.clampedAlpha;
                    clamped = true;
                }
            }
            else if (site.clampToEdge)
            {
                delta = CompassBarMath.ClampToEdge(delta, fov, _config.edgeClampInset);
                alpha = _config.clampedAlpha;
                clamped = true;
            }
            else continue;
            if (alpha <= 0f) continue;

            bool named = !clamped && site.label != null && Mathf.Abs(delta) <= _config.nameAngle &&
                         (site.kind == CompassMarkerKind.Landmark || site.kind == CompassMarkerKind.QuestZone);
            _lines.Add(NewLine(site.kind, site.giverState, delta, alpha, site.color, player, position, clamped,
                               named ? site.label : null));
        }

        int trashStart = _lines.Count;
        foreach (Vector3 position in _nearestTrash)
        {
            float delta = CompassBarMath.DeltaAngle(_heading, CompassBarMath.Bearing(player, position));
            if (!CompassBarMath.IsInView(delta, fov)) continue;
            float distance = Vector3.Distance(player, position);
            float alpha = CompassBarMath.EdgeFade(delta, fov, _config.edgeFadeFraction) *
                          CompassBarMath.DistanceAlpha(distance, _config.trashRange, _config.trashMinAlpha);
            if (alpha <= 0f) continue;
            _lines.Add(NewLine(CompassMarkerKind.Trash, QuestGiverMarkerState.None, delta, alpha, Color.white, player,
                               position, false, null));
        }
        CompassBarMath.MergeByAngle(_lines, trashStart, _config.trashMergeAngle);

        float halfWidth = _view.HalfWidth;
        for (int i = 0; i < _lines.Count; i++)
        {
            CompassMarkerLine line = _lines[i];
            line.x = CompassBarMath.BarPosition(line.delta, fov, halfWidth);
            line.countLabel = line.count > 1 ? CountLabel(line.count) : null;
            _lines[i] = line;
        }

        CompassBarMath.ResolveOverlaps(_lines, _config.overlapSpacing, _config.overlapRows);

        if (!_config.showDistance) return;
        int center = CompassBarMath.CenterMostIndex(_lines, _config.distanceAngle);
        if (center < 0) return;
        CompassMarkerLine nearest = _lines[center];
        nearest.distanceLabel = DistanceLabel(nearest.distance);
        _lines[center] = nearest;
    }

    private CompassMarkerLine NewLine(CompassMarkerKind kind, QuestGiverMarkerState state, float delta, float alpha,
                                      Color color, Vector3 player, Vector3 position, bool clamped, string label)
    {
        float height = position.y - player.y;
        return new CompassMarkerLine
        {
            kind = kind,
            giverState = state,
            delta = delta,
            alpha = alpha,
            color = color,
            distance = Vector3.Distance(player, position),
            heightDifference = height,
            heightHint = CompassBarMath.HeightHint(height, _config.heightHintThreshold),
            count = 1,
            clamped = clamped,
            label = label,
        };
    }

    // Cached per value so the per-frame labels allocate nothing after their first use.
    public static string DistanceLabel(float meters)
    {
        int rounded = Mathf.Max(0, Mathf.RoundToInt(meters));
        if (rounded >= MaxCachedNumber) return FarLabel;
        return DistanceLabels[rounded] ?? (DistanceLabels[rounded] = rounded + " m");
    }

    public static string CountLabel(int count)
    {
        int clamped = Mathf.Clamp(count, 0, MaxCachedNumber - 1);
        return CountLabels[clamped] ?? (CountLabels[clamped] = "×" + clamped);
    }

    private void HandleMarkersChanged() => _sitesDirty = true;

    private void HandleTrashChanged() => _trashDirty = true;
}
