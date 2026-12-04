using System;
using System.Linq;
using NUnit.Framework;

public class MainMenuPresenterTests
{
    private FakeMenuView _view;
    private FakeMenuInput _input;
    private MemorySaveFileSystem _files;
    private TokenSaveSerializer _serializer;
    private SaveGameService _saves;
    private FakeSceneFlow _flow;
    private FakeSettings _settings;
    private MainMenuPresenter _presenter;

    private static readonly int Continue = (int)MainMenuItem.Continue;
    private static readonly int NewGame = (int)MainMenuItem.NewGame;
    private static readonly int Load = (int)MainMenuItem.Load;
    private static readonly int Settings = (int)MainMenuItem.Settings;
    private static readonly int Quit = (int)MainMenuItem.Quit;

    [SetUp]
    public void SetUp()
    {
        _view = new FakeMenuView();
        _input = new FakeMenuInput();
        _files = new MemorySaveFileSystem();
        _serializer = new TokenSaveSerializer();
        _flow = new FakeSceneFlow();
        _settings = new FakeSettings();
    }

    [TearDown]
    public void TearDown() => _presenter?.Dispose();

    private void Start(int maxSlots = 3, params string[] existingPlayers)
    {
        var seed = new SaveGameService(_files, _serializer, maxSlots, null, _ => { });
        foreach (string player in existingPlayers) seed.Create(player, PlayerAnimal.Crab);
        _saves = new SaveGameService(_files, _serializer, maxSlots, null, _ => { });
        _presenter = new MainMenuPresenter(_view, _input, _saves, _flow, _settings);
    }

    private void Tick()
    {
        _presenter.Tick(0.1f);
        _input.Clear();
    }

    // ── Main list ─────────────────────────────────────────────────────────────

    [Test]
    public void WithoutSaves_ContinueAndLoadAreDisabledAndNewGameIsSelected()
    {
        Start();
        Assert.That(_view.Items[Continue].Enabled, Is.False);
        Assert.That(_view.Items[Load].Enabled, Is.False);
        Assert.That(_view.SelectedItem, Is.EqualTo(NewGame));
        Assert.That(_view.Items[Quit].GapBefore, Is.True);
    }

    [Test]
    public void WithSaves_ContinueIsSelected()
    {
        Start(3, "Lina");
        Assert.That(_view.Items[Continue].Enabled, Is.True);
        Assert.That(_view.SelectedItem, Is.EqualTo(Continue));
    }

    [Test]
    public void Navigation_SkipsDisabledItemsAndWraps()
    {
        Start();
        _input.Vertical = 1;
        Tick();
        Assert.That(_view.SelectedItem, Is.EqualTo(Settings), "Load is disabled");
        _input.Vertical = 1;
        Tick();
        Assert.That(_view.SelectedItem, Is.EqualTo(Quit));
        _input.Vertical = 1;
        Tick();
        Assert.That(_view.SelectedItem, Is.EqualTo(NewGame), "wraps past the disabled Continue");
    }

    [Test]
    public void HoveringADisabledItem_DoesNotSelectIt()
    {
        Start();
        _view.HoverItem(Continue);
        Assert.That(_view.SelectedItem, Is.EqualTo(NewGame));
    }

    [Test]
    public void Continue_LoadsTheLastPlayedSlotAndStartsTheGame()
    {
        Start(3, "Lina");
        _input.Confirm = true;
        Tick();
        Assert.That(_saves.ActiveSlot.PlayerName, Is.EqualTo("Lina"));
        Assert.That(_flow.Started, Is.EqualTo(1));
        Assert.That(_view.Transitions, Is.EqualTo(1));
    }

    [Test]
    public void Continue_SkipsDamagedSlots()
    {
        _files.Files["slot_9.json"] = "broken";
        Start(9);
        Assert.That(_view.Items[Continue].Enabled, Is.False, "only a damaged slot exists");
        Assert.That(_view.Items[Load].Enabled, Is.True, "but it can be opened to delete it");
    }

    [Test]
    public void EscapeOnTheTitle_AsksBeforeQuitting()
    {
        Start();
        _input.Back = true;
        Tick();
        Assert.That(_view.Confirm, Is.Not.Null);
        Assert.That(_flow.Quits, Is.EqualTo(0));

        _input.Back = true;
        Tick();
        Assert.That(_view.Confirm, Is.Null, "Esc answers no");
        Assert.That(_flow.Quits, Is.EqualTo(0));

        _view.ClickItem(Quit);
        _input.Confirm = true;
        Tick();
        Assert.That(_flow.Quits, Is.EqualTo(1));
    }

    // ── Character creation ────────────────────────────────────────────────────

    [Test]
    public void NewGame_OpensCharacterCreationWithTheNameRowFocused()
    {
        Start();
        _view.ClickItem(NewGame);
        Assert.That(_view.Screen, Is.EqualTo(MenuScreen.CharacterCreation));
        Assert.That(_view.Rows.Count, Is.EqualTo(CharacterCreation.Rows.Count));
        Assert.That(_view.Rows[0].IsTextInput, Is.True);
        Assert.That(_view.NameFocused, Is.True);
        Assert.That(_view.PreviewAnimal, Is.EqualTo(PlayerAnimal.Fish));
    }

    [Test]
    public void EmptyName_IsRejected()
    {
        Start();
        _view.ClickItem(NewGame);
        _view.TypeName("   ");
        _input.Confirm = true;
        Tick();
        Assert.That(_saves.Slots, Is.Empty);
        Assert.That(_view.Status, Is.Not.Empty);
        Assert.That(_flow.Started, Is.EqualTo(0));
    }

    [Test]
    public void StartWithName_CreatesTheSlotWithAnimalAndLook()
    {
        Start();
        _view.ClickItem(NewGame);
        _view.TypeName("Mira");
        _view.StepRow(1, 1);                 // Tier: Fish → Crab
        _view.StepRow(2, 1);                 // Größe +5 %
        _view.StepRow(3, 1);                 // Farbton an
        _view.ClickStart();

        SaveSlotInfo slot = _saves.Slots.Single();
        Assert.That(slot.PlayerName, Is.EqualTo("Mira"));
        Assert.That(slot.Animal, Is.EqualTo(PlayerAnimal.Crab));
        Assert.That(_saves.Look.scale, Is.EqualTo(1.05f).Within(1e-4f));
        Assert.That(_saves.Look.tinted, Is.True);
        Assert.That(_flow.Started, Is.EqualTo(1));
    }

    [Test]
    public void FullSlots_ShowAHintInsteadOfCreating()
    {
        Start(1, "Ada");
        _view.ClickItem(NewGame);
        Assert.That(_view.Status, Does.Contain("belegt"), "warned right away");
        _view.TypeName("Bo");
        _view.ClickStart();
        Assert.That(_saves.Slots.Count, Is.EqualTo(1));
        Assert.That(_flow.Started, Is.EqualTo(0));
    }

    [Test]
    public void WhileTyping_LettersDoNotNavigateOrRotate()
    {
        Start();
        _view.ClickItem(NewGame);
        _view.IsTextInputFocused = true;
        _input.Rotate = 1;
        _input.Horizontal = 1;
        Tick();
        Assert.That(_input.LettersAllowed, Is.False);
        Assert.That(_view.Rotation, Is.EqualTo(0f));
        Assert.That(_view.PreviewAnimal, Is.EqualTo(PlayerAnimal.Fish), "arrows edit the text, not the animal");
    }

    [Test]
    public void ArrowsChangeTheAnimalAndRefreshThePreview()
    {
        Start();
        _view.ClickItem(NewGame);
        _input.Vertical = 1;
        Tick();
        Assert.That(_view.SelectedRow, Is.EqualTo(1));
        Assert.That(_view.NameFocused, Is.False);
        _input.Horizontal = -1;
        Tick();
        Assert.That(_view.PreviewAnimal, Is.EqualTo(PlayerAnimal.Shark), "wraps backwards");
        Assert.That(_view.Rows[1].Value, Is.EqualTo("Hai"));
    }

    [Test]
    public void PreviewTurnsWithADAndZoomsWithTheWheel()
    {
        Start();
        _view.ClickItem(NewGame);
        _input.Vertical = 1;
        Tick();
        _input.Rotate = 1;
        _input.Zoom = 2f;
        Tick();
        Assert.That(_view.Rotation, Is.EqualTo(MainMenuPresenter.RotateDegreesPerSecond * 0.1f).Within(1e-4f));
        Assert.That(_view.Zoom, Is.EqualTo(2f));
        _view.Drag(15f);
        Assert.That(_view.Rotation, Is.GreaterThan(15f));
    }

    [Test]
    public void EscapeLeavesCharacterCreation()
    {
        Start();
        _view.ClickItem(NewGame);
        _input.Back = true;
        Tick();
        Assert.That(_view.Screen, Is.EqualTo(MenuScreen.Main));
    }

    // ── Load ──────────────────────────────────────────────────────────────────

    [Test]
    public void Load_ListsSlotsAndLoadsTheSelectedOne()
    {
        Start(3, "Ada", "Bo");
        _view.ClickItem(Load);
        Assert.That(_view.Screen, Is.EqualTo(MenuScreen.Load));
        Assert.That(_view.Slots.Count, Is.EqualTo(2));
        _view.ClickSlot(1);
        Assert.That(_saves.ActiveSlot.SlotId, Is.EqualTo(_view.Slots[1].SlotId));
        Assert.That(_flow.Started, Is.EqualTo(1));
    }

    [Test]
    public void Delete_AsksFirstThenRemovesAndReturnsWhenEmpty()
    {
        Start(3, "Ada");
        _view.ClickItem(Load);
        _input.Delete = true;
        Tick();
        Assert.That(_view.Confirm, Does.Contain("Ada"));
        Assert.That(_saves.Slots.Count, Is.EqualTo(1));

        _view.Answer(true);
        Assert.That(_saves.Slots, Is.Empty);
        Assert.That(_view.Screen, Is.EqualTo(MenuScreen.Main), "nothing left to list");
        Assert.That(_view.Items[Continue].Enabled, Is.False);
    }

    [Test]
    public void Delete_AnsweredNoKeepsTheSlot()
    {
        Start(3, "Ada");
        _view.ClickItem(Load);
        _view.ClickDelete(0);
        _view.Answer(false);
        Assert.That(_saves.Slots.Count, Is.EqualTo(1));
    }

    [Test]
    public void DamagedSlot_IsMarkedAndCannotBeLoaded()
    {
        _files.Files["slot_1.json"] = "broken";
        Start();
        _view.ClickItem(Load);
        Assert.That(_view.Slots[0].Corrupted, Is.True);
        _view.ClickSlot(0);
        Assert.That(_flow.Started, Is.EqualTo(0));
        Assert.That(_view.Status, Does.Contain("beschädigt"));
    }

    [Test]
    public void SlotLine_ShowsReefStateAndWellness()
    {
        var data = new SaveGameData { slotId = "slot_1", wellnessScore = 1.7f };
        data.player.name = "Ada";
        data.player.playTimeSeconds = 3900;
        SaveSlotLine line = MainMenuPresenter.ToLine(SaveSlotInfo.From(data));
        Assert.That(line.ReefStateWord, Is.EqualTo(ReefStateLabels.Name(ReefState.Restored)));
        Assert.That(line.Wellness01, Is.EqualTo(0.85f).Within(1e-4f));
        Assert.That(line.PlayTime, Is.EqualTo("1 h 05 min"));
    }

    // ── Settings ──────────────────────────────────────────────────────────────

    [Test]
    public void Settings_StepVolumesAndToggleFullscreen()
    {
        Start();
        _view.ClickItem(Settings);
        Assert.That(_view.Screen, Is.EqualTo(MenuScreen.Settings));
        _input.Horizontal = -1;
        Tick();
        Assert.That(_settings.MasterVolume, Is.EqualTo(0.9f).Within(1e-4f));
        _view.ClickRow(2);
        Assert.That(_settings.Fullscreen, Is.False);
        Assert.That(_settings.Saves, Is.GreaterThanOrEqualTo(2));
        Assert.That(_view.Rows[0].Value, Is.EqualTo("90 %"));
    }

    [Test]
    public void Settings_MouseSensitivityStepsAndInvertYToggles()
    {
        Start();
        _view.ClickItem(Settings);
        _view.StepRow(3, 1);
        Assert.That(_settings.MouseSensitivity, Is.EqualTo(1.1f).Within(1e-4f));
        Assert.That(_view.Rows[3].Value, Is.EqualTo("1,1×"));
        for (int i = 0; i < 40; i++) _view.StepRow(3, -1);
        Assert.That(_settings.MouseSensitivity, Is.EqualTo(MouseSensitivity.Min).Within(1e-4f));
        _view.ClickRow(4);
        Assert.That(_settings.InvertY, Is.True);
        Assert.That(_view.Rows[4].Value, Is.EqualTo("An"));
    }

    [Test]
    public void Settings_VolumeStaysInRange()
    {
        Start();
        _view.ClickItem(Settings);
        for (int i = 0; i < 3; i++) _view.StepRow(0, 1);
        Assert.That(_settings.MasterVolume, Is.EqualTo(1f));
    }
}

public class CharacterCreationTests
{
    [Test]
    public void Animal_CyclesThroughAllAnimals()
    {
        var creation = new CharacterCreation();
        int count = Enum.GetValues(typeof(PlayerAnimal)).Length;
        for (int i = 0; i < count; i++) creation.Step(CharacterRow.Animal, 1);
        Assert.That(creation.Animal, Is.EqualTo(PlayerAnimal.Fish));
    }

    [Test]
    public void Size_IsClampedAndReportsNoChangeAtTheLimit()
    {
        var creation = new CharacterCreation();
        for (int i = 0; i < 20; i++) creation.Step(CharacterRow.Size, 1);
        Assert.That(creation.Look.scale, Is.EqualTo(PlayerLook.MaxScale).Within(1e-4f));
        Assert.That(creation.Step(CharacterRow.Size, 1), Is.False);
        Assert.That(creation.Slider(CharacterRow.Size), Is.EqualTo(1f).Within(1e-4f));
    }

    [Test]
    public void Tint_RunsFromNaturalThroughTheHuesBackToNatural()
    {
        var creation = new CharacterCreation();
        Assert.That(creation.Value(CharacterRow.Tint), Is.EqualTo("Natürlich"));
        creation.Step(CharacterRow.Tint, 1);
        Assert.That(creation.Look.tinted, Is.True);
        Assert.That(creation.Value(CharacterRow.Tint), Is.EqualTo("0°"));
        creation.Step(CharacterRow.Tint, -1);
        Assert.That(creation.Look.tinted, Is.False, "stepping back from the first hue switches it off");
        creation.Step(CharacterRow.Tint, -1);
        Assert.That(creation.Look.hue, Is.EqualTo(1f - CharacterCreation.HueStep).Within(1e-4f), "from natural backwards: last hue");
    }

    [Test]
    public void Validate_NeedsAName()
    {
        var creation = new CharacterCreation();
        Assert.That(creation.Validate(), Is.Not.Empty);
        creation.Name = "Lina";
        Assert.That(creation.Validate(), Is.Empty);
    }

    [Test]
    public void NameRow_HasNoSliderAndOtherRowsHaveLabels()
    {
        var creation = new CharacterCreation();
        Assert.That(creation.Slider(CharacterRow.Name), Is.EqualTo(-1f));
        Assert.That(creation.Slider(CharacterRow.Animal), Is.EqualTo(-1f));
        foreach (CharacterRow row in CharacterCreation.Rows) Assert.That(CharacterCreation.Label(row), Is.Not.Empty);
    }

    [Test]
    public void PlayerLook_NormalizesDefaultAndOutOfRange()
    {
        Assert.That(default(PlayerLook).Normalized().scale, Is.EqualTo(1f));
        Assert.That(new PlayerLook { scale = 5f }.Normalized().scale, Is.EqualTo(PlayerLook.MaxScale));
        Assert.That(new PlayerLook { scale = 1f, hue = 1.25f }.Normalized().hue, Is.EqualTo(0.25f).Within(1e-4f));
        Assert.That(PlayerLook.Default.TintColor, Is.EqualTo(UnityEngine.Color.white));
    }
}
