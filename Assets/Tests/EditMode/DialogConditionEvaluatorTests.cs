using NUnit.Framework;

public class DialogConditionEvaluatorTests
{
    private DialogTestAssets _assets;
    private DialogFakeWellness _wellness;
    private QuestService _quests;
    private DialogConditionEvaluator _evaluator;

    [SetUp]
    public void SetUp()
    {
        _assets = new DialogTestAssets();
        _wellness = new DialogFakeWellness();
        _quests = new QuestService(new DialogFakeUnlocks(), _wellness);
        _evaluator = new DialogConditionEvaluator(_quests, _wellness);
    }

    [TearDown]
    public void TearDown() => _assets.Dispose();

    private static DialogCondition Condition(DialogConditionType type, string questId = "", float wellness = 0f) =>
        new DialogCondition { type = type, questId = questId, wellness = wellness };

    private void Complete(QuestDefinition quest)
    {
        _quests.StartQuest(quest);
        _quests.NotifyTrashCollected("becher");
    }

    [Test]
    public void Always_IsMet()
    {
        Assert.IsTrue(_evaluator.IsMet(DialogCondition.Always, null));
    }

    [Test]
    public void NoActiveQuest_FollowsTheQuestService()
    {
        QuestDefinition quest = _assets.Quest("q1");
        Assert.IsTrue(_evaluator.IsMet(Condition(DialogConditionType.NoActiveQuest), quest));

        _quests.StartQuest(quest);
        Assert.IsFalse(_evaluator.IsMet(Condition(DialogConditionType.NoActiveQuest), quest));
    }

    [Test]
    public void WellnessAtLeast_ComparesInclusive()
    {
        _wellness.Score = 1.3f;
        Assert.IsTrue(_evaluator.IsMet(Condition(DialogConditionType.WellnessAtLeast, wellness: 1.3f), null));
        Assert.IsFalse(_evaluator.IsMet(Condition(DialogConditionType.WellnessAtLeast, wellness: 1.31f), null));
    }

    [Test]
    public void QuestAvailable_OnlyWhileStartable()
    {
        QuestDefinition current = _assets.Quest("crab_1");
        QuestDefinition other = _assets.Quest("turtle_1");
        _quests.RegisterAvailable(current, "Krabbe");
        DialogCondition available = Condition(DialogConditionType.QuestAvailable);

        Assert.IsTrue(_evaluator.IsMet(available, current));

        _quests.StartQuest(other);
        Assert.IsFalse(_evaluator.IsMet(available, current), "another active quest blocks starting");
    }

    [Test]
    public void QuestAvailable_UnregisteredQuestIsOfferable_NullIsNot()
    {
        Assert.IsTrue(_evaluator.IsMet(Condition(DialogConditionType.QuestAvailable), _assets.Quest("fresh")));
        Assert.IsFalse(_evaluator.IsMet(Condition(DialogConditionType.QuestAvailable), null));
    }

    [Test]
    public void QuestActive_OnlyForTheCurrentQuest()
    {
        QuestDefinition current = _assets.Quest("crab_1");
        QuestDefinition other = _assets.Quest("turtle_1");
        DialogCondition active = Condition(DialogConditionType.QuestActive);

        Assert.IsFalse(_evaluator.IsMet(active, current));
        _quests.StartQuest(other);
        Assert.IsFalse(_evaluator.IsMet(active, current));
    }

    [Test]
    public void QuestActive_TrueAfterStart()
    {
        QuestDefinition current = _assets.Quest("crab_1");
        _quests.StartQuest(current);
        Assert.IsTrue(_evaluator.IsMet(Condition(DialogConditionType.QuestActive), current));
    }

    [Test]
    public void QuestCompleted_WithoutId_MeansChainDone()
    {
        Assert.IsTrue(_evaluator.IsMet(Condition(DialogConditionType.QuestCompleted), null));
        Assert.IsFalse(_evaluator.IsMet(Condition(DialogConditionType.QuestCompleted), _assets.Quest("crab_1")));
    }

    [Test]
    public void QuestCompleted_WithId_ChecksThatQuest()
    {
        QuestDefinition first = _assets.Quest("crab_1");
        QuestDefinition second = _assets.Quest("crab_2");
        DialogCondition firstDone = Condition(DialogConditionType.QuestCompleted, "crab_1");

        Assert.IsFalse(_evaluator.IsMet(firstDone, second), "unknown to the log yet");
        Complete(first);
        Assert.IsTrue(_evaluator.IsMet(firstDone, second));
    }

    [Test]
    public void QuestId_OverridesTheCurrentQuest()
    {
        QuestDefinition current = _assets.Quest("crab_2");
        QuestDefinition named = _assets.Quest("crab_1");
        _quests.StartQuest(named);

        Assert.IsTrue(_evaluator.IsMet(Condition(DialogConditionType.QuestActive, "crab_1"), current));
    }

    [Test]
    public void SelectEntry_FollowsTheQuestChain()
    {
        QuestDefinition current = _assets.Quest("crab_1");
        QuestDefinition other = _assets.Quest("turtle_1");

        Assert.AreEqual(DialogEntry.Done, DialogGraph.SelectEntry(null, null));
        Assert.AreEqual(DialogEntry.Available, DialogGraph.SelectEntry(current, null));
        Assert.AreEqual(DialogEntry.Available, DialogGraph.SelectEntry(current, other));
        Assert.AreEqual(DialogEntry.Active, DialogGraph.SelectEntry(current, current));
    }

    private QuestDefinition ProceduralQuest(string id)
    {
        QuestDefinition quest = _assets.Quest(id);
        quest.origin = QuestOrigin.Procedural;
        return quest;
    }

    [Test]
    public void NoActiveQuest_IgnoresProceduralQuests()
    {
        _quests.StartQuest(ProceduralQuest("proc_zone_a_1"));

        Assert.IsTrue(_evaluator.IsMet(Condition(DialogConditionType.NoActiveQuest), null), "story slot is free");
    }

    [Test]
    public void QuestAvailable_StoryQuestStaysStartableNextToProceduralOnes()
    {
        QuestDefinition current = _assets.Quest("crab_1");
        _quests.RegisterAvailable(current, "Krabbe");
        _quests.StartQuest(ProceduralQuest("proc_zone_a_1"));
        _quests.StartQuest(ProceduralQuest("proc_trash_fass_2"));

        Assert.IsTrue(_evaluator.IsMet(Condition(DialogConditionType.QuestAvailable), current));
    }

    [Test]
    public void QuestActive_HoldsForEachRunningQuest()
    {
        QuestDefinition story = _assets.Quest("crab_1");
        QuestDefinition procedural = ProceduralQuest("proc_zone_a_1");
        _quests.StartQuest(story);
        _quests.StartQuest(procedural);

        Assert.IsTrue(_evaluator.IsMet(Condition(DialogConditionType.QuestActive), story));
        Assert.IsTrue(_evaluator.IsMet(Condition(DialogConditionType.QuestActive), procedural));
    }
}
