using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Riff → Setup Procedural Quests:
//   • Assets/Settings/ProceduralQuestConfig.asset with the default rules — an existing asset is never overwritten
//   • GameLifetimeScope._proceduralQuestConfig ← that asset (re-assigned on every run)
// Without the asset the game still generates quests with the same defaults.
public static class ProceduralQuestSetup
{
    private const string ConfigPath = "Assets/Settings/ProceduralQuestConfig.asset";

    [MenuItem("Riff/Setup Procedural Quests")]
    public static void Setup()
    {
        var config = AssetDatabase.LoadAssetAtPath<ProceduralQuestConfig>(ConfigPath);
        string assetReport;
        if (config != null) assetReport = $"{ConfigPath} kept";
        else
        {
            config = ScriptableObject.CreateInstance<ProceduralQuestConfig>();
            AssetDatabase.CreateAsset(config, ConfigPath);
            AssetDatabase.SaveAssets();
            assetReport = $"{ConfigPath} created with the default rules";
        }

        GameLifetimeScope scope = Object.FindObjectOfType<GameLifetimeScope>(true);
        string scopeReport;
        if (scope == null) scopeReport = "no GameLifetimeScope in the scene — config NOT assigned (open Riff.unity)";
        else
        {
            var serialized = new SerializedObject(scope);
            serialized.FindProperty("_proceduralQuestConfig").objectReferenceValue = config;
            serialized.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(scope.gameObject.scene);
            scopeReport = "config assigned to the GameLifetimeScope — save the scene";
        }

        Debug.Log($"[ProceduralQuestSetup]\n  {assetReport}\n  {scopeReport}", config);
    }
}
