using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer.Unity;

// Game-scene side of the save system: attaches this scene's contributors to the project-wide save service,
// restores the active slot once the container is built, and saves on the autosave interval, after a quest is
// completed, from the pause menu and when the application quits. Without an active slot (Riff.unity started
// directly in the editor) it uses the dev slot, so Play Mode keeps working without the main menu.
public class SaveGameDirector : ITickable, IDisposable
{
    private readonly ISaveGameService _saves;
    private readonly IReadOnlyList<ISaveContributor> _contributors;
    private readonly PlayTimeService _playTime;
    private readonly IQuestService _quests;
    private readonly IHUDService _hud;
    private readonly IDialogService _dialogs;
    private readonly IReefTradeService _trade;
    private readonly AutosaveTimer _autosave;
    private bool _initialized;
    private bool _saveRequested;

    public SaveGameDirector(ISaveGameService saves, IEnumerable<ISaveContributor> contributors, PlayTimeService playTime,
                            IQuestService quests, IHUDService hud, IDialogService dialogs, IReefTradeService trade,
                            SaveGameConfig config)
    {
        _saves = saves;
        _contributors = new List<ISaveContributor>(contributors);
        _playTime = playTime;
        _quests = quests;
        _hud = hud;
        _dialogs = dialogs;
        _trade = trade;
        _autosave = new AutosaveTimer(config != null ? config.AutosaveSeconds : 180f);
    }

    // Called from GameLifetimeScope's build callback: before any MonoBehaviour Start, so every panel reads the
    // restored state on its first frame.
    public void Initialize()
    {
        if (_initialized) return;
        _initialized = true;
        if (_saves.ActiveSlot == null) _saves.LoadOrCreateDevSlot();
        _saves.Attach(_contributors);
        _saves.RestoreActive();
        _quests.OnQuestCompleted += HandleQuestCompleted;
        Application.quitting += HandleQuitting;
    }

    // Shows the small hint; false when nothing could be written.
    public bool SaveNow()
    {
        if (!_initialized || !_saves.Save()) return false;
        _autosave.Reset();
        _saveRequested = false;
        _hud?.ShowSavedHint();
        return true;
    }

    public void Tick()
    {
        if (!_initialized) return;
        bool paused = Time.timeScale <= 0f;
        if (!paused) _playTime.Advance(Time.unscaledDeltaTime);

        // Not in the middle of a dialog or trade, so a save never catches half an action.
        bool canSave = !paused && !_dialogs.IsActive && !_trade.IsOpen;
        if (_autosave.Tick(paused ? 0f : Time.unscaledDeltaTime, canSave)) _saveRequested = true;
        if (_saveRequested && canSave) SaveNow();
    }

    public void Dispose()
    {
        if (!_initialized) return;
        _quests.OnQuestCompleted -= HandleQuestCompleted;
        Application.quitting -= HandleQuitting;
        _saves.Detach();
    }

    // Deferred to the next tick: the reward listeners of the completion run first.
    private void HandleQuestCompleted(QuestDefinition quest) => _saveRequested = true;

    private void HandleQuitting() => _saves.Save();
}
