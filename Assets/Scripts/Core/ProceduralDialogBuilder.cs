using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// DialogGraphs are static assets; a procedural offer gets its graph built at the moment the player talks to the
// courier, from the offer's facts and the animal's personality:
//   greeting → concern → [accept | reward? | where? | not now]; reward / where answer and offer the same choices again.
//   Accepted offers open on a progress line, completed ones on thanks. Every path ends in a node without options.
public sealed class ProceduralDialogBuilder
{
    public const string GreetingNode = "offer_greeting";
    public const string ConcernNode = "offer_concern";
    public const string RewardNode = "offer_reward";
    public const string WhereNode = "offer_where";
    public const string AcceptedNode = "offer_accepted";
    public const string DeclinedNode = "offer_declined";
    public const string ProgressNode = "offer_progress";
    public const string ThanksNode = "offer_thanks";
    // Entry of a story NPC that also carries an offer: one dialog with two topics instead of two E handlers.
    public const string ChooserNode = "offer_chooser";

    public const string AcceptText = "Ich kümmere mich darum.";
    public const string RewardQuestion = "Was bekomme ich dafür?";
    public const string WhereQuestion = "Wo genau?";
    public const string DeclineText = "Gerade nicht.";
    public const string StoryTopicText = "Über die Aufgabe von vorhin …";
    public const string OfferTopicText = "Du hast noch etwas anderes?";

    private const string NoReward = "ein Dankeschön";
    private const string AnyTrash = "Müll";
    private const string NoZone = "Riff";

    private readonly Func<DialogGraph> _createGraph;
    private readonly DialogLinePicker _lines;

    // createGraph: ScriptableObject.CreateInstance<DialogGraph> in the game; tests pass their own.
    public ProceduralDialogBuilder(Func<DialogGraph> createGraph, DialogLinePicker lines)
    {
        _createGraph = createGraph;
        _lines = lines ?? new DialogLinePicker();
    }

    public static DialogEntry EntryFor(QuestOffer offer) => offer == null ? DialogEntry.Done : offer.State switch
    {
        QuestOfferState.Accepted  => DialogEntry.Active,
        QuestOfferState.Pending   => DialogEntry.Available,
        _                         => DialogEntry.Done,
    };

    // One line in the animal's voice with the offer's facts filled in (thanks after completion, chooser greeting).
    public string Line(DialogSituation situation, QuestOffer offer, AnimalType animal, AnimalPersonality personality,
                       string speakerName, int progress) =>
        Fill(_lines.Pick(animal, personality, situation), offer, speakerName, progress, PlayerName);

    // progress: current progress of the accepted quest (IQuestService.GetProgress), 0 while pending.
    public DialogGraph BuildOffer(QuestOffer offer, AnimalType animal, AnimalPersonality personality,
                                  string speakerName, int progress)
    {
        DialogGraph graph = _createGraph();
        graph.entryAvailable = GreetingNode;
        graph.entryActive = ProgressNode;
        graph.entryDone = ThanksNode;
        graph.nodes = new List<DialogNode>();

        string Text(DialogSituation situation) => Line(situation, offer, animal, personality, speakerName, progress);

        bool hasZone = offer != null && !string.IsNullOrEmpty(offer.ZoneName);
        var choices = new List<DialogOption>
        {
            Option(AcceptText, AcceptedNode, DialogAction.AcceptOffer, DialogConditionType.QuestAvailable),
            Option(RewardQuestion, RewardNode),
        };
        if (hasZone) choices.Add(Option(WhereQuestion, WhereNode));
        choices.Add(Option(DeclineText, DeclinedNode, DialogAction.DeclineOffer));

        DialogSituation concern = offer != null && offer.Kind == ProceduralQuestKind.TrashFlood
            ? DialogSituation.FloodConcern
            : DialogSituation.ZoneConcern;

        graph.nodes.Add(Node(GreetingNode, Text(DialogSituation.Greeting), DialogCameraShot.OverShoulder, ConcernNode));
        graph.nodes.Add(Node(ConcernNode, Text(concern), DialogCameraShot.NpcCloseUp, null, choices));
        graph.nodes.Add(Node(RewardNode, Text(DialogSituation.Reward), DialogCameraShot.NpcCloseUp, null, choices));
        if (hasZone)
            graph.nodes.Add(Node(WhereNode, Text(DialogSituation.Where), DialogCameraShot.Wide, null, choices));
        graph.nodes.Add(Node(AcceptedNode, Text(DialogSituation.Accepted), DialogCameraShot.OverShoulder));
        graph.nodes.Add(Node(DeclinedNode, Text(DialogSituation.Declined), DialogCameraShot.OverShoulder));
        graph.nodes.Add(Node(ProgressNode, Text(DialogSituation.Progress), DialogCameraShot.NpcCloseUp));
        graph.nodes.Add(Node(ThanksNode, Text(DialogSituation.Thanks), DialogCameraShot.NpcCloseUp));
        return graph;
    }

    // Story graph + offer graph behind a chooser node (enter at ChooserNode). The story branch keeps the NPC's story
    // quest as current quest; the offer branch switches it to the offer first (DialogAction.FocusOffer), so the
    // offer's conditions and actions see the offer quest. The offer branch skips its own greeting.
    public DialogGraph Combine(DialogGraph story, string storyEntryNodeId, DialogGraph offerGraph, QuestOffer offer,
                               string greeting)
    {
        DialogGraph graph = _createGraph();
        graph.entryAvailable = ChooserNode;
        graph.entryActive = ChooserNode;
        graph.entryDone = ChooserNode;
        graph.nodes = new List<DialogNode>();

        string offerTarget = EntryFor(offer) == DialogEntry.Active ? ProgressNode : ConcernNode;
        graph.nodes.Add(Node(ChooserNode, greeting, DialogCameraShot.OverShoulder, null, new List<DialogOption>
        {
            Option(StoryTopicText, storyEntryNodeId),
            Option(OfferTopicText, offerTarget, DialogAction.FocusOffer),
        }));

        if (story != null && story.nodes != null)
            foreach (DialogNode node in story.nodes)
                if (node != null && node.id != ChooserNode) graph.nodes.Add(node);
        if (offerGraph != null && offerGraph.nodes != null)
            foreach (DialogNode node in offerGraph.nodes)
                if (node != null && graph.Find(node.id) == null) graph.nodes.Add(node);
        return graph;
    }

    // The save's player name for {player}; set by the courier animal from IPlayerProfile.
    public string PlayerName { get; set; } = PlayerAnimalNames.DefaultPlayerName;

    // Placeholders: {zone} {geology} {depth} {trash} {amount} {reward} {name} {progress} {remaining} {player}.
    public static string Fill(string template, QuestOffer offer, string speakerName, int progress,
                              string playerName = PlayerAnimalNames.DefaultPlayerName)
    {
        if (string.IsNullOrEmpty(template)) return string.Empty;

        int amount = offer?.Amount ?? 0;
        progress = Mathf.Max(0, progress);
        string zone = !string.IsNullOrEmpty(offer?.ZoneName) ? offer.ZoneName : NoZone;
        string trash = !string.IsNullOrEmpty(offer?.TrashName) ? offer.TrashName : AnyTrash;
        string reward = !string.IsNullOrEmpty(offer?.RewardText) ? offer.RewardText : NoReward;
        int depth = Mathf.Max(0, Mathf.RoundToInt(offer?.ZoneDepth ?? 0f));

        return template
            .Replace("{zone}", zone)
            .Replace("{geology}", offer?.GeologyName ?? string.Empty)
            .Replace("{depth}", depth.ToString(CultureInfo.InvariantCulture))
            .Replace("{trash}", trash)
            .Replace("{amount}", amount.ToString(CultureInfo.InvariantCulture))
            .Replace("{reward}", reward)
            .Replace("{name}", speakerName ?? string.Empty)
            .Replace("{player}", playerName ?? string.Empty)
            .Replace("{progress}", progress.ToString(CultureInfo.InvariantCulture))
            .Replace("{remaining}", Mathf.Max(0, amount - progress).ToString(CultureInfo.InvariantCulture));
    }

    private static DialogNode Node(string id, string text, DialogCameraShot shot, string next = null,
                                   List<DialogOption> options = null) => new DialogNode
    {
        id = id,
        speaker = DialogSpeaker.Npc,
        text = text,
        cameraShot = shot,
        next = next ?? string.Empty,
        options = options != null ? new List<DialogOption>(options) : new List<DialogOption>(),
        allowCancel = true,
    };

    private static DialogOption Option(string text, string target, DialogAction action = DialogAction.None,
                                       DialogConditionType condition = DialogConditionType.Always) => new DialogOption
    {
        text = text,
        targetNodeId = target,
        action = action,
        condition = new DialogCondition { type = condition },
    };
}
