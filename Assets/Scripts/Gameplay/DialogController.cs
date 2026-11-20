using UnityEngine;
using VContainer;

// Scene side of dialogs: builds the presenter for the DialogPanel and locks movement while a dialog runs.
// Optional like the panel itself (injected by GameLifetimeScope's build callback after Riff → Setup Dialog UI).
public class DialogController : MonoBehaviour
{
    [SerializeField] private DialogPanel _panel;
    [SerializeField] private InventoryTheme _theme;
    [SerializeField] private Sprite _wellnessIcon;
    [SerializeField] private string _playerName = "Du";

    private IDialogService _dialogs;
    private IInputService _input;
    private IQuestService _quests;
    private IObjectResolver _resolver;
    private DialogPresenter _presenter;
    private int _releaseMovementAfterFrame = -1;

    // NPCs fall back to the plain quest label while no dialog UI is set up, so a dialog can never run without input.
    public static bool IsReady { get; private set; }

    [Inject]
    public void Construct(IDialogService dialogs, IInputService input, IQuestService quests, IObjectResolver resolver)
    {
        _dialogs = dialogs;
        _input = input;
        _quests = quests;
        _resolver = resolver;
        _dialogs.OnDialogStarted += HandleDialogStarted;
        _dialogs.OnDialogEnded += HandleDialogEnded;
    }

    private void Start()
    {
        if (_dialogs == null || _panel == null) return;

        _resolver.TryResolve(out TrashCatalog trashCatalog);
        _resolver.TryResolve(out CoralCatalog coralCatalog);
        InventoryTheme theme = InventoryTheme.OrDefault(_theme);
        var formatter = new QuestObjectiveFormatter(trashCatalog, coralCatalog, _wellnessIcon, theme.progress);
        // The save's player name labels the player's lines and fills {player}; without a save scope: the fallback.
        string playerName = _resolver.TryResolve(out IPlayerProfile profile) ? profile.PlayerName : _playerName;
        _presenter = new DialogPresenter(_panel, _dialogs, _input, _quests, formatter,
            theme.dialogCharactersPerSecond, playerName);
        IsReady = true;
    }

    private void OnDestroy()
    {
        if (_presenter != null) IsReady = false;
        _presenter?.Dispose();
        if (_dialogs == null) return;
        _dialogs.OnDialogStarted -= HandleDialogStarted;
        _dialogs.OnDialogEnded -= HandleDialogEnded;
        if (_dialogs.IsActive) _input.SetMovementEnabled(true);
    }

    private void Update()
    {
        _presenter?.Tick(Time.unscaledDeltaTime);

        if (_releaseMovementAfterFrame >= 0 && Time.frameCount > _releaseMovementAfterFrame)
        {
            _releaseMovementAfterFrame = -1;
            if (!_dialogs.IsActive) _input.SetMovementEnabled(true);
        }
    }

    private void HandleDialogStarted(IDialogParticipant npc)
    {
        _releaseMovementAfterFrame = -1;
        _input.SetMovementEnabled(false);
    }

    // One frame later: the E / click that closed the dialog must not reach the NPC, pickup or planting.
    private void HandleDialogEnded() => _releaseMovementAfterFrame = Time.frameCount;
}
