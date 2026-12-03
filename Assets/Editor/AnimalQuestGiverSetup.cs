using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Riff → Setup Animal Quest Givers (run Riff → Create Animal Personalities first, then save the scene):
//   • Assets/Settings/QuestCourierConfig.asset with the default approach tuning — never overwritten — assigned to the
//     GameLifetimeScope
//   • every animal prefab in Assets/Art/Animals whose root has an AnimalMovementBase (crab, turtle, manta ray variants)
//     gets an AnimalQuestGiver: species, personality, DialogLookTarget, CourierLabel and the "!" (map quest giver sprite)
//   • scene animals that are not instances of those prefabs (the shark) get the same as a scene override
//   • the turtle and manta ray prefabs also get a QuestNpcHandler with their story chain (Assets/Quests/TurtleDialog,
//     MantaDialog from Riff → Create Example Dialogs, run that first). The AnimalQuestGiver then stays silent as an
//     interactable and the handler combines story and courier offer, like on the story crab. Older scene-only
//     QuestNpcHandler overrides on instances of these prefabs (the test turtle with the old QuestDialog) are removed, so
//     there is one per animal; the player's own model (a turtle instance under FishPlayer) is stripped again.
// Re-running replaces label and "!" and keeps an existing look target, so nothing is doubled.
public static class AnimalQuestGiverSetup
{
    private const string PrefabFolder = "Assets/Art/Animals";
    private const string ConfigPath = "Assets/Settings/QuestCourierConfig.asset";

    // World-space talk range of the story givers; the trigger radius is local, so it is divided by the root scale.
    private static readonly Dictionary<AnimalType, float> StoryTalkRadius = new Dictionary<AnimalType, float>
    {
        { AnimalType.Turtle, 4f },
        { AnimalType.MantaRay, 6f },
    };

    private static TMP_FontAsset _font;
    private static Sprite _alertIcon;

    [MenuItem("Riff/Setup Animal Quest Givers")]
    public static void Setup()
    {
        var report = new List<string>();
        _font = ThemeText.FontOf(TextTier.Body);
        _alertIcon = AssetDatabase.LoadAssetAtPath<Sprite>(ReefMapBaker.QuestGiverPath);
        if (_alertIcon == null) report.Add($"{ReefMapBaker.QuestGiverPath} missing (Riff → Bake Reef Map) — the \"!\" is a text fallback");

        QuestCourierConfig config = LoadOrCreateConfig(report);
        AssignConfig(config, report);

        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder }))
            SetupPrefab(AssetDatabase.GUIDToAssetPath(guid), report);

        // The player's own model is a turtle prefab instance: it must not inherit the story chain added above.
        PlayerController player = Object.FindObjectOfType<PlayerController>(true);
        if (player != null) PlayerControlsSetup.StripOwnModel(player, report);
        SetupSceneAnimals(report);
        AssetDatabase.SaveAssets();
        Debug.Log("[AnimalQuestGiverSetup]\n  " + string.Join("\n  ", report));
    }

    private static QuestCourierConfig LoadOrCreateConfig(List<string> report)
    {
        var config = AssetDatabase.LoadAssetAtPath<QuestCourierConfig>(ConfigPath);
        if (config != null)
        {
            report.Add($"{ConfigPath} kept");
            return config;
        }
        config = ScriptableObject.CreateInstance<QuestCourierConfig>();
        AssetDatabase.CreateAsset(config, ConfigPath);
        report.Add($"{ConfigPath} created with the default approach tuning");
        return config;
    }

    private static void AssignConfig(QuestCourierConfig config, List<string> report)
    {
        GameLifetimeScope scope = Object.FindObjectOfType<GameLifetimeScope>(true);
        if (scope == null)
        {
            report.Add("no GameLifetimeScope in the open scene — config NOT assigned (open Riff.unity)");
            return;
        }
        var serialized = new SerializedObject(scope);
        serialized.FindProperty("_questCourierConfig").objectReferenceValue = config;
        serialized.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(scope.gameObject.scene);
        report.Add("config assigned to the GameLifetimeScope");
    }

    private static void SetupPrefab(string path, List<string> report)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var movement = root.GetComponent<AnimalMovementBase>();
            if (movement == null)
            {
                report.Add($"{path}: skipped (no AnimalMovementBase on the root)");
                return;
            }
            AnimalType species = AnimalQuestGiver.InferType(movement, AnimalType.Crab);
            string story = EnsureStoryHandler(root, species, undo: false);
            AnimalType animal = Configure(root, movement, undo: false);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            report.Add($"{path}: AnimalQuestGiver ({animal}){story}");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void SetupSceneAnimals(List<string> report)
    {
        foreach (AnimalMovementBase movement in Object.FindObjectsOfType<AnimalMovementBase>(true))
        {
            RemoveSceneOnlyStoryOverrides(movement.gameObject, report);
            // Instances of the prefabs above already carry the component; only scene-only animals are set up here.
            var existing = movement.GetComponent<AnimalQuestGiver>();
            if (existing != null && PrefabUtility.IsPartOfPrefabInstance(existing) &&
                !PrefabUtility.IsAddedComponentOverride(existing)) continue;
            AnimalType animal = Configure(movement.gameObject, movement, undo: true);
            EditorSceneManager.MarkSceneDirty(movement.gameObject.scene);
            report.Add($"scene '{movement.name}': AnimalQuestGiver ({animal}) — save the scene");
        }
    }

    private static AnimalType Configure(GameObject root, AnimalMovementBase movement, bool undo)
    {
        var giver = root.GetComponent<AnimalQuestGiver>();
        if (giver == null) giver = undo ? Undo.AddComponent<AnimalQuestGiver>(root) : root.AddComponent<AnimalQuestGiver>();

        var serialized = new SerializedObject(giver);
        SerializedProperty typeProperty = serialized.FindProperty("_animalType");
        AnimalType animal = AnimalQuestGiver.InferType(movement, (AnimalType)typeProperty.enumValueIndex);
        typeProperty.enumValueIndex = (int)animal;

        AnimalPersonality personality = AnimalPersonalitySetup.Find(animal);
        if (personality != null) serialized.FindProperty("_personality").objectReferenceValue = personality;

        bool hadLookTarget = root.transform.Find(QuestGiverRig.LookTargetName) != null;
        Transform look = QuestGiverRig.FindOrBuildLookTarget(root.transform);
        if (undo && !hadLookTarget) Undo.RegisterCreatedObjectUndo(look.gameObject, "Setup Animal Quest Givers");
        serialized.FindProperty("_lookTarget").objectReferenceValue = look;

        Remove(root.transform, QuestGiverRig.CourierLabelName, undo);
        Remove(root.transform, QuestGiverRig.AlertName, undo);

        // The story crab's QuestNpcHandler owns its label; a second one would overlap it.
        TMP_Text label = null;
        if (root.GetComponent<QuestNpcHandler>() == null)
        {
            label = QuestGiverRig.BuildLabel(root.transform, 0.6f, _font, QuestGiverRig.CourierLabelName);
            label.gameObject.SetActive(false);
            if (undo) Undo.RegisterCreatedObjectUndo(label.gameObject, "Setup Animal Quest Givers");
        }
        serialized.FindProperty("_label").objectReferenceValue = label;

        Transform alert = QuestGiverRig.BuildAlert(root.transform, _alertIcon,
            InventoryTheme.OrDefault(null).mapQuestZoneInk, font: _font);
        alert.gameObject.SetActive(false);
        if (undo) Undo.RegisterCreatedObjectUndo(alert.gameObject, "Setup Animal Quest Givers");
        serialized.FindProperty("_alert").objectReferenceValue = alert;
        serialized.FindProperty("_alertIcon").objectReferenceValue = _alertIcon;

        serialized.ApplyModifiedPropertiesWithoutUndo();
        return animal;
    }

    // Returns a note for the report; empty when the species has no story chain.
    private static string EnsureStoryHandler(GameObject root, AnimalType species, bool undo)
    {
        StoryChainSpec chain = StoryQuestContent.ChainFor(species);
        if (chain == null || !StoryTalkRadius.TryGetValue(species, out float worldRadius)) return string.Empty;

        var dialog = AssetDatabase.LoadAssetAtPath<QuestDialog>(DialogContentSetup.DialogPath(chain));
        if (dialog == null) return $" — {DialogContentSetup.DialogPath(chain)} missing, run Riff → Create Example Dialogs first";

        var handler = root.GetComponent<QuestNpcHandler>();
        if (handler == null) handler = undo ? Undo.AddComponent<QuestNpcHandler>(root) : root.AddComponent<QuestNpcHandler>();
        var serialized = new SerializedObject(handler);
        serialized.FindProperty("_dialog").objectReferenceValue = dialog;
        Vector3 scale = root.transform.localScale;
        float maxScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z), 1e-4f);
        serialized.FindProperty("_interactRadius").floatValue = worldRadius / maxScale;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return $" + story chain {chain.SpeakerName} ({worldRadius:0} m)";
    }

    // Removes every scene-only (added) QuestNpcHandler on an instance whose prefab carries the story chain now —
    // regardless of how many handlers the instance has, so it also works when the prefab handler was added in the
    // same run. The story crab keeps its added handler: its prefab has none.
    private static void RemoveSceneOnlyStoryOverrides(GameObject animal, List<string> report)
    {
        if (!PrefabUtility.IsPartOfPrefabInstance(animal)) return;
        var source = PrefabUtility.GetCorrespondingObjectFromSource(animal);
        if (source == null || source.GetComponent<QuestNpcHandler>() == null) return;
        foreach (QuestNpcHandler handler in animal.GetComponents<QuestNpcHandler>())
        {
            if (!PrefabUtility.IsAddedComponentOverride(handler)) continue;
            Object old = new SerializedObject(handler).FindProperty("_dialog").objectReferenceValue;
            string dialog = old != null ? AssetDatabase.GetAssetPath(old) : "none";
            Undo.DestroyObjectImmediate(handler);
            EditorSceneManager.MarkSceneDirty(animal.scene);
            report.Add($"scene '{animal.name}': removed an older scene-only QuestNpcHandler (dialog {dialog}); the prefab carries the story chain now — save the scene");
        }
    }

    private static void Remove(Transform root, string childName, bool undo)
    {
        Transform child = root.Find(childName);
        while (child != null)
        {
            if (undo) Undo.DestroyObjectImmediate(child.gameObject);
            else Object.DestroyImmediate(child.gameObject);
            child = root.Find(childName);
        }
    }
}
