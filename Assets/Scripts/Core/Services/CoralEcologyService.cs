using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class CoralEcologyService : ICoralEcologyService
{
    private readonly ICoralSeedlingService _seedlings;
    private readonly ITrashCollectionService _trash;
    // Pieces a coral is dissolving right now — never handed to a second coral.
    private readonly HashSet<int> _reserved = new HashSet<int>();

    public CoralEcologySettings Settings { get; }
    public event Action<PlantedCoral> OnHarvestableChanged;
    public event Action<CoralHarvest> OnHarvested;

    public CoralEcologyService(CoralEcologySettings settings, ICoralSeedlingService seedlings,
                               ITrashCollectionService trash = null)
    {
        Settings = settings ?? CoralEcologySettings.CreateDefault();
        _seedlings = seedlings;
        _trash = trash;
    }

    public int StashCapacity(CoralType type) => Settings.StashCapacity(type);

    public void Tick(float deltaTime, IReadOnlyList<PlantedCoral> corals, IReadOnlyList<EcologyTrash> trash,
                     List<DecomposeOrder> orders)
    {
        if (corals == null) return;
        foreach (PlantedCoral coral in corals)
        {
            if (coral == null || !coral.IsGrown) continue;
            CoralEcologyEntry entry = Settings.Find(coral.Type);
            if (entry == null) continue;

            // Progress saved at the old cap (version 2 files) becomes a seed once there is room for it.
            if (FormSeeds(coral, entry)) OnHarvestableChanged?.Invoke(coral);

            // Spread the first searches of many corals (e.g. after loading) over one retry interval.
            if (!coral.EcologyStarted)
            {
                coral.EcologyStarted = true;
                coral.NextCheckIn = TickStagger.FirstDelay(coral.Id, Settings.searchRetrySeconds);
            }
            if (coral.DecomposingTrashKey >= 0) continue;
            coral.NextCheckIn -= deltaTime;
            if (coral.NextCheckIn > 0f) continue;

            // Full: paused until harvested; looks again right after (no search while full, so this is cheap).
            if (!CoralDecomposition.HasStashRoom(coral, StashCapacity(coral.Type)))
            {
                coral.NextCheckIn = 0f;
                continue;
            }

            int target = CoralDecomposition.FindTarget(coral.Position, entry, trash, _reserved);
            if (target < 0)
            {
                coral.NextCheckIn = Settings.searchRetrySeconds;
                continue;
            }
            EcologyTrash piece = trash[target];
            _reserved.Add(piece.Key);
            coral.DecomposingTrashKey = piece.Key;
            coral.DecomposingTrashId = piece.TrashId;
            coral.NextCheckIn = entry.secondsPerPiece;
            orders?.Add(new DecomposeOrder(coral, piece.Key, piece.TrashId, Settings.dissolveSeconds));
        }
    }

    // Only the piece this coral reserved counts. The stash never overflows: a piece is only reserved while there
    // is room. At the seed maximum the seed progress pauses — the coral keeps cleaning and filling its stash.
    public void CompleteDecompose(PlantedCoral coral, int trashKey)
    {
        _reserved.Remove(trashKey);
        if (coral == null || coral.DecomposingTrashKey != trashKey) return;
        string trashId = coral.DecomposingTrashId;
        coral.DecomposingTrashKey = -1;
        coral.DecomposingTrashId = null;
        CoralEcologyEntry entry = Settings.Find(coral.Type);
        if (entry == null) return;

        if (CoralDecomposition.HasStashRoom(coral, StashCapacity(coral.Type))) coral.AddToStash(trashId);
        if (coral.SeedCount < entry.maxSeeds) coral.DecomposedPieces++;
        FormSeeds(coral, entry);
        OnHarvestableChanged?.Invoke(coral);
    }

    public void CancelDecompose(PlantedCoral coral, int trashKey)
    {
        _reserved.Remove(trashKey);
        if (coral == null || coral.DecomposingTrashKey != trashKey) return;
        coral.DecomposingTrashKey = -1;
        coral.DecomposingTrashId = null;
    }

    public CoralHarvest Harvest(PlantedCoral coral)
    {
        if (coral == null || !coral.HasHarvest) return CoralHarvest.Empty;

        var pieces = new List<HarvestedTrash>(coral.Stash.Count);
        foreach (KeyValuePair<string, int> pair in coral.Stash)
            if (pair.Value > 0) pieces.Add(new HarvestedTrash(pair.Key, pair.Value));
        var harvest = new CoralHarvest(coral, coral.Type, pieces, coral.SeedCount);
        coral.ClearHarvest();

        foreach (HarvestedTrash piece in pieces) _trash?.AddHeld(piece.TrashId, piece.Amount);
        if (harvest.Seeds > 0) _seedlings?.Add(coral.Type, harvest.Seeds);

        OnHarvestableChanged?.Invoke(coral);
        OnHarvested?.Invoke(harvest);
        return harvest;
    }

    private static bool FormSeeds(PlantedCoral coral, CoralEcologyEntry entry)
    {
        bool formed = false;
        while (CoralDecomposition.IsSeedDue(coral, entry))
        {
            coral.DecomposedPieces -= entry.piecesPerSeed;
            coral.SeedCount++;
            formed = true;
        }
        if (coral.SeedCount >= entry.maxSeeds)
            coral.DecomposedPieces = Mathf.Min(coral.DecomposedPieces, entry.piecesPerSeed - 1);
        return formed;
    }
}
