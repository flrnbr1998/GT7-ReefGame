using System;

// Decides which dialog options are shown; pure C# so the rules can be tested without a scene.
public sealed class DialogConditionEvaluator
{
    private readonly IQuestService _quests;
    private readonly IWellnessService _wellness;

    public DialogConditionEvaluator(IQuestService quests, IWellnessService wellness)
    {
        _quests = quests;
        _wellness = wellness;
    }

    public bool IsMet(DialogCondition condition, QuestDefinition currentQuest)
    {
        switch (condition.type)
        {
            case DialogConditionType.Always:
                return true;

            // Dialog graphs belong to story NPCs, so "no active quest" means the story slot is free;
            // running procedural quests do not block a story chain.
            case DialogConditionType.NoActiveQuest:
                return _quests.ActiveStoryQuest == null;

            case DialogConditionType.WellnessAtLeast:
                return _wellness != null && _wellness.Score >= condition.wellness;

            // "Available" means this quest is startable right now: not started yet and its slot (QuestSlots) is free.
            case DialogConditionType.QuestAvailable:
                return _quests.CanStart(Resolve(condition, currentQuest));

            case DialogConditionType.QuestActive:
                return _quests.IsActive(Resolve(condition, currentQuest));

            case DialogConditionType.QuestCompleted:
                if (string.IsNullOrEmpty(condition.questId)) return currentQuest == null;
                QuestDefinition named = FindById(condition.questId);
                return named != null && StatusOf(named) == QuestStatus.Completed;

            default:
                return false;
        }
    }

    private QuestDefinition Resolve(DialogCondition condition, QuestDefinition currentQuest) =>
        string.IsNullOrEmpty(condition.questId) ? currentQuest : FindById(condition.questId);

    private QuestStatus StatusOf(QuestDefinition quest) => _quests.GetEntry(quest)?.Status ?? QuestStatus.Available;

    private QuestDefinition FindById(string questId)
    {
        foreach (QuestLogEntry entry in _quests.Entries)
            if (entry.Quest != null && string.Equals(entry.Quest.questId, questId, StringComparison.Ordinal))
                return entry.Quest;
        return null;
    }
}
