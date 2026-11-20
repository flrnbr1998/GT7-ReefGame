using System.Collections.Generic;
using UnityEngine;
using VContainer;
using VContainer.Unity;

// Spawns trash over the whole reef (TrashSpawnPlacement) with weighted sorts (TrashSpawnConfig).
// Lives on its own scene object "TrashSpawnSystem" (Riff → Setup Trash Spawner), not on the player.
public class TrashSpawnerScript : MonoBehaviour, ITrashSpawnService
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

    [Inject] private IObjectResolver _container;
    [Inject] private IReefZoneService _zones;

    private readonly List<GameObject> _spawnedObjects = new List<GameObject>();
    private TrashSpawnPlacement _placement;
    private int _blockingMask;
    private bool _warnedEmpty;

    private void Awake() => _blockingMask = ~LayerMask.GetMask("Water", "UI");

    private void Start()
    {
        if (_player != null) return;
        GameObject tagged = GameObject.FindWithTag("Player");
        if (tagged != null) _player = tagged.transform;
    }

    public GameObject SpawnTrash() => SpawnRandomObject();

    public float GetScore() => GetTrashScore();

    public GameObject SpawnRandomObject()
    {
        GameObject prefab = PickPrefab();
        if (prefab == null)
        {
            if (!_warnedEmpty) Debug.LogWarning("[TrashSpawner] Nothing to spawn — run Riff → Setup Trash Spawner.", this);
            _warnedEmpty = true;
            return null;
        }

        if (_placement == null) _placement = CreatePlacement();
        Vector3 position = _placement.FindPosition(_player != null ? _player.position : (Vector3?)null);
        Quaternion rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        GameObject spawnedObject = Instantiate(prefab, position, rotation);
        _container?.InjectGameObject(spawnedObject);
        _spawnedObjects.Add(spawnedObject);
        return spawnedObject;
    }

    public float GetTrashScore()
    {
        for (int i = _spawnedObjects.Count - 1; i >= 0; i--)
            if (_spawnedObjects[i] == null) _spawnedObjects.RemoveAt(i);
        return _spawnedObjects.Count;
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
