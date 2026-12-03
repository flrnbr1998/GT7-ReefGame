using System.Collections.Generic;
using UnityEngine;
using VContainer;
using VContainer.Unity;

// Spawns trash over the whole reef (TrashSpawnPlacement) with weighted sorts (TrashSpawnConfig).
// Lives on its own scene object "TrashSpawnSystem" (Riff → Setup Trash Spawner), not on the player.
// A share of the spawns drifts to grown corals (the current carries it there, CoralDecomposition.CatchShare) as
// the sort they decompose. A fresh slot starts with TrashSpawnConfig.startTrashCount pieces, a loaded one with as
// many as lay there when it was saved (StartTrash).
public class TrashSpawnerScript : MonoBehaviour, ITrashSpawnService, ISaveContributor
{
    [Tooltip("Sorts, weights and placement (Riff → Setup Trash Spawner). Without it: objectsToSpawn, equally likely, default placement.")]
    [SerializeField] private TrashSpawnConfig _config;
    [Tooltip("Fallback when no config is assigned or it has nothing to spawn.")]
    public GameObject[] objectsToSpawn;
    [Tooltip("Keeps spawns away from the player. Empty: the object tagged Player.")]
    [SerializeField] private Transform _player;

    // Without a terrain the old behaviour is kept, around this object.
    private const float NoTerrainRadius = 30f;
    private const float DropClearanceRadius = 0.75f;
    // Carried trash lands inside this share of the coral's radius, so the coral reaches it.
    private const float CatchRadiusShare = 0.8f;

    [Inject] private IObjectResolver _container;
    [Inject] private IReefZoneService _zones;
    [Inject] private ICoralRegistry _corals;
    [Inject] private CoralEcologySettings _ecology;
    [Inject] private ISaveGameService _saves;

    private TrashSpawnPlacement _placement;
    private int _blockingMask;
    private bool _warnedEmpty;
    // Set by Restore: pieces lying in the reef when the slot was saved.
    private int _savedLying = -1;

    private void Awake() => _blockingMask = ~LayerMask.GetMask("Water", "UI");

    private void Start()
    {
        if (_player == null)
        {
            GameObject tagged = GameObject.FindWithTag("Player");
            if (tagged != null) _player = tagged.transform;
        }
        SpawnInitialTrash();
    }

    // Trash positions are not saved: every scene start spreads the start (or saved) amount anew.
    private void SpawnInitialTrash()
    {
        bool hasGameState = _saves?.ActiveData != null && _saves.ActiveData.hasGameState;
        int startCount = _config != null ? _config.startTrashCount : TrashSpawnConfig.DefaultStartTrashCount;
        int maxRestored = _config != null ? _config.maxRestoredTrash : TrashSpawnConfig.DefaultMaxRestoredTrash;
        int count = StartTrash.CountFor(hasGameState, _savedLying, startCount, maxRestored);
        for (int i = 0; i < count; i++) SpawnRandomObject(allowCatch: false);
    }

    public GameObject SpawnTrash() => SpawnRandomObject(allowCatch: true);

    // Lying trash only: pieces flying to the camera or dissolving at a coral no longer weigh on the score.
    public float GetScore() => GetTrashScore();

    public float GetTrashScore() => TrashPickupHandler.Active.Count;

    public void Capture(SaveGameData data) => data.lyingTrash = TrashPickupHandler.Active.Count;

    public void Restore(SaveGameData data) => _savedLying = data.lyingTrash;

    public GameObject SpawnRandomObject() => SpawnRandomObject(allowCatch: true);

    private GameObject SpawnRandomObject(bool allowCatch)
    {
        if (_placement == null) _placement = CreatePlacement();
        Vector3? player = _player != null ? _player.position : (Vector3?)null;

        GameObject prefab = null;
        Vector3 position = default;
        if (allowCatch && TryPickCatch(out PlantedCoral coral, out GameObject caught))
        {
            prefab = caught;
            CoralEcologyEntry entry = _ecology.Find(coral.Type);
            position = _placement.FindPositionNear(coral.Position, entry.radius * CatchRadiusShare, player);
        }
        if (prefab == null)
        {
            prefab = PickPrefab();
            if (prefab != null) position = _placement.FindPosition(player);
        }
        if (prefab == null)
        {
            if (!_warnedEmpty) Debug.LogWarning("[TrashSpawner] Nothing to spawn — run Riff → Setup Trash Spawner.", this);
            _warnedEmpty = true;
            return null;
        }

        Quaternion rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        GameObject spawnedObject = Instantiate(prefab, position, rotation);
        _container?.InjectGameObject(spawnedObject);
        return spawnedObject;
    }

    // The current carries this spawn to a grown coral, as one of the sorts it decomposes.
    private bool TryPickCatch(out PlantedCoral coral, out GameObject prefab)
    {
        coral = null;
        prefab = null;
        if (_corals == null || _ecology == null || _config == null) return false;
        IReadOnlyList<PlantedCoral> planted = _corals.Planted;
        if (Random.value >= CoralDecomposition.CatchShare(CoralDecomposition.CountGrown(planted), _ecology)) return false;
        int index = CoralDecomposition.PickCatchCoral(planted, _ecology, Random.value);
        if (index < 0) return false;
        coral = planted[index];
        CoralEcologyEntry entry = _ecology.Find(coral.Type);
        string trashId = entry.trashIds[Random.Range(0, entry.trashIds.Count)];
        TrashSpawnSort sort = _config.FindSort(trashId);
        if (sort == null || !sort.CanSpawn) return false;
        prefab = PickVariant(sort);
        return prefab != null;
    }

    private static GameObject PickVariant(TrashSpawnSort sort)
    {
        var variants = new List<GameObject>();
        foreach (GameObject variant in sort.prefabs)
            if (variant != null) variants.Add(variant);
        return variants.Count > 0 ? variants[Random.Range(0, variants.Count)] : null;
    }

    private GameObject PickPrefab()
    {
        if (_config != null && _config.CanSpawn) return _config.Pick(Random.value, Random.value);
        if (objectsToSpawn == null || objectsToSpawn.Length == 0) return null;
        return objectsToSpawn[Random.Range(0, objectsToSpawn.Length)];
    }

    private TrashSpawnPlacement CreatePlacement()
    {
        TrashSpawnPlacementSettings settings = TrashSpawnConfig.PlacementOrDefault(_config);
        Terrain terrain = Terrain.activeTerrain;
        if (terrain == null || terrain.terrainData == null)
        {
            Debug.LogWarning("[TrashSpawner] No active terrain — spawning around the spawner object.", this);
            Vector3 center = transform.position;
            var around = new Rect(center.x - NoTerrainRadius, center.z - NoTerrainRadius, 2f * NoTerrainRadius, 2f * NoTerrainRadius);
            return new TrashSpawnPlacement(settings, around, null, (x, z) => center.y, () => Random.value);
        }

        Vector3 origin = terrain.GetPosition();
        Vector3 size = terrain.terrainData.size;
        var area = new Rect(origin.x, origin.z, size.x, size.z);
        return new TrashSpawnPlacement(settings, area, _zones,
            (x, z) => terrain.SampleHeight(new Vector3(x, 0f, z)) + origin.y,
            () => Random.value, IsClearDrop);
    }

    // Rejects points inside or above anything but the floor — the reef groups hold invisible blocker cubes
    // that would otherwise catch the trash mid-water.
    private bool IsClearDrop(Vector3 point, float groundHeight)
    {
        if (Physics.CheckSphere(point, DropClearanceRadius, _blockingMask, QueryTriggerInteraction.Ignore)) return false;
        float distance = point.y - groundHeight + 0.5f;
        if (!Physics.Raycast(point, Vector3.down, out RaycastHit hit, distance, _blockingMask, QueryTriggerInteraction.Ignore))
            return true;
        return hit.collider is TerrainCollider;
    }
}
