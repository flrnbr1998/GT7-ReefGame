using System.Collections.Generic;
using UnityEngine;
using VContainer;
using VContainer.Unity;

// Scene side of the coral ecology: hands the planted corals and the lying trash to ICoralEcologyService on a
// fixed interval, lets the chosen pieces dissolve (TrashPickupHandler.StartDecompose — never OnTrashCollected),
// drops seed capsules next to corals that earned one and keeps the capsules in step with the saved seeds.
public sealed class CoralEcologyDirector : IStartable, ITickable, System.IDisposable
{
    private const float SeedNoticeRange = 25f;
    private const float SeedNoticeCooldown = 20f;

    private readonly ICoralEcologyService _ecology;
    private readonly ICoralRegistry _corals;
    private readonly IHUDService _hud;
    private readonly IFeedbackService _feedback;
    private readonly CoralCatalog _coralCatalog;

    private readonly List<EcologyTrash> _trash = new List<EcologyTrash>();
    private readonly Dictionary<int, TrashPickupHandler> _trashByKey = new Dictionary<int, TrashPickupHandler>();
    private readonly List<DecomposeOrder> _orders = new List<DecomposeOrder>();
    private readonly List<PlantedCoral> _seedsDue = new List<PlantedCoral>();
    private readonly Dictionary<PlantedCoral, List<SeedCapsule>> _capsules = new Dictionary<PlantedCoral, List<SeedCapsule>>();
    private float _accumulated;
    private bool _capsulesDirty = true;
    private float _nextSeedNotice;

    public CoralEcologyDirector(ICoralEcologyService ecology, ICoralRegistry corals, IHUDService hud,
                                IFeedbackService feedback, IObjectResolver resolver)
    {
        _ecology = ecology;
        _corals = corals;
        _hud = hud;
        _feedback = feedback;
        resolver.TryResolve(out _coralCatalog);
    }

    public void Start() => _corals.OnCoralsChanged += MarkCapsulesDirty;

    public void Dispose() => _corals.OnCoralsChanged -= MarkCapsulesDirty;

    private void MarkCapsulesDirty() => _capsulesDirty = true;

    public void Tick()
    {
        if (_capsulesDirty) SyncCapsules();

        _accumulated += Time.deltaTime;
        float interval = _ecology.Settings.tickInterval;
        if (_accumulated < interval) return;
        float deltaTime = _accumulated;
        _accumulated = 0f;

        IReadOnlyList<PlantedCoral> corals = _corals.Planted;
        if (corals.Count == 0) return;
        CollectTrash();
        _orders.Clear();
        _seedsDue.Clear();
        _ecology.Tick(deltaTime, corals, _trash, _orders, _seedsDue);

        foreach (DecomposeOrder order in _orders) StartDecompose(order);
        foreach (PlantedCoral coral in _seedsDue) DropSeed(coral);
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
            _ecology.CancelDecompose(coral, key);
    }

    // ── Seeds ─────────────────────────────────────────────────────────────────

    private void DropSeed(PlantedCoral coral)
    {
        Vector3 position = SeedPosition(coral);
        if (!_ecology.AddSeed(coral, position)) return;
        SpawnCapsule(coral, position);
        NoticeSeed(coral, position);
    }

    private Vector3 SeedPosition(PlantedCoral coral)
    {
        CoralEcologySettings settings = _ecology.Settings;
        float angle = Random.value * Mathf.PI * 2f;
        float distance = Mathf.Lerp(settings.seedDropRadiusMin, Mathf.Max(settings.seedDropRadiusMin, settings.seedDropRadiusMax), Random.value);
        Vector3 position = coral.Position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
        Terrain terrain = Terrain.activeTerrain;
        float ground = terrain != null ? terrain.SampleHeight(position) + terrain.GetPosition().y : coral.Position.y;
        position.y = ground + 0.3f;
        return position;
    }

    private void SpawnCapsule(PlantedCoral coral, Vector3 position)
    {
        SeedCapsule capsule = SeedCapsule.Create(coral, position, SeedColor(coral.Type), HandleCapsulePicked);
        if (!_capsules.TryGetValue(coral, out List<SeedCapsule> list)) _capsules[coral] = list = new List<SeedCapsule>();
        list.Add(capsule);
    }

    private void HandleCapsulePicked(SeedCapsule capsule)
    {
        if (_capsules.TryGetValue(capsule.Coral, out List<SeedCapsule> list)) list.Remove(capsule);
        if (!_ecology.CollectSeed(capsule.Coral, capsule.SeedPosition)) return;
        _feedback?.PlayPickupFeedback(capsule.transform.position);
        _hud?.ShowNotification($"Samen eingesammelt: +1 {CoralTypeNames.DisplayName(capsule.Coral.Type, _coralCatalog)}-Setzling");
    }

    private void NoticeSeed(PlantedCoral coral, Vector3 position)
    {
        if (Time.time < _nextSeedNotice) return;
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null || (player.transform.position - position).sqrMagnitude > SeedNoticeRange * SeedNoticeRange) return;
        _nextSeedNotice = Time.time + SeedNoticeCooldown;
        _hud?.ShowNotification($"Eine {CoralTypeNames.DisplayName(coral.Type, _coralCatalog)} hat einen Samen gebildet");
    }

    // Capsules follow the corals' saved seeds: after loading (Restore) every seed gets its capsule back, capsules
    // of corals that are gone are removed.
    private void SyncCapsules()
    {
        _capsulesDirty = false;
        IReadOnlyList<PlantedCoral> corals = _corals.Planted;
        var alive = new HashSet<PlantedCoral>(corals);
        var gone = new List<PlantedCoral>();
        foreach (KeyValuePair<PlantedCoral, List<SeedCapsule>> pair in _capsules)
        {
            if (alive.Contains(pair.Key)) continue;
            foreach (SeedCapsule capsule in pair.Value)
                if (capsule != null) Object.Destroy(capsule.gameObject);
            gone.Add(pair.Key);
        }
        foreach (PlantedCoral coral in gone) _capsules.Remove(coral);

        foreach (PlantedCoral coral in corals)
        {
            _capsules.TryGetValue(coral, out List<SeedCapsule> existing);
            int have = existing != null ? existing.Count : 0;
            for (int i = have; i < coral.Seeds.Count; i++) SpawnCapsule(coral, coral.Seeds[i]);
        }
    }

    private Color SeedColor(CoralType type)
    {
        CoralEcologyEntry entry = _ecology.Settings.Find(type);
        return entry != null ? entry.seedColor : Color.white;
    }
}
