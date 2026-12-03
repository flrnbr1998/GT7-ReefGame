using System;
using System.Collections.Generic;
using UnityEngine;

// What one coral type does once grown: which trash sorts it decomposes around itself, how fast, how many
// decomposed pieces become one seed and how many pieces it holds for the harvest.
[Serializable]
public class CoralEcologyEntry
{
    public CoralType coralType;
    [Tooltip("trashIds this coral decomposes (TrashId.Matches, case-insensitive).")]
    public List<string> trashIds = new List<string>();
    [Tooltip("Horizontal radius around the coral (m).")]
    [Min(1f)] public float radius = 14f;
    [Tooltip("Seconds between two decomposed pieces (the dissolve itself takes CoralEcologySettings.dissolveSeconds).")]
    [Min(1f)] public float secondsPerPiece = 20f;
    [Min(1)] public int piecesPerSeed = 3;
    [Tooltip("Seeds the coral holds at most until harvested; at the maximum the seed progress pauses.")]
    [Min(1)] public int maxSeeds = 2;
    [Tooltip("Decomposed pieces the coral holds for the harvest. Full = it takes no new piece until harvested.")]
    [Min(1)] public int stashCapacity = CoralEcologySettings.DefaultStashCapacity;
    [Tooltip("Seeds, decompose puff and the harvest glow.")]
    public Color seedColor = Color.white;

    public CoralEcologyEntry() { }

    public CoralEcologyEntry(CoralType coralType, float radius, float secondsPerPiece, int piecesPerSeed, int maxSeeds,
                             int stashCapacity, Color seedColor, params string[] trashIds)
    {
        this.stashCapacity = stashCapacity;
        this.coralType = coralType;
        this.radius = radius;
        this.secondsPerPiece = secondsPerPiece;
        this.piecesPerSeed = piecesPerSeed;
        this.maxSeeds = maxSeeds;
        this.seedColor = seedColor;
        this.trashIds = new List<string>(trashIds);
    }

    public bool Decomposes(string trashId)
    {
        if (trashIds == null) return false;
        foreach (string id in trashIds)
            if (TrashId.Matches(id, trashId)) return true;
        return false;
    }
}

[Serializable]
public class CoralEcologySettings
{
    public List<CoralEcologyEntry> corals = new List<CoralEcologyEntry>();
    [Tooltip("How long a piece takes to dissolve visibly (s).")]
    [Min(0.1f)] public float dissolveSeconds = 4f;
    [Tooltip("A grown coral without a target in range looks again after this long (s).")]
    [Min(0.1f)] public float searchRetrySeconds = 3f;
    [Tooltip("How often the ecology director ticks the rules (s).")]
    [Min(0.02f)] public float tickInterval = 0.25f;
    [Tooltip("Share of spawned trash the current carries to a grown coral, per grown coral …")]
    [Range(0f, 1f)] public float catchSharePerCoral = 0.03f;
    [Tooltip("… up to this share of all spawns. The rest spawns anywhere on the reef.")]
    [Range(0f, 1f)] public float maxCatchShare = 0.35f;
    [Tooltip("Particles on corals with something to harvest (CoralHarvestGlow).")]
    public CoralHarvestGlowSettings harvestGlow = new CoralHarvestGlowSettings();
    [Tooltip("Planning view (H), radius at the plant cursor and decompose stream (CoralPlanning).")]
    public CoralPlanningSettings planning = new CoralPlanningSettings();

    public const int DefaultStashCapacity = 6;

    public CoralEcologyEntry Find(CoralType type)
    {
        if (corals == null) return null;
        foreach (CoralEcologyEntry entry in corals)
            if (entry != null && entry.coralType == type) return entry;
        return null;
    }

    // Assets from before the stash (field missing → 0) fall back to the default of the type.
    public int StashCapacity(CoralType type)
    {
        CoralEcologyEntry entry = Find(type);
        if (entry != null && entry.stashCapacity > 0) return entry.stashCapacity;
        return DefaultStashCapacityFor(type);
    }

    public static int DefaultStashCapacityFor(CoralType type)
    {
        CoralEcologyEntry entry = CreateDefault().Find(type);
        return entry != null && entry.stashCapacity > 0 ? entry.stashCapacity : DefaultStashCapacity;
    }

    // Each coral eats a sort that spawns in Riff.unity (TrashSpawnConfig); stuhl and tisch stay for the player.
    public static CoralEcologySettings CreateDefault() => new CoralEcologySettings
    {
        corals = new List<CoralEcologyEntry>
        {
            new CoralEcologyEntry(CoralType.BubbleCoral,   14f, 15f, 2, 2, 6, new Color(1f, 0.55f, 0.75f), "strohhalm"),
            new CoralEcologyEntry(CoralType.RandomCoral,   14f, 18f, 3, 2, 6, new Color(1f, 0.62f, 0.25f), "becher"),
            new CoralEcologyEntry(CoralType.TreeCoral,     16f, 20f, 3, 2, 6, new Color(0.75f, 0.45f, 1f), "random"),
            new CoralEcologyEntry(CoralType.StaghornCoral, 18f, 25f, 3, 2, 6, new Color(0.85f, 0.95f, 0.4f), "absperrung", "pylon"),
            new CoralEcologyEntry(CoralType.RedCoral,      20f, 30f, 4, 2, 4, new Color(1f, 0.25f, 0.25f), "fass"),
        },
    };
}

// Decomposition, harvest stash and seeds of grown corals (Riff → Setup Coral Ecology). Without the asset: CreateDefault + warning.
[CreateAssetMenu(fileName = "CoralEcologyConfig", menuName = "Riff/Coral Ecology Config")]
public class CoralEcologyConfig : ScriptableObject
{
    public CoralEcologySettings settings = CoralEcologySettings.CreateDefault();

    public static CoralEcologySettings SettingsOrDefault(CoralEcologyConfig config) =>
        config != null && config.settings != null ? config.settings : CoralEcologySettings.CreateDefault();
}
