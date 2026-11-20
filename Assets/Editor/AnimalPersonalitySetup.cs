using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Riff → Create Animal Personalities:
//   • Assets/Settings/AnimalPersonalities/<Animal>Personality.asset for Krabbe Kalle, Schildkröte Selma,
//     Mantarochen Mira and Hai Henrik, filled from AnimalPersonalityDefaults — an existing asset is never overwritten
// Edit the texts in the assets; Riff → Setup Animal Quest Givers assigns them to the animal prefabs.
public static class AnimalPersonalitySetup
{
    public const string Folder = "Assets/Settings/AnimalPersonalities";

    public static string PathFor(AnimalType animal) => $"{Folder}/{animal}Personality.asset";

    [MenuItem("Riff/Create Animal Personalities")]
    public static void Create()
    {
        EnsureFolder();
        var report = new List<string>();
        foreach (AnimalType animal in (AnimalType[])Enum.GetValues(typeof(AnimalType)))
        {
            string path = PathFor(animal);
            if (AssetDatabase.LoadAssetAtPath<AnimalPersonality>(path) != null)
            {
                report.Add($"{path} kept");
                continue;
            }

            var personality = ScriptableObject.CreateInstance<AnimalPersonality>();
            Fill(personality, animal);
            AssetDatabase.CreateAsset(personality, path);
            report.Add($"{path} created ({personality.speakerName})");
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[AnimalPersonalitySetup]\n  " + string.Join("\n  ", report));
    }

    // Loaded by animal type rather than by path, so renamed or moved assets are still found.
    public static AnimalPersonality Find(AnimalType animal)
    {
        var atPath = AssetDatabase.LoadAssetAtPath<AnimalPersonality>(PathFor(animal));
        if (atPath != null) return atPath;
        foreach (string guid in AssetDatabase.FindAssets("t:AnimalPersonality"))
        {
            var personality = AssetDatabase.LoadAssetAtPath<AnimalPersonality>(AssetDatabase.GUIDToAssetPath(guid));
            if (personality != null && personality.animalType == animal) return personality;
        }
        return null;
    }

    private static void Fill(AnimalPersonality personality, AnimalType animal)
    {
        personality.animalType = animal;
        personality.speakerName = AnimalPersonalityDefaults.SpeakerName(animal);
        personality.tone = AnimalPersonalityDefaults.Tone(animal);
        personality.situations = new List<PersonalityLines>();
        foreach (DialogSituation situation in (DialogSituation[])Enum.GetValues(typeof(DialogSituation)))
            personality.situations.Add(new PersonalityLines
            {
                situation = situation,
                lines = new List<string>(AnimalPersonalityDefaults.Lines(animal, situation)),
            });
    }

    private static void EnsureFolder()
    {
        if (AssetDatabase.IsValidFolder(Folder)) return;
        if (!AssetDatabase.IsValidFolder("Assets/Settings")) AssetDatabase.CreateFolder("Assets", "Settings");
        AssetDatabase.CreateFolder("Assets/Settings", "AnimalPersonalities");
    }
}
