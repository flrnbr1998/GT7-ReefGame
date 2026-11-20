using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class DialogService : IDialogService
{
    private readonly IQuestService _quests;
    private readonly IProceduralQuestService _offers;
    private readonly DialogConditionEvaluator _conditions;
    // Returns false when the action ended the dialog. Adding a DialogAction = adding one entry here.
    private readonly Dictionary<DialogAction, Func<bool>> _actions;
    private readonly List<DialogOption> _visible = new List<DialogOption>();
    // Kept for the whole session, so info questions stay greyed out when the player talks to the NPC again.
    private readonly HashSet<DialogOption> _chosen = new HashSet<DialogOption>();

    private DialogGraph _graph;

    public bool IsActive => CurrentNode != null;
    public DialogNode CurrentNode { get; private set; }
    public IReadOnlyList<DialogOption> VisibleOptions => _visible;
    public IDialogParticipant Participant { get; private set; }
    public bool CanCancel => CurrentNode != null && CurrentNode.allowCancel;

    public event Action<IDialogParticipant> OnDialogStarted;
    public event Action<DialogNode, IReadOnlyList<DialogOption>> OnNodeEntered;
    public event Action OnDialogEnded;

    // offers is optional so dialog tests without procedural quests can leave it out; the offer actions then do nothing.
    public DialogService(IQuestService quests, IWellnessService wellness, IProceduralQuestService offers = null)
    {
        _quests = quests;
        _offers = offers;
        _conditions = new DialogConditionEvaluator(quests, wellness);
        _actions = new Dictionary<DialogAction, Func<bool>>
        {
            { DialogAction.None, () => true },
            { DialogAction.StartCurrentQuest, StartCurrentQuest },
            { DialogAction.EndDialog, () => { EndDialog(); return false; } },
            { DialogAction.AcceptOffer, AcceptOffer },
            { DialogAction.DeclineOffer, DeclineOffer },
            { DialogAction.FocusOffer, FocusOffer },
        };
    }

    public bool StartDialog(DialogGraph graph, string entryNodeId, IDialogParticipant npc)
    {
        if (IsActive || graph == null) return false;
        DialogNode entry = graph.Find(entryNodeId);
        if (entry == null)
        {
            Debug.LogWarning($"[DialogService] {graph.name} has no node '{entryNodeId}'.", graph);
            return false;
        }

        _graph = graph;
        Participant = npc;
        Participant?.SetTalking(true);
        OnDialogStarted?.Invoke(npc);
        Enter(entry);
        return true;
    }

    public void Choose(int visibleOptionIndex)
    {
        if (!IsActive || visibleOptionIndex < 0 || visibleOptionIndex >= _visible.Count) return;

        DialogOption option = _visible[visibleOptionIndex];
        _chosen.Add(option);
        if (!RunAction(option.action)) return;
        GoTo(option.targetNodeId);
    }

    // Only moves on when nothing is to be chosen — options must be answered.
    public void Advance()
    {
        if (!IsActive || _visible.Count > 0) return;
        GoTo(CurrentNode.next);
    }

    public void Cancel()
    {
        if (CanCancel) EndDialog();
    }

    public void EndDialog()
    {
        if (!IsActive) return;

        IDialogParticipant participant = Participant;
        CurrentNode = null;
        Participant = null;
        _graph = null;
        _visible.Clear();
        participant?.SetTalking(false);
        OnDialogEnded?.Invoke();
    }

    public bool WasChosen(DialogOption option) => option != null && _chosen.Contains(option);

    private void GoTo(string nodeId)
    {
        DialogNode node = _graph.Find(nodeId);
        if (node == null)
        {
            if (!string.IsNullOrEmpty(nodeId))
                Debug.LogWarning($"[DialogService] {_graph.name} has no node '{nodeId}' — dialog ends.", _graph);
            EndDialog();
            return;
        }
        Enter(node);
    }

    private void Enter(DialogNode node)
    {
        CurrentNode = node;
        _visible.Clear();
        QuestDefinition currentQuest = CurrentQuest;
        if (node.options != null)
            foreach (DialogOption option in node.options)
                if (option != null && _conditions.IsMet(option.condition, currentQuest))
                    _visible.Add(option);

        OnNodeEntered?.Invoke(node, _visible);
    }

    private bool RunAction(DialogAction action) =>
        !_actions.TryGetValue(action, out Func<bool> run) || run();

    private bool StartCurrentQuest()
    {
        QuestDefinition quest = CurrentQuest;
        if (quest != null) _quests.StartQuest(quest);
        return true;
    }

    private bool AcceptOffer()
    {
        QuestOffer offer = _offers?.FindOffer(CurrentQuest);
        if (offer != null && offer.State == QuestOfferState.Pending) _offers.Accept(offer);
        return true;
    }

    private bool DeclineOffer()
    {
        QuestOffer offer = _offers?.FindOffer(CurrentQuest);
        if (offer != null && offer.State == QuestOfferState.Pending) _offers.Decline(offer);
        return true;
    }

    private bool FocusOffer()
    {
        (Participant as IDialogTopicHost)?.FocusOffer();
        return true;
    }

    private QuestDefinition CurrentQuest => (Participant as IQuestGiver)?.CurrentQuest;
}
