using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

// Move-in/move-out timers, identity, restore, bonus and the save section of HabitatService.
public class HabitatServiceTests
{
    private DecorCoralService _decor;
    private HabitatFakeReefState _reef;
    private HabitatRuleSettings _settings;
    private HabitatService _service;

    private readonly List<(Habitat habitat, bool restored)> _inhabited = new List<(Habitat, bool)>();
    private readonly List<Habitat> _vacated = new List<Habitat>();
    private readonly List<Habitat> _moved = new List<Habitat>();
    private readonly List<HabitatSpecies> _discovered = new List<HabitatSpecies>();
    private readonly List<float> _bonusChanges = new List<float>();

    [SetUp]
    public void SetUp()
    {
        _decor = new DecorCoralService();
        _reef = new HabitatFakeReefState();
        _settings = HabitatRuleSettings.CreateDefaults();
        _service = Create(_decor, _reef);
    }

    [TearDown]
    public void TearDown() => _service.Dispose();

    private HabitatService Create(DecorCoralService decor, HabitatFakeReefState reef)
    {
        var service = new HabitatService(_settings, decor, reef, HabitatTestDecor.CategoryOf, HabitatTestDecor.DisplayName);
        service.OnHabitatInhabited += (h, restored) => _inhabited.Add((h, restored));
        service.OnHabitatVacated += h => _vacated.Add(h);
        service.OnHabitatMoved += h => _moved.Add(h);
        service.OnSpeciesDiscovered += s => _discovered.Add(s);
        service.OnWellnessBonusChanged += b => _bonusChanges.Add(b);
        return service;
    }

    private DecorPlacement Place(string id, float x, float z = 0f) => HabitatTestDecor.Place(_decor, id, x, z);

    private Habitat Inhabited(HabitatSpecies species) => _service.Habitats.SingleOrDefault(h => h.Species == species);
    private Habitat Pending(HabitatSpecies species) => _service.Pending.SingleOrDefault(h => h.Species == species);

    private (DecorPlacement brain, DecorPlacement sponge) ClownfishGarden()
    {
        DecorPlacement brain = Place("gehirnkoralle", 0f);
        DecorPlacement sponge = Place("schwamm_kurz", 3f);
        return (brain, sponge);
    }

    [Test]
    public void MoveIn_OnlyAfterTheRecipeHeldForMoveInSeconds()
    {
        ClownfishGarden();
        _service.Tick(0f);
        Assert.That(Pending(HabitatSpecies.Clownfish), Is.Not.Null);
        Assert.That(Pending(HabitatSpecies.Clownfish).MoveInRemaining, Is.EqualTo(20f));

        _service.Tick(19.5f);
        Assert.That(Inhabited(HabitatSpecies.Clownfish), Is.Null);
        Assert.That(Pending(HabitatSpecies.Clownfish).MoveInRemaining, Is.EqualTo(0.5f).Within(1e-4f));

        _service.Tick(0.5f);
        Habitat clownfish = Inhabited(HabitatSpecies.Clownfish);
        Assert.That(clownfish, Is.Not.Null);
        Assert.That(clownfish.IsInhabited, Is.True);
        Assert.That(_inhabited.Any(e => e.habitat == clownfish && !e.restored), Is.True);
        Assert.That(_service.TimesMovedIn(HabitatSpecies.Clownfish), Is.EqualTo(1));
        Assert.That(_service.IsDiscovered(HabitatSpecies.Clownfish), Is.True);
        Assert.That(_discovered.Count(s => s == HabitatSpecies.Clownfish), Is.EqualTo(1));
    }

    [Test]
    public void MoveIn_BrokenRecipe_RestartsTheTimer()
    {
        (_, DecorPlacement sponge) = ClownfishGarden();
        _service.Tick(0f);
        _service.Tick(15f);
        _decor.TakeBack(sponge);
        _service.Tick(0.1f);
        Assert.That(Pending(HabitatSpecies.Clownfish), Is.Null);

        Place("schwamm_kurz", 3f);
        _service.Tick(0f);
        Assert.That(Pending(HabitatSpecies.Clownfish).MoveInRemaining, Is.EqualTo(20f), "uninterrupted from the start again");
    }

    [Test]
    public void MoveOut_OnlyAfterFifteenSeconds()
    {
        (_, DecorPlacement sponge) = ClownfishGarden();
        _service.Tick(0f);
        _service.Tick(20f);
        Habitat clownfish = Inhabited(HabitatSpecies.Clownfish);

        _decor.TakeBack(sponge);
        _service.Tick(14f);
        Assert.That(clownfish.IsInhabited, Is.True);
        Assert.That(clownfish.IsLeaving, Is.True);
        Assert.That(_vacated, Is.Empty);

        _service.Tick(1f);
        Assert.That(_vacated, Does.Contain(clownfish));
        Assert.That(Inhabited(HabitatSpecies.Clownfish), Is.Null);
        Assert.That(clownfish.IsInhabited, Is.False);
    }

    [Test]
    public void ShortlyTakenUpAndSetDown_NoMoveOut()
    {
        (_, DecorPlacement sponge) = ClownfishGarden();
        _service.Tick(0f);
        _service.Tick(20f);
        Habitat clownfish = Inhabited(HabitatSpecies.Clownfish);

        _decor.TakeBack(sponge);
        _service.Tick(5f);
        Place("schwamm_kurz", 2f);
        _service.Tick(0.5f);
        _service.Tick(20f);

        Assert.That(_vacated, Is.Empty);
        Assert.That(Inhabited(HabitatSpecies.Clownfish), Is.SameAs(clownfish));
        Assert.That(clownfish.IsLeaving, Is.False);
        Assert.That(_service.TimesMovedIn(HabitatSpecies.Clownfish), Is.EqualTo(1));
    }

    [Test]
    public void CarriedDecor_StaysWhereItWas_NoMoveOut()
    {
        ClownfishGarden();
        _service.Tick(0f);
        _service.Tick(20f);
        // Carrying in the build mode leaves the record in place: no decor event at all until it is set down.
        _service.Tick(30f);
        Assert.That(_vacated, Is.Empty);
    }

    [Test]
    public void MovingTheAnchor_SameHabitatFollows()
    {
        (DecorPlacement brain, _) = ClownfishGarden();
        _service.Tick(0f);
        _service.Tick(20f);
        Habitat clownfish = Inhabited(HabitatSpecies.Clownfish);
        int id = clownfish.Id;
        Vector3 before = clownfish.Center;

        _decor.Move(brain, new Vector3(5f, 0f, 0f), Quaternion.identity, 1f);
        _service.Tick(0.5f);

        Assert.That(Inhabited(HabitatSpecies.Clownfish), Is.SameAs(clownfish));
        Assert.That(clownfish.Id, Is.EqualTo(id));
        Assert.That(clownfish.Center, Is.Not.EqualTo(before));
        Assert.That(clownfish.AnchorPosition.x, Is.EqualTo(5f).Within(1e-4f));
        Assert.That(_moved, Does.Contain(clownfish));
        Assert.That(_vacated, Is.Empty);
    }

    [Test]
    public void AnchorTakenBack_GardenStillHolds_ResidentsStay()
    {
        DecorPlacement a = Place("weichkoralle_1", 0f);
        Place("weichkoralle_2", 2f);
        Place("weichkoralle_3", 4f);
        _service.Tick(0f);
        _service.Tick(20f);
        Habitat school = Inhabited(HabitatSpecies.Bluegill);
        Assert.That(school.AnchorHandle, Is.EqualTo(a.Handle));

        _decor.TakeBack(a);
        _service.Tick(0.5f);
        Assert.That(Inhabited(HabitatSpecies.Bluegill), Is.SameAs(school));
        Assert.That(school.AnchorHandle, Is.Not.EqualTo(a.Handle));
        Assert.That(school.IsLeaving, Is.False);
        Assert.That(_service.Pending.Count(h => h.Species == HabitatSpecies.Bluegill), Is.Zero);
        Assert.That(_vacated, Is.Empty);
    }

    [Test]
    public void ReefStateChange_ReevaluatesWithoutDecorEvents()
    {
        Place("plattenkoralle", 0f);
        for (int i = 0; i < 4; i++) Place("weichkoralle_" + (i + 1), 2f * (i + 1));
        _service.Tick(0f);
        Assert.That(Pending(HabitatSpecies.MantaRay), Is.Null);

        _reef.Set(ReefState.Recovering);
        _service.Tick(0f);
        Assert.That(Pending(HabitatSpecies.MantaRay).MoveInRemaining, Is.EqualTo(60f));
    }

    [Test]
    public void Restore_FulfilledHabitatsAreInhabitedAtOnce()
    {
        ClownfishGarden();
        var data = new SaveGameData();
        _decor.Capture(data);
        data.habitatSpecies.Add(new HabitatSpeciesSaveData(HabitatSpecies.Clownfish, 2));

        _inhabited.Clear();
        _discovered.Clear();
        var decor = new DecorCoralService();
        HabitatService loaded = Create(decor, new HabitatFakeReefState());
        decor.Restore(data);
        loaded.Restore(data);

        Assert.That(loaded.Pending, Is.Empty);
        Assert.That(loaded.Habitats.Select(h => h.Species),
            Is.EquivalentTo(new[] { HabitatSpecies.Bluegill, HabitatSpecies.Clownfish }));
        Assert.That(_inhabited.Count, Is.EqualTo(2), "once each, though both the decor and the service restored");
        Assert.That(_inhabited.All(e => e.restored), Is.True);
        Assert.That(_discovered, Is.Empty, "no announcement for a loaded save");
        Assert.That(loaded.TimesMovedIn(HabitatSpecies.Clownfish), Is.EqualTo(2), "loading is no move-in");
        Assert.That(loaded.TimesMovedIn(HabitatSpecies.Bluegill), Is.Zero);
        Assert.That(loaded.IsDiscovered(HabitatSpecies.Bluegill), Is.True);
        Assert.That(loaded.WellnessBonus, Is.EqualTo(0.03f).Within(1e-5f));
        loaded.Dispose();
    }

    [Test]
    public void Restore_BeforeTheDecor_StillInhabitsAtOnce()
    {
        ClownfishGarden();
        var data = new SaveGameData();
        _decor.Capture(data);

        var decor = new DecorCoralService();
        HabitatService loaded = Create(decor, new HabitatFakeReefState());
        loaded.Restore(data);
        decor.Restore(data);
        Assert.That(loaded.Habitats.Count, Is.EqualTo(2));
        Assert.That(loaded.Pending, Is.Empty);
        loaded.Dispose();
    }

    [Test]
    public void Bonus_SummedOverInhabited_AndCapped()
    {
        ClownfishGarden();
        _service.Tick(0f);
        Assert.That(_service.WellnessBonus, Is.Zero, "pending habitats give nothing");
        _service.Tick(20f);
        Assert.That(_service.WellnessBonus, Is.EqualTo(0.03f).Within(1e-5f), "clownfish 0.02 + bluegill 0.01");
        Assert.That(_bonusChanges.Last(), Is.EqualTo(0.03f).Within(1e-5f));

        _settings.maxHabitatBonus = 0.025f;
        var decor = new DecorCoralService();
        HabitatTestDecor.Place(decor, "gehirnkoralle", 0f, 0f);
        HabitatTestDecor.Place(decor, "schwamm_kurz", 3f, 0f);
        HabitatService capped = Create(decor, new HabitatFakeReefState());
        capped.Tick(0f);
        capped.Tick(20f);
        Assert.That(capped.WellnessBonus, Is.EqualTo(0.025f).Within(1e-5f));
        capped.Dispose();
    }

    [Test]
    public void Bonus_DefaultsCapAtFifteenHundredths()
    {
        var decor = new DecorCoralService();
        for (int g = 0; g < 4; g++)
        {
            HabitatTestDecor.Place(decor, "gehirnkoralle", 100f * g, 0f);
            HabitatTestDecor.Place(decor, "schwamm_kurz", 100f * g + 2f, 0f);
            HabitatTestDecor.Place(decor, "pilzkoralle", 100f * g, 2f);
            HabitatTestDecor.Place(decor, "plattenkoralle", 100f * g, -2f);
        }
        var data = new SaveGameData();
        decor.Capture(data);
        var restored = new DecorCoralService();
        HabitatService service = Create(restored, new HabitatFakeReefState());
        restored.Restore(data);
        // 4 × (clownfish 0.02 + tang 0.02 + bluegill 0.01) = 0.2 → 0.15
        Assert.That(service.Habitats.Count, Is.EqualTo(12));
        Assert.That(service.WellnessBonus, Is.EqualTo(0.15f).Within(1e-5f));
        service.Dispose();
    }

    [Test]
    public void Tick_WithoutChanges_DoesNotRaiseEvents()
    {
        ClownfishGarden();
        _service.Tick(0f);
        _service.Tick(20f);
        int inhabited = _inhabited.Count, moved = _moved.Count, bonus = _bonusChanges.Count;
        for (int i = 0; i < 10; i++) _service.Tick(0.5f);
        Assert.That(_inhabited.Count, Is.EqualTo(inhabited));
        Assert.That(_moved.Count, Is.EqualTo(moved));
        Assert.That(_bonusChanges.Count, Is.EqualTo(bonus));
    }

    [Test]
    public void Progress_LinksTheExistingHabitat()
    {
        (DecorPlacement brain, _) = ClownfishGarden();
        _service.Tick(0f);
        HabitatProgress clownfish = _service.Progress(Vector3.zero).Single(p => p.Species == HabitatSpecies.Clownfish);
        Assert.That(clownfish.IsFulfilled, Is.True);
        Assert.That(clownfish.AnchorHandle, Is.EqualTo(brain.Handle));
        Assert.That(clownfish.Existing, Is.SameAs(Pending(HabitatSpecies.Clownfish)));
    }

    // ── Save ────────────────────────────────────────────────────────────────

    [Test]
    public void Save_RoundTripsDiscoveredSpeciesAndMoveIns_NotTheHabitats()
    {
        ClownfishGarden();
        _service.Tick(0f);
        _service.Tick(20f);
        var data = new SaveGameData();
        _service.Capture(data);
        Assert.That(data.habitatSpecies.Select(e => e.species),
            Is.EquivalentTo(new[] { HabitatSpecies.Clownfish, HabitatSpecies.Bluegill }));

        HabitatService target = Create(new DecorCoralService(), new HabitatFakeReefState());
        target.Restore(data);
        Assert.That(target.IsDiscovered(HabitatSpecies.Clownfish), Is.True);
        Assert.That(target.TimesMovedIn(HabitatSpecies.Clownfish), Is.EqualTo(1));
        Assert.That(target.IsDiscovered(HabitatSpecies.Hammerhead), Is.False);
        Assert.That(target.Habitats, Is.Empty, "no decor in that service — habitats are derived, not stored");
        target.Dispose();
    }

    [Test]
    public void Migration_FromVersion3_AddsEmptyHabitatData()
    {
        var old = new SaveGameData { version = 3, habitatSpecies = null };
        old.decorPlaced.Add(new DecorSaveData { id = "gehirnkoralle", position = Vector3.zero, scale = 1f });

        Assert.That(SaveGameMigrations.Migrate(old), Is.EqualTo(SaveGameMigrations.Result.Migrated));
        Assert.That(old.version, Is.EqualTo(4));
        Assert.That(old.habitatSpecies, Is.Not.Null.And.Empty);
        Assert.That(old.decorPlaced.Count, Is.EqualTo(1), "decor untouched");

        var service = new HabitatService(_settings, new DecorCoralService(), new HabitatFakeReefState());
        Assert.DoesNotThrow(() => service.Restore(old));
        Assert.That(SaveGameMigrations.Migrate(old), Is.EqualTo(SaveGameMigrations.Result.UpToDate));
        service.Dispose();
    }
}
