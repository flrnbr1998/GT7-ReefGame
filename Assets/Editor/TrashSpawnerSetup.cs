using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Riff → Setup Trash Spawner (after Riff → Setup Trash Collection, which sets the trashIds):
//   • Assets/Settings/TrashSpawnConfig.asset — one sort per TrashCollectionSetup.TrashTypes entry with its prefabs.
//     An existing asset keeps its weights and placement settings; only the prefab lists are refreshed and
//     missing sorts are added with the default weight.
//   • moves the TrashSpawnerScript from the player (FishPlayer) to its own scene object "TrashSpawnSystem",
//     keeps its prefab list as fallback, assigns config + player. GameLifetimeScope finds it in the hierarchy.
public static class TrashSpawnerSetup
{
    private const string ConfigPath = "Assets/Settings/TrashSpawnConfig.asset";
    private const string CatalogPath = "Assets/Settings/TrashCatalog.asset";
    private const string SystemName = "TrashSpawnSystem";

    // Small plastic is common, barrels medium, furniture and road gear rare. Kept below ~1.75× the average
    // share so the common sorts do not count as a permanent "trash flood" for procedural quests.
    private static readonly Dictionary<string, float> _defaultWeights = new Dictionary<string, float>
    {
        { "becher", 3f },
        { "strohhalm", 3f },
        { "random", 3f },
        { "fass", 2f },
        { "pylon", 1f },
        { "absperrung", 1f },
        { "stuhl", 1f },
        { "tisch", 0.7f },
    };
    private const float UnknownSortWeight = 1f;

    private static readonly List<string> _report = new List<string>();

    [MenuItem("Riff/Setup Trash Spawner")]
    public static void Setup()
    {
        _report.Clear();
        TrashSpawnConfig config = SetupConfig();
        SetupScene(config);

        var catalog = AssetDatabase.LoadAssetAtPath<TrashCatalog>(CatalogPath);
        if (catalog != null) TrashCollectionSetup.WarnAboutUnidentifiedSpawnedTrash(catalog);
        else _report.Add("no TrashCatalog — run Riff → Setup Trash Collection first");

        Debug.Log($"[TrashSpawnerSetup]\n  {string.Join("\n  ", _report)}\n  Save the scene with Ctrl+S.", config);
    }

    private static TrashSpawnConfig SetupConfig()
    {
        var config = AssetDatabase.LoadAssetAtPath<TrashSpawnConfig>(ConfigPath);
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<TrashSpawnConfig>();
            AssetDatabase.CreateAsset(config, ConfigPath);
            _report.Add($"{ConfigPath} created");
        }
        else
        {
            _report.Add($"{ConfigPath} kept (weights + placement unchanged)");
        }
        if (config.sorts == null) config.sorts = new List<TrashSpawnSort>();

        foreach (var (trashId, _, prefabPaths) in TrashCollectionSetup.TrashTypes)
        {
            TrashSpawnSort sort = config.FindSort(trashId);
            if (sort == null)
            {
                sort = new TrashSpawnSort
                {
                    trashId = trashId,
                    weight = _defaultWeights.TryGetValue(trashId, out float weight) ? weight : UnknownSortWeight,
                };
                config.sorts.Add(sort);
                _report.Add($"sort '{trashId}' added, weight {sort.weight}");
            }

            sort.trashId = trashId;
            sort.prefabs = new List<GameObject>();
            foreach (string path in prefabPaths)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    Debug.LogWarning($"[TrashSpawnerSetup] Prefab not found: {path}");
                    continue;
                }
                if (!HasTrashId(prefab, trashId))
                {
                    Debug.LogWarning($"[TrashSpawnerSetup] {prefab.name} has no TrashPickupHandler with trashId '{trashId}' — " +
                                     "run Riff → Setup Trash Collection first. Not spawned.", prefab);
                    continue;
                }
                sort.prefabs.Add(prefab);
            }
            _report.Add($"sort '{trashId}': {sort.prefabs.Count} prefab(s), weight {sort.weight}");
        }

        EditorUtility.SetDirty(config);
        AssetDatabase.SaveAssets();
        return config;
    }

    private static bool HasTrashId(GameObject prefab, string trashId)
    {
        foreach (TrashPickupHandler handler in prefab.GetComponentsInChildren<TrashPickupHandler>(true))
            if (TrashId.Matches(handler.TrashId, trashId)) return true;
        return false;
    }

    private static void SetupScene(TrashSpawnConfig config)
    {
        TrashSpawnerScript[] existing = Object.FindObjectsOfType<TrashSpawnerScript>(true);
        GameObject system = FindSceneRoot(SystemName);

        TrashSpawnerScript target = null;
        if (system != null) target = system.GetComponent<TrashSpawnerScript>();

        var fallback = new List<GameObject>();
        foreach (TrashSpawnerScript spawner in existing)
        {
            if (spawner == target) continue;
            if (spawner.objectsToSpawn != null)
                foreach (GameObject prefab in spawner.objectsToSpawn)
                    if (prefab != null && !fallback.Contains(prefab)) fallback.Add(prefab);

            if (PrefabUtility.IsPartOfPrefabInstance(spawner) && !PrefabUtility.IsAddedComponentOverride(spawner))
            {
                Debug.LogWarning($"[TrashSpawnerSetup] {spawner.name} carries the spawner from its prefab — remove it there by hand, " +
                                 "the scope needs exactly one TrashSpawnerScript.", spawner);
                continue;
            }
            string owner = spawner.gameObject.name;
            EditorSceneManager.MarkSceneDirty(spawner.gameObject.scene);
            Undo.DestroyObjectImmediate(spawner);
            _report.Add($"TrashSpawnerScript removed from {owner}");
        }

        if (system == null)
        {
            system = new GameObject(SystemName);
            Undo.RegisterCreatedObjectUndo(system, "Create Trash Spawn System");
            _report.Add($"{SystemName} created");
        }
        if (target == null)
        {
            target = Undo.AddComponent<TrashSpawnerScript>(system);
            _report.Add($"TrashSpawnerScript added to {SystemName}");
        }
        else
        {
            _report.Add($"{SystemName} reused");
        }

        var serialized = new SerializedObject(target);
        serialized.FindProperty("_config").objectReferenceValue = config;

        PlayerController player = Object.FindObjectOfType<PlayerController>(true);
        if (player != null) serialized.FindProperty("_player").objectReferenceValue = player.transform;
        else _report.Add("no PlayerController in the scene — the spawner falls back to the object tagged Player");

        SerializedProperty fallbackProperty = serialized.FindProperty("objectsToSpawn");
        if (fallback.Count > 0 && fallbackProperty.arraySize == 0)
        {
            fallbackProperty.arraySize = fallback.Count;
            for (int i = 0; i < fallback.Count; i++)
                fallbackProperty.GetArrayElementAtIndex(i).objectReferenceValue = fallback[i];
            _report.Add($"old prefab list ({fallback.Count}) kept as fallback");
        }
        serialized.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(system.scene);
    }

    private static GameObject FindSceneRoot(string name)
    {
        foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
            if (root.name == name) return root;
        return null;
    }
}
