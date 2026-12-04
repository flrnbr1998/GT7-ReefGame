using System.Collections.Generic;
using UnityEngine;
using VContainer;

// Coral ring: flat tiles on a horizontal circle around the middle of the player model, projected onto an overlay
// canvas (CoralRingView). The selected coral always sits on the camera side; the ring turns to the selection.
[DefaultExecutionOrder(1100)]
public class CoralRingInventory : MonoBehaviour
{
    [SerializeField] private CoralRingSettings _settings = new CoralRingSettings();
    [SerializeField] private InventoryTheme _theme;

    [Inject] private ICoralSpawnService _corals;
    [Inject] private ICoralUnlockService _unlocks;
    [Inject] private IInputService _input;
    [Inject] private IDialogService _dialogs;
    [Inject] private ICoralSeedlingService _seedlings;
    [Inject] private IReefTradeService _trade;
    [Inject] private CoralEcologySettings _ecology;
    [Inject] private IObjectResolver _resolver;
    [Inject] private IDecorBuildMode _decorBuild;
    [Inject] private PlayerController _player;

    public static bool IsVisible { get; private set; }

    private CoralRingView _view;
    private readonly List<CoralRingSlotLine> _lines = new List<CoralRingSlotLine>();
    private readonly List<float> _angles = new List<float>();
    private readonly List<int> _order = new List<int>();
    private int _currentSelection;
    private float _shownSelection;
    private float _selectionVelocity;
    private float _fade;

    private void Awake()
    {
        _view = GetComponent<CoralRingView>();
        if (_view == null) _view = gameObject.AddComponent<CoralRingView>();
        _view.Initialize(InventoryTheme.OrDefault(_theme), _settings.tileSize);
    }

    private void OnEnable()
    {
        CoralPlantHandler.OnSelectionChanged += HandleSelectionChanged;
    }

    private void OnDisable()
    {
        CoralPlantHandler.OnSelectionChanged -= HandleSelectionChanged;
    }

    private void Start()
    {
        _unlocks.OnCoralUnlocked += HandleCoralUnlocked;
        _unlocks.OnUnlocksRestored += HandleUnlocksRestored;
        _seedlings.OnSeedlingsChanged += HandleSeedlingsChanged;
        if (_decorBuild != null) _decorBuild.OnOpenChanged += HandleDecorModeChanged;
    }

    private void Update()
    {
        if (_input.IsMovementEnabled && Input.GetMouseButtonDown(2)) Toggle();
        if (IsVisible && (_dialogs.IsActive || _trade.IsOpen)) Hide();

        float step = _settings.fadeSeconds > 0f ? Time.unscaledDeltaTime / _settings.fadeSeconds : 1f;
        _fade = Mathf.MoveTowards(_fade, IsVisible ? 1f : 0f, step);
    }

    // After the camera rigs (900–1000): the projection uses the final camera pose of this frame.
    private void LateUpdate()
    {
        _view.SetAlpha(_fade);
        if (_fade <= 0f) return;
        PositionRing();
    }

    // ── Visibility ────────────────────────────────────────────────────────────

    private void Toggle()
    {
        if (IsVisible) Hide();
        else Show();
    }

    private void Show()
    {
        RebuildLines();
        _shownSelection = Mathf.Clamp(_currentSelection, 0, Mathf.Max(_lines.Count - 1, 0));
        _selectionVelocity = 0f;
        IsVisible = true;
    }

    private void Hide()
    {
        IsVisible = false;
    }

    // The decor build mode closes the ring; the ring cannot open while the mode is on (it locks movement).
    private void HandleDecorModeChanged(bool active)
    {
        if (active && IsVisible) Hide();
    }

    // ── Lines ─────────────────────────────────────────────────────────────────

    private void RebuildLines()
    {
        CoralCatalog coralCatalog = null;
        TrashCatalog trashCatalog = null;
        _resolver?.TryResolve(out coralCatalog);
        _resolver?.TryResolve(out trashCatalog);

        _lines.Clear();
        _lines.AddRange(CoralRingLines.Build(_corals.CoralCount, i => CoralTypeResolver.FromPrefabName(_corals.GetCoralName(i)),
            _unlocks, _seedlings, coralCatalog, _ecology, trashCatalog));
        _view.SetSlots(_lines);
    }

    private void RebuildIfVisible()
    {
        if (IsVisible) RebuildLines();
    }

    private void HandleCoralUnlocked(CoralType coralType) => RebuildIfVisible();

    private void HandleUnlocksRestored() => RebuildIfVisible();

    private void HandleSeedlingsChanged(CoralType coralType, int count) => RebuildIfVisible();

    private void HandleSelectionChanged(int index)
    {
        _currentSelection = index;
        RebuildIfVisible();
    }

    // ── Position ──────────────────────────────────────────────────────────────

    private void PositionRing()
    {
        Camera cam = PS_TiltFive.Core.CameraHelper.Main;
        int count = _lines.Count;
        if (_player == null || cam == null || count == 0)
        {
            _view.HideCaption();
            for (int i = 0; i < count; i++) _view.HideSlot(i);
            return;
        }

        Vector3 center = _player.transform.TransformPoint(_player.ModelBounds.center);
        float radius = CoralRingLayout.RingRadius(_player.ModelRadius, _settings);
        Vector3 towardCamera = cam.transform.position - center;

        int target = Mathf.Clamp(_currentSelection, 0, count - 1);
        _shownSelection = CoralRingLayout.StepSelection(_shownSelection, target, count, ref _selectionVelocity,
            _settings.rotateSmoothTime, Time.unscaledDeltaTime);

        _angles.Clear();
        for (int i = 0; i < count; i++) _angles.Add(CoralRingLayout.SlotAngle(i, _shownSelection, count));
        CoralRingLayout.OrderBackToFront(_angles, _order);

        float scaleFactor = _view.ScaleFactor;
        bool captionShown = false;
        for (int i = 0; i < count; i++)
        {
            Vector3 world = center + CoralRingLayout.SlotOffset(_angles[i], towardCamera, radius);
            Vector3 screen = cam.WorldToScreenPoint(world);
            if (screen.z <= 0f)
            {
                _view.HideSlot(i);
                continue;
            }

            bool selected = i == target;
            float front = CoralRingLayout.Frontness(_angles[i]);
            float scale = CoralRingLayout.SlotScale(front, selected, _settings);
            _view.SetSlotPose(i, new Vector2(screen.x, screen.y), scale, CoralRingLayout.SlotAlpha(front, _settings), selected);

            if (!selected) continue;
            float below = (_settings.tileSize * scale * 0.5f + _settings.captionGap) * scaleFactor;
            _view.SetCaption(new Vector2(screen.x, screen.y - below), _lines[i]);
            captionShown = true;
        }

        if (!captionShown) _view.HideCaption();
        _view.SetDrawOrder(_order);
    }

    private void OnDestroy()
    {
        if (_unlocks != null)
        {
            _unlocks.OnCoralUnlocked -= HandleCoralUnlocked;
            _unlocks.OnUnlocksRestored -= HandleUnlocksRestored;
        }
        if (_seedlings != null) _seedlings.OnSeedlingsChanged -= HandleSeedlingsChanged;
        if (_decorBuild != null) _decorBuild.OnOpenChanged -= HandleDecorModeChanged;
        IsVisible = false;
    }
}
