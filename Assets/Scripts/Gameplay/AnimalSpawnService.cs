using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;
using VContainer.Unity;

public class AnimalSpawnService : MonoBehaviour, IAnimalSpawnService
{
    [SerializeField] private GameObject crabPrefab;
    [SerializeField] private GameObject turtlePrefab;
    [SerializeField] private GameObject mantaRayPrefab;
    [SerializeField] private Transform[] spawnPoints;

    [Header("Fallback without spawn points")]
    [SerializeField] private Transform _player;
    [SerializeField] private Terrain _terrain;
    [SerializeField] private Vector2 _spawnDistance = new Vector2(25f, 40f);
    [SerializeField] private float _spawnHeightAboveTerrain = 2f;
    [SerializeField] private float _spawnBehindHalfAngle = 60f;
    [SerializeField] private float _terrainEdgeMargin = 10f;

    [Inject] private IReefStateService _reefState;
    [Inject] private IObjectResolver _container;

    public event Action<AnimalType> OnAnimalSpawned;
    public event Action<AnimalType> OnAnimalDespawned;

    private readonly Dictionary<AnimalType, GameObject> _active = new Dictionary<AnimalType, GameObject>();

    private void Start()
    {
        if (_terrain == null) _terrain = Terrain.activeTerrain;
        if (_player == null)
        {
            GameObject tagged = GameObject.FindWithTag("Player");
            if (tagged != null) _player = tagged.transform;
        }
        _reefState.OnAnimalReturnChanged += OnAnimalReturnChanged;
        foreach (AnimalType type in new[] { AnimalType.Crab, AnimalType.Turtle, AnimalType.MantaRay })
            TryManageAnimal(type, _reefState.IsAnimalReturned(type));
    }

    private void OnDestroy()
    {
        if (_reefState != null) _reefState.OnAnimalReturnChanged -= OnAnimalReturnChanged;
    }

    public bool TryGetPosition(AnimalType type, out Vector3 position)
    {
        if (_active.TryGetValue(type, out GameObject animal) && animal != null)
        {
            position = animal.transform.position;
            return true;
        }
        position = default;
        return false;
    }

    private void OnAnimalReturnChanged(AnimalType type, bool returned) => TryManageAnimal(type, returned);

    private GameObject PrefabFor(AnimalType type) => type switch
    {
        AnimalType.Crab     => crabPrefab,
        AnimalType.Turtle   => turtlePrefab,
        AnimalType.MantaRay => mantaRayPrefab,
        _                   => null,
    };

    private void TryManageAnimal(AnimalType type, bool shouldExist)
    {
        GameObject prefab = PrefabFor(type);
        bool exists = _active.TryGetValue(type, out GameObject current) && current != null;

        if (shouldExist && !exists)
        {
            if (prefab == null) return;
            Vector3 pos = PickSpawnPosition(out Quaternion rotation);
            var instance = Instantiate(prefab, pos, rotation);
            _container?.InjectGameObject(instance);
            _active[type] = instance;
            OnAnimalSpawned?.Invoke(type);
        }
        else if (!shouldExist && exists)
        {
            Destroy(current);
            _active.Remove(type);
            OnAnimalDespawned?.Invoke(type);
        }
    }

    // Without spawn points the animal appears close to the player but behind the camera, so it visibly swims in
    // instead of popping into view or spawning somewhere on the far side of the reef.
    private Vector3 PickSpawnPosition(out Quaternion rotation)
    {
        if (spawnPoints != null && spawnPoints.Length > 0)
        {
            Transform point = spawnPoints[UnityEngine.Random.Range(0, spawnPoints.Length)];
            if (point != null)
            {
                rotation = point.rotation;
                return point.position;
            }
        }

        Vector3 anchor = _player != null ? _player.position : transform.position;
        Camera cam = PS_TiltFive.Core.CameraHelper.Main;
        Vector3 back = cam != null ? -cam.transform.forward : UnityEngine.Random.onUnitSphere;
        back.y = 0f;
        if (back.sqrMagnitude < 1e-4f) back = Vector3.back;
        back.Normalize();

        Vector3 direction = Quaternion.Euler(0f, UnityEngine.Random.Range(-_spawnBehindHalfAngle, _spawnBehindHalfAngle), 0f) * back;
        Vector3 position = anchor + direction * UnityEngine.Random.Range(_spawnDistance.x, _spawnDistance.y);
        rotation = Quaternion.LookRotation(-direction, Vector3.up);

        if (_terrain == null) return position;
        Vector3 origin = _terrain.GetPosition();
        Vector3 size = _terrain.terrainData.size;
        position.x = Mathf.Clamp(position.x, origin.x + _terrainEdgeMargin, origin.x + size.x - _terrainEdgeMargin);
        position.z = Mathf.Clamp(position.z, origin.z + _terrainEdgeMargin, origin.z + size.z - _terrainEdgeMargin);
        position.y = _terrain.SampleHeight(position) + origin.y + _spawnHeightAboveTerrain;
        return position;
    }
}
