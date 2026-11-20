using System;
using System.Collections.Generic;
using UnityEngine;

// Situations of a procedural quest dialog (ProceduralDialogBuilder). Append only: assets store the index.
public enum DialogSituation { Greeting, ZoneConcern, FloodConcern, Reward, Where, Accepted, Declined, Progress, Thanks }

[Serializable]
public class PersonalityLines
{
    public DialogSituation situation;
    [Tooltip("3–5 lines, one is picked at random (never the same twice in a row). Placeholders: {zone} {geology} " +
             "{depth} {trash} {amount} {reward} {name} {progress} {remaining}.")]
    [TextArea(1, 3)] public List<string> lines = new List<string>();
}

// How one animal species talks when it delivers a procedural quest. Created by Riff → Create Animal Personalities;
// a missing asset or situation falls back to AnimalPersonalityDefaults.
[CreateAssetMenu(fileName = "AnimalPersonality", menuName = "Riff/Animal Personality")]
public class AnimalPersonality : ScriptableObject
{
    public AnimalType animalType;
    [Tooltip("Dialog subtitle and quest giver in the log, e.g. \"Schildkröte Selma\".")]
    public string speakerName;
    [Tooltip("Writing note for this voice; not shown in game.")]
    [TextArea(1, 3)] public string tone;
    public List<PersonalityLines> situations = new List<PersonalityLines>();

    public IReadOnlyList<string> Lines(DialogSituation situation)
    {
        if (situations != null)
            foreach (PersonalityLines entry in situations)
                if (entry != null && entry.situation == situation && HasText(entry.lines)) return entry.lines;
        return Array.Empty<string>();
    }

    // The personality's lines, or the species defaults when the asset is missing or leaves the situation empty.
    public static IReadOnlyList<string> LinesFor(AnimalPersonality personality, AnimalType animal, DialogSituation situation)
    {
        IReadOnlyList<string> lines = personality != null ? personality.Lines(situation) : Array.Empty<string>();
        return lines.Count > 0 ? lines : AnimalPersonalityDefaults.Lines(animal, situation);
    }

    public static string SpeakerNameFor(AnimalPersonality personality, AnimalType animal) =>
        personality != null && !string.IsNullOrWhiteSpace(personality.speakerName)
            ? personality.speakerName
            : AnimalPersonalityDefaults.SpeakerName(animal);

    private static bool HasText(List<string> lines)
    {
        if (lines == null) return false;
        foreach (string line in lines)
            if (!string.IsNullOrWhiteSpace(line)) return true;
        return false;
    }
}
