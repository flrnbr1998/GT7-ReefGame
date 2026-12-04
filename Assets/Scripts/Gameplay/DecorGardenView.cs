using System.Collections.Generic;
using UnityEngine;
using VContainer;

// Mirrors IDecorCoralService.Placements into scene objects: placed, moved, taken back and restored from a save.
// The build mode hides the one it carries (SetHidden).
// Created by GameLifetimeScope at runtime (no scene setup step).
public class DecorGardenView : MonoBehaviour
{
    [Inject] private IDecorCoralService _decor;
    [Inject] private IObjectResolver _resolver;

    private DecorCoralCatalog _catalog;
    private readonly Dictionary<int, GameObject> _objects = new Dictionary<int, GameObject>();
    private readonly HashSet<string> _warnedMissing = new HashSet<string>();
    private bool _started;

    private void Start()
    {
        if (_decor == null) return;
        _resolver?.TryResolve(out _catalog);
        _decor.OnDecorPlaced += Spawn;
        _decor.OnDecorRemoved += Despawn;
        _decor.OnDecorMoved += Move;
        _decor.OnPlacementsRestored += Rebuild;
        _started = true;
        Rebuild();
    }

    private void OnDestroy()
    {
        if (!_started) return;
        _decor.OnDecorPlaced -= Spawn;
        _decor.OnDecorRemoved -= Despawn;
        _decor.OnDecorMoved -= Move;
        _decor.OnPlacementsRestored -= Rebuild;
    }

    private void Rebuild()
    {
        foreach (GameObject placed in _objects.Values)
            if (placed != null) Destroy(placed);
        _objects.Clear();
        foreach (DecorPlacement placement in _decor.Placements) Spawn(placement);
    }

    private void Spawn(DecorPlacement placement)
    {
        if (_objects.ContainsKey(placement.Handle)) return;
        GameObject prefab = _catalog != null ? _catalog.Find(placement.Id)?.prefab : null;
        if (prefab == null)
        {
            // Kept in the save: once the catalog has the id again, the coral comes back.
            if (_warnedMissing.Add(placement.Id))
                Debug.LogWarning($"[DecorGarden] No prefab for decor '{placement.Id}' — run Riff → Setup Decor Corals.", this);
            return;
        }

        GameObject placed = Instantiate(prefab, placement.Position, placement.Rotation, transform);
        placed.name = $"Decor_{placement.Id}_{placement.Handle}";
        placed.transform.localScale = prefab.transform.localScale * placement.Scale;
        MakeDecorative(placed);
        placed.AddComponent<PlacedDecorView>().Bind(placement.Handle, placement.Id);
        _objects.Add(placement.Handle, placed);
    }

    private void Despawn(DecorPlacement placement)
    {
        if (!_objects.TryGetValue(placement.Handle, out GameObject placed)) return;
        _objects.Remove(placement.Handle);
        if (placed != null) Destroy(placed);
    }

    private void Move(DecorPlacement placement)
    {
        if (!_objects.TryGetValue(placement.Handle, out GameObject placed) || placed == null) return;
        GameObject prefab = _catalog != null ? _catalog.Find(placement.Id)?.prefab : null;
        placed.transform.SetPositionAndRotation(placement.Position, placement.Rotation);
        if (prefab != null) placed.transform.localScale = prefab.transform.localScale * placement.Scale;
        placed.SetActive(true);
    }

    public void SetHidden(int handle, bool hidden)
    {
        if (_objects.TryGetValue(handle, out GameObject placed) && placed != null) placed.SetActive(!hidden);
    }

    // Decor blocks nothing (player, camera, animals, trash) but stays findable for taking it back: every collider
    // is a trigger, a missing one becomes a trigger box around the visible meshes.
    public static void MakeDecorative(GameObject decor)
    {
        Collider[] colliders = decor.GetComponentsInChildren<Collider>(true);
        foreach (Collider collider in colliders)
        {
            if (collider is MeshCollider mesh) mesh.convex = true;
            collider.isTrigger = true;
        }
        foreach (Rigidbody body in decor.GetComponentsInChildren<Rigidbody>(true)) Destroy(body);
        if (colliders.Length > 0) return;

        if (!TryVisibleBounds(decor, out Bounds bounds)) return;
        var box = decor.AddComponent<BoxCollider>();
        box.isTrigger = true;
        Transform root = decor.transform;
        box.center = root.InverseTransformPoint(bounds.center);
        Vector3 scale = root.lossyScale;
        box.size = new Vector3(
            bounds.size.x / Mathf.Max(1e-4f, Mathf.Abs(scale.x)),
            bounds.size.y / Mathf.Max(1e-4f, Mathf.Abs(scale.y)),
            bounds.size.z / Mathf.Max(1e-4f, Mathf.Abs(scale.z)));
    }

    public static bool TryVisibleBounds(GameObject decor, out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        foreach (Renderer renderer in decor.GetComponentsInChildren<Renderer>())
        {
            if (!(renderer is MeshRenderer || renderer is SkinnedMeshRenderer)) continue;
            if (!any) bounds = renderer.bounds;
            else bounds.Encapsulate(renderer.bounds);
            any = true;
        }
        return any;
    }
}
