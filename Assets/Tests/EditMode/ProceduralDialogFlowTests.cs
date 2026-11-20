using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// A generated offer dialog walked through DialogService: the new actions reach the procedural quest director.
public class ProceduralDialogFlowTests
{
    private sealed class FakeCourierParticipant : IDialogParticipant, IQuestGiver
    {
        public QuestOffer Offer;
        public string DisplayName => "Schildkröte Selma";
        public Transform Anchor => null;
        public Transform LookTarget => null;
        public QuestDefinition CurrentQuest => Offer?.Quest;
        public void SetTalking(bool talking) { }
    }

    // The story crab: talks about its story quest until FocusOffer switches it to the offer.
    private sealed class FakeStoryHost : IDialogParticipant, IQuestGiver, IDialogTopicHost
    {
        public QuestDefinition Story;
        public QuestOffer Offer;
        private bool _offerTopic;
        public string DisplayName => "Krabbe Kalle";
        public Transform Anchor => null;
        public Transform LookTarget => null;
        public QuestDefinition CurrentQuest => _offerTopic ? Offer?.Quest : Story;
        public void FocusOffer() => _offerTopic = true;
        public void SetTalking(bool talking) { if (!talking) _offerTopic = false; }
    }

    private ProceduralTestAssets _assets;
    private readonly List<DialogGraph> _graphs = new List<DialogGraph>();
    private QuestService _quests;
    private ProceduralQuestDirector _director;
    private DialogService _dialogs;
    private ProceduralDialogBuilder _builder;
    private QuestOffer _offer;

    [SetUp]
    public void SetUp()
    {
        _assets = new ProceduralTestAssets();
        ProceduralQuestConfig config = _assets.Config();
        var unlocks = new TradeFakeUnlocks();
        var wellness = new TradeFakeWellness();
        _quests = new QuestService(unlocks, wellness, new CoralSeedlingService(new List<SeedlingStock>()));
        var reef = new FakeReefConditionSource();
        reef.AddZone("riffsaum_w", 8, 0.2f, ReefGeology.ReefFringe);
        var generator = new ProceduralQuestGenerator(config, unlocks, questFactory: _assets.NewQuest,
            random: new System.Random(5));
        _director = new ProceduralQuestDirector(config, generator, _quests, reef);
        _dialogs = new DialogService(_quests, wellness, _director);
        _builder = new ProceduralDialogBuilder(NewGraph, new DialogLinePicker(new System.Random(3)));

        for (int i = 0; i < 10; i++) _director.Tick(1f);
        Assert.AreEqual(1, _director.PendingOffers.Count);
        _offer = _director.PendingOffers[0];
    }

    [TearDown]
    public void TearDown()
    {
        _director.Dispose();
        foreach (DialogGraph graph in _graphs) Object.DestroyImmediate(graph);
        _graphs.Clear();
        _assets.Dispose();
    }

    private DialogGraph NewGraph()
    {
        var graph = ScriptableObject.CreateInstance<DialogGraph>();
        _graphs.Add(graph);
        return graph;
    }

    private int VisibleIndex(string text)
    {
        for (int i = 0; i < _dialogs.VisibleOptions.Count; i++)
            if (_dialogs.VisibleOptions[i].text == text) return i;
        return -1;
    }

    private void StartOfferDialog(FakeCourierParticipant courier)
    {
        DialogGraph graph = _builder.BuildOffer(_offer, AnimalType.Turtle, null, courier.DisplayName, 0);
        Assert.IsTrue(_dialogs.StartDialog(graph, graph.EntryNodeId(ProceduralDialogBuilder.EntryFor(_offer)), courier));
        Assert.AreEqual(ProceduralDialogBuilder.GreetingNode, _dialogs.CurrentNode.id);
        _dialogs.Advance();
        Assert.AreEqual(ProceduralDialogBuilder.ConcernNode, _dialogs.CurrentNode.id);
    }

    [Test]
    public void Accept_StartsTheOfferedQuest()
    {
        var courier = new FakeCourierParticipant { Offer = _offer };
        StartOfferDialog(courier);

        _dialogs.Choose(VisibleIndex(ProceduralDialogBuilder.RewardQuestion));
        Assert.AreEqual(ProceduralDialogBuilder.RewardNode, _dialogs.CurrentNode.id);
        Assert.IsTrue(_dialogs.WasChosen(_dialogs.VisibleOptions[VisibleIndex(ProceduralDialogBuilder.RewardQuestion)]));

        _dialogs.Choose(VisibleIndex(ProceduralDialogBuilder.AcceptText));

        Assert.AreEqual(QuestOfferState.Accepted, _offer.State);
        Assert.IsTrue(_quests.IsActive(_offer.Quest));
        Assert.AreEqual(ProceduralDialogBuilder.AcceptedNode, _dialogs.CurrentNode.id);
        _dialogs.Advance();
        Assert.IsFalse(_dialogs.IsActive, "the accepted line ends the dialog");
    }

    [Test]
    public void Decline_WithdrawsTheOffer_WithCooldown()
    {
        var courier = new FakeCourierParticipant { Offer = _offer };
        StartOfferDialog(courier);

        _dialogs.Choose(VisibleIndex(ProceduralDialogBuilder.DeclineText));

        Assert.AreEqual(QuestOfferState.Withdrawn, _offer.State);
        Assert.AreEqual(OfferWithdrawReason.Declined, _offer.WithdrawReason);
        Assert.IsTrue(_director.IsCoolingDown(_offer.SourceKey));
        Assert.AreEqual(ProceduralDialogBuilder.DeclinedNode, _dialogs.CurrentNode.id);
        _dialogs.Advance();
        Assert.IsFalse(_dialogs.IsActive);
    }

    [Test]
    public void AcceptedOffer_OpensOnTheProgressLine()
    {
        Assert.IsTrue(_director.Accept(_offer));
        _quests.NotifyTrashCollected("becher", "riffsaum_w");
        var courier = new FakeCourierParticipant { Offer = _offer };

        DialogGraph graph = _builder.BuildOffer(_offer, AnimalType.Turtle, null, courier.DisplayName,
            _quests.GetProgress(_offer.Quest));
        _dialogs.StartDialog(graph, graph.EntryNodeId(ProceduralDialogBuilder.EntryFor(_offer)), courier);

        Assert.AreEqual(ProceduralDialogBuilder.ProgressNode, _dialogs.CurrentNode.id);
        StringAssert.DoesNotContain("{", _dialogs.CurrentNode.text);
        CollectionAssert.IsEmpty(_dialogs.VisibleOptions);
    }

    [Test]
    public void StoryHost_ChooserSwitchesToTheOffer_AndAcceptsIt()
    {
        QuestDefinition story = _assets.Quest("crab_01", QuestType.TrashZoneClear, 3);
        _quests.RegisterAvailable(story, "Krabbe");
        DialogGraph storyGraph = NewGraph();
        storyGraph.nodes = new List<DialogNode>
        {
            new DialogNode
            {
                id = "entry_available", text = "Story",
                options = new List<DialogOption>
                {
                    new DialogOption
                    {
                        text = "Ja", targetNodeId = "", action = DialogAction.StartCurrentQuest,
                        condition = new DialogCondition { type = DialogConditionType.QuestAvailable },
                    },
                },
            },
        };
        var host = new FakeStoryHost { Story = story, Offer = _offer };
        DialogGraph offerGraph = _builder.BuildOffer(_offer, AnimalType.Crab, null, host.DisplayName, 0);
        DialogGraph combined = _builder.Combine(storyGraph, "entry_available", offerGraph, _offer, "He!");

        Assert.IsTrue(_dialogs.StartDialog(combined, ProceduralDialogBuilder.ChooserNode, host));
        Assert.AreSame(story, host.CurrentQuest);
        _dialogs.Choose(VisibleIndex(ProceduralDialogBuilder.OfferTopicText));

        Assert.AreSame(_offer.Quest, host.CurrentQuest, "FocusOffer switched the topic");
        Assert.AreEqual(ProceduralDialogBuilder.ConcernNode, _dialogs.CurrentNode.id);
        Assert.GreaterOrEqual(VisibleIndex(ProceduralDialogBuilder.AcceptText), 0, "the offer is startable");

        _dialogs.Choose(VisibleIndex(ProceduralDialogBuilder.AcceptText));
        Assert.IsTrue(_quests.IsActive(_offer.Quest));
        Assert.IsFalse(_quests.IsActive(story), "the story quest was not touched");
        _dialogs.EndDialog();
        Assert.AreSame(story, host.CurrentQuest, "topic resets with the dialog");
    }

    [Test]
    public void StoryHost_StoryTopic_KeepsTheStoryQuest()
    {
        QuestDefinition story = _assets.Quest("crab_01", QuestType.TrashZoneClear, 3);
        _quests.RegisterAvailable(story, "Krabbe");
        DialogGraph storyGraph = NewGraph();
        storyGraph.nodes = new List<DialogNode>
        {
            new DialogNode
            {
                id = "entry_available", text = "Story",
                options = new List<DialogOption>
                {
                    new DialogOption
                    {
                        text = "Ja", targetNodeId = "", action = DialogAction.StartCurrentQuest,
                        condition = new DialogCondition { type = DialogConditionType.QuestAvailable },
                    },
                },
            },
        };
        var host = new FakeStoryHost { Story = story, Offer = _offer };
        DialogGraph combined = _builder.Combine(storyGraph, "entry_available",
            _builder.BuildOffer(_offer, AnimalType.Crab, null, host.DisplayName, 0), _offer, "He!");

        _dialogs.StartDialog(combined, ProceduralDialogBuilder.ChooserNode, host);
        _dialogs.Choose(VisibleIndex(ProceduralDialogBuilder.StoryTopicText));
        _dialogs.Choose(VisibleIndex("Ja"));

        Assert.IsTrue(_quests.IsActive(story));
        Assert.AreEqual(QuestOfferState.Pending, _offer.State);
    }
}
