using System;
using System.Collections.Generic;
using UnityEngine;

public class QuestService : IQuestService
{
    public QuestDefinition ActiveQuest => _active?.Quest;
    public IReadOnlyList<QuestLogEntry> Entries => _entries;

    public event Action<QuestLogEntry> OnQuestRegistered;
    public event Action<QuestDefinition> OnQuestStarted;
    public event Action<QuestDefinition, int> OnQuestProgressChanged;
    public event Action<QuestDefinition> OnQuestCompleted;

    private readonly ICoralUnlockService _unlocks;
    private readonly IWellnessService _wellness;
    private readonly List<QuestLogEntry> _entries = new List<QuestLogEntry>();

    // Only one quest is active at a time; the entry list already supports more if that ever changes.
    private QuestLogEntry _active;
    private float _holdSeconds;
    private bool _holding;

    public QuestService(ICoralUnlockService unlocks, IWellnessService wellness)
    {
        _unlocks = unlocks;
        _wellness = wellness;
        _wellness.OnScoreChanged += HandleScoreChanged;
    }

    public void RegisterAvailable(QuestDefinition quest, string giverId)
    {
        if (quest == null || GetEntry(quest) != null) return;

        var entry = new QuestLogEntry(quest, giverId);
        _entries.Add(entry);
        OnQuestRegistered?.Invoke(entry);
    }

    public bool StartQuest(QuestDefinition quest)
    {
        if (quest == null || _active != null) return false;

        QuestLogEntry entry = GetEntry(quest);
        if (entry == null)
        {
            RegisterAvailable(quest, string.Empty);
            entry = GetEntry(quest);
        }
        if (entry.Status != QuestStatus.Available) return false;

        entry.Status = QuestStatus.Active;
        entry.Progress = 0;
        _active = entry;
        _holdSeconds = 0f;
        _holding = _wellness.Score >= quest.wellnessThreshold;

        OnQuestStarted?.Invoke(quest);
        return true;
    }

    public QuestLogEntry GetEntry(QuestDefinition quest)
    {
        if (quest == null) return null;
        foreach (QuestLogEntry entry in _entries)
            if (entry.Quest == quest) return entry;
        return null;
    }

    public int GetProgress() => _active?.Progress ?? 0;

    public void NotifyTrashCollected(string trashTag)
    {
        if (_active == null) return;

        QuestDefinition quest = _active.Quest;
        // zoneId is not evaluated until ReefZone exists.
        bool counts = quest.questType == QuestType.TrashZoneClear
            || (quest.questType == QuestType.TrashTypeCollect && TrashId.Matches(trashTag, quest.trashTag));

        if (counts) AdvanceTo(_active.Progress + 1);
    }

    public void NotifyCoralPlanted(CoralType coralType)
    {
        if (_active == null || _active.Quest.questType != QuestType.CoralPlant) return;
        if (!_active.Quest.anyCoralType && coralType != _active.Quest.coralType) return;
        AdvanceTo(_active.Progress + 1);
    }

    public void Tick(float deltaTime)
    {
        if (!IsWellnessHoldActive || !_holding) return;

        _holdSeconds += deltaTime;
        int seconds = Mathf.FloorToInt(_holdSeconds);
        if (seconds != _active.Progress) AdvanceTo(seconds);
    }

    private bool IsWellnessHoldActive =>
        _active != null && _active.Quest.questType == QuestType.WellnessHold;

    private void HandleScoreChanged(float score)
    {
        if (!IsWellnessHoldActive) return;

        _holding = score >= _active.Quest.wellnessThreshold;
        if (_holding) return;

        _holdSeconds = 0f;
        SetProgress(0);
    }

    private void AdvanceTo(int progress)
    {
        SetProgress(progress);
        if (_active.Progress >= _active.Quest.targetAmount) Complete();
    }

    private void SetProgress(int progress)
    {
        if (_active.Progress == progress) return;
        _active.Progress = progress;
        OnQuestProgressChanged?.Invoke(_active.Quest, progress);
    }

    private void Complete()
    {
        QuestLogEntry completed = _active;
        completed.Status = QuestStatus.Completed;
        _active = null;
        OnQuestCompleted?.Invoke(completed.Quest);

        if (completed.Quest.rewardUnlock != CoralType.BubbleCoral)
            _unlocks.Unlock(completed.Quest.rewardUnlock);
    }
}
