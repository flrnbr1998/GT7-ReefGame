using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class QuestServiceTests
{
    private sealed class FakeWellness : IWellnessService
    {
        public float Score { get; set; } = 1f;
        public event Action<float> OnScoreChanged { add { } remove { } }
        public void Recalculate(float coralCount, float trashCount) { }
    }

    private sealed class FakeUnlocks : ICoralUnlockService
    {
        public event Action<CoralType> OnCoralUnlocked { add { } remove { } }
        public bool IsUnlocked(CoralType coralType) => true;
        public void Unlock(CoralType coralType) { }
    }

    private readonly List<QuestDefinition> _created = new List<QuestDefinition>();
    private QuestService _service;

    [SetUp]
    public void SetUp() => _service = new QuestService(new FakeUnlocks(), new FakeWellness());

    [TearDown]
    public void TearDown()
    {
        foreach (QuestDefinition quest in _created) UnityEngine.Object.DestroyImmediate(quest);
        _created.Clear();
    }

    private QuestDefinition CreateQuest(QuestType type, int target, string trashTag = "")
    {
        var quest = ScriptableObject.CreateInstance<QuestDefinition>();
        quest.questId = $"test_{_created.Count}";
        quest.questType = type;
        quest.targetAmount = target;
        quest.trashTag = trashTag;
        _created.Add(quest);
        return quest;
    }

    [Test]
    public void TrashZoneClear_CountsEveryTrash_AndCompletes()
    {
        QuestDefinition quest = CreateQuest(QuestType.TrashZoneClear, 3);
        var progress = new List<int>();
        QuestDefinition completed = null;
        _service.OnQuestProgressChanged += (_, value) => progress.Add(value);
        _service.OnQuestCompleted += q => completed = q;

        _service.RegisterAvailable(quest, "crab");
        Assert.IsTrue(_service.StartQuest(quest));

        _service.NotifyTrashCollected("becher");
        _service.NotifyTrashCollected("strohhalm");
        _service.NotifyTrashCollected(string.Empty);

        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, progress);
        Assert.AreSame(quest, completed);
        Assert.AreEqual(QuestStatus.Completed, _service.GetEntry(quest).Status);
        Assert.IsNull(_service.ActiveQuest);
    }

    [Test]
    public void TrashTypeCollect_IgnoresOtherTrashIds()
    {
        QuestDefinition quest = CreateQuest(QuestType.TrashTypeCollect, 1, "becher");
        _service.StartQuest(quest);

        _service.NotifyTrashCollected("strohhalm");
        _service.NotifyTrashCollected(string.Empty);

        Assert.AreEqual(0, _service.GetProgress());
        Assert.AreSame(quest, _service.ActiveQuest);
    }

    [Test]
    public void TrashTypeCollect_MatchesTrashIdIgnoringCase()
    {
        QuestDefinition quest = CreateQuest(QuestType.TrashTypeCollect, 1, "Becher");
        QuestDefinition completed = null;
        _service.OnQuestCompleted += q => completed = q;
        _service.StartQuest(quest);

        _service.NotifyTrashCollected("becher");

        Assert.AreSame(quest, completed);
    }

    [Test]
    public void StartQuest_WhileAnotherIsActive_ReturnsFalse()
    {
        QuestDefinition first = CreateQuest(QuestType.TrashZoneClear, 3);
        QuestDefinition second = CreateQuest(QuestType.TrashZoneClear, 3);

        Assert.IsTrue(_service.StartQuest(first));
        Assert.IsFalse(_service.StartQuest(second));
        Assert.AreSame(first, _service.ActiveQuest);
    }
}
