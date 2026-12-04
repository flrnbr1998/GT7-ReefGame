using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

// Decor build mode (B): the player stands still, W A S D move a see-through preview of the selected decor over the
// terrain (never further than DecorBuildMath.MaxDistanceFromPlayer from the player), Q/E R/F X/C turn it around
// fixed axes (DecorBuildRotation), + − size it, N aligns it to the slope, Space / left click places it; the mode
// stays open. G switches to editing: W A S D move the camera's focus over the ground, the crosshair aims at placed
// decor (DecorPick, highlighted); Space / left click picks it up as the preview (DecorCarry: the record stays at its
// old place until it is set down, Esc or closing the mode puts it back), Delete takes it back into the stock.
// Choosing the piece: ←/→ (Shift + wheel), ↑/↓, 1–9, or Tab for the picking state, in which the strip of the HUD
// view takes clicks (its events land here) while camera and preview hold still (DecorBuildState.HoldsWorldInput).
// The rules live in DecorBuildState, the camera in DecorBuildCamera, the HUD in DecorBuildHudPresenter.
// Created by GameLifetimeScope at runtime.
public class DecorBuildModeController : MonoBehaviour
{
    [Inject] private IInputService _input;
    [Inject] private IDecorCoralService _decor;
    [Inject] private DecorBuildState _state;
    [Inject] private IHUDService _hud;
    [Inject] private IFeedbackService _feedback;
    [Inject] private PlayerControlConfig _controls;
    [Inject] private IObjectResolver _resolver;
    [Inject] private IHabitatService _habitats;

    private const int RayBufferSize = 32;
    private const float EditFocusHeight = 1f;
    private const float EditFocusRadius = 1.5f;
    private static readonly Color ValidColor = new Color(0.45f, 1f, 0.75f, 0.45f);
    private static readonly Color InvalidColor = new Color(1f, 0.35f, 0.3f, 0.45f);

    private DecorCoralCatalog _catalog;
    private PlayerController _player;
    private readonly List<DecorCategory> _categories = new List<DecorCategory>();
    private readonly List<int> _layout = new List<int>();
    private DecorBuildHudPresenter _presenter;
    private IDecorBuildHudView _view;
    private DecorBuildCamera _camera;
    private UnderwaterCameraEffect _water;
    private Terrain _terrain;

    private Vector3 _target;
    private Quaternion _localRotation = Quaternion.identity;
    private Vector3 _normal = Vector3.up;
    private float _scale = 1f;
    private bool _align;
    private DecorBuildStatus _status;
    // Where the place preview stands this frame (habitat progress in the HUD).
    private bool _hasPreview;
    private Vector3 _previewPosition;
    private Vector3 _editFocus;

    private DecorCarry _carry;
    private PlacePose _beforeCarry;
    private int _carryStartedFrame = int.MinValue;
    private DecorGardenView _garden;
    private readonly RaycastHit[] _rayHits = new RaycastHit[RayBufferSize];
    private readonly DecorRayHit[] _pickHits = new DecorRayHit[RayBufferSize];
    private readonly PlacedDecorView[] _pickViews = new PlacedDecorView[RayBufferSize];
    private PlacedDecorView _hovered;
    private string _hoveredName;
    private int _releaseMovementAfterFrame = -1;

    private GameObject _preview;
    private string _previewId;
    private Material _ghost;
    private readonly Dictionary<string, Bounds> _localBounds = new Dictionary<string, Bounds>();
    private bool _started;

    public bool IsOpen => _state != null && _state.IsOpen;
    public bool IsCarrying => _carry != null && _carry.IsCarrying;

    // What the place sub-mode had before a pickup; restored when the carried piece is set down or put back.
    private readonly struct PlacePose
    {
        public readonly Quaternion localRotation;
        public readonly float scale;
        public readonly bool align;
        public readonly int category;
        public readonly int item;

        public PlacePose(Quaternion localRotation, float scale, bool align, int category, int item)
        {
            this.localRotation = localRotation;
            this.scale = scale;
            this.align = align;
            this.category = category;
            this.item = item;
        }
    }

    private void Start()
    {
        if (_input == null || _decor == null || _state == null) return;
        _resolver?.TryResolve(out _catalog);
        _resolver?.TryResolve(out _player);
        if (_catalog != null)
            foreach (DecorCategory category in _catalog.Categories)
            {
                _categories.Add(category);
                _layout.Add(category.Entries.Count);
            }
        _state.SetLayout(_layout);
        _terrain = Terrain.activeTerrain;
        _carry = new DecorCarry(_decor);
        _garden = GetComponent<DecorGardenView>();
        _ghost = CreateGhostMaterial();
        _view = GetComponent<IDecorBuildHudView>();
        if (_view != null)
        {
            _presenter = new DecorBuildHudPresenter(_view, _decor, _categories, null, _habitats);
            _view.OnItemClicked += HandleItemClicked;
            _view.OnCategoryClicked += HandleCategoryClicked;
            _view.OnItemHovered += HandleItemHovered;
        }
        _started = true;
    }

    private void OnDestroy()
    {
        if (_view != null)
        {
            _view.OnItemClicked -= HandleItemClicked;
            _view.OnCategoryClicked -= HandleCategoryClicked;
            _view.OnItemHovered -= HandleItemHovered;
        }
        _presenter?.Dispose();
        if (_started && _state.IsOpen)
        {
            CancelCarry();
            SetHovered(null);
            _state.Close(Time.frameCount);
            _input.SetMovementEnabled(true);
        }
        if (_preview != null) Destroy(_preview);
        if (_ghost != null) Destroy(_ghost);
    }

    private void Update()
    {
        if (!_started) return;
        int frame = Time.frameCount;
        // One frame later: the B / Escape that closed the mode must not reach the pause menu, pickup or planting.
        if (_releaseMovementAfterFrame >= 0 && frame > _releaseMovementAfterFrame)
        {
            _releaseMovementAfterFrame = -1;
            if (!_state.IsOpen) _input.SetMovementEnabled(true);
        }

        bool toggle = _input.IsDecorBuildToggleTriggered();
        DecorBuildInput keys = _state.IsOpen ? _input.GetDecorBuildInput() : default;
        DecorBuildStep step = _state.Tick(frame, _input.IsMovementEnabled, toggle, keys, IsCarrying);
        switch (step.transition)
        {
            case DecorBuildTransition.Opened: Open(); break;
            case DecorBuildTransition.Closed: Closed(frame); break;
            case DecorBuildTransition.CancelCarry: CancelCarry(); break;
            case DecorBuildTransition.NothingToPlace:
                _hud?.ShowNotification("Keine Deko-Korallen eingerichtet – Riff → Setup Decor Corals");
                break;
        }

        if (!_state.IsOpen || (step.transition != DecorBuildTransition.None && step.transition != DecorBuildTransition.CancelCarry))
        {
            _presenter?.Tick(_state, Info);
            return;
        }

        if (step.subModeChanged) HandleSubModeChanged();
        if (step.selectionChanged) ClampScale();

        // Picking (and the frame it ended): the preview stays where it is, nothing is placed, the camera holds.
        DecorBuildInput world = _state.HoldsWorldInput(frame) ? default : keys;
        float dt = Time.deltaTime;
        _hasPreview = false;
        if (IsCarrying || _state.SubMode == DecorBuildSubMode.Place) TickPlace(world, dt, frame);
        else TickEdit(world, dt);
        if (_camera != null) _camera.Orbit(world.look, world.zoom);
        _presenter?.Tick(_state, Info);
    }

    // ── Picking from the strip (uGUI events of the HUD view) ──────────────────

    private void HandleItemClicked(int item)
    {
        if (_state.ClickItem(Time.frameCount, item)) ClampScale();
    }

    private void HandleCategoryClicked(int category)
    {
        if (_state.ClickCategory(category)) ClampScale();
    }

    private void HandleItemHovered(int item) => _presenter?.SetHoveredItem(item);

    private DecorBuildHudInfo Info => new DecorBuildHudInfo(CurrentScale, _align, IsCarrying, _status, _hoveredName,
        _hasPreview, _previewPosition, IsCarrying ? _carry.Carried.Handle : HabitatRules.NoAnchor);

    // ── Open / close ──────────────────────────────────────────────────────────

    private void Open()
    {
        _input.SetMovementEnabled(false);
        _releaseMovementAfterFrame = -1;
        EnsureCamera();

        float yaw = _player != null ? _player.Yaw * Mathf.Rad2Deg : 0f;
        float radius = _player != null ? _player.ModelRadius : 1f;
        _target = DecorBuildMath.StartPoint(PlayerPosition, yaw, radius);
        _state.SelectAvailable(IsAvailable);
        ClampScale();
        _normal = GroundNormal(_target);
        Vector3 viewForward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        _localRotation = DecorBuildRotation.ToLocal(DecorBuildRotation.Reset(viewForward, _normal, _align), _normal, _align);
        _status = DecorBuildStatus.Ok;

        DecorCoralCatalog.Entry entry = Current;
        Vector3 focus = _target;
        float focusRadius = EditFocusRadius;
        if (entry != null && TryPose(entry, out Vector3 position, out Quaternion rotation, out float scale, out _))
        {
            focus = Centre(entry, position, rotation, scale);
            focusRadius = Radius(entry, scale);
        }
        if (_camera != null) _camera.Begin(focus, focusRadius, yaw);
    }

    private void Closed(int frame)
    {
        CancelCarry();
        SetHovered(null);
        ShowPreview(false);
        if (_camera != null) _camera.End();
        _releaseMovementAfterFrame = frame;
    }

    private void EnsureCamera()
    {
        Camera main = PS_TiltFive.Core.CameraHelper.Main;
        if (main == null) return;
        if (_camera == null || _camera.gameObject != main.gameObject)
        {
            _camera = main.GetComponent<DecorBuildCamera>();
            if (_camera == null) _camera = main.gameObject.AddComponent<DecorBuildCamera>();
        }
        _camera.Configure(PlayerControlConfig.OrDefault(_controls).camera, _player != null ? _player.transform : null);
        _water = main.GetComponent<UnderwaterCameraEffect>();
    }

    private void HandleSubModeChanged()
    {
        if (_state.SubMode == DecorBuildSubMode.Edit)
        {
            _editFocus = _target;
            _editFocus.y = GroundHeight(_editFocus);
            ShowPreview(false);
            _status = DecorBuildStatus.Ok;
        }
        else
        {
            SetHovered(null);
            _target = _editFocus;
            _state.SelectAvailable(IsAvailable);
            ClampScale();
        }
    }

    // ── Carrying a placed decor (edit sub-mode) ───────────────────────────────

    // Picks a placed decor up as the preview, in the place sub-mode with its pose and size. Its record stays in the
    // service until Space / left click sets it down; Esc or closing the mode shows it again where it
    // was. Either way the place sub-mode gets back its rotation, size and selection and the edit sub-mode returns.
    public bool BeginCarry(DecorPlacement placement)
    {
        if (!_started || !_state.IsOpen || IsCarrying || placement == null) return false;
        if (!TryFindEntry(placement.Id, out int category, out int item)) return false;
        PlacePose before = new PlacePose(_localRotation, _scale, _align, _state.Category, _state.Item);
        if (!_carry.Begin(placement)) return false;

        _beforeCarry = before;
        SetHovered(null);
        if (_garden != null) _garden.SetHidden(placement.Handle, true);
        _carryStartedFrame = Time.frameCount;
        _state.SetSubMode(DecorBuildSubMode.Place);
        _state.Select(category, item);
        _align = false;
        _target = placement.Position;
        _normal = GroundNormal(_target);
        _localRotation = placement.Rotation;
        _scale = placement.Scale;
        ClampScale();
        return true;
    }

    public void CancelCarry()
    {
        if (!IsCarrying) return;
        DecorPlacement original = _carry.Cancel();
        if (_garden != null) _garden.SetHidden(original.Handle, false);
        EndCarry(original.Position);
    }

    private void EndCarry(Vector3 focus)
    {
        ShowPreview(false);
        _editFocus = focus;
        _editFocus.y = GroundHeight(focus);
        _localRotation = _beforeCarry.localRotation;
        _scale = _beforeCarry.scale;
        _align = _beforeCarry.align;
        _state.Select(_beforeCarry.category, _beforeCarry.item);
        ClampScale();
        if (_state.IsOpen) _state.SetSubMode(DecorBuildSubMode.Edit);
    }

    private bool TryFindEntry(string id, out int category, out int item)
    {
        for (category = 0; category < _categories.Count; category++)
        {
            IReadOnlyList<DecorCoralCatalog.Entry> entries = _categories[category].Entries;
            for (item = 0; item < entries.Count; item++)
                if (DecorId.Matches(entries[item].id, id)) return true;
        }
        category = item = -1;
        return false;
    }

    // ── Place ─────────────────────────────────────────────────────────────────

    private void TickPlace(in DecorBuildInput keys, float dt, int frame)
    {
        DecorCoralCatalog.Entry entry = Current;
        if (entry == null || _camera == null)
        {
            ShowPreview(false);
            return;
        }

        Vector3 player = PlayerPosition;
        _target = DecorBuildMath.MoveTarget(_target, keys.move, _camera.Yaw, DecorBuildMath.MoveSpeed, keys.fine, dt,
            player, DecorBuildMath.MaxDistanceFromPlayer);
        bool pushing = keys.move != Vector2.zero && DecorBuildMath.AtLimit(_target, player, DecorBuildMath.MaxDistanceFromPlayer);
        _normal = GroundNormal(_target);

        Vector3 viewForward = _camera.Forward;
        Quaternion world = DecorBuildRotation.ToWorld(_localRotation, _normal, _align);
        world = Turn(world, DecorRotateAxis.Yaw, keys.rotateHeld.y, keys.rotatePressed.y, keys.fine, dt, viewForward);
        world = Turn(world, DecorRotateAxis.Pitch, keys.rotateHeld.x, keys.rotatePressed.x, keys.fine, dt, viewForward);
        world = Turn(world, DecorRotateAxis.Roll, keys.rotateHeld.z, keys.rotatePressed.z, keys.fine, dt, viewForward);
        if (keys.resetRotation) world = DecorBuildRotation.Reset(viewForward, _normal, _align);
        _localRotation = DecorBuildRotation.ToLocal(world, _normal, _align);
        // The decor keeps its turn relative to the slope frame: on / off tips it onto / off the slope.
        if (keys.alignToggle) _align = !_align;
        if (keys.scale != 0f)
            _scale = DecorPlacementMath.StepScale(_scale, keys.scale * (keys.fine ? DecorBuildMath.FineFactor : 1f), dt,
                entry.minScale, entry.maxScale);

        bool hasGround = TryPose(entry, out Vector3 position, out Quaternion rotation, out float scale, out bool belowSurface);
        // A carried piece is already placed: it needs no stock.
        bool hasStock = IsCarrying || _decor.GetCount(entry.id) > 0;
        _status = DecorBuildPlacement.Status(hasGround, belowSurface, hasStock, pushing);
        bool valid = DecorBuildPlacement.CanPlace(_status);
        _hasPreview = hasGround && belowSurface;
        _previewPosition = position;
        UpdatePreview(entry, position, rotation, scale, valid);
        _camera.SetTarget(Centre(entry, position, rotation, scale), Radius(entry, scale));

        if (keys.confirm && valid && frame != _carryStartedFrame) Place(entry, position, rotation, scale);
    }

    private Quaternion Turn(Quaternion world, DecorRotateAxis axis, float held, int pressed, bool fine, float dt, Vector3 viewForward)
    {
        float degrees = DecorBuildRotation.Degrees(held, pressed, fine, dt);
        return DecorBuildRotation.Apply(world, axis, degrees, viewForward, _normal, _align);
    }

    private void Place(DecorCoralCatalog.Entry entry, Vector3 position, Quaternion rotation, float scale)
    {
        if (IsCarrying)
        {
            // Null only when the record vanished meanwhile (a save game was loaded); the carry ends anyway.
            if (_carry.Commit(position, rotation, scale) != null) _feedback?.PlayPickupFeedback(position);
            EndCarry(position);
            return;
        }

        DecorPlacement placed = _decor.TryPlace(entry.id, position, rotation, scale);
        if (placed == null) return;
        _feedback?.PlayPickupFeedback(position);

        // The next piece of the same sort hangs at the same point; without stock the next available one.
        if (_decor.GetCount(entry.id) > 0) return;
        if (_state.SelectAvailable(IsAvailable)) ClampScale();
        else _hud?.ShowNotification("Keine Deko-Korallen mehr im Lager – crafte sie an einem Riff");
    }

    // ── Edit ──────────────────────────────────────────────────────────────────

    private void TickEdit(in DecorBuildInput keys, float dt)
    {
        ShowPreview(false);
        _status = DecorBuildStatus.Ok;
        if (_camera == null) return;
        _editFocus = DecorBuildMath.MoveTarget(_editFocus, keys.move, _camera.Yaw, DecorBuildMath.MoveSpeed, keys.fine, dt,
            PlayerPosition, DecorBuildMath.MaxDistanceFromPlayer);
        _editFocus.y = GroundHeight(_editFocus);
        _camera.SetTarget(_editFocus + Vector3.up * EditFocusHeight, EditFocusRadius);

        SetHovered(PickTarget());
        if (_hovered == null) return;
        DecorPlacement placement = _decor.Find(_hovered.Handle);
        if (placement == null) return;
        if (keys.confirm) BeginCarry(placement);
        else if (keys.delete) ReturnToStock(placement);
    }

    // The placed decor under the crosshair (Ignore Raycast layer excluded, so the preview never counts); only the
    // terrain in front of it blocks.
    private PlacedDecorView PickTarget()
    {
        Ray ray = _input.GetPointerRay();
        if (ray.direction == Vector3.zero) return null;
        int count = Physics.RaycastNonAlloc(ray, _rayHits, DecorPick.MaxDistance, Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++)
        {
            Collider collider = _rayHits[i].collider;
            PlacedDecorView view = collider != null ? collider.GetComponentInParent<PlacedDecorView>() : null;
            _pickViews[i] = view;
            _pickHits[i] = new DecorRayHit(_rayHits[i].distance, view != null ? view.Handle : DecorPick.NoDecor,
                collider is TerrainCollider);
        }
        int handle = DecorPick.Select(_pickHits, count);
        PlacedDecorView picked = null;
        for (int i = 0; i < count; i++)
        {
            if (picked == null && handle != DecorPick.NoDecor && _pickViews[i] != null && _pickViews[i].Handle == handle)
                picked = _pickViews[i];
            _pickViews[i] = null;
        }
        return picked;
    }

    private void SetHovered(PlacedDecorView view)
    {
        if (view == _hovered) return;
        if (_hovered != null) _hovered.SetHighlighted(false);
        _hovered = view;
        _hoveredName = null;
        if (view == null) return;
        view.SetHighlighted(true);
        _hoveredName = DisplayName(view.DecorId);
    }

    private void ReturnToStock(DecorPlacement placement)
    {
        if (!_decor.TakeBack(placement)) return;
        SetHovered(null);
        _feedback?.PlayPickupFeedback(placement.Position);
        _hud?.ShowNotification($"{DisplayName(placement.Id)} zurück im Lager");
    }

    private string DisplayName(string id)
    {
        DecorCoralCatalog.Entry entry = _catalog != null ? _catalog.Find(id) : null;
        return entry != null && !string.IsNullOrEmpty(entry.displayName) ? entry.displayName : id;
    }

    // ── Pose + ground ─────────────────────────────────────────────────────────

    private DecorCoralCatalog.Entry Current
    {
        get
        {
            if (_state == null || _state.Category < 0 || _state.Category >= _categories.Count) return null;
            IReadOnlyList<DecorCoralCatalog.Entry> entries = _categories[_state.Category].Entries;
            return _state.Item >= 0 && _state.Item < entries.Count ? entries[_state.Item] : null;
        }
    }

    private float CurrentScale
    {
        get
        {
            DecorCoralCatalog.Entry entry = Current;
            return entry != null ? DecorPlacementMath.ClampScale(_scale, entry.minScale, entry.maxScale) : _scale;
        }
    }

    private void ClampScale() => _scale = CurrentScale;

    private bool IsAvailable(int category, int item) =>
        category >= 0 && category < _categories.Count && item >= 0 && item < _categories[category].Entries.Count &&
        _decor.GetCount(_categories[category].Entries[item].id) > 0;

    private Vector3 PlayerPosition => _player != null ? _player.transform.position : _target;

    // False without terrain under the point; the pose then stays at the target.
    private bool TryPose(DecorCoralCatalog.Entry entry, out Vector3 position, out Quaternion rotation, out float scale,
        out bool belowSurface)
    {
        rotation = DecorBuildRotation.ToWorld(_localRotation, _normal, _align);
        scale = DecorPlacementMath.ClampScale(_scale, entry.minScale, entry.maxScale);
        position = _target;
        belowSurface = true;
        if (!OnTerrain(_target)) return false;

        Terrain terrain = _terrain;
        float baseHeight = terrain.transform.position.y;
        Func<float, float, float> ground = (x, z) => terrain.SampleHeight(new Vector3(x, 0f, z)) + baseHeight;
        position = DecorPlacementMath.GroundedPosition(_target, LocalBounds(entry), rotation,
            entry.prefab.transform.localScale * scale, ground);
        belowSurface = _water == null || position.y < _water.SurfaceHeight;
        return true;
    }

    private bool OnTerrain(Vector3 point)
    {
        if (_terrain == null) _terrain = Terrain.activeTerrain;
        if (_terrain == null || _terrain.terrainData == null) return false;
        Vector3 origin = _terrain.GetPosition();
        Vector3 size = _terrain.terrainData.size;
        return point.x >= origin.x && point.x <= origin.x + size.x && point.z >= origin.z && point.z <= origin.z + size.z;
    }

    private float GroundHeight(Vector3 point) =>
        OnTerrain(point) ? _terrain.SampleHeight(point) + _terrain.GetPosition().y : point.y;

    private Vector3 GroundNormal(Vector3 point)
    {
        if (!OnTerrain(point)) return Vector3.up;
        Vector3 origin = _terrain.GetPosition();
        Vector3 size = _terrain.terrainData.size;
        return _terrain.terrainData.GetInterpolatedNormal((point.x - origin.x) / size.x, (point.z - origin.z) / size.z);
    }

    private Vector3 Centre(DecorCoralCatalog.Entry entry, Vector3 position, Quaternion rotation, float scale) =>
        position + rotation * Vector3.Scale(entry.prefab.transform.localScale * scale, LocalBounds(entry).center);

    private float Radius(DecorCoralCatalog.Entry entry, float scale) =>
        Mathf.Max(0.1f, Vector3.Scale(entry.prefab.transform.localScale * scale, LocalBounds(entry).extents).magnitude);

    // Mesh bounds of the prefab in its root space (without the root's own scale); the pivot may sit anywhere.
    private Bounds LocalBounds(DecorCoralCatalog.Entry entry)
    {
        if (_localBounds.TryGetValue(entry.id, out Bounds bounds)) return bounds;
        Transform root = entry.prefab.transform;
        if (!PlayerAvatarFactory.TryLocalMeshBounds(root, new[] { root }, false, out bounds))
            bounds = new Bounds(new Vector3(0f, 0.5f, 0f), Vector3.one);
        _localBounds[entry.id] = bounds;
        return bounds;
    }

    // ── Preview ───────────────────────────────────────────────────────────────

    private void UpdatePreview(DecorCoralCatalog.Entry entry, Vector3 position, Quaternion rotation, float scale, bool valid)
    {
        if (_preview == null || _previewId != entry.id) BuildPreview(entry);
        if (_preview == null) return;
        ShowPreview(true);
        _preview.transform.SetPositionAndRotation(position, rotation);
        _preview.transform.localScale = entry.prefab.transform.localScale * scale;
        _ghost.color = valid ? ValidColor : InvalidColor;
    }

    private void BuildPreview(DecorCoralCatalog.Entry entry)
    {
        if (_preview != null) Destroy(_preview);
        _previewId = entry.id;
        _preview = Instantiate(entry.prefab);
        _preview.name = "DecorPreview";
        foreach (Collider collider in _preview.GetComponentsInChildren<Collider>(true)) Destroy(collider);
        foreach (Rigidbody body in _preview.GetComponentsInChildren<Rigidbody>(true)) Destroy(body);
        foreach (Transform child in _preview.GetComponentsInChildren<Transform>(true))
            child.gameObject.layer = 2; // Ignore Raycast: the edit crosshair must reach the placed decor behind it.
        foreach (Renderer renderer in _preview.GetComponentsInChildren<Renderer>(true))
        {
            var materials = new Material[renderer.sharedMaterials.Length];
            for (int i = 0; i < materials.Length; i++) materials[i] = _ghost;
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    private void ShowPreview(bool visible)
    {
        if (_preview != null && _preview.activeSelf != visible) _preview.SetActive(visible);
    }

    private static Material CreateGhostMaterial()
    {
        var material = new Material(Shader.Find("Standard")) { name = "DecorPreviewGhost" };
        material.SetFloat("_Mode", 3f);
        material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetInt("_ZWrite", 0);
        material.EnableKeyword("_ALPHABLEND_ON");
        material.renderQueue = 3000;
        material.color = ValidColor;
        return material;
    }
}
