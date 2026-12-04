using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Passive view of the decor build mode. Added at runtime to "DecorSystem" (no setup menu), so it builds its own
// overlay canvas in Awake: plaque top left (◇ DEKO-BAU + sub-mode), item strip bottom left (category sign, pooled
// slots that scroll with the selection, category tabs above them), status line and a full-width bottom bar (piece
// name + key hints in columns). Nothing here reads input: in the picking state (SetPicking) the strip is highlighted
// and its uGUI pointer events (GraphicRaycaster, MenuPointerTarget) are raised as OnItemClicked / OnItemHovered /
// OnCategoryClicked; only the wheel over the strip and the "more" arrows scroll the slots here (presentation only).
public class DecorBuildHudView : MonoBehaviour, IDecorBuildHudView
{
    // Just above the HUD canvas (100) so the bottom bar covers the HUD's bottom-left panels while building; below the
    // pause menu (500). The crosshair on the HUD canvas stays visible because nothing here covers the screen centre.
    private const int SortingOrder = 101;
    private const float Gap = 12f;
    private const int MaxBadgeCount = 999;
    private const string EmptyItemsText = "Keine Deko-Korallen - crafte sie an einem Riff";

    [SerializeField] private InventoryTheme _theme;

    private sealed class Slot
    {
        public int index;
        public RectTransform root;
        public Image icon;
        public Image frame;
        public GameObject badge;
        public TMP_Text badgeLabel;
        public int shownCount = int.MinValue;
    }

    private sealed class Tab
    {
        public RectTransform root;
        public Image background;
        public Outline outline;
        public TMP_Text label;
    }

    private sealed class HintKey
    {
        public string keys;
        public string label;
    }

    private readonly List<Slot> _slots = new List<Slot>();
    private readonly List<DecorBuildItemLine> _items = new List<DecorBuildItemLine>();
    private readonly List<HintKey> _hints = new List<HintKey>();
    private readonly List<Tab> _tabs = new List<Tab>();
    private readonly List<DecorBuildCategoryLine> _tabLines = new List<DecorBuildCategoryLine>();

    public event Action<int> OnItemClicked;
    public event Action<int> OnItemHovered;
    public event Action<int> OnCategoryClicked;

    private bool _built;
    private Canvas _canvas;
    private CanvasGroup _group;
    private RectTransform _bar;
    private RectTransform _nameRow;
    private RectTransform _hintArea;
    private RectTransform _strip;
    private CanvasGroup _stripGroup;
    private RectTransform _viewport;
    private RectTransform _tabRow;
    private GameObject _pickFrame;
    private GameObject _moreBefore;
    private GameObject _moreAfter;
    private GameObject _categoryUp;
    private GameObject _categoryDown;
    private TMP_Text _modeLabel;
    private TMP_Text _categoryLabel;
    private TMP_Text _categoryIndex;
    private TMP_Text _emptyLabel;
    private TMP_Text _nameLabel;
    private TMP_Text _detailLabel;
    private TMP_Text _statusLabel;
    private TMP_Text _habitatLabel;

    private float _alpha;
    private float _targetAlpha;
    private float _statusAlpha;
    private float _statusTimer;
    private Color _statusColor;
    private int _selectedItem = -1;
    private int _firstSlot;
    private float _viewportWidth = -1f;
    private bool _itemsDirty;
    private bool _followSelection = true;
    private int _slotCapacity;
    private bool _picking;
    private int _categoryCount;
    private int _categorySelected = -1;
    private int _tabSelected = -1;

    private InventoryTheme Theme => InventoryTheme.OrDefault(_theme);

    private void Awake() => Build();

    private void OnDestroy()
    {
        if (_canvas != null) Destroy(_canvas.gameObject);
    }

    // ── IDecorBuildHudView ───────────────────────────────────────────────────

    public void SetVisible(bool visible)
    {
        Build();
        _targetAlpha = visible ? 1f : 0f;
        if (!visible) return;
        _canvas.enabled = true;
        _followSelection = true;
        _itemsDirty = true;
    }

    public void SetMode(DecorBuildSubMode mode)
    {
        Build();
        _modeLabel.text = mode == DecorBuildSubMode.Edit ? "Bearbeiten" : "Platzieren";
        _stripGroup.alpha = mode == DecorBuildSubMode.Edit ? Theme.decorBuildEditStripAlpha : 1f;
    }

    public void SetCategories(IReadOnlyList<string> names, int selectedIndex)
    {
        Build();
        int count = names?.Count ?? 0;
        bool valid = selectedIndex >= 0 && selectedIndex < count;
        string name = valid && !string.IsNullOrEmpty(names[selectedIndex]) ? names[selectedIndex] : "Sonstiges";
        _categoryLabel.text = count == 0 ? "Keine Kategorie" : $"Kategorie: {name}";
        _categoryIndex.text = count > 1 && valid ? $"{selectedIndex + 1} / {count}" : string.Empty;
        _categoryCount = count;
        _categorySelected = valid ? selectedIndex : -1;
        SetActive(_categoryUp, count > 1);
        SetActive(_categoryDown, count > 1);
    }

    public void SetItems(IReadOnlyList<DecorBuildItemLine> items, int selectedIndex)
    {
        Build();
        int count = items?.Count ?? 0;
        // Another selection or category brings the selected slot back into view; a stock update keeps the scroll.
        if (selectedIndex != _selectedItem || count != _items.Count || (count > 0 && items[0].Id != _items[0].Id))
            _followSelection = true;
        _items.Clear();
        for (int i = 0; i < count; i++) _items.Add(items[i]);
        _selectedItem = selectedIndex;
        _itemsDirty = true;
        LayoutSlots();
    }

    public void SetSelection(string title, string detail)
    {
        Build();
        _nameLabel.text = title ?? string.Empty;
        _detailLabel.text = detail ?? string.Empty;
    }

    public void SetKeyHints(IReadOnlyList<DecorKeyHint> hints)
    {
        Build();
        if (SameHints(hints)) return;
        _hints.Clear();
        if (hints != null)
            foreach (DecorKeyHint hint in hints) _hints.Add(new HintKey { keys = hint.Keys, label = hint.Label });
        RebuildHints();
    }

    public void SetStatus(string text, bool warning)
    {
        Build();
        if (string.IsNullOrEmpty(text))
        {
            _statusTimer = 0f;
            return;
        }
        InventoryTheme theme = Theme;
        _statusLabel.text = text;
        _statusColor = warning ? theme.tradeShortageColor : theme.text;
        _statusTimer = Mathf.Max(0.1f, theme.decorBuildStatusSeconds);
    }

    public void SetCategoryTabs(IReadOnlyList<DecorBuildCategoryLine> categories, int selectedIndex)
    {
        Build();
        _tabLines.Clear();
        if (categories != null)
            for (int i = 0; i < categories.Count; i++) _tabLines.Add(categories[i]);
        _tabSelected = selectedIndex;
        InventoryTheme theme = Theme;
        while (_tabs.Count < _tabLines.Count) _tabs.Add(CreateTab(_tabs.Count, theme));
        for (int i = 0; i < _tabs.Count; i++)
        {
            bool shown = i < _tabLines.Count;
            SetActive(_tabs[i].root.gameObject, shown);
            if (shown) ShowTab(_tabs[i], _tabLines[i], i == _tabSelected, theme);
        }
        // Tabs only help with more than one category; the sign says the rest.
        SetActive(_tabRow.gameObject, _tabLines.Count > 1);
    }

    public void SetPicking(bool picking)
    {
        Build();
        _picking = picking;
        _group.blocksRaycasts = picking;
        _group.interactable = picking;
        _stripGroup.blocksRaycasts = picking;
        _stripGroup.interactable = picking;
        SetActive(_pickFrame, picking);
        if (picking) return;
        OnItemHovered?.Invoke(-1);
        // Scrolled away while picking: the selected slot comes back into view.
        _followSelection = true;
        _itemsDirty = true;
    }

    public void SetHabitatHint(string text, bool fulfilled)
    {
        Build();
        bool show = !string.IsNullOrEmpty(text);
        SetActive(_habitatLabel.gameObject, show);
        if (!show) return;
        InventoryTheme theme = Theme;
        _habitatLabel.text = text;
        _habitatLabel.color = fulfilled ? theme.accent : theme.text;
    }

    // ── Per frame (fades only, unscaled) ─────────────────────────────────────

    private void Update()
    {
        if (!_built) return;
        InventoryTheme theme = Theme;
        float step = Time.unscaledDeltaTime / Mathf.Max(0.01f, theme.decorBuildFadeSeconds);

        if (!Mathf.Approximately(_alpha, _targetAlpha))
        {
            _alpha = Mathf.MoveTowards(_alpha, _targetAlpha, step);
            _group.alpha = _alpha;
            if (_alpha <= 0f) _canvas.enabled = false;
        }

        if (_statusTimer > 0f) _statusTimer -= Time.unscaledDeltaTime;
        float statusTarget = _statusTimer > 0f ? 1f : 0f;
        if (!Mathf.Approximately(_statusAlpha, statusTarget) || _statusLabel.color.a != _statusColor.a * _statusAlpha)
        {
            _statusAlpha = Mathf.MoveTowards(_statusAlpha, statusTarget, step);
            _statusLabel.color = new Color(_statusColor.r, _statusColor.g, _statusColor.b, _statusColor.a * _statusAlpha);
            SetActive(_statusLabel.gameObject, _statusAlpha > 0f);
        }
    }

    private void LateUpdate()
    {
        if (!_built || !_canvas.enabled) return;
        if (_itemsDirty || !Mathf.Approximately(_viewport.rect.width, _viewportWidth)) LayoutSlots();
    }

    // ── Item strip ───────────────────────────────────────────────────────────

    private void LayoutSlots()
    {
        InventoryTheme theme = Theme;
        _viewportWidth = _viewport.rect.width;
        if (_viewportWidth <= 0f) return; // not laid out yet; LateUpdate retries
        _itemsDirty = false;

        float size = theme.decorBuildSlotSize;
        float spacing = theme.decorBuildSlotSpacing;
        int capacity = SlotStripWindow.Capacity(_viewportWidth, size, spacing);
        _slotCapacity = capacity;
        SlotStripWindow window = _followSelection
            ? SlotStripWindow.Follow(_items.Count, capacity, _selectedItem, _firstSlot)
            : SlotStripWindow.Scroll(_items.Count, capacity, _firstSlot, 0);
        _followSelection = false;
        _firstSlot = window.First;

        while (_slots.Count < window.Count) _slots.Add(CreateSlot(_slots.Count, theme));
        Slot selectedSlot = null;
        for (int k = 0; k < _slots.Count; k++)
        {
            Slot slot = _slots[k];
            bool shown = k < window.Count;
            SetActive(slot.root.gameObject, shown);
            if (!shown) continue;

            int index = window.First + k;
            slot.index = index;
            bool selected = index == _selectedItem;
            ShowSlot(slot, _items[index], selected, theme);
            slot.root.anchoredPosition = new Vector2(k * (size + spacing) + size * 0.5f, 0f);
            if (selected) selectedSlot = slot;
        }
        if (selectedSlot != null) selectedSlot.root.SetAsLastSibling();

        SetActive(_moreBefore, window.HasMoreBefore);
        SetActive(_moreAfter, window.HasMoreAfter);
        SetActive(_emptyLabel.gameObject, _items.Count == 0);
    }

    private void ShowSlot(Slot slot, DecorBuildItemLine item, bool selected, InventoryTheme theme)
    {
        Sprite sprite = item.Icon != null ? item.Icon : theme.iconReef;
        if (slot.icon.sprite != sprite) slot.icon.sprite = sprite;
        slot.icon.enabled = sprite != null;
        slot.icon.color = item.Available ? Color.white : theme.decorBuildUnavailableTint;

        slot.frame.color = selected ? theme.decorBuildSelectedColor : theme.slotFrameColor;
        float scale = selected ? theme.decorBuildSelectedScale : 1f;
        slot.root.localScale = new Vector3(scale, scale, 1f);

        SetActive(slot.badge, item.Available);
        if (item.Available && slot.shownCount != item.Count)
        {
            slot.shownCount = item.Count;
            slot.badgeLabel.text = item.Count > MaxBadgeCount ? $"×{MaxBadgeCount}+" : $"×{item.Count}";
        }
    }

    // Wheel over the strip / the "more" arrows while picking: moves only the visible window.
    private void ScrollSlots(int delta)
    {
        if (!_picking || delta == 0) return;
        SlotStripWindow window = SlotStripWindow.Scroll(_items.Count, _slotCapacity, _firstSlot, delta);
        if (window.First == _firstSlot) return;
        _firstSlot = window.First;
        _followSelection = false;
        LayoutSlots();
    }

    private void ScrollByWheel(float wheel)
    {
        if (wheel > 0.01f) ScrollSlots(-1);
        else if (wheel < -0.01f) ScrollSlots(1);
    }

    private int PageSize => Mathf.Max(1, _slotCapacity - 1);

    private void ClickSlot(Slot slot)
    {
        if (_picking && slot.index >= 0 && slot.index < _items.Count) OnItemClicked?.Invoke(slot.index);
    }

    private void HoverSlot(Slot slot, bool inside)
    {
        if (!_picking) return;
        OnItemHovered?.Invoke(inside && slot.index >= 0 && slot.index < _items.Count ? slot.index : -1);
    }

    private void StepCategory(int step)
    {
        if (!_picking || _categoryCount <= 1) return;
        int current = Mathf.Max(0, _categorySelected);
        OnCategoryClicked?.Invoke(((current + step) % _categoryCount + _categoryCount) % _categoryCount);
    }

    private void ShowTab(Tab tab, DecorBuildCategoryLine line, bool selected, InventoryTheme theme)
    {
        string name = string.IsNullOrEmpty(line.Name) ? DecorCoralCatalog.OtherCategory : line.Name;
        tab.label.text = $"{name} ({line.Available})";
        tab.label.color = selected ? theme.decorBuildSelectedColor : line.Available > 0 ? theme.text : theme.textMuted;
        tab.outline.effectColor = selected ? theme.decorBuildSelectedColor : theme.slotFrameColor;
        tab.background.color = theme.decorBuildPlaqueColor;
    }

    // ── Key hints ────────────────────────────────────────────────────────────

    private bool SameHints(IReadOnlyList<DecorKeyHint> hints)
    {
        int count = hints?.Count ?? 0;
        if (count != _hints.Count) return false;
        for (int i = 0; i < count; i++)
            if (hints[i].Keys != _hints[i].keys || hints[i].Label != _hints[i].label) return false;
        return true;
    }

    private void RebuildHints()
    {
        InventoryTheme theme = Theme;
        for (int i = _hintArea.childCount - 1; i >= 0; i--)
        {
            GameObject child = _hintArea.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }

        int columns = Mathf.Max(1, theme.decorBuildHintColumns);
        int rows = Mathf.Max(1, Mathf.CeilToInt(_hints.Count / (float)columns));
        float rowHeight = theme.decorBuildHintRowHeight;
        // Column-major: the hints read down each column in the order given.
        for (int i = 0; i < _hints.Count; i++)
        {
            int column = i / rows;
            int row = i % rows;
            RectTransform cell = CreateRect($"Hint_{i}", _hintArea);
            cell.anchorMin = new Vector2(column / (float)columns, 1f);
            cell.anchorMax = new Vector2((column + 1) / (float)columns, 1f);
            cell.pivot = new Vector2(0f, 1f);
            cell.offsetMin = new Vector2(0f, -(row + 1) * rowHeight);
            cell.offsetMax = new Vector2(-Gap, -row * rowHeight);
            BuildHint(cell, _hints[i], theme);
        }

        ApplyBarLayout(rows);
    }

    private void BuildHint(RectTransform cell, HintKey hint, InventoryTheme theme)
    {
        HorizontalLayoutGroup layout = AddRow(cell.gameObject, 4f, TextAnchor.MiddleLeft);
        layout.childForceExpandWidth = false;

        foreach (string cap in KeyCapText.Split(hint.keys)) BuildKeyCap(cell, cap, theme);

        TMP_Text label = AddText(cell, "Label", hint.label ?? string.Empty, TextTier.Caption, theme.decorBuildHintFontSize,
                                 theme.text, FontStyles.Normal, theme);
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.margin = new Vector4(4f, 0f, 0f, 0f);
        label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
    }

    private void BuildKeyCap(RectTransform parent, string cap, InventoryTheme theme)
    {
        RectTransform rect = CreateRect($"Key_{cap}", parent);
        bool sprite = theme.keyCapSprite != null;
        AddImage(rect.gameObject, sprite ? theme.keyCapSprite : theme.card9, sprite ? Color.white : theme.keyCap);
        HorizontalLayoutGroup layout = AddRow(rect.gameObject, 0f, TextAnchor.MiddleCenter);
        layout.padding = new RectOffset(7, 7, 0, 0);
        layout.childForceExpandWidth = false;
        var size = rect.gameObject.AddComponent<LayoutElement>();
        size.minWidth = size.minHeight = size.preferredHeight = theme.decorBuildKeyHeight;

        if (KeyCapText.TryGetArrowAngle(cap, out float angle))
        {
            if (theme.compassTriangle != null)
            {
                RectTransform glyph = CreateRect("Arrow", rect);
                AddImage(glyph.gameObject, theme.compassTriangle, theme.text);
                var glyphSize = glyph.gameObject.AddComponent<LayoutElement>();
                glyphSize.preferredWidth = glyphSize.preferredHeight = theme.decorBuildKeyFontSize * 0.8f;
                glyph.localEulerAngles = new Vector3(0f, 0f, angle);
                return;
            }
            cap = KeyCapText.AsciiArrow(angle);
        }

        TMP_Text text = AddText(rect, "Key", cap, TextTier.Body, theme.decorBuildKeyFontSize, theme.text, FontStyles.Bold, theme);
        text.alignment = TextAlignmentOptions.Center;
    }

    // The bar grows with the number of hint rows; strip and status sit on top of it.
    private void ApplyBarLayout(int hintRows)
    {
        InventoryTheme theme = Theme;
        float nameHeight = theme.decorBuildNameFontSize * 1.35f;
        float hintsHeight = hintRows * theme.decorBuildHintRowHeight;
        float barHeight = theme.decorBuildBarPadding * 2f + nameHeight + 6f + hintsHeight;
        _bar.sizeDelta = new Vector2(0f, barHeight);

        _nameRow.offsetMin = new Vector2(theme.decorBuildMargin, -theme.decorBuildBarPadding - nameHeight);
        _nameRow.offsetMax = new Vector2(-theme.decorBuildMargin, -theme.decorBuildBarPadding);
        float hintsTop = theme.decorBuildBarPadding + nameHeight + 6f;
        _hintArea.offsetMin = new Vector2(theme.decorBuildMargin, -hintsTop - hintsHeight);
        _hintArea.offsetMax = new Vector2(-theme.decorBuildMargin, -hintsTop);

        float stripHeight = StripHeight(theme);
        float stripBottom = barHeight + Gap;
        _strip.offsetMin = new Vector2(theme.decorBuildMargin, stripBottom);
        _strip.offsetMax = new Vector2(0f, stripBottom + stripHeight);

        float statusBottom = stripBottom + stripHeight + TabRowHeight(theme) + Gap;
        _statusLabel.rectTransform.anchoredPosition = new Vector2(0f, statusBottom);
        // The habitat line stays above the (fading) status line, so both can show at once.
        _habitatLabel.rectTransform.anchoredPosition =
            new Vector2(0f, statusBottom + theme.decorBuildStatusFontSize * 1.6f + 4f);
    }

    private static float StripHeight(InventoryTheme theme) => theme.decorBuildSlotSize * theme.decorBuildSelectedScale + 8f;

    private static float TabRowHeight(InventoryTheme theme) => theme.decorBuildKeyHeight + 6f;

    // ── Building ─────────────────────────────────────────────────────────────

    private void Build()
    {
        if (_built) return;
        _built = true;
        InventoryTheme theme = Theme;

        var rootObject = new GameObject("DecorBuildHud", typeof(RectTransform));
        rootObject.transform.SetParent(transform, false);
        _canvas = rootObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = SortingOrder;
        var scaler = rootObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        // Height-matched: bar and slots keep their size on 21:9, the extra width goes to more slots and wider columns.
        scaler.matchWidthOrHeight = 1f;
        // Clicks reach the strip only in the picking state (the root group blocks raycasts otherwise).
        rootObject.AddComponent<GraphicRaycaster>();
        _group = rootObject.AddComponent<CanvasGroup>();
        _group.blocksRaycasts = false;
        _group.interactable = false;
        _group.alpha = 0f;
        _canvas.enabled = false;
        var root = (RectTransform)rootObject.transform;

        BuildHeader(root, theme);
        BuildBar(root, theme);
        BuildStrip(root, theme);
        BuildStatus(root, theme);
        BuildHabitatHint(root, theme);

        SetMode(DecorBuildSubMode.Place);
        SetPicking(false);
        SetCategories(null, -1);
        SetCategoryTabs(null, -1);
        SetSelection(string.Empty, string.Empty);
        RebuildHints();
        LayoutSlots();
    }

    private void BuildHeader(RectTransform root, InventoryTheme theme)
    {
        RectTransform plaque = CreateRect("Plaque", root);
        plaque.anchorMin = plaque.anchorMax = plaque.pivot = new Vector2(0f, 1f);
        plaque.anchoredPosition = new Vector2(theme.decorBuildMargin, -theme.decorBuildMargin);
        AddImage(plaque.gameObject, theme.card9, theme.decorBuildPlaqueColor);
        var layout = plaque.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(18, 22, 10, 12);
        layout.spacing = 2f;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        FitToContent(plaque.gameObject);

        RectTransform titleRow = CreateRect("TitleRow", plaque);
        AddRow(titleRow.gameObject, 10f, TextAnchor.MiddleLeft).childForceExpandWidth = false;
        if (theme.diamondOrnament != null)
        {
            RectTransform diamond = CreateRect("Diamond", titleRow);
            AddImage(diamond.gameObject, theme.diamondOrnament, theme.decorBuildSelectedColor);
            var diamondSize = diamond.gameObject.AddComponent<LayoutElement>();
            diamondSize.preferredWidth = diamondSize.preferredHeight = theme.decorBuildTitleFontSize * 0.55f;
        }
        TMP_Text title = AddText(titleRow, "Title", "DEKO-BAU", TextTier.Title, theme.decorBuildTitleFontSize,
                                 theme.decorBuildSelectedColor, FontStyles.Bold, theme);
        ThemeText.Shadow(title, theme.dialogShadowColor);

        _modeLabel = AddText(plaque, "Mode", string.Empty, TextTier.Caption, theme.decorBuildModeFontSize,
                             theme.decorBuildModeColor, FontStyles.Italic, theme);
        _modeLabel.alignment = TextAlignmentOptions.MidlineLeft;
    }

    private void BuildBar(RectTransform root, InventoryTheme theme)
    {
        _bar = CreateRect("Bar", root);
        _bar.anchorMin = new Vector2(0f, 0f);
        _bar.anchorMax = new Vector2(1f, 0f);
        _bar.pivot = new Vector2(0.5f, 0f);
        _bar.anchoredPosition = Vector2.zero;
        bool gradient = theme.panelGradient != null;
        AddImage(_bar.gameObject, theme.panelGradient, gradient ? theme.decorBuildBarTint : theme.deepBottom);

        RectTransform line = CreateRect("Line", _bar);
        line.anchorMin = new Vector2(0f, 1f);
        line.anchorMax = new Vector2(1f, 1f);
        line.pivot = new Vector2(0.5f, 1f);
        line.anchoredPosition = Vector2.zero;
        line.sizeDelta = new Vector2(0f, theme.decorBuildBarLineHeight);
        AddImage(line.gameObject, theme.fill, theme.decorBuildBarLine);

        _nameRow = CreateTopStretch("NameRow", _bar);
        AddRow(_nameRow.gameObject, 18f, TextAnchor.MiddleLeft).childForceExpandWidth = false;
        _nameLabel = AddText(_nameRow, "Name", string.Empty, TextTier.Heading, theme.decorBuildNameFontSize, theme.text,
                             FontStyles.Normal, theme);
        _nameLabel.alignment = TextAlignmentOptions.MidlineLeft;
        _detailLabel = AddText(_nameRow, "Detail", string.Empty, TextTier.Caption, theme.decorBuildDetailFontSize,
                               theme.textMuted, FontStyles.Italic, theme);
        _detailLabel.alignment = TextAlignmentOptions.MidlineLeft;
        _detailLabel.overflowMode = TextOverflowModes.Ellipsis;
        _detailLabel.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

        _hintArea = CreateTopStretch("Hints", _bar);
    }

    private void BuildStrip(RectTransform root, InventoryTheme theme)
    {
        _strip = CreateRect("Strip", root);
        _strip.anchorMin = new Vector2(0f, 0f);
        _strip.anchorMax = new Vector2(0.7f, 0f);
        _strip.pivot = new Vector2(0f, 0f);
        _stripGroup = _strip.gameObject.AddComponent<CanvasGroup>();
        _stripGroup.blocksRaycasts = false;

        float width = theme.decorBuildCategoryWidth;
        float slotHeight = theme.decorBuildSlotSize;
        float arrowArea = theme.decorBuildArrowSize + 10f;
        float tabRow = TabRowHeight(theme);

        // Picking highlight behind sign, tabs and slots.
        RectTransform pickFrame = CreateRect("PickFrame", _strip);
        Inset(pickFrame, -10f, -10f, -(tabRow + 10f), -10f);
        AddImage(pickFrame.gameObject, theme.card9, theme.decorBuildPlaqueColor);
        AddOutline(pickFrame.gameObject, theme.decorBuildSelectedColor);
        _pickFrame = pickFrame.gameObject;

        RectTransform sign = CreateRect("Category", _strip);
        sign.anchorMin = new Vector2(0f, 0.5f);
        sign.anchorMax = new Vector2(0f, 0.5f);
        sign.pivot = new Vector2(0f, 0.5f);
        sign.anchoredPosition = Vector2.zero;
        sign.sizeDelta = new Vector2(width, slotHeight);
        AddImage(sign.gameObject, theme.card9, theme.decorBuildPlaqueColor).raycastTarget = true;
        AddOutline(sign.gameObject, theme.slotFrameColor);
        Pointer(sign.gameObject).Clicked = () => StepCategory(1);

        _categoryLabel = AddText(sign, "Name", string.Empty, TextTier.Heading, theme.decorBuildCategoryFontSize, theme.text,
                                 FontStyles.Normal, theme);
        _categoryLabel.alignment = TextAlignmentOptions.MidlineLeft;
        _categoryLabel.enableAutoSizing = true;
        _categoryLabel.fontSizeMax = _categoryLabel.fontSize;
        _categoryLabel.fontSizeMin = _categoryLabel.fontSize * 0.6f;
        Inset(_categoryLabel.rectTransform, 14f, arrowArea + 6f, 8f, 18f);

        _categoryIndex = AddText(sign, "Index", string.Empty, TextTier.Caption, theme.decorBuildHintFontSize * 0.85f,
                                 theme.textMuted, FontStyles.Italic, theme);
        _categoryIndex.alignment = TextAlignmentOptions.BottomLeft;
        Inset(_categoryIndex.rectTransform, 14f, arrowArea + 6f, slotHeight - 24f, 6f);

        _categoryUp = BuildArrow(sign, "Up", 0f, new Vector2(1f, 0.5f), new Vector2(-arrowArea * 0.5f - 4f, slotHeight * 0.18f), theme);
        _categoryDown = BuildArrow(sign, "Down", 180f, new Vector2(1f, 0.5f), new Vector2(-arrowArea * 0.5f - 4f, -slotHeight * 0.18f), theme);
        Pointer(_categoryUp).Clicked = () => StepCategory(-1);
        Pointer(_categoryDown).Clicked = () => StepCategory(1);

        float slotsLeft = width + Gap;
        _moreBefore = BuildArrow(_strip, "MoreBefore", 90f, new Vector2(0f, 0.5f), new Vector2(slotsLeft + arrowArea * 0.5f, 0f), theme);
        Pointer(_moreBefore).Clicked = () => ScrollSlots(-PageSize);

        _viewport = CreateRect("Slots", _strip);
        _viewport.anchorMin = new Vector2(0f, 0f);
        _viewport.anchorMax = new Vector2(1f, 1f);
        _viewport.offsetMin = new Vector2(slotsLeft + arrowArea, 0f);
        _viewport.offsetMax = new Vector2(-arrowArea, 0f);
        // Invisible, only for the wheel between the slots.
        AddImage(_viewport.gameObject, null, Color.clear).raycastTarget = true;
        Pointer(_viewport.gameObject).Scrolled = ScrollByWheel;

        _moreAfter = BuildArrow(_strip, "MoreAfter", -90f, new Vector2(1f, 0.5f), new Vector2(-arrowArea * 0.5f, 0f), theme);
        Pointer(_moreAfter).Clicked = () => ScrollSlots(PageSize);

        _tabRow = CreateRect("Tabs", _strip);
        _tabRow.anchorMin = new Vector2(0f, 1f);
        _tabRow.anchorMax = new Vector2(1f, 1f);
        _tabRow.pivot = new Vector2(0f, 0f);
        _tabRow.offsetMin = new Vector2(slotsLeft + arrowArea, 4f);
        _tabRow.offsetMax = new Vector2(-arrowArea, 4f + tabRow - 6f);
        HorizontalLayoutGroup tabLayout = AddRow(_tabRow.gameObject, 6f, TextAnchor.LowerLeft);
        tabLayout.childForceExpandWidth = false;

        _emptyLabel = AddText(_viewport, "Empty", EmptyItemsText, TextTier.Caption, theme.decorBuildDetailFontSize,
                              theme.textMuted, FontStyles.Italic, theme);
        _emptyLabel.alignment = TextAlignmentOptions.MidlineLeft;
        Inset(_emptyLabel.rectTransform, 0f, 0f, 0f, 0f);
    }

    private void BuildStatus(RectTransform root, InventoryTheme theme)
    {
        _statusLabel = AddText(root, "Status", string.Empty, TextTier.Body, theme.decorBuildStatusFontSize, theme.text,
                               FontStyles.Bold, theme);
        ThemeText.Shadow(_statusLabel, theme.dialogShadowColor);
        RectTransform rect = _statusLabel.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(1200f, theme.decorBuildStatusFontSize * 1.6f);
        _statusLabel.alignment = TextAlignmentOptions.Center;
        _statusColor = theme.text;
        _statusLabel.color = new Color(0f, 0f, 0f, 0f);
        _statusLabel.gameObject.SetActive(false);
    }

    private void BuildHabitatHint(RectTransform root, InventoryTheme theme)
    {
        _habitatLabel = AddText(root, "HabitatHint", string.Empty, TextTier.Caption, theme.decorBuildDetailFontSize,
                                theme.text, FontStyles.Normal, theme);
        ThemeText.Shadow(_habitatLabel, theme.dialogShadowColor);
        RectTransform rect = _habitatLabel.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(1200f, theme.decorBuildDetailFontSize * 1.6f);
        _habitatLabel.alignment = TextAlignmentOptions.Center;
        _habitatLabel.gameObject.SetActive(false);
    }

    private Slot CreateSlot(int index, InventoryTheme theme)
    {
        RectTransform root = CreateRect($"Slot_{index}", _viewport);
        root.anchorMin = root.anchorMax = new Vector2(0f, 0.5f);
        root.pivot = new Vector2(0.5f, 0.5f);
        root.sizeDelta = new Vector2(theme.decorBuildSlotSize, theme.decorBuildSlotSize);
        AddImage(root.gameObject, theme.slotBackgroundSprite, theme.slotBackground).raycastTarget = true;

        RectTransform iconRect = CreateRect("Icon", root);
        Inset(iconRect, theme.slotIconPadding * 0.8f, theme.slotIconPadding * 0.8f, theme.slotIconPadding * 0.8f,
              theme.slotIconPadding * 0.8f);
        Image icon = AddImage(iconRect.gameObject, null, Color.white);
        icon.preserveAspect = true;

        RectTransform frameRect = CreateRect("Frame", root);
        Inset(frameRect, 0f, 0f, 0f, 0f);
        Image frame = AddImage(frameRect.gameObject, theme.slotFrame, theme.slotFrameColor);
        if (theme.slotFrame == null) AddOutline(frameRect.gameObject, Color.white);

        RectTransform badge = CreateRect("Badge", root);
        badge.anchorMin = badge.anchorMax = badge.pivot = Vector2.zero;
        badge.anchoredPosition = new Vector2(3f, 3f);
        AddImage(badge.gameObject, theme.badge, theme.badgeColor);
        HorizontalLayoutGroup badgeLayout = AddRow(badge.gameObject, 0f, TextAnchor.MiddleCenter);
        badgeLayout.padding = new RectOffset(6, 6, 1, 1);
        badgeLayout.childForceExpandWidth = false;
        var badgeSize = badge.gameObject.AddComponent<LayoutElement>();
        badgeSize.minWidth = badgeSize.minHeight = theme.badgeHeight * 0.9f;
        FitToContent(badge.gameObject);
        TMP_Text badgeLabel = AddText(badge, "Count", string.Empty, TextTier.Body, theme.badgeFontSize, theme.badgeTextColor,
                                      FontStyles.Bold, theme);
        badgeLabel.alignment = TextAlignmentOptions.Center;

        var slot = new Slot { root = root, icon = icon, frame = frame, badge = badge.gameObject, badgeLabel = badgeLabel };
        MenuPointerTarget pointer = Pointer(root.gameObject);
        pointer.Clicked = () => ClickSlot(slot);
        pointer.Entered = () => HoverSlot(slot, true);
        pointer.Exited = () => HoverSlot(slot, false);
        pointer.Scrolled = ScrollByWheel;
        return slot;
    }

    private Tab CreateTab(int index, InventoryTheme theme)
    {
        RectTransform root = CreateRect($"Tab_{index}", _tabRow);
        Image background = AddImage(root.gameObject, theme.card9, theme.decorBuildPlaqueColor);
        background.raycastTarget = true;
        var outline = root.gameObject.AddComponent<Outline>();
        outline.effectDistance = new Vector2(1f, -1f);
        HorizontalLayoutGroup layout = AddRow(root.gameObject, 0f, TextAnchor.MiddleCenter);
        layout.padding = new RectOffset(10, 10, 0, 0);
        layout.childForceExpandWidth = false;
        var size = root.gameObject.AddComponent<LayoutElement>();
        size.minHeight = size.preferredHeight = theme.decorBuildKeyHeight;
        TMP_Text label = AddText(root, "Name", string.Empty, TextTier.Caption, theme.decorBuildHintFontSize, theme.text,
                                 FontStyles.Normal, theme);
        label.alignment = TextAlignmentOptions.Center;
        Pointer(root.gameObject).Clicked = () =>
        {
            if (_picking) OnCategoryClicked?.Invoke(index);
        };
        return new Tab { root = root, background = background, outline = outline, label = label };
    }

    // Triangle glyph (CompassTriangle) rotated to point the given way; "<" ">" "^" "v" without the sprite.
    private static GameObject BuildArrow(RectTransform parent, string name, float angle, Vector2 anchor, Vector2 position,
                                         InventoryTheme theme)
    {
        RectTransform rect = CreateRect(name, parent);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        float size = theme.decorBuildArrowSize;
        rect.sizeDelta = new Vector2(size, size);
        // Invisible, larger click area (only answers while picking).
        RectTransform hit = CreateRect("Hit", rect);
        Inset(hit, -size * 0.6f, -size * 0.6f, -size * 0.6f, -size * 0.6f);
        AddImage(hit.gameObject, null, Color.clear).raycastTarget = true;
        if (theme.compassTriangle != null)
        {
            AddImage(rect.gameObject, theme.compassTriangle, theme.decorBuildArrowColor);
            rect.localEulerAngles = new Vector3(0f, 0f, angle);
        }
        else
        {
            TMP_Text text = AddText(rect, "Glyph", KeyCapText.AsciiArrow(angle), TextTier.Body, size * 1.2f,
                                    theme.decorBuildArrowColor, FontStyles.Bold, theme);
            text.alignment = TextAlignmentOptions.Center;
            Inset(text.rectTransform, -size, -size, -size, -size);
        }
        return rect.gameObject;
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static RectTransform CreateRect(string name, Transform parent)
    {
        var rectObject = new GameObject(name, typeof(RectTransform));
        rectObject.transform.SetParent(parent, false);
        return (RectTransform)rectObject.transform;
    }

    private static RectTransform CreateTopStretch(string name, Transform parent)
    {
        RectTransform rect = CreateRect(name, parent);
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        return rect;
    }

    private static void Inset(RectTransform rect, float left, float right, float top, float bottom)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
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

    private static MenuPointerTarget Pointer(GameObject target)
    {
        var pointer = target.GetComponent<MenuPointerTarget>();
        return pointer != null ? pointer : target.AddComponent<MenuPointerTarget>();
    }

    private static void AddOutline(GameObject target, Color color)
    {
        var outline = target.AddComponent<Outline>();
        outline.effectColor = color;
        outline.effectDistance = new Vector2(1f, -1f);
    }

    private static TMP_Text AddText(Transform parent, string name, string value, TextTier tier, float size, Color color,
                                    FontStyles style, InventoryTheme theme)
    {
        RectTransform rect = CreateRect(name, parent);
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        ThemeText.Apply(text, tier, size, color, style, 0f, theme);
        text.text = value;
        text.enableWordWrapping = false;
        text.raycastTarget = false;
        return text;
    }

    private static HorizontalLayoutGroup AddRow(GameObject target, float spacing, TextAnchor alignment)
    {
        var layout = target.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = spacing;
        layout.childAlignment = alignment;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandHeight = false;
        return layout;
    }

    private static void FitToContent(GameObject target)
    {
        var fitter = target.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    private static void SetActive(GameObject target, bool active)
    {
        if (target != null && target.activeSelf != active) target.SetActive(active);
    }
}
