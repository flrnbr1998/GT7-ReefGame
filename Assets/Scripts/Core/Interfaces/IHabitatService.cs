using System;
using System.Collections.Generic;
using UnityEngine;

// Habitats formed by placed decor (HabitatRules) and their residents' move-in/move-out timers. Derived from the decor,
// so only the discovered species and the move-in counts are saved.
public interface IHabitatService
{
    // Inhabited habitats (including those already counting down to leave, IsLeaving).
    IReadOnlyList<Habitat> Habitats { get; }
    // Recipe holds, residents not moved in yet (MoveInRemaining counts down).
    IReadOnlyList<Habitat> Pending { get; }
    // Sum of the inhabited habitats' bonuses, capped at HabitatRuleSettings.maxHabitatBonus.
    float WellnessBonus { get; }
    HabitatRuleSettings Settings { get; }

    bool IsDiscovered(HabitatSpecies species);
    // Real move-ins only; habitats that come back with a loaded save do not count.
    int TimesMovedIn(HabitatSpecies species);

    // restored = came back with a loaded save: place the residents at once, no move-in animation, no announcement.
    event Action<Habitat, bool> OnHabitatInhabited;
    event Action<Habitat> OnHabitatVacated;
    // Center, anchor or contributing decor of an inhabited habitat changed (the anchor was moved, decor added …).
    event Action<Habitat> OnHabitatMoved;
    // A pending habitat appeared, its recipe broke before the move-in, or an inhabited one started/stopped leaving.
    event Action OnPendingChanged;
    // First move-in of a species ever (not fired for species that come back with a save).
    event Action<HabitatSpecies> OnSpeciesDiscovered;
    event Action<float> OnWellnessBonusChanged;

    // Advances the timers; re-evaluates the recipes only after decor or reef-state changes.
    void Tick(float deltaTime);

    // What each species still needs at position, optionally with one more piece of hypotheticalDecorId set down
    // there and without the record ignoreHandle (the piece being carried). See HabitatRules.Progress.
    List<HabitatProgress> Progress(Vector3 position, string hypotheticalDecorId = null, int ignoreHandle = HabitatRules.NoAnchor);
}
