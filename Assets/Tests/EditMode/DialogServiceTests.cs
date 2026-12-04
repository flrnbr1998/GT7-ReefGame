using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static DialogTestAssets;

public class DialogServiceTests
{
    private DialogTestAssets _assets;
    private QuestService _quests;
    private DialogService _service;
    private FakeDialogParticipant _npc;
    private QuestDefinition _quest;

    [SetUp]
    public void SetUp()
    {
        _assets = new DialogTestAssets();
        var wellness = new DialogFakeWellness();
        _quests = new QuestService(new DialogFakeUnlocks(), wellness);
        _service = new DialogService(_quests, wellness);
        _quest = _assets.Quest("crab_1");
        _quests.RegisterAvailable(_quest, "Krabbe");
        _npc = new FakeDialogParticipant { CurrentQuest = _quest };
    }

    [TearDown]
    public void TearDown() => _assets.Dispose();

    private DialogGraph CrabGraph() => _assets.Graph(
        Node("entry", "",
            Option("Was ist passiert?", "info"),
            Option("Kann ich helfen?", "offer", condition: DialogConditionType.QuestAvailable),
            Option("Läuft die Quest?", "progress", condition: DialogConditionType.QuestActive),
            Option("Mach's gut.", "", DialogAction.EndDialog)),
        Node("info", "entry"),
        Node("offer", "",
            Option("Ich mach's.", "accepted", DialogAction.StartCurrentQuest),
            Option("Später vielleicht.", "")),
        Node("accepted"),
        Node("progress"));

    [Test]
    public void StartDialog_EntersEntry_AndHidesUnmetOptions()
    {
        DialogNode entered = null;
        IReadOnlyList<DialogOption> visible = null;
        _service.OnNodeEntered += (node, options) => { entered = node; visible = options; };

        Assert.IsTrue(_service.StartDialog(CrabGraph(), "entry", _npc));

        Assert.IsTrue(_service.IsActive);
        Assert.AreEqual("entry", entered.id);
        CollectionAssert.AreEqual(new[] { "Was ist passiert?", "Kann ich helfen?", "Mach's gut." },
            Texts(visible));
        CollectionAssert.AreEqual(new[] { true }, _npc.TalkingCalls);
    }

    [Test]
    public void StartDialog_UnknownEntry_Fails()
    {
        LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("has no node 'missing'"));
        Assert.IsFalse(_service.StartDialog(CrabGraph(), "missing", _npc));
        Assert.IsFalse(_service.IsActive);
    }

    [Test]
    public void StartDialog_WhileActive_IsRejected()
    {
        _service.StartDialog(CrabGraph(), "entry", _npc);
        Assert.IsFalse(_service.StartDialog(CrabGraph(), "entry", new FakeDialogParticipant()));
        Assert.AreSame(_npc, _service.Participant);
    }

    [Test]
    public void InfoOption_LoopsBackToTheChoice_AndIsRememberedAsChosen()
    {
        _service.StartDialog(CrabGraph(), "entry", _npc);
        DialogOption info = _service.VisibleOptions[0];

        _service.Choose(0);
        Assert.AreEqual("info", _service.CurrentNode.id);

        _service.Advance();
        Assert.AreEqual("entry", _service.CurrentNode.id);
        Assert.IsTrue(_service.WasChosen(info));
        Assert.IsFalse(_service.WasChosen(_service.VisibleOptions[1]));
    }

    [Test]
    public void StartCurrentQuest_StartsTheNpcsQuest_AndUpdatesVisibility()
    {
        _service.StartDialog(CrabGraph(), "entry", _npc);
        _service.Choose(1);
        Assert.AreEqual("offer", _service.CurrentNode.id);

        _service.Choose(0);

        Assert.AreSame(_quest, _quests.ActiveStoryQuest);
        Assert.AreEqual("accepted", _service.CurrentNode.id);

        _service.EndDialog();
        _service.StartDialog(CrabGraph(), "entry", _npc);
        CollectionAssert.AreEqual(new[] { "Was ist passiert?", "Läuft die Quest?", "Mach's gut." },
            Texts(_service.VisibleOptions));
    }

    [Test]
    public void EndDialogAction_EndsAndNotifies()
    {
        int ended = 0;
        _service.OnDialogEnded += () => ended++;
        _service.StartDialog(CrabGraph(), "entry", _npc);

        _service.Choose(2);

        Assert.IsFalse(_service.IsActive);
        Assert.IsNull(_service.Participant);
        Assert.AreEqual(1, ended);
        CollectionAssert.AreEqual(new[] { true, false }, _npc.TalkingCalls);
    }

    [Test]
    public void OptionWithoutTarget_EndsTheDialog()
    {
        _service.StartDialog(CrabGraph(), "offer", _npc);
        _service.Choose(1);

        Assert.IsFalse(_service.IsActive);
        Assert.IsNull(_quests.ActiveStoryQuest);
    }

    [Test]
    public void Advance_IsIgnoredWhileOptionsAreVisible()
    {
        _service.StartDialog(CrabGraph(), "entry", _npc);
        _service.Advance();
        Assert.AreEqual("entry", _service.CurrentNode.id);
    }

    [Test]
    public void Advance_OnLastNode_Ends()
    {
        _service.StartDialog(CrabGraph(), "progress", _npc);
        _service.Advance();
        Assert.IsFalse(_service.IsActive);
    }

    [Test]
    public void Advance_WhenAllOptionsAreHidden_FollowsNext()
    {
        DialogGraph graph = _assets.Graph(
            Node("gate", "fallback", Option("Nur aktiv", "x", condition: DialogConditionType.QuestActive)),
            Node("fallback"));
        _service.StartDialog(graph, "gate", _npc);

        Assert.AreEqual(0, _service.VisibleOptions.Count);
        _service.Advance();
        Assert.AreEqual("fallback", _service.CurrentNode.id);
    }

    [Test]
    public void Choose_OutOfRange_DoesNothing()
    {
        _service.StartDialog(CrabGraph(), "entry", _npc);
        _service.Choose(7);
        _service.Choose(-1);
        Assert.AreEqual("entry", _service.CurrentNode.id);
    }

    [Test]
    public void Cancel_RespectsAllowCancel()
    {
        DialogGraph graph = CrabGraph();
        graph.Find("offer").allowCancel = false;
        _service.StartDialog(graph, "offer", _npc);

        _service.Cancel();
        Assert.IsTrue(_service.IsActive);

        _service.Choose(1);
        _service.StartDialog(graph, "entry", _npc);
        _service.Cancel();
        Assert.IsFalse(_service.IsActive);
    }

    private static List<string> Texts(IReadOnlyList<DialogOption> options)
    {
        var texts = new List<string>();
        foreach (DialogOption option in options) texts.Add(option.text);
        return texts;
    }
}
