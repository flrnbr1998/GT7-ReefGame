using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class ProceduralDialogBuilderTests
{
    private ProceduralTestAssets _assets;
    private readonly List<DialogGraph> _graphs = new List<DialogGraph>();
    private readonly List<AnimalPersonality> _personalities = new List<AnimalPersonality>();
    private ProceduralDialogBuilder _builder;

    [SetUp]
    public void SetUp()
    {
        _assets = new ProceduralTestAssets();
        _builder = new ProceduralDialogBuilder(NewGraph, new DialogLinePicker(new System.Random(7)));
    }

    [TearDown]
    public void TearDown()
    {
        foreach (DialogGraph graph in _graphs) UnityEngine.Object.DestroyImmediate(graph);
        _graphs.Clear();
        foreach (AnimalPersonality personality in _personalities) UnityEngine.Object.DestroyImmediate(personality);
        _personalities.Clear();
        _assets.Dispose();
    }

    private DialogGraph NewGraph()
    {
        var graph = ScriptableObject.CreateInstance<DialogGraph>();
        _graphs.Add(graph);
        return graph;
    }

    private QuestOffer ZoneOffer(int amount = 6, string reward = "2× Blasenkoralle-Setzling")
    {
        QuestDefinition quest = _assets.Quest("proc_zone_escarpment_n_1", QuestType.TrashZoneClear, amount,
            QuestOrigin.Procedural, zoneId: "escarpment_n");
        quest.rewardText = reward;
        return new QuestOffer(quest, new ProceduralQuestCandidate
        {
            Kind = ProceduralQuestKind.ZoneCleanup,
            ZoneId = "escarpment_n",
            ZoneName = "Nördliche Abbruchkante",
            Geology = ReefGeology.Escarpment,
            GeologyName = ReefGeologyNames.DisplayName(ReefGeology.Escarpment),
            ZoneDepth = 12.4f,
            Available = 9,
            Giver = AnimalType.Shark,
        }, 0f);
    }

    private QuestOffer FloodOffer()
    {
        QuestDefinition quest = _assets.Quest("proc_trash_strohhalm_1", QuestType.TrashTypeCollect, 5,
            QuestOrigin.Procedural, trashTag: "strohhalm");
        return new QuestOffer(quest, new ProceduralQuestCandidate
        {
            Kind = ProceduralQuestKind.TrashFlood,
            TrashId = "strohhalm",
            TrashName = "Strohhalm",
            Available = 8,
            Giver = AnimalType.Turtle,
        }, 0f);
    }

    private static IEnumerable<AnimalType> AllAnimals() => (AnimalType[])Enum.GetValues(typeof(AnimalType));

    [Test]
    public void BuildOffer_FillsEveryPlaceholder_ForEveryAnimal()
    {
        foreach (AnimalType animal in AllAnimals())
            foreach (QuestOffer offer in new[] { ZoneOffer(), FloodOffer() })
            {
                DialogGraph graph = _builder.BuildOffer(offer, animal, null, "Hai Henrik", 2);
                foreach (DialogNode node in graph.nodes)
                {
                    Assert.IsFalse(string.IsNullOrWhiteSpace(node.text), $"{animal} {node.id} has a line");
                    StringAssert.DoesNotContain("{", node.text, $"{animal} {node.id}");
                    StringAssert.DoesNotContain("}", node.text, $"{animal} {node.id}");
                }
            }
    }

    [Test]
    public void BuildOffer_UsesTheOffersFacts()
    {
        foreach (AnimalType animal in AllAnimals())
        {
            QuestOffer zone = ZoneOffer();
            DialogGraph graph = _builder.BuildOffer(zone, animal, null, "x", 0);
            StringAssert.Contains("Nördliche Abbruchkante", graph.Find(ProceduralDialogBuilder.ConcernNode).text);
            StringAssert.Contains("6", graph.Find(ProceduralDialogBuilder.ConcernNode).text);
            StringAssert.Contains("2× Blasenkoralle-Setzling", graph.Find(ProceduralDialogBuilder.RewardNode).text);
            StringAssert.Contains("Nördliche Abbruchkante", graph.Find(ProceduralDialogBuilder.WhereNode).text);
            StringAssert.Contains("12", graph.Find(ProceduralDialogBuilder.WhereNode).text);
            StringAssert.Contains("Abbruchkante", graph.Find(ProceduralDialogBuilder.WhereNode).text);

            DialogGraph flood = _builder.BuildOffer(FloodOffer(), animal, null, "x", 0);
            StringAssert.Contains("Strohhalm", flood.Find(ProceduralDialogBuilder.ConcernNode).text);
        }
    }

    [Test]
    public void BuildOffer_ConcernOffersAcceptRewardWhereDecline_WithTheirActions()
    {
        DialogGraph graph = _builder.BuildOffer(ZoneOffer(), AnimalType.Crab, null, "Krabbe Kalle", 0);
        List<DialogOption> options = graph.Find(ProceduralDialogBuilder.ConcernNode).options;

        Assert.AreEqual(4, options.Count);
        AssertOption(options[0], ProceduralDialogBuilder.AcceptText, ProceduralDialogBuilder.AcceptedNode,
            DialogAction.AcceptOffer, DialogConditionType.QuestAvailable);
        AssertOption(options[1], ProceduralDialogBuilder.RewardQuestion, ProceduralDialogBuilder.RewardNode,
            DialogAction.None, DialogConditionType.Always);
        AssertOption(options[2], ProceduralDialogBuilder.WhereQuestion, ProceduralDialogBuilder.WhereNode,
            DialogAction.None, DialogConditionType.Always);
        AssertOption(options[3], ProceduralDialogBuilder.DeclineText, ProceduralDialogBuilder.DeclinedNode,
            DialogAction.DeclineOffer, DialogConditionType.Always);

        // Reward and where answer, then offer the same choices again.
        CollectionAssert.AreEqual(options, graph.Find(ProceduralDialogBuilder.RewardNode).options);
        CollectionAssert.AreEqual(options, graph.Find(ProceduralDialogBuilder.WhereNode).options);
        Assert.AreEqual(DialogCameraShot.Wide, graph.Find(ProceduralDialogBuilder.WhereNode).cameraShot);
    }

    [Test]
    public void BuildOffer_WithoutZone_HasNoWhereQuestion()
    {
        QuestOffer flood = FloodOffer();
        DialogGraph graph = _builder.BuildOffer(flood, AnimalType.Turtle, null, "Schildkröte Selma", 0);

        Assert.IsNull(graph.Find(ProceduralDialogBuilder.WhereNode));
        foreach (DialogOption option in graph.Find(ProceduralDialogBuilder.ConcernNode).options)
            Assert.AreNotEqual(ProceduralDialogBuilder.WhereNode, option.targetNodeId);
    }

    [Test]
    public void BuildOffer_AllPathsEnd()
    {
        foreach (AnimalType animal in AllAnimals())
            foreach (QuestOffer offer in new[] { ZoneOffer(), FloodOffer() })
            {
                DialogGraph graph = _builder.BuildOffer(offer, animal, null, "x", 1);
                foreach (DialogEntry entry in (DialogEntry[])Enum.GetValues(typeof(DialogEntry)))
                    AssertEveryPathEnds(graph, graph.EntryNodeId(entry));
            }
    }

    [Test]
    public void EntryFor_FollowsTheOfferState()
    {
        Assert.AreEqual(DialogEntry.Available, ProceduralDialogBuilder.EntryFor(ZoneOffer()));
        Assert.AreEqual(DialogEntry.Done, ProceduralDialogBuilder.EntryFor(null));

        DialogGraph graph = _builder.BuildOffer(ZoneOffer(), AnimalType.Crab, null, "x", 0);
        Assert.AreEqual(ProceduralDialogBuilder.GreetingNode, graph.EntryNodeId(DialogEntry.Available));
        Assert.AreEqual(ProceduralDialogBuilder.ProgressNode, graph.EntryNodeId(DialogEntry.Active));
        Assert.AreEqual(ProceduralDialogBuilder.ThanksNode, graph.EntryNodeId(DialogEntry.Done));
    }

    [Test]
    public void Fill_ReplacesProgressAndRemaining()
    {
        string text = ProceduralDialogBuilder.Fill("{name}: {progress}/{amount}, noch {remaining} – {trash} in {zone}",
            ZoneOffer(amount: 5), "Krabbe Kalle", 2);

        Assert.AreEqual("Krabbe Kalle: 2/5, noch 3 – Müll in Nördliche Abbruchkante", text);
    }

    [Test]
    public void Fill_WithoutReward_StillReadsAsASentence()
    {
        string text = ProceduralDialogBuilder.Fill("Du bekommst {reward}.", ZoneOffer(reward: ""), "x", 0);

        Assert.AreEqual("Du bekommst ein Dankeschön.", text);
    }

    [Test]
    public void Combine_ChoosesBetweenStoryAndOffer()
    {
        DialogGraph story = NewGraph();
        story.nodes = new List<DialogNode>
        {
            new DialogNode { id = "entry_available", text = "Story", options = new List<DialogOption>() },
        };
        QuestOffer offer = ZoneOffer();
        DialogGraph offerGraph = _builder.BuildOffer(offer, AnimalType.Crab, null, "Krabbe Kalle", 0);

        DialogGraph combined = _builder.Combine(story, "entry_available", offerGraph, offer, "He, du!");

        DialogNode chooser = combined.Find(ProceduralDialogBuilder.ChooserNode);
        Assert.AreEqual(ProceduralDialogBuilder.ChooserNode, combined.EntryNodeId(DialogEntry.Available));
        Assert.AreEqual("He, du!", chooser.text);
        Assert.AreEqual(2, chooser.options.Count);
        AssertOption(chooser.options[0], ProceduralDialogBuilder.StoryTopicText, "entry_available",
            DialogAction.None, DialogConditionType.Always);
        AssertOption(chooser.options[1], ProceduralDialogBuilder.OfferTopicText, ProceduralDialogBuilder.ConcernNode,
            DialogAction.FocusOffer, DialogConditionType.Always);
        Assert.IsNotNull(combined.Find("entry_available"));
        Assert.IsNotNull(combined.Find(ProceduralDialogBuilder.AcceptedNode));
        AssertEveryPathEnds(combined, ProceduralDialogBuilder.ChooserNode);
    }

    [Test]
    public void LinePicker_NeverRepeatsTheSameLineTwiceInARow()
    {
        var picker = new DialogLinePicker(new System.Random(1));
        foreach (AnimalType animal in AllAnimals())
            foreach (DialogSituation situation in (DialogSituation[])Enum.GetValues(typeof(DialogSituation)))
            {
                Assert.GreaterOrEqual(AnimalPersonalityDefaults.Lines(animal, situation).Count, 3, $"{animal} {situation}");
                string previous = null;
                for (int i = 0; i < 30; i++)
                {
                    string line = picker.Pick(animal, null, situation);
                    Assert.AreNotEqual(previous, line, $"{animal} {situation}");
                    previous = line;
                }
            }
    }

    [Test]
    public void LinePicker_PrefersThePersonalityAsset_AndFallsBackPerSituation()
    {
        var personality = ScriptableObject.CreateInstance<AnimalPersonality>();
        personality.speakerName = "Krabbe Karla";
        personality.situations = new List<PersonalityLines>
        {
            new PersonalityLines { situation = DialogSituation.Greeting, lines = new List<string> { "Moin." } },
        };
        var picker = new DialogLinePicker(new System.Random(2));

        Assert.AreEqual("Moin.", picker.Pick(AnimalType.Crab, personality, DialogSituation.Greeting));
        Assert.AreEqual("Moin.", picker.Pick(AnimalType.Crab, personality, DialogSituation.Greeting), "only line");
        CollectionAssert.Contains(AnimalPersonalityDefaults.Lines(AnimalType.Crab, DialogSituation.Thanks),
            picker.Pick(AnimalType.Crab, personality, DialogSituation.Thanks));
        Assert.AreEqual("Krabbe Karla", AnimalPersonality.SpeakerNameFor(personality, AnimalType.Crab));
        Assert.AreEqual("Hai Henrik", AnimalPersonality.SpeakerNameFor(null, AnimalType.Shark));
        _personalities.Add(personality);
    }

    private static void AssertOption(DialogOption option, string text, string target, DialogAction action,
                                     DialogConditionType condition)
    {
        Assert.AreEqual(text, option.text);
        Assert.AreEqual(target, option.targetNodeId);
        Assert.AreEqual(action, option.action, text);
        Assert.AreEqual(condition, option.condition.type, text);
    }

    // Every target exists, and from every node reachable from the entry some node without options ends the dialog.
    private static void AssertEveryPathEnds(DialogGraph graph, string entry)
    {
        var reachable = new List<DialogNode>();
        var open = new Queue<string>();
        open.Enqueue(entry);
        while (open.Count > 0)
        {
            DialogNode node = graph.Find(open.Dequeue());
            Assert.IsNotNull(node, "every target exists");
            if (reachable.Contains(node)) continue;
            reachable.Add(node);
            foreach (string next in Successors(node))
                if (!string.IsNullOrEmpty(next)) open.Enqueue(next);
        }

        foreach (DialogNode node in reachable)
            Assert.IsTrue(CanEnd(graph, node, new HashSet<DialogNode>()), $"{node.id} can reach an end");
    }

    private static bool CanEnd(DialogGraph graph, DialogNode node, HashSet<DialogNode> visited)
    {
        if (!visited.Add(node)) return false;
        bool hasOptions = node.options != null && node.options.Count > 0;
        if (!hasOptions && string.IsNullOrEmpty(node.next)) return true;
        foreach (string next in Successors(node))
        {
            if (string.IsNullOrEmpty(next)) return true;
            DialogNode target = graph.Find(next);
            if (target != null && CanEnd(graph, target, visited)) return true;
        }
        return false;
    }

    private static IEnumerable<string> Successors(DialogNode node)
    {
        if (node.options != null && node.options.Count > 0)
            foreach (DialogOption option in node.options) yield return option.targetNodeId;
        else yield return node.next;
    }
}
