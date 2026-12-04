using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

// The whole main menu flow as plain C#: title list, load list, settings, character creation and the confirm
// box. Keyboard through IInputService (Tick), mouse through the view's events. Ticked by MainMenuController.
public class MainMenuPresenter : IDisposable
{
    public const float RotateDegreesPerSecond = 120f;
    private const float VolumeStep = 0.1f;

    private static readonly MainMenuItem[] Items =
        { MainMenuItem.Continue, MainMenuItem.NewGame, MainMenuItem.Load, MainMenuItem.Settings, MainMenuItem.Quit };
    private static readonly SettingsRow[] SettingsRows =
        { SettingsRow.MasterVolume, SettingsRow.MusicVolume, SettingsRow.Fullscreen, SettingsRow.MouseSensitivity, SettingsRow.InvertY };

    private readonly IMainMenuView _view;
    private readonly IInputService _input;
    private readonly ISaveGameService _saves;
    private readonly ISceneFlow _flow;
    private readonly ISettingsStore _settings;
    private readonly CharacterCreation _character = new CharacterCreation();
    private readonly List<SaveSlotInfo> _slotInfos = new List<SaveSlotInfo>();

    private int _item;
    private int _slot;
    private int _row;
    private Action _onConfirm;
    private bool _leaving;

    public MenuScreen Screen { get; private set; } = MenuScreen.Main;
    public bool IsConfirmOpen => _onConfirm != null;
    public int SelectedItem => _item;
    public int SelectedSlot => _slot;
    public int SelectedRow => _row;
    public CharacterCreation Character => _character;

    public MainMenuPresenter(IMainMenuView view, IInputService input, ISaveGameService saves, ISceneFlow flow,
                             ISettingsStore settings)
    {
        _view = view;
        _input = input;
        _saves = saves;
        _flow = flow;
        _settings = settings;

        _view.OnItemHovered += SelectItem;
        _view.OnItemClicked += ClickItem;
        _view.OnSlotHovered += SelectSlot;
        _view.OnSlotClicked += ClickSlot;
        _view.OnSlotDeleteClicked += AskDelete;
        _view.OnRowHovered += SelectRow;
        _view.OnRowClicked += ClickRow;
        _view.OnRowStepClicked += StepRow;
        _view.OnNameChanged += HandleNameChanged;
        _view.OnConfirmAnswered += Answer;
        _view.OnBackClicked += Back;
        _view.OnStartClicked += StartNewGame;
        _view.OnPreviewDragged += _view.RotatePreview;
        _view.OnPreviewScrolled += _view.ZoomPreview;

        _saves.RefreshSlots();
        ShowMain();
    }

    public void Dispose()
    {
        _view.OnItemHovered -= SelectItem;
        _view.OnItemClicked -= ClickItem;
        _view.OnSlotHovered -= SelectSlot;
        _view.OnSlotClicked -= ClickSlot;
        _view.OnSlotDeleteClicked -= AskDelete;
        _view.OnRowHovered -= SelectRow;
        _view.OnRowClicked -= ClickRow;
        _view.OnRowStepClicked -= StepRow;
        _view.OnNameChanged -= HandleNameChanged;
        _view.OnConfirmAnswered -= Answer;
        _view.OnBackClicked -= Back;
        _view.OnStartClicked -= StartNewGame;
        _view.OnPreviewDragged -= _view.RotatePreview;
        _view.OnPreviewScrolled -= _view.ZoomPreview;
    }

    public void Tick(float unscaledDeltaTime)
    {
        if (_leaving) return;
        if (IsConfirmOpen)
        {
            if (_input.IsMenuConfirmTriggered()) Answer(true);
            else if (_input.IsMenuBackTriggered()) Answer(false);
            return;
        }

        bool typing = _view.IsTextInputFocused;
        int vertical = _input.GetMenuVertical(!typing);
        switch (Screen)
        {
            case MenuScreen.Main:
                if (vertical != 0) SelectItem(NextEnabledItem(_item, vertical));
                if (_input.IsMenuConfirmTriggered()) ClickItem(_item);
                else if (_input.IsMenuBackTriggered()) ClickItem(Array.IndexOf(Items, MainMenuItem.Quit));
                break;
            case MenuScreen.Load:
                if (vertical != 0 && _slotInfos.Count > 0) SelectSlot((_slot + vertical + _slotInfos.Count) % _slotInfos.Count);
                if (_input.IsMenuConfirmTriggered()) ClickSlot(_slot);
                else if (_input.IsMenuDeleteTriggered()) AskDelete(_slot);
                else if (_input.IsMenuBackTriggered()) Back();
                break;
            case MenuScreen.Settings:
                if (vertical != 0) SelectRow((_row + vertical + SettingsRows.Length) % SettingsRows.Length);
                int change = _input.GetMenuHorizontal();
                if (change != 0) StepRow(_row, change);
                if (_input.IsMenuConfirmTriggered()) ClickRow(_row);
                else if (_input.IsMenuBackTriggered()) Back();
                break;
            case MenuScreen.CharacterCreation:
                TickCharacterCreation(vertical, typing, unscaledDeltaTime);
                break;
        }
    }

    private void TickCharacterCreation(int vertical, bool typing, float deltaTime)
    {
        if (vertical != 0) SelectRow((_row + vertical + CharacterCreation.Rows.Count) % CharacterCreation.Rows.Count);
        int change = _input.GetMenuHorizontal();
        if (change != 0 && !typing) StepRow(_row, change);
        int rotate = _input.GetMenuRotate(!typing);
        if (rotate != 0) _view.RotatePreview(rotate * RotateDegreesPerSecond * deltaTime);
        float zoom = _input.GetMenuZoom();
        if (Mathf.Abs(zoom) > 0f) _view.ZoomPreview(zoom);
        if (_input.IsMenuConfirmTriggered()) StartNewGame();
        else if (_input.IsMenuBackTriggered()) Back();
    }

    // ── Main list ─────────────────────────────────────────────────────────────

    private void ShowMain()
    {
        Screen = MenuScreen.Main;
        _view.ShowScreen(MenuScreen.Main);
        _view.SetItems(BuildItems());
        _view.SetStatus(string.Empty);
        SelectItem(IsEnabled(MainMenuItem.Continue) ? 0 : Array.IndexOf(Items, MainMenuItem.NewGame));
    }

    private List<MenuItemLine> BuildItems()
    {
        var lines = new List<MenuItemLine>(Items.Length);
        foreach (MainMenuItem item in Items)
            lines.Add(new MenuItemLine(Label(item), IsEnabled(item), item == MainMenuItem.Quit));
        return lines;
    }

    public static string Label(MainMenuItem item) => item switch
    {
        MainMenuItem.Continue => "FORTSETZEN",
        MainMenuItem.NewGame  => "NEUES SPIEL",
        MainMenuItem.Load     => "LADEN",
        MainMenuItem.Settings => "EINSTELLUNGEN",
        MainMenuItem.Quit     => "BEENDEN",
        _                     => item.ToString().ToUpperInvariant(),
    };

    private bool IsEnabled(MainMenuItem item) => item switch
    {
        MainMenuItem.Continue => LatestPlayableSlot() != null,
        MainMenuItem.Load     => _saves.Slots.Count > 0,
        _                     => true,
    };

    private SaveSlotInfo LatestPlayableSlot()
    {
        foreach (SaveSlotInfo slot in _saves.Slots)
            if (!slot.IsCorrupted) return slot;   // Slots are sorted by last played
        return null;
    }

    private int NextEnabledItem(int from, int direction)
    {
        for (int step = 1; step <= Items.Length; step++)
        {
            int index = (from + direction * step + Items.Length * step) % Items.Length;
            if (IsEnabled(Items[index])) return index;
        }
        return from;
    }

    private void SelectItem(int index)
    {
        if (Screen != MenuScreen.Main || index < 0 || index >= Items.Length || !IsEnabled(Items[index])) return;
        _item = index;
        _view.SelectItem(index);
    }

    private void ClickItem(int index)
    {
        if (Screen != MenuScreen.Main || IsConfirmOpen || index < 0 || index >= Items.Length || !IsEnabled(Items[index])) return;
        _item = index;
        switch (Items[index])
        {
            case MainMenuItem.Continue:
                SaveSlotInfo latest = LatestPlayableSlot();
                if (latest != null) LoadAndPlay(latest.SlotId);
                break;
            case MainMenuItem.NewGame:
                ShowCharacterCreation();
                break;
            case MainMenuItem.Load:
                ShowLoad();
                break;
            case MainMenuItem.Settings:
                ShowSettings();
                break;
            case MainMenuItem.Quit:
                Ask("Spiel beenden?", _flow.Quit);
                break;
        }
    }

    // ── Load list ─────────────────────────────────────────────────────────────

    private void ShowLoad()
    {
        Screen = MenuScreen.Load;
        _view.ShowScreen(MenuScreen.Load);
        _view.SetStatus("Enter Laden · Entf Löschen · Esc Zurück");
        RefreshSlots();
    }

    private void RefreshSlots()
    {
        _slotInfos.Clear();
        _slotInfos.AddRange(_saves.Slots);
        var lines = new List<SaveSlotLine>(_slotInfos.Count);
        foreach (SaveSlotInfo info in _slotInfos) lines.Add(ToLine(info));
        _view.SetSlots(lines);
        if (_slotInfos.Count == 0)
        {
            ShowMain();
            return;
        }
        SelectSlot(Mathf.Clamp(_slot, 0, _slotInfos.Count - 1));
    }

    public static SaveSlotLine ToLine(SaveSlotInfo info)
    {
        if (info.IsCorrupted)
            return new SaveSlotLine(info.SlotId, "Beschädigter Spielstand", PlayerAnimal.Fish, string.Empty, 0f,
                                    string.Empty, string.Empty, true, info.Problem);
        ReefState state = ReefStateThresholds.FromScore(info.WellnessScore);
        string lastPlayed = info.LastPlayedUtc == DateTime.MinValue
            ? string.Empty
            : info.LastPlayedUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
        return new SaveSlotLine(info.SlotId, info.PlayerName, info.Animal, ReefStateLabels.Name(state),
            Mathf.Clamp01(info.WellnessScore / 2f), SaveTime.FormatPlayTime(info.PlayTimeSeconds), lastPlayed,
            false, string.Empty);
    }

    private void SelectSlot(int index)
    {
        if (Screen != MenuScreen.Load || index < 0 || index >= _slotInfos.Count) return;
        _slot = index;
        _view.SelectSlot(index);
    }

    private void ClickSlot(int index)
    {
        if (Screen != MenuScreen.Load || IsConfirmOpen || index < 0 || index >= _slotInfos.Count) return;
        _slot = index;
        SaveSlotInfo info = _slotInfos[index];
        if (info.IsCorrupted)
        {
            _view.SetStatus($"Dieser Spielstand ist beschädigt ({info.Problem}) und kann nur gelöscht werden.");
            return;
        }
        LoadAndPlay(info.SlotId);
    }

    private void AskDelete(int index)
    {
        if (Screen != MenuScreen.Load || IsConfirmOpen || index < 0 || index >= _slotInfos.Count) return;
        _slot = index;
        SaveSlotInfo info = _slotInfos[index];
        string who = info.IsCorrupted ? "den beschädigten Spielstand" : $"den Spielstand von {info.PlayerName}";
        Ask($"Willst du {who} wirklich löschen? Das lässt sich nicht rückgängig machen.", () =>
        {
            _saves.Delete(info.SlotId);
            RefreshSlots();
        });
    }

    private void LoadAndPlay(string slotId)
    {
        if (!_saves.Load(slotId))
        {
            _view.SetStatus("Der Spielstand konnte nicht geladen werden.");
            _saves.RefreshSlots();
            return;
        }
        Leave();
    }

    // ── Settings ──────────────────────────────────────────────────────────────

    private void ShowSettings()
    {
        Screen = MenuScreen.Settings;
        _row = 0;
        _view.ShowScreen(MenuScreen.Settings);
        _view.SetStatus(string.Empty);
        RefreshSettingsRows();
        _view.SelectRow(0);
    }

    private void RefreshSettingsRows()
    {
        _view.SetRows(new[]
        {
            new MenuRowLine("GESAMTLAUTSTÄRKE", Percent(_settings.MasterVolume), _settings.MasterVolume),
            new MenuRowLine("MUSIK", Percent(_settings.MusicVolume), _settings.MusicVolume),
            new MenuRowLine("VOLLBILD", _settings.Fullscreen ? "An" : "Aus", -1f),
            new MenuRowLine("MAUS-EMPFINDLICHKEIT", MouseSensitivity.Format(_settings.MouseSensitivity),
                MouseSensitivity.Normalized(_settings.MouseSensitivity)),
            new MenuRowLine("MAUS Y INVERTIEREN", _settings.InvertY ? "An" : "Aus", -1f),
        });
    }

    private static string Percent(float value) => Mathf.RoundToInt(value * 100f).ToString(CultureInfo.InvariantCulture) + " %";

    private void StepSetting(SettingsRow row, int direction)
    {
        switch (row)
        {
            case SettingsRow.MasterVolume:
                _settings.MasterVolume = Step01(_settings.MasterVolume, direction);
                break;
            case SettingsRow.MusicVolume:
                _settings.MusicVolume = Step01(_settings.MusicVolume, direction);
                break;
            case SettingsRow.Fullscreen:
                _settings.Fullscreen = !_settings.Fullscreen;
                break;
            case SettingsRow.MouseSensitivity:
                _settings.MouseSensitivity = MouseSensitivity.Step(_settings.MouseSensitivity, direction);
                break;
            case SettingsRow.InvertY:
                _settings.InvertY = !_settings.InvertY;
                break;
        }
        _settings.Save();
        RefreshSettingsRows();
    }

    private static float Step01(float value, int direction) =>
        Mathf.Clamp01(Mathf.Round((value + direction * VolumeStep) * 10f) / 10f);

    // ── Character creation ────────────────────────────────────────────────────

    private void ShowCharacterCreation()
    {
        Screen = MenuScreen.CharacterCreation;
        _character.Reset();
        _row = 0;
        _view.ShowScreen(MenuScreen.CharacterCreation);
        _view.SetNameInput(string.Empty);
        _view.SetStatus(_saves.CanCreate ? string.Empty : FullMessage);
        RefreshCharacterRows();
        SelectRow(0);
        _view.ShowPreview(_character.Animal, _character.Look);
    }

    private string FullMessage =>
        $"Alle {_saves.MaxSlots} Spielstände sind belegt – lösche zuerst einen unter „Laden“.";

    private void RefreshCharacterRows()
    {
        var rows = new List<MenuRowLine>(CharacterCreation.Rows.Count);
        foreach (CharacterRow row in CharacterCreation.Rows)
            rows.Add(new MenuRowLine(CharacterCreation.Label(row), _character.Value(row), _character.Slider(row),
                                     row == CharacterRow.Name));
        _view.SetRows(rows);
    }

    private void HandleNameChanged(string name)
    {
        if (Screen != MenuScreen.CharacterCreation) return;
        _character.Name = name ?? string.Empty;
    }

    private void StartNewGame()
    {
        if (Screen != MenuScreen.CharacterCreation || IsConfirmOpen || _leaving) return;
        string problem = _character.Validate();
        if (problem.Length > 0)
        {
            _view.SetStatus(problem);
            SelectRow(0);
            return;
        }
        if (!_saves.CanCreate)
        {
            _view.SetStatus(FullMessage);
            return;
        }
        if (_saves.Create(_character.Name, _character.Animal, _character.Look) == null)
        {
            _view.SetStatus("Der Spielstand konnte nicht angelegt werden.");
            return;
        }
        Leave();
    }

    // ── Rows (settings + character creation) ─────────────────────────────────

    private int RowCount => Screen == MenuScreen.Settings ? SettingsRows.Length
                          : Screen == MenuScreen.CharacterCreation ? CharacterCreation.Rows.Count : 0;

    private void SelectRow(int index)
    {
        if (index < 0 || index >= RowCount) return;
        _row = index;
        _view.SelectRow(index);
        if (Screen == MenuScreen.CharacterCreation)
            _view.FocusNameInput(CharacterCreation.Rows[index] == CharacterRow.Name);
    }

    private void ClickRow(int index)
    {
        if (index < 0 || index >= RowCount || IsConfirmOpen) return;
        SelectRow(index);
        if (Screen == MenuScreen.Settings && IsToggle(SettingsRows[index])) StepSetting(SettingsRows[index], 1);
    }

    private static bool IsToggle(SettingsRow row) => row == SettingsRow.Fullscreen || row == SettingsRow.InvertY;

    private void StepRow(int index, int direction)
    {
        if (index < 0 || index >= RowCount || IsConfirmOpen) return;
        if (Screen == MenuScreen.Settings)
        {
            StepSetting(SettingsRows[index], direction);
            return;
        }
        if (Screen != MenuScreen.CharacterCreation || !_character.Step(CharacterCreation.Rows[index], direction)) return;
        RefreshCharacterRows();
        _view.ShowPreview(_character.Animal, _character.Look);
    }

    // ── Shared ────────────────────────────────────────────────────────────────

    private void Back()
    {
        if (IsConfirmOpen || _leaving) return;
        if (Screen == MenuScreen.Settings) _settings.Save();
        if (Screen != MenuScreen.Main) ShowMain();
    }

    private void Ask(string question, Action onYes)
    {
        _onConfirm = onYes;
        _view.ShowConfirm(question);
    }

    private void Answer(bool yes)
    {
        if (!IsConfirmOpen) return;
        Action action = _onConfirm;
        _onConfirm = null;
        _view.HideConfirm();
        if (yes) action?.Invoke();
    }

    private void Leave()
    {
        _leaving = true;
        _view.PlayTransition(_flow.StartGame);
    }
}
