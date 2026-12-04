using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Riff → Setup Habitats (idempotent):
//   • Assets/Settings/HabitatRuleConfig.asset with HabitatRuleSettings.CreateDefaults(). An existing asset is never
//     overwritten: recipes for species it lacks are added, every other deviation from the defaults is only reported
//     (delete the asset and run the menu again for the defaults).
//   • assigns it to GameLifetimeScope._habitatRuleConfig. _habitatSpeciesCatalog is assigned by
//     Riff → Setup Habitat Animals.
public static class HabitatSetup
{
    public const string ConfigPath = "Assets/Settings/HabitatRuleConfig.asset";

    [MenuItem("Riff/Setup Habitats")]
    public static void Setup()
    {
        var report = new List<string>();
        HabitatRuleConfig config = LoadOrCreateConfig(report);
        report.Add(AssignToScope(config));

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[HabitatSetup] Done. Next: Riff → Setup Habitat Animals (if not run yet), save the scene.\n  " +
                  string.Join("\n  ", report));
    }

    private static HabitatRuleConfig LoadOrCreateConfig(List<string> report)
    {
        var config = AssetDatabase.LoadAssetAtPath<HabitatRuleConfig>(ConfigPath);
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<HabitatRuleConfig>();
            config.revision = HabitatRuleConfig.CurrentRevision;
            config.settings = HabitatRuleSettings.CreateDefaults();
            AssetDatabase.CreateAsset(config, ConfigPath);
            report.Add($"{ConfigPath} created ({config.settings.recipes.Count} recipes)");
            return config;
        }

        HabitatRuleSettings defaults = HabitatRuleSettings.CreateDefaults();
        bool changed = false;
        if (config.settings == null)
        {
            config.settings = defaults;
            report.Add($"{ConfigPath}: settings were empty — defaults written");
            changed = true;
        }
        else
        {
            config.settings.recipes ??= new List<HabitatRecipe>();
            foreach (HabitatRecipe recipe in defaults.recipes)
            {
                HabitatRecipe existing = config.settings.Find(recipe.species);
                if (existing == null)
                {
                    config.settings.recipes.Add(recipe);
                    report.Add($"{ConfigPath}: {recipe.species} added with the default recipe");
                    changed = true;
                }
                else if (JsonUtility.ToJson(existing) != JsonUtility.ToJson(recipe))
                    report.Add($"{ConfigPath}: {recipe.species} differs from the default recipe — kept");
            }
            ReportGlobal(report, "moveOutSeconds", config.settings.moveOutSeconds, defaults.moveOutSeconds);
            ReportGlobal(report, "maxHabitatsPerSpecies", config.settings.maxHabitatsPerSpecies, defaults.maxHabitatsPerSpecies);
            ReportGlobal(report, "maxResidents", config.settings.maxResidents, defaults.maxResidents);
            ReportGlobal(report, "maxHabitatBonus", config.settings.maxHabitatBonus, defaults.maxHabitatBonus);
            ReportGlobal(report, "evaluateInterval", config.settings.evaluateInterval, defaults.evaluateInterval);
        }
        if (config.revision < HabitatRuleConfig.CurrentRevision)
        {
            config.revision = HabitatRuleConfig.CurrentRevision;
            changed = true;
        }
        if (changed) EditorUtility.SetDirty(config);
        report.Add($"{ConfigPath} kept ({config.settings.recipes.Count} recipes)");
        return config;
    }

    private static void ReportGlobal(List<string> report, string name, float value, float defaultValue)
    {
        if (!Mathf.Approximately(value, defaultValue))
            report.Add($"{ConfigPath}: {name} = {value} (default {defaultValue}) — kept");
    }

    private static string AssignToScope(HabitatRuleConfig config)
    {
        GameLifetimeScope scope = Object.FindObjectOfType<GameLifetimeScope>(true);
        if (scope == null) return "no GameLifetimeScope in the scene — config not assigned (open Riff.unity)";
        var serialized = new SerializedObject(scope);
        SerializedProperty property = serialized.FindProperty("_habitatRuleConfig");
        if (property == null) return "GameLifetimeScope has no _habitatRuleConfig field — recompile and run again";
        property.objectReferenceValue = config;
        serialized.ApplyModifiedProperties();
        return "config assigned to GameLifetimeScope._habitatRuleConfig";
    }
}
