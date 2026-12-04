using System.Collections.Generic;
using TMPro;
using UnityEngine;
using PS_TiltFive.Core;

// What the plant cursor shows while the coral ring is open (independent of the planning view): the radius of the
// chosen coral type as a ring on the ground at the target point and a world label "zersetzt: Strohhalm · 14 m" with
// the trash icons. Overlapping corals of the same type make the ring brighter and wider and add "überlappt …",
// so the player can space them. Owned by CoralPlantHandler; no collider, layer "Ignore Raycast".
public sealed class PlantCursorPreview
{
    private const float LabelHeight = 1.6f;
    private const float IconSize = 0.45f;
    private const float RebuildDistance = 0.25f;

    private readonly CoralEcologySettings _settings;
    private readonly TrashCatalog _trashCatalog;
    private readonly InventoryTheme _theme;
    private readonly GroundRingView _ring;
    private readonly GameObject _labelRoot;
    private readonly TextMeshPro _label;
    private readonly WorldIconRow _icons;

    private bool _hasShape;
    private Vector3 _shownAt;
    private CoralType _shownType;
    private int _shownOverlaps = -1;

    public PlantCursorPreview(CoralEcologySettings settings, TrashCatalog trashCatalog, InventoryTheme theme)
    {
        _settings = settings ?? CoralEcologySettings.CreateDefault();
        _trashCatalog = trashCatalog;
        _theme = InventoryTheme.OrDefault(theme);
        _ring = new GroundRingView("PlantCursorRadius");

        _labelRoot = new GameObject("PlantCursorInfo") { layer = 2 };
        var labelObject = new GameObject("Label") { layer = 2 };
        labelObject.transform.SetParent(_labelRoot.transform, false);
        _label = labelObject.AddComponent<TextMeshPro>();
        _label.alignment = TextAlignmentOptions.Top;
        _label.enableWordWrapping = false;
        ThemeText.Apply(_label, TextTier.Caption, 3f, _theme.text, FontStyles.Italic, 0f, _theme);
        ThemeText.Shadow(_label, new Color(0f, 0f, 0f, 0.8f));
        _icons = new WorldIconRow(_labelRoot.transform, IconSize);
        _icons.Root.localPosition = new Vector3(0f, IconSize * 0.75f, 0f);
        _labelRoot.SetActive(false);
    }

    public void Show(Vector3 point, CoralType type, IReadOnlyList<PlantedCoral> corals)
    {
        CoralPlanningSettings planning = _settings.planning ?? new CoralPlanningSettings();
        CoralEcologyEntry entry = _settings.Find(type);
        if (entry == null)
        {
            Hide();
            return;
        }

        int overlaps = CoralPlanning.CountOverlaps(point, type, corals, _settings);
        bool moved = !_hasShape || type != _shownType || (point - _shownAt).sqrMagnitude > RebuildDistance * RebuildDistance;
        if (moved || overlaps != _shownOverlaps)
        {
            bool overlapping = overlaps > 0;
            Color color = PlanningViewController.RingColor(entry, overlapping ? planning.overlapAlpha : planning.ringAlpha);
            float width = planning.lineWidth * (overlapping ? Mathf.Max(1f, planning.overlapWidthScale) : 1f);
            if (moved)
                _ring.Show(point, entry.radius, CoralPlanning.SegmentCount(entry.radius, planning),
                    GroundRingView.TerrainGround(), planning.groundOffset, color, width, false, planning.dashLength);
            else _ring.SetStyle(color, width, false, planning.dashLength);
            if (type != _shownType || !_hasShape || overlaps != _shownOverlaps) UpdateLabel(type, overlaps);
            _hasShape = true;
            _shownAt = point;
            _shownType = type;
            _shownOverlaps = overlaps;
        }

        if (!_labelRoot.activeSelf) _labelRoot.SetActive(true);
        _labelRoot.transform.position = point + Vector3.up * LabelHeight;
        Camera camera = CameraHelper.Main;
        if (camera != null)
            _labelRoot.transform.rotation = Quaternion.LookRotation(_labelRoot.transform.position - camera.transform.position);
    }

    private void UpdateLabel(CoralType type, int overlaps)
    {
        CoralDecomposeInfo info = CoralPlanningText.Describe(_settings, type, _trashCatalog);
        string text = CoralPlanningText.Line(info);
        string overlap = CoralPlanningText.OverlapText(overlaps);
        if (!string.IsNullOrEmpty(overlap))
            text += $"\n<color=#{ColorUtility.ToHtmlStringRGB(_theme.tradeShortageColor)}>{overlap}</color>";
        _label.text = text;
        _icons.Set(info.Icons(_trashCatalog));
    }

    public void Hide()
    {
        _ring.Hide();
        if (_labelRoot != null && _labelRoot.activeSelf) _labelRoot.SetActive(false);
        _hasShape = false;
        _shownOverlaps = -1;
    }

    public void Destroy()
    {
        _ring.Destroy();
        if (_labelRoot != null) Object.Destroy(_labelRoot);
    }
}

// A centred row of trash icons in the world (SpriteRenderers), for the plant cursor and the coral ring slots.
public sealed class WorldIconRow
{
    private readonly List<SpriteRenderer> _renderers = new List<SpriteRenderer>();
    private readonly float _size;

    public Transform Root { get; }

    public WorldIconRow(Transform parent, float size)
    {
        _size = Mathf.Max(0.01f, size);
        var root = new GameObject("Icons") { layer = 2 };
        root.transform.SetParent(parent, false);
        Root = root.transform;
    }

    public void Set(IReadOnlyList<Sprite> icons)
    {
        int count = icons != null ? icons.Count : 0;
        while (_renderers.Count < count)
        {
            var iconObject = new GameObject("Icon") { layer = 2 };
            iconObject.transform.SetParent(Root, false);
            var renderer = iconObject.AddComponent<SpriteRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _renderers.Add(renderer);
        }
        float spacing = _size * 1.15f;
        for (int i = 0; i < _renderers.Count; i++)
        {
            SpriteRenderer renderer = _renderers[i];
            bool used = i < count && icons[i] != null;
            renderer.gameObject.SetActive(used);
            if (!used) continue;
            Sprite sprite = icons[i];
            renderer.sprite = sprite;
            float extent = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
            renderer.transform.localScale = Vector3.one * (extent > 0f ? _size / extent : 1f);
            // The parent faces away from the camera like a TMP label, so local +x is right on screen.
            renderer.transform.localPosition = new Vector3((i - (count - 1) * 0.5f) * spacing, 0f, 0f);
        }
    }
}
