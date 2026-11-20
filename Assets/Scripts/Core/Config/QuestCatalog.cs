using System;
using System.Collections.Generic;
using UnityEngine;

// All story quests by questId, so a save can bring back active and completed quests before their giver is in
// the scene (Selma and Mira only spawn with the reef state). Filled by Riff → Setup Save System.
[CreateAssetMenu(fileName = "QuestCatalog", menuName = "Riff/Quest Catalog")]
public class QuestCatalog : ScriptableObject
{
    public List<QuestDefinition> quests = new List<QuestDefinition>();

    public QuestDefinition Find(string questId)
    {
        if (string.IsNullOrEmpty(questId) || quests == null) return null;
        foreach (QuestDefinition quest in quests)
            if (quest != null && string.Equals(quest.questId, questId, StringComparison.Ordinal)) return quest;
        return null;
    }
}
