using System;
using System.Collections.Generic;

// Decomposition, harvest stash and seeds of grown corals as rules over plain data; CoralEcologyDirector feeds it
// the planted corals and the lying trash and carries out what it decides (dissolve a piece, show the harvest glow).
public interface ICoralEcologyService
{
    CoralEcologySettings Settings { get; }
    // The stash or the seeds of a coral changed (decomposed piece, new seed, harvest) — glow and hints follow it.
    event Action<PlantedCoral> OnHarvestableChanged;
    // A harvest paid something out (never fired for an empty harvest).
    event Action<CoralHarvest> OnHarvested;

    // Fills orders (pieces to dissolve now). Grown corals with a full stash take no new piece.
    void Tick(float deltaTime, IReadOnlyList<PlantedCoral> corals, IReadOnlyList<EcologyTrash> trash,
              List<DecomposeOrder> orders);
    // The reserved piece dissolved: it goes into the coral's stash and counts towards the next seed.
    void CompleteDecompose(PlantedCoral coral, int trashKey);
    // The piece vanished another way before it dissolved: nothing counts.
    void CancelDecompose(PlantedCoral coral, int trashKey);
    int StashCapacity(CoralType type);
    // Pays the stash out as trash stock (ITrashCollectionService.AddHeld — no statistic, no quest progress) and the
    // seeds as seedlings of the coral's type, then empties both. Nothing to harvest → CoralHarvest.Empty, no event.
    CoralHarvest Harvest(PlantedCoral coral);
}
