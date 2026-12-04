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
        int best = -1;
        float bestSqr = float.PositiveInfinity;
        for (int i = 0; i < trash.Count; i++)
        {
            EcologyTrash piece = trash[i];
            if (piece.Busy || (reserved != null && reserved.Contains(piece.Key))) continue;
            if (!InReach(coralPosition, entry, piece.TrashId, piece.Position, out float sqr) || sqr >= bestSqr) continue;
            bestSqr = sqr;
            best = i;
        }
        return best;
    }

    // The one reach rule of a coral: it decomposes the sort and the piece lies within its horizontal radius.
    public static bool InReach(Vector3 coralPosition, CoralEcologyEntry entry, string trashId, Vector3 piecePosition,
                               out float horizontalSqr)
    {
        horizontalSqr = float.PositiveInfinity;
        if (entry == null || !entry.Decomposes(trashId)) return false;
        float dx = piecePosition.x - coralPosition.x;
        float dz = piecePosition.z - coralPosition.z;
        horizontalSqr = dx * dx + dz * dz;
        return horizontalSqr <= entry.radius * entry.radius;
    }

    // The grown coral that will decompose this piece (nearest of those in reach), -1 when none will — what the
    // planning view marks. A busy piece belongs to nobody.
    public static int FindCoralFor(EcologyTrash piece, IReadOnlyList<PlantedCoral> corals, CoralEcologySettings settings)
    {
        if (piece.Busy || corals == null || settings == null) return -1;
        int best = -1;
        float bestSqr = float.PositiveInfinity;
        for (int i = 0; i < corals.Count; i++)
        {
            PlantedCoral coral = corals[i];
            if (coral == null || !coral.IsGrown) continue;
            if (!InReach(coral.Position, settings.Find(coral.Type), piece.TrashId, piece.Position, out float sqr) ||
                sqr >= bestSqr) continue;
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
