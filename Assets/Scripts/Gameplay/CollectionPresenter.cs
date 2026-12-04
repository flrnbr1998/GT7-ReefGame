using System;
using System.Collections.Generic;
using System.Globalization;

// Builds the collection slots from the catalogs and the collection counts. Rebuilds only while the tab is on
// screen; changes that arrive while it is hidden mark it dirty and are applied when it is shown again.
public sealed class CollectionPresenter : IDisposable
{
    private static readonly CoralType[] AllCoralTypes = (CoralType[])Enum.GetValues(typeof(CoralType));
    private static readonly HabitatSpecies[] AllSpecies = (HabitatSpecies[])Enum.GetValues(typeof(HabitatSpecies));
    private static readonly CompareInfo NameComparer = CultureInfo.InvariantCulture.CompareInfo;

    private readonly ICollectionView _view;
    private readonly ITrashCollectionService _trash;
    private readonly ICoralCollectionService _corals;
    private readonly TrashCatalog _trashCatalog;
    private readonly CoralCatalog _coralCatalog;
    private readonly IDecorCoralService _decor;
    private readonly DecorCoralCatalog _decorCatalog;
    private readonly CoralEcologySettings _ecology;
    private readonly IHabitatService _habitats;
    private readonly HabitatSpeciesCatalog _speciesCatalog;

    private readonly List<CollectionSlot> _slots = new List<CollectionSlot>();
    private readonly List<string> _listedTrashIds = new List<string>();
    private bool _visible;
    private bool _dirty = true;

    public CollectionCategory Category { get; private set; } = CollectionCategory.All;
    public IReadOnlyList<CollectionSlot> Slots => _slots;

    public CollectionPresenter(ICollectionView view, ITrashCollectionService trash, ICoralCollectionService corals,
        TrashCatalog trashCatalog, CoralCatalog coralCatalog,
        IDecorCoralService decor = null, DecorCoralCatalog decorCatalog = null, CoralEcologySettings ecology = null,
        IHabitatService habitats = null, HabitatSpeciesCatalog speciesCatalog = null)
    {
        _habitats = habitats;
        _speciesCatalog = speciesCatalog;
        _ecology = ecology;
        _view = view;
        _trash = trash;
        _corals = corals;
        _trashCatalog = trashCatalog;
        _coralCatalog = coralCatalog;
        _decor = decor;
        _decorCatalog = decorCatalog;

        _trash.OnTrashCountChanged += HandleTrashCountChanged;
        _corals.OnCoralCountChanged += HandleCoralCountChanged;
        if (_decor != null) _decor.OnDecorCountChanged += HandleDecorCountChanged;
        if (_habitats != null)
        {
            _habitats.OnHabitatInhabited += HandleHabitatInhabited;
            _habitats.OnSpeciesDiscovered += HandleSpeciesDiscovered;
        }
        _view.OnCategorySelected += SelectCategory;
        _view.SetCategory(Category);
    }

    public void Dispose()
    {
        _trash.OnTrashCountChanged -= HandleTrashCountChanged;
        _corals.OnCoralCountChanged -= HandleCoralCountChanged;
        if (_decor != null) _decor.OnDecorCountChanged -= HandleDecorCountChanged;
        if (_habitats != null)
        {
            _habitats.OnHabitatInhabited -= HandleHabitatInhabited;
            _habitats.OnSpeciesDiscovered -= HandleSpeciesDiscovered;
        }
        _view.OnCategorySelected -= SelectCategory;
    }

    public void SetVisible(bool visible)
    {
        _visible = visible;
        if (_visible && _dirty) Rebuild();
    }

    public void SelectCategory(CollectionCategory category)
    {
        if (category == Category) return;
        Category = category;
        _view.SetCategory(category);
        MarkDirty();
    }

    private void HandleTrashCountChanged(string trashId, int count) => MarkDirty();

    private void HandleCoralCountChanged(CoralType coralType, int count) => MarkDirty();

    private void HandleDecorCountChanged(string id, int count) => MarkDirty();

    private void HandleHabitatInhabited(Habitat habitat, bool restored) => MarkDirty();

    private void HandleSpeciesDiscovered(HabitatSpecies species) => MarkDirty();

    private void MarkDirty()
    {
        _dirty = true;
        if (_visible) Rebuild();
    }

    private void Rebuild()
    {
        _dirty = false;
        _slots.Clear();
        if (Shows(CollectionCategory.Trash)) AddTrashSlots();
        if (Shows(CollectionCategory.Coral)) AddCoralSlots();
        if (Shows(CollectionCategory.Decor)) AddDecorSlots();
        if (Shows(CollectionCategory.Residents)) AddResidentSlots();
        _slots.Sort(CompareSlots);

        int discovered = 0, collected = 0;
        foreach (CollectionSlot slot in _slots)
        {
            if (slot.Discovered) discovered++;
            collected += slot.Count;
        }

        _view.SetSummary(discovered, _slots.Count, collected);
        _view.SetSlots(_slots);
    }

    private bool Shows(CollectionCategory category) =>
        Category == CollectionCategory.All || Category == category;

    private void AddTrashSlots()
    {
        if (_trashCatalog == null || _trashCatalog.entries == null) return;

        _listedTrashIds.Clear();
        foreach (TrashCatalog.Entry entry in _trashCatalog.entries)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.trashId) || IsListed(entry.trashId)) continue;
            _listedTrashIds.Add(entry.trashId);

            string name = string.IsNullOrEmpty(entry.displayName) ? entry.trashId : entry.displayName;
            _slots.Add(new CollectionSlot(CollectionCategory.Trash, name, entry.icon, CountTrash(entry.trashId)));
        }
    }

    // A catalog entry listed twice with different capitalisation is still one kind of trash.
    private bool IsListed(string trashId)
    {
        foreach (string listed in _listedTrashIds)
            if (TrashId.Matches(listed, trashId)) return true;
        return false;
    }

    // Counts are keyed by the ids as collected, so "Becher" and "becher" are separate keys of the same kind.
    private int CountTrash(string trashId)
    {
        int count = 0;
        foreach (KeyValuePair<string, int> pair in _trash.Counts)
            if (TrashId.Matches(pair.Key, trashId)) count += pair.Value;
        return count;
    }

    private void AddCoralSlots()
    {
        foreach (CoralType coralType in AllCoralTypes)
        {
            CoralCatalog.Entry entry = _coralCatalog != null ? _coralCatalog.Find(coralType) : null;
            string name = entry != null && !string.IsNullOrEmpty(entry.displayName) ? entry.displayName : coralType.ToString();
            string note = _ecology != null
                ? CoralPlanningText.Line(CoralPlanningText.Describe(_ecology, coralType, _trashCatalog))
                : null;
            _slots.Add(new CollectionSlot(CollectionCategory.Coral, name, entry?.icon, _corals.GetCount(coralType), note));
        }
    }

    // Lifetime crafted, not the stock: placing a decor coral does not make it "undiscovered" again.
    private void AddDecorSlots()
    {
        if (_decor == null || _decorCatalog == null || _decorCatalog.entries == null) return;
        foreach (DecorCoralCatalog.Entry entry in _decorCatalog.entries)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.id)) continue;
            string name = string.IsNullOrEmpty(entry.displayName) ? entry.id : entry.displayName;
            _slots.Add(new CollectionSlot(CollectionCategory.Decor, name, entry.icon, _decor.GetCrafted(entry.id)));
        }
    }

    // One slot per species; count = real move-ins. The recipe is the tooltip note even for undiscovered species,
    // so finding them is trying things out, not guessing.
    private void AddResidentSlots()
    {
        if (_habitats == null) return;
        Func<string, string> displayName = _decorCatalog != null ? (Func<string, string>)_decorCatalog.DisplayName : null;
        foreach (HabitatSpecies species in AllSpecies)
        {
            HabitatSpeciesCatalog.Entry entry = _speciesCatalog != null ? _speciesCatalog.Find(species) : null;
            string name = entry != null && !string.IsNullOrEmpty(entry.displayName)
                ? entry.displayName
                : HabitatSpeciesNames.DisplayName(species);
            string note = HabitatText.RecipeHint(_habitats.Settings?.Find(species), displayName);
            _slots.Add(new CollectionSlot(CollectionCategory.Residents, name, entry?.icon, _habitats.TimesMovedIn(species),
                note, _habitats.IsDiscovered(species)));
        }
    }

    private static int CompareSlots(CollectionSlot a, CollectionSlot b)
    {
        if (a.Discovered != b.Discovered) return a.Discovered ? -1 : 1;
        return NameComparer.Compare(a.DisplayName, b.DisplayName, CompareOptions.IgnoreCase);
    }
}
