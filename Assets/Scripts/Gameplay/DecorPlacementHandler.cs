using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VContainer;

// Decor mode (B): a see-through preview of the selected decor coral follows the crosshair on the ground; R / T /
// + − turn, tilt and size it, N aligns it to the slope, right click places it (one from the stock), F takes the
// decor under the crosshair back. Shares the right click with the coral ring, so only one of them is open.
// Created by GameLifetimeScope at runtime.
public class DecorPlacementHandler : MonoBehaviour
{
    [Inject] private IInputService _input;
    [Inject] private IDecorCoralService _decor;
    [Inject] private IHUDService _hud;
    [Inject] private IFeedbackService _feedback;
    [Inject] private IObjectResolver _resolver;

    public static bool IsActive { get; private set; }
    public static event Action<bool> OnModeChanged;

    private const float MaxPlaceDistance = 40f;
    private const float PlaceCooldownSeconds = 0.25f;
    private const float LabelHeightPadding = 0.6f;
    private static readonly Color ValidColor = new Color(0.45f, 1f, 0.75f, 0.45f);
    private static readonly Color InvalidColor = new Color(1f, 0.35f, 0.3f, 0.45f);

    private DecorCoralCatalog _catalog;
    private readonly List<DecorCoralCatalog.Entry> _entries = new List<DecorCoralCatalog.Entry>();
    private int _selected;
    private float _yaw;
    private float _tilt;
    private float _scale = 1f;
    private bool _alignToGround;
    private float _cooldownUntil;

    private GameObject _preview;
    private string _previewId;
    private Material _ghost;
    private TextMeshPro _label;
    private bool _started;

    private void Start()
    {
        if (_input == null || _decor == null) return;
        _resolver?.TryResolve(out _catalog);
        if (_catalog != null && _catalog.entries != null)
            foreach (DecorCoralCatalog.Entry entry in _catalog.entries)
                if (entry != null && entry.prefab != null && !string.IsNullOrEmpty(entry.id)) _entries.Add(entry);
        _ghost = CreateGhostMaterial();
        _label = CreateLabel();
        CoralRingInventory.OnShown += HandleRingShown;
        _decor.OnDecorCountChanged += HandleCountChanged;
        _started = true;
    }

    private void OnDestroy()
    {
        if (_started)
        {
            CoralRingInventory.OnShown -= HandleRingShown;
            _decor.OnDecorCountChanged -= HandleCountChanged;
        }
        if (IsActive) SetActive(false);
        if (_ghost != null) Destroy(_ghost);
    }

    private void HandleRingShown()
    {
        if (IsActive) SetActive(false);
    }

    private void HandleCountChanged(string id, int count)
    {
        if (IsActive) RefreshLabel();
    }

    private void Update()
    {
        if (!_started) return;
        if (_input.IsDecorModeToggleTriggered()) Toggle();
        if (!IsActive) return;

        if (!_input.IsMovementEnabled)
        {
            ShowPreview(false);
            return;
        }

        HandleSelection();
        HandleAdjustments(Time.deltaTime);
        if (_input.IsDecorTakeBackTriggered()) TakeBackUnderCrosshair();

        DecorCoralCatalog.Entry entry = Current;
        if (entry == null || !TryGroundHit(out RaycastHit hit))
        {
            ShowPreview(false);
            return;
        }

        bool hasStock = _decor.GetCount(entry.id) > 0;
        Quaternion rotation = DecorPlacementMath.Orientation(_yaw, _tilt, hit.normal, _alignToGround);
        float scale = DecorPlacementMath.ClampScale(_scale, entry.minScale, entry.maxScale);
        UpdatePreview(entry, hit.point, rotation, scale, hasStock);

        if (_input.IsPlaceTriggered() && Time.time >= _cooldownUntil)
        {
            _cooldownUntil = Time.time + PlaceCooldownSeconds;
            if (!hasStock)
                _hud?.ShowNotification($"Keine {entry.displayName} auf Lager – crafte sie an einem Riff");
            else if (_decor.TryPlace(entry.id, hit.point, rotation, scale) != null)
            {
                _feedback?.PlayPickupFeedback(hit.point);
                if (_decor.GetCount(entry.id) == 0) SelectNextWithStock(1);
            }
        }
    }

    private DecorCoralCatalog.Entry Current => _entries.Count > 0 ? _entries[_selected] : null;

    private void Toggle()
    {
        if (!IsActive && _entries.Count == 0)
        {
            _hud?.ShowNotification("Keine Deko-Korallen eingerichtet – Riff → Setup Decor Corals");
            return;
        }
        SetActive(!IsActive);
        if (!IsActive) return;
        if (_decor.GetCount(Current.id) == 0) SelectNextWithStock(1);
        _hud?.ShowNotification(_decor.TotalCount > 0
            ? "Deko-Modus: Rechtsklick platzieren · R/T drehen/neigen · +/− Größe · N Hang · F zurücknehmen · B beenden"
            : "Keine Deko-Korallen auf Lager – crafte sie an einem Riff. F nimmt platzierte zurück.");
    }

    private void SetActive(bool active)
    {
        if (IsActive == active) return;
        IsActive = active;
        if (!active) ShowPreview(false);
        OnModeChanged?.Invoke(active);
    }

    private void HandleSelection()
    {
        int number = _input.GetDecorSelectionNumber();
        if (number >= 0 && number < _entries.Count) Select(number);
        int cycle = _input.GetDecorCycle();
        if (cycle != 0) SelectNextWithStock(cycle);
    }

    // Steps through the sorts in stock; with none in stock it just steps.
    private void SelectNextWithStock(int step)
    {
        if (_entries.Count == 0) return;
        for (int i = 1; i <= _entries.Count; i++)
        {
            int candidate = ((_selected + step * i) % _entries.Count + _entries.Count) % _entries.Count;
            if (_decor.GetCount(_entries[candidate].id) > 0)
            {
                Select(candidate);
                return;
            }
        }
        Select(((_selected + step) % _entries.Count + _entries.Count) % _entries.Count);
    }

    private void Select(int index)
    {
        _selected = index;
        RefreshLabel();
    }

    private void HandleAdjustments(float deltaTime)
    {
        _yaw = DecorPlacementMath.WrapYaw(_yaw + _input.GetDecorRotateAxis() * DecorPlacementMath.RotateDegreesPerSecond * deltaTime);
        _tilt = DecorPlacementMath.ClampTilt(_tilt + _input.GetDecorTiltAxis() * DecorPlacementMath.TiltDegreesPerSecond * deltaTime);
        DecorCoralCatalog.Entry entry = Current;
        float scaleAxis = _input.GetDecorScaleAxis();
        if (entry != null && scaleAxis != 0f)
        {
            _scale = DecorPlacementMath.StepScale(_scale, scaleAxis, deltaTime, entry.minScale, entry.maxScale);
            RefreshLabel();
        }
        if (_input.IsDecorAlignToggleTriggered())
        {
            _alignToGround = !_alignToGround;
            RefreshLabel();
        }
    }

    private bool TryGroundHit(out RaycastHit ground)
    {
        Ray ray = _input.GetPointerRay();
        ground = default;
        if (ray.direction == Vector3.zero) return false;
        RaycastHit[] hits = Physics.RaycastAll(ray, MaxPlaceDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool found = false;
        foreach (RaycastHit hit in hits)
        {
            if (!(hit.collider is TerrainCollider) || hit.distance >= best) continue;
            best = hit.distance;
            ground = hit;
            found = true;
        }
        return found;
    }

    private void TakeBackUnderCrosshair()
    {
        Ray ray = _input.GetPointerRay();
        if (ray.direction == Vector3.zero) return;
        RaycastHit[] hits = Physics.RaycastAll(ray, MaxPlaceDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        PlacedDecorView nearest = null;
        float best = float.MaxValue;
        foreach (RaycastHit hit in hits)
        {
            var view = hit.collider.GetComponentInParent<PlacedDecorView>();
            if (view == null || hit.distance >= best) continue;
            best = hit.distance;
            nearest = view;
        }
        if (nearest == null) return;
        DecorPlacement placement = _decor.Find(nearest.Handle);
        if (placement == null || !_decor.TakeBack(placement)) return;
        string name = _catalog != null ? _catalog.DisplayName(placement.Id) : placement.Id;
        _hud?.ShowNotification($"{name} zurück im Lager");
    }

    private void UpdatePreview(DecorCoralCatalog.Entry entry, Vector3 position, Quaternion rotation, float scale, bool valid)
    {
        if (_preview == null || _previewId != entry.id) BuildPreview(entry);
        if (_preview == null) return;
        ShowPreview(true);
        _preview.transform.SetPositionAndRotation(position, rotation);
        _preview.transform.localScale = entry.prefab.transform.localScale * scale;
        _ghost.color = valid ? ValidColor : InvalidColor;

        if (_label == null) return;
        float height = DecorGardenView.TryVisibleBounds(_preview, out Bounds bounds) ? bounds.max.y : position.y + 1f;
        _label.transform.position = new Vector3(position.x, height + LabelHeightPadding, position.z);
        Camera camera = PS_TiltFive.Core.CameraHelper.Main;
        if (camera != null) _label.transform.rotation = Quaternion.LookRotation(_label.transform.position - camera.transform.position);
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
            child.gameObject.layer = 2; // Ignore Raycast: the crosshair ray must reach the ground through the preview.
        foreach (Renderer renderer in _preview.GetComponentsInChildren<Renderer>(true))
        {
            var materials = new Material[renderer.sharedMaterials.Length];
            for (int i = 0; i < materials.Length; i++) materials[i] = _ghost;
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        RefreshLabel();
    }

    private void ShowPreview(bool visible)
    {
        if (_preview != null && _preview.activeSelf != visible) _preview.SetActive(visible);
        if (_label != null && _label.gameObject.activeSelf != visible) _label.gameObject.SetActive(visible);
    }

    private void RefreshLabel()
    {
        DecorCoralCatalog.Entry entry = Current;
        if (_label == null || entry == null) return;
        int count = _decor.GetCount(entry.id);
        float scale = DecorPlacementMath.ClampScale(_scale, entry.minScale, entry.maxScale);
        string align = _alignToGround ? " · Hang" : string.Empty;
        _label.text = $"{entry.displayName} ×{count}\n<size=70%>{scale:0.00}×{align}</size>";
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

    private TextMeshPro CreateLabel()
    {
        var labelObject = new GameObject("DecorPreviewLabel");
        labelObject.transform.SetParent(transform, false);
        labelObject.layer = 2;
        var label = labelObject.AddComponent<TextMeshPro>();
        ThemeText.Apply(label, TextTier.Body, 3f, Color.white);
        ThemeText.Shadow(label, new Color(0f, 0f, 0f, 0.8f));
        label.alignment = TextAlignmentOptions.Bottom;
        label.enableWordWrapping = false;
        label.rectTransform.sizeDelta = new Vector2(8f, 2f);
        labelObject.SetActive(false);
        return label;
    }
}
