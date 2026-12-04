using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Passive view of the parchment map. Positions arrive in normalized map space (see ReefMapProjection);
// markers are anchored at that point inside the zoomable content, so zoom and pan need no re-projection.
public class ReefMapPanel : MonoBehaviour
{
    [Serializable]
    public class AnimalIcon
    {
        public AnimalType animal;
        public Sprite sprite;
    }

    [SerializeField] private AspectRatioFitter _aspectFitter;
    [SerializeField] private RectTransform _markerContainer;
    [SerializeField] private RectTransform _playerPing;
    [Tooltip("Only the pop-out window has notes and a legend (side bar); the inventory page leaves both empty.")]
    [SerializeField] private TMP_Text _notesLabel;
    [SerializeField] private ReefMapZoom _zoom;
    [SerializeField] private ReefMapLegend _legend;
    [Tooltip("\"Karte öffnen\" on the inventory page; empty on the window's own map.")]
    [SerializeField] private Button _popOutButton;
    [Tooltip("Baked dashed zone borders (Riff → Bake Reef Map with a ReefZoneMap); shown with the Zonen layer.")]
    [SerializeField] private GameObject _zoneOverlay;

    [Header("Marker Sprites")]
    [SerializeField] private Sprite _questGiverSprite;
    [SerializeField] private AnimalIcon[] _animalIcons;
    [SerializeField] private Sprite _coralSprite;
    [SerializeField] private Sprite _trashSiteSprite;
    [Tooltip("Baked by Riff → Bake Reef Map (ReefMap_Trade.png); drawn under the name of every reef trade station.")]
    [SerializeField] private Sprite _tradeSprite;
    [SerializeField] private float _tradeSize = 26f;
    [SerializeField] private float _questGiverSize = 30f;
    [SerializeField] private float _animalSize = 40f;
    [SerializeField] private float _coralSize = 20f;
    [SerializeField] private float _trashSiteSize = 28f;
    [Tooltip("Inhabited decor habitat: the species icon from the HabitatSpeciesCatalog.")]
    [SerializeField] private float _habitatSize = 30f;
    [SerializeField] private float _highlightScale = 1.35f;

    [Header("Labels")]
    [SerializeField] private TMP_FontAsset _labelFont;
    [SerializeField] private float _landmarkFontSize = 22f;
    [SerializeField] private float _countFontSize = 15f;
    [Tooltip("Slight tilt so the reef names read as hand lettering rather than UI.")]
    [SerializeField] private float _landmarkTilt = -4f;

    [SerializeField] private InventoryTheme _theme;

    private static readonly Color AnimalInk = Color.white;
    private const float TradeGlyphPivotY = 1.75f;

    private InventoryTheme Theme => InventoryTheme.OrDefault(_theme);

    private sealed class Slot
    {
        public RectTransform root;
        public Image image;
        public TMP_Text label;
    }

    private readonly List<Slot> _slots = new List<Slot>();
    private float _zoomScale = 1f;

    public bool IsVisible { get; private set; }
    public bool HasNotes => _notesLabel != null;

    // On-screen size of the parchment in canvas units (content size × zoom) — the space clustering works in.
    public Vector2 MapSize => _markerContainer != null ? _markerContainer.rect.size * _zoomScale : Vector2.one;

    public event Action OnMapScaleChanged;
    public event Action<MapLayer> OnLayerToggleRequested;
    public event Action OnPopOutRequested;

    private void Awake()
    {
        if (_zoom != null) _zoom.OnZoomChanged += HandleZoomChanged;
        if (_legend != null) _legend.OnLayerClicked += HandleLayerClicked;
        if (_popOutButton != null) _popOutButton.onClick.AddListener(HandlePopOutClicked);
    }

    private void OnDestroy()
    {
        if (_zoom != null) _zoom.OnZoomChanged -= HandleZoomChanged;
        if (_legend != null) _legend.OnLayerClicked -= HandleLayerClicked;
        if (_popOutButton != null) _popOutButton.onClick.RemoveListener(HandlePopOutClicked);
    }

    public void SetVisible(bool visible) => IsVisible = visible;

    public void SetAspectRatio(float aspect)
    {
        if (_aspectFitter != null && aspect > 0f) _aspectFitter.aspectRatio = aspect;
    }

    public void SetLayerVisible(MapLayer layer, bool visible)
    {
        if (_legend != null) _legend.SetLayerVisible(layer, visible);
        if (layer == MapLayer.Zones && _zoneOverlay != null) _zoneOverlay.SetActive(visible);
    }

    public void SetPlayerPosition(Vector2 mapPosition, float rotation)
    {
        if (_playerPing == null) return;
        Place(_playerPing, mapPosition);
        _playerPing.localRotation = Quaternion.Euler(0f, 0f, rotation);
    }

    public void SetMarkers(IReadOnlyList<MapMarker> markers)
    {
        if (_markerContainer == null) return;

        for (int i = 0; i < markers.Count; i++)
        {
            Slot slot = i < _slots.Count ? _slots[i] : CreateSlot(i);
            ApplyMarker(slot, markers[i]);
        }

        for (int i = markers.Count; i < _slots.Count; i++)
            if (_slots[i].root.gameObject.activeSelf) _slots[i].root.gameObject.SetActive(false);
    }

    public void SetNotes(string notes)
    {
        if (_notesLabel != null) _notesLabel.text = notes;
    }

    private void ApplyMarker(Slot slot, MapMarker marker)
    {
        if (!slot.root.gameObject.activeSelf) slot.root.gameObject.SetActive(true);

        float size;
        Sprite sprite;
        Color color;
        switch (marker.kind)
        {
            case MapMarkerKind.Animal:
                (sprite, color, size) = (AnimalSprite(marker.animal), AnimalInk, _animalSize);
                break;
            case MapMarkerKind.Coral:
                (sprite, color, size) = (_coralSprite, Theme.mapCoralInk, _coralSize * ClusterGrowth(marker.count));
                break;
            case MapMarkerKind.TrashCluster:
                (sprite, color, size) = (_trashSiteSprite, Theme.mapTrashInk, _trashSiteSize * ClusterGrowth(marker.count));
                break;
            case MapMarkerKind.Habitat:
                (sprite, color, size) = marker.icon != null
                    ? (marker.icon, Color.white, _habitatSize * ClusterGrowth(marker.count))
                    : (_coralSprite, marker.tint, _coralSize * 1.3f * ClusterGrowth(marker.count));
                break;
            case MapMarkerKind.TradeStation:
                (sprite, color, size) = (_tradeSprite, Theme.mapInkDark, _tradeSize);
                break;
            case MapMarkerKind.Landmark:
            case MapMarkerKind.Zone:
                (sprite, color, size) = (null, Color.clear, 0f);
                break;
            default:
                float giverSize = marker.highlighted ? _questGiverSize * _highlightScale : _questGiverSize;
                (sprite, color, size) = (_questGiverSprite, marker.highlighted ? Theme.mapInk : Theme.mapInkFaded, giverSize);
                break;
        }

        bool hasImage = sprite != null;
        if (slot.image.enabled != hasImage) slot.image.enabled = hasImage;
        if (hasImage)
        {
            if (slot.image.sprite != sprite) slot.image.sprite = sprite;
            slot.image.color = color;
        }

        slot.root.sizeDelta = new Vector2(size, size);
        // The pivot puts the trade glyph under the reef name, at the same on-screen gap for every zoom level.
        slot.root.pivot = marker.kind == MapMarkerKind.TradeStation ? new Vector2(0.5f, TradeGlyphPivotY) : new Vector2(0.5f, 0.5f);
        slot.root.localRotation = marker.kind == MapMarkerKind.Landmark ? Quaternion.Euler(0f, 0f, _landmarkTilt) : Quaternion.identity;
        ApplyLabel(slot, marker);
        Place(slot.root, marker.position);
    }

    // Landmark names sit centred on the reef; counts hang off the top-right of their symbol.
    private void ApplyLabel(Slot slot, MapMarker marker)
    {
        bool hasLabel = !string.IsNullOrEmpty(marker.label);
        if (!hasLabel)
        {
            if (slot.label != null && slot.label.gameObject.activeSelf) slot.label.gameObject.SetActive(false);
            return;
        }

        if (slot.label == null) slot.label = CreateLabel(slot.root);
        if (!slot.label.gameObject.activeSelf) slot.label.gameObject.SetActive(true);
        if (!ReferenceEquals(slot.label.text, marker.label)) slot.label.text = marker.label;

        RectTransform rect = slot.label.rectTransform;
        if (marker.kind == MapMarkerKind.Zone)
        {
            // Smaller and lighter than the reef names; the player's zone is inked a little darker,
            // the target zone of an active quest larger and in the quest ink.
            ThemeText.Apply(slot.label, TextTier.Caption,
                marker.questTarget ? Theme.mapZoneFontSize * Theme.mapQuestZoneScale : Theme.mapZoneFontSize,
                marker.questTarget ? Theme.mapQuestZoneInk : marker.highlighted ? Theme.mapInkDark : Theme.mapZoneInk,
                marker.highlighted || marker.questTarget ? FontStyles.Italic | FontStyles.Bold : FontStyles.Italic, 0f, Theme);
            slot.label.alignment = TextAlignmentOptions.Center;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        }
        else if (marker.kind == MapMarkerKind.Landmark)
        {
            ThemeText.Apply(slot.label, TextTier.Caption, _landmarkFontSize, Color.Lerp(marker.tint, Theme.mapInkDark, 0.6f),
                            FontStyles.Italic | FontStyles.Bold, 0f, Theme);
            slot.label.alignment = TextAlignmentOptions.Center;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        }
        else
        {
            ThemeText.Apply(slot.label, TextTier.Body, _countFontSize, Theme.mapInkDark, FontStyles.Bold, 0f, Theme);
            slot.label.alignment = TextAlignmentOptions.BottomLeft;
            rect.anchorMin = rect.anchorMax = new Vector2(0.85f, 0.85f);
            rect.pivot = new Vector2(0f, 0f);
        }
        rect.anchoredPosition = Vector2.zero;
    }

    // Bigger clusters draw a little larger, capped so a dense reef does not swallow its neighbours.
    private static float ClusterGrowth(int count) => 1f + 0.15f * Mathf.Min(Mathf.Log(Mathf.Max(count, 1), 2f), 3f);

    // Anchoring at the normalized point keeps markers correct for any content size or zoom level.
    private void Place(RectTransform rect, Vector2 mapPosition)
    {
        rect.anchorMin = rect.anchorMax = mapPosition;
        rect.anchoredPosition = Vector2.zero;
        rect.localScale = Vector3.one / _zoomScale;
    }

    private Slot CreateSlot(int index)
    {
        var markerObject = new GameObject($"Marker_{index}", typeof(RectTransform));
        markerObject.transform.SetParent(_markerContainer, false);
        var image = markerObject.AddComponent<Image>();
        image.preserveAspect = true;
        image.raycastTarget = false;
        image.rectTransform.pivot = new Vector2(0.5f, 0.5f);

        var slot = new Slot { root = image.rectTransform, image = image };
        _slots.Add(slot);
        return slot;
    }

    private TMP_Text CreateLabel(RectTransform parent)
    {
        var labelObject = new GameObject("Label", typeof(RectTransform));
        labelObject.transform.SetParent(parent, false);
        var label = labelObject.AddComponent<TextMeshProUGUI>();
        if (_labelFont != null) label.font = _labelFont;
        label.raycastTarget = false;
        label.enableWordWrapping = false;
        label.overflowMode = TextOverflowModes.Overflow;
        label.rectTransform.sizeDelta = new Vector2(220f, 30f);
        return label;
    }

    private Sprite AnimalSprite(AnimalType animal)
    {
        if (_animalIcons == null) return null;
        foreach (AnimalIcon icon in _animalIcons)
            if (icon.animal == animal) return icon.sprite;
        return null;
    }

    private void HandleLayerClicked(MapLayer layer) => OnLayerToggleRequested?.Invoke(layer);

    private void HandlePopOutClicked() => OnPopOutRequested?.Invoke();

    // Markers keep their on-screen size while the parchment underneath is zoomed.
    private void HandleZoomChanged(float zoom)
    {
        _zoomScale = Mathf.Max(zoom, 0.0001f);
        Vector3 inverse = Vector3.one / _zoomScale;
        if (_playerPing != null) _playerPing.localScale = inverse;
        foreach (Slot slot in _slots)
            slot.root.localScale = inverse;
        OnMapScaleChanged?.Invoke();
    }
}
