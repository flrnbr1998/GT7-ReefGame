using System;
using System.Collections.Generic;
using UnityEngine;

// Turns IDialogService state into the passive IDialogView and dialog input into service calls.
// Typewriter: the first advance shows the full line, the next one moves on (or the options become usable).
public sealed class DialogPresenter : IDisposable
{
    private readonly IDialogView _view;
    private readonly IDialogService _dialogs;
    private readonly IInputService _input;
    private readonly IQuestService _quests;
    private readonly QuestObjectiveFormatter _formatter;
    private readonly float _charactersPerSecond;
    private readonly string _playerName;
    private readonly List<DialogOptionLine> _lines = new List<DialogOptionLine>();

    private IReadOnlyList<DialogOption> _options = Array.Empty<DialogOption>();
    private int _selected;
    private float _shownCharacters;
    private int _totalCharacters;
    private bool _typing;
    // The click or key that chose an option (or started the dialog) must not also skip the next line.
    private bool _ignoreInputOnce;

    public DialogPresenter(IDialogView view, IDialogService dialogs, IInputService input, IQuestService quests,
                           QuestObjectiveFormatter formatter, float charactersPerSecond, string playerName)
    {
        _view = view;
        _dialogs = dialogs;
        _input = input;
        _quests = quests;
        _formatter = formatter;
        _charactersPerSecond = Mathf.Max(1f, charactersPerSecond);
        _playerName = playerName;

        _dialogs.OnDialogStarted += HandleDialogStarted;
        _dialogs.OnNodeEntered += HandleNodeEntered;
        _dialogs.OnDialogEnded += HandleDialogEnded;
        _view.OnOptionHovered += HandleOptionHovered;
        _view.OnOptionClicked += HandleOptionClicked;
        _view.SetVisible(false);
    }

    public void Dispose()
    {
        _dialogs.OnDialogStarted -= HandleDialogStarted;
        _dialogs.OnNodeEntered -= HandleNodeEntered;
        _dialogs.OnDialogEnded -= HandleDialogEnded;
        _view.OnOptionHovered -= HandleOptionHovered;
        _view.OnOptionClicked -= HandleOptionClicked;
    }

    public void Tick(float unscaledDeltaTime)
    {
        if (!_dialogs.IsActive) return;

        if (_typing)
        {
            _shownCharacters += _charactersPerSecond * unscaledDeltaTime;
            if (_shownCharacters >= _totalCharacters) FinishTyping();
            else _view.SetVisibleCharacters(Mathf.FloorToInt(_shownCharacters));
        }

        if (_ignoreInputOnce)
        {
            _ignoreInputOnce = false;
            return;
        }

        if (_input.IsDialogCancelTriggered() && _dialogs.CanCancel)
        {
            _dialogs.Cancel();
            return;
        }

        if (_typing)
        {
            if (_input.IsDialogAdvanceTriggered()) FinishTyping();
            return;
        }

        if (_options.Count == 0)
        {
            if (_input.IsDialogAdvanceTriggered()) _dialogs.Advance();
            return;
        }

        int number = _input.GetDialogOptionNumber();
        if (number >= 0 && number < _options.Count)
        {
            Choose(number);
            return;
        }

        int step = _input.GetDialogOptionNavigation();
        if (step != 0) Select((_selected + step + _options.Count) % _options.Count);

        if (_input.IsDialogOptionConfirmed()) Choose(_selected);
    }

    // ── Service events ────────────────────────────────────────────────────────

    private void HandleDialogStarted(IDialogParticipant npc)
    {
        _ignoreInputOnce = true;
        _view.SetVisible(true);
    }

    private void HandleNodeEntered(DialogNode node, IReadOnlyList<DialogOption> options)
    {
        _options = options;
        _ignoreInputOnce = true;

        string speaker = node.speaker == DialogSpeaker.Player ? _playerName : _dialogs.Participant?.DisplayName;
        _totalCharacters = _view.SetLine(speaker, Format(node.text));
        _shownCharacters = 0f;
        _typing = _totalCharacters > 0;

        _view.SetOptions(Array.Empty<DialogOptionLine>());
        _view.SetContinueHintVisible(false);
        if (_typing) _view.SetVisibleCharacters(0);
        else FinishTyping();
    }

    private void HandleDialogEnded()
    {
        _options = Array.Empty<DialogOption>();
        _typing = false;
        _view.SetOptions(Array.Empty<DialogOptionLine>());
        _view.SetContinueHintVisible(false);
        _view.SetVisible(false);
    }

    // ── View events ───────────────────────────────────────────────────────────

    private void HandleOptionHovered(int index)
    {
        if (!_typing && index >= 0 && index < _options.Count) Select(index);
    }

    private void HandleOptionClicked(int index)
    {
        if (!_typing && index >= 0 && index < _options.Count) Choose(index);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    // Options only appear once the line is fully shown, as in classic RPG dialogs.
    private void FinishTyping()
    {
        _typing = false;
        _view.SetVisibleCharacters(_totalCharacters);

        _lines.Clear();
        int firstNew = -1;
        for (int i = 0; i < _options.Count; i++)
        {
            bool visited = _dialogs.WasChosen(_options[i]);
            if (!visited && firstNew < 0) firstNew = i;
            _lines.Add(new DialogOptionLine(_options[i].text, visited));
        }
        _view.SetOptions(_lines);
        _view.SetContinueHintVisible(_options.Count == 0);
        if (_options.Count > 0) Select(Mathf.Max(0, firstNew));
    }

    private void Select(int index)
    {
        _selected = index;
        _view.SetSelectedOption(index);
    }

    private void Choose(int index) => _dialogs.Choose(index);

    private string Format(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;

        IDialogParticipant npc = _dialogs.Participant;
        QuestDefinition quest = (npc as IQuestGiver)?.CurrentQuest;
        QuestLogEntry entry = quest != null ? _quests.GetEntry(quest) : null;

        string description = quest != null ? quest.displayText : string.Empty;
        string objective = string.Empty;
        string reward = quest != null ? quest.rewardText : string.Empty;
        if (entry != null && _formatter != null)
        {
            QuestLogItem item = _formatter.Format(entry);
            description = item.description;
            objective = item.objectiveLabel;
            reward = item.rewardText;
        }

        return text
            .Replace("{name}", npc?.DisplayName ?? string.Empty)
            .Replace("{player}", _playerName ?? string.Empty)
            .Replace("{quest}", description ?? string.Empty)
            .Replace("{objective}", objective ?? string.Empty)
            .Replace("{reward}", reward ?? string.Empty);
    }
}
