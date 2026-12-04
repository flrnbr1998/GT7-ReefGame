using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// Walks the real story chains (StoryQuestContent) through QuestService the way the NPC handlers do.
public class StoryChainFlowTests
{
    private sealed class StillWellness : IWellnessService
    {
        public float Score => 1f;
        public event Action<float> OnScoreChanged { add { } remove { } }
        public void Recalculate(float coralCount, float trashCount, float habitatBonus) { }
    }

    private readonly List<QuestDefinition> _created = new List<QuestDefinition>();
    private CoralUnlockService _unlocks;
    private CoralSeedlingService _seedlings;
    private QuestService _quests;
    private Dictionary<string, QuestDefinition> _byId;

    [SetUp]
    public void SetUp()
    {
        _unlocks = new CoralUnlockService();
        _seedlings = new CoralSeedlingService(null);
        _quests = new QuestService(_unlocks, new StillWellness(), _seedlings);
        _byId = new Dictionary<string, QuestDefinition>();
        foreach (StoryQuestSpec spec in StoryQuestContent.AllQuests)
        {
            var quest = ScriptableObject.CreateInstance<QuestDefinition>();
            StoryQuestContent.Apply(spec, quest, spec.ZoneGeology.HasValue ? QuestZoneFilter.ForGeology(spec.ZoneGeology.Value) : string.Empty);
            _byId[spec.QuestId] = quest;
            _created.Add(quest);
        }
    }

    [TearDown]
    public void TearDown()
    {
        foreach (QuestDefinition quest in _created) UnityEngine.Object.DestroyImmediate(quest);
        _created.Clear();
    }

    private void Run(string id, Action finish)
    {
        QuestDefinition quest = _byId[id];
        _quests.RegisterAvailable(quest, "Schildkröte");
        Assert.That(_quests.CanStart(quest), Is.True, id + " must be startable");
        Assert.That(_quests.StartQuest(quest), Is.True);
        finish();
        Assert.That(_quests.GetEntry(quest).Status, Is.EqualTo(QuestStatus.Completed), id + " must complete");
    }

    [Test]
    public void TurtleChain_UnlocksTreeThenRedThenStaghorn()
    {
        Run("turtle_01", () => { for (int i = 0; i < 4; i++) _quests.NotifyTrashCollected("strohhalm", "sandplain_sw"); });
        Assert.That(_unlocks.IsUnlocked(CoralType.TreeCoral), Is.True);

        Run("turtle_02", () => { for (int i = 0; i < 3; i++) _quests.NotifyCoralPlanted(CoralType.TreeCoral); });
        Assert.That(_unlocks.IsUnlocked(CoralType.RedCoral), Is.True);
        Assert.That(_seedlings.GetCount(CoralType.RedCoral), Is.EqualTo(2));

        Run("turtle_03", () =>
        {
            _quests.NotifyTrashCollected("becher", "fringe_c");
            _quests.NotifyTrashCollected("becher", "fringe_c_2");
            for (int i = 0; i < 4; i++) _quests.NotifyTrashCollected("fass", "fringe_c");
        });
        Assert.That(_unlocks.IsUnlocked(CoralType.StaghornCoral), Is.True);
    }

    [Test]
    public void Turtle02_OnlyCountsTreeCorals()
    {
        Run("turtle_01", () => { for (int i = 0; i < 4; i++) _quests.NotifyTrashCollected("strohhalm", ""); });
        QuestDefinition quest = _byId["turtle_02"];
        _quests.StartQuest(quest);
        _quests.NotifyCoralPlanted(CoralType.BubbleCoral);
        _quests.NotifyCoralPlanted(CoralType.RedCoral);
        Assert.That(_quests.GetProgress(quest), Is.EqualTo(0));
        _quests.NotifyCoralPlanted(CoralType.TreeCoral);
        Assert.That(_quests.GetProgress(quest), Is.EqualTo(1));
    }

    [Test]
    public void Turtle03_IgnoresTrashOutsideRiffsaumZones()
    {
        QuestDefinition quest = _byId["turtle_03"];
        _quests.StartQuest(quest);
        _quests.NotifyTrashCollected("becher", "escarpment_s");
        _quests.NotifyTrashCollected("becher", "");
        Assert.That(_quests.GetProgress(quest), Is.EqualTo(0));
        _quests.NotifyTrashCollected("becher", "FRINGE_C");
        Assert.That(_quests.GetProgress(quest), Is.EqualTo(1));
    }

    [Test]
    public void Restore_CompletedStoryQuestWithMissingUnlock_PaysUnlockOnly()
    {
        var data = new SaveGameData { unlockedCorals = new List<CoralType> { CoralType.BubbleCoral, CoralType.TreeCoral } };
        data.quests.Add(new QuestSaveData { questId = "turtle_01", status = QuestStatus.Completed });
        data.quests.Add(new QuestSaveData { questId = "turtle_02", status = QuestStatus.Completed });
        _quests.SetQuestLookup(id => _byId.TryGetValue(id, out QuestDefinition q) ? q : null);

        _unlocks.Restore(data);
        _quests.Restore(data);

        Assert.That(_unlocks.IsUnlocked(CoralType.RedCoral), Is.True);
        Assert.That(_seedlings.GetCount(CoralType.RedCoral), Is.EqualTo(0), "no seedlings again");
    }

    [Test]
    public void Restore_UnlockSetLoadedAfterTheQuests_StillEndsUpUnlocked()
    {
        var data = new SaveGameData { unlockedCorals = new List<CoralType> { CoralType.BubbleCoral } };
        data.quests.Add(new QuestSaveData { questId = "turtle_02", status = QuestStatus.Completed });
        _quests.SetQuestLookup(id => _byId.TryGetValue(id, out QuestDefinition q) ? q : null);

        _quests.Restore(data);
        _unlocks.Restore(data);

        Assert.That(_unlocks.IsUnlocked(CoralType.RedCoral), Is.True);
    }

    [Test]
    public void Restore_WithoutCatalog_PendingCompletedQuestUnlocksWhenTheGiverAsks()
    {
        var data = new SaveGameData();
        data.quests.Add(new QuestSaveData { questId = "turtle_02", status = QuestStatus.Completed });
        _quests.Restore(data);
        Assert.That(_unlocks.IsUnlocked(CoralType.RedCoral), Is.False);

        _quests.GetEntry(_byId["turtle_02"]);

        Assert.That(_unlocks.IsUnlocked(CoralType.RedCoral), Is.True);
    }

    [Test]
    public void QuestCatalogAsset_ListsEveryStoryQuest()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<QuestCatalog>("Assets/Settings/QuestCatalog.asset");
        Assert.That(catalog, Is.Not.Null);
        string[] missing = StoryQuestContent.AllQuests.Select(q => q.QuestId).Where(id => catalog.Find(id) == null).ToArray();
        Assert.That(missing, Is.Empty, "a save drops completed quests missing here — run Riff → Create Example Dialogs");
    }

    [Test]
    public void ZoneFilter_EmptyExactAndGeology()
    {
        Assert.That(QuestZoneFilter.Matches("", "x"), Is.True);
        Assert.That(QuestZoneFilter.Matches("", ""), Is.True);
        Assert.That(QuestZoneFilter.Matches("fringe_c", "FRINGE_C"), Is.True);
        Assert.That(QuestZoneFilter.Matches("fringe_c", "fringe_c_2"), Is.False);
        Assert.That(QuestZoneFilter.Matches("fringe_*", "fringe_c_2"), Is.True);
        Assert.That(QuestZoneFilter.Matches("fringe_*", "fringe_n"), Is.True);
        Assert.That(QuestZoneFilter.Matches("fringe_*", "escarpment_n"), Is.False);
        Assert.That(QuestZoneFilter.Matches("fringe_*", ""), Is.False);
        Assert.That(QuestZoneFilter.Matches("*", "fringe_n"), Is.False);
        Assert.That(QuestZoneFilter.GeologyName("fringe_*"), Is.EqualTo("Riffsaum"));
        Assert.That(QuestZoneFilter.GeologyName("fringe_c"), Is.Null);
    }
}
