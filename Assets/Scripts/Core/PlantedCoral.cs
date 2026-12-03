using System.Collections.Generic;
using UnityEngine;

// One living coral of the reef with its ecology state: what it has decomposed towards the next seed and the seed
// capsules lying next to it. Owned by the coral repository (TerrainSpawner), driven by CoralEcologyService.
public sealed class PlantedCoral
{
    public int Id { get; }
    public CoralType Type { get; }
    public Vector3 Position { get; }
    // L-system finished (or a coral without one); only grown corals decompose trash.
    public bool IsGrown { get; set; }

    // Decomposed pieces towards the next seed, capped at the seed cost while the seed maximum is reached.
    public int DecomposedPieces { get; set; }
    public List<Vector3> Seeds { get; } = new List<Vector3>();

    // Runtime only: the piece being decomposed (-1 = none) and the time until the next search.
    public int DecomposingTrashKey { get; set; } = -1;
    public float NextCheckIn { get; set; }
    public bool EcologyStarted { get; set; }

    public PlantedCoral(int id, CoralType type, Vector3 position)
    {
        Id = id;
        Type = type;
        Position = position;
    }

    public CoralSaveData ToSave(int prefabIndex, Quaternion rotation) => new CoralSaveData
    {
        prefabIndex = prefabIndex,
        type = Type,
        position = Position,
        rotation = rotation,
        decomposed = DecomposedPieces,
        seeds = new List<Vector3>(Seeds),
    };

    // Ecology part of a saved coral; position and type come from the constructor.
    public void ApplySave(CoralSaveData saved)
    {
        if (saved == null) return;
        DecomposedPieces = Mathf.Max(0, saved.decomposed);
        Seeds.Clear();
        if (saved.seeds != null) Seeds.AddRange(saved.seeds);
    }
}
