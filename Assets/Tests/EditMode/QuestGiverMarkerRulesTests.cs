using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class QuestGiverMarkerRulesTests
{
    private sealed class FakeWellness : IWellnessService
    {
        public float Score { get; set; } = 1f;
        public event Action<float> OnScoreChanged { add { } remove { } }
        public void Recalculate(float coralCount, float trashCount, float habitatBonus) { }
    }

    private sealed class FakeUnlocks : ICoralUnlockService
    {
        public event Action<CoralType> OnCoralUnlocked { add { } remove { } }
        public event Action OnUnlocksRestored { add { } remove { } }
        public IReadOnlyCollection<CoralType> Unlocked => new[] { CoralType.BubbleCoral };
        public bool IsUnlocked(CoralType coralType) => true;
        public void Unlock(CoralType coralType) { }
        public void RestoreUnlocked(IEnumerable<CoralType> unlocked) { }
    }

    private readonly List<QuestDefinition> _created = new List<QuestDefinition>();
    private QuestService _quests;

    [SetUp]
    public void SetUp() => _quests = new QuestService(new FakeUnlocks(), new FakeWellness());

    [TearDown]
    public void TearDown()
    {
        foreach (QuestDefinition quest in _created) UnityEngine.Object.DestroyImmediate(quest);
        _created.Clear();
    }

    private QuestDefinition Quest(string zoneId = "")
    {
        var quest = ScriptableObject.CreateInstance<QuestDefinition>();
        quest.questId = $"marker_{_created.Count}";
        quest.questType = QuestType.TrashZoneClear;
        quest.targetAmount = 3;
        quest.zoneId = zoneId;
        _created.Add(quest);
        return quest;
    }

    [Test]
    public void StoryGiver_AvailableThenActiveThenNone()
    {
        QuestDefinition quest = Quest();
        Assert.AreEqual(QuestGiverMarkerState.None, QuestGiverMarkerRules.ForGiver(_quests.Entries, "Krabbe Kalle"));

        _quests.RegisterAvailable(quest, "Krabbe Kalle");
        Assert.AreEqual(QuestGiverMarkerState.Available, QuestGiverMarkerRules.ForGiver(_quests.Entries, "Krabbe Kalle"));
        Assert.AreEqual(QuestGiverMarkerState.None, QuestGiverMarkerRules.ForGiver(_quests.Entries, "Schildkröte Selma"));

        _quests.StartQuest(quest);
        Assert.AreEqual(QuestGiverMarkerState.Active, QuestGiverMarkerRules.ForGiver(_quests.Entries, "Krabbe Kalle"));

        _quests.CompleteQuest(quest);
        Assert.AreEqual(QuestGiverMarkerState.None, QuestGiverMarkerRules.ForGiver(_quests.Entries, "Krabbe Kalle"));
    }

    [Test]
    public void Courier_PendingOfferIsAvailable_NoOfferIsNone()
    {
        var offer = new QuestOffer(Quest(), new ProceduralQuestCandidate { Kind = ProceduralQuestKind.ZoneCleanup }, 0f);
        Assert.AreEqual(QuestGiverMarkerState.Available, QuestGiverMarkerRules.ForOffer(offer));
        Assert.AreEqual(QuestGiverMarkerState.None, QuestGiverMarkerRules.ForOffer(null));
    }

    [Test]
    public void Combine_MoreUrgentStateWins()
    {
        Assert.AreEqual(QuestGiverMarkerState.Available,
            QuestGiverMarkerRules.Combine(QuestGiverMarkerState.Active, QuestGiverMarkerState.Available));
        Assert.AreEqual(QuestGiverMarkerState.Active,
            QuestGiverMarkerRules.Combine(QuestGiverMarkerState.Active, QuestGiverMarkerState.None));
    }

    [Test]
    public void QuestTargetZone_OnlyActiveZoneQuests_CaseInsensitive()
    {
        QuestDefinition quest = Quest("escarpment_n");
        Assert.IsFalse(QuestGiverMarkerRules.IsQuestTargetZone(_quests.ActiveQuests, "escarpment_n"));
        _quests.StartQuest(quest);
        Assert.IsTrue(QuestGiverMarkerRules.IsQuestTargetZone(_quests.ActiveQuests, "Escarpment_N"));
        Assert.IsFalse(QuestGiverMarkerRules.IsQuestTargetZone(_quests.ActiveQuests, "channel_c"));
        Assert.IsFalse(QuestGiverMarkerRules.IsQuestTargetZone(_quests.ActiveQuests, ""));
    }
}
