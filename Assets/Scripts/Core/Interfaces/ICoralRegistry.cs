using System;
using System.Collections.Generic;

// Read side of the coral repository: every living coral (planted by the player or restored from a save).
// Decor corals are not in here — they never count for wellness.
public interface ICoralRegistry
{
    IReadOnlyList<CoralSite> Corals { get; }
    // Same corals with their ecology state (grown, seed progress, seeds and harvest stash).
    IReadOnlyList<PlantedCoral> Planted { get; }
    event Action OnCoralsChanged;
}
