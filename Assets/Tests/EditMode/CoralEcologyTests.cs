using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Decomposition of trash by grown corals and the seeds they form (CoralDecomposition + CoralEcologyService).
public class CoralEcologyTests
{
    private CoralSeedlingService _seedlings;
    private CoralEcologyService _ecology;
    private readonly List<DecomposeOrder> _orders = new List<DecomposeOrder>();
    private readonly List<PlantedCoral> _seedsDue = new List<PlantedCoral>();

    private static CoralEcologyEntry Bubble => CoralEcologySettings.CreateDefault().Find(CoralType.BubbleCoral);

    [SetUp]
    public void SetUp()
    {
        _seedlings = new CoralSeedlingService(null);
        _ecology = new CoralEcologyService(CoralEcologySettings.CreateDefault(), _seedlings);
        _orders.Clear();
        _seedsDue.Clear();
    }

    private static PlantedCoral Coral(int id, CoralType type, Vector3 position, bool grown = true) =>
        new PlantedCoral(id, type, position) { IsGrown = grown };

    private void Tick(float seconds, IReadOnlyList<PlantedCoral> corals, IReadOnlyList<EcologyTrash> trash)
    {
        _orders.Clear();
        _seedsDue.Clear();
        _ecology.Tick(seconds, corals, trash, _orders, _seedsDue);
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
        var trash = new[] { new EcologyTrash(10, "strohhalm", Vector3.one) };

        Tick(100f, new[] { growing }, trash);
        Assert.IsEmpty(_orders);

        growing.IsGrown = true;
        Tick(100f, new[] { growing }, trash);
        Assert.AreEqual(1, _orders.Count);
        Assert.AreEqual(10, _orders[0].TrashKey);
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
    }

    [Test]
    public void Progress_BecomesASeed_AndPausesAtTheMaximum()
    {
        CoralEcologyEntry entry = Bubble;
        var coral = Coral(1, CoralType.BubbleCoral, Vector3.zero);
        for (int i = 0; i < entry.piecesPerSeed; i++) _ecology.CompleteDecompose(coral, 100 + i);

        Tick(0.1f, new[] { coral }, new EcologyTrash[0]);
        Assert.AreEqual(1, _seedsDue.Count);
        Assert.IsTrue(_ecology.AddSeed(coral, new Vector3(1f, 0f, 1f)));
        Assert.AreEqual(0, coral.DecomposedPieces);
        Assert.AreEqual(1, coral.Seeds.Count);

        for (int seed = 1; seed < entry.maxSeeds; seed++)
        {
            for (int i = 0; i < entry.piecesPerSeed; i++) _ecology.CompleteDecompose(coral, 200 + i);
            Assert.IsTrue(_ecology.AddSeed(coral, new Vector3(seed + 1f, 0f, 1f)));
        }
        Assert.AreEqual(entry.maxSeeds, coral.Seeds.Count);

        for (int i = 0; i < entry.piecesPerSeed + 3; i++) _ecology.CompleteDecompose(coral, 300 + i);
        Assert.AreEqual(entry.piecesPerSeed, coral.DecomposedPieces, "progress is capped while the maximum lies there");
        Assert.IsFalse(CoralDecomposition.IsSeedDue(coral, entry));
        Assert.IsFalse(_ecology.AddSeed(coral, Vector3.zero));
        Tick(0.1f, new[] { coral }, new EcologyTrash[0]);
        Assert.IsEmpty(_seedsDue);
    }

    [Test]
    public void CollectSeed_GivesOneSeedlingOfTheCoralsType()
    {
        var coral = Coral(1, CoralType.StaghornCoral, Vector3.zero);
        coral.Seeds.Add(new Vector3(2f, 0f, 0f));
        coral.Seeds.Add(new Vector3(-2f, 0f, 0f));
        PlantedCoral collectedFrom = null;
        _ecology.OnSeedCollected += (c, p) => collectedFrom = c;

        Assert.IsTrue(_ecology.CollectSeed(coral, new Vector3(-2.1f, 0f, 0f)));

        Assert.AreEqual(1, _seedlings.GetCount(CoralType.StaghornCoral));
        Assert.AreEqual(0, _seedlings.GetCount(CoralType.BubbleCoral));
        Assert.AreEqual(1, coral.Seeds.Count);
        Assert.AreEqual(new Vector3(2f, 0f, 0f), coral.Seeds[0]);
        Assert.AreSame(coral, collectedFrom);
        Assert.IsFalse(_ecology.CollectSeed(coral, new Vector3(10f, 0f, 0f)), "no seed there");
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
    public void PlantedCoral_RoundTripsSeedProgressAndCapsules()
    {
        var coral = new PlantedCoral(1, CoralType.TreeCoral, new Vector3(3f, 1f, 4f)) { DecomposedPieces = 2 };
        coral.Seeds.Add(new Vector3(4f, 1f, 4f));
        coral.Seeds.Add(new Vector3(2f, 1f, 5f));

        CoralSaveData saved = coral.ToSave(2, Quaternion.identity);
        var restored = new PlantedCoral(9, saved.type, saved.position);
        restored.ApplySave(saved);

        Assert.AreEqual(2, saved.prefabIndex);
        Assert.AreEqual(CoralType.TreeCoral, restored.Type);
        Assert.AreEqual(2, restored.DecomposedPieces);
        CollectionAssert.AreEqual(coral.Seeds, restored.Seeds);
        Assert.AreNotSame(coral.Seeds, saved.seeds, "the save holds its own copy");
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
        old.corals.Add(new CoralSaveData { prefabIndex = 0, type = CoralType.BubbleCoral, decomposed = 5, seeds = null });

        Assert.AreEqual(SaveGameMigrations.Result.Migrated, SaveGameMigrations.Migrate(old));

        Assert.AreEqual(SaveGameData.CurrentVersion, old.version);
        Assert.AreEqual(-1, old.lyingTrash, "unknown amount → start trash");
        Assert.AreEqual(0, old.corals[0].decomposed);
        Assert.IsNotNull(old.corals[0].seeds);
        Assert.IsNotNull(old.decorStock);
        Assert.IsNotNull(old.decorCrafted);
        Assert.IsNotNull(old.decorPlaced);
    }
}
