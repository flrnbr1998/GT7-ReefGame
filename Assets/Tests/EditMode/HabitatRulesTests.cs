using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

// Recipes, merging, caps and the progress texts of HabitatRules (pure, default recipes from HabitatRuleSettings).
public class HabitatRulesTests
{
    private DecorCoralService _decor;
    private HabitatRuleSettings _settings;

    [SetUp]
    public void SetUp()
    {
        _decor = new DecorCoralService();
        _settings = HabitatRuleSettings.CreateDefaults();
    }

    private DecorPlacement Place(string id, float x, float z = 0f) => HabitatTestDecor.Place(_decor, id, x, z);

    private List<HabitatCandidate> Candidates(ReefState state = ReefState.Degraded,
                                              System.Func<HabitatSpecies, int> residents = null,
                                              System.Func<HabitatSpecies, int, bool> established = null)
    {
        var results = new List<HabitatCandidate>();
        HabitatRules.FindCandidates(_decor.Placements, _settings, state, HabitatTestDecor.CategoryOf, residents,
            established, results);
        return results;
    }

    private static int Count(List<HabitatCandidate> candidates, HabitatSpecies species) =>
        candidates.Count(c => c.Species == species);

    private List<HabitatProgress> Progress(Vector3 position, string hypothetical = null, ReefState state = ReefState.Degraded,
                                           int ignore = HabitatRules.NoAnchor) =>
        HabitatRules.Progress(_decor.Placements, _settings, state, HabitatTestDecor.CategoryOf,
            HabitatTestDecor.DisplayName, position, hypothetical, ignore);

    private static HabitatProgress Of(List<HabitatProgress> progress, HabitatSpecies species) =>
        progress.Single(p => p.Species == species);

    // ── Default recipes ─────────────────────────────────────────────────────

    [Test]
    public void Defaults_HaveOneRecipePerSpecies()
    {
        foreach (HabitatSpecies species in System.Enum.GetValues(typeof(HabitatSpecies)))
            Assert.That(_settings.recipes.Count(r => r.species == species), Is.EqualTo(1), species.ToString());
        Assert.That(_settings.moveOutSeconds, Is.EqualTo(15f));
        Assert.That(_settings.maxHabitatsPerSpecies, Is.EqualTo(4));
        Assert.That(_settings.maxResidents, Is.EqualTo(80));
        Assert.That(_settings.maxHabitatBonus, Is.EqualTo(0.15f).Within(1e-6f));
        Assert.That(_settings.evaluateInterval, Is.EqualTo(0.5f).Within(1e-6f));
    }

    [Test]
    public void Bluegill_TwoPiecesWithinRadius_RadiusBoundaryInclusive()
    {
        Place("weichkoralle_1", 0f);
        Place("seefaecher", 8f);
        Assert.That(Count(Candidates(), HabitatSpecies.Bluegill), Is.EqualTo(1));

        var far = new DecorCoralService();
        HabitatTestDecor.Place(far, "weichkoralle_1", 0f, 0f);
        HabitatTestDecor.Place(far, "seefaecher", 8.01f, 0f);
        var results = new List<HabitatCandidate>();
        HabitatRules.FindCandidates(far.Placements, _settings, ReefState.Degraded, HabitatTestDecor.CategoryOf, null, null, results);
        Assert.That(results, Is.Empty);
    }

    [Test]
    public void Bluegill_OnePiece_IsNoHabitat()
    {
        Place("weichkoralle_1", 0f);
        Assert.That(Candidates(), Is.Empty);
    }

    [Test]
    public void Clownfish_BrainCoralWithSponge()
    {
        DecorPlacement brain = Place("gehirnkoralle", 0f);
        DecorPlacement sponge = Place("schwamm_kurz", 5f);
        List<HabitatCandidate> candidates = Candidates();
        HabitatCandidate clownfish = candidates.Single(c => c.Species == HabitatSpecies.Clownfish);
        Assert.That(clownfish.AnchorHandle, Is.EqualTo(brain.Handle));
        CollectionAssert.AreEquivalent(new[] { brain.Handle, sponge.Handle }, clownfish.ContributingHandles);
        Assert.That(clownfish.Center.x, Is.EqualTo(2.5f).Within(1e-4f), "centre = mean of the contributing decor");
        Assert.That(clownfish.WellnessBonus, Is.EqualTo(0.02f).Within(1e-6f));
    }

    [Test]
    public void Clownfish_SpongeOutsideRadius_OrWrongSort_IsNoClownfish()
    {
        Place("gehirnkoralle", 0f);
        Place("schwamm_lang", 6.5f);
        Place("weichkoralle_2", 1f);
        Assert.That(Count(Candidates(), HabitatSpecies.Clownfish), Is.Zero);
    }

    [Test]
    public void YellowTang_ThreeStonyCorals_NotTwoPlusSponge()
    {
        Place("pilzkoralle", 0f);
        Place("gehirnkoralle", 4f);
        Place("schwamm_kurz", 2f);
        Assert.That(Count(Candidates(), HabitatSpecies.YellowTang), Is.Zero, "category: a sponge is no stony coral");

        Place("plattenkoralle", -4f);
        Assert.That(Count(Candidates(), HabitatSpecies.YellowTang), Is.EqualTo(1), "three anchors, merged into one");
    }

    [Test]
    public void FireflySquid_IvoryBushWithTwoSoftCorals()
    {
        Place("elfenbeinbusch", 0f);
        Place("weichkoralle_1", 3f);
        Assert.That(Count(Candidates(), HabitatSpecies.FireflySquid), Is.Zero);
        Place("weichkoralle_5", -3f);
        Assert.That(Count(Candidates(), HabitatSpecies.FireflySquid), Is.EqualTo(1));
    }

    [Test]
    public void MantaRay_NeedsRecovering()
    {
        Place("plattenkoralle", 0f);
        for (int i = 0; i < 4; i++) Place("weichkoralle_" + (i + 1), 3f * (i + 1));
        Assert.That(Count(Candidates(ReefState.Degraded), HabitatSpecies.MantaRay), Is.Zero);
        Assert.That(Count(Candidates(ReefState.Recovering), HabitatSpecies.MantaRay), Is.EqualTo(1));
        Assert.That(Count(Candidates(ReefState.Restored), HabitatSpecies.MantaRay), Is.EqualTo(1));
    }

    [Test]
    public void Hammerhead_EightPiecesFromAllCategories_AtRestored()
    {
        string[] ids = { "weichkoralle_1", "weichkoralle_2", "weichkoralle_3", "pilzkoralle", "gehirnkoralle",
                         "plattenkoralle", "schwamm_kurz", "seefaecher" };
        for (int i = 0; i < ids.Length; i++) Place(ids[i], 2f * i);
        Assert.That(Count(Candidates(ReefState.Recovering), HabitatSpecies.Hammerhead), Is.Zero);
        Assert.That(Count(Candidates(ReefState.Restored), HabitatSpecies.Hammerhead), Is.EqualTo(1));
    }

    [Test]
    public void Hammerhead_MissingCategory_IsNoHabitat()
    {
        for (int i = 0; i < 4; i++) Place("weichkoralle_" + (i + 1), 2f * i);
        for (int i = 0; i < 4; i++) Place("pilzkoralle", 2f * i + 1f);
        Assert.That(Count(Candidates(ReefState.Restored), HabitatSpecies.Hammerhead), Is.Zero);
    }

    [Test]
    public void Myllokunmingia_TenPiecesSixSortsBothEuphyllia()
    {
        string[] ids = { "pilzkoralle", "euphyllia_klein", "euphyllia_spitze", "gehirnkoralle", "schwamm_kurz",
                         "weichkoralle_1", "weichkoralle_1", "weichkoralle_1", "weichkoralle_1", "weichkoralle_1" };
        for (int i = 0; i < ids.Length; i++) Place(ids[i], i);
        Assert.That(Count(Candidates(ReefState.Recovering), HabitatSpecies.Myllokunmingia), Is.Zero, "needs Restored");
        Assert.That(Count(Candidates(ReefState.Restored), HabitatSpecies.Myllokunmingia), Is.EqualTo(1));
    }

    [Test]
    public void Myllokunmingia_WithoutSecondEuphyllia_OrTooFewSorts_IsNoHabitat()
    {
        string[] ids = { "pilzkoralle", "euphyllia_klein", "gehirnkoralle", "schwamm_kurz", "seefaecher",
                         "weichkoralle_1", "weichkoralle_2", "weichkoralle_3", "weichkoralle_4", "weichkoralle_5" };
        for (int i = 0; i < ids.Length; i++) Place(ids[i], i);
        Assert.That(Count(Candidates(ReefState.Restored), HabitatSpecies.Myllokunmingia), Is.Zero, "no euphyllia_spitze");

        _decor = new DecorCoralService();
        string[] fewSorts = { "pilzkoralle", "euphyllia_klein", "euphyllia_spitze", "weichkoralle_1", "weichkoralle_1",
                              "weichkoralle_1", "weichkoralle_1", "weichkoralle_2", "weichkoralle_2", "weichkoralle_2" };
        for (int i = 0; i < fewSorts.Length; i++) Place(fewSorts[i], i);
        Assert.That(Count(Candidates(ReefState.Restored), HabitatSpecies.Myllokunmingia), Is.Zero, "5 sorts < 6");
    }

    // ── Several species, merging, caps ──────────────────────────────────────

    [Test]
    public void OneGarden_HostsSeveralSpecies()
    {
        Place("gehirnkoralle", 0f);
        Place("schwamm_kurz", 2f);
        List<HabitatCandidate> candidates = Candidates();
        Assert.That(Count(candidates, HabitatSpecies.Clownfish), Is.EqualTo(1));
        Assert.That(Count(candidates, HabitatSpecies.Bluegill), Is.EqualTo(1), "the same pieces count for both");
    }

    [Test]
    public void SameSpecies_AnchorsCloserThanTwiceTheRadius_Merge()
    {
        Place("gehirnkoralle", 0f);
        Place("schwamm_kurz", 3f);
        Place("gehirnkoralle", 10f);
        Place("schwamm_kurz", 13f);
        Assert.That(Count(Candidates(), HabitatSpecies.Clownfish), Is.EqualTo(1), "10 m < 2 × 6 m");

        _decor = new DecorCoralService();
        Place("gehirnkoralle", 0f);
        Place("schwamm_kurz", 3f);
        Place("gehirnkoralle", 13f);
        Place("schwamm_kurz", 16f);
        Assert.That(Count(Candidates(), HabitatSpecies.Clownfish), Is.EqualTo(2), "13 m ≥ 12 m");
    }

    [Test]
    public void Merge_MoreMatchingDecorWins_ThenSmallerHandle()
    {
        DecorPlacement first = Place("gehirnkoralle", 0f);
        Place("schwamm_kurz", -3f);
        DecorPlacement second = Place("gehirnkoralle", 8f);
        Place("schwamm_kurz", 11f);
        Place("schwamm_lang", 12f);
        Assert.That(Candidates().Single(c => c.Species == HabitatSpecies.Clownfish).AnchorHandle, Is.EqualTo(second.Handle));

        _decor = new DecorCoralService();
        first = Place("gehirnkoralle", 0f);
        Place("schwamm_kurz", -3f);
        Place("gehirnkoralle", 8f);
        Place("schwamm_kurz", 11f);
        Assert.That(Candidates().Single(c => c.Species == HabitatSpecies.Clownfish).AnchorHandle, Is.EqualTo(first.Handle));
    }

    [Test]
    public void Merge_EstablishedAnchorWinsOverMoreDecor()
    {
        DecorPlacement first = Place("gehirnkoralle", 0f);
        Place("schwamm_kurz", -3f);
        Place("gehirnkoralle", 8f);
        Place("schwamm_kurz", 11f);
        Place("schwamm_lang", 12f);
        List<HabitatCandidate> candidates = Candidates(established: (s, h) => s == HabitatSpecies.Clownfish && h == first.Handle);
        Assert.That(candidates.Single(c => c.Species == HabitatSpecies.Clownfish).AnchorHandle, Is.EqualTo(first.Handle));
    }

    [Test]
    public void PerSpeciesCap_KeepsTheFirstFour_Deterministically()
    {
        var anchors = new List<DecorPlacement>();
        for (int i = 0; i < 5; i++)
        {
            anchors.Add(Place("weichkoralle_1", 100f * i));
            Place("weichkoralle_2", 100f * i + 2f);
        }
        List<HabitatCandidate> bluegills = Candidates().Where(c => c.Species == HabitatSpecies.Bluegill).ToList();
        Assert.That(bluegills.Count, Is.EqualTo(4));
        CollectionAssert.AreEqual(anchors.Take(4).Select(a => a.Handle), bluegills.Select(c => c.AnchorHandle));
    }

    [Test]
    public void ResidentsCap_RarerSpeciesFirst_EstablishedBeforeNew()
    {
        _settings.maxResidents = 10;
        Place("gehirnkoralle", 0f);
        Place("schwamm_kurz", 2f);
        System.Func<HabitatSpecies, int> residents = s => s == HabitatSpecies.Clownfish ? 4 : 8;

        List<HabitatCandidate> candidates = Candidates(residents: residents);
        Assert.That(candidates.Select(c => c.Species), Is.EqualTo(new[] { HabitatSpecies.Clownfish }),
            "the clownfish (bonus 0.02) fills 4, the bluegill school (8) no longer fits");

        candidates = Candidates(residents: residents, established: (s, h) => s == HabitatSpecies.Bluegill);
        Assert.That(candidates.Select(c => c.Species), Is.EqualTo(new[] { HabitatSpecies.Bluegill }),
            "an established school is never pushed out by a new family");
    }

    // ── Progress ────────────────────────────────────────────────────────────

    [Test]
    public void Progress_BrainCoralAlone_NeedsOneSponge()
    {
        DecorPlacement brain = Place("gehirnkoralle", 0f);
        HabitatProgress clownfish = Of(Progress(new Vector3(1f, 0f, 0f)), HabitatSpecies.Clownfish);
        Assert.That(clownfish.IsFulfilled, Is.False);
        Assert.That(clownfish.Text, Is.EqualTo("noch 1 Schwamm"));
        Assert.That(clownfish.MissingCount, Is.EqualTo(1));
        Assert.That(clownfish.AnchorHandle, Is.EqualTo(brain.Handle));
        Assert.That(clownfish.Distance, Is.EqualTo(1f).Within(1e-4f));
    }

    [Test]
    public void Progress_HypotheticalSponge_WouldCompleteTheClownfish()
    {
        Place("gehirnkoralle", 0f);
        List<HabitatProgress> progress = Progress(new Vector3(2f, 0f, 0f), "schwamm_lang");
        HabitatProgress clownfish = Of(progress, HabitatSpecies.Clownfish);
        Assert.That(clownfish.IsFulfilled, Is.True);
        Assert.That(clownfish.WasFulfilled, Is.False);
        Assert.That(clownfish.HypotheticalCounts, Is.True);
        Assert.That(clownfish.Text, Is.EqualTo(HabitatRules.FulfilledText));
        Assert.That(progress[0].IsFulfilled, Is.True, "fulfilled first");
    }

    [Test]
    public void Progress_EmptyReef_StonyRecipeCountsTheAnchorOnce()
    {
        HabitatProgress tang = Of(Progress(Vector3.zero), HabitatSpecies.YellowTang);
        Assert.That(tang.Text, Is.EqualTo("noch 3 Steinkorallen"));
        Assert.That(tang.AnchorHandle, Is.EqualTo(HabitatRules.NoAnchor));

        tang = Of(Progress(Vector3.zero, "pilzkoralle"), HabitatSpecies.YellowTang);
        Assert.That(tang.Text, Is.EqualTo("noch 2 Steinkorallen"));
        Assert.That(tang.AnchorHandle, Is.EqualTo(HabitatRules.HypotheticalHandle));
        Assert.That(tang.HypotheticalCounts, Is.True);
    }

    [Test]
    public void Progress_EmptyReef_ClownfishNeedsBothPieces()
    {
        HabitatProgress clownfish = Of(Progress(Vector3.zero), HabitatSpecies.Clownfish);
        Assert.That(clownfish.Text, Is.EqualTo("noch 1 Gehirnkoralle · noch 1 Schwamm"));
        Assert.That(clownfish.MissingCount, Is.EqualTo(2));
    }

    [Test]
    public void Progress_ReefStateTooLow_IsNamed()
    {
        Place("plattenkoralle", 0f);
        for (int i = 0; i < 4; i++) Place("weichkoralle_" + (i + 1), 2f * (i + 1));
        HabitatProgress manta = Of(Progress(Vector3.zero), HabitatSpecies.MantaRay);
        Assert.That(manta.IsFulfilled, Is.False);
        Assert.That(manta.MissingCount, Is.Zero);
        Assert.That(manta.ReefStateTooLow, Is.True);
        Assert.That(manta.Text, Is.EqualTo("ab Riff-Zustand „Erholt sich“"));
        Assert.That(Of(Progress(Vector3.zero, state: ReefState.Recovering), HabitatSpecies.MantaRay).IsFulfilled, Is.True);
    }

    [Test]
    public void Progress_MissingCategoryAndSorts_AreNamed()
    {
        for (int i = 0; i < 4; i++) Place("weichkoralle_1", i);
        HabitatProgress hammerhead = Of(Progress(Vector3.zero, state: ReefState.Restored), HabitatSpecies.Hammerhead);
        StringAssert.Contains("noch 4 Deko-Stücke", hammerhead.Text);
        StringAssert.Contains("noch 1 Steinkoralle", hammerhead.Text);
        StringAssert.Contains("noch 1 Schwamm oder Fächer", hammerhead.Text);
        Assert.That(hammerhead.MissingCount, Is.EqualTo(4));
    }

    [Test]
    public void Progress_IgnoresTheCarriedPiece()
    {
        Place("gehirnkoralle", 0f);
        DecorPlacement sponge = Place("schwamm_kurz", 2f);
        Assert.That(Of(Progress(Vector3.zero), HabitatSpecies.Clownfish).IsFulfilled, Is.True);
        Assert.That(Of(Progress(Vector3.zero, ignore: sponge.Handle), HabitatSpecies.Clownfish).Text, Is.EqualTo("noch 1 Schwamm"));
    }

    [Test]
    public void Progress_SortedFulfilledFirstThenFewestMissing()
    {
        Place("gehirnkoralle", 0f);
        Place("schwamm_kurz", 2f);
        List<HabitatProgress> progress = Progress(Vector3.zero);
        for (int i = 1; i < progress.Count; i++)
        {
            if (progress[i - 1].IsFulfilled != progress[i].IsFulfilled)
                Assert.That(progress[i - 1].IsFulfilled, Is.True);
            else if (!progress[i].IsFulfilled)
                Assert.That(progress[i - 1].MissingCount, Is.LessThanOrEqualTo(progress[i].MissingCount));
        }
        Assert.That(progress.Count, Is.EqualTo(_settings.recipes.Count));
    }

    // ── Wellness ────────────────────────────────────────────────────────────

    [Test]
    public void Wellness_BonusAddedAfterCoralsAndTrash_ThenClamped()
    {
        Assert.That(WellnessBalance.Compute(0, 0, 3f, 2f, 0.15f), Is.EqualTo(1.15f).Within(1e-5f));
        Assert.That(WellnessBalance.Compute(10, 10, 3f, 2f, 0.05f), Is.EqualTo(1.15f).Within(1e-5f));
        Assert.That(WellnessBalance.Compute(500, 0, 3f, 2f, 0.15f), Is.EqualTo(2f));
        Assert.That(WellnessBalance.Compute(0, 100, 3f, 2f, 0.15f), Is.EqualTo(0f));
        Assert.That(WellnessBalance.Compute(0, 0, 3f, 2f, -1f), Is.EqualTo(1f), "a negative bonus is ignored");
        Assert.That(0.15f / (0.01f * WellnessBalance.DefaultCoralValue), Is.EqualTo(5f).Within(1e-4f), "max bonus ≈ 5 corals");
    }
}
