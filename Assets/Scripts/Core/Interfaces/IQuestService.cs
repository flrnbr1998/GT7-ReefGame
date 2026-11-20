using System;
using System.Collections.Generic;

public interface IQuestService
{
    QuestDefinition ActiveQuest { get; }
    IReadOnlyList<QuestLogEntry> Entries { get; }

    event Action<QuestLogEntry> OnQuestRegistered;
    event Action<QuestDefinition> OnQuestStarted;
    event Action<QuestDefinition, int> OnQuestProgressChanged;
    event Action<QuestDefinition> OnQuestCompleted;

    void RegisterAvailable(QuestDefinition quest, string giverId);
    bool StartQuest(QuestDefinition quest);
    QuestLogEntry GetEntry(QuestDefinition quest);
    int GetProgress();

    void NotifyTrashCollected(string trashTag);
    void NotifyCoralPlanted(CoralType coralType);
    void Tick(float deltaTime);
}
