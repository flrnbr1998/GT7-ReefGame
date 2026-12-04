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
        Assert.IsNull(_service.ActiveStoryQuest);
    }

    [Test]
    public void TrashTypeCollect_IgnoresOtherTrashIds()
    {
        QuestDefinition quest = CreateQuest(QuestType.TrashTypeCollect, 1, "becher");
        _service.StartQuest(quest);

        _service.NotifyTrashCollected("strohhalm");
        _service.NotifyTrashCollected(string.Empty);

        Assert.AreEqual(0, _service.GetProgress(quest));
        Assert.AreSame(quest, _service.ActiveStoryQuest);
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
        Assert.AreSame(first, _service.ActiveStoryQuest);
    }

    // By reference: NUnit's collection equality calls into UnityEngine.Object.
    private void AssertActive(params QuestDefinition[] expected)
    {
        Assert.AreEqual(expected.Length, _service.ActiveQuests.Count);
        for (int i = 0; i < expected.Length; i++) Assert.AreSame(expected[i], _service.ActiveQuests[i], $"slot {i}");
    }

    private QuestDefinition Procedural(QuestType type, int target, string trashTag = "", string zoneId = "")
    {
        QuestDefinition quest = CreateQuest(type, target, trashTag);
        quest.origin = QuestOrigin.Procedural;
        quest.zoneId = zoneId;
        return quest;
    }

    [Test]
    public void Slots_OneStoryPlusTwoProcedural()
    {
        QuestDefinition story = CreateQuest(QuestType.TrashZoneClear, 3);
        QuestDefinition first = Procedural(QuestType.TrashZoneClear, 3);
        QuestDefinition second = Procedural(QuestType.TrashTypeCollect, 3, "becher");
        QuestDefinition third = Procedural(QuestType.TrashZoneClear, 3);

        Assert.IsTrue(_service.StartQuest(first));
        Assert.IsTrue(_service.CanStart(story), "procedural quests do not block the story slot");
        Assert.IsTrue(_service.StartQuest(story));
        Assert.IsTrue(_service.StartQuest(second));
        Assert.IsFalse(_service.CanStart(third));
        Assert.IsFalse(_service.StartQuest(third));

        AssertActive(story, first, second);
        Assert.AreSame(story, _service.ActiveStoryQuest);
        Assert.AreEqual(QuestSlots.Total, _service.ActiveQuests.Count);
    }

    [Test]
    public void Progress_CountsForEveryMatchingActiveQuest()
    {
        QuestDefinition story = CreateQuest(QuestType.TrashZoneClear, 5);
        QuestDefinition straws = Procedural(QuestType.TrashTypeCollect, 5, "strohhalm");
        QuestDefinition cups = Procedural(QuestType.TrashTypeCollect, 5, "becher");
        _service.StartQuest(story);
        _service.StartQuest(straws);
        _service.StartQuest(cups);

        _service.NotifyTrashCollected("Strohhalm");
        _service.NotifyTrashCollected("strohhalm");

        Assert.AreEqual(2, _service.GetProgress(story));
        Assert.AreEqual(2, _service.GetProgress(straws));
        Assert.AreEqual(0, _service.GetProgress(cups));
    }

    [Test]
    public void ZoneFilter_OnlyTrashFromThatZoneCounts_EmptyZoneMeansEverywhere()
    {
        QuestDefinition zoned = Procedural(QuestType.TrashZoneClear, 5, zoneId: "escarpment_n");
        QuestDefinition everywhere = CreateQuest(QuestType.TrashZoneClear, 5);
        _service.StartQuest(zoned);
        _service.StartQuest(everywhere);

        _service.NotifyTrashCollected("becher", "sandbank_s");
        _service.NotifyTrashCollected("becher", string.Empty);
        _service.NotifyTrashCollected("becher", "Escarpment_N");

        Assert.AreEqual(1, _service.GetProgress(zoned));
        Assert.AreEqual(3, _service.GetProgress(everywhere));
    }

    [Test]
    public void ZoneFilter_AlsoAppliesToTrashTypeQuests()
    {
        QuestDefinition quest = Procedural(QuestType.TrashTypeCollect, 5, "fass", "channel_c");
        _service.StartQuest(quest);

        _service.NotifyTrashCollected("fass", "fringe_w");
        _service.NotifyTrashCollected("becher", "channel_c");
        _service.NotifyTrashCollected("fass", "channel_c");

        Assert.AreEqual(1, _service.GetProgress(quest));
    }

    [Test]
    public void Completion_PaysSeedlingsAndUnlock()
    {
        var unlocks = new TradeFakeUnlocks();
        var seedlings = new CoralSeedlingService(new List<SeedlingStock>());
        var service = new QuestService(unlocks, new FakeWellness(), seedlings);
        QuestDefinition quest = CreateQuest(QuestType.TrashZoneClear, 1);
        quest.rewardUnlock = CoralType.TreeCoral;
        quest.rewardSeedlingType = CoralType.TreeCoral;
        quest.rewardSeedlingAmount = 3;
        int seedlingsWhenCompleted = -1;
        service.OnQuestCompleted += _ => seedlingsWhenCompleted = seedlings.GetCount(CoralType.TreeCoral);

        service.StartQuest(quest);
        service.NotifyTrashCollected("becher");

        Assert.IsTrue(unlocks.IsUnlocked(CoralType.TreeCoral));
        Assert.AreEqual(3, seedlings.GetCount(CoralType.TreeCoral));
        Assert.AreEqual(3, seedlingsWhenCompleted, "paid before listeners hear of the completion");
    }

    [Test]
    public void CompleteQuest_FinishesEarly_AndPays()
    {
        var seedlings = new CoralSeedlingService(new List<SeedlingStock>());
        var service = new QuestService(new FakeUnlocks(), new FakeWellness(), seedlings);
        QuestDefinition quest = Procedural(QuestType.TrashZoneClear, 6, zoneId: "a");
        quest.rewardSeedlingAmount = 2;
        service.StartQuest(quest);

        Assert.IsTrue(service.CompleteQuest(quest));

        Assert.AreEqual(QuestStatus.Completed, service.GetEntry(quest).Status);
        Assert.AreEqual(6, service.GetEntry(quest).Progress);
        Assert.AreEqual(2, seedlings.GetCount(CoralType.BubbleCoral));
        Assert.IsFalse(service.CompleteQuest(quest), "not active any more");
    }

    [Test]
    public void Withdraw_OnlyRemovesAvailableEntries()
    {
        QuestDefinition offered = Procedural(QuestType.TrashZoneClear, 3);
        QuestDefinition running = Procedural(QuestType.TrashZoneClear, 3);
        _service.RegisterAvailable(offered, "Krabbe");
        _service.StartQuest(running);
        QuestDefinition withdrawn = null;
        _service.OnQuestWithdrawn += q => withdrawn = q;

        Assert.IsFalse(_service.Withdraw(running));
        Assert.IsTrue(_service.Withdraw(offered));

        Assert.AreSame(offered, withdrawn);
        Assert.IsNull(_service.GetEntry(offered));
        Assert.IsNotNull(_service.GetEntry(running));
    }

    [Test]
    public void Abandon_EndsAnActiveQuest_WithoutReward_AndFreesItsSlot()
    {
        var seedlings = new CoralSeedlingService(new List<SeedlingStock>());
        var service = new QuestService(new FakeUnlocks(), new FakeWellness(), seedlings);
        QuestDefinition first = Procedural(QuestType.TrashZoneClear, 3);
        QuestDefinition second = Procedural(QuestType.TrashZoneClear, 3);
        QuestDefinition third = Procedural(QuestType.TrashZoneClear, 3);
        first.rewardSeedlingAmount = 2;
        service.StartQuest(first);
        service.StartQuest(second);
        Assert.IsFalse(service.CanStart(third), "both procedural slots taken");
        QuestDefinition withdrawn = null;
        bool completed = false;
        service.OnQuestWithdrawn += q => withdrawn = q;
        service.OnQuestCompleted += _ => completed = true;

        Assert.IsTrue(service.Abandon(first));

        Assert.AreSame(first, withdrawn);
        Assert.IsFalse(completed);
        Assert.IsFalse(service.IsActive(first));
        Assert.IsNull(service.GetEntry(first));
        Assert.AreEqual(0, seedlings.GetCount(CoralType.BubbleCoral));
        Assert.IsTrue(service.CanStart(third));
        Assert.IsFalse(service.Abandon(first), "not active any more");
    }

    [Test]
    public void AssignGiver_ChangesTheLoggedGiver()
    {
        QuestDefinition quest = Procedural(QuestType.TrashZoneClear, 3);
        _service.RegisterAvailable(quest, "Krabbe");

        _service.AssignGiver(quest, "Schildkröte Selma");

        Assert.AreEqual("Schildkröte Selma", _service.GetEntry(quest).GiverId);
    }

    [Test]
    public void CompletingOneQuest_LetsTheOthersKeepCounting()
    {
        QuestDefinition quick = Procedural(QuestType.TrashZoneClear, 1);
        QuestDefinition slow = Procedural(QuestType.TrashZoneClear, 3);
        _service.StartQuest(quick);
        _service.StartQuest(slow);

        _service.NotifyTrashCollected("becher");
        _service.NotifyTrashCollected("becher");

        Assert.AreEqual(QuestStatus.Completed, _service.GetEntry(quick).Status);
        Assert.AreEqual(2, _service.GetProgress(slow));
        AssertActive(slow);
    }
}
