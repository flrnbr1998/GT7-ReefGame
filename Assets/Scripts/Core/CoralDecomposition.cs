using System.Collections.Generic;
using UnityEngine;

// A piece of lying trash as the decomposition rules see it. Key = stable id for this session (instance id).
public readonly struct EcologyTrash
{
    public readonly int Key;
    public readonly string TrashId;
    public readonly Vector3 Position;
    // Being collected or already dissolving: never a target.
    public readonly bool Busy;

    public EcologyTrash(int key, string trashId, Vector3 position, bool busy = false)
    {
        Key = key;
        TrashId = trashId;
        Position = position;
        Busy = busy;
    }
}

// A grown coral starts decomposing this piece now.
public readonly struct DecomposeOrder
{
    public readonly PlantedCoral Coral;
    public readonly int TrashKey;
    public readonly string TrashId;
    public readonly float Seconds;

    public DecomposeOrder(PlantedCoral coral, int trashKey, string trashId, float seconds)
    {
        Coral = coral;
        TrashKey = trashKey;
        TrashId = trashId;
        Seconds = seconds;
    }
}

// The rules of decomposition and seeds, without any scene: which piece a coral takes, when a seed is due, when the
// stash is full, how much spawned trash the current carries to grown corals.
public static class CoralDecomposition
{
    // Nearest matching, free piece within the coral's horizontal radius; -1 when there is none.
    public static int FindTarget(Vector3 coralPosition, CoralEcologyEntry entry, IReadOnlyList<EcologyTrash> trash,
                                 ICollection<int> reserved)
    {
        if (entry == null || trash == null) return -1;
        float radiusSqr = entry.radius * entry.radius;
        int best = -1;
        float bestSqr = float.PositiveInfinity;
        for (int i = 0; i < trash.Count; i++)
        {
            EcologyTrash piece = trash[i];
            if (piece.Busy || (reserved != null && reserved.Contains(piece.Key)) || !entry.Decomposes(piece.TrashId)) continue;
            float dx = piece.Position.x - coralPosition.x;
            float dz = piece.Position.z - coralPosition.z;
            float sqr = dx * dx + dz * dz;
            if (sqr > radiusSqr || sqr >= bestSqr) continue;
            bestSqr = sqr;
            best = i;
        }
        return best;
    }

    public static bool IsSeedDue(PlantedCoral coral, CoralEcologyEntry entry) =>
        coral != null && entry != null && coral.DecomposedPieces >= entry.piecesPerSeed && coral.SeedCount < entry.maxSeeds;

    // A coral only reserves a new piece while its stash has room for it (the piece lands there when dissolved).
    public static bool HasStashRoom(PlantedCoral coral, int capacity) =>
        coral != null && !coral.IsStashFull(capacity);

    public static float CatchShare(int grownCorals, CoralEcologySettings settings)
    {
        if (settings == null || grownCorals <= 0) return 0f;
        return Mathf.Clamp01(Mathf.Min(settings.maxCatchShare, grownCorals * settings.catchSharePerCoral));
    }

    // roll in [0, 1): one of the grown corals that decompose something, -1 when there is none.
    public static int PickCatchCoral(IReadOnlyList<PlantedCoral> corals, CoralEcologySettings settings, float roll)
    {
        if (corals == null || settings == null) return -1;
        int eligible = 0;
        foreach (PlantedCoral coral in corals)
            if (IsCatcher(coral, settings)) eligible++;
        if (eligible == 0) return -1;
        int pick = Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(roll) * eligible), 0, eligible - 1);
        for (int i = 0; i < corals.Count; i++)
        {
            if (!IsCatcher(corals[i], settings)) continue;
            if (pick-- == 0) return i;
        }
        return -1;
    }

    public static int CountGrown(IReadOnlyList<PlantedCoral> corals)
    {
        int count = 0;
        if (corals != null)
            foreach (PlantedCoral coral in corals)
                if (coral != null && coral.IsGrown) count++;
        return count;
    }

    private static bool IsCatcher(PlantedCoral coral, CoralEcologySettings settings)
    {
        CoralEcologyEntry entry = coral != null && coral.IsGrown ? settings.Find(coral.Type) : null;
        return entry != null && entry.trashIds != null && entry.trashIds.Count > 0;
    }
}
