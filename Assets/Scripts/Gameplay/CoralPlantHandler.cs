using UnityEngine;
using VContainer;

public class CoralPlantHandler : MonoBehaviour
{
    [SerializeField] private int sandTextureIndex = 0;
    [SerializeField] private Terrain terrain;

    [Inject] private ICoralSpawnService _corals;
    [Inject] private IFeedbackService _feedback;
    [Inject] private ICoralUnlockService _unlocks;
    [Inject] private IInputService _input;
    [Inject] private ICoralSeedlingService _seedlings;
    [Inject] private IHUDService _hud;
    [Inject] private IObjectResolver _resolver;
    [Inject] private ICoralRegistry _registry;
    [Inject] private CoralEcologySettings _ecology;

    public static event System.Action<CoralType> OnCoralPlanted;

    // What the crosshair shows while the coral ring is open (CrosshairView reads it).
    public static PlantAim CurrentPlantAim { get; private set; }

    private float _cooldownUntil;
    private int _selectedIndex;
    private float _hintShownUntil;
    private CoralCatalog _coralCatalog;
    // Radius + "zersetzt: …" of the chosen type at the target point while the coral ring is open.
    private PlantCursorPreview _preview;

    private const float HintCooldownSeconds = 2.5f;

    private void Start()
    {
        if (terrain == null)
        {
            terrain = Object.FindObjectOfType<Terrain>();
            if (terrain == null)
                Debug.LogWarning("[CoralPlantHandler] No Terrain found in scene.");
        }

        _resolver?.TryResolve(out _coralCatalog);
        TrashCatalog trashCatalog = null;
        _resolver?.TryResolve(out trashCatalog);
        _preview = new PlantCursorPreview(_ecology, trashCatalog, null);
        SyncSelection(_corals.CoralCount > 0 && !IsSelectable(0) ? NextSelectable(0, 1) : 0);

        if (_corals.CoralCount == 0)
            Debug.LogWarning("[CoralPlantHandler] ICoralSpawnService reports 0 coral prefabs — assign corals array in TerrainSpawner inspector.");
        else
            Debug.Log($"[CoralPlantHandler] Ready — {_corals.CoralCount} coral type(s) available.");
    }

    private void Update()
    {
        CurrentPlantAim = PlantAim.None;
        // The decor build mode locks movement too, so it never plants behind the decor preview.
        if (!_input.IsMovementEnabled)
        {
            _preview?.Hide();
            return;
        }

        HandleInventoryInput();

        // Through the crosshair while mouse look holds the cursor (PCInputService decides).
        Ray ray = _input.GetPointerRay();
        if (ray.direction == Vector3.zero)
        {
            _preview?.Hide();
            return;
        }
        bool foundTerrain = FindTerrainHit(ray, out RaycastHit terrainHit);

        if (foundTerrain)
        {
            CoralType coralType = CoralTypeAt(_selectedIndex);
            bool canPlant = _seedlings.GetCount(coralType) > 0;
            if (CoralRingInventory.IsVisible) CurrentPlantAim = canPlant ? PlantAim.Valid : PlantAim.NoSeedling;
            if (CoralRingInventory.IsVisible) _preview?.Show(terrainHit.point, coralType, _registry?.Planted);
            else _preview?.Hide();

            bool clicked = _input.IsPlaceTriggered() && Time.time >= _cooldownUntil;
            if (clicked && !canPlant) ShowNoSeedlingHint(coralType);
            else if (clicked && _seedlings.TrySpend(coralType))
            {
                // TerrainSpawner's own spawns go through SpawnCoralAt too, so only this path spends a seedling.
                _corals.SpawnCoralAt(terrainHit.point);
                // The wellness score follows through ICoralRegistry.OnCoralsChanged (RiffGameLoop).
                OnCoralPlanted?.Invoke(coralType);
                _feedback?.PlayPickupFeedback(terrainHit.point);
                _cooldownUntil = Time.time + 0.3f;
                // The last seedling of a still-locked type was planted: the ring hides it again, so move on.
                if (!IsSelectable(_selectedIndex)) SyncSelection(NextSelectable(_selectedIndex, 1));
            }
        }
        else
        {
            _preview?.Hide();
        }
    }

    private void ShowNoSeedlingHint(CoralType coralType)
    {
        if (Time.time < _hintShownUntil) return;
        _hintShownUntil = Time.time + HintCooldownSeconds;
        if (!_unlocks.IsUnlocked(coralType)) return;
        _hud?.ShowNotification($"Keine {CoralName(coralType)}-Setzlinge – crafte sie an einem Riff");
    }

    private string CoralName(CoralType coralType)
    {
        CoralCatalog.Entry entry = _coralCatalog != null ? _coralCatalog.Find(coralType) : null;
        return entry != null && !string.IsNullOrEmpty(entry.displayName) ? entry.displayName : coralType.ToString();
    }

    private static bool FindTerrainHit(Ray ray, out RaycastHit terrainHit)
    {
        RaycastHit[] hits = Physics.RaycastAll(ray, 200f);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit h in hits)
        {
            if (h.collider.GetComponentInParent<Terrain>() != null)
            {
                terrainHit = h;
                return true;
            }
        }
        terrainHit = default;
        return false;
    }

    private void HandleInventoryInput()
    {
        if (!CoralRingInventory.IsVisible) return;
        int count = _corals.CoralCount;
        if (count == 0) return;

        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (scroll > 0f)
        {
            SyncSelection(NextSelectable(_selectedIndex, 1));
            Debug.Log($"[CoralPlantHandler] Selected: {_corals.GetCoralName(_selectedIndex)} ({_selectedIndex})");
        }
        else if (scroll < 0f)
        {
            SyncSelection(NextSelectable(_selectedIndex, -1));
            Debug.Log($"[CoralPlantHandler] Selected: {_corals.GetCoralName(_selectedIndex)} ({_selectedIndex})");
        }

        // Number keys 1–9
        for (int i = 0; i < Mathf.Min(count, 9); i++)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1 + i) && IsSelectable(i))
                SyncSelection(i);
        }
    }

    private CoralType CoralTypeAt(int index) =>
        CoralTypeResolver.FromPrefabName(_corals.GetCoralName(index));

    private bool IsSelectable(int index) => CoralPlantability.CanSelect(CoralTypeAt(index), _unlocks, _seedlings);

    private int NextSelectable(int from, int step)
    {
        int count = _corals.CoralCount;
        for (int i = 1; i <= count; i++)
        {
            int candidate = ((from + step * i) % count + count) % count;
            if (IsSelectable(candidate)) return candidate;
        }
        return from;
    }

    public static event System.Action<int> OnSelectionChanged;

    private void SyncSelection(int index)
    {
        _selectedIndex = index;
        _corals.SelectCoral(index);
        OnSelectionChanged?.Invoke(index);
    }

    private bool IsSandAt(Vector3 worldPos)
    {
        if (terrain == null)
        {
            Debug.LogWarning("[CoralPlantHandler] Terrain not assigned — sand check skipped.");
            return false;
        }

        TerrainData td = terrain.terrainData;
        Vector3 local = worldPos - terrain.transform.position;
        int px = Mathf.RoundToInt(Mathf.Clamp01(local.x / td.size.x) * (td.alphamapWidth  - 1));
        int py = Mathf.RoundToInt(Mathf.Clamp01(local.z / td.size.z) * (td.alphamapHeight - 1));

        float[,,] maps = td.GetAlphamaps(px, py, 1, 1);
        return maps[0, 0, sandTextureIndex] > 0.5f;
    }

    private void OnDestroy()
    {
        CurrentPlantAim = PlantAim.None;
        _preview?.Destroy();
    }
}
