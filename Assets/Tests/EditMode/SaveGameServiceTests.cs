using System;
using System.Linq;
using NUnit.Framework;

public class SaveGameServiceTests
{
    private MemorySaveFileSystem _files;
    private TokenSaveSerializer _serializer;
    private DateTime _now;
    private SaveGameService _service;

    [SetUp]
    public void SetUp()
    {
        _files = new MemorySaveFileSystem();
        _serializer = new TokenSaveSerializer();
        _now = new DateTime(2026, 11, 20, 12, 0, 0, DateTimeKind.Utc);
        _service = NewService(3);
    }

    private SaveGameService NewService(int maxSlots) =>
        new SaveGameService(_files, _serializer, maxSlots, () => _now, _ => { });

    [Test]
    public void Create_WritesAFileAndMakesTheSlotActive()
    {
        SaveSlotInfo slot = _service.Create("Lina", PlayerAnimal.Turtle);

        Assert.That(slot, Is.Not.Null);
        Assert.That(_files.Exists(slot.SlotId + SaveGameService.FileExtension), Is.True);
        Assert.That(_service.ActiveSlot.SlotId, Is.EqualTo(slot.SlotId));
        Assert.That(_service.PlayerName, Is.EqualTo("Lina"));
        Assert.That(_service.Animal, Is.EqualTo(PlayerAnimal.Turtle));
        Assert.That(_service.Slots.Single().PlayerName, Is.EqualTo("Lina"));
    }

    [Test]
    public void Create_SanitizesTheName()
    {
        _service.Create("   ", PlayerAnimal.Fish);
        Assert.That(_service.PlayerName, Is.EqualTo(PlayerAnimalNames.DefaultPlayerName));
    }

    [Test]
    public void Create_RespectsMaxSlots()
    {
        for (int i = 0; i < 3; i++) Assert.That(_service.Create("P" + i, PlayerAnimal.Fish), Is.Not.Null);

        Assert.That(_service.CanCreate, Is.False);
        Assert.That(_service.Create("too many", PlayerAnimal.Fish), Is.Null);
        Assert.That(_service.Slots.Count, Is.EqualTo(3));
    }

    [Test]
    public void Delete_FreesTheSlotAndClearsItWhenActive()
    {
        SaveSlotInfo slot = _service.Create("A", PlayerAnimal.Fish);

        Assert.That(_service.Delete(slot.SlotId), Is.True);
        Assert.That(_service.Slots, Is.Empty);
        Assert.That(_service.ActiveSlot, Is.Null);
        Assert.That(_service.Delete(slot.SlotId), Is.False, "already gone");
        Assert.That(_service.Create("B", PlayerAnimal.Fish).SlotId, Is.EqualTo(slot.SlotId), "lowest free id is reused");
    }

    [Test]
    public void Load_MissingSlotFails()
    {
        Assert.That(_service.Load("slot_9"), Is.False);
        Assert.That(_service.ActiveSlot, Is.Null);
    }

    [Test]
    public void DamagedFile_IsListedAsCorruptedAndDoesNotLoad()
    {
        _files.Files["slot_1.json"] = "{ not json";
        SaveGameService service = NewService(3);

        SaveSlotInfo slot = service.Slots.Single();
        Assert.That(slot.IsCorrupted, Is.True);
        Assert.That(slot.Problem, Is.Not.Empty);
        Assert.That(service.Load("slot_1"), Is.False);
        Assert.That(service.Create("X", PlayerAnimal.Fish).SlotId, Is.EqualTo("slot_2"), "a damaged file keeps its slot");
        Assert.That(service.Delete("slot_1"), Is.True, "but it can be deleted");
    }

    [Test]
    public void FileFromANewerVersion_IsCorrupted()
    {
        _files.Files["slot_1.json"] = _serializer.Store(new SaveGameData { version = SaveGameData.CurrentVersion + 1 });
        SaveGameService service = NewService(3);

        Assert.That(service.Slots.Single().IsCorrupted, Is.True);
        Assert.That(service.Load("slot_1"), Is.False);
    }

    [Test]
    public void FileFromVersionZero_IsMigratedOnLoad()
    {
        var old = new SaveGameData { version = 0, wellnessScore = 1.3f, quests = null, corals = null };
        old.player.name = "";
        old.player.animal = (PlayerAnimal)42;
        _files.Files["slot_1.json"] = _serializer.Store(old);
        SaveGameService service = NewService(3);

        Assert.That(service.Load("slot_1"), Is.True);
        Assert.That(service.ActiveData.version, Is.EqualTo(SaveGameData.CurrentVersion));
        Assert.That(service.PlayerName, Is.EqualTo(PlayerAnimalNames.DefaultPlayerName));
        Assert.That(service.Animal, Is.EqualTo(PlayerAnimal.Fish));
        Assert.That(service.ActiveData.quests, Is.Not.Null);
        Assert.That(service.ActiveData.corals, Is.Not.Null);
        Assert.That(service.ActiveData.wellnessScore, Is.EqualTo(1.3f), "data survives the migration");
    }

    [Test]
    public void Save_CapturesEveryContributorAndStampsTheTime()
    {
        _service.Create("A", PlayerAnimal.Fish);
        var first = new RecordingContributor { Value = "Kim" };
        var second = new RecordingContributor { Value = "Kim" };
        _service.Attach(new ISaveContributor[] { first, second });
        int writes = _files.Writes;
        SaveSlotInfo saved = null;
        _service.OnSaved += s => saved = s;
        _now = _now.AddMinutes(5);

        Assert.That(_service.Save(), Is.True);

        Assert.That(first.Captures + second.Captures, Is.EqualTo(2));
        Assert.That(_files.Writes, Is.EqualTo(writes + 1));
        Assert.That(_service.ActiveData.hasGameState, Is.True);
        Assert.That(saved.LastPlayedUtc, Is.EqualTo(_now));
    }

    [Test]
    public void Save_WithoutActiveSlotFails() => Assert.That(_service.Save(), Is.False);

    [Test]
    public void RestoreActive_SkipsAFreshSlotSoStartStateStays()
    {
        _service.Create("A", PlayerAnimal.Fish);
        var contributor = new RecordingContributor();
        _service.Attach(new ISaveContributor[] { contributor });

        _service.RestoreActive();

        Assert.That(contributor.Restores, Is.EqualTo(0));
    }

    [Test]
    public void SaveThenLoadThenRestore_RoundTripsThroughTheFile()
    {
        SaveSlotInfo slot = _service.Create("A", PlayerAnimal.Fish);
        var writer = new RecordingContributor { Value = "Robin" };
        _service.Attach(new ISaveContributor[] { writer });
        _service.Save();

        SaveGameService fresh = NewService(3);
        var reader = new RecordingContributor();
        Assert.That(fresh.Load(slot.SlotId), Is.True);
        fresh.Attach(new ISaveContributor[] { reader });
        fresh.RestoreActive();

        Assert.That(reader.Value, Is.EqualTo("Robin"));
    }

    [Test]
    public void BrokenContributor_DoesNotStopTheOthers()
    {
        _service.Create("A", PlayerAnimal.Fish);
        var broken = new RecordingContributor { Throw = true };
        var fine = new RecordingContributor { Value = "ok" };
        _service.Attach(new ISaveContributor[] { broken, fine });

        Assert.That(_service.Save(), Is.True);
        _service.RestoreActive();

        Assert.That(fine.Captures, Is.EqualTo(1));
        Assert.That(fine.Restores, Is.EqualTo(1));
    }

    [Test]
    public void DevSlot_IsReusedAndNeverListed()
    {
        SaveSlotInfo dev = _service.LoadOrCreateDevSlot();
        _service.Attach(new ISaveContributor[] { new RecordingContributor() });
        _service.Save();

        Assert.That(dev.SlotId, Is.EqualTo(SaveGameService.DevSlotId));
        Assert.That(_service.Slots, Is.Empty);
        Assert.That(_service.CanCreate, Is.True, "the dev slot takes no player slot");
        Assert.That(NewService(3).LoadOrCreateDevSlot().SlotId, Is.EqualTo(SaveGameService.DevSlotId));
    }

    [Test]
    public void Slots_AreSortedByLastPlayed()
    {
        _service.Create("old", PlayerAnimal.Fish);
        _now = _now.AddHours(1);
        _service.Create("new", PlayerAnimal.Fish);

        Assert.That(_service.Slots.Select(s => s.PlayerName), Is.EqualTo(new[] { "new", "old" }));
    }

    [Test]
    public void Detach_StopsCapturing()
    {
        _service.Create("A", PlayerAnimal.Fish);
        var contributor = new RecordingContributor();
        _service.Attach(new ISaveContributor[] { contributor });
        _service.Detach();
        _service.Save();
        Assert.That(contributor.Captures, Is.EqualTo(0));
    }
}
