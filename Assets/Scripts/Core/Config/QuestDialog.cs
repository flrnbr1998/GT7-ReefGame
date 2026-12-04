using UnityEngine;

[CreateAssetMenu(fileName = "QuestDialog", menuName = "Riff/Quest Dialog")]
public class QuestDialog : ScriptableObject
{
    public string giverName;
    [Tooltip("Shown in the dialog subtitle, e.g. \"Krabbe Kalle\"; empty = giverName.")]
    public string speakerName;
    public DialogGraph dialogGraph;
    [Tooltip("Fallback for the world label when no dialog graph is assigned.")]
    public string[] greetingLines;
    public QuestDefinition[] quests;
}
