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
// Re-running replaces label and "!" and keeps an existing look target, so nothing is doubled.
public static class AnimalQuestGiverSetup
{
    private const string PrefabFolder = "Assets/Art/Animals";
    private const string ConfigPath = "Assets/Settings/QuestCourierConfig.asset";
    private const string FontPath = "Assets/ThirdParty/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

    private static TMP_FontAsset _font;
    private static Sprite _alertIcon;

    [MenuItem("Riff/Setup Animal Quest Givers")]
    public static void Setup()
    {
        var report = new List<string>();
        _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        _alertIcon = AssetDatabase.LoadAssetAtPath<Sprite>(ReefMapBaker.QuestGiverPath);
        if (_alertIcon == null) report.Add($"{ReefMapBaker.QuestGiverPath} missing (Riff → Bake Reef Map) — the \"!\" is a text fallback");

        QuestCourierConfig config = LoadOrCreateConfig(report);
        AssignConfig(config, report);

        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabFolder }))
            SetupPrefab(AssetDatabase.GUIDToAssetPath(guid), report);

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
            AnimalType animal = Configure(root, movement, undo: false);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            report.Add($"{path}: AnimalQuestGiver ({animal})");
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
