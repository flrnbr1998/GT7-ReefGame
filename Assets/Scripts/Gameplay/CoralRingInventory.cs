using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VContainer;

public class CoralRingInventory : MonoBehaviour
{
    [SerializeField] private Transform playerTransform;
    [SerializeField] private float ringRadius = 2.5f;
    [SerializeField] private float previewScale = 0.3f;
    [SerializeField] private float selectedScale = 0.5f;

    // Option A: assign a dedicated preview prefab per coral slot.
    // If a slot is left empty the coral grows in the background (Option B).
    [SerializeField] private GameObject[] coralPreviews;
    [SerializeField] private float countLabelOffset = 0.55f;
    [SerializeField] private InventoryTheme _theme;

    [Inject] private ICoralSpawnService _corals;
    [Inject] private ICoralUnlockService _unlocks;
    [Inject] private IInputService _input;
    [Inject] private IDialogService _dialogs;
    [Inject] private ICoralSeedlingService _seedlings;
    [Inject] private IReefTradeService _trade;
    [Inject] private CoralEcologySettings _ecology;
    [Inject] private IObjectResolver _resolver;

    private static readonly Color _lockedColor = new Color(0.15f, 0.15f, 0.15f, 1f);
    private const float LockedScaleFactor = 0.5f;

    public static bool IsVisible { get; private set; }
    // Decor mode closes when the ring opens (and the ring when decor mode starts): one right-click owner.
    public static event System.Action OnShown;

    private readonly List<GameObject> _previews = new List<GameObject>();
    private readonly List<bool> _previewIsGrowing = new List<bool>(); // true = Option B
    // Seedling count per slot; separate objects so the preview scale and the locked tint do not touch them.
    private readonly List<TextMeshPro> _countLabels = new List<TextMeshPro>();
    private int _currentSelection;

    // Far below terrain — Option B corals grow here invisibly while ring is closed
    private static readonly Vector3 HiddenPos = new Vector3(0f, -500f, 0f);

    private void OnEnable()
    {
        CoralPlantHandler.OnSelectionChanged += HandleSelectionChanged;
        DecorPlacementHandler.OnModeChanged += HandleDecorModeChanged;
    }

    private void OnDisable()
    {
        CoralPlantHandler.OnSelectionChanged -= HandleSelectionChanged;
        DecorPlacementHandler.OnModeChanged -= HandleDecorModeChanged;
    }

    private void HandleDecorModeChanged(bool active)
    {
        if (active && IsVisible) Hide();
    }

    private void Start()
    {
        if (playerTransform == null)
        {
            var p = GameObject.FindWithTag("Player");
            if (p != null) playerTransform = p.transform;
            else Debug.LogWarning("[CoralRingInventory] playerTransform not set and no 'Player' tag found.");
        }

        // Eager build — gives Option B corals time to grow before the ring is first opened
        BuildPreviews();
        _unlocks.OnCoralUnlocked += HandleCoralUnlocked;
        _seedlings.OnSeedlingsChanged += HandleSeedlingsChanged;
    }

    private void Update()
    {
        if (_input.IsMovementEnabled && Input.GetMouseButtonDown(2)) Toggle();
        if (IsVisible && (_dialogs.IsActive || _trade.IsOpen)) Hide();
        if (IsVisible) PositionRing();
    }

    // ── Visibility ────────────────────────────────────────────────────────────

    private void Toggle()
    {
        if (IsVisible) Hide();
        else Show();
    }

    private void Show()
    {
        // Rebuild if the coral count changed (e.g. after domain reload)
        if (_previews.Count != _corals.CoralCount) RebuildPreviews();

        for (int i = 0; i < _previews.Count; i++)
        {
            if (_previews[i] == null) continue;
            _previews[i].transform.localScale = Vector3.one * previewScale;
            if (!_previewIsGrowing[i]) _previews[i].SetActive(true);
            // Option B corals are always active — ring position is enough to show them
        }

        PositionRing();
        UpdateHighlight(_currentSelection);
        SetCountLabelsVisible(true);
        IsVisible = true;
        OnShown?.Invoke();
    }

    private void Hide()
    {
        for (int i = 0; i < _previews.Count; i++)
        {
            if (_previews[i] == null) continue;
            if (_previewIsGrowing[i])
                // Keep active so L-System coroutines keep running; just move out of view
                _previews[i].transform.position = HiddenPos;
            else
                _previews[i].SetActive(false);
        }
        SetCountLabelsVisible(false);
        IsVisible = false;
    }

    // ── Build ─────────────────────────────────────────────────────────────────

    private void RebuildPreviews()
    {
        foreach (var p in _previews) if (p != null) Destroy(p);
        DestroyCountLabels();
        _previews.Clear();
        _previewIsGrowing.Clear();
        BuildPreviews();
    }

    // Fresh instances drop the locked tint without having to restore original material colors.
    private void HandleCoralUnlocked(CoralType coralType)
    {
        RebuildPreviews();
        if (IsVisible) Show();
    }

    private bool IsLocked(int index) =>
        !_unlocks.IsUnlocked(CoralTypeResolver.FromPrefabName(_corals.GetCoralName(index)));

    private void BuildPreviews()
    {
        int count = _corals.CoralCount;
        for (int i = 0; i < count; i++)
        {
            bool hasCustom = coralPreviews != null
                && i < coralPreviews.Length
                && coralPreviews[i] != null;

            GameObject preview;
            bool growing;

            if (hasCustom)
            {
                preview = BuildOptionA(coralPreviews[i]);
                growing = false;
            }
            else
            {
                preview = BuildOptionB(_corals.GetCoralPrefab(i), i);
                growing = true;
            }

            preview.name = $"CoralPreview_{i}";
            _previews.Add(preview);
            _previewIsGrowing.Add(growing);
            _countLabels.Add(BuildCountLabel(i));
        }
        UpdateCountLabels();
    }

    private TextMeshPro BuildCountLabel(int index)
    {
        var labelObject = new GameObject($"CoralSeedlingCount_{index}");
        labelObject.layer = 2;
        var label = labelObject.AddComponent<TextMeshPro>();
        label.alignment = TextAlignmentOptions.Center;
        ThemeText.Apply(label, TextTier.Body, 2.2f, label.color, FontStyles.Bold, 0f, _theme);
        label.enableWordWrapping = false;
        BuildDecomposeInfo(labelObject.transform, CoralTypeResolver.FromPrefabName(_corals.GetCoralName(index)));
        labelObject.SetActive(false);
        return label;
    }

    // Small "zersetzt: Strohhalm · 14 m" + trash icons under the count, child of the label (turns with it).
    private void BuildDecomposeInfo(Transform label, CoralType type)
    {
        TrashCatalog trashCatalog = null;
        _resolver?.TryResolve(out trashCatalog);
        CoralDecomposeInfo info = CoralPlanningText.Describe(_ecology, type, trashCatalog);
        if (info.IsEmpty) return;

        var infoObject = new GameObject("DecomposeInfo") { layer = 2 };
        infoObject.transform.SetParent(label, false);
        infoObject.transform.localPosition = new Vector3(0f, -DecomposeInfoOffset, 0f);
        var text = infoObject.AddComponent<TextMeshPro>();
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = false;
        InventoryTheme theme = InventoryTheme.OrDefault(_theme);
        ThemeText.Apply(text, TextTier.Caption, 1.1f, theme.textMuted, FontStyles.Italic, 0f, _theme);
        text.text = CoralPlanningText.Line(info);

        var icons = new WorldIconRow(infoObject.transform, DecomposeIconSize);
        icons.Root.localPosition = new Vector3(0f, -DecomposeIconSize * 1.1f, 0f);
        icons.Set(info.Icons(trashCatalog));
    }

    private const float DecomposeInfoOffset = 0.3f;
    private const float DecomposeIconSize = 0.22f;

    // Option A — static preview prefab assigned in inspector
    private static GameObject BuildOptionA(GameObject prefabAsset)
    {
        GameObject preview = Instantiate(prefabAsset);
        RemoveColliders(preview);
        SetLayerRecursive(preview, 2);
        preview.SetActive(false);
        return preview;
    }

    // Option B — let the real coral grow underground; show it once mesh is combined
    private GameObject BuildOptionB(GameObject prefab, int index)
    {
        if (prefab == null) return BuildFallbackSphere(index);

        GameObject preview = Instantiate(prefab);
        RemoveColliders(preview);
        SetLayerRecursive(preview, 2);

        // Compact the growth so it fits inside the ring radius when combined.
        // Reducing `length` keeps the shape representative while making it smaller.
        var growth = preview.GetComponent<CoralGrowthBase>();
        if (growth != null) growth.length *= previewScale;

        // ISpawnable: anchor the growth underground so tree/random corals start from there
        var spawnable = preview.GetComponent<ISpawnable>();
        if (spawnable != null)
        {
            spawnable.SetStartPosition(HiddenPos);
            spawnable.SetParent(preview);
        }
        // No SetColorEffectService — previews don't participate in bleaching/recoloring

        // Sphere placeholder, visible until CombineMeshesAfterGrowing produces a real mesh
        var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = "FallbackSphere";
        Destroy(sphere.GetComponent<Collider>());
        sphere.transform.SetParent(preview.transform, false);
        sphere.transform.localPosition = Vector3.zero;
        sphere.transform.localScale    = Vector3.one;
        sphere.layer = 2;
        sphere.GetComponent<Renderer>().material.color =
            Color.HSVToRGB(index / (float)Mathf.Max(_corals.CoralCount, 1), 0.7f, 0.9f);

        preview.transform.position   = HiddenPos;
        preview.transform.localScale = Vector3.one * previewScale;
        // Stay active — coroutines must keep running
        return preview;
    }

    private GameObject BuildFallbackSphere(int index)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(go.GetComponent<Collider>());
        go.layer = 2;
        go.GetComponent<Renderer>().material.color =
            Color.HSVToRGB(index / (float)Mathf.Max(_corals.CoralCount, 1), 0.7f, 0.9f);
        return go;
    }

    // ── Position & Highlight ──────────────────────────────────────────────────

    private void PositionRing()
    {
        if (playerTransform == null) return;
        Vector3 center = playerTransform.position + Vector3.up * 1.2f;
        int count = _previews.Count;

        Camera cam = PS_TiltFive.Core.CameraHelper.Main;

        // Direction from ring center toward camera (XZ only) — selected slot sits here
        Vector3 baseDir = Vector3.forward;
        if (cam != null)
        {
            Vector3 toCamera = cam.transform.position - center;
            toCamera.y = 0f;
            if (toCamera.sqrMagnitude > 0.001f) baseDir = toCamera.normalized;
        }

        float stepDeg = 360f / count;
        for (int i = 0; i < count; i++)
        {
            if (_previews[i] == null) continue;

            // Rotate baseDir by (i - selected) * step so selected = camera-nearest slot
            Vector3 slotDir = Quaternion.Euler(0f, (i - _currentSelection) * stepDeg, 0f) * baseDir;
            _previews[i].transform.position = center + slotDir * ringRadius;
            if (i < _countLabels.Count && _countLabels[i] != null)
            {
                Transform label = _countLabels[i].transform;
                label.position = _previews[i].transform.position + Vector3.down * countLabelOffset;
                if (cam != null) label.rotation = Quaternion.LookRotation(label.position - cam.transform.position);
            }

            // Face each preview toward the camera
            if (cam != null)
            {
                Vector3 lookDir = cam.transform.position - _previews[i].transform.position;
                lookDir.y = 0f;
                if (lookDir.sqrMagnitude > 0.001f)
                    _previews[i].transform.rotation = Quaternion.LookRotation(lookDir, Vector3.up);
            }

            TryRemoveFallbackSphere(_previews[i]);
        }
    }

    // Locked: almost black and shrunk (story gate). No seedlings: a cool grey-blue at normal size, so an empty
    // slot reads as "trade for more" rather than "not available yet".
    private void UpdateHighlight(int index)
    {
        var mpb = new MaterialPropertyBlock();
        Color emptyTint = InventoryTheme.OrDefault(_theme).seedlingEmptyTint;
        for (int i = 0; i < _previews.Count; i++)
        {
            if (_previews[i] == null) continue;
            bool selected = i == index;
            bool locked = IsLocked(i);
            bool empty = !locked && SeedlingCount(i) <= 0;
            float scale = locked ? previewScale * LockedScaleFactor : selected ? selectedScale : previewScale;
            _previews[i].transform.localScale = Vector3.one * scale;
            foreach (var r in _previews[i].GetComponentsInChildren<Renderer>())
            {
                // Cleared first: a slot that gets seedlings again must lose the empty tint.
                mpb.Clear();
                if (locked) mpb.SetColor("_Color", _lockedColor);
                else if (empty) mpb.SetColor("_Color", emptyTint);
                mpb.SetColor("_EmissionColor", selected ? Color.white * 0.6f : Color.black);
                r.SetPropertyBlock(mpb);
            }
        }
        UpdateCountLabels();
    }

    private int SeedlingCount(int index) =>
        _seedlings.GetCount(CoralTypeResolver.FromPrefabName(_corals.GetCoralName(index)));

    private void UpdateCountLabels()
    {
        InventoryTheme theme = InventoryTheme.OrDefault(_theme);
        for (int i = 0; i < _countLabels.Count; i++)
        {
            if (_countLabels[i] == null) continue;
            int count = SeedlingCount(i);
            bool locked = IsLocked(i);
            _countLabels[i].text = locked ? "-" : $"×{count}";
            _countLabels[i].color = locked ? theme.inactive : count > 0 ? theme.text : theme.tradeShortageColor;
        }
    }

    private void SetCountLabelsVisible(bool visible)
    {
        foreach (TextMeshPro label in _countLabels)
            if (label != null) label.gameObject.SetActive(visible);
    }

    private void DestroyCountLabels()
    {
        foreach (TextMeshPro label in _countLabels)
            if (label != null) Destroy(label.gameObject);
        _countLabels.Clear();
    }

    private void HandleSeedlingsChanged(CoralType coralType, int count)
    {
        if (IsVisible) UpdateHighlight(_currentSelection);
        else UpdateCountLabels();
    }

    private void HandleSelectionChanged(int index)
    {
        _currentSelection = index;
        if (IsVisible) UpdateHighlight(index);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static void TryRemoveFallbackSphere(GameObject preview)
    {
        var fallback = preview.transform.Find("FallbackSphere");
        if (fallback == null) return;
        var mf = preview.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null && mf.sharedMesh.vertexCount > 0)
            Destroy(fallback.gameObject);
    }

    private static void RemoveColliders(GameObject go)
    {
        foreach (var col in go.GetComponentsInChildren<Collider>(true))
            Destroy(col);
    }

    private static void SetLayerRecursive(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform child in go.transform)
            SetLayerRecursive(child.gameObject, layer);
    }

    private void OnDestroy()
    {
        if (_unlocks != null) _unlocks.OnCoralUnlocked -= HandleCoralUnlocked;
        if (_seedlings != null) _seedlings.OnSeedlingsChanged -= HandleSeedlingsChanged;
        foreach (var p in _previews)
            if (p != null) Destroy(p);
        DestroyCountLabels();
        IsVisible = false;
    }
}
