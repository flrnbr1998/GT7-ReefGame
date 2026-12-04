using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VContainer;

// Story quest giver (QuestDialog chain). If the same animal also carries a procedural offer (AnimalQuestGiver on the
// same object), E opens one dialog with both topics; this handler stays the animal's only interactable.
public class QuestNpcHandler : MonoBehaviour, IDialogParticipant, IQuestGiver, IInteractable, IDialogTopicHost
{
    [SerializeField] private QuestDialog _dialog;
    [SerializeField] private float _interactRadius = 3f;
    [SerializeField] private TMP_Text _label;
    [SerializeField] private float _rewardDisplaySeconds = 4f;
    [Tooltip("Head / eye height for the dialog camera; empty = created at the renderer bounds centre.")]
    [SerializeField] private Transform _lookTarget;

    [Inject] private IQuestService _quests;
    [Inject] private IDialogService _dialogs;
    [Inject] private IInteractionService _interactions;

    // NPCs are scene objects (zero or many), not services — the map reads their positions from here.
    private static readonly List<QuestNpcHandler> _active = new List<QuestNpcHandler>();
    public static IReadOnlyList<QuestNpcHandler> Active => _active;

    private AnimalQuestGiver _courier;
    private bool _offerTopic;
    private bool _playerInRange;
    private bool _focused;
    private string _rewardText;
    private float _rewardShownUntil;

    public float InteractRadius => _interactRadius;
    public bool IsTalking { get; private set; }

    public string GiverName =>
        _dialog != null && !string.IsNullOrEmpty(_dialog.giverName) ? _dialog.giverName : gameObject.name;

    // ── IDialogParticipant / IQuestGiver ──────────────────────────────────────

    public string DisplayName =>
        _dialog != null && !string.IsNullOrEmpty(_dialog.speakerName) ? _dialog.speakerName : GiverName;

    public Transform Anchor => transform;

    public Transform LookTarget => _lookTarget != null ? _lookTarget : transform;

    public void SetTalking(bool talking)
    {
        IsTalking = talking;
        if (!talking) _offerTopic = false;
        if (_label != null) _label.gameObject.SetActive(_playerInRange && !talking);
    }

    // The story quest, or the courier's offer after DialogAction.FocusOffer.
    public QuestDefinition CurrentQuest => _offerTopic && _courier != null ? _courier.CurrentQuest : StoryQuest;

    public void FocusOffer()
    {
        if (_courier != null && _courier.Offer != null) _offerTopic = true;
    }

    private QuestDefinition StoryQuest
    {
        get
        {
            int index = CurrentQuestIndex;
            return _dialog != null && _dialog.quests != null && index < _dialog.quests.Length
                ? _dialog.quests[index]
                : null;
        }
    }

    // The quest chain position is derived from the service's log, so the NPC holds no progress state of its own.
    private int CurrentQuestIndex
    {
        get
        {
            if (_dialog == null || _dialog.quests == null) return 0;
            for (int i = 0; i < _dialog.quests.Length; i++)
            {
                QuestLogEntry entry = _quests.GetEntry(_dialog.quests[i]);
                if (entry == null || entry.Status != QuestStatus.Completed) return i;
            }
            return _dialog.quests.Length;
        }
    }

    private bool HasDialogGraph => _dialog != null && _dialog.dialogGraph != null && DialogController.IsReady;

    private string Greeting =>
        _dialog.greetingLines == null || _dialog.greetingLines.Length == 0
            ? string.Empty
            : _dialog.greetingLines[CurrentQuestIndex % _dialog.greetingLines.Length];

    private void Awake()
    {
        SphereCollider trigger = FindOrAddTrigger();
        trigger.radius = _interactRadius;

        _courier = GetComponent<AnimalQuestGiver>();
        if (_lookTarget == null) _lookTarget = QuestGiverRig.FindOrBuildLookTarget(transform);
        if (_label == null) _label = QuestGiverRig.BuildLabel(transform);
        _label.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        _active.Add(this);
        _interactions?.Register(this);
    }

    private void OnDisable()
    {
        _active.Remove(this);
        _interactions?.Unregister(this);
        if (IsTalking && _dialogs != null && _dialogs.Participant == (IDialogParticipant)this) _dialogs.EndDialog();
    }

    private void Start()
    {
        _quests.OnQuestCompleted += HandleQuestCompleted;
        // Injection runs after OnEnable for scene objects, so the first registration happens here.
        _interactions?.Register(this);
        RegisterCurrentQuest();
    }

    private void OnDestroy()
    {
        if (_quests != null) _quests.OnQuestCompleted -= HandleQuestCompleted;
    }

    private void Update()
    {
        if (!_playerInRange || IsTalking) return;
        _label.text = BuildLabelText();
        QuestGiverRig.FaceCamera(_label.transform);
    }

    // ── IInteractable (E is read by InteractionDirector) ──────────────────────

    public InteractionKind Kind => InteractionKind.StoryQuestGiver;

    public bool TryGetReach(Vector3 playerPosition, out float distance)
    {
        distance = Vector3.Distance(playerPosition, transform.position);
        return isActiveAndEnabled && _playerInRange && !IsTalking && (_dialogs == null || !_dialogs.IsActive);
    }

    public void SetFocused(bool focused) => _focused = focused;

    public void Interact()
    {
        _rewardShownUntil = 0f;
        if (_courier != null && _courier.Offer != null && DialogController.IsReady) StartDialogWithOffer();
        else if (HasDialogGraph) StartDialog();
        else StartQuestWithoutDialog();
    }

    private void StartDialog()
    {
        DialogGraph graph = _dialog.dialogGraph;
        DialogEntry entry = DialogGraph.SelectEntry(StoryQuest, _quests.ActiveStoryQuest);
        _dialogs.StartDialog(graph, graph.EntryNodeId(entry), this);
    }

    // Story chain still open: chooser between both topics. Chain done (or no story graph): straight to the offer.
    private void StartDialogWithOffer()
    {
        QuestDefinition story = StoryQuest;
        DialogGraph graph;
        string entry;
        if (HasDialogGraph && story != null)
        {
            DialogGraph storyGraph = _dialog.dialogGraph;
            string storyEntry = storyGraph.EntryNodeId(DialogGraph.SelectEntry(story, _quests.ActiveStoryQuest));
            graph = _courier.BuildDialog(DisplayName, storyGraph, storyEntry, out entry);
        }
        else
        {
            graph = _courier.BuildDialog(DisplayName, null, null, out entry);
            _offerTopic = true;
        }

        if (!_dialogs.StartDialog(graph, entry, this)) _offerTopic = false;
    }

    // Fallback for NPCs whose QuestDialog has no graph yet.
    private void StartQuestWithoutDialog()
    {
        QuestDefinition current = StoryQuest;
        if (_quests.CanStart(current)) _quests.StartQuest(current);
    }

    private string BuildLabelText()
    {
        if (Time.time < _rewardShownUntil) return _rewardText;
        QuestDefinition quest = StoryQuest;

        // With a dialog the quest text belongs to the conversation; the label only names the animal, shows the
        // running quest's progress and the key hint.
        if (HasDialogGraph)
        {
            string head = _quests.IsActive(quest) ? $"{DisplayName}\n{ProgressText(quest)}" : DisplayName;
            return _focused ? $"{head}\n[E] Sprechen" : head;
        }

        if (quest == null) return "Danke!";
        if (_quests.IsActive(quest))
            return $"{quest.displayText}\n{_quests.GetProgress(quest)}/{quest.targetAmount}";
        // Another story quest holds the story slot; running procedural quests do not block the chain.
        if (!_quests.CanStart(quest))
            return Greeting;
        return $"{Greeting}{Prompt("Quest annehmen")}";
    }

    private string ProgressText(QuestDefinition quest)
    {
        int progress = _quests.GetProgress(quest);
        if (quest.questType == QuestType.WellnessHold)
            return $"noch {Mathf.Max(0, quest.targetAmount - progress)} s";
        return $"{progress}/{quest.targetAmount}";
    }

    // The key hint only shows on the interactable E would actually reach (a reef station may be nearer).
    private string Prompt(string action) => _focused ? $"\n[E] {action}" : string.Empty;

    private void HandleQuestCompleted(QuestDefinition quest)
    {
        if (_dialog == null || _dialog.quests == null || Array.IndexOf(_dialog.quests, quest) < 0) return;

        _rewardText = quest.rewardText;
        _rewardShownUntil = Time.time + _rewardDisplaySeconds;
        RegisterCurrentQuest();
    }

    // Only the next quest of the chain is offered, so the log lists one available quest per NPC.
    private void RegisterCurrentQuest()
    {
        QuestDefinition next = StoryQuest;
        if (next != null) _quests.RegisterAvailable(next, GiverName);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsPlayer(other)) return;
        _playerInRange = true;
        _label.gameObject.SetActive(!IsTalking);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!IsPlayer(other)) return;
        _playerInRange = false;
        _label.gameObject.SetActive(false);
    }

    private static bool IsPlayer(Collider other) =>
        other.CompareTag("Player") || other.transform.root.CompareTag("Player");

    // Animals may carry a solid SphereCollider for physics; the interaction range must never turn that into a trigger.
    private SphereCollider FindOrAddTrigger()
    {
        foreach (SphereCollider sphere in GetComponents<SphereCollider>())
            if (sphere.isTrigger) return sphere;

        var trigger = gameObject.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        return trigger;
    }

}
