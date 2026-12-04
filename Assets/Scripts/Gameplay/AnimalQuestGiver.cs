using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VContainer;

// Lets any reef animal deliver procedural quest offers. QuestCourierDispatcher hands it one offer (Carry); the animal
// shows a "!", swims to the player (AnimalMovementBase.Approach) and waits; E opens a dialog built from the offer and
// its AnimalPersonality (ProceduralDialogBuilder). Ignored too long or left behind, it gives up and wanders again —
// the offer stays available at this animal until it expires.
// On the story crab (QuestNpcHandler on the same object) the handler stays the only interactable and asks this
// component for one dialog with both topics, so E never has two handlers on one animal.
public class AnimalQuestGiver : MonoBehaviour, IQuestCourier, IDialogParticipant, IQuestGiver, IInteractable
{
    private const string TalkPrompt = "E – Sprechen";

    [SerializeField] private AnimalType _animalType;
    [Tooltip("Voice of the procedural dialogs (Riff → Create Animal Personalities); empty = built-in defaults.")]
    [SerializeField] private AnimalPersonality _personality;
    [Tooltip("Head / eye height for the dialog camera; empty = created at the renderer bounds centre.")]
    [SerializeField] private Transform _lookTarget;
    [SerializeField] private TMP_Text _label;
    [Tooltip("Floating \"!\" while an offer waits; empty = built at runtime from _alertIcon.")]
    [SerializeField] private Transform _alert;
    [SerializeField] private Sprite _alertIcon;
    [SerializeField] private float _alertBobAmplitude = 0.15f;
    [SerializeField] private float _alertBobSeconds = 1.6f;

    [Inject] private IQuestService _quests;
    [Inject] private IDialogService _dialogs;
    [Inject] private IInteractionService _interactions;
    [Inject] private IInputService _input;
    [Inject] private IReefTradeService _trade;
    [Inject] private QuestCourierConfig _config;
    [Inject] private IPlayerProfile _profile;

    // Animals are scene objects or spawned prefabs (zero or many); the dispatcher and the map read them from here.
    private static readonly List<AnimalQuestGiver> _active = new List<AnimalQuestGiver>();
    public static IReadOnlyList<AnimalQuestGiver> Active => _active;

    private AnimalMovementBase _movement;
    private QuestNpcHandler _storyHost;
    private Transform _player;
    private QuestCourierApproach _approach;
    private ProceduralDialogBuilder _builder;
    private DialogGraph _graph;
    private Vector3 _alertRest;
    private float _size = 0.5f;
    private bool _focused;
    private string _speech;
    private float _speechUntil;

    public QuestOffer Offer { get; private set; }
    public bool IsTalking { get; private set; }
    public bool HasPendingOffer => Offer != null && Offer.State == QuestOfferState.Pending;
    public bool IsApproaching => _movement != null && _movement.IsApproaching;

    private QuestCourierConfig Config => _config != null ? _config : _config = QuestCourierConfig.OrDefault(null);
    private bool HostTalking => _storyHost != null && _storyHost.IsTalking;
    private float HoldDistance => Config.HoldDistance(_animalType, _size);

    // ── IQuestCourier ─────────────────────────────────────────────────────────

    public AnimalType AnimalType => _animalType;
    public string DisplayName => AnimalPersonality.SpeakerNameFor(_personality, _animalType);
    public Vector3 Position => transform.position;
    public bool CanCarry => isActiveAndEnabled && DialogController.IsReady && !IsTalking && !HostTalking;

    public void Carry(QuestOffer offer)
    {
        Offer = offer;
        _speechUntil = 0f;
        _approach?.Begin();
    }

    public void Release()
    {
        Offer = null;
        _approach?.Stop();
        if (_movement != null) _movement.StopApproach();
    }

    public string ThanksLine(QuestOffer offer) =>
        Builder.Line(DialogSituation.Thanks, offer, _animalType, _personality, SpeakerName, offer?.Amount ?? 0);

    public bool Say(string line)
    {
        if (_label == null || string.IsNullOrEmpty(line)) return false;
        _speech = line;
        _speechUntil = Time.time + Config.speechSeconds;
        return true;
    }

    // ── IDialogParticipant / IQuestGiver ──────────────────────────────────────

    public Transform Anchor => transform;
    public Transform LookTarget => _lookTarget != null ? _lookTarget : transform;
    public QuestDefinition CurrentQuest => Offer?.Quest;

    public void SetTalking(bool talking) => IsTalking = talking;

    // ── IInteractable (only without a story host; E is read by InteractionDirector) ──

    public InteractionKind Kind => InteractionKind.QuestCourier;

    public bool TryGetReach(Vector3 playerPosition, out float distance)
    {
        distance = FlatDistance(playerPosition);
        return _storyHost == null && isActiveAndEnabled && Offer != null && DialogController.IsReady && !IsTalking
               && (_dialogs == null || !_dialogs.IsActive) && distance <= HoldDistance + Config.talkReachMargin;
    }

    public void SetFocused(bool focused) => _focused = focused;

    public void Interact()
    {
        if (Offer == null) return;
        DialogGraph graph = BuildDialog(DisplayName, null, null, out string entry);
        _dialogs.StartDialog(graph, entry, this);
    }

    // The dialog about the carried offer, or — with a story graph — both topics behind a chooser node
    // (ProceduralDialogBuilder.Combine). Talking counts as being spoken to: the approach ends.
    public DialogGraph BuildDialog(string speakerName, DialogGraph story, string storyEntryNodeId, out string entryNodeId)
    {
        int progress = _quests != null && Offer != null ? _quests.GetProgress(Offer.Quest) : 0;
        DialogGraph offerGraph = Builder.BuildOffer(Offer, _animalType, _personality, speakerName, progress);
        _approach?.Stop();

        if (story == null)
        {
            ReplaceGraph(offerGraph);
            entryNodeId = offerGraph.EntryNodeId(ProceduralDialogBuilder.EntryFor(Offer));
            return offerGraph;
        }

        string greeting = Builder.Line(DialogSituation.Greeting, Offer, _animalType, _personality, speakerName, progress);
        DialogGraph combined = Builder.Combine(story, storyEntryNodeId, offerGraph, Offer, greeting);
        Destroy(offerGraph); // its nodes live on in the combined graph
        ReplaceGraph(combined);
        entryNodeId = ProceduralDialogBuilder.ChooserNode;
        return combined;
    }

    // Species from the movement component, for the setup menu and components added by hand.
    public static AnimalType InferType(AnimalMovementBase movement, AnimalType fallback) => movement switch
    {
        CrabMovement     => AnimalType.Crab,
        TurtleMovement   => AnimalType.Turtle,
        MantaRayMovement => AnimalType.MantaRay,
        SharkMovement    => AnimalType.Shark,
        _                => fallback,
    };

    // ── Lifecycle ─────────────────────────────────────────────────────────────

    private string SpeakerName => _storyHost != null ? _storyHost.DisplayName : DisplayName;

    private ProceduralDialogBuilder Builder
    {
        get
        {
            if (_builder != null) return _builder;
            _builder = new ProceduralDialogBuilder(() => ScriptableObject.CreateInstance<DialogGraph>(), new DialogLinePicker());
            if (_profile != null) _builder.PlayerName = _profile.PlayerName;
            return _builder;
        }
    }

    private void Awake()
    {
        _movement = GetComponent<AnimalMovementBase>();
        _storyHost = GetComponent<QuestNpcHandler>();
        if (_lookTarget == null) _lookTarget = QuestGiverRig.FindOrBuildLookTarget(transform);

        // The story host owns the label of a shared animal; speech then falls back to notifications.
        if (_storyHost != null && _label != null)
        {
            _label.gameObject.SetActive(false);
            _label = null;
        }
        if (_label == null && _storyHost == null)
            _label = QuestGiverRig.BuildLabel(transform, name: QuestGiverRig.CourierLabelName);
        if (_label != null) _label.gameObject.SetActive(false);

        if (_alert == null)
            _alert = QuestGiverRig.BuildAlert(transform, _alertIcon, InventoryTheme.OrDefault(null).mapQuestZoneInk);
        _alertRest = _alert.localPosition;
        _alert.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        _active.Add(this);
        if (_storyHost == null) _interactions?.Register(this);
    }

    private void OnDisable()
    {
        _active.Remove(this);
        _interactions?.Unregister(this);
        if (IsTalking && _dialogs != null && _dialogs.Participant == (IDialogParticipant)this) _dialogs.EndDialog();
        if (_movement != null)
        {
            _movement.StopApproach();
            _movement.Attend(null);
        }
    }

    private void Start()
    {
        _approach = QuestCourierApproach.From(Config);
        if (Offer != null) _approach.Begin();
        _size = QuestGiverRig.VisualRadius(transform, _size);
        GameObject tagged = GameObject.FindWithTag("Player");
        if (tagged != null) _player = tagged.transform;
        // Injection runs after OnEnable for scene objects, so the first registration happens here.
        if (_storyHost == null) _interactions?.Register(this);
    }

    private void OnDestroy()
    {
        if (_graph != null) Destroy(_graph);
    }

    private void Update()
    {
        bool talking = IsTalking || HostTalking;
        UpdateApproach(talking);
        UpdateAlert(talking);
        UpdateLabel(talking);
    }

    private void UpdateApproach(bool talking)
    {
        if (_movement == null || _player == null || _approach == null) return;

        bool approach = false;
        if (talking || !HasPendingOffer)
        {
            if (_approach.State != CourierApproachState.Idle) _approach.Stop();
        }
        else approach = _approach.Tick(Time.deltaTime, FlatDistance(_player.position), PlayerBusy);

        // While the player is busy the courier waits where it is instead of wandering off.
        bool waiting = !talking && PlayerBusy && _approach.State == CourierApproachState.Approaching;
        _movement.Attend(talking || waiting ? _player : null);

        if (approach)
        {
            CourierProfile profile = Config.Profile(_animalType);
            _movement.Approach(_player, HoldDistance, profile.approachSpeed, profile.circleWhenArrived);
        }
        else if (_movement.IsApproaching) _movement.StopApproach();
    }

    private bool PlayerBusy =>
        (_input != null && !_input.IsMovementEnabled) || (_dialogs != null && _dialogs.IsActive) ||
        (_trade != null && _trade.IsOpen);

    private void UpdateAlert(bool talking)
    {
        if (_alert == null) return;
        bool visible = HasPendingOffer && !talking;
        if (_alert.gameObject.activeSelf != visible) _alert.gameObject.SetActive(visible);
        if (!visible) return;

        float phase = Time.time * Mathf.PI * 2f / Mathf.Max(0.1f, _alertBobSeconds);
        _alert.localPosition = _alertRest + transform.InverseTransformVector(Vector3.up * (Mathf.Sin(phase) * _alertBobAmplitude));
        QuestGiverRig.FaceCamera(_alert);
    }

    private void UpdateLabel(bool talking)
    {
        if (_label == null) return;
        string text = null;
        if (!talking)
        {
            if (Time.time < _speechUntil) text = _speech;
            else if (_focused) text = TalkPrompt;
        }

        bool visible = text != null;
        if (_label.gameObject.activeSelf != visible) _label.gameObject.SetActive(visible);
        if (!visible) return;
        if (_label.text != text) _label.text = text;
        QuestGiverRig.FaceCamera(_label.transform);
    }

    private void ReplaceGraph(DialogGraph graph)
    {
        if (_graph != null && _graph != graph) Destroy(_graph);
        _graph = graph;
    }

    private float FlatDistance(Vector3 point)
    {
        Vector3 offset = point - transform.position;
        offset.y = 0f;
        return offset.magnitude;
    }
}
