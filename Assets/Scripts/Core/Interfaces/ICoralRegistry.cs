using System;
using System.Collections.Generic;

// Read side of the coral spawner: every living coral, whether spawned by the game or planted by the player.
public interface ICoralRegistry
{
    IReadOnlyList<CoralSite> Corals { get; }
    event Action OnCoralsChanged;
}
