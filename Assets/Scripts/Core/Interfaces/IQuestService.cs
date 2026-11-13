using System;

public interface IQuestService
{
    QuestDefinition ActiveQuest { get; }
    event Action<QuestDefinition> OnQuestCompleted;

    void StartQuest(QuestDefinition quest);
    int GetProgress();

    void NotifyTrashCollected(string trashTag);
    void NotifyCoralPlanted(CoralType coralType);
    void Tick(float deltaTime);
}
