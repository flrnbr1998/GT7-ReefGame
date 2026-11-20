using System.Collections.Generic;
using NUnit.Framework;

public class ProceduralQuestGeneratorTests
{
    private ProceduralTestAssets _assets;
    private ProceduralQuestConfig _config;
    private TradeFakeUnlocks _unlocks;
    private ProceduralQuestGenerator _generator;
    private FakeReefConditionSource _reef;
    private readonly List<ProceduralQuestCandidate> _candidates = new List<ProceduralQuestCandidate>();

    [SetUp]
    public void SetUp()
    {
        _assets = new ProceduralTestAssets();
        _config = _assets.Config();
        _unlocks = new TradeFakeUnlocks();
        _generator = new ProceduralQuestGenerator(_config, _unlocks, questFactory: _assets.NewQuest,
            random: new System.Random(7));
        _reef = new FakeReefConditionSource();
    }

    [TearDown]
    public void TearDown() => _assets.Dispose();

    private List<ProceduralQuestCandidate> Find()
    {
        _generator.FindCandidates(_reef.Capture(), _candidates);
        return _candidates;
    }

    [Test]
    public void ZoneCleanup_NeedsLowCleanlinessAndEnoughTrash()
    {
        _reef.AddZone("clean_zone", 10, 0.8f);
        _reef.AddZone("few_trash", 3, 0.2f);
        _reef.AddZone("dirty", 6, 0.3f);

        List<ProceduralQuestCandidate> found = Find();

        Assert.AreEqual(1, found.Count);
        Assert.AreEqual(ProceduralQuestKind.ZoneCleanup, found[0].Kind);
        Assert.AreEqual("dirty", found[0].ZoneId);
        Assert.GreaterOrEqual(found[0].Urgency, 1f);
    }

    [Test]
    public void ZoneCleanup_Target_ClampedAndNeverAboveTheTrashInTheZone()
    {
        _config.zoneMinTarget = 5;
        _reef.AddZone("four", 4, 0.1f);   // 4 lying < min target 5 → no quest
        _reef.AddZone("five", 5, 0.1f);   // round(5 × 0.75) = 4 → raised to the minimum 5, which is all there is
        _reef.AddZone("forty", 40, 0.05f); // 30 → capped at max 8

        var targets = new Dictionary<string, int>();
        foreach (ProceduralQuestCandidate candidate in Find()) targets[candidate.ZoneId] = candidate.TargetAmount;

        Assert.IsFalse(targets.ContainsKey("four"));
        Assert.AreEqual(5, targets["five"]);
        Assert.AreEqual(8, targets["forty"]);
    }

    [Test]
    public void ZoneCleanup_DirtierZoneIsMoreUrgent()
    {
        _reef.AddZone("dirty", 6, 0.4f);
        _reef.AddZone("filthy", 6, 0.1f);

        List<ProceduralQuestCandidate> found = Find();

        Assert.AreEqual("filthy", found[0].ZoneId);
        Assert.AreEqual("dirty", found[1].ZoneId);
    }

    [Test]
    public void TrashFlood_ShareWellAboveAverage()
    {
        _reef.AddTrash("strohhalm", 8);
        _reef.AddTrash("becher", 2);
        _reef.AddTrash("fass", 2);

        List<ProceduralQuestCandidate> found = Find();

        Assert.AreEqual(1, found.Count);
        Assert.AreEqual(ProceduralQuestKind.TrashFlood, found[0].Kind);
        Assert.AreEqual("strohhalm", found[0].TrashId);
        Assert.AreEqual(5, found[0].TargetAmount, "round(8 × 0.6)");
        Assert.AreEqual(AnimalType.Turtle, found[0].Giver);
    }

    [Test]
    public void TrashFlood_EvenMix_IsNoFlood()
    {
        _reef.AddTrash("strohhalm", 5);
        _reef.AddTrash("becher", 5);
        _reef.AddTrash("fass", 5);

        Assert.AreEqual(0, Find().Count);
    }

    [Test]
    public void TrashFlood_SingleType_OnlyAboveTheAbsoluteThreshold()
    {
        _reef.AddTrash("fass", 11);
        Assert.AreEqual(0, Find().Count, "the share test cannot fire with one type");

        _reef.AddTrash("fass", 1);
        List<ProceduralQuestCandidate> found = Find();
        Assert.AreEqual(1, found.Count);
        Assert.AreEqual(6, found[0].TargetAmount, "round(12 × 0.6) = 7, capped at max 6");
    }

    [Test]
    public void TrashFlood_MergesSpellings_AndKnowsItsHotspot()
    {
        _reef.AddZone("sandbank_n", 0, 1f);
        _reef.AddTrash("Strohhalm", 3, "sandbank_n");
        _reef.AddTrash(" strohhalm ", 2, "fringe_w");
        _reef.AddTrash("strohhalm", 7);

        ReefConditionSnapshot snapshot = _reef.Capture();
        Assert.AreEqual(1, snapshot.TrashTypes.Count);
        Assert.AreEqual(12, snapshot.CountOf("STROHHALM"));
        Assert.AreEqual("sandbank_n", snapshot.TrashTypes[0].HotspotZoneId);

        _generator.FindCandidates(snapshot, _candidates);
        Assert.AreEqual("sandbank_n", _candidates[0].ZoneId, "zone facts come from the hotspot");
    }

    [Test]
    public void Rewards_OnlyInUnlockedCoralTypes()
    {
        _reef.AddZone("dirty", 6, 0.1f);
        for (int i = 0; i < 20; i++)
            foreach (ProceduralQuestCandidate candidate in Find())
                Assert.AreEqual(CoralType.BubbleCoral, candidate.RewardType);

        _unlocks.Unlock(CoralType.TreeCoral);
        var seen = new HashSet<CoralType>();
        for (int i = 0; i < 40; i++)
            foreach (ProceduralQuestCandidate candidate in Find()) seen.Add(candidate.RewardType);

        CollectionAssert.AreEquivalent(new[] { CoralType.BubbleCoral, CoralType.TreeCoral }, seen,
            "RedCoral is in the reward list but locked");
    }

    [Test]
    public void Rewards_NothingUnlockedFromTheList_PaysNothing()
    {
        _config.rewardCoralTypes = new List<CoralType> { CoralType.RedCoral };
        _reef.AddZone("dirty", 6, 0.1f);

        Assert.AreEqual(0, Find()[0].RewardAmount);
    }

    [Test]
    public void Rewards_ScaleWithTheTarget()
    {
        Assert.AreEqual(1, _config.SeedlingsFor(3));
        Assert.AreEqual(2, _config.SeedlingsFor(4));
        Assert.AreEqual(2, _config.SeedlingsFor(5));
        Assert.AreEqual(3, _config.SeedlingsFor(8));
    }

    [Test]
    public void Giver_FollowsTheZoneGeology()
    {
        _reef.AddZone("sand", 6, 0.1f, ReefGeology.Sandbank);
        _reef.AddZone("fringe", 6, 0.1f, ReefGeology.ReefFringe);
        _reef.AddZone("rock", 6, 0.1f, ReefGeology.RockPlateau);

        var givers = new Dictionary<string, AnimalType>();
        foreach (ProceduralQuestCandidate candidate in Find()) givers[candidate.ZoneId] = candidate.Giver;

        Assert.AreEqual(AnimalType.Crab, givers["sand"]);
        Assert.AreEqual(AnimalType.Turtle, givers["fringe"]);
        Assert.AreEqual(AnimalType.MantaRay, givers["rock"], "unmapped geology → default giver");
    }

    [Test]
    public void CreateQuest_ZoneCleanup()
    {
        _reef.AddZone("escarpment_n", 8, 0.1f).DisplayName = "Nördliche Abbruchkante";
        ProceduralQuestCandidate candidate = Find()[0];

        QuestDefinition quest = _generator.CreateQuest(candidate, 3);

        Assert.AreEqual("proc_zone_escarpment_n_3", quest.questId);
        Assert.AreEqual(QuestOrigin.Procedural, quest.origin);
        Assert.AreEqual(QuestType.TrashZoneClear, quest.questType);
        Assert.AreEqual("escarpment_n", quest.zoneId);
        Assert.AreEqual(6, quest.targetAmount, "8 × 0.75");
        Assert.AreEqual(CoralType.BubbleCoral, quest.rewardSeedlingType);
        Assert.AreEqual(3, quest.rewardSeedlingAmount);
        StringAssert.Contains("Nördliche Abbruchkante", quest.displayText);
        StringAssert.Contains("6", quest.displayText);
        Assert.AreEqual("3× BubbleCoral-Setzling", quest.rewardText, "no catalog → enum name");
    }

    [Test]
    public void CreateQuest_TrashFlood_CountsEverywhere()
    {
        _reef.AddTrash("Strohhalm", 10, "fringe_w");
        _reef.AddTrash("becher", 1);
        ProceduralQuestCandidate candidate = Find()[0];

        QuestDefinition quest = _generator.CreateQuest(candidate, 1);

        Assert.AreEqual("proc_trash_strohhalm_1", quest.questId);
        Assert.AreEqual(QuestType.TrashTypeCollect, quest.questType);
        Assert.AreEqual("Strohhalm", quest.trashTag);
        Assert.IsFalse(quest.HasZone);
    }
}
