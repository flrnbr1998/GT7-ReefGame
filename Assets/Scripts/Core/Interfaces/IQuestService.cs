using System;
using System.Collections.Generic;

// Quest log + progress. Up to QuestSlots.Total quests run at once: one story quest and up to two procedural ones.
// Progress events reach every active quest they match.
public interface IQuestService
{
    // Story quest first, then procedural ones in start order.
    IReadOnlyList<QuestDefinition> ActiveQuests { get; }
    // The story slot (QuestDialog chains); null while it is free.
    QuestDefinition ActiveStoryQuest { get; }
    IReadOnlyList<QuestLogEntry> Entries { get; }

    event Action<QuestLogEntry> OnQuestRegistered;
    event Action<QuestDefinition> OnQuestStarted;
    event Action<QuestDefinition, int> OnQuestProgressChanged;
    event Action<QuestDefinition> OnQuestCompleted;
    // A quest left the log without being completed: an available one was withdrawn (procedural offer expired or
    // declined) or an active one was abandoned.
    event Action<QuestDefinition> OnQuestWithdrawn;

    void RegisterAvailable(QuestDefinition quest, string giverId);
    // Changes who is shown as quest giver (e.g. the courier animal that actually delivers an offer).
    void AssignGiver(QuestDefinition quest, string giverId);
    // Only available entries can be withdrawn; active and completed quests stay in the log.
    bool Withdraw(QuestDefinition quest);
    // Ends an active quest without completing it: no reward, its slot is free, it leaves the log (OnQuestWithdrawn).
    bool Abandon(QuestDefinition quest);

    // Available (or not yet registered) and its slot (QuestSlots) is free.
    bool CanStart(QuestDefinition quest);
    bool StartQuest(QuestDefinition quest);
    bool IsActive(QuestDefinition quest);
    bool HasFreeSlot(QuestOrigin origin);
    // Completes an active quest regardless of its progress and pays its reward (target zone became clean).
    bool CompleteQuest(QuestDefinition quest);

    QuestLogEntry GetEntry(QuestDefinition quest);
    // 0 for quests that are not active.
    int GetProgress(QuestDefinition quest);

    // zoneId = IReefZoneService.GetZoneIdAt of where the trash lay; empty = outside every zone.
    void NotifyTrashCollected(string trashId, string zoneId = "");
    void NotifyCoralPlanted(CoralType coralType);
    void Tick(float deltaTime);
}
