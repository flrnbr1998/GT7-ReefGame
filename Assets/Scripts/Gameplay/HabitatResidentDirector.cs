using System.Collections.Generic;
using UnityEngine;

// Shows the residents of the inhabited habitats (IHabitatService): one HabitatResidentGroup per habitat, built from
// the HabitatSpeciesCatalog, swimming in on a move-in, following a moved anchor, swimming out on a move-out. Pure
// look — the habitat state, its bonus and the residents cap live in the service and run without this (no catalog,
// missing prefab, group out of LOD range). Built at runtime on "HabitatSystem" by the GameLifetimeScope.
public sealed class HabitatResidentDirector : MonoBehaviour
{
    private readonly List<HabitatResidentGroup> _groups = new List<HabitatResidentGroup>();
    private readonly Dictionary<Habitat, HabitatResidentGroup> _byHabitat = new Dictionary<Habitat, HabitatResidentGroup>();
    private readonly List<(Habitat habitat, bool restored)> _toSpawn = new List<(Habitat, bool)>();
    private readonly HashSet<HabitatSpecies> _warned = new HashSet<HabitatSpecies>();

    private IHabitatService _habitats;
    private IDecorCoralService _decor;
    private HabitatSpeciesCatalog _catalog;
    private Transform _player;
    private UnderwaterCameraEffect _water;
    private Camera _waterCamera;
    private bool _warnedCatalog;

    // Called by the build callback; the catalog is optional. Habitats that came back with the save are already
    // inhabited (their events fired before this subscribed), so they are read here and placed without a move-in.
    public void Construct(IHabitatService habitats, IDecorCoralService decor, HabitatSpeciesCatalog catalog, Transform player)
    {
        _habitats = habitats;
        _decor = decor;
        _catalog = catalog;
        _player = player;

        _habitats.OnHabitatInhabited += HandleInhabited;
        _habitats.OnHabitatVacated += HandleVacated;
        _habitats.OnHabitatMoved += HandleMoved;
        foreach (Habitat habitat in _habitats.Habitats) HandleInhabited(habitat, true);
    }

    // Residents in the scene for this habitat (0 without catalog/prefab, after the move-out or not spawned yet).
    public int ResidentCount(Habitat habitat) =>
        habitat != null && _byHabitat.TryGetValue(habitat, out HabitatResidentGroup group) ? group.Count : 0;

    private void OnDestroy()
    {
        if (_habitats != null)
        {
            _habitats.OnHabitatInhabited -= HandleInhabited;
            _habitats.OnHabitatVacated -= HandleVacated;
            _habitats.OnHabitatMoved -= HandleMoved;
        }
        foreach (HabitatResidentGroup group in _groups) group.Destroy();
        _groups.Clear();
        _byHabitat.Clear();
    }

    // Spawning waits for Update: the events can fire from the build callback, before the terrain is enabled.
    private void HandleInhabited(Habitat habitat, bool restored)
    {
        if (habitat == null || _byHabitat.ContainsKey(habitat)) return;
        for (int i = 0; i < _toSpawn.Count; i++)
            if (_toSpawn[i].habitat == habitat) return;
        _toSpawn.Add((habitat, restored));
    }

    private void HandleVacated(Habitat habitat)
    {
        if (!_byHabitat.TryGetValue(habitat, out HabitatResidentGroup group)) return;
        _byHabitat.Remove(habitat);
        group.Leave(Environment());
    }

    private void HandleMoved(Habitat habitat)
    {
        if (_byHabitat.TryGetValue(habitat, out HabitatResidentGroup group))
            group.Follow(AnchorOf(habitat), Environment());
    }

    private void Update()
    {
        if (_habitats == null) return;
        HabitatResidentEnvironment environment = Environment();

        if (_toSpawn.Count > 0)
        {
            for (int i = 0; i < _toSpawn.Count; i++)
            {
                (Habitat habitat, bool restored) = _toSpawn[i];
                if (habitat.IsInhabited && !_byHabitat.ContainsKey(habitat)) Spawn(habitat, restored, environment);
            }
            _toSpawn.Clear();
        }

        float deltaTime = Time.deltaTime;
        for (int i = _groups.Count - 1; i >= 0; i--)
        {
            HabitatResidentGroup group = _groups[i];
            group.Tick(environment, deltaTime);
            if (!group.IsFinished) continue;
            _groups.RemoveAt(i);
            if (_byHabitat.TryGetValue(group.Habitat, out HabitatResidentGroup current) && current == group)
                _byHabitat.Remove(group.Habitat);
        }
    }

    private void Spawn(Habitat habitat, bool restored, HabitatResidentEnvironment environment)
    {
        if (_catalog == null)
        {
            if (!_warnedCatalog)
                Debug.LogWarning("[HabitatResidentDirector] No HabitatSpeciesCatalog assigned — habitats work, but no " +
                                 "residents are shown. Run Riff → Setup Habitat Animals.", this);
            _warnedCatalog = true;
            return;
        }
        HabitatSpeciesCatalog.Entry entry = _catalog.Find(habitat.Species);
        if (entry == null || entry.prefab == null)
        {
            if (_warned.Add(habitat.Species))
                Debug.LogWarning($"[HabitatResidentDirector] No prefab for {habitat.Species} in the HabitatSpeciesCatalog — " +
                                 "the habitat stays without residents. Run Riff → Setup Habitat Animals.", this);
            return;
        }

        var group = new HabitatResidentGroup(habitat, entry, AnchorOf(habitat), restored, transform, environment);
        _groups.Add(group);
        _byHabitat[habitat] = group;
    }

    private Vector3 AnchorOf(Habitat habitat)
    {
        DecorPlacement anchor = _decor?.Find(habitat.AnchorHandle);
        return anchor != null ? anchor.Position : habitat.AnchorPosition;
    }

    private HabitatResidentEnvironment Environment()
    {
        Camera camera = PS_TiltFive.Core.CameraHelper.Main;
        if (camera != _waterCamera)
        {
            _waterCamera = camera;
            _water = camera != null ? camera.GetComponent<UnderwaterCameraEffect>() : null;
        }
        return new HabitatResidentEnvironment
        {
            Terrain = Terrain.activeTerrain,
            SurfaceHeight = _water != null ? _water.SurfaceHeight : float.NaN,
            HasPlayer = _player != null,
            Player = _player != null ? _player.position : Vector3.zero,
            HasCamera = camera != null,
            Camera = camera != null ? camera.transform.position : Vector3.zero,
            Clarity = _water != null ? _water.Clarity : 1f,
            Time = Time.time,
        };
    }
}
