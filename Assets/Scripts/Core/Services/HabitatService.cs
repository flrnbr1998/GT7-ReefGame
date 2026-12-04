using System;
using System.Collections.Generic;
using UnityEngine;

// Timers and identity on top of HabitatRules: a fulfilled recipe becomes a pending habitat, after moveInSeconds without
// a break it is inhabited; an inhabited one whose recipe fails leaves only after moveOutSeconds. Recipes are evaluated
// again only after decor or reef-state changes; Tick between them just counts down (no allocations).
public sealed class HabitatService : IHabitatService, ISaveContributor, IDisposable
{
    private readonly HabitatRuleSettings _settings;
    private readonly IDecorCoralService _decor;
    private readonly IReefStateService _reefState;
    private readonly Func<string, string> _categoryOf;
    private readonly Func<string, string> _displayName;
    private readonly Func<HabitatSpecies, int> _residentsPerHabitat;
    private readonly Func<HabitatSpecies, int, bool> _isEstablished;

    private readonly List<Habitat> _inhabited = new List<Habitat>();
    private readonly List<Habitat> _pending = new List<Habitat>();
    private readonly List<HabitatCandidate> _candidates = new List<HabitatCandidate>();
    private readonly List<HabitatCandidate> _unmatched = new List<HabitatCandidate>();
    private readonly List<Habitat> _moved = new List<Habitat>();
    private readonly HashSet<HabitatSpecies> _discovered = new HashSet<HabitatSpecies>();
    private readonly Dictionary<HabitatSpecies, int> _timesMovedIn = new Dictionary<HabitatSpecies, int>();
    private bool _dirty = true;
    // The next evaluation comes from a loaded save: fulfilled habitats are inhabited at once, the rest goes at once.
    private bool _instant;
    private int _nextId = 1;

    public IReadOnlyList<Habitat> Habitats => _inhabited;
    public IReadOnlyList<Habitat> Pending => _pending;
    public float WellnessBonus { get; private set; }
    public HabitatRuleSettings Settings => _settings;

    public event Action<Habitat, bool> OnHabitatInhabited;
    public event Action<Habitat> OnHabitatVacated;
    public event Action<Habitat> OnHabitatMoved;
    public event Action OnPendingChanged;
    public event Action<HabitatSpecies> OnSpeciesDiscovered;
    public event Action<float> OnWellnessBonusChanged;

    // categoryOf / displayName: decor id → catalog category / name (DecorCoralCatalog; without it category recipes
    // never hold). residentsPerHabitat: group size for the residents cap (HabitatSpeciesCatalog.groupSizeMax).
    public HabitatService(HabitatRuleSettings settings, IDecorCoralService decor, IReefStateService reefState,
                          Func<string, string> categoryOf = null, Func<string, string> displayName = null,
                          Func<HabitatSpecies, int> residentsPerHabitat = null)
    {
        _settings = settings ?? HabitatRuleSettings.CreateDefaults();
        _decor = decor;
        _reefState = reefState;
        _categoryOf = categoryOf;
        _displayName = displayName;
        _residentsPerHabitat = residentsPerHabitat;
        _isEstablished = (species, handle) => Find(_inhabited, species, handle) != null || Find(_pending, species, handle) != null;

        if (_decor != null)
        {
            _decor.OnDecorPlaced += HandleDecorChanged;
            _decor.OnDecorRemoved += HandleDecorChanged;
            _decor.OnDecorMoved += HandleDecorChanged;
            _decor.OnPlacementsRestored += HandlePlacementsRestored;
        }
        if (_reefState != null) _reefState.OnReefStateChanged += HandleReefStateChanged;
    }

    public void Dispose()
    {
        if (_decor != null)
        {
            _decor.OnDecorPlaced -= HandleDecorChanged;
            _decor.OnDecorRemoved -= HandleDecorChanged;
            _decor.OnDecorMoved -= HandleDecorChanged;
            _decor.OnPlacementsRestored -= HandlePlacementsRestored;
        }
        if (_reefState != null) _reefState.OnReefStateChanged -= HandleReefStateChanged;
    }

    public bool IsDiscovered(HabitatSpecies species) => _discovered.Contains(species);

    public int TimesMovedIn(HabitatSpecies species) => _timesMovedIn.TryGetValue(species, out int count) ? count : 0;

    private ReefState CurrentReefState => _reefState != null ? _reefState.CurrentState : ReefState.Degraded;

    private void HandleDecorChanged(DecorPlacement placement) => _dirty = true;

    private void HandleReefStateChanged(ReefState previous, ReefState current) => _dirty = true;

    // Loading a save replaces every placement: the habitats come back at once, before any view starts.
    private void HandlePlacementsRestored()
    {
        _instant = true;
        Evaluate();
    }

    public void Tick(float deltaTime)
    {
        if (_dirty) Evaluate();
        if (deltaTime <= 0f) return;

        bool changed = false;
        for (int i = _pending.Count - 1; i >= 0; i--)
        {
            Habitat habitat = _pending[i];
            habitat.MoveInRemaining = Mathf.Max(0f, habitat.MoveInRemaining - deltaTime);
            if (habitat.MoveInRemaining > 0f) continue;
            _pending.RemoveAt(i);
            Inhabit(habitat, false);
            changed = true;
        }
        for (int i = _inhabited.Count - 1; i >= 0; i--)
        {
            Habitat habitat = _inhabited[i];
            if (!habitat.IsLeaving) continue;
            habitat.MoveOutRemaining = Mathf.Max(0f, habitat.MoveOutRemaining - deltaTime);
            if (habitat.MoveOutRemaining > 0f) continue;
            Vacate(i);
            changed = true;
        }
        if (changed) UpdateBonus();
    }

    private void Evaluate()
    {
        _dirty = false;
        bool instant = _instant;
        _instant = false;

        HabitatRules.FindCandidates(_decor?.Placements, _settings, CurrentReefState, _categoryOf, _residentsPerHabitat,
            _isEstablished, _candidates);
        foreach (Habitat habitat in _inhabited) habitat.Matched = false;
        foreach (Habitat habitat in _pending) habitat.Matched = false;
        _moved.Clear();
        _unmatched.Clear();
        bool pendingChanged = false;

        // Same species + anchor: the same habitat, wherever the anchor stands now.
        foreach (HabitatCandidate candidate in _candidates)
        {
            Habitat habitat = Find(_inhabited, candidate.Species, candidate.AnchorHandle);
            if (habitat != null)
            {
                if (habitat.Apply(candidate)) _moved.Add(habitat);
                if (habitat.IsLeaving)
                {
                    habitat.IsLeaving = false;
                    habitat.MoveOutRemaining = 0f;
                    pendingChanged = true;
                }
                habitat.Matched = true;
                continue;
            }
            habitat = Find(_pending, candidate.Species, candidate.AnchorHandle);
            if (habitat != null)
            {
                habitat.Apply(candidate);
                habitat.Matched = true;
                continue;
            }
            _unmatched.Add(candidate);
        }

        foreach (HabitatCandidate candidate in _unmatched)
        {
            // The garden is still there around another anchor (the old one was taken back, a new piece now wins):
            // the residents stay and follow instead of leaving and a new family moving in.
            Habitat adopted = FindAdoptable(candidate);
            if (adopted != null)
            {
                adopted.Apply(candidate);
                if (adopted.IsLeaving)
                {
                    adopted.IsLeaving = false;
                    adopted.MoveOutRemaining = 0f;
                    pendingChanged = true;
                }
                adopted.Matched = true;
                _moved.Add(adopted);
                continue;
            }

            HabitatRecipe recipe = _settings.Find(candidate.Species);
            var habitat = new Habitat(_nextId++, candidate, instant ? 0f : recipe?.moveInSeconds ?? 0f) { Matched = true };
            if (instant || habitat.MoveInSeconds <= 0f) Inhabit(habitat, instant);
            else
            {
                _pending.Add(habitat);
                pendingChanged = true;
            }
        }

        for (int i = _pending.Count - 1; i >= 0; i--)
        {
            Habitat habitat = _pending[i];
            if (habitat.Matched && !instant) continue;
            _pending.RemoveAt(i);
            pendingChanged = true;
            if (habitat.Matched) Inhabit(habitat, true);
        }
        for (int i = _inhabited.Count - 1; i >= 0; i--)
        {
            Habitat habitat = _inhabited[i];
            if (habitat.Matched) continue;
            if (instant || _settings.moveOutSeconds <= 0f)
            {
                Vacate(i);
                continue;
            }
            if (habitat.IsLeaving) continue;
            habitat.IsLeaving = true;
            habitat.MoveOutRemaining = _settings.moveOutSeconds;
            pendingChanged = true;
        }

        foreach (Habitat habitat in _moved)
            if (habitat.IsInhabited) OnHabitatMoved?.Invoke(habitat);
        if (pendingChanged) OnPendingChanged?.Invoke();
        UpdateBonus();
    }

    private Habitat FindAdoptable(HabitatCandidate candidate)
    {
        Habitat best = null;
        float bestDistance = float.MaxValue;
        foreach (Habitat habitat in _inhabited)
        {
            if (habitat.Matched || habitat.Species != candidate.Species) continue;
            float distance = HabitatRules.HorizontalDistance(habitat.AnchorPosition, candidate.AnchorPosition);
            if (distance >= 2f * candidate.Radius || distance >= bestDistance) continue;
            best = habitat;
            bestDistance = distance;
        }
        return best;
    }

    private void Inhabit(Habitat habitat, bool restored)
    {
        habitat.IsInhabited = true;
        habitat.IsLeaving = false;
        habitat.MoveInRemaining = 0f;
        _inhabited.Add(habitat);
        bool discovered = _discovered.Add(habitat.Species);
        if (!restored) _timesMovedIn[habitat.Species] = TimesMovedIn(habitat.Species) + 1;
        OnHabitatInhabited?.Invoke(habitat, restored);
        if (discovered && !restored) OnSpeciesDiscovered?.Invoke(habitat.Species);
    }

    private void Vacate(int index)
    {
        Habitat habitat = _inhabited[index];
        _inhabited.RemoveAt(index);
        habitat.IsInhabited = false;
        habitat.IsLeaving = false;
        OnHabitatVacated?.Invoke(habitat);
    }

    private void UpdateBonus()
    {
        float sum = 0f;
        foreach (Habitat habitat in _inhabited) sum += habitat.WellnessBonus;
        float bonus = Mathf.Clamp(sum, 0f, Mathf.Max(0f, _settings.maxHabitatBonus));
        if (Mathf.Approximately(bonus, WellnessBonus)) return;
        WellnessBonus = bonus;
        OnWellnessBonusChanged?.Invoke(bonus);
    }

    private static Habitat Find(List<Habitat> habitats, HabitatSpecies species, int anchorHandle)
    {
        for (int i = 0; i < habitats.Count; i++)
            if (habitats[i].Species == species && habitats[i].AnchorHandle == anchorHandle) return habitats[i];
        return null;
    }

    public List<HabitatProgress> Progress(Vector3 position, string hypotheticalDecorId = null,
                                         int ignoreHandle = HabitatRules.NoAnchor)
    {
        List<HabitatProgress> results = HabitatRules.Progress(_decor?.Placements, _settings, CurrentReefState,
            _categoryOf, _displayName, position, hypotheticalDecorId, ignoreHandle);
        foreach (HabitatProgress progress in results)
            if (progress.AnchorHandle > 0)
                progress.Existing = Find(_inhabited, progress.Species, progress.AnchorHandle) ??
                                    Find(_pending, progress.Species, progress.AnchorHandle);
        return results;
    }

    // Only what the collection needs; the habitats themselves follow from the saved decor.
    public void Capture(SaveGameData data)
    {
        data.habitatSpecies = new List<HabitatSpeciesSaveData>();
        foreach (HabitatSpecies species in (HabitatSpecies[])Enum.GetValues(typeof(HabitatSpecies)))
            if (_discovered.Contains(species))
                data.habitatSpecies.Add(new HabitatSpeciesSaveData(species, TimesMovedIn(species)));
    }

    public void Restore(SaveGameData data)
    {
        _discovered.Clear();
        _timesMovedIn.Clear();
        if (data.habitatSpecies != null)
            foreach (HabitatSpeciesSaveData entry in data.habitatSpecies)
            {
                if (entry == null || !Enum.IsDefined(typeof(HabitatSpecies), entry.species)) continue;
                _discovered.Add(entry.species);
                if (entry.timesMovedIn > 0) _timesMovedIn[entry.species] = TimesMovedIn(entry.species) + entry.timesMovedIn;
            }
        _instant = true;
        Evaluate();
        // Habitats the decor restored before this section came back stay discovered.
        foreach (Habitat habitat in _inhabited) _discovered.Add(habitat.Species);
    }
}
