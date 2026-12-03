using System.Collections.Generic;
using UnityEngine;
using VContainer;
using VContainer.Unity;

// Planning view (H): radius rings on the ground around the corals near the player (solid = grown, dashed and fainter
// = still growing) in the seed colour of their type, and a small ring in that colour under every lying piece a grown
// coral will decompose (CoralDecomposition.FindCoralFor — the same reach rule as the decomposition itself).
// The view stays on until H is pressed again; while movement is locked (inventory, dialog, crafting, pause) it is
// only hidden and comes back afterwards. Rings are pooled and rebuilt only when their coral or its state changes.
public sealed class PlanningViewController : ITickable, System.IDisposable
{
    private sealed class RingSlot
    {
        public GroundRingView View;
        public int CoralId = -1;
        public bool Grown;
    }

    private readonly IInputService _input;
    private readonly ICoralRegistry _corals;
    private readonly CoralEcologySettings _settings;
    private readonly IHUDService _hud;

    private readonly List<RingSlot> _rings = new List<RingSlot>();
    private readonly List<GroundRingView> _trashMarks = new List<GroundRingView>();
    private readonly List<PlantedCoral> _selected = new List<PlantedCoral>();
    private readonly HashSet<int> _shown = new HashSet<int>();
    private readonly List<EcologyTrash> _trash = new List<EcologyTrash>();
    private readonly List<RingSlot> _free = new List<RingSlot>();
    private Transform _root;
    private Transform _player;
    private bool _on;
    private bool _drawn;
    private float _nextRefresh;

    public bool IsOn => _on;

    public PlanningViewController(IInputService input, ICoralRegistry corals, CoralEcologySettings settings,
                                  IObjectResolver resolver)
    {
        _input = input;
        _corals = corals;
        _settings = settings ?? CoralEcologySettings.CreateDefault();
        resolver.TryResolve(out _hud);
        _corals.OnCoralsChanged += MarkDirty;
    }

    public void Dispose()
    {
        _corals.OnCoralsChanged -= MarkDirty;
        foreach (RingSlot ring in _rings) ring.View.Destroy();
        foreach (GroundRingView mark in _trashMarks) mark.Destroy();
        _rings.Clear();
        _trashMarks.Clear();
        if (_root != null) Object.Destroy(_root.gameObject);
    }

    private CoralPlanningSettings Planning => _settings.planning ?? (_settings.planning = new CoralPlanningSettings());

    private void MarkDirty() => _nextRefresh = 0f;

    public void Tick()
    {
        if (_input.IsPlanningViewToggleTriggered())
        {
            _on = !_on;
            _nextRefresh = 0f;
            _hud?.ShowNotification(_on ? "Planungsansicht an [H]" : "Planungsansicht aus [H]");
        }

        if (!_on || !_input.IsMovementEnabled)
        {
            if (_drawn) HideAll();
            return;
        }
        if (_drawn && Time.unscaledTime < _nextRefresh) return;
        _nextRefresh = Time.unscaledTime + Planning.refreshInterval;
        Refresh();
    }

    private void Refresh()
    {
        if (_player == null)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player == null) return;
            _player = player.transform;
        }
        if (_root == null) _root = new GameObject("PlanningView") { layer = 2 }.transform;
        _drawn = true;

        CoralPlanningSettings planning = Planning;
        Vector3 viewer = _player.position;
        System.Func<float, float, float> ground = GroundRingView.TerrainGround();

        CoralPlanning.SelectRings(viewer, _corals.Planted, planning, _shown, _selected);
        UpdateRings(planning, ground);
        UpdateTrashMarks(planning, viewer, ground);
    }

    private void UpdateRings(CoralPlanningSettings planning, System.Func<float, float, float> ground)
    {
        _shown.Clear();
        foreach (PlantedCoral coral in _selected) _shown.Add(coral.Id);

        // Keep the rings of corals that are still selected, free the others.
        _free.Clear();
        foreach (RingSlot ring in _rings)
        {
            if (ring.CoralId >= 0 && _shown.Contains(ring.CoralId)) continue;
            ring.CoralId = -1;
            ring.View.Hide();
            _free.Add(ring);
        }

        foreach (PlantedCoral coral in _selected)
        {
            RingSlot ring = FindRing(coral.Id);
            if (ring != null && ring.Grown == coral.IsGrown) continue;
            if (ring == null)
            {
                ring = TakeFreeRing();
                ring.CoralId = coral.Id;
            }
            ring.Grown = coral.IsGrown;
            CoralEcologyEntry entry = _settings.Find(coral.Type);
            float radius = entry != null ? entry.radius : 0f;
            if (radius <= 0f)
            {
                ring.View.Hide();
                continue;
            }
            ring.View.Show(coral.Position, radius, CoralPlanning.SegmentCount(radius, planning), ground,
                planning.groundOffset, RingColor(entry, coral.IsGrown ? planning.ringAlpha : planning.growingAlpha),
                planning.lineWidth, !coral.IsGrown, planning.dashLength);
        }
    }

    private RingSlot FindRing(int coralId)
    {
        foreach (RingSlot ring in _rings)
            if (ring.CoralId == coralId) return ring;
        return null;
    }

    private RingSlot TakeFreeRing()
    {
        if (_free.Count > 0)
        {
            RingSlot ring = _free[_free.Count - 1];
            _free.RemoveAt(_free.Count - 1);
            return ring;
        }
        var created = new RingSlot { View = new GroundRingView("CoralRadiusRing", _root) };
        _rings.Add(created);
        return created;
    }

    private void UpdateTrashMarks(CoralPlanningSettings planning, Vector3 viewer, System.Func<float, float, float> ground)
    {
        IReadOnlyList<PlantedCoral> corals = _corals.Planted;
        _trash.Clear();
        foreach (TrashPickupHandler handler in TrashPickupHandler.Active)
        {
            if (handler == null) continue;
            Vector3 position = handler.transform.position;
            if (CoralPlanning.HorizontalDistance(viewer, position) > planning.ringDistance) continue;
            _trash.Add(new EcologyTrash(handler.GetInstanceID(), handler.TrashId, position, !handler.CanBePickedUp));
        }

        int used = 0;
        foreach (EcologyTrash piece in _trash)
        {
            if (used >= planning.maxTrashMarks) break;
            int index = CoralDecomposition.FindCoralFor(piece, corals, _settings);
            if (index < 0) continue;
            CoralEcologyEntry entry = _settings.Find(corals[index].Type);
            if (used >= _trashMarks.Count) _trashMarks.Add(new GroundRingView("TrashOfCoralMark", _root));
            _trashMarks[used].Show(piece.Position, planning.trashMarkRadius, 16, ground, planning.groundOffset * 0.5f,
                RingColor(entry, planning.trashMarkAlpha), planning.trashMarkWidth, false, planning.dashLength);
            used++;
        }
        for (int i = used; i < _trashMarks.Count; i++) _trashMarks[i].Hide();
    }

    private void HideAll()
    {
        _drawn = false;
        _shown.Clear();
        foreach (RingSlot ring in _rings)
        {
            ring.CoralId = -1;
            ring.View.Hide();
        }
        foreach (GroundRingView mark in _trashMarks) mark.Hide();
    }

    public static Color RingColor(CoralEcologyEntry entry, float alpha)
    {
        Color color = entry != null ? entry.seedColor : Color.white;
        color.a = Mathf.Clamp01(alpha);
        return color;
    }
}
