using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Decomposition of trash by grown corals, the harvest stash and the seeds they form at the coral
// (CoralDecomposition + CoralEcologyService).
public class CoralEcologyTests
{
    private CoralSeedlingService _seedlings;
    private TrashCollectionService _trash;
    private CoralEcologyService _ecology;
    private readonly List<DecomposeOrder> _orders = new List<DecomposeOrder>();
    private int _nextKey = 1000;

    private static CoralEcologyEntry Bubble => CoralEcologySettings.CreateDefault().Find(CoralType.BubbleCoral);

    [SetUp]
    public void SetUp()
    {
        _seedlings = new CoralSeedlingService(null);
        _trash = new TrashCollectionService();
        _ecology = new CoralEcologyService(CoralEcologySettings.CreateDefault(), _seedlings, _trash);
        _orders.Clear();
    }

    private static PlantedCoral Coral(int id, CoralType type, Vector3 position, bool grown = true) =>
        new PlantedCoral(id, type, position) { IsGrown = grown };

    private void Tick(float seconds, IReadOnlyList<PlantedCoral> corals, IReadOnlyList<EcologyTrash> trash)
    {
        _orders.Clear();
        _ecology.Tick(seconds, corals, trash, _orders);
    }

    // Reserves one piece of trashId right next to the coral and lets it dissolve.
    private int Decompose(PlantedCoral coral, string trashId)
    {
        int key = _nextKey++;
        coral.EcologyStarted = true;
        coral.NextCheckIn = 0f;
        Tick(0.01f, new[] { coral }, new[] { new EcologyTrash(key, trashId, coral.Position + Vector3.right) });
        if (_orders.Count == 0) return -1;
        Assert.AreEqual(key, _orders[0].TrashKey);
        _ecology.CompleteDecompose(coral, key);
        return key;
    }

    // ── Targets ───────────────────────────────────────────────────────────────

    [Test]
    public void FindTarget_TakesOnlyTheCoralsSort()
    {
        var trash = new[] { new EcologyTrash(1, "becher", new Vector3(2f, 0f, 0f)), new EcologyTrash(2, "Strohhalm", new Vector3(5f, 0f, 0f)) };

        Assert.AreEqual(1, CoralDecomposition.FindTarget(Vector3.zero, Bubble, trash, null), "bubble coral eats straws, case-insensitive");
    }

    [Test]
    public void FindTarget_IgnoresPiecesOutsideTheHorizontalRadius()
    {
        float radius = Bubble.radius;
        var trash = new[]
        {
            new EcologyTrash(1, "strohhalm", new Vector3(radius + 0.5f, 0f, 0f)),
            new EcologyTrash(2, "strohhalm", new Vector3(0f, 30f, radius - 0.5f)),
        };

        Assert.AreEqual(1, CoralDecomposition.FindTarget(Vector3.zero, Bubble, trash, null), "height does not count");
        Assert.AreEqual(-1, CoralDecomposition.FindTarget(Vector3.zero, Bubble, new[] { trash[0] }, null));
    }

    [Test]
    public void FindTarget_TakesTheNearestFirst()
    {
        var trash = new[]
        {
            new EcologyTrash(1, "strohhalm", new Vector3(9f, 0f, 0f)),
            new EcologyTrash(2, "strohhalm", new Vector3(0f, 0f, 3f)),
            new EcologyTrash(3, "strohhalm", new Vector3(-6f, 0f, 0f)),
        };

        Assert.AreEqual(1, CoralDecomposition.FindTarget(Vector3.zero, Bubble, trash, null));
    }

    [Test]
    public void FindTarget_SkipsBusyAndReservedPieces()
    {
        var trash = new[]
        {
            new EcologyTrash(1, "strohhalm", new Vector3(1f, 0f, 0f), busy: true),
            new EcologyTrash(2, "strohhalm", new Vector3(2f, 0f, 0f)),
            new EcologyTrash(3, "strohhalm", new Vector3(3f, 0f, 0f)),
        };

        Assert.AreEqual(2, CoralDecomposition.FindTarget(Vector3.zero, Bubble, trash, new HashSet<int> { 2 }),
            "a piece being collected or taken by another coral is never a target");
    }

    // ── Service ───────────────────────────────────────────────────────────────

    [Test]
    public void Tick_OnlyGrownCoralsDecompose()
    {
        var growing = Coral(1, CoralType.BubbleCoral, Vector3.zero, grown: false);
        var trash = new[] { new EcologyTrash(10, "Strohhalm", Vector3.one) };

        Tick(100f, new[] { growing }, trash);
        Assert.IsEmpty(_orders);

        growing.IsGrown = true;
        Tick(100f, new[] { growing }, trash);
        Assert.AreEqual(1, _orders.Count);
        Assert.AreEqual(10, _orders[0].TrashKey);
        Assert.AreEqual("Strohhalm", _orders[0].TrashId);
        Assert.AreEqual(_ecology.Settings.dissolveSeconds, _orders[0].Seconds, 1e-5f);
    }

    [Test]
    public void Tick_TwoCorals_NeverTakeTheSamePiece()
    {
        var a = Coral(1, CoralType.BubbleCoral, Vector3.zero);
        var b = Coral(2, CoralType.BubbleCoral, new Vector3(1f, 0f, 0f));
        var trash = new[] { new EcologyTrash(10, "strohhalm", new Vector3(0.5f, 0f, 0f)) };

        Tick(100f, new[] { a, b }, trash);

        Assert.AreEqual(1, _orders.Count, "the only piece goes to one coral");
        Assert.AreEqual(-1, (_orders[0].Coral == a ? b : a).DecomposingTrashKey);
    }

    [Test]
    public void Tick_OnePieceAtATime_ThenWaitsSecondsPerPiece()
    {
        var coral = Coral(1, CoralType.BubbleCoral, Vector3.zero);
        var trash = new List<EcologyTrash> { new EcologyTrash(10, "strohhalm", Vector3.one), new EcologyTrash(11, "strohhalm", Vector3.one * 2f) };

        Tick(100f, new[] { coral }, trash);
        Assert.AreEqual(1, _orders.Count);
        Tick(100f, new[] { coral }, trash);
        Assert.IsEmpty(_orders, "still dissolving the first piece");

        _ecology.CompleteDecompose(coral, 10);
        trash.RemoveAt(0);
        Tick(Bubble.secondsPerPiece - 1f, new[] { coral }, trash);
        Assert.IsEmpty(_orders, "secondsPerPiece between two pieces");
        Tick(1.5f, new[] { coral }, trash);
        Assert.AreEqual(1, _orders.Count);
        Assert.AreEqual(11, _orders[0].TrashKey);
    }

    [Test]
    public void Cancel_FreesThePieceForAnotherCoral()
    {
        var a = Coral(1, CoralType.BubbleCoral, Vector3.zero);
        var b = Coral(2, CoralType.BubbleCoral, Vector3.zero);
        var trash = new[] { new EcologyTrash(10, "strohhalm", Vector3.one) };
        Tick(100f, new[] { a }, trash);

        _ecology.CancelDecompose(a, 10);
        Tick(100f, new[] { b }, trash);

        Assert.AreEqual(1, _orders.Count);
        Assert.AreEqual(b, _orders[0].Coral);
        Assert.AreEqual(0, a.DecomposedPieces, "an interrupted piece does not count");
        Assert.AreEqual(0, a.StashCount);
    }

    [Test]
    public void DecomposedPiece_LandsInTheStashOfTheRightCoral_WithItsTrashId()
    {
        var bubble = Coral(1, CoralType.BubbleCoral, Vector3.zero);
        var wild = Coral(2, CoralType.RandomCoral, new Vector3(3f, 0f, 0f));
        var trash = new[]
        {
            new EcologyTrash(10, "Strohhalm", new Vector3(1f, 0f, 0f)),
            new EcologyTrash(11, "becher", new Vector3(2f, 0f, 0f)),
        };
        var changed = new List<PlantedCoral>();
        _ecology.OnHarvestableChanged += changed.Add;

        Tick(100f, new[] { bubble, wild }, trash);
        Assert.AreEqual(2, _orders.Count);
        _ecology.CompleteDecompose(wild, 11);
        _ecology.CompleteDecompose(bubble, 10);

        Assert.AreEqual(1, bubble.StashCount);
        Assert.AreEqual(1, bubble.Stash["strohhalm"], "keys are normalized");
        Assert.IsFalse(bubble.Stash.ContainsKey("becher"));
        Assert.AreEqual(1, wild.Stash["becher"]);
        Assert.IsTrue(bubble.HasHarvest);
        CollectionAssert.AreEqual(new[] { wild, bubble }, changed);
        Assert.AreEqual(0, _trash.TotalHeld, "nothing is paid out before the harvest");
    }

    [Test]
    public void CompleteDecompose_OnlyTheReservedPieceCounts()
    {
        var coral = Coral(1, CoralType.BubbleCoral, Vector3.zero);

        _ecology.CompleteDecompose(coral, 999);

        Assert.AreEqual(0, coral.StashCount);
        Assert.AreEqual(0, coral.DecomposedPieces);
    }

    [Test]
    public void FullStash_TakesNoNewPiece_AndARunningOneDoesNotOverflow()
    {
        var coral = Coral(1, CoralType.BubbleCoral, Vector3.zero);
        int capacity = _ecology.StashCapacity(CoralType.BubbleCoral);
        Assert.AreEqual(6, capacity);
        for (int i = 0; i < capacity - 1; i++) Assert.GreaterOrEqual(Decompose(coral, "strohhalm"), 0);

        // The last free place is reserved by a running piece …
        coral.NextCheckIn = 0f;
        Tick(0.01f, new[] { coral }, new[] { new EcologyTrash(50, "strohhalm", Vector3.one) });
        Assert.AreEqual(1, _orders.Count);
        // … and taken in the meantime (e.g. a smaller capacity after tuning): the piece must not overflow.
        coral.AddToStash("strohhalm");
        _ecology.CompleteDecompose(coral, 50);
        Assert.AreEqual(capacity, coral.StashCount);

        Assert.AreEqual(-1, Decompose(coral, "strohhalm"), "full: no new reservation");
        Tick(100f, new[] { coral }, new[] { new EcologyTrash(51, "strohhalm", Vector3.one) });
        Assert.IsEmpty(_orders);
        Assert.IsTrue(coral.IsStashFull(capacity));
    }

    [Test]
    public void Progress_BecomesASeedAtTheCoral_AndPausesAtTheMaximum()
    {
        CoralEcologyEntry entry = Bubble;
        var coral = Coral(1, CoralType.BubbleCoral, Vector3.zero);
        for (int i = 0; i < entry.piecesPerSeed; i++) Decompose(coral, "strohhalm");

        Assert.AreEqual(1, coral.SeedCount, "the seed stays at the coral");
        Assert.AreEqual(0, coral.DecomposedPieces);

        for (int seed = 1; seed < entry.maxSeeds; seed++)
            for (int i = 0; i < entry.piecesPerSeed; i++) Decompose(coral, "strohhalm");
        Assert.AreEqual(entry.maxSeeds, coral.SeedCount);

        int room = _ecology.StashCapacity(coral.Type) - coral.StashCount;
        for (int i = 0; i < room; i++) Decompose(coral, "strohhalm");
        Assert.AreEqual(entry.maxSeeds, coral.SeedCount, "no seed beyond the maximum");
        Assert.Less(coral.DecomposedPieces, entry.piecesPerSeed, "progress pauses below the next seed");
        Assert.IsFalse(CoralDecomposition.IsSeedDue(coral, entry));
    }

    [Test]
    public void Tick_TurnsProgressSavedAtTheOldCapIntoASeed_OnceThereIsRoom()
    {
        CoralEcologyEntry entry = Bubble;
        var coral = Coral(1, CoralType.BubbleCoral, Vector3.zero);
        coral.DecomposedPieces = entry.piecesPerSeed;
        coral.SeedCount = 0;
        var changed = new List<PlantedCoral>();
        _ecology.OnHarvestableChanged += changed.Add;

        Tick(0.1f, new[] { coral }, new EcologyTrash[0]);

        Assert.AreEqual(1, coral.SeedCount);
        Assert.AreEqual(0, coral.DecomposedPieces);
        CollectionAssert.AreEqual(new[] { coral }, changed);
    }

    // ── Harvest ───────────────────────────────────────────────────────────────

    [Test]
    public void Harvest_PaysStockAndSeedlings_NotTheStatistic_AndEmptiesTheCoral()
    {
        var coral = Coral(1, CoralType.BubbleCoral, Vector3.zero);
        for (int i = 0; i < 3; i++) Decompose(coral, "Strohhalm");
        Assert.AreEqual(1, coral.SeedCount);
        int countEvents = 0;
        _trash.OnTrashCountChanged += (_, __) => countEvents++;
        CoralHarvest reported = null;
        _ecology.OnHarvested += h => reported = h;

        CoralHarvest harvest = _ecology.Harvest(coral);

        Assert.AreEqual(3, _trash.GetHeld("strohhalm"), "stock for crafting");
        Assert.AreEqual(0, _trash.GetCount("strohhalm"), "lifetime statistic stays 'collected by the player'");
        Assert.AreEqual(0, _trash.TotalCount);
        Assert.AreEqual(0, countEvents);
        Assert.AreEqual(1, _seedlings.GetCount(CoralType.BubbleCoral));
        Assert.AreEqual(0, coral.StashCount);
        Assert.AreEqual(0, coral.SeedCount);
        Assert.IsFalse(coral.HasHarvest);
        Assert.AreSame(harvest, reported);
        Assert.AreEqual(3, harvest.TrashTotal);
        Assert.AreEqual(1, harvest.Seeds);
        Assert.AreEqual(CoralType.BubbleCoral, harvest.Type);
    }

    [Test]
    public void Harvest_NothingThere_IsANoOp()
    {
        var coral = Coral(1, CoralType.TreeCoral, Vector3.zero);
        int events = 0;
        _ecology.OnHarvested += _ => events++;
        _ecology.OnHarvestableChanged += _ => events++;

        CoralHarvest harvest = _ecology.Harvest(coral);

        Assert.IsTrue(harvest.IsEmpty);
        Assert.AreEqual(0, events);
        Assert.AreEqual(0, _trash.TotalHeld);
        Assert.AreEqual(0, _seedlings.TotalCount);
        Assert.IsTrue(_ecology.Harvest(null).IsEmpty);
    }

    [Test]
    public void Harvest_FullStash_LetsTheCoralDecomposeAgain()
    {
        var coral = Coral(1, CoralType.RedCoral, Vector3.zero);
        int capacity = _ecology.StashCapacity(CoralType.RedCoral);
        Assert.AreEqual(4, capacity);
        for (int i = 0; i < capacity; i++) Decompose(coral, "fass");
        Assert.AreEqual(-1, Decompose(coral, "fass"));

        _ecology.Harvest(coral);

        Assert.AreEqual(capacity, _trash.GetHeld("fass"));
        Assert.GreaterOrEqual(Decompose(coral, "fass"), 0, "room again");
        Assert.AreEqual(1, coral.StashCount);
    }

    [Test]
    public void HarvestText_ListsTrashAndSeedlings()
    {
        var harvest = new CoralHarvest(null, CoralType.BubbleCoral,
            new[] { new HarvestedTrash("strohhalm", 2), new HarvestedTrash("becher", 1) }, 1);

        string text = CoralHarvestText.Describe(harvest, id => id == "strohhalm" ? "Strohhalm" : null, "Blasenkoralle");

        Assert.AreEqual("Geerntet: 2× Strohhalm, 1× becher, 1× Blasenkoralle-Setzling", text);
        Assert.AreEqual("Geerntet: 1× Rote Koralle-Setzling",
            CoralHarvestText.Describe(new CoralHarvest(null, CoralType.RedCoral, null, 1), null, "Rote Koralle"));
        Assert.AreEqual(string.Empty, CoralHarvestText.Describe(CoralHarvest.Empty, null, "x"));
    }

    [Test]
    public void StashCapacity_DefaultsPerType_AndOldAssetsFallBack()
    {
        CoralEcologySettings settings = CoralEcologySettings.CreateDefault();
        Assert.AreEqual(4, settings.StashCapacity(CoralType.RedCoral));
        Assert.AreEqual(6, settings.StashCapacity(CoralType.BubbleCoral));

        settings.Find(CoralType.RedCoral).stashCapacity = 0;
        Assert.AreEqual(4, settings.StashCapacity(CoralType.RedCoral), "field missing in an older asset");
        settings.Find(CoralType.TreeCoral).stashCapacity = 9;
        Assert.AreEqual(9, settings.StashCapacity(CoralType.TreeCoral), "tuning wins");
    }

    // ── Harvest glow ──────────────────────────────────────────────────────────

    [Test]
    public void GlowLevel_FromStashAndSeeds()
    {
        var settings = new CoralHarvestGlowSettings();

        Assert.AreEqual(0f, CoralHarvestGlow.Level(0, 6, 0, settings), "nothing to harvest: off");
        float one = CoralHarvestGlow.Level(1, 6, 0, settings);
        float three = CoralHarvestGlow.Level(3, 6, 0, settings);
        Assert.Greater(one, settings.baseLevel - 1e-4f);
        Assert.Greater(three, one, "grows with the stash");
        Assert.AreEqual(1f, CoralHarvestGlow.Level(6, 6, 0, settings), "full stash = strongest");
        Assert.GreaterOrEqual(CoralHarvestGlow.Level(0, 6, 1, settings), settings.seedLevel, "a seed alone is clearly visible");
        Assert.GreaterOrEqual(CoralHarvestGlow.Level(1, 6, 1, settings), settings.seedLevel);
        Assert.AreEqual(0f, CoralHarvestGlow.Level(null, 6, settings));
    }

    [Test]
    public void GlowLod_UsesTheTrashLocatorHysteresis()
    {
        var settings = new CoralHarvestGlowSettings { nearDistance = 6f, farDistance = 50f, distanceHysteresis = 2f };

        Assert.AreEqual(TrashLocatorLod.Near, CoralHarvestGlow.Lod(3f, TrashLocatorLod.Off, settings));
        Assert.AreEqual(TrashLocatorLod.Mid, CoralHarvestGlow.Lod(20f, TrashLocatorLod.Off, settings));
        Assert.AreEqual(TrashLocatorLod.Off, CoralHarvestGlow.Lod(60f, TrashLocatorLod.Mid, settings));
        Assert.AreEqual(TrashLocatorLod.Mid, CoralHarvestGlow.Lod(51f, TrashLocatorLod.Mid, settings), "stays inside the hysteresis");
        Assert.AreEqual(TrashLocatorLod.Off, CoralHarvestGlow.Lod(49f, TrashLocatorLod.Off, settings), "comes back only clearly inside");
        Assert.AreEqual(TrashLocatorLod.Near, CoralHarvestGlow.Lod(7f, TrashLocatorLod.Near, settings));
    }

    [Test]
    public void GlowEmissionSizeAndTint()
    {
        var settings = new CoralHarvestGlowSettings();

        Assert.AreEqual(0f, CoralHarvestGlow.Emission(TrashLocatorLod.Off, 1f, settings));
        Assert.AreEqual(0f, CoralHarvestGlow.Emission(TrashLocatorLod.Mid, 0f, settings));
        Assert.Less(CoralHarvestGlow.Emission(TrashLocatorLod.Near, 1f, settings), CoralHarvestGlow.Emission(TrashLocatorLod.Mid, 1f, settings),
            "subtle up close");
        Assert.Greater(CoralHarvestGlow.Emission(TrashLocatorLod.Mid, 1f, settings), CoralHarvestGlow.Emission(TrashLocatorLod.Mid, 0.4f, settings));
        Assert.Greater(CoralHarvestGlow.SizeScale(1f, settings), CoralHarvestGlow.SizeScale(0.4f, settings), "bigger when full");
        Assert.AreEqual(settings.minSizeScale, CoralHarvestGlow.SizeScale(0f, settings), 1e-5f);

        Color pink = new Color(1f, 0.55f, 0.75f);
        Color tint = CoralHarvestGlow.Tint(pink, settings);
        Assert.AreEqual(Color.Lerp(pink, settings.warmTint, settings.warmth).r, tint.r, 1e-5f);
        Assert.Greater(tint.r, tint.b, "warm, never the turquoise of the trash locator");
        Assert.AreEqual(1f, tint.a);
    }

    [Test]
    public void DecomposedTrash_DoesNotCountForThePlayer()
    {
        Assert.IsTrue(TrashRemovalRules.CountsForPlayer(TrashRemoval.Collected));
        Assert.IsFalse(TrashRemovalRules.CountsForPlayer(TrashRemoval.Decomposed),
            "no stock, statistic or quest progress for trash a coral ate");
    }

    [Test]
    public void DefaultSorts_MatchThePrompt()
    {
        CoralEcologySettings settings = CoralEcologySettings.CreateDefault();
        Assert.IsTrue(settings.Find(CoralType.BubbleCoral).Decomposes("strohhalm"));
        Assert.IsTrue(settings.Find(CoralType.RandomCoral).Decomposes("becher"));
        Assert.IsTrue(settings.Find(CoralType.TreeCoral).Decomposes("random"));
        Assert.IsTrue(settings.Find(CoralType.StaghornCoral).Decomposes("absperrung"));
        Assert.IsTrue(settings.Find(CoralType.StaghornCoral).Decomposes("pylon"));
        Assert.IsTrue(settings.Find(CoralType.RedCoral).Decomposes("fass"));
    }

    // ── Current catch ─────────────────────────────────────────────────────────

    [Test]
    public void CatchShare_GrowsWithGrownCorals_UpToTheMaximum()
    {
        CoralEcologySettings settings = CoralEcologySettings.CreateDefault();
        Assert.AreEqual(0f, CoralDecomposition.CatchShare(0, settings));
        Assert.AreEqual(settings.catchSharePerCoral * 2f, CoralDecomposition.CatchShare(2, settings), 1e-5f);
        Assert.AreEqual(settings.maxCatchShare, CoralDecomposition.CatchShare(1000, settings), 1e-5f);
    }

    [Test]
    public void PickCatchCoral_OnlyGrownCorals()
    {
        CoralEcologySettings settings = CoralEcologySettings.CreateDefault();
        var corals = new[]
        {
            Coral(1, CoralType.BubbleCoral, Vector3.zero, grown: false),
            Coral(2, CoralType.TreeCoral, Vector3.zero),
            Coral(3, CoralType.RedCoral, Vector3.zero),
        };

        Assert.AreEqual(1, CoralDecomposition.PickCatchCoral(corals, settings, 0f));
        Assert.AreEqual(2, CoralDecomposition.PickCatchCoral(corals, settings, 0.99f));
        Assert.AreEqual(-1, CoralDecomposition.PickCatchCoral(new[] { corals[0] }, settings, 0.5f));
        Assert.AreEqual(2, CoralDecomposition.CountGrown(corals));
    }
}

// Start trash, wellness balance and the save side of corals and decor.
public class CoralEconomyTests
{
    [Test]
    public void StartTrash_FreshSlotGetsTheStartCount_LoadedSlotTheSavedCount()
    {
        Assert.AreEqual(25, StartTrash.CountFor(false, 7, 25, 80), "fresh slot or dev slot");
        Assert.AreEqual(7, StartTrash.CountFor(true, 7, 25, 80));
        Assert.AreEqual(80, StartTrash.CountFor(true, 300, 25, 80), "capped");
        Assert.AreEqual(25, StartTrash.CountFor(true, -1, 25, 80), "unknown (older file)");
        Assert.AreEqual(0, StartTrash.CountFor(true, 0, 25, 80), "a clean reef stays clean");
    }

    [Test]
    public void WellnessBalance_StoryThresholdsNeedTheDocumentedCorals()
    {
        float coral = WellnessBalance.DefaultCoralValue, trash = WellnessBalance.DefaultTrashValue;
        Assert.AreEqual(0.5f, WellnessBalance.Compute(0, 25, coral, trash), 1e-5f, "25 start trash");
        Assert.AreEqual(14, WellnessBalance.CoralsNeeded(ReefStateThresholds.Recovering, 10, coral, trash));
        Assert.AreEqual(20, WellnessBalance.CoralsNeeded(1.4f, 10, coral, trash));
        Assert.AreEqual(27, WellnessBalance.CoralsNeeded(ReefStateThresholds.Restored, 10, coral, trash));
        Assert.AreEqual(0, WellnessBalance.CoralsNeeded(1f, 0, coral, trash));
        Assert.AreEqual(2f, WellnessBalance.Compute(500, 0, coral, trash), "clamped");
    }

    [Test]
    public void NewGame_StartsWithoutSeedlings()
    {
        var seedlings = new CoralSeedlingService(CoralSeedlingConfig.StartStockOrDefault(null));
        Assert.AreEqual(0, seedlings.TotalCount);
    }

    [Test]
    public void PlantedCoral_RoundTripsSeedProgressSeedsAndStash()
    {
        var coral = new PlantedCoral(1, CoralType.TreeCoral, new Vector3(3f, 1f, 4f)) { DecomposedPieces = 2, SeedCount = 1 };
        coral.AddToStash("random", 2);
        coral.AddToStash("Becher");

        CoralSaveData saved = coral.ToSave(2, Quaternion.identity);
        var restored = new PlantedCoral(9, saved.type, saved.position);
        restored.ApplySave(saved);

        Assert.AreEqual(2, saved.prefabIndex);
        Assert.AreEqual(CoralType.TreeCoral, restored.Type);
        Assert.AreEqual(2, restored.DecomposedPieces);
        Assert.AreEqual(1, restored.SeedCount);
        Assert.AreEqual(3, restored.StashCount);
        Assert.AreEqual(2, restored.Stash["random"]);
        Assert.AreEqual(1, restored.Stash["becher"]);
        Assert.IsEmpty(saved.seeds, "no capsule positions any more");
    }

    [Test]
    public void Loading_PaysNothingOut_AndAHarvestPaysExactlyOnce()
    {
        var seedlings = new CoralSeedlingService(null);
        var trash = new TrashCollectionService();
        var ecology = new CoralEcologyService(CoralEcologySettings.CreateDefault(), seedlings, trash);
        var coral = new PlantedCoral(1, CoralType.BubbleCoral, Vector3.zero) { IsGrown = true, SeedCount = 2 };
        coral.AddToStash("strohhalm", 3);
        CoralSaveData beforeHarvest = coral.ToSave(0, Quaternion.identity);

        var loaded = new PlantedCoral(5, CoralType.BubbleCoral, Vector3.zero) { IsGrown = true };
        loaded.ApplySave(beforeHarvest);
        loaded.ApplySave(beforeHarvest);
        Assert.AreEqual(0, trash.TotalHeld, "restoring a coral never pays out");
        Assert.AreEqual(0, seedlings.TotalCount);
        Assert.AreEqual(3, loaded.StashCount, "applying twice does not double the stash");
        Assert.AreEqual(2, loaded.SeedCount);

        ecology.Harvest(loaded);
        Assert.AreEqual(3, trash.GetHeld("strohhalm"));
        Assert.AreEqual(2, seedlings.GetCount(CoralType.BubbleCoral));
        Assert.IsTrue(ecology.Harvest(loaded).IsEmpty, "a second click pays nothing");

        var reloaded = new PlantedCoral(6, CoralType.BubbleCoral, Vector3.zero) { IsGrown = true };
        reloaded.ApplySave(loaded.ToSave(0, Quaternion.identity));
        Assert.IsFalse(reloaded.HasHarvest, "a save after the harvest holds nothing to harvest again");
    }

    [Test]
    public void Decor_RoundTripsStockCraftedAndPlacements()
    {
        var source = new DecorCoralService();
        source.Add("Seefaecher", 3);
        source.Add("gehirnkoralle", 1);
        DecorPlacement placed = source.TryPlace("seefaecher", new Vector3(1f, 2f, 3f), Quaternion.identity, 1.5f);
        Assert.IsNotNull(placed);

        var data = new SaveGameData();
        source.Capture(data);
        var target = new DecorCoralService();
        int restoredEvents = 0;
        target.OnPlacementsRestored += () => restoredEvents++;
        target.Restore(data);

        Assert.AreEqual(2, target.GetCount("seefaecher"));
        Assert.AreEqual(3, target.GetCrafted("seefaecher"), "crafted is lifetime, placing does not lower it");
        Assert.AreEqual(1, target.GetCount("gehirnkoralle"));
        Assert.AreEqual(3, target.TotalCount);
        Assert.AreEqual(1, target.Placements.Count);
        Assert.AreEqual("seefaecher", target.Placements[0].Id);
        Assert.AreEqual(new Vector3(1f, 2f, 3f), target.Placements[0].Position);
        Assert.AreEqual(1.5f, target.Placements[0].Scale, 1e-5f);
        Assert.AreEqual(1, restoredEvents);
    }

    [Test]
    public void Decor_PlaceSpendsOne_TakeBackReturnsIt()
    {
        var decor = new DecorCoralService();
        Assert.IsNull(decor.TryPlace("pilzkoralle", Vector3.zero, Quaternion.identity, 1f), "nothing in stock");

        decor.Add("pilzkoralle", 1);
        DecorPlacement placement = decor.TryPlace("pilzkoralle", Vector3.zero, Quaternion.identity, 1f);
        Assert.AreEqual(0, decor.GetCount("pilzkoralle"));
        Assert.AreSame(placement, decor.Find(placement.Handle));

        Assert.IsTrue(decor.TakeBack(placement));
        Assert.AreEqual(1, decor.GetCount("pilzkoralle"));
        Assert.AreEqual(1, decor.GetCrafted("pilzkoralle"), "taking back is not crafting");
        Assert.IsEmpty(decor.Placements);
        Assert.IsFalse(decor.TakeBack(placement));
    }

    [Test]
    public void DecorPlacementMath_ClampsSizeAndTilt()
    {
        Assert.AreEqual(0.5f, DecorPlacementMath.ClampScale(0.1f, 0.5f, 2f), 1e-5f);
        Assert.AreEqual(2f, DecorPlacementMath.ClampScale(9f, 0.5f, 2f), 1e-5f);
        Assert.AreEqual(2f, DecorPlacementMath.StepScale(1.9f, 1f, 10f, 0.5f, 2f), 1e-5f);
        Assert.AreEqual(1f * DecorPlacementMath.ScaleFactorPerSecond, DecorPlacementMath.StepScale(1f, 1f, 1f, 0.5f, 2f), 1e-4f);
        Assert.AreEqual(DecorPlacementMath.MaxTilt, DecorPlacementMath.ClampTilt(90f), 1e-5f);
        Assert.AreEqual(10f, DecorPlacementMath.WrapYaw(370f), 1e-4f);
    }

    [Test]
    public void Migration_FromVersion1_AddsEcologyAndDecorFields()
    {
        var old = new SaveGameData { version = 1, lyingTrash = 12, decorStock = null, decorCrafted = null, decorPlaced = null };
        old.corals.Add(new CoralSaveData { prefabIndex = 0, type = CoralType.BubbleCoral, decomposed = 5, seeds = null, stash = null });

        Assert.AreEqual(SaveGameMigrations.Result.Migrated, SaveGameMigrations.Migrate(old));

        Assert.AreEqual(SaveGameData.CurrentVersion, old.version);
        Assert.AreEqual(-1, old.lyingTrash, "unknown amount → start trash");
        Assert.AreEqual(0, old.corals[0].decomposed);
        Assert.AreEqual(0, old.corals[0].seedCount);
        Assert.IsNotNull(old.corals[0].seeds);
        Assert.IsNotNull(old.corals[0].stash);
        Assert.IsNotNull(old.decorStock);
        Assert.IsNotNull(old.decorCrafted);
        Assert.IsNotNull(old.decorPlaced);
    }

    [Test]
    public void Migration_FromVersion2_LyingCapsulesBecomeSeedsAtTheCoral_StashEmpty()
    {
        var old = new SaveGameData { version = 2, lyingTrash = 9 };
        old.trashHeld.Add(new CountSaveData("becher", 4));
        old.corals.Add(new CoralSaveData
        {
            prefabIndex = 1, type = CoralType.RandomCoral, decomposed = 2,
            seeds = new List<Vector3> { new Vector3(1f, 0f, 1f), new Vector3(2f, 0f, 1f) }, stash = null,
        });
        old.corals.Add(new CoralSaveData { prefabIndex = 0, type = CoralType.BubbleCoral, seeds = null });

        Assert.AreEqual(SaveGameMigrations.Result.Migrated, SaveGameMigrations.Migrate(old));

        Assert.AreEqual(3, SaveGameData.CurrentVersion);
        Assert.AreEqual(SaveGameData.CurrentVersion, old.version);
        Assert.AreEqual(2, old.corals[0].seedCount);
        Assert.AreEqual(2, old.corals[0].decomposed, "progress stays");
        Assert.IsEmpty(old.corals[0].seeds);
        Assert.IsEmpty(old.corals[0].stash);
        Assert.AreEqual(0, old.corals[1].seedCount);
        Assert.AreEqual(9, old.lyingTrash, "version 2 already counted the lying trash");

        var coral = new PlantedCoral(1, old.corals[0].type, old.corals[0].position);
        coral.ApplySave(old.corals[0]);
        Assert.AreEqual(2, coral.SeedCount);
        Assert.AreEqual(0, coral.StashCount);

        var trash = new TrashCollectionService();
        trash.Restore(old);
        Assert.AreEqual(4, trash.GetHeld("becher"), "the held stock is untouched by the migration");
        Assert.AreEqual(SaveGameMigrations.Result.UpToDate, SaveGameMigrations.Migrate(old), "migrates once");
    }
}

// A harvest is stock for crafting, never quest progress: only trash the player collects counts (TrashRemovalRules).
public class CoralHarvestQuestTests
{
    private sealed class FakeWellness : IWellnessService
    {
        public float Score { get; set; } = 1f;
        public event System.Action<float> OnScoreChanged { add { } remove { } }
        public void Recalculate(float coralCount, float trashCount) { }
    }

    private sealed class FakeUnlocks : ICoralUnlockService
    {
        public event System.Action<CoralType> OnCoralUnlocked { add { } remove { } }
        public event System.Action OnUnlocksRestored { add { } remove { } }
        public IReadOnlyCollection<CoralType> Unlocked => new[] { CoralType.BubbleCoral };
        public bool IsUnlocked(CoralType coralType) => true;
        public void Unlock(CoralType coralType) { }
        public void RestoreUnlocked(IEnumerable<CoralType> unlocked) { }
    }

    private QuestDefinition _quest;

    [TearDown]
    public void TearDown()
    {
        if (_quest != null) Object.DestroyImmediate(_quest);
    }

    [Test]
    public void Harvest_DoesNotAdvanceATrashTypeQuest()
    {
        var quests = new QuestService(new FakeUnlocks(), new FakeWellness());
        _quest = ScriptableObject.CreateInstance<QuestDefinition>();
        _quest.questId = "harvest_test";
        _quest.questType = QuestType.TrashTypeCollect;
        _quest.targetAmount = 2;
        _quest.trashTag = "strohhalm";
        quests.RegisterAvailable(_quest, "crab");
        Assert.IsTrue(quests.StartQuest(_quest));

        var trash = new TrashCollectionService();
        var ecology = new CoralEcologyService(CoralEcologySettings.CreateDefault(), new CoralSeedlingService(null), trash);
        var coral = new PlantedCoral(1, CoralType.BubbleCoral, Vector3.zero) { IsGrown = true };
        coral.AddToStash("strohhalm", 3);
        ecology.Harvest(coral);

        Assert.AreEqual(3, trash.GetHeld("strohhalm"));
        Assert.AreEqual(0, quests.GetProgress(_quest), "harvested pieces are no collected pieces");
        Assert.IsTrue(quests.IsActive(_quest));
    }
}
