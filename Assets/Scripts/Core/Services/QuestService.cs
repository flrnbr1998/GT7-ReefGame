using System;
using System.Collections.Generic;
using UnityEngine;

public class QuestService : IQuestService, ISaveContributor
{
    public IReadOnlyList<QuestDefinition> ActiveQuests => _activeQuests;
    public QuestDefinition ActiveStoryQuest
    {
        get
        {
            foreach (RunningQuest active in _active)
                if (active.Entry.Quest.origin == QuestOrigin.Story) return active.Entry.Quest;
            return null;
        }
    }
    public IReadOnlyList<QuestLogEntry> Entries => _entries;

    public event Action<QuestLogEntry> OnQuestRegistered;
    public event Action<QuestDefinition> OnQuestStarted;
    public event Action<QuestDefinition, int> OnQuestProgressChanged;
    public event Action<QuestDefinition> OnQuestCompleted;
    public event Action<QuestDefinition> OnQuestWithdrawn;

    private sealed class RunningQuest
    {
        public QuestLogEntry Entry;
        public float HoldSeconds;
        public bool Holding;
    }

    private readonly ICoralUnlockService _unlocks;
    private readonly IWellnessService _wellness;
    private readonly ICoralSeedlingService _seedlings;
    private readonly List<QuestLogEntry> _entries = new List<QuestLogEntry>();
    private readonly List<RunningQuest> _active = new List<RunningQuest>();
    private readonly List<QuestDefinition> _activeQuests = new List<QuestDefinition>();
    // Completing a quest mutates _active (and listeners may start the next one), so notifications iterate a copy.
    private readonly List<RunningQuest> _iteration = new List<RunningQuest>();
    private int _iterationDepth;
    // Saved story quests restored without a catalog: applied when the giver registers the quest.
    private readonly Dictionary<string, QuestSaveData> _pending = new Dictionary<string, QuestSaveData>();
    private Func<string, QuestDefinition> _findQuest;

    // seedlings is optional so tests without a seedling stock can leave it out; rewards are then not paid.
    public QuestService(ICoralUnlockService unlocks, IWellnessService wellness, ICoralSeedlingService seedlings = null)
    {
        _unlocks = unlocks;
        _wellness = wellness;
        _seedlings = seedlings;
        _wellness.OnScoreChanged += HandleScoreChanged;
        _unlocks.OnUnlocksRestored += ReconcileUnlocks;
    }

    // Where restored quest ids are looked up (QuestCatalog); without it, quests come back lazily via their givers.
    // With a catalog, an id it does not know belongs to no story chain any more (e.g. the removed test quest "1"):
    // it is dropped on load, so it never blocks the story slot and disappears with the next save.
    public void SetQuestLookup(Func<string, QuestDefinition> findQuest) => _findQuest = findQuest;

    public void RegisterAvailable(QuestDefinition quest, string giverId)
    {
        if (quest == null || GetEntry(quest) != null) return;

        var entry = new QuestLogEntry(quest, giverId);
        _entries.Add(entry);
        OnQuestRegistered?.Invoke(entry);
    }

    public void AssignGiver(QuestDefinition quest, string giverId)
    {
        QuestLogEntry entry = GetEntry(quest);
        if (entry == null) return;
        entry.GiverId = giverId ?? string.Empty;
        OnQuestRegistered?.Invoke(entry);
    }

    public bool Withdraw(QuestDefinition quest)
    {
        QuestLogEntry entry = GetEntry(quest);
        if (entry == null || entry.Status != QuestStatus.Available) return false;

        _entries.Remove(entry);
        OnQuestWithdrawn?.Invoke(quest);
        return true;
    }

    public bool Abandon(QuestDefinition quest)
    {
        RunningQuest active = Find(quest);
        if (active == null) return false;

        _active.Remove(active);
        RebuildActiveList();
        _entries.Remove(active.Entry);
        OnQuestWithdrawn?.Invoke(quest);
        return true;
    }

    public bool CanStart(QuestDefinition quest)
    {
        if (quest == null || !HasFreeSlot(quest.origin)) return false;
        QuestLogEntry entry = GetEntry(quest);
        // Unregistered quests have no log entry yet; they are still startable.
        return entry == null || entry.Status == QuestStatus.Available;
    }

    public bool HasFreeSlot(QuestOrigin origin)
    {
        int count = 0;
        foreach (RunningQuest active in _active)
            if (active.Entry.Quest.origin == origin) count++;
        return count < QuestSlots.Capacity(origin);
    }

    public bool StartQuest(QuestDefinition quest)
    {
        if (!CanStart(quest)) return false;

        QuestLogEntry entry = GetEntry(quest);
        if (entry == null)
        {
            RegisterAvailable(quest, string.Empty);
            entry = GetEntry(quest);
        }

        entry.Status = QuestStatus.Active;
        entry.Progress = 0;
        _active.Add(new RunningQuest
        {
            Entry = entry,
            Holding = _wellness.Score >= quest.wellnessThreshold,
        });
        RebuildActiveList();

        OnQuestStarted?.Invoke(quest);
        return true;
    }

    public bool IsActive(QuestDefinition quest) => Find(quest) != null;

    public bool CompleteQuest(QuestDefinition quest)
    {
        RunningQuest active = Find(quest);
        if (active == null) return false;

        SetProgress(active, Mathf.Max(active.Entry.Progress, quest.targetAmount));
        if (Find(quest) != null) Complete(active);
        return true;
    }

    public QuestLogEntry GetEntry(QuestDefinition quest)
    {
        if (quest == null) return null;
        foreach (QuestLogEntry entry in _entries)
            if (entry.Quest == quest) return entry;
        return RestorePending(quest);
    }

    // Only story quests are saved: procedural ones are built at runtime from trash that does not survive a
    // reload, so their offers and accepted quests simply start over (no reward is lost — none was paid yet).
    public void Capture(SaveGameData data)
    {
        data.quests = new List<QuestSaveData>();
        foreach (QuestLogEntry entry in _entries)
        {
            if (entry.Quest.origin != QuestOrigin.Story || string.IsNullOrEmpty(entry.Quest.questId)) continue;
            data.quests.Add(new QuestSaveData
            {
                questId = entry.Quest.questId,
                giverId = entry.GiverId,
                status = entry.Status,
                progress = entry.Progress,
            });
        }
        foreach (QuestSaveData pending in _pending.Values) data.quests.Add(pending);
    }

    public void Restore(SaveGameData data)
    {
        _entries.Clear();
        _active.Clear();
        _pending.Clear();
        if (data.quests != null)
        {
            foreach (QuestSaveData saved in data.quests)
            {
                if (saved == null || string.IsNullOrEmpty(saved.questId)) continue;
                if (_findQuest == null)
                {
                    _pending[saved.questId] = saved;
                    continue;
                }
                QuestDefinition quest = _findQuest(saved.questId);
                if (quest != null) Apply(quest, saved);
            }
        }
        RebuildActiveList();
        ReconcileUnlocks();
        foreach (QuestLogEntry entry in _entries) OnQuestRegistered?.Invoke(entry);
    }

    // A save from before a quest's reward changed (or a restore order where the unlock set loads after the quests)
    // can hold a completed story quest whose coral is still locked: pay the unlock only, never seedlings again.
    private void ReconcileUnlocks()
    {
        foreach (QuestLogEntry entry in _entries)
            if (entry.Status == QuestStatus.Completed && entry.Quest.origin == QuestOrigin.Story)
                UnlockReward(entry.Quest);
    }

    private void UnlockReward(QuestDefinition quest)
    {
        if (quest.rewardUnlock != CoralType.BubbleCoral) _unlocks.Unlock(quest.rewardUnlock);
    }

    private QuestLogEntry RestorePending(QuestDefinition quest)
    {
        if (_pending.Count == 0 || string.IsNullOrEmpty(quest.questId) ||
            !_pending.TryGetValue(quest.questId, out QuestSaveData saved)) return null;
        _pending.Remove(quest.questId);
        QuestLogEntry entry = Apply(quest, saved);
        if (entry.Status == QuestStatus.Completed && quest.origin == QuestOrigin.Story) UnlockReward(quest);
        RebuildActiveList();
        OnQuestRegistered?.Invoke(entry);
        return entry;
    }

    // A saved active quest only comes back if its slot is free; otherwise it is offered again.
    private QuestLogEntry Apply(QuestDefinition quest, QuestSaveData saved)
    {
        var entry = new QuestLogEntry(quest, saved.giverId)
        {
            Status = saved.status,
            Progress = Mathf.Clamp(saved.progress, 0, Mathf.Max(0, quest.targetAmount)),
        };
        if (entry.Status == QuestStatus.Active && !HasFreeSlot(quest.origin))
        {
            entry.Status = QuestStatus.Available;
            entry.Progress = 0;
        }
        _entries.Add(entry);
        if (entry.Status == QuestStatus.Active)
            _active.Add(new RunningQuest
            {
                Entry = entry,
                HoldSeconds = entry.Progress,
                Holding = _wellness.Score >= quest.wellnessThreshold,
            });
        return entry;
    }

    public int GetProgress(QuestDefinition quest) => Find(quest)?.Entry.Progress ?? 0;

    public void NotifyTrashCollected(string trashId, string zoneId = "")
    {
        List<RunningQuest> quests = BeginIteration();
        try
        {
            foreach (RunningQuest active in quests)
                if (_active.Contains(active) && CountsTrash(active.Entry.Quest, trashId, zoneId))
                    AdvanceTo(active, active.Entry.Progress + 1);
        }
        finally { EndIteration(); }
    }

    public void NotifyCoralPlanted(CoralType coralType)
    {
        List<RunningQuest> quests = BeginIteration();
        try
        {
            foreach (RunningQuest active in quests)
            {
                QuestDefinition quest = active.Entry.Quest;
                if (!_active.Contains(active) || quest.questType != QuestType.CoralPlant) continue;
                if (!quest.anyCoralType && coralType != quest.coralType) continue;
                AdvanceTo(active, active.Entry.Progress + 1);
            }
        }
        finally { EndIteration(); }
    }

    public void Tick(float deltaTime)
    {
        List<RunningQuest> quests = BeginIteration();
        try
        {
            foreach (RunningQuest active in quests)
            {
                if (!_active.Contains(active)) continue;
                if (active.Entry.Quest.questType != QuestType.WellnessHold || !active.Holding) continue;

                active.HoldSeconds += deltaTime;
                int seconds = Mathf.FloorToInt(active.HoldSeconds);
                if (seconds != active.Entry.Progress) AdvanceTo(active, seconds);
            }
        }
        finally { EndIteration(); }
    }

    // An empty zoneId on the quest means everywhere; trash outside every zone only counts for those quests.
    private static bool CountsTrash(QuestDefinition quest, string trashId, string zoneId)
    {
        bool typeMatches = quest.questType == QuestType.TrashZoneClear
            || (quest.questType == QuestType.TrashTypeCollect && TrashId.Matches(trashId, quest.trashTag));
        if (!typeMatches) return false;
        return QuestZoneFilter.Matches(quest.zoneId, zoneId);
    }

    private void HandleScoreChanged(float score)
    {
        List<RunningQuest> quests = BeginIteration();
        try
        {
            foreach (RunningQuest active in quests)
            {
                if (!_active.Contains(active) || active.Entry.Quest.questType != QuestType.WellnessHold) continue;

                active.Holding = score >= active.Entry.Quest.wellnessThreshold;
                if (active.Holding) continue;

                active.HoldSeconds = 0f;
                SetProgress(active, 0);
            }
        }
        finally { EndIteration(); }
    }

    private void AdvanceTo(RunningQuest active, int progress)
    {
        SetProgress(active, progress);
        if (active.Entry.Progress >= active.Entry.Quest.targetAmount && _active.Contains(active)) Complete(active);
    }

    private void SetProgress(RunningQuest active, int progress)
    {
        if (active.Entry.Progress == progress) return;
        active.Entry.Progress = progress;
        OnQuestProgressChanged?.Invoke(active.Entry.Quest, progress);
    }

    // The single place where rewards are paid out.
    private void Complete(RunningQuest active)
    {
        QuestLogEntry completed = active.Entry;
        QuestDefinition quest = completed.Quest;
        completed.Status = QuestStatus.Completed;
        _active.Remove(active);
        RebuildActiveList();

        UnlockReward(quest);
        if (quest.rewardSeedlingAmount > 0)
            _seedlings?.Add(quest.rewardSeedlingType, quest.rewardSeedlingAmount);

        OnQuestCompleted?.Invoke(quest);
    }

    private RunningQuest Find(QuestDefinition quest)
    {
        if (quest == null) return null;
        foreach (RunningQuest active in _active)
            if (active.Entry.Quest == quest) return active;
        return null;
    }

    // Re-entrant: a listener may complete or start quests (and so notify again) while a notification runs.
    private List<RunningQuest> BeginIteration()
    {
        List<RunningQuest> list = _iterationDepth++ == 0 ? _iteration : new List<RunningQuest>();
        list.Clear();
        list.AddRange(_active);
        return list;
    }

    private void EndIteration() => _iterationDepth--;

    private void RebuildActiveList()
    {
        _activeQuests.Clear();
        foreach (RunningQuest active in _active)
            if (active.Entry.Quest.origin == QuestOrigin.Story) _activeQuests.Add(active.Entry.Quest);
        foreach (RunningQuest active in _active)
            if (active.Entry.Quest.origin != QuestOrigin.Story) _activeQuests.Add(active.Entry.Quest);
    }
}
