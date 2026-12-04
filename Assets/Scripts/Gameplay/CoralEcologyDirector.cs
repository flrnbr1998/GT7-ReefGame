using System.Collections.Generic;
using UnityEngine;
using VContainer;
using VContainer.Unity;

// Scene side of the coral ecology: hands the planted corals and the lying trash to ICoralEcologyService on a
// fixed interval, lets the chosen pieces dissolve (TrashPickupHandler.StartDecompose — never OnTrashCollected),
// keeps the harvest glow of every coral in step with its stash and seeds (OnHarvestableChanged, no polling) and
// carries out a harvest when the player clicks a coral (CoralHarvestTarget).
public sealed class CoralEcologyDirector : IStartable, ITickable, System.IDisposable
{
    private const float HarvestNoticeRange = 25f;
    private const float HarvestNoticeCooldown = 20f;

    private readonly ICoralEcologyService _ecology;
    private readonly ICoralRegistry _corals;
    private readonly IHUDService _hud;
    private readonly IFeedbackService _feedback;
    private readonly CoralCatalog _coralCatalog;
    private readonly TrashCatalog _trashCatalog;

    private readonly List<EcologyTrash> _trash = new List<EcologyTrash>();
    private readonly Dictionary<int, TrashPickupHandler> _trashByKey = new Dictionary<int, TrashPickupHandler>();
    private readonly List<DecomposeOrder> _orders = new List<DecomposeOrder>();
    private float _accumulated;
    private bool _glowDirty = true;
    private float _nextHarvestNotice;

    public CoralEcologyDirector(ICoralEcologyService ecology, ICoralRegistry corals, IHUDService hud,
                                IFeedbackService feedback, IObjectResolver resolver)
    {
        _ecology = ecology;
        _corals = corals;
        _hud = hud;
        _feedback = feedback;
        resolver.TryResolve(out _coralCatalog);
        resolver.TryResolve(out _trashCatalog);
    }

    public void Start()
    {
        _corals.OnCoralsChanged += MarkGlowDirty;
        _ecology.OnHarvestableChanged += HandleHarvestableChanged;
        CoralHarvestTarget.OnHarvestRequested += HandleHarvestRequested;
    }

    public void Dispose()
    {
        _corals.OnCoralsChanged -= MarkGlowDirty;
        _ecology.OnHarvestableChanged -= HandleHarvestableChanged;
        CoralHarvestTarget.OnHarvestRequested -= HandleHarvestRequested;
    }

    private void MarkGlowDirty() => _glowDirty = true;

    public void Tick()
    {
        // New or restored corals (loading a save brings stash and seeds back without any ecology event).
        if (_glowDirty) RefreshAllGlows();

        _accumulated += Time.deltaTime;
        float interval = _ecology.Settings.tickInterval;
        if (_accumulated < interval) return;
        float deltaTime = _accumulated;
        _accumulated = 0f;

        IReadOnlyList<PlantedCoral> corals = _corals.Planted;
        if (corals.Count == 0) return;
        CollectTrash();
        _orders.Clear();
        _ecology.Tick(deltaTime, corals, _trash, _orders);

        foreach (DecomposeOrder order in _orders) StartDecompose(order);
    }

    private void CollectTrash()
    {
        _trash.Clear();
        _trashByKey.Clear();
        foreach (TrashPickupHandler handler in TrashPickupHandler.Active)
        {
            if (handler == null) continue;
            int key = handler.GetInstanceID();
            _trashByKey[key] = handler;
            _trash.Add(new EcologyTrash(key, handler.TrashId, handler.transform.position, !handler.CanBePickedUp));
        }
    }

    private void StartDecompose(DecomposeOrder order)
    {
        PlantedCoral coral = order.Coral;
        int key = order.TrashKey;
        if (!_trashByKey.TryGetValue(key, out TrashPickupHandler handler) || handler == null ||
            !handler.StartDecompose(order.Seconds, SeedColor(coral.Type), completed =>
            {
                if (completed) _ecology.CompleteDecompose(coral, key);
                else _ecology.CancelDecompose(coral, key);
            }))
        {
            _ecology.CancelDecompose(coral, key);
            return;
        }
        // The thread of specks piece → coral, always (not only in the planning view).
        DecomposeEffect.PlayStream(handler.transform.position + Vector3.up * 0.2f, CoralAnchor(coral), order.Seconds,
            SeedColor(coral.Type), _ecology.Settings.planning);
    }

    private static Vector3 CoralAnchor(PlantedCoral coral)
    {
        CoralHarvestTarget target = CoralHarvestTarget.Find(coral);
        Collider collider = target != null ? target.GetComponentInChildren<Collider>() : null;
        return collider != null ? collider.bounds.center : coral.Position + Vector3.up;
    }

    // ── Harvest ───────────────────────────────────────────────────────────────

    private void HandleHarvestRequested(CoralHarvestTarget target)
    {
        if (target == null) return;
        CoralHarvest harvest = _ecology.Harvest(target.Coral);
        // Nothing to harvest: nothing happens, no error sound.
        if (harvest.IsEmpty) return;
        _feedback?.PlayPickupFeedback(target.transform.position);
        _hud?.ShowNotification(CoralHarvestText.Describe(harvest, TrashName, CoralName(harvest.Type)));
    }

    private void HandleHarvestableChanged(PlantedCoral coral)
    {
        CoralHarvestTarget target = CoralHarvestTarget.Find(coral);
        if (target == null) return;
        bool wasHarvestable = target.GlowLevel > 0f;
        UpdateGlow(target);
        if (!wasHarvestable && target.GlowLevel > 0f) NoticeHarvest(coral, target.transform.position);
    }

    private void RefreshAllGlows()
    {
        _glowDirty = false;
        foreach (PlantedCoral coral in _corals.Planted)
        {
            CoralHarvestTarget target = CoralHarvestTarget.Find(coral);
            if (target != null) UpdateGlow(target);
        }
    }

    private void UpdateGlow(CoralHarvestTarget target)
    {
        PlantedCoral coral = target.Coral;
        CoralHarvestGlowSettings settings = _ecology.Settings.harvestGlow ?? new CoralHarvestGlowSettings();
        float level = CoralHarvestGlow.Level(coral, _ecology.StashCapacity(coral.Type), settings);
        target.ShowHarvest(level, CoralHarvestGlow.Tint(SeedColor(coral.Type), settings), settings);
    }

    private void NoticeHarvest(PlantedCoral coral, Vector3 position)
    {
        if (Time.time < _nextHarvestNotice) return;
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null || (player.transform.position - position).sqrMagnitude > HarvestNoticeRange * HarvestNoticeRange) return;
        _nextHarvestNotice = Time.time + HarvestNoticeCooldown;
        _hud?.ShowNotification($"Deine {CoralName(coral.Type)} ist bereit zur Ernte", NotificationKind.Habitat);
    }

    private string CoralName(CoralType type) => CoralTypeNames.DisplayName(type, _coralCatalog);

    private string TrashName(string trashId)
    {
        TrashCatalog.Entry entry = _trashCatalog != null ? _trashCatalog.Find(trashId) : null;
        return entry != null && !string.IsNullOrEmpty(entry.displayName) ? entry.displayName : trashId;
    }

    private Color SeedColor(CoralType type)
    {
        CoralEcologyEntry entry = _ecology.Settings.Find(type);
        return entry != null ? entry.seedColor : Color.white;
    }
}
