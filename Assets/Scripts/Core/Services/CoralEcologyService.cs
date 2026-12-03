using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class CoralEcologyService : ICoralEcologyService
{
    private readonly ICoralSeedlingService _seedlings;
    // Pieces a coral is dissolving right now — never handed to a second coral.
    private readonly HashSet<int> _reserved = new HashSet<int>();

    public CoralEcologySettings Settings { get; }
    public event Action<PlantedCoral, Vector3> OnSeedCollected;

    public CoralEcologyService(CoralEcologySettings settings, ICoralSeedlingService seedlings)
    {
        Settings = settings ?? CoralEcologySettings.CreateDefault();
        _seedlings = seedlings;
    }

    public void Tick(float deltaTime, IReadOnlyList<PlantedCoral> corals, IReadOnlyList<EcologyTrash> trash,
                     List<DecomposeOrder> orders, List<PlantedCoral> seedsDue)
    {
        if (corals == null) return;
        foreach (PlantedCoral coral in corals)
        {
            if (coral == null || !coral.IsGrown) continue;
            CoralEcologyEntry entry = Settings.Find(coral.Type);
            if (entry == null) continue;

            if (CoralDecomposition.IsSeedDue(coral, entry)) seedsDue?.Add(coral);

            // Spread the first searches of many corals (e.g. after loading) over one retry interval.
            if (!coral.EcologyStarted)
            {
                coral.EcologyStarted = true;
                coral.NextCheckIn = TickStagger.FirstDelay(coral.Id, Settings.searchRetrySeconds);
            }
            if (coral.DecomposingTrashKey >= 0) continue;
            coral.NextCheckIn -= deltaTime;
            if (coral.NextCheckIn > 0f) continue;

            int target = CoralDecomposition.FindTarget(coral.Position, entry, trash, _reserved);
            if (target < 0)
            {
                coral.NextCheckIn = Settings.searchRetrySeconds;
                continue;
            }
            int key = trash[target].Key;
            _reserved.Add(key);
            coral.DecomposingTrashKey = key;
            coral.NextCheckIn = entry.secondsPerPiece;
            orders?.Add(new DecomposeOrder(coral, key, Settings.dissolveSeconds));
        }
    }

    // At the seed maximum the progress stays full (paused) — the coral keeps cleaning its surroundings.
    public void CompleteDecompose(PlantedCoral coral, int trashKey)
    {
        _reserved.Remove(trashKey);
        if (coral == null) return;
        if (coral.DecomposingTrashKey == trashKey) coral.DecomposingTrashKey = -1;
        CoralEcologyEntry entry = Settings.Find(coral.Type);
        if (entry == null) return;
        coral.DecomposedPieces = Mathf.Min(coral.DecomposedPieces + 1, entry.piecesPerSeed);
    }

    public void CancelDecompose(PlantedCoral coral, int trashKey)
    {
        _reserved.Remove(trashKey);
        if (coral != null && coral.DecomposingTrashKey == trashKey) coral.DecomposingTrashKey = -1;
    }

    public bool AddSeed(PlantedCoral coral, Vector3 position)
    {
        CoralEcologyEntry entry = coral != null ? Settings.Find(coral.Type) : null;
        if (!CoralDecomposition.IsSeedDue(coral, entry)) return false;
        coral.DecomposedPieces -= entry.piecesPerSeed;
        coral.Seeds.Add(position);
        return true;
    }

    public bool CollectSeed(PlantedCoral coral, Vector3 position)
    {
        if (coral == null) return false;
        int index = NearestSeed(coral, position);
        if (index < 0) return false;
        Vector3 seed = coral.Seeds[index];
        coral.Seeds.RemoveAt(index);
        _seedlings?.Add(coral.Type, 1);
        OnSeedCollected?.Invoke(coral, seed);
        return true;
    }

    private static int NearestSeed(PlantedCoral coral, Vector3 position)
    {
        const float MatchDistanceSqr = 0.25f;
        int best = -1;
        float bestSqr = MatchDistanceSqr;
        for (int i = 0; i < coral.Seeds.Count; i++)
        {
            float sqr = (coral.Seeds[i] - position).sqrMagnitude;
            if (sqr > bestSqr) continue;
            bestSqr = sqr;
            best = i;
        }
        return best;
    }
}
