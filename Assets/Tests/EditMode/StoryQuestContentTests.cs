using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class StoryQuestContentTests
{
    [Test]
    public void EveryCoralExceptTheStartCoral_HasExactlyOneUnlockQuest()
    {
        foreach (CoralType type in (CoralType[])Enum.GetValues(typeof(CoralType)))
        {
            int count = StoryQuestContent.QuestsUnlocking(type).Count();
            if (type == CoralUnlockService.StartCoral)
                Assert.That(count, Is.EqualTo(0), "the start coral is never a reward");
            else
                Assert.That(count, Is.EqualTo(1), $"{type} must be unlocked by exactly one story quest");
        }
    }

    [TestCase(CoralType.RandomCoral, AnimalType.Crab, 0)]
    [TestCase(CoralType.TreeCoral, AnimalType.Turtle, 0)]
    [TestCase(CoralType.StaghornCoral, AnimalType.Turtle, 2)]
    [TestCase(CoralType.RedCoral, AnimalType.MantaRay, 2)]
    public void UnlockQuests_SitWhereTheDesignSaysSo(CoralType type, AnimalType giver, int index)
    {
        StoryQuestSpec quest = StoryQuestContent.QuestsUnlocking(type).Single();
        Assert.That(StoryQuestContent.ChainFor(giver).Quests[index], Is.SameAs(quest));
    }

    [Test]
    public void UnlockQuests_AlsoGiveSeedlingsOfTheUnlockedCoral()
    {
        foreach (StoryQuestSpec quest in StoryQuestContent.AllQuests.Where(q => q.Unlock.HasValue))
        {
            Assert.That(quest.SeedlingType, Is.EqualTo(quest.Unlock.Value), quest.QuestId);
            Assert.That(quest.SeedlingAmount, Is.GreaterThan(0), quest.QuestId);
        }
    }

    [Test]
    public void TurtleAndMantaRay_HaveThreeQuestsEach_AllStoryAndUnique()
    {
        Assert.That(StoryQuestContent.Turtle.Quests.Count, Is.EqualTo(3));
        Assert.That(StoryQuestContent.MantaRay.Quests.Count, Is.EqualTo(3));
        var ids = StoryQuestContent.AllQuests.Select(q => q.QuestId).ToList();
        Assert.That(ids.Distinct().Count(), Is.EqualTo(ids.Count));
        var assets = StoryQuestContent.AllQuests.Select(q => q.AssetName).ToList();
        Assert.That(assets.Distinct().Count(), Is.EqualTo(assets.Count));
    }

    [Test]
    public void Chains_MixTheQuestTypes()
    {
        foreach (StoryChainSpec chain in new[] { StoryQuestContent.Turtle, StoryQuestContent.MantaRay })
            Assert.That(chain.Quests.Select(q => q.Type).Distinct().Count(), Is.EqualTo(3), chain.SpeakerName);
    }

    [Test]
    public void TrashQuests_UseTrashIdsThatSpawn()
    {
        string[] spawning = { "becher", "strohhalm", "fass", "random", "pylon", "absperrung", "stuhl", "tisch" };
        foreach (StoryQuestSpec quest in StoryQuestContent.AllQuests.Where(q => q.Type == QuestType.TrashTypeCollect))
            Assert.That(spawning.Any(id => TrashId.Matches(id, quest.TrashId)), Is.True, quest.QuestId);
    }

    [Test]
    public void Apply_CopiesEveryFieldIntoTheQuestAsset()
    {
        StoryQuestSpec spec = StoryQuestContent.Turtle.Quests[2];
        var quest = ScriptableObject.CreateInstance<QuestDefinition>();
        try
        {
            StoryQuestContent.Apply(spec, quest, "fringe_c");
            Assert.That(quest.questId, Is.EqualTo("turtle_03"));
            Assert.That(quest.origin, Is.EqualTo(QuestOrigin.Story));
            Assert.That(quest.questType, Is.EqualTo(QuestType.TrashZoneClear));
            Assert.That(quest.zoneId, Is.EqualTo("fringe_c"));
            Assert.That(quest.rewardUnlock, Is.EqualTo(CoralType.StaghornCoral));
            Assert.That(quest.rewardSeedlingAmount, Is.EqualTo(spec.SeedlingAmount));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(quest);
        }
    }

    [Test]
    public void Apply_QuestWithoutUnlock_UnlocksNothing()
    {
        var quest = ScriptableObject.CreateInstance<QuestDefinition>();
        try
        {
            StoryQuestContent.Apply(StoryQuestContent.Crab.Quests[1], quest, null);
            Assert.That(quest.rewardUnlock, Is.EqualTo(CoralType.BubbleCoral), "BubbleCoral = no unlock in QuestService");
            Assert.That(quest.zoneId, Is.Empty);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(quest);
        }
    }
}
