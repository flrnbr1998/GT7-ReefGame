using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VContainer;

public class QuestNpcHandler : MonoBehaviour, IDialogParticipant, IQuestGiver, IInteractable
{
    private const string LookTargetName = "DialogLookTarget";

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
        if (_label != null) _label.gameObject.SetActive(_playerInRange && !talking);
    }

    public QuestDefinition CurrentQuest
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

        if (_lookTarget == null) _lookTarget = BuildLookTarget();
        if (_label == null) _label = BuildLabel();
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
        FaceCamera();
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
        if (HasDialogGraph) StartDialog();
        else StartQuestWithoutDialog();
    }

    private void StartDialog()
    {
        DialogGraph graph = _dialog.dialogGraph;
        DialogEntry entry = DialogGraph.SelectEntry(CurrentQuest, _quests.ActiveStoryQuest);
        _dialogs.StartDialog(graph, graph.EntryNodeId(entry), this);
    }

    // Fallback for NPCs whose QuestDialog has no graph yet.
    private void StartQuestWithoutDialog()
    {
        QuestDefinition current = CurrentQuest;
        if (_quests.CanStart(current)) _quests.StartQuest(current);
    }

    private string BuildLabelText()
    {
        if (Time.time < _rewardShownUntil) return _rewardText;
        QuestDefinition quest = CurrentQuest;

        if (HasDialogGraph)
        {
            if (_quests.IsActive(quest))
                return $"{quest.displayText}\n{_quests.GetProgress(quest)}/{quest.targetAmount}{Prompt("Sprechen")}";
            return _focused ? "[E] Sprechen" : GiverName;
        }

        if (quest == null) return "Danke!";
        if (_quests.IsActive(quest))
            return $"{quest.displayText}\n{_quests.GetProgress(quest)}/{quest.targetAmount}";
        // Another story quest holds the story slot; running procedural quests do not block the chain.
        if (!_quests.CanStart(quest))
            return Greeting;
        return $"{Greeting}{Prompt("Quest annehmen")}";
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
        QuestDefinition next = CurrentQuest;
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

    private Transform BuildLookTarget()
    {
        Transform existing = transform.Find(LookTargetName);
        if (existing != null) return existing;

        var target = new GameObject(LookTargetName).transform;
        target.SetParent(transform, false);
        if (DialogShotMath.TryGetVisualBounds(transform, out Bounds bounds))
            target.position = new Vector3(bounds.center.x, Mathf.Lerp(bounds.center.y, bounds.max.y, 0.4f), bounds.center.z);
        return target;
    }

    private void FaceCamera()
    {
        Camera cam = PS_TiltFive.Core.CameraHelper.Main;
        if (cam == null) return;
        _label.transform.rotation =
            Quaternion.LookRotation(_label.transform.position - cam.transform.position);
    }

    private TMP_Text BuildLabel()
    {
        var labelObject = new GameObject("QuestLabel");
        labelObject.transform.SetParent(transform, false);
        labelObject.transform.localPosition = Vector3.up * 2f;

        var text = labelObject.AddComponent<TextMeshPro>();
        text.alignment = TextAlignmentOptions.Center;
        text.fontSize = 3f;
        return text;
    }
}
