using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Passive view of the collection tab: category bar, title + summary, a pooled grid of slots and one tooltip.
// CollectionPresenter decides what is shown; this class only lays it out.
public class CollectionPanel : MonoBehaviour, ICollectionView
{
    [Serializable]
    public class CategoryButton
    {
        public CollectionCategory category;
        public Button button;
        public Image background;
        public Image ring;
        public Image icon;
    }

    [SerializeField] private CategoryButton[] _categoryButtons;
    [SerializeField] private TMP_Text _titleLabel;
    [SerializeField] private TMP_Text _discoveredLabel;
    [SerializeField] private TMP_Text _collectedLabel;
    [SerializeField] private TMP_Text _slotCountLabel;
    [SerializeField] private ScrollRect _scroll;
    [SerializeField] private GridLayoutGroup _grid;

    [SerializeField] private RectTransform _tooltip;
    [SerializeField] private TMP_Text _tooltipTitle;
    [SerializeField] private TMP_Text _tooltipDetail;
    [SerializeField] private float _tooltipGap = 6f;

    [SerializeField] private Sprite _fallbackIcon;
    [SerializeField] private TMP_FontAsset _font;
    [SerializeField] private InventoryTheme _theme;

    public event Action<CollectionCategory> OnCategorySelected;

    private readonly List<CollectionSlotView> _pool = new List<CollectionSlotView>();
    private CollectionSlotView _hoveredSlot;
    private bool _initialized;

    private InventoryTheme Theme => InventoryTheme.OrDefault(_theme);

    private void Awake() => EnsureInitialized();

    private void OnDisable() => HideTooltip();

    // The page starts inactive, so the presenter may call in before Awake has run.
    private void EnsureInitialized()
    {
        if (_initialized) return;
        _initialized = true;

        if (_categoryButtons != null)
            foreach (CategoryButton entry in _categoryButtons)
            {
                if (entry.button == null) continue;
                CollectionCategory target = entry.category;
                entry.button.onClick.AddListener(() => OnCategorySelected?.Invoke(target));
            }

        if (_grid != null)
        {
            InventoryTheme theme = Theme;
            _grid.cellSize = new Vector2(theme.slotSize, theme.slotSize);
            _grid.spacing = new Vector2(theme.slotSpacing, theme.slotSpacing);
            _grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            _grid.constraintCount = Mathf.Max(1, theme.slotColumns);
        }

        HideTooltip();
    }

    // ── ICollectionView ───────────────────────────────────────────────────────

    public void SetCategory(CollectionCategory category)
    {
        EnsureInitialized();
        InventoryTheme theme = Theme;

        if (_titleLabel != null) _titleLabel.text = CollectionCategoryLabels.Name(category).ToUpperInvariant();
        if (_categoryButtons != null)
            foreach (CategoryButton entry in _categoryButtons)
            {
                bool selected = entry.category == category;
                if (entry.background != null) entry.background.color = selected ? theme.categoryActive : theme.categoryIdle;
                if (entry.ring != null) entry.ring.color = selected ? theme.slotFrameHover : theme.slotFrameColor;
                if (entry.icon != null) entry.icon.color = selected ? theme.accent : theme.inactive;
            }

        if (_scroll != null) _scroll.verticalNormalizedPosition = 1f;
    }

    public void SetSummary(int discoveredKinds, int totalKinds, int collectedCount)
    {
        if (_discoveredLabel != null) _discoveredLabel.text = $"{discoveredKinds} / {totalKinds}";
        if (_collectedLabel != null) _collectedLabel.text = collectedCount.ToString();
    }

    public void SetSlots(IReadOnlyList<CollectionSlot> slots)
    {
        EnsureInitialized();
        if (_grid == null) return;

        while (_pool.Count < slots.Count) _pool.Add(CreateSlot(_pool.Count));

        for (int i = 0; i < _pool.Count; i++)
        {
            bool used = i < slots.Count;
            if (used) _pool[i].Show(slots[i]);
            _pool[i].gameObject.SetActive(used);
        }

        if (_slotCountLabel != null) _slotCountLabel.text = slots.Count.ToString();
    }

    // ── Tooltip ───────────────────────────────────────────────────────────────

    private void HandleHoverStarted(CollectionSlotView slot)
    {
        _hoveredSlot = slot;
        ShowTooltip(slot);
    }

    private void HandleHoverEnded(CollectionSlotView slot)
    {
        if (slot != _hoveredSlot) return;
        _hoveredSlot = null;
        HideTooltip();
    }

    private void ShowTooltip(CollectionSlotView slot)
    {
        if (_tooltip == null) return;

        CollectionSlot data = slot.Data;
        if (_tooltipTitle != null) _tooltipTitle.text = data.TooltipTitle;
        if (_tooltipDetail != null)
        {
            // The planning note ("zersetzt: …") is shown even before the first coral of the type is planted.
            bool hasNote = !string.IsNullOrEmpty(data.Note);
            _tooltipDetail.gameObject.SetActive(data.Discovered || hasNote);
            string detail = data.Discovered && data.Count > 0
                ? $"{data.Count}× {CollectionCategoryLabels.CountCaption(data.Category)} · {CollectionCategoryLabels.Name(data.Category)}"
                : string.Empty;
            if (hasNote) detail = string.IsNullOrEmpty(detail) ? data.Note : detail + "\n" + data.Note;
            _tooltipDetail.text = detail;
        }

        _tooltip.gameObject.SetActive(true);
        _tooltip.SetAsLastSibling();
        LayoutRebuilder.ForceRebuildLayoutImmediate(_tooltip);
        PlaceTooltip(slot.Rect);
    }

    // Above the slot, kept inside the page; below the slot when there is no room above.
    private void PlaceTooltip(RectTransform slot)
    {
        var area = (RectTransform)_tooltip.parent;
        Rect slotRect = slot.rect;
        Vector2 top = area.InverseTransformPoint(slot.TransformPoint(new Vector3(slotRect.center.x, slotRect.yMax, 0f)));
        Vector2 bottom = area.InverseTransformPoint(slot.TransformPoint(new Vector3(slotRect.center.x, slotRect.yMin, 0f)));

        Rect bounds = area.rect;
        Vector2 size = _tooltip.rect.size;
        Vector2 pivot = _tooltip.pivot;

        float x = Mathf.Clamp(top.x, bounds.xMin + size.x * pivot.x, bounds.xMax - size.x * (1f - pivot.x));
        float y = top.y + _tooltipGap + size.y * pivot.y;
        if (y + size.y * (1f - pivot.y) > bounds.yMax)
            y = bottom.y - _tooltipGap - size.y * (1f - pivot.y);

        _tooltip.localPosition = new Vector3(x, y, 0f);
    }

    private void HideTooltip()
    {
        if (_tooltip != null) _tooltip.gameObject.SetActive(false);
    }

    // ── Slot construction ─────────────────────────────────────────────────────

    // Background (raycast target for hover) · icon · frame · count badge bottom left.
    private CollectionSlotView CreateSlot(int index)
    {
        InventoryTheme theme = Theme;

        RectTransform root = CreateRect($"Slot_{index}", _grid.transform);
        Image background = AddImage(root.gameObject, theme.slotBackgroundSprite, theme.slotBackground);
        background.raycastTarget = true;

        RectTransform iconRect = CreateRect("Icon", root);
        Stretch(iconRect, theme.slotIconPadding);
        Image icon = AddImage(iconRect.gameObject, null, Color.white);
        icon.preserveAspect = true;

        RectTransform frameRect = CreateRect("Frame", root);
        Stretch(frameRect, 0f);
        Image frame = AddImage(frameRect.gameObject, theme.slotFrame, theme.slotFrameColor);

        RectTransform badge = CreateRect("Badge", root);
        badge.anchorMin = badge.anchorMax = badge.pivot = Vector2.zero;
        badge.anchoredPosition = new Vector2(4f, 4f);
        AddImage(badge.gameObject, theme.badge, theme.badgeColor);
        var badgeLayout = badge.gameObject.AddComponent<HorizontalLayoutGroup>();
        badgeLayout.padding = new RectOffset(7, 7, 1, 1);
        badgeLayout.childAlignment = TextAnchor.MiddleCenter;
        badgeLayout.childControlWidth = badgeLayout.childControlHeight = true;
        badgeLayout.childForceExpandWidth = badgeLayout.childForceExpandHeight = false;
        var badgeSize = badge.gameObject.AddComponent<LayoutElement>();
        badgeSize.minWidth = badgeSize.minHeight = theme.badgeHeight;
        var badgeFit = badge.gameObject.AddComponent<ContentSizeFitter>();
        badgeFit.horizontalFit = badgeFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var badgeLabel = CreateRect("Count", badge).gameObject.AddComponent<TextMeshProUGUI>();
        if (_font != null) badgeLabel.font = _font;
        ThemeText.Apply(badgeLabel, TextTier.Body, theme.badgeFontSize, theme.badgeTextColor, FontStyles.Bold, 0f, theme);
        badgeLabel.alignment = TextAlignmentOptions.Center;
        badgeLabel.enableWordWrapping = false;
        badgeLabel.raycastTarget = false;

        var slot = root.gameObject.AddComponent<CollectionSlotView>();
        slot.Initialize(frame, icon, badge.gameObject, badgeLabel, theme, _fallbackIcon);
        slot.OnHoverStarted += HandleHoverStarted;
        slot.OnHoverEnded += HandleHoverEnded;
        return slot;
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        var rectObject = new GameObject(name, typeof(RectTransform));
        rectObject.transform.SetParent(parent, false);
        return (RectTransform)rectObject.transform;
    }

    private static void Stretch(RectTransform rect, float inset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    private static Image AddImage(GameObject target, Sprite sprite, Color color)
    {
        var image = target.AddComponent<Image>();
        image.sprite = sprite;
        image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }
}
