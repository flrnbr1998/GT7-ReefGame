using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

// The coral repository: every living coral with its ecology state (PlantedCoral). Corals no longer grow on
// their own — they come from planting (CoralPlantHandler) and from save games. Also the coral part of the save
// game: all living corals are stored, because the wellness score is derived from their count.
public class TerrainSpawner : MonoBehaviour, ICoralSpawnService, ICoralRegistry, ISaveContributor
{
    [Tooltip("Plantable corals (L-system prefabs). Decor corals are not listed here.")]
    public GameObject[] corals;

    [Inject] private IColorEffectService _colorEffect;

    private readonly List<GameObject> _createdCorals = new List<GameObject>();
    private readonly List<CoralSite> _sites = new List<CoralSite>();
    private readonly List<PlantedCoral> _planted = new List<PlantedCoral>();
    private readonly List<int> _prefabIndices = new List<int>();
    private int _nextId = 1;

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

    public IReadOnlyList<PlantedCoral> Planted
    {
        get
        {
            PruneDestroyed();
            return _planted;
        }
    }

    private int _selectedIndex;

    public void SelectCoral(int index) => _selectedIndex = Mathf.Clamp(index, 0, corals.Length - 1);
    public int CoralCount => corals != null ? corals.Length : 0;
    public string GetCoralName(int index)
    {
        if (corals == null || index < 0 || index >= corals.Length || corals[index] == null) return string.Empty;
        return corals[index].name.Replace("Prefab", "").Replace("Object", "").Trim();
    }

    public GameObject GetCoralPrefab(int index)
    {
        if (corals == null || index < 0 || index >= corals.Length) return null;
        return corals[index];
    }

    public GameObject SpawnCoralAt(Vector3 worldPosition) => SpawnAt(worldPosition, Quaternion.identity, _selectedIndex, false, null);

    // grown: restored from a save — the L-system builds its branches without waiting between segments.
    private GameObject SpawnAt(Vector3 spawnPos, Quaternion rotation, int coralIndex, bool grown, CoralSaveData saved)
    {
        GameObject obj = Instantiate(corals[coralIndex], spawnPos, rotation);
        obj.transform.SetParent(transform);

        ISpawnable spawnable = obj.GetComponent<ISpawnable>();
        if (spawnable != null)
        {
            spawnable.SetStartPosition(spawnPos);
            spawnable.SetParent(obj);
        }

        CoralType type = CoralTypeResolver.FromPrefabName(GetCoralName(coralIndex));
        var planted = new PlantedCoral(_nextId++, type, spawnPos);
        planted.ApplySave(saved);

        _createdCorals.Add(obj);
        _sites.Add(new CoralSite(spawnPos, type));
        _planted.Add(planted);
        _prefabIndices.Add(coralIndex);
        // Left click harvests the coral's stash and seeds once it is grown.
        CoralHarvestTarget.Attach(obj, planted);

        var growth = obj.GetComponent<CoralGrowthBase>();
        growth?.SetColorEffectService(_colorEffect);
        if (growth != null && grown) growth.growthSpeed = 0f;
        // Only grown corals decompose; a coral without an L-system is grown from the start.
        if (growth == null) planted.IsGrown = true;
        else if (growth.IsGrown) planted.IsGrown = true;
        else growth.OnGrown += () => planted.IsGrown = true;

        MeshRenderer mr = obj.GetComponent<MeshRenderer>();
        if (mr != null) mr.enabled = true;

        OnCoralsChanged?.Invoke();
        return obj;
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
            data.corals.Add(_planted[i].ToSave(_prefabIndices[i], _createdCorals[i].transform.rotation));
    }

    public void Restore(SaveGameData data)
    {
        foreach (GameObject coral in _createdCorals)
            if (coral != null) Destroy(coral);
        _createdCorals.Clear();
        _sites.Clear();
        _planted.Clear();
        _prefabIndices.Clear();
        if (data.corals == null || corals == null || corals.Length == 0)
        {
            OnCoralsChanged?.Invoke();
            return;
        }

        foreach (CoralSaveData saved in data.corals)
        {
            int index = PrefabIndexFor(saved);
            if (index >= 0) SpawnAt(saved.position, saved.rotation, index, grown: true, saved);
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
            _planted.RemoveAt(i);
            _prefabIndices.RemoveAt(i);
            removed = true;
        }
        return removed;
    }
}
