using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Riff → Setup Coral Ecology (idempotent):
//   • Assets/Settings/CoralEcologyConfig.asset with the default sorts/times (an existing asset is kept, entries for
//     coral types it lacks are added, a missing/0 stashCapacity gets the type's default, a missing harvest glow
//     gets the defaults, so do missing planning-view settings — all other tuning stays) → GameLifetimeScope._coralEcologyConfig
//   • TerrainSpawner.corals: prefabs without an L-system (CoralGrowthBase) are removed — the Plattenkoralle Variant
//     is a decor coral now (Riff → Setup Decor Corals); the save stores prefab indices, so only trailing entries
//     may go without shifting the others, a middle one is reported instead
//   • warns when the seedling start stock is not empty (a new game starts with none)
public static class CoralEcologySetup
{
    public const string ConfigPath = "Assets/Settings/CoralEcologyConfig.asset";
    private const string SeedlingConfigPath = "Assets/Settings/CoralSeedlingConfig.asset";

    [MenuItem("Riff/Setup Coral Ecology")]
    public static void Setup()
    {
        var report = new List<string>();
        CoralEcologyConfig config = LoadOrCreateConfig(report);
        report.Add(AssignToScope(config));
        CleanSpawnerPrefabs(report);
        CheckSeedlingStartStock(report);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[CoralEcologySetup] Done. Next: Riff → Setup Decor Corals, Riff → Setup Reef Trade, save the scene.\n  " +
                  string.Join("\n  ", report));
    }

    private static CoralEcologyConfig LoadOrCreateConfig(List<string> report)
    {
        var config = AssetDatabase.LoadAssetAtPath<CoralEcologyConfig>(ConfigPath);
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<CoralEcologyConfig>();
            config.settings = CoralEcologySettings.CreateDefault();
            AssetDatabase.CreateAsset(config, ConfigPath);
            report.Add($"{ConfigPath} created");
            return config;
        }

        if (config.settings == null) config.settings = CoralEcologySettings.CreateDefault();
        if (config.settings.corals == null) config.settings.corals = new List<CoralEcologyEntry>();
        foreach (CoralEcologyEntry entry in CoralEcologySettings.CreateDefault().corals)
        {
            if (config.settings.Find(entry.coralType) != null) continue;
            config.settings.corals.Add(entry);
            report.Add($"{ConfigPath}: {entry.coralType} added with defaults");
        }
        // Unity fills a field missing from the asset with its initializer (6), so "missing" is read from the file.
        bool stashMissing = !System.IO.File.ReadAllText(ConfigPath).Contains("stashCapacity:");
        foreach (CoralEcologyEntry entry in config.settings.corals)
        {
            if (entry == null || (!stashMissing && entry.stashCapacity > 0)) continue;
            entry.stashCapacity = CoralEcologySettings.DefaultStashCapacityFor(entry.coralType);
            report.Add($"{ConfigPath}: {entry.coralType} stashCapacity set to {entry.stashCapacity}");
        }
        if (config.settings.harvestGlow == null)
        {
            config.settings.harvestGlow = new CoralHarvestGlowSettings();
            report.Add($"{ConfigPath}: harvest glow added with defaults");
        }
        if (config.settings.planning == null || !System.IO.File.ReadAllText(ConfigPath).Contains("planning:"))
        {
            config.settings.planning ??= new CoralPlanningSettings();
            report.Add($"{ConfigPath}: planning view (H) settings added with defaults");
        }
        EditorUtility.SetDirty(config);
        report.Add($"{ConfigPath} kept ({config.settings.corals.Count} coral types)");
        return config;
    }

    private static string AssignToScope(CoralEcologyConfig config)
    {
        GameLifetimeScope scope = Object.FindObjectOfType<GameLifetimeScope>(true);
        if (scope == null) return "no GameLifetimeScope in the scene — config not assigned (open Riff.unity)";
        var serialized = new SerializedObject(scope);
        serialized.FindProperty("_coralEcologyConfig").objectReferenceValue = config;
        serialized.ApplyModifiedProperties();
        return "config assigned to GameLifetimeScope._coralEcologyConfig";
    }

    private static void CleanSpawnerPrefabs(List<string> report)
    {
        TerrainSpawner spawner = Object.FindObjectOfType<TerrainSpawner>(true);
        if (spawner == null)
        {
            report.Add("no TerrainSpawner in the scene (open Riff.unity)");
            return;
        }
        var corals = new List<GameObject>(spawner.corals ?? new GameObject[0]);
        bool changed = false;
        while (corals.Count > 0 && !IsGrowingCoral(corals[corals.Count - 1]))
        {
            GameObject removed = corals[corals.Count - 1];
            corals.RemoveAt(corals.Count - 1);
            report.Add($"TerrainSpawner.corals: removed {(removed != null ? removed.name : "empty slot")} (no L-system — decor now)");
            changed = true;
        }
        for (int i = 0; i < corals.Count; i++)
            if (!IsGrowingCoral(corals[i]))
                report.Add($"TerrainSpawner.corals[{i}] {corals[i]?.name} has no L-system but is not last — kept, " +
                           "removing it would shift the prefab indices stored in save games");
        if (!changed) return;
        Undo.RecordObject(spawner, "Remove decor prefabs from TerrainSpawner");
        spawner.corals = corals.ToArray();
        EditorUtility.SetDirty(spawner);
    }

    private static bool IsGrowingCoral(GameObject prefab) =>
        prefab != null && prefab.GetComponentInChildren<CoralGrowthBase>(true) != null;

    private static void CheckSeedlingStartStock(List<string> report)
    {
        var seedlings = AssetDatabase.LoadAssetAtPath<CoralSeedlingConfig>(SeedlingConfigPath);
        if (seedlings == null || seedlings.startStock == null || seedlings.startStock.Count == 0) return;
        int total = 0;
        foreach (SeedlingStock stock in seedlings.startStock) total += stock.amount;
        if (total > 0)
            report.Add($"WARNING {SeedlingConfigPath} still gives {total} start seedlings — a new game should start " +
                       "with none (clear startStock unless intended)");
    }
}
