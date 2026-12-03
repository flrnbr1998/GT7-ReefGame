using System;
using System.Collections.Generic;
using UnityEngine;

// Decomposition and seeds of grown corals as rules over plain data; CoralEcologyDirector feeds it the planted
// corals and the lying trash and carries out what it decides (dissolve a piece, drop a seed capsule).
public interface ICoralEcologyService
{
    CoralEcologySettings Settings { get; }
    // (coral, seed position) — a capsule was picked up and paid out as one seedling of the coral's type.
    event Action<PlantedCoral, Vector3> OnSeedCollected;

    // Fills orders (pieces to dissolve now) and seedsDue (corals that have earned a seed and have room for it).
    void Tick(float deltaTime, IReadOnlyList<PlantedCoral> corals, IReadOnlyList<EcologyTrash> trash,
              List<DecomposeOrder> orders, List<PlantedCoral> seedsDue);
    void CompleteDecompose(PlantedCoral coral, int trashKey);
    // The piece vanished another way before it dissolved: no progress.
    void CancelDecompose(PlantedCoral coral, int trashKey);
    // Spends the seed progress and records the capsule; false when no seed is due.
    bool AddSeed(PlantedCoral coral, Vector3 position);
    bool CollectSeed(PlantedCoral coral, Vector3 position);
}
