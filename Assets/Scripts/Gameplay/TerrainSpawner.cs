using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using VContainer;

// Also the coral part of the save game: all living corals (spawned and planted) are stored, because the
// wellness score is derived from their count — keeping only the planted ones would drop the reef's health on load.
public class TerrainSpawner : MonoBehaviour, ICoralSpawnService, ICoralRegistry, ISaveContributor
{
    public Terrain terrain;
    public int textureIndex;

    public GameObject[] corals;
    public GameObject player;
    public float maxDistance = 10;

    [Inject] private IColorEffectService _colorEffect;

    private List<Vector3> _positions;
    private readonly List<GameObject> _createdCorals = new List<GameObject>();
    private readonly List<CoralSite> _sites = new List<CoralSite>();
    private readonly List<int> _prefabIndices = new List<int>();

    public event Action OnCoralsChanged;

    // Parallel to _createdCorals; destroyed corals are dropped lazily on the next read.
    public IReadOnlyList<CoralSite> Corals
    {
        get
        {
            PruneDestroyed();
            return _sites;
        }
    }

    void Start()
    {
        _positions = new TerrainTextureQuery(terrain, textureIndex).GetSpawnablePositions();
    }

    private int _selectedIndex;

    public void SelectCoral(int index) => _selectedIndex = Mathf.Clamp(index, 0, corals.Length - 1);
    public int CoralCount => corals != null ? corals.Length : 0;
    public string GetCoralName(int index)
    {
        if (corals == null || index < 0 || index >= corals.Length) return string.Empty;
        return corals[index].name.Replace("Prefab", "").Replace("Object", "").Trim();
    }

    public GameObject GetCoralPrefab(int index)
    {
        if (corals == null || index < 0 || index >= corals.Length) return null;
        return corals[index];
    }

    public GameObject SpawnCoral() => SpawnAt(GetRandomPosition(), UnityEngine.Random.Range(0, corals.Length));

    public GameObject SpawnCoralAt(Vector3 worldPosition) => SpawnAt(worldPosition, _selectedIndex);

    private GameObject SpawnAt(Vector3 spawnPos, int coralIndex) => SpawnAt(spawnPos, Quaternion.identity, coralIndex, false);

    // grown: restored from a save — the L-system builds its branches without waiting between segments.
    private GameObject SpawnAt(Vector3 spawnPos, Quaternion rotation, int coralIndex, bool grown)
    {
        GameObject obj = Instantiate(corals[coralIndex], spawnPos, rotation);
        obj.transform.SetParent(transform);

        ISpawnable spawnable = obj.GetComponent<ISpawnable>();
        if (spawnable != null)
        {
            spawnable.SetStartPosition(spawnPos);
            spawnable.SetParent(obj);
        }

        _createdCorals.Add(obj);
        _sites.Add(new CoralSite(spawnPos, CoralTypeResolver.FromPrefabName(GetCoralName(coralIndex))));
        _prefabIndices.Add(coralIndex);
        var growth = obj.GetComponent<CoralGrowthBase>();
        growth?.SetColorEffectService(_colorEffect);
        if (growth != null && grown) growth.growthSpeed = 0f;

        MeshRenderer mr = obj.GetComponent<MeshRenderer>();
        if (mr != null) mr.enabled = true;

        OnCoralsChanged?.Invoke();
        return obj;
    }

    private Vector3 GetRandomPosition()
    {
        Vector3 playerPos = player.transform.position;
        float maxSqr = maxDistance * maxDistance;

        List<Vector3> nearby = _positions
            .Where(p => (p - playerPos).sqrMagnitude <= maxSqr)
            .ToList();

        return nearby.Count > 0
            ? nearby[UnityEngine.Random.Range(0, nearby.Count)]
            : _positions[UnityEngine.Random.Range(0, _positions.Count)];
    }

    public float GetScore()
    {
        if (PruneDestroyed()) OnCoralsChanged?.Invoke();
        return _createdCorals.Count;
    }

    public void Capture(SaveGameData data)
    {
        PruneDestroyed();
        data.corals = new List<CoralSaveData>(_createdCorals.Count);
        for (int i = 0; i < _createdCorals.Count; i++)
        {
            Transform coral = _createdCorals[i].transform;
            data.corals.Add(new CoralSaveData
            {
                prefabIndex = _prefabIndices[i],
                type = _sites[i].Type,
                position = _sites[i].Position,
                rotation = coral.rotation,
            });
        }
    }

    public void Restore(SaveGameData data)
    {
        foreach (GameObject coral in _createdCorals)
            if (coral != null) Destroy(coral);
        _createdCorals.Clear();
        _sites.Clear();
        _prefabIndices.Clear();
        if (data.corals == null || corals == null || corals.Length == 0) return;

        foreach (CoralSaveData saved in data.corals)
        {
            int index = PrefabIndexFor(saved);
            if (index >= 0) SpawnAt(saved.position, saved.rotation, index, grown: true);
        }
    }

    // The saved index, unless the prefab list changed since: then the first prefab of the saved type.
    private int PrefabIndexFor(CoralSaveData saved)
    {
        if (saved == null) return -1;
        if (saved.prefabIndex >= 0 && saved.prefabIndex < corals.Length && corals[saved.prefabIndex] != null &&
            CoralTypeResolver.FromPrefabName(GetCoralName(saved.prefabIndex)) == saved.type)
            return saved.prefabIndex;
        for (int i = 0; i < corals.Length; i++)
            if (corals[i] != null && CoralTypeResolver.FromPrefabName(GetCoralName(i)) == saved.type) return i;
        return -1;
    }

    private bool PruneDestroyed()
    {
        bool removed = false;
        for (int i = _createdCorals.Count - 1; i >= 0; i--)
        {
            if (_createdCorals[i] != null) continue;
            _createdCorals.RemoveAt(i);
            _sites.RemoveAt(i);
            _prefabIndices.RemoveAt(i);
            removed = true;
        }
        return removed;
    }
}
