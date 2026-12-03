using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

// Riff → Setup Save System (open Riff.unity first, save the scene afterwards):
//   • Assets/Resources/SaveGameConfig.asset (slots, autosave, scene names) — never overwritten
//   • Assets/Settings/QuestCatalog.asset with every story QuestDefinition, assigned to the GameLifetimeScope
//   • Assets/Resources/PlayerAnimalCatalog.asset (fish, crab, turtle, manta ray, shark) + portraits rendered to
//     Assets/Sprites/InventoryIcons/PlayerAnimal_<Animal>.png; existing entries keep their tuning
//   • Assets/Scenes/MainMenu.unity (camera, EventSystem, MainMenuLifetimeScope) if missing — prompt 04 builds its UI
//   • build settings: MainMenu first, then Riff, other scenes kept behind them
//   • removes the missing-script leftover of the deleted GameSessionController from the open scene
// Riff → Delete Dev Save removes the slot used when Riff.unity is played without the menu.
public static class SaveSystemSetup
{
    private const string ResourcesFolder = "Assets/Resources";
    private const string ConfigPath = ResourcesFolder + "/SaveGameConfig.asset";
    private const string AnimalCatalogPath = ResourcesFolder + "/PlayerAnimalCatalog.asset";
    private const string QuestCatalogPath = "Assets/Settings/QuestCatalog.asset";
    private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string GameScenePath = "Assets/Scenes/Riff.unity";
    private const string PortraitFolder = "Assets/Sprites/InventoryIcons";
    private const string FishPortraitPath = PortraitFolder + "/PlayerPortrait.png";
    private const int PortraitResolution = 256;

    private static readonly (PlayerAnimal animal, string modelPath, bool replaces, float size, float camera)[] Models =
    {
        (PlayerAnimal.Fish, "Assets/Art/Flocks/Fish/CGSoul/Emperor Angelfish/Prefab/EmperorAngelfish.prefab", false, 0.8f, 1f),
        (PlayerAnimal.Crab, "Assets/Art/Animals/dancing_crab_-_uca_mjoebergi/crab Variant.prefab", true, 0.8f, 1f),
        (PlayerAnimal.Turtle, "Assets/Art/Animals/turtle Variant.prefab", true, 1.4f, 1.2f),
        (PlayerAnimal.MantaRay, "Assets/Art/Animals/manta/manta/ray Variant.prefab", true, 2f, 1.5f),
        (PlayerAnimal.Shark, "Assets/Art/Animals/shark/model_9a_-_blacktip_shark/scene.gltf", true, 2f, 1.5f),
    };

    [MenuItem("Riff/Setup Save System")]
    public static void Setup()
    {
        var report = new List<string>();
        EnsureFolder(ResourcesFolder);

        if (AssetDatabase.LoadAssetAtPath<SaveGameConfig>(ConfigPath) == null)
        {
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<SaveGameConfig>(), ConfigPath);
            report.Add($"{ConfigPath} created");
        }
        else report.Add($"{ConfigPath} kept");

        QuestCatalog quests = BuildQuestCatalog(report);
        AssignQuestCatalog(quests, report);
        BuildAnimalCatalog(report);
        RemoveSessionLeftover(report);
        AssetDatabase.SaveAssets();

        EnsureMainMenuScene(report);
        UpdateBuildSettings(report);
        Debug.Log("[SaveSystemSetup]\n  " + string.Join("\n  ", report) + "\nSave the scene (Ctrl+S).");
    }

    [MenuItem("Riff/Delete Dev Save")]
    public static void DeleteDevSave()
    {
        string path = Path.Combine(Application.persistentDataPath, SaveGameConfig.LoadOrDefault().folderName,
                                   SaveGameService.DevSlotId + SaveGameService.FileExtension);
        if (!File.Exists(path))
        {
            Debug.Log($"[SaveSystemSetup] No dev save at {path}.");
            return;
        }
        File.Delete(path);
        Debug.Log($"[SaveSystemSetup] Dev save deleted ({path}). The next Play of Riff.unity starts fresh.");
    }

    // Rebuilt from scratch on every run: exactly the story quests some QuestDialog chain hands out, so quests nobody
    // gives (old test assets) drop out and a save holding their id is discarded on load. Also run by
    // Riff → Create Example Dialogs after it creates the turtle and manta ray chains.
    internal static QuestCatalog BuildQuestCatalog(List<string> report)
    {
        var catalog = AssetDatabase.LoadAssetAtPath<QuestCatalog>(QuestCatalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<QuestCatalog>();
            AssetDatabase.CreateAsset(catalog, QuestCatalogPath);
        }
        var given = new HashSet<QuestDefinition>();
        foreach (string guid in AssetDatabase.FindAssets("t:QuestDialog"))
        {
            var dialog = AssetDatabase.LoadAssetAtPath<QuestDialog>(AssetDatabase.GUIDToAssetPath(guid));
            if (dialog == null || dialog.quests == null) continue;
            foreach (QuestDefinition quest in dialog.quests)
                if (quest != null) given.Add(quest);
        }

        catalog.quests = new List<QuestDefinition>();
        var ids = new HashSet<string>();
        foreach (string guid in AssetDatabase.FindAssets("t:QuestDefinition"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var quest = AssetDatabase.LoadAssetAtPath<QuestDefinition>(path);
            if (quest == null || quest.origin != QuestOrigin.Story || string.IsNullOrEmpty(quest.questId)) continue;
            if (!given.Contains(quest))
            {
                report.Add($"  ! {path} (questId '{quest.questId}') is in no QuestDialog — left out of the catalog");
                continue;
            }
            if (!ids.Add(quest.questId))
            {
                report.Add($"  ! questId '{quest.questId}' used twice ({quest.name}) — only the first is restorable");
                continue;
            }
            catalog.quests.Add(quest);
        }
        catalog.quests.Sort((a, b) => string.CompareOrdinal(a.questId, b.questId));
        EditorUtility.SetDirty(catalog);
        report.Add($"{QuestCatalogPath}: {catalog.quests.Count} story quests ({string.Join(", ", ids)})");
        return catalog;
    }

    private static void AssignQuestCatalog(QuestCatalog catalog, List<string> report)
    {
        GameLifetimeScope scope = Object.FindObjectOfType<GameLifetimeScope>(true);
        if (scope == null)
        {
            report.Add("no GameLifetimeScope in the open scene — quest catalog NOT assigned (open Riff.unity)");
            return;
        }
        var serialized = new SerializedObject(scope);
        serialized.FindProperty("_questCatalog").objectReferenceValue = catalog;
        serialized.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(scope.gameObject.scene);
        report.Add("quest catalog assigned to the GameLifetimeScope");
    }

    private static void BuildAnimalCatalog(List<string> report)
    {
        var catalog = AssetDatabase.LoadAssetAtPath<PlayerAnimalCatalog>(AnimalCatalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<PlayerAnimalCatalog>();
            AssetDatabase.CreateAsset(catalog, AnimalCatalogPath);
            report.Add($"{AnimalCatalogPath} created");
        }

        foreach ((PlayerAnimal animal, string modelPath, bool replaces, float size, float camera) in Models)
        {
            PlayerAnimalCatalog.Entry entry = catalog.Find(animal);
            bool created = entry == null;
            if (created)
            {
                entry = new PlayerAnimalCatalog.Entry
                {
                    animal = animal, replacePlayerModel = replaces, size = size, cameraDistanceScale = camera,
                };
                catalog.entries.Add(entry);
            }
            if (entry.model == null) entry.model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (entry.model == null) report.Add($"  ! {animal}: model not found at {modelPath}");

            entry.portrait = animal == PlayerAnimal.Fish
                ? AssetDatabase.LoadAssetAtPath<Sprite>(FishPortraitPath) ?? RenderPortrait(entry, report)
                : RenderPortrait(entry, report);
            report.Add($"{animal}: {(created ? "added" : "kept")}, model {(entry.model != null ? entry.model.name : "—")}");
        }
        EditorUtility.SetDirty(catalog);
    }

    private static Sprite RenderPortrait(PlayerAnimalCatalog.Entry entry, List<string> report)
    {
        if (entry.model == null) return null;
        string path = $"{PortraitFolder}/PlayerAnimal_{entry.animal}.png";
        Sprite sprite = EditorIconRenderer.RenderToSprite(entry.model, path, PortraitResolution, new Vector3(-1f, -0.3f, 1f));
        if (sprite == null) report.Add($"  ! {entry.animal}: portrait could not be rendered");
        return sprite;
    }

    // The deleted GameSessionController (win/lose end screen) leaves a missing script on its scene object.
    private static void RemoveSessionLeftover(List<string> report)
    {
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "GameSessionController") continue;
                int removed = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
                if (removed == 0) continue;
                EditorSceneManager.MarkSceneDirty(t.gameObject.scene);
                report.Add($"removed the missing GameSessionController script from '{t.name}' (the game has no end screen any more)");
            }
        }
    }

    private static void EnsureMainMenuScene(List<string> report)
    {
        if (File.Exists(MainMenuScenePath))
        {
            report.Add($"{MainMenuScenePath} kept");
            return;
        }
        Scene active = SceneManager.GetActiveScene();
        if (active.isDirty) EditorSceneManager.SaveScene(active);

        Scene menu = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        camera.tag = "MainCamera";
        camera.GetComponent<Camera>().clearFlags = CameraClearFlags.SolidColor;
        camera.GetComponent<Camera>().backgroundColor = new Color(0.02f, 0.12f, 0.18f);
        SceneManager.MoveGameObjectToScene(camera, menu);
        var events = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        SceneManager.MoveGameObjectToScene(events, menu);
        var scope = new GameObject("MainMenuLifetimeScope", typeof(MainMenuLifetimeScope));
        SceneManager.MoveGameObjectToScene(scope, menu);
        EditorSceneManager.SaveScene(menu, MainMenuScenePath);
        EditorSceneManager.CloseScene(menu, true);
        report.Add($"{MainMenuScenePath} created (camera, EventSystem, MainMenuLifetimeScope)");
    }

    public static void UpdateBuildSettings(List<string> report)
    {
        var scenes = new List<EditorBuildSettingsScene>
        {
            new EditorBuildSettingsScene(MainMenuScenePath, true),
            new EditorBuildSettingsScene(GameScenePath, true),
        };
        foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
            if (existing.path != MainMenuScenePath && existing.path != GameScenePath) scenes.Add(existing);
        EditorBuildSettings.scenes = scenes.ToArray();
        report.Add("build settings: MainMenu (0), Riff (1)");
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), Path.GetFileName(folder));
    }
}
