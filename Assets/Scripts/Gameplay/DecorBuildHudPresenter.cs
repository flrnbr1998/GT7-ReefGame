using System;
using System.Collections.Generic;
using System.Globalization;

// What the build mode's controller knows each frame beyond DecorBuildState.
public readonly struct DecorBuildHudInfo
{
    public readonly float scale;
    public readonly bool alignToGround;
    public readonly bool carrying;
    public readonly DecorBuildStatus status;
    // Edit sub-mode: name of the placed decor under the crosshair, null when it aims at none.
    public readonly string editTarget;
    // Place sub-mode: where the preview stands (habitat progress); false without ground under it.
    public readonly bool hasPreview;
    public readonly UnityEngine.Vector3 previewPosition;
    // Handle of the carried piece (left out of the habitat progress, it counts at the preview), else HabitatRules.NoAnchor.
    public readonly int carriedHandle;

    public DecorBuildHudInfo(float scale, bool alignToGround, bool carrying, DecorBuildStatus status,
        string editTarget = null, bool hasPreview = false, UnityEngine.Vector3 previewPosition = default,
        int carriedHandle = HabitatRules.NoAnchor)
    {
        this.hasPreview = hasPreview;
        this.previewPosition = previewPosition;
        this.carriedHandle = carriedHandle;
        this.scale = scale;
        this.alignToGround = alignToGround;
        this.carrying = carrying;
        this.status = status;
        this.editTarget = editTarget;
    }
}

// Feeds IDecorBuildHudView from DecorBuildState, the decor stock and the catalog categories: category sign + tabs,
// pieces (icon, name, stock), title/detail of the selected piece (while picking: of the hovered one), the picking
// highlight, key hints per sub-mode / picking and the status line.
// Sets the view only when something changed; nothing is allocated per frame (strings only on change). A warning
// that still holds is sent again every WarningRefreshSeconds — the view fades a status out after a few seconds.
public sealed class DecorBuildHudPresenter : IDisposable
{
    public static readonly DecorKeyHint[] PlaceHints =
    {
        new DecorKeyHint("W A S D", "Bewegen"),
        new DecorKeyHint("Maus", "Kamera"),
        new DecorKeyHint("Q / E", "Gieren"),
        new DecorKeyHint("R / F", "Nicken"),
        new DecorKeyHint("X / C", "Rollen"),
        new DecorKeyHint("+ / −", "Größe"),
        new DecorKeyHint("← / →", "Stück (Shift + Rad)"),
        new DecorKeyHint("↑ / ↓", "Kategorie"),
        new DecorKeyHint("1-9", "Stück direkt"),
        new DecorKeyHint("Tab", "Auswahl mit der Maus"),
        new DecorKeyHint("Leertaste", "Platzieren"),
        new DecorKeyHint("G", "Bearbeiten"),
        new DecorKeyHint("B / Esc", "Zurück"),
    };

    // Picking state (Tab): the cursor is free, camera and preview hold still.
    public static readonly DecorKeyHint[] PickHints =
    {
        new DecorKeyHint("Klick", "Stück wählen"),
        new DecorKeyHint("Rad", "Blättern"),
        new DecorKeyHint("← / →", "Stück"),
        new DecorKeyHint("↑ / ↓", "Kategorie"),
        new DecorKeyHint("1-9", "Stück direkt"),
        new DecorKeyHint("Tab / Esc", "Fertig"),
    };

    public static readonly DecorKeyHint[] EditHints =
    {
        new DecorKeyHint("W A S D", "Bewegen"),
        new DecorKeyHint("Maus", "Kamera"),
        new DecorKeyHint("Leertaste", "Aufnehmen"),
        new DecorKeyHint("Entf", "Ins Lager"),
        new DecorKeyHint("G", "Platzieren"),
        new DecorKeyHint("B / Esc", "Zurück"),
    };

    public static readonly DecorKeyHint[] CarryHints =
    {
        new DecorKeyHint("W A S D", "Bewegen"),
        new DecorKeyHint("Maus", "Kamera"),
        new DecorKeyHint("Q / E", "Gieren"),
        new DecorKeyHint("R / F", "Nicken"),
        new DecorKeyHint("X / C", "Rollen"),
        new DecorKeyHint("+ / −", "Größe"),
        new DecorKeyHint("Leertaste", "Absetzen"),
        new DecorKeyHint("Esc", "Abbrechen"),
    };

    public const string BlockedText = "Hier nicht möglich";
    public const string TooFarText = "Zu weit vom Spieler";
    public const string EditTitle = "Bearbeiten";
    public const string EditDetail = "Fadenkreuz auf eine Deko richten";
    public const string EditTargetDetail = "Leertaste: verschieben · Entf: ins Lager";
    // Below InventoryTheme.decorBuildStatusSeconds (2,5 s), so a lasting warning never fades.
    public const float WarningRefreshSeconds = 1f;
    // Habitat progress (IHabitatService.Progress allocates): asked again when the preview moved this far, but at most
    // every HabitatMinSeconds; at least every HabitatMaxSeconds anyway (other decor, reef state, timers changed).
    public const float HabitatRequeryDistance = 0.5f;
    public const float HabitatMinSeconds = 0.25f;
    public const float HabitatMaxSeconds = 1f;

    private enum HintSet { None, Place, Edit, Carry, Pick }

    private readonly IDecorBuildHudView _view;
    private readonly IDecorCoralService _decor;
    private readonly IReadOnlyList<DecorCategory> _categories;
    private readonly List<string> _categoryNames = new List<string>();
    private readonly List<DecorBuildItemLine> _items = new List<DecorBuildItemLine>();
    private readonly List<DecorBuildCategoryLine> _tabs = new List<DecorBuildCategoryLine>();

    private bool _visible;
    private bool _shownOnce;
    private DecorBuildSubMode _mode;
    private HintSet _hints;
    private int _shownCategory = -1;
    private int _shownItemsCategory = -1;
    private int _shownItem = -1;
    private bool _itemsDirty = true;
    private int _shownTabsCategory = -1;
    private bool _picking;
    private int _hovered = -1;

    private string _selectionId;
    private int _selectionScale = int.MinValue;
    private int _selectionCount = int.MinValue;
    private bool _selectionAlign;
    private HintSet _selectionHints;
    private string _selectionTarget;
    private int _selectionHovered = -1;

    private readonly Func<float> _clock;
    private readonly IHabitatService _habitats;
    private string _habitatText;
    private bool _habitatFulfilled;
    private string _habitatQueryId;
    private int _habitatQueryHandle;
    private UnityEngine.Vector3 _habitatQueryPosition;
    private float _habitatQueriedAt = float.NegativeInfinity;
    private DecorBuildStatus _status = (DecorBuildStatus)(-1);
    private string _statusId;
    private string _statusText;
    private float _statusSentAt;

    // clock: unscaled seconds (default Time.unscaledTime); tests pass their own.
    // habitats: optional; with it the place sub-mode shows the habitat progress at the preview.
    public DecorBuildHudPresenter(IDecorBuildHudView view, IDecorCoralService decor, IReadOnlyList<DecorCategory> categories,
        Func<float> clock = null, IHabitatService habitats = null)
    {
        _habitats = habitats;
        _view = view;
        _decor = decor;
        _clock = clock ?? (() => UnityEngine.Time.unscaledTime);
        _categories = categories ?? Array.Empty<DecorCategory>();
        foreach (DecorCategory category in _categories) _categoryNames.Add(category.Name);
        if (_decor != null) _decor.OnDecorCountChanged += HandleCountChanged;
        _view.SetVisible(false);
    }

    public void Dispose()
    {
        if (_decor != null) _decor.OnDecorCountChanged -= HandleCountChanged;
    }

    private void HandleCountChanged(string id, int count) => _itemsDirty = true;

    // Pointer over a piece of the strip while picking (-1 = none): its name and stock show in the bar, the selection
    // stays as it is.
    public void SetHoveredItem(int index) => _hovered = index;

    public void Tick(DecorBuildState state, in DecorBuildHudInfo info)
    {
        if (state == null) return;
        if (!state.IsOpen)
        {
            SetVisible(false);
            return;
        }
        SetVisible(true);

        if (!_shownOnce || state.SubMode != _mode)
        {
            _mode = state.SubMode;
            _view.SetMode(_mode);
        }
        _shownOnce = true;

        if (state.IsPicking != _picking)
        {
            _picking = state.IsPicking;
            _view.SetPicking(_picking);
        }
        if (!_picking) _hovered = -1;

        HintSet hints = info.carrying ? HintSet.Carry
            : state.SubMode == DecorBuildSubMode.Edit ? HintSet.Edit
            : _picking ? HintSet.Pick : HintSet.Place;
        if (hints != _hints)
        {
            _hints = hints;
            _view.SetKeyHints(HintsFor(hints));
        }

        if (state.Category != _shownCategory)
        {
            _shownCategory = state.Category;
            _view.SetCategories(_categoryNames, _shownCategory);
        }

        if (_itemsDirty || state.Category != _shownTabsCategory)
        {
            FillTabs();
            _shownTabsCategory = state.Category;
            _view.SetCategoryTabs(_tabs, _shownTabsCategory);
        }

        if (_itemsDirty || state.Category != _shownItemsCategory)
        {
            FillItems(state.Category);
            _itemsDirty = false;
            _shownItemsCategory = state.Category;
            _shownItem = state.Item;
            _view.SetItems(_items, _shownItem);
        }
        else if (state.Item != _shownItem)
        {
            _shownItem = state.Item;
            _view.SetItems(_items, _shownItem);
        }

        DecorCoralCatalog.Entry entry = Find(state.Category, state.Item);
        UpdateSelection(entry, hints, info);
        UpdateStatus(entry, hints == HintSet.Edit ? DecorBuildStatus.Ok : info.status);
        UpdateHabitatHint(entry, hints, info);
    }

    private void UpdateHabitatHint(DecorCoralCatalog.Entry entry, HintSet hints, in DecorBuildHudInfo info)
    {
        if (_habitats == null) return;
        if (hints == HintSet.Edit || entry == null || !info.hasPreview)
        {
            ShowHabitatHint(string.Empty, false);
            _habitatQueryId = null;
            return;
        }

        float now = _clock();
        bool sameQuery = entry.id == _habitatQueryId && info.carriedHandle == _habitatQueryHandle;
        bool moved = (info.previewPosition - _habitatQueryPosition).sqrMagnitude >=
                     HabitatRequeryDistance * HabitatRequeryDistance;
        float elapsed = now - _habitatQueriedAt;
        if (sameQuery && elapsed < (moved ? HabitatMinSeconds : HabitatMaxSeconds)) return;

        _habitatQueryId = entry.id;
        _habitatQueryHandle = info.carriedHandle;
        _habitatQueryPosition = info.previewPosition;
        _habitatQueriedAt = now;
        string text = HabitatText.ProgressHint(_habitats.Progress(info.previewPosition, entry.id, info.carriedHandle),
            out bool fulfilled);
        ShowHabitatHint(text, fulfilled);
    }

    private void ShowHabitatHint(string text, bool fulfilled)
    {
        if (text == _habitatText && fulfilled == _habitatFulfilled) return;
        _habitatText = text;
        _habitatFulfilled = fulfilled;
        _view.SetHabitatHint(text, fulfilled);
    }

    // Shown again when the mode reopens, even if nothing changed in between.
    private void SetVisible(bool visible)
    {
        if (visible == _visible) return;
        _visible = visible;
        _view.SetVisible(visible);
        if (visible) return;
        _shownOnce = false;
        _hints = HintSet.None;
        _shownCategory = _shownItemsCategory = _shownItem = _shownTabsCategory = -1;
        _picking = false;
        _hovered = -1;
        _selectionHovered = -1;
        _itemsDirty = true;
        _selectionId = null;
        _selectionHints = HintSet.None;
        _selectionTarget = null;
        _status = (DecorBuildStatus)(-1);
        _habitatText = null;
        _habitatQueryId = null;
    }

    private static DecorKeyHint[] HintsFor(HintSet hints)
    {
        switch (hints)
        {
            case HintSet.Carry: return CarryHints;
            case HintSet.Edit: return EditHints;
            case HintSet.Pick: return PickHints;
            default: return PlaceHints;
        }
    }

    private void FillTabs()
    {
        _tabs.Clear();
        foreach (DecorCategory category in _categories)
        {
            int available = 0;
            foreach (DecorCoralCatalog.Entry entry in category.Entries)
                if (Count(entry) > 0) available++;
            _tabs.Add(new DecorBuildCategoryLine(category.Name, available));
        }
    }

    private void FillItems(int category)
    {
        _items.Clear();
        if (category < 0 || category >= _categories.Count) return;
        foreach (DecorCoralCatalog.Entry entry in _categories[category].Entries)
            _items.Add(new DecorBuildItemLine(entry.id, DisplayName(entry), entry.icon, Count(entry)));
    }

    private void UpdateSelection(DecorCoralCatalog.Entry entry, HintSet hints, in DecorBuildHudInfo info)
    {
        int hovered = hints == HintSet.Pick && _hovered >= 0 && _hovered < _items.Count ? _hovered : -1;
        if (hovered >= 0) entry = Find(_shownItemsCategory, hovered);
        string id = entry != null ? entry.id : string.Empty;
        int scale = (int)Math.Round(info.scale * 10f);
        int count = entry != null ? Count(entry) : 0;
        if (id == _selectionId && scale == _selectionScale && count == _selectionCount &&
            info.alignToGround == _selectionAlign && hints == _selectionHints && hovered == _selectionHovered &&
            (hints != HintSet.Edit || ReferenceEquals(info.editTarget, _selectionTarget))) return;
        _selectionHovered = hovered;
        _selectionId = id;
        _selectionScale = scale;
        _selectionCount = count;
        _selectionAlign = info.alignToGround;
        _selectionHints = hints;
        _selectionTarget = info.editTarget;

        if (hints == HintSet.Edit)
        {
            if (string.IsNullOrEmpty(info.editTarget)) _view.SetSelection(EditTitle, EditDetail);
            else _view.SetSelection(info.editTarget, EditTargetDetail);
        }
        else if (hovered >= 0)
            _view.SetSelection(entry != null ? DisplayName(entry) : string.Empty, StockDetail(count));
        else
            _view.SetSelection(entry != null ? DisplayName(entry) : string.Empty, Detail(info.scale, count, info.alignToGround));
    }

    private void UpdateStatus(DecorCoralCatalog.Entry entry, DecorBuildStatus status)
    {
        string id = status == DecorBuildStatus.NoStock && entry != null ? entry.id : null;
        float now = _clock();
        if (status == _status && id == _statusId)
        {
            if (_statusText.Length == 0 || now - _statusSentAt < WarningRefreshSeconds) return;
        }
        else
        {
            _status = status;
            _statusId = id;
            _statusText = StatusText(status, entry);
        }
        _statusSentAt = now;
        _view.SetStatus(_statusText, _statusText.Length > 0);
    }

    private static string StatusText(DecorBuildStatus status, DecorCoralCatalog.Entry entry)
    {
        switch (status)
        {
            case DecorBuildStatus.Blocked: return BlockedText;
            case DecorBuildStatus.TooFar: return TooFarText;
            case DecorBuildStatus.NoStock: return NoStockText(entry != null ? DisplayName(entry) : "Deko");
            default: return string.Empty;
        }
    }

    // "1,5× · ×3 im Lager · am Hang"
    public static string Detail(float scale, int count, bool alignToGround)
    {
        string text = FormatScale(scale) + " · ×" + count + " im Lager";
        return alignToGround ? text + " · am Hang" : text;
    }

    public static string NoStockText(string name) => $"Keine {name} im Lager";

    // Hovered piece while picking: only its stock (size and slope belong to the selected one).
    public static string StockDetail(int count) => count > 0 ? "×" + count + " im Lager" : "nicht im Lager";

    // German decimal comma without relying on a de-DE culture on the player (like MouseSensitivity).
    public static string FormatScale(float scale) =>
        scale.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',') + "×";

    private DecorCoralCatalog.Entry Find(int category, int item)
    {
        if (category < 0 || category >= _categories.Count) return null;
        IReadOnlyList<DecorCoralCatalog.Entry> entries = _categories[category].Entries;
        return item >= 0 && item < entries.Count ? entries[item] : null;
    }

    private int Count(DecorCoralCatalog.Entry entry) => _decor != null ? _decor.GetCount(entry.id) : 0;

    private static string DisplayName(DecorCoralCatalog.Entry entry) =>
        string.IsNullOrEmpty(entry.displayName) ? entry.id : entry.displayName;
}
