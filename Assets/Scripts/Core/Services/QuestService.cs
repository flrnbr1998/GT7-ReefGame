using System;
using UnityEngine;

public class QuestService : IQuestService
{
    public QuestDefinition ActiveQuest { get; private set; }
    public event Action<QuestDefinition> OnQuestCompleted;

    private readonly ICoralUnlockService _unlocks;
    private readonly IWellnessService _wellness;

    private int _progress;
    private float _holdSeconds;
    private bool _holding;

    public QuestService(ICoralUnlockService unlocks, IWellnessService wellness)
    {
        _unlocks = unlocks;
        _wellness = wellness;
        _wellness.OnScoreChanged += HandleScoreChanged;
    }

    public void StartQuest(QuestDefinition quest)
    {
        if (quest == null) return;

        ActiveQuest = quest;
        _progress = 0;
        _holdSeconds = 0f;
        _holding = _wellness.Score >= quest.wellnessThreshold;
    }

    public int GetProgress() => _progress;

    public void NotifyTrashCollected(string trashTag)
    {
        if (ActiveQuest == null) return;

        // zoneId is not evaluated until ReefZone exists.
        bool counts = ActiveQuest.questType == QuestType.TrashZoneClear
            || (ActiveQuest.questType == QuestType.TrashTypeCollect && trashTag == ActiveQuest.trashTag);

        if (counts) SetProgress(_progress + 1);
    }

    public void NotifyCoralPlanted(CoralType coralType)
    {
        if (ActiveQuest == null || ActiveQuest.questType != QuestType.CoralPlant) return;
        SetProgress(_progress + 1);
    }

    public void Tick(float deltaTime)
    {
        if (!IsWellnessHoldActive || !_holding) return;

        _holdSeconds += deltaTime;
        SetProgress(Mathf.FloorToInt(_holdSeconds));
    }

    private bool IsWellnessHoldActive =>
        ActiveQuest != null && ActiveQuest.questType == QuestType.WellnessHold;

    private void HandleScoreChanged(float score)
    {
        if (!IsWellnessHoldActive) return;

        _holding = score >= ActiveQuest.wellnessThreshold;
        if (_holding) return;

        _holdSeconds = 0f;
        _progress = 0;
    }

    private void SetProgress(int progress)
    {
        _progress = progress;
        if (_progress < ActiveQuest.targetAmount) return;

        QuestDefinition completed = ActiveQuest;
        ActiveQuest = null;
        OnQuestCompleted?.Invoke(completed);

        if (completed.rewardUnlock != CoralType.BubbleCoral)
            _unlocks.Unlock(completed.rewardUnlock);
    }
}
