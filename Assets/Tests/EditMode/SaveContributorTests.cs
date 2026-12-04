using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

// Capture into SaveGameData, restore into a fresh instance, compare — one test per contributor plus a whole game.
public class SaveContributorTests
{
    private readonly List<QuestDefinition> _quests = new List<QuestDefinition>();

    [TearDown]
    public void TearDown()
    {
        foreach (QuestDefinition quest in _quests) UnityEngine.Object.DestroyImmediate(quest);
        _quests.Clear();
    }

    private QuestDefinition Quest(string id, QuestType type = QuestType.TrashZoneClear, int target = 5,
                                  QuestOrigin origin = QuestOrigin.Story)
    {
        var quest = ScriptableObject.CreateInstance<QuestDefinition>();
        quest.questId = id;
        quest.questType = type;
        quest.targetAmount = target;
        quest.origin = origin;
        _quests.Add(quest);
        return quest;
    }

    [Test]
    public void Trash_RoundTripsLifetimeAndStockSeparately()
    {
        var source = new TrashCollectionService();
        for (int i = 0; i < 3; i++) source.NotifyTrashCollected("becher");
        source.NotifyTrashCollected("fass");
        source.TrySpend(new[] { ("becher", 2) });

        var data = new SaveGameData();
        source.Capture(data);
        var target = new TrashCollectionService();
        target.Restore(data);

        Assert.That(target.GetCount("becher"), Is.EqualTo(3));
        Assert.That(target.GetHeld("becher"), Is.EqualTo(1));
        Assert.That(target.TotalCount, Is.EqualTo(4));
        Assert.That(target.TotalHeld, Is.EqualTo(2));
    }

    [Test]
    public void Seedlings_RoundTripAndReplaceTheStartStock()
    {
        var start = new[] { new SeedlingStock { coralType = CoralType.BubbleCoral, amount = 5 } };
        var source = new CoralSeedlingService(start);
        source.TrySpend(CoralType.BubbleCoral);
        source.Add(CoralType.RedCoral, 2);

        var data = new SaveGameData();
        source.Capture(data);
        var target = new CoralSeedlingService(start);
        target.Restore(data);

        Assert.That(target.GetCount(CoralType.BubbleCoral), Is.EqualTo(4));
        Assert.That(target.GetCount(CoralType.RedCoral), Is.EqualTo(2));
        Assert.That(target.TotalCount, Is.EqualTo(6));
    }

    [Test]
    public void Seedlings_SavedEmptyStaysEmpty()
    {
        var start = new[] { new SeedlingStock { coralType = CoralType.BubbleCoral, amount = 5 } };
        var data = new SaveGameData();
        var target = new CoralSeedlingService(start);
        target.Restore(data);
        Assert.That(target.TotalCount, Is.EqualTo(0));
    }

    [Test]
    public void Unlocks_RoundTrip()
    {
        var source = new CoralUnlockService();
        source.Unlock(CoralType.TreeCoral);
        var data = new SaveGameData();
        source.Capture(data);

        var target = new CoralUnlockService();
        target.Restore(data);

        Assert.That(target.IsUnlocked(CoralType.TreeCoral), Is.True);
        Assert.That(target.IsUnlocked(CoralType.BubbleCoral), Is.True);
        Assert.That(target.IsUnlocked(CoralType.RedCoral), Is.False);
    }

    [Test]
    public void CoralCollection_RoundTrips()
    {
        var source = new CoralCollectionService();
        source.NotifyCoralPlanted(CoralType.TreeCoral);
        source.NotifyCoralPlanted(CoralType.TreeCoral);
        var data = new SaveGameData();
        source.Capture(data);

        var target = new CoralCollectionService();
        target.Restore(data);

        Assert.That(target.GetCount(CoralType.TreeCoral), Is.EqualTo(2));
        Assert.That(target.TotalCount, Is.EqualTo(2));
    }

    [Test]
    public void Wellness_RoundTripsClamped()
    {
        var data = new SaveGameData { wellnessScore = 1.42f };
        var target = new WellnessService(ScriptableObject.CreateInstance<WellnessConfig>());
        float announced = -1f;
        target.OnScoreChanged += s => announced = s;
        target.Restore(data);
        Assert.That(target.Score, Is.EqualTo(1.42f).Within(1e-5f));
        Assert.That(announced, Is.EqualTo(1.42f).Within(1e-5f));

        data.wellnessScore = 7f;
        target.Restore(data);
        Assert.That(target.Score, Is.EqualTo(2f));
    }

    [Test]
    public void PlayTime_RoundTrips()
    {
        var source = new PlayTimeService();
        source.Advance(90f);
        source.Advance(-5f);
        var data = new SaveGameData();
        source.Capture(data);

        var target = new PlayTimeService();
        target.Restore(data);
        Assert.That(target.PlayTimeSeconds, Is.EqualTo(90.0).Within(1e-6));
    }

    [Test]
    public void Trades_RoundTripTheSoldStock()
    {
        var data = new SaveGameData();
        data.tradesDone.Add(new CountSaveData("reef_red/red_1", 2));
        var wellness = new SaveFakeWellness();
        var unlocks = new CoralUnlockService();
        var service = new ReefTradeService(new TrashCollectionService(), new CoralSeedlingService(null), unlocks, wellness);

        service.Restore(data);
        var captured = new SaveGameData();
        service.Capture(captured);

        Assert.That(captured.tradesDone.Count, Is.EqualTo(1));
        Assert.That(captured.tradesDone[0].id, Is.EqualTo("reef_red/red_1"));
        Assert.That(captured.tradesDone[0].count, Is.EqualTo(2));
    }

    [Test]
    public void Quests_RoundTripStatusProgressAndGiver()
    {
        QuestDefinition done = Quest("turtle_01");
        QuestDefinition active = Quest("turtle_02", target: 3);
        QuestDefinition available = Quest("turtle_03");
        var source = new QuestService(new CoralUnlockService(), new SaveFakeWellness());
        source.RegisterAvailable(done, "Schildkröte");
        source.StartQuest(done);
        source.CompleteQuest(done);
        source.RegisterAvailable(active, "Schildkröte");
        source.StartQuest(active);
        source.NotifyTrashCollected("becher");
        source.RegisterAvailable(available, "Schildkröte");

        var data = new SaveGameData();
        source.Capture(data);
        var lookup = new Dictionary<string, QuestDefinition> { ["turtle_01"] = done, ["turtle_02"] = active, ["turtle_03"] = available };
        var target = new QuestService(new CoralUnlockService(), new SaveFakeWellness());
        target.SetQuestLookup(id => lookup.TryGetValue(id, out QuestDefinition q) ? q : null);
        target.Restore(data);

        Assert.That(target.GetEntry(done).Status, Is.EqualTo(QuestStatus.Completed));
        Assert.That(target.IsActive(active), Is.True);
        Assert.That(target.GetProgress(active), Is.EqualTo(1));
        Assert.That(target.ActiveStoryQuest, Is.SameAs(active));
        Assert.That(target.GetEntry(available).Status, Is.EqualTo(QuestStatus.Available));
        Assert.That(target.GetEntry(available).GiverId, Is.EqualTo("Schildkröte"));

        target.NotifyTrashCollected("becher");
        target.NotifyTrashCollected("becher");
        Assert.That(target.GetEntry(active).Status, Is.EqualTo(QuestStatus.Completed), "progress continues after load");
    }

    [Test]
    public void Quests_WithoutLookup_ComeBackWhenTheGiverAsks()
    {
        QuestDefinition done = Quest("crab_01");
        var data = new SaveGameData();
        data.quests.Add(new QuestSaveData { questId = "crab_01", giverId = "Krabbe", status = QuestStatus.Completed, progress = 5 });
        var target = new QuestService(new CoralUnlockService(), new SaveFakeWellness());
        target.Restore(data);

        Assert.That(target.GetEntry(done).Status, Is.EqualTo(QuestStatus.Completed));

        var again = new SaveGameData();
        target.Capture(again);
        Assert.That(again.quests.Count, Is.EqualTo(1), "neither lost nor doubled");
    }

    [Test]
    public void Quests_PendingOnesSurviveTheNextSave()
    {
        var data = new SaveGameData();
        data.quests.Add(new QuestSaveData { questId = "manta_01", status = QuestStatus.Completed });
        var target = new QuestService(new CoralUnlockService(), new SaveFakeWellness());
        target.Restore(data);

        var again = new SaveGameData();
        target.Capture(again);
        Assert.That(again.quests.Count, Is.EqualTo(1), "Mira's quests stay saved while she is not in the reef");
    }

    [Test]
    public void Quests_UnknownIdWithCatalog_IsDroppedAndDoesNotBlockTheStorySlot()
    {
        QuestDefinition turtle = Quest("turtle_01", QuestType.TrashTypeCollect, target: 4);
        var data = new SaveGameData();
        data.quests.Add(new QuestSaveData { questId = "1", giverId = "Schildkröte", status = QuestStatus.Active, progress = 0 });
        data.quests.Add(new QuestSaveData { questId = "turtle_01", giverId = "Schildkröte", status = QuestStatus.Available });
        var target = new QuestService(new CoralUnlockService(), new SaveFakeWellness());
        target.SetQuestLookup(id => id == "turtle_01" ? turtle : null);

        Assert.DoesNotThrow(() => target.Restore(data));
        Assert.That(target.ActiveStoryQuest, Is.Null, "the old test quest holds no slot");
        Assert.That(target.Entries.Count, Is.EqualTo(1));
        Assert.That(target.CanStart(turtle), Is.True, "Selma's first quest can start right away");

        var again = new SaveGameData();
        target.Capture(again);
        Assert.That(again.quests.Count, Is.EqualTo(1));
        Assert.That(again.quests[0].questId, Is.EqualTo("turtle_01"), "the unknown id is gone after the next save");
    }

    [Test]
    public void Quests_ProceduralOnesAreNotSaved()
    {
        QuestDefinition procedural = Quest("proc_zone_x_1", origin: QuestOrigin.Procedural);
        var source = new QuestService(new CoralUnlockService(), new SaveFakeWellness());
        source.RegisterAvailable(procedural, "Hai");
        source.StartQuest(procedural);

        var data = new SaveGameData();
        source.Capture(data);
        Assert.That(data.quests, Is.Empty);
    }

    [Test]
    public void Quests_RestoringDoesNotPayRewardsAgain()
    {
        QuestDefinition done = Quest("turtle_01");
        done.rewardUnlock = CoralType.TreeCoral;
        var data = new SaveGameData();
        data.quests.Add(new QuestSaveData { questId = "turtle_01", status = QuestStatus.Completed, progress = 5 });
        var unlocks = new CoralUnlockService();
        var target = new QuestService(unlocks, new SaveFakeWellness());
        target.SetQuestLookup(id => id == "turtle_01" ? done : null);
        target.Restore(data);

        Assert.That(unlocks.IsUnlocked(CoralType.TreeCoral), Is.False, "unlocks come from their own section");
    }

    [Test]
    public void WholeGame_RoundTripsThroughTheSaveService()
    {
        var files = new MemorySaveFileSystem();
        var serializer = new TokenSaveSerializer();
        var saves = new SaveGameService(files, serializer, 6, null, _ => { });
        SaveSlotInfo slot = saves.Create("Mo", PlayerAnimal.Shark);

        var trash = new TrashCollectionService();
        var seedlings = new CoralSeedlingService(null);
        var unlocks = new CoralUnlockService();
        var playTime = new PlayTimeService();
        trash.NotifyTrashCollected("strohhalm");
        seedlings.Add(CoralType.TreeCoral, 3);
        unlocks.Unlock(CoralType.TreeCoral);
        playTime.Advance(42f);
        saves.Attach(new ISaveContributor[] { trash, seedlings, unlocks, playTime });
        Assert.That(saves.Save(), Is.True);

        var loaded = new SaveGameService(files, serializer, 6, null, _ => { });
        Assert.That(loaded.Load(slot.SlotId), Is.True);
        var trash2 = new TrashCollectionService();
        var seedlings2 = new CoralSeedlingService(new[] { new SeedlingStock { coralType = CoralType.BubbleCoral, amount = 5 } });
        var unlocks2 = new CoralUnlockService();
        var playTime2 = new PlayTimeService();
        loaded.Attach(new ISaveContributor[] { trash2, seedlings2, unlocks2, playTime2 });
        loaded.RestoreActive();

        Assert.That(loaded.PlayerName, Is.EqualTo("Mo"));
        Assert.That(loaded.Animal, Is.EqualTo(PlayerAnimal.Shark));
        Assert.That(trash2.GetHeld("strohhalm"), Is.EqualTo(1));
        Assert.That(seedlings2.GetCount(CoralType.TreeCoral), Is.EqualTo(3));
        Assert.That(seedlings2.GetCount(CoralType.BubbleCoral), Is.EqualTo(0));
        Assert.That(unlocks2.IsUnlocked(CoralType.TreeCoral), Is.True);
        Assert.That(playTime2.PlayTimeSeconds, Is.EqualTo(42.0).Within(1e-6));
        Assert.That(loaded.Slots.Single(s => s.SlotId == slot.SlotId).PlayTimeSeconds, Is.EqualTo(42.0).Within(1e-6));
    }
}

public class AutosaveTimerTests
{
    [Test]
    public void FiresOncePerInterval()
    {
        var timer = new AutosaveTimer(180f);
        Assert.That(timer.Tick(179f, true), Is.False);
        Assert.That(timer.Tick(1f, true), Is.True);
        Assert.That(timer.Tick(1f, true), Is.False, "restarted");
    }

    [Test]
    public void WaitsWhileSavingIsBlocked_ThenSavesAtOnce()
    {
        var timer = new AutosaveTimer(10f);
        Assert.That(timer.Tick(12f, false), Is.False);
        Assert.That(timer.Tick(0f, true), Is.True);
    }

    [Test]
    public void ResetRestartsTheInterval()
    {
        var timer = new AutosaveTimer(10f);
        timer.Tick(9f, true);
        timer.Reset();
        Assert.That(timer.Tick(5f, true), Is.False);
    }

    [Test]
    public void ZeroIntervalNeverFires()
    {
        var timer = new AutosaveTimer(0f);
        Assert.That(timer.Enabled, Is.False);
        Assert.That(timer.Tick(10000f, true), Is.False);
    }
}

public class PlayerAnimalNamesTests
{
    [TestCase("  Lina  ", "Lina")]
    [TestCase("", PlayerAnimalNames.DefaultPlayerName)]
    [TestCase(null, PlayerAnimalNames.DefaultPlayerName)]
    [TestCase("{player}", "player")]
    [TestCase("Ab\ncd", "Abcd")]
    [TestCase("Abcdefghijklmnopqrstuvwxyz", "Abcdefghijklmnopqrst")]
    public void SanitizeName(string input, string expected) =>
        Assert.That(PlayerAnimalNames.SanitizeName(input), Is.EqualTo(expected));
}

public class DiskSaveFileSystemTests
{
    private string _folder;

    [SetUp]
    public void SetUp() => _folder = Path.Combine(Path.GetTempPath(), "riff_save_test_" + Guid.NewGuid().ToString("N"));

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    [Test]
    public void WriteAtomic_CreatesAndReplacesWithoutLeavingTempFiles()
    {
        var files = new DiskSaveFileSystem(_folder);
        files.WriteAtomic("slot_1.json", "a");
        files.WriteAtomic("slot_1.json", "b");

        Assert.That(files.Read("slot_1.json"), Is.EqualTo("b"));
        Assert.That(files.ListFiles(".json"), Is.EquivalentTo(new[] { "slot_1.json" }));
        Assert.That(Directory.GetFiles(_folder).Length, Is.EqualTo(1), "no .tmp or .bak left");

        files.Delete("slot_1.json");
        Assert.That(files.Exists("slot_1.json"), Is.False);
    }

    [Test]
    public void ListFiles_MissingFolderIsEmpty() =>
        Assert.That(new DiskSaveFileSystem(_folder).ListFiles(".json"), Is.Empty);
}

// JsonUtility is native: this one runs only inside Unity's test runner.
public class JsonSaveSerializerTests
{
    [Test]
    public void RoundTripsEverySection()
    {
        var data = new SaveGameData { slotId = "slot_1", wellnessScore = 1.5f, hasGameState = true };
        data.player.name = "Lina";
        data.player.animal = PlayerAnimal.MantaRay;
        data.player.position = new Vector3(1f, 2f, 3f);
        data.corals.Add(new CoralSaveData { prefabIndex = 2, type = CoralType.TreeCoral, position = Vector3.one });
        data.quests.Add(new QuestSaveData { questId = "crab_01", status = QuestStatus.Completed, progress = 3 });
        data.unlockedCorals.Add(CoralType.RedCoral);
        data.trashHeld.Add(new CountSaveData("fass", 4));

        var serializer = new JsonSaveSerializer();
        SaveGameData back = serializer.Deserialize(serializer.Serialize(data));

        Assert.That(back.player.name, Is.EqualTo("Lina"));
        Assert.That(back.player.animal, Is.EqualTo(PlayerAnimal.MantaRay));
        Assert.That(back.player.position, Is.EqualTo(new Vector3(1f, 2f, 3f)));
        Assert.That(back.corals[0].type, Is.EqualTo(CoralType.TreeCoral));
        Assert.That(back.quests[0].status, Is.EqualTo(QuestStatus.Completed));
        Assert.That(back.unlockedCorals, Is.EqualTo(new[] { CoralType.RedCoral }));
        Assert.That(back.trashHeld[0].count, Is.EqualTo(4));
        Assert.That(back.hasGameState, Is.True);
    }

    [Test]
    public void BrokenTextThrows()
    {
        var serializer = new JsonSaveSerializer();
        Assert.Throws<FormatException>(() => serializer.Deserialize(""));
        Assert.That(() => serializer.Deserialize("{ nope"), Throws.Exception);
    }
}
