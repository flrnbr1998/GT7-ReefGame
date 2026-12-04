using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Passive view of the coral ring: flat tiles in the style of the collection slots on their own overlay canvas.
// CoralRingInventory projects the ring points to the screen and feeds the poses.
public class CoralRingView : MonoBehaviour
{
    private const int SortingOrder = 90;
    private const int MaxBadgeCount = 99;
    private const int MaxCaptionIcons = 4;
    private const float CaptionIconSize = 22f;
    private const float LockSize = 22f;
    private const string NoSeedlingsText = "Keine Setzlinge – crafte sie an einem Riff";
    private const string LockedText = "Noch nicht freigeschaltet";

    private sealed class Tile
    {
        public RectTransform Root;
        public CanvasGroup Group;
        public Image Icon;
        public Image Frame;
        public GameObject Badge;
        public TMP_Text BadgeLabel;
        public Image Lock;
    }

    private InventoryTheme _theme;
    private float _tileSize = 88f;
    private Canvas _canvas;
    private RectTransform _rootRect;
    private CanvasGroup _rootGroup;
    private RectTransform _tileParent;
    private readonly List<Tile> _tiles = new List<Tile>();
    private readonly List<CoralRingSlotLine> _lines = new List<CoralRingSlotLine>();

    private RectTransform _caption;
    private TMP_Text _captionName;
    private TMP_Text _captionDetail;
    private TMP_Text _captionNote;
    private RectTransform _captionIconRow;
    private readonly List<Image> _captionIcons = new List<Image>();
    private bool _built;

    public int SlotCount => _tiles.Count;
    public float ScaleFactor => _canvas != null ? _canvas.scaleFactor : 1f;

    public void Initialize(InventoryTheme theme, float tileSize = 88f)
    {
        _theme = InventoryTheme.OrDefault(theme);
        _tileSize = tileSize;
        if (!_built) Build();
    }

    private void Awake()
    {
        if (!_built) Build();
    }

    public void SetAlpha(float alpha)
    {
        if (_rootGroup == null) return;
        _rootGroup.alpha = alpha;
        _canvas.enabled = alpha > 0.001f;
    }

    public void SetSlots(IReadOnlyList<CoralRingSlotLine> lines)
    {
        if (!_built) Build();
        _lines.Clear();
        _lines.AddRange(lines);
        while (_tiles.Count < _lines.Count) _tiles.Add(CreateTile(_tiles.Count));
        for (int i = 0; i < _tiles.Count; i++)
        {
            bool used = i < _lines.Count;
            _tiles[i].Root.gameObject.SetActive(used);
            if (used) ShowLine(_tiles[i], _lines[i]);
        }
    }

    public void SetSlotPose(int index, Vector2 screenPoint, float scale, float alpha, bool selected)
    {
        if (index < 0 || index >= _lines.Count) return;
        Tile tile = _tiles[index];
        if (!ToCanvas(screenPoint, out Vector2 local))
        {
            HideSlot(index);
            return;
        }
        tile.Root.gameObject.SetActive(true);
        tile.Root.anchoredPosition = local;
        tile.Root.localScale = Vector3.one * scale;
        tile.Group.alpha = alpha;
        tile.Frame.color = selected ? _theme.slotFrameHover : _theme.slotFrameColor;
    }

    public void HideSlot(int index)
    {
        if (index >= 0 && index < _tiles.Count) _tiles[index].Root.gameObject.SetActive(false);
    }

    public void SetDrawOrder(IReadOnlyList<int> backToFront)
    {
        for (int i = 0; i < backToFront.Count; i++)
            if (backToFront[i] < _tiles.Count) _tiles[backToFront[i]].Root.SetSiblingIndex(i);
        if (_caption != null) _caption.SetAsLastSibling();
    }

    public void SetCaption(Vector2 screenPointBelowTile, CoralRingSlotLine line)
    {
        if (!ToCanvas(screenPointBelowTile, out Vector2 local))
        {
            HideCaption();
            return;
        }
        _caption.gameObject.SetActive(true);
        _caption.anchoredPosition = local;

        _captionName.text = line.Name;
        bool hasDetail = !string.IsNullOrEmpty(line.DecomposeLine);
        _captionDetail.gameObject.SetActive(hasDetail);
        _captionDetail.text = line.DecomposeLine;

        int icons = hasDetail && line.DecomposeIcons != null ? Mathf.Min(line.DecomposeIcons.Count, MaxCaptionIcons) : 0;
        _captionIconRow.gameObject.SetActive(icons > 0);
        for (int i = 0; i < _captionIcons.Count; i++)
        {
            bool on = i < icons;
            _captionIcons[i].gameObject.SetActive(on);
            if (on) _captionIcons[i].sprite = line.DecomposeIcons[i];
        }

        string note = !line.Selectable ? LockedText : line.Count <= 0 ? NoSeedlingsText : string.Empty;
        _captionNote.gameObject.SetActive(note.Length > 0);
        _captionNote.text = note;
        _captionNote.color = !line.Selectable ? _theme.inactive : _theme.tradeShortageColor;
    }

    public void HideCaption()
    {
        if (_caption != null) _caption.gameObject.SetActive(false);
    }

    private bool ToCanvas(Vector2 screenPoint, out Vector2 local) =>
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_rootRect, screenPoint, null, out local);

    private void ShowLine(Tile tile, CoralRingSlotLine line)
    {
        Sprite icon = line.Icon != null ? line.Icon : _theme.iconCoral;
        tile.Icon.sprite = icon;
        tile.Icon.enabled = icon != null;
        tile.Icon.color = !line.Selectable ? _theme.silhouetteTint : line.Count > 0 ? Color.white : _theme.seedlingEmptyTint;

        tile.Lock.gameObject.SetActive(!line.Selectable);
        tile.Badge.SetActive(line.Selectable);
        if (line.Selectable)
        {
            tile.BadgeLabel.text = line.Count > MaxBadgeCount ? MaxBadgeCount + "+" : line.Count.ToString();
            tile.BadgeLabel.color = line.Count > 0 ? _theme.badgeTextColor : _theme.tradeShortageColor;
        }
    }

    // ── Construction ──────────────────────────────────────────────────────────

    private void Build()
    {
        _built = true;
        _theme = InventoryTheme.OrDefault(_theme);

        var rootObject = new GameObject("CoralRingHud", typeof(RectTransform));
        rootObject.transform.SetParent(transform, false);
        _canvas = rootObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = SortingOrder;
        var scaler = rootObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        _rootGroup = rootObject.AddComponent<CanvasGroup>();
        _rootGroup.blocksRaycasts = false;
        _rootGroup.interactable = false;
        _rootGroup.alpha = 0f;
        _canvas.enabled = false;
        _rootRect = (RectTransform)rootObject.transform;

        _tileParent = NewRect("Tiles", _rootRect);
        Stretch(_tileParent);
        BuildCaption();
    }

    private Tile CreateTile(int index)
    {
        var tile = new Tile();
        tile.Root = NewRect($"Tile_{index}", _tileParent);
        tile.Root.anchorMin = tile.Root.anchorMax = tile.Root.pivot = new Vector2(0.5f, 0.5f);
        tile.Root.sizeDelta = new Vector2(_tileSize, _tileSize);
        AddImage(tile.Root.gameObject, _theme.slotBackgroundSprite, _theme.slotBackground);
        tile.Group = tile.Root.gameObject.AddComponent<CanvasGroup>();
        tile.Group.blocksRaycasts = false;

        RectTransform iconRect = NewRect("Icon", tile.Root);
        Stretch(iconRect, _theme.slotIconPadding);
        tile.Icon = AddImage(iconRect.gameObject, null, Color.white);
        tile.Icon.preserveAspect = true;

        RectTransform frameRect = NewRect("Frame", tile.Root);
        Stretch(frameRect);
        tile.Frame = AddImage(frameRect.gameObject, _theme.slotFrame, _theme.slotFrameColor);

        RectTransform lockRect = NewRect("Lock", tile.Root);
        lockRect.anchorMin = lockRect.anchorMax = lockRect.pivot = Vector2.one;
        lockRect.anchoredPosition = new Vector2(-4f, -4f);
        lockRect.sizeDelta = new Vector2(LockSize, LockSize);
        tile.Lock = AddImage(lockRect.gameObject, _theme.iconUnlock, _theme.inactive);
        tile.Lock.preserveAspect = true;

        RectTransform badge = NewRect("Badge", tile.Root);
        badge.anchorMin = badge.anchorMax = badge.pivot = Vector2.zero;
        badge.anchoredPosition = new Vector2(4f, 4f);
        AddImage(badge.gameObject, _theme.badge, _theme.badgeColor);
        var layout = badge.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(7, 7, 1, 1);
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        var size = badge.gameObject.AddComponent<LayoutElement>();
        size.minWidth = size.minHeight = _theme.badgeHeight;
        var fit = badge.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        tile.Badge = badge.gameObject;

        var label = NewRect("Count", badge).gameObject.AddComponent<TextMeshProUGUI>();
        ThemeText.Apply(label, TextTier.Body, _theme.badgeFontSize, _theme.badgeTextColor, FontStyles.Bold, 0f, _theme);
        label.alignment = TextAlignmentOptions.Center;
        label.enableWordWrapping = false;
        label.raycastTarget = false;
        tile.BadgeLabel = label;

        return tile;
    }

    private void BuildCaption()
    {
        _caption = NewRect("Caption", _rootRect);
        _caption.anchorMin = _caption.anchorMax = _caption.pivot = new Vector2(0.5f, 1f);
        _caption.sizeDelta = Vector2.zero;
        var layout = _caption.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        layout.spacing = 3f;
        var fit = _caption.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        _captionName = NewText("Name", TextTier.Heading, 22f, _theme.text);
        _captionDetail = NewText("Detail", TextTier.Caption, 16f, _theme.textMuted);

        _captionIconRow = NewRect("Icons", _caption);
        var row = _captionIconRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.childAlignment = TextAnchor.MiddleCenter;
        row.childControlWidth = row.childControlHeight = false;
        row.childForceExpandWidth = row.childForceExpandHeight = false;
        row.spacing = 4f;
        var rowFit = _captionIconRow.gameObject.AddComponent<ContentSizeFitter>();
        rowFit.horizontalFit = rowFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        for (int i = 0; i < MaxCaptionIcons; i++)
        {
            RectTransform iconRect = NewRect($"Icon_{i}", _captionIconRow);
            iconRect.sizeDelta = new Vector2(CaptionIconSize, CaptionIconSize);
            Image image = AddImage(iconRect.gameObject, null, Color.white);
            image.preserveAspect = true;
            _captionIcons.Add(image);
        }

        _captionNote = NewText("Note", TextTier.Caption, 16f, _theme.tradeShortageColor);
        _caption.gameObject.SetActive(false);
    }

    private TMP_Text NewText(string name, TextTier tier, float size, Color color)
    {
        var text = NewRect(name, _caption).gameObject.AddComponent<TextMeshProUGUI>();
        ThemeText.Apply(text, tier, size, color, FontStyles.Normal, 0f, _theme);
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = false;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void Stretch(RectTransform rect, float inset = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    private static Image AddImage(GameObject go, Sprite sprite, Color color)
    {
        var image = go.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        if (sprite != null && sprite.border != Vector4.zero) image.type = Image.Type.Sliced;
        return image;
    }
}
