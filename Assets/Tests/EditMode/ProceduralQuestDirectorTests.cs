using System.Collections.Generic;
using NUnit.Framework;

public class ProceduralQuestDirectorTests
{
    private ProceduralTestAssets _assets;
    private ProceduralQuestConfig _config;
    private QuestService _quests;
    private CoralSeedlingService _seedlings;
    private FakeReefConditionSource _reef;
    private ProceduralQuestDirector _director;
    private readonly List<QuestOffer> _offered = new List<QuestOffer>();
    private readonly List<QuestOffer> _withdrawn = new List<QuestOffer>();
    private readonly List<QuestOffer> _completed = new List<QuestOffer>();

    [SetUp]
    public void SetUp()
    {
        _assets = new ProceduralTestAssets();
        _config = _assets.Config();
        var unlocks = new TradeFakeUnlocks();
        _seedlings = new CoralSeedlingService(new List<SeedlingStock>());
        _quests = new QuestService(unlocks, new TradeFakeWellness(), _seedlings);
        _reef = new FakeReefConditionSource();
        var generator = new ProceduralQuestGenerator(_config, unlocks, questFactory: _assets.NewQuest,
            random: new System.Random(3));
        _director = new ProceduralQuestDirector(_config, generator, _quests, _reef);

        _offered.Clear();
        _withdrawn.Clear();
        _completed.Clear();
        _director.OnQuestOffered += _offered.Add;
        _director.OnOfferWithdrawn += _withdrawn.Add;
        _director.OnOfferCompleted += _completed.Add;
    }

    [TearDown]
    public void TearDown()
    {
        _director.Dispose();
        _assets.Dispose();
    }

    // Whole seconds, like the maintenance cadence.
    private void Run(float seconds)
    {
        for (float t = 0f; t < seconds - 0.001f; t += 1f) _director.Tick(1f);
    }

    [Test]
    public void FirstOffer_ComesAfterOneCheckInterval_AndIsInTheLog()
    {
        _reef.AddZone("sandbank_n", 8, 0.2f);

        Run(9f);
        Assert.AreEqual(0, _offered.Count);

        Run(1f);
        Assert.AreEqual(1, _offered.Count);
        QuestOffer offer = _offered[0];
        Assert.AreEqual(ProceduralQuestKind.ZoneCleanup, offer.Kind);
        Assert.AreEqual("sandbank_n", offer.ZoneId);
        Assert.AreEqual(AnimalType.Crab, offer.PreferredGiver);
        Assert.AreEqual(QuestOfferState.Pending, offer.State);
        CollectionAssert.AreEqual(new[] { offer }, _director.PendingOffers);

        QuestLogEntry entry = _quests.GetEntry(offer.Quest);
        Assert.AreEqual(QuestStatus.Available, entry.Status);
        Assert.AreEqual("Krabbe", entry.GiverId);
    }

    [Test]
    public void GlobalSpacing_SeparatesOffers()
    {
        _reef.AddZone("a", 8, 0.2f);
        _reef.AddZone("b", 8, 0.2f);

        Run(10f);
        Assert.AreEqual(1, _offered.Count);
        Run(20f);
        Assert.AreEqual(1, _offered.Count, "30 s spacing not over yet");
        Run(10f);
        Assert.AreEqual(2, _offered.Count);
    }

    [Test]
    public void PendingAndActive_TogetherCappedAtTwo()
    {
        _config.globalOfferSpacing = 0f;
        _reef.AddZone("a", 8, 0.2f);
        _reef.AddZone("b", 8, 0.2f);
        _reef.AddZone("c", 8, 0.2f);

        Run(20f);
        Assert.AreEqual(2, _offered.Count);
        Assert.IsTrue(_director.Accept(_offered[0]));

        Run(60f);
        Assert.AreEqual(2, _offered.Count);
        Assert.AreEqual(1, _director.PendingOffers.Count);
        Assert.AreEqual(1, _director.ActiveOffers.Count);
    }

    [Test]
    public void SameZone_IsNeverOfferedTwiceAtOnce()
    {
        _config.globalOfferSpacing = 0f;
        _reef.AddZone("a", 8, 0.2f);

        Run(60f);

        Assert.AreEqual(1, _offered.Count);
    }

    [Test]
    public void Decline_WithdrawsAndCoolsTheZoneDown()
    {
        _config.globalOfferSpacing = 0f;
        _reef.AddZone("a", 8, 0.2f);
        Run(10f);
        QuestOffer offer = _offered[0];

        _director.Decline(offer);

        Assert.AreEqual(OfferWithdrawReason.Declined, offer.WithdrawReason);
        CollectionAssert.AreEqual(new[] { offer }, _withdrawn);
        Assert.IsNull(_quests.GetEntry(offer.Quest), "declined offers leave the quest log");
        Assert.IsTrue(_director.IsCoolingDown(offer.SourceKey));

        Run(230f);
        Assert.AreEqual(1, _offered.Count, "decline cooldown is 240 s");
        Run(20f);
        Assert.AreEqual(2, _offered.Count);
        Assert.AreNotEqual(offer.Quest.questId, _offered[1].Quest.questId, "questIds stay unique");
    }

    [Test]
    public void Offer_ExpiresWhenNotAccepted()
    {
        _reef.AddZone("a", 8, 0.2f);
        Run(10f);
        QuestOffer offer = _offered[0];

        Run(179f);
        Assert.AreEqual(0, _withdrawn.Count);
        Run(1f);

        Assert.AreEqual(OfferWithdrawReason.Expired, offer.WithdrawReason);
        Assert.AreEqual(QuestOfferState.Withdrawn, offer.State);
        Assert.AreEqual(0, _director.PendingOffers.Count);
        Assert.IsFalse(_director.Accept(offer));
    }

    [Test]
    public void Offer_IsWithdrawnWhenTheZoneNoLongerHoldsEnoughTrash()
    {
        FakeReefZone zone = _reef.AddZone("a", 8, 0.2f);
        Run(10f);
        QuestOffer offer = _offered[0];

        zone.TrashCount = offer.Amount - 1;
        Run(1f);

        Assert.AreEqual(OfferWithdrawReason.CauseResolved, offer.WithdrawReason);
    }

    [Test]
    public void FloodOffer_IsWithdrawnWhenTheTypeIsCollectedAway()
    {
        _reef.AddTrash("strohhalm", 10);
        _reef.AddTrash("becher", 1);
        Run(10f);
        QuestOffer offer = _offered[0];
        Assert.AreEqual(ProceduralQuestKind.TrashFlood, offer.Kind);

        _reef.RemoveTrash("strohhalm", 10 - offer.Amount);
        Run(1f);
        Assert.AreEqual(0, _withdrawn.Count, "exactly enough left");

        _reef.RemoveTrash("strohhalm", 1);
        Run(1f);
        Assert.AreEqual(OfferWithdrawReason.CauseResolved, offer.WithdrawReason);
    }

    [Test]
    public void Accept_StartsTheQuest_NextToAStoryQuest()
    {
        QuestDefinition story = _assets.Quest("crab_01", QuestType.TrashZoneClear, 3);
        Assert.IsTrue(_quests.StartQuest(story));
        _reef.AddZone("a", 8, 0.2f);
        Run(10f);
        QuestOffer offer = _offered[0];

        Assert.IsTrue(_director.Accept(offer));

        Assert.AreEqual(QuestOfferState.Accepted, offer.State);
        Assert.IsTrue(_quests.IsActive(offer.Quest));
        Assert.AreSame(story, _quests.ActiveStoryQuest);
        Assert.AreEqual(2, _quests.ActiveQuests.Count);
        Assert.AreSame(story, _quests.ActiveQuests[0], "story first");
        Assert.AreSame(offer.Quest, _quests.ActiveQuests[1]);
        Assert.AreSame(offer, _director.FindOffer(offer.Quest));
    }

    [Test]
    public void AcceptedZoneQuest_CompletesWhenTheZoneBecomesClean()
    {
        FakeReefZone zone = _reef.AddZone("a", 8, 0.2f);
        Run(10f);
        QuestOffer offer = _offered[0];
        _director.Accept(offer);
        _quests.NotifyTrashCollected("becher", "a");

        zone.TrashCount = ProceduralQuestRules.CleanZoneTrashCount;
        Run(1f);

        CollectionAssert.AreEqual(new[] { offer }, _completed);
        Assert.AreEqual(QuestOfferState.Completed, offer.State);
        Assert.AreEqual(QuestStatus.Completed, _quests.GetEntry(offer.Quest).Status);
        Assert.AreEqual(offer.RewardAmount, _seedlings.GetCount(offer.RewardType), "reward is paid on early completion too");
        Assert.AreEqual(0, _director.ActiveOffers.Count);
        Assert.IsTrue(_director.IsCoolingDown(offer.SourceKey));
    }

    // The wellness-0 reset destroys all trash, which empties every zone: it must withdraw, never complete.
    [Test]
    public void WithdrawAll_ReefReset_WithdrawsAcceptedAndPendingOffers_WithoutReward()
    {
        FakeReefZone zone = _reef.AddZone("a", 8, 0.2f);
        _reef.AddZone("b", 8, 0.2f);
        Run(10f);
        QuestOffer accepted = _offered[0];
        _director.Accept(accepted);
        Run(30f);
        Assert.AreEqual(2, _offered.Count);
        QuestOffer pending = _offered[1];

        _director.WithdrawAll(OfferWithdrawReason.ReefReset);
        zone.TrashCount = ProceduralQuestRules.CleanZoneTrashCount;
        Run(2f);

        CollectionAssert.IsEmpty(_completed);
        CollectionAssert.AreEquivalent(new[] { accepted, pending }, _withdrawn);
        foreach (QuestOffer offer in new[] { accepted, pending })
        {
            Assert.AreEqual(QuestOfferState.Withdrawn, offer.State);
            Assert.AreEqual(OfferWithdrawReason.ReefReset, offer.WithdrawReason);
            Assert.IsNull(_quests.GetEntry(offer.Quest), "left the quest log");
            Assert.IsTrue(_director.IsCoolingDown(offer.SourceKey));
        }
        Assert.IsFalse(_quests.IsActive(accepted.Quest));
        Assert.AreEqual(0, _seedlings.GetCount(accepted.RewardType), "no reward for the reset");
        Assert.AreEqual(0, _director.PendingOffers.Count);
        Assert.AreEqual(0, _director.ActiveOffers.Count);
    }

    [Test]
    public void AcceptedZoneQuest_CompletesByProgressInItsZone()
    {
        _reef.AddZone("a", 8, 0.2f);
        Run(10f);
        QuestOffer offer = _offered[0];
        _director.Accept(offer);

        for (int i = 0; i < offer.Amount; i++)
        {
            _quests.NotifyTrashCollected("becher", "elsewhere");
            _quests.NotifyTrashCollected("becher", "A");
        }

        CollectionAssert.AreEqual(new[] { offer }, _completed);
        Assert.Greater(offer.RewardAmount, 0);
        Assert.AreEqual(offer.RewardAmount, _seedlings.GetCount(offer.RewardType));
    }
}
