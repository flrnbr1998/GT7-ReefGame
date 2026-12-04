using System.Collections.Generic;
using UnityEngine;
using VContainer;
using VContainer.Unity;

// Planning view (H): radius rings on the ground around the corals near the player (solid = grown, dashed and fainter
// = still growing) in the seed colour of their type, and a small ring in that colour under every lying piece a grown
// coral will decompose (CoralDecomposition.FindCoralFor — the same reach rule as the decomposition itself).
// The view stays on until H is pressed again; while movement is locked (inventory, dialog, crafting, pause) it is
// only hidden and comes back afterwards. Rings are pooled and rebuilt only when their coral or its state changes.
// Decor habitats get a ring of their recipe radius around the anchor in the species colour: solid = inhabited,
// dashed = residents are about to move in (pending), fainter = about to leave.
public sealed class PlanningViewController : ITickable, System.IDisposable
{
    private sealed class RingSlot
    {
        public GroundRingView View;
        public int CoralId = -1;
        public bool Grown;
    }

    private sealed class HabitatRing
    {
        public GroundRingView View;
        public int HabitatId = -1;
        public Vector3 Anchor;
        public float Radius;
        public int State;
    }

    private const int HabitatInhabited = 0;
    private const int HabitatPending = 1;
    private const int HabitatLeaving = 2;

    private readonly IInputService _input;
    private readonly ICoralRegistry _corals;
    private readonly CoralEcologySettings _settings;
    private readonly IHUDService _hud;
    private readonly IHabitatService _habitats;
    private readonly List<HabitatRing> _habitatRings = new List<HabitatRing>();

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
        resolver.TryResolve(out _habitats);
        _corals.OnCoralsChanged += MarkDirty;
        if (_habitats != null)
        {
            _habitats.OnPendingChanged += MarkDirty;
            _habitats.OnHabitatInhabited += HandleHabitatInhabited;
            _habitats.OnHabitatVacated += HandleHabitatChanged;
            _habitats.OnHabitatMoved += HandleHabitatChanged;
        }
    }

    private void HandleHabitatInhabited(Habitat habitat, bool restored) => MarkDirty();

    private void HandleHabitatChanged(Habitat habitat) => MarkDirty();

    public void Dispose()
    {
        _corals.OnCoralsChanged -= MarkDirty;
        if (_habitats != null)
        {
            _habitats.OnPendingChanged -= MarkDirty;
            _habitats.OnHabitatInhabited -= HandleHabitatInhabited;
            _habitats.OnHabitatVacated -= HandleHabitatChanged;
            _habitats.OnHabitatMoved -= HandleHabitatChanged;
        }
        foreach (RingSlot ring in _rings) ring.View.Destroy();
        foreach (HabitatRing ring in _habitatRings) ring.View.Destroy();
        _habitatRings.Clear();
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
        UpdateHabitatRings(planning, viewer, ground);
    }

    // Few habitats (≤ maxHabitatsPerSpecies per species + pending ones), so a linear pass per refresh; a ring is
    // rebuilt only when its habitat, anchor, radius or state changed.
    private void UpdateHabitatRings(CoralPlanningSettings planning, Vector3 viewer, System.Func<float, float, float> ground)
    {
        int used = 0;
        if (_habitats != null)
        {
            foreach (Habitat habitat in _habitats.Habitats)
                ShowHabitatRing(habitat, habitat.IsLeaving ? HabitatLeaving : HabitatInhabited, ref used, planning, viewer, ground);
            foreach (Habitat habitat in _habitats.Pending)
                ShowHabitatRing(habitat, HabitatPending, ref used, planning, viewer, ground);
        }
        for (int i = used; i < _habitatRings.Count; i++)
        {
            _habitatRings[i].HabitatId = -1;
            _habitatRings[i].View.Hide();
        }
    }

    private void ShowHabitatRing(Habitat habitat, int state, ref int used, CoralPlanningSettings planning, Vector3 viewer,
                                 System.Func<float, float, float> ground)
    {
        if (habitat == null || habitat.Radius <= 0f) return;
        if (CoralPlanning.HorizontalDistance(viewer, habitat.AnchorPosition) > planning.ringDistance + habitat.Radius) return;
        if (used >= _habitatRings.Count)
            _habitatRings.Add(new HabitatRing { View = new GroundRingView("HabitatRadiusRing", _root) });
        HabitatRing ring = _habitatRings[used++];
        if (ring.HabitatId == habitat.Id && ring.Anchor == habitat.AnchorPosition &&
            Mathf.Approximately(ring.Radius, habitat.Radius) && ring.State == state && ring.View.Visible) return;

        ring.HabitatId = habitat.Id;
        ring.Anchor = habitat.AnchorPosition;
        ring.Radius = habitat.Radius;
        ring.State = state;
        float alpha = state == HabitatInhabited ? planning.ringAlpha
            : state == HabitatPending ? Mathf.Max(planning.growingAlpha, planning.ringAlpha * 0.7f)
            : planning.growingAlpha;
        ring.View.Show(habitat.AnchorPosition, habitat.Radius, CoralPlanning.SegmentCount(habitat.Radius, planning), ground,
            planning.groundOffset, HabitatSpeciesColors.Of(habitat.Species, alpha), planning.lineWidth,
            state == HabitatPending, planning.dashLength);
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
        foreach (HabitatRing ring in _habitatRings)
        {
            ring.HabitatId = -1;
            ring.View.Hide();
        }
    }

    public static Color RingColor(CoralEcologyEntry entry, float alpha)
    {
        Color color = entry != null ? entry.seedColor : Color.white;
        color.a = Mathf.Clamp01(alpha);
        return color;
    }
}
