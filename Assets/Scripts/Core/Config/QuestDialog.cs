using UnityEngine;

[CreateAssetMenu(fileName = "QuestDialog", menuName = "Riff/Quest Dialog")]
public class QuestDialog : ScriptableObject
{
    public string[] greetingLines;
    public QuestDefinition[] quests;
}
