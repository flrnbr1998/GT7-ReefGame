using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

// Player-facing habitat texts (HabitatText), the notification throttle, the collection's resident slots and the
// habitat line of the decor build HUD.
public class HabitatUiTests
{
    private static HabitatRecipe Recipe(HabitatSpecies species) => HabitatRuleSettings.CreateDefaults().Find(species);

    private static string Name(string id) => id switch
    {
        "gehirnkoralle"    => "Gehirnkoralle",
        "pilzkoralle"      => "Pilzkoralle",
        "elfenbeinbusch"   => "Elfenbeinbusch",
        "plattenkoralle"   => "Plattenkoralle",
        "euphyllia_klein"  => "Kleine Euphyllia",
        "euphyllia_spitze" => "Euphyllia-Spitze",
        _                  => id,
    };

    // ── Notifications ───────────────────────────────────────────────────────

    [Test]
    public void MovedIn_NamesGroupAnchorAndZone()
    {
        Assert.AreEqual("Eine Clownfisch-Familie ist bei deiner Gehirnkoralle eingezogen – Zone „Westlicher Riffsaum“",
            HabitatText.MovedIn(HabitatSpecies.Clownfish, "Gehirnkoralle", "Westlicher Riffsaum"));
        Assert.AreEqual("Ein Sonnenbarsch-Schwarm ist bei deinem Elfenbeinbusch eingezogen",
            HabitatText.MovedIn(HabitatSpecies.Bluegill, "Elfenbeinbusch", null));
        Assert.AreEqual("Ein Hammerhai-Paar ist in deinen Deko-Garten eingezogen",
            HabitatText.MovedIn(HabitatSpecies.Hammerhead, null, " "));
    }

    [Test]
    public void Possessive_DativeForTheDecorNames()
    {
        Assert.AreEqual("deiner Gehirnkoralle", HabitatText.Possessive("Gehirnkoralle"));
        Assert.AreEqual("deinem Elfenbeinbusch", HabitatText.Possessive("Elfenbeinbusch"));
        Assert.AreEqual("deiner Kleinen Euphyllia", HabitatText.Possessive("Kleine Euphyllia"));
        Assert.AreEqual("deinem Langen Schwamm", HabitatText.Possessive("Langer Schwamm"));
        Assert.AreEqual("deiner Weichkoralle III", HabitatText.Possessive("Weichkoralle III"));
        Assert.AreEqual("deiner Euphyllia-Spitze", HabitatText.Possessive("Euphyllia-Spitze"));
    }

    [Test]
    public void DiscoveredAndVacated_UseTheRightArticles()
    {
        Assert.AreEqual("Neue Art entdeckt: Clownfisch", HabitatText.Discovered(HabitatSpecies.Clownfish));
        Assert.AreEqual("Neue Art entdeckt: Clownfisch\nX", HabitatText.DiscoveredMovedIn(HabitatSpecies.Clownfish, "X"));
        Assert.AreEqual("Der Sonnenbarsch-Schwarm ist weitergezogen", HabitatText.Vacated(HabitatSpecies.Bluegill));
        Assert.AreEqual("Die Clownfisch-Familie ist weitergezogen", HabitatText.Vacated(HabitatSpecies.Clownfish));
        Assert.AreEqual("Das Hammerhai-Paar ist weitergezogen", HabitatText.Vacated(HabitatSpecies.Hammerhead));
        Assert.AreEqual("Der Riffmanta ist weitergezogen", HabitatText.Vacated(HabitatSpecies.MantaRay));
        Assert.AreEqual("Eine Urzeit-Fischgruppe", HabitatText.IndefiniteGroup(HabitatSpecies.Myllokunmingia));
    }

    [Test]
    public void Texts_OnlyUseCharactersTheFontsBake()
    {
        var texts = new List<string> { HabitatText.Bonus(0.05f), HabitatText.InhabitedCount(3) };
        foreach (HabitatSpecies species in Enum.GetValues(typeof(HabitatSpecies)))
        {
            texts.Add(HabitatText.MovedIn(species, "Gehirnkoralle", "Westlicher Riffsaum"));
            texts.Add(HabitatText.Vacated(species));
            texts.Add(HabitatText.Discovered(species));
            texts.Add(HabitatText.RecipeHint(Recipe(species), Name));
        }
        foreach (string text in texts)
            Assert.AreEqual(string.Empty, FontCharset.Missing(text, c => FontCharset.Baked.IndexOf(c) >= 0 || char.IsWhiteSpace(c)), text);
    }

    // ── Recipe hint ─────────────────────────────────────────────────────────

    [Test]
    public void RecipeHint_ForEveryDefaultRecipe()
    {
        Assert.AreEqual("Braucht: 2 Deko-Stücke in 8 m", HabitatText.RecipeHint(Recipe(HabitatSpecies.Bluegill), Name));
        Assert.AreEqual("Braucht: Gehirnkoralle + Schwamm in 6 m", HabitatText.RecipeHint(Recipe(HabitatSpecies.Clownfish), Name));
        Assert.AreEqual("Braucht: 3 Steinkorallen in 10 m", HabitatText.RecipeHint(Recipe(HabitatSpecies.YellowTang), Name));
        Assert.AreEqual("Braucht: Elfenbeinbusch + 2 Weichkorallen in 8 m",
            HabitatText.RecipeHint(Recipe(HabitatSpecies.FireflySquid), Name));
        Assert.AreEqual("Braucht: Plattenkoralle + 4 Weichkorallen in 15 m · ab Riff-Zustand „Erholt sich“",
            HabitatText.RecipeHint(Recipe(HabitatSpecies.MantaRay), Name));
        Assert.AreEqual("Braucht: 8 Deko-Stücke aus allen Kategorien (Weichkorallen, Steinkorallen, Schwämme & Fächer) " +
                        "in 20 m · ab Riff-Zustand „Wiederhergestellt“",
            HabitatText.RecipeHint(Recipe(HabitatSpecies.Hammerhead), Name));
        Assert.AreEqual("Braucht: Pilzkoralle + Kleine Euphyllia + Euphyllia-Spitze, insgesamt 10 Deko-Stücke, " +
                        "6 verschiedene Sorten in 15 m · ab Riff-Zustand „Wiederhergestellt“",
            HabitatText.RecipeHint(Recipe(HabitatSpecies.Myllokunmingia), Name));
        Assert.AreEqual(string.Empty, HabitatText.RecipeHint(null, Name));
    }

    [Test]
    public void BonusAndCount_GermanFormat()
    {
        Assert.AreEqual("+0,05 Wellness", HabitatText.Bonus(0.05f));
        Assert.AreEqual("+0,15 Wellness", HabitatText.Bonus(0.15f));
        Assert.AreEqual("+0,00 Wellness", HabitatText.Bonus(-1f));
        Assert.AreEqual(string.Empty, HabitatText.InhabitedCount(0));
        Assert.AreEqual("1 Lebensraum bewohnt", HabitatText.InhabitedCount(1));
        Assert.AreEqual("3 Lebensräume bewohnt", HabitatText.InhabitedCount(3));
    }

    // ── Build-mode progress line ────────────────────────────────────────────

    private static List<HabitatProgress> Progress(DecorCoralService decor, Vector3 at, string piece, int ignore = HabitatRules.NoAnchor) =>
        HabitatRules.Progress(decor.Placements, HabitatRuleSettings.CreateDefaults(), ReefState.Degraded,
            HabitatTestDecor.CategoryOf, HabitatTestDecor.DisplayName, at, piece, ignore);

    [Test]
    public void ProgressHint_PieceCompletesARecipe_EntstehtHier()
    {
        var decor = new DecorCoralService();
        HabitatTestDecor.Place(decor, "gehirnkoralle", 0f, 0f);
        string text = HabitatText.ProgressHint(Progress(decor, new Vector3(3f, 0f, 0f), "schwamm_kurz"), out bool fulfilled);
        Assert.IsTrue(fulfilled);
        // The sponge completes both the bluegill school and the clownfish family; the list is sorted by species then.
        StringAssert.StartsWith("Lebensraum: ", text);
        StringAssert.EndsWith(" – entsteht hier", text);
    }

    [Test]
    public void ProgressHint_PieceCountsButSomethingLacks_NamesTheShortfall()
    {
        var decor = new DecorCoralService();
        string text = HabitatText.ProgressHint(Progress(decor, Vector3.zero, "gehirnkoralle"), out bool fulfilled);
        Assert.IsFalse(fulfilled);
        Assert.AreEqual("Clownfisch-Familie: noch 1 Schwamm", text);
    }

    [Test]
    public void ProgressHint_NothingNearAndPieceCountsForNothing_Empty()
    {
        Assert.AreEqual(string.Empty, HabitatText.ProgressHint(null, out bool fulfilled));
        Assert.IsFalse(fulfilled);
        Assert.AreEqual(string.Empty, HabitatText.ProgressHint(new List<HabitatProgress>(), out _));
    }

    // ── Notification throttle ───────────────────────────────────────────────

    [Test]
    public void Queue_SpacesMoveIns_DropsTheOldestBeyondTheLimit()
    {
        var queue = new HabitatAnnouncementQueue(4f, 20f);
        for (int i = 0; i < HabitatAnnouncementQueue.MaxQueued + 1; i++) queue.MovedIn("m" + i);
        Assert.AreEqual(HabitatAnnouncementQueue.MaxQueued, queue.Count);
        Assert.AreEqual("m1", queue.Tick(0f));
        Assert.IsNull(queue.Tick(3.9f));
        Assert.AreEqual("m2", queue.Tick(0.2f));
        Assert.IsNull(queue.Tick(1f));
        Assert.AreEqual("m3", queue.Tick(3f));
        Assert.IsNull(queue.Tick(10f));
    }

    [Test]
    public void Queue_MoveOutsAreThrottled()
    {
        var queue = new HabitatAnnouncementQueue(0f, 20f);
        Assert.IsTrue(queue.Vacated("a"));
        Assert.IsFalse(queue.Vacated("b"), "a second move-out within 20 s is dropped");
        Assert.AreEqual("a", queue.Tick(5f));
        Assert.IsFalse(queue.Vacated("c"));
        queue.Tick(15f);
        Assert.IsTrue(queue.Vacated("d"));
        Assert.AreEqual("d", queue.Tick(0f));
        Assert.IsFalse(queue.Vacated(null));
    }

    // ── Collection: residents ───────────────────────────────────────────────

    private sealed class FakeCollectionView : ICollectionView
    {
        public event Action<CollectionCategory> OnCategorySelected;
        public List<CollectionSlot> Slots = new List<CollectionSlot>();
        public void SetCategory(CollectionCategory category) { }
        public void SetSummary(int discoveredKinds, int totalKinds, int collectedCount) { }
        public void SetSlots(IReadOnlyList<CollectionSlot> slots) => Slots = slots.ToList();
        public void Click(CollectionCategory category) => OnCategorySelected?.Invoke(category);
    }

    [Test]
    public void Collection_ResidentSlots_CountMoveIns_HintForUndiscovered()
    {
        var decor = new DecorCoralService();
        var habitats = new HabitatService(HabitatRuleSettings.CreateDefaults(), decor, new HabitatFakeReefState(),
            HabitatTestDecor.CategoryOf, HabitatTestDecor.DisplayName);
        var view = new FakeCollectionView();
        var presenter = new CollectionPresenter(view, new TrashCollectionService(), new CoralCollectionService(), null, null,
            decor, null, null, habitats);
        presenter.SelectCategory(CollectionCategory.Residents);
        presenter.SetVisible(true);

        int speciesCount = Enum.GetValues(typeof(HabitatSpecies)).Length;
        Assert.AreEqual(speciesCount, view.Slots.Count);
        Assert.IsTrue(view.Slots.All(s => !s.Discovered && s.Category == CollectionCategory.Residents));
        CollectionSlot clownfish = view.Slots.Single(s => s.DisplayName == "Clownfisch");
        Assert.AreEqual(CollectionSlot.UndiscoveredTitle, clownfish.TooltipTitle);
        StringAssert.StartsWith("Braucht: ", clownfish.Note);
        StringAssert.Contains("in 6 m", clownfish.Note);

        HabitatTestDecor.Place(decor, "gehirnkoralle", 0f, 0f);
        HabitatTestDecor.Place(decor, "schwamm_kurz", 3f, 0f);
        habitats.Tick(0f);
        habitats.Tick(30f);

        clownfish = view.Slots.Single(s => s.DisplayName == "Clownfisch");
        Assert.IsTrue(clownfish.Discovered);
        Assert.AreEqual(1, clownfish.Count);
        // Clownfish and bluegill moved in (2 pieces within 8 m), both discovered → first, alphabetical.
        Assert.AreEqual("Clownfisch", view.Slots[0].DisplayName);
        Assert.AreEqual("Sonnenbarsch", view.Slots[1].DisplayName);
        presenter.Dispose();
        habitats.Dispose();
    }

    [Test]
    public void CollectionSlot_DiscoveredOverride_KeepsCountRule()
    {
        Assert.IsTrue(new CollectionSlot(CollectionCategory.Trash, "a", null, 1).Discovered);
        Assert.IsFalse(new CollectionSlot(CollectionCategory.Trash, "a", null, 0).Discovered);
        Assert.IsTrue(new CollectionSlot(CollectionCategory.Residents, "a", null, 0, null, true).Discovered);
    }

    // ── Decor build HUD: habitat line ───────────────────────────────────────

    private sealed class HintView : IDecorBuildHudView
    {
#pragma warning disable 67
        public event System.Action<int> OnItemClicked;
        public event System.Action<int> OnItemHovered;
        public event System.Action<int> OnCategoryClicked;
#pragma warning restore 67
        public void SetCategoryTabs(IReadOnlyList<DecorBuildCategoryLine> categories, int selectedIndex) { }
        public void SetPicking(bool picking) { }
        public string Hint;
        public bool Fulfilled;
        public int HintCalls;
        public void SetVisible(bool visible) { }
        public void SetMode(DecorBuildSubMode mode) { }
        public void SetCategories(IReadOnlyList<string> names, int selectedIndex) { }
        public void SetItems(IReadOnlyList<DecorBuildItemLine> items, int selectedIndex) { }
        public void SetSelection(string title, string detail) { }
        public void SetKeyHints(IReadOnlyList<DecorKeyHint> hints) { }
        public void SetStatus(string text, bool warning) { }

        public void SetHabitatHint(string text, bool fulfilled)
        {
            HintCalls++;
            Hint = text;
            Fulfilled = fulfilled;
        }
    }

    // Counts how often the HUD asks for the (allocating) progress.
    private sealed class CountingHabitats : IHabitatService
    {
        private readonly HabitatService _inner;
        public int ProgressCalls;
        public CountingHabitats(HabitatService inner) => _inner = inner;
        public IReadOnlyList<Habitat> Habitats => _inner.Habitats;
        public IReadOnlyList<Habitat> Pending => _inner.Pending;
        public float WellnessBonus => _inner.WellnessBonus;
        public HabitatRuleSettings Settings => _inner.Settings;
        public bool IsDiscovered(HabitatSpecies species) => _inner.IsDiscovered(species);
        public int TimesMovedIn(HabitatSpecies species) => _inner.TimesMovedIn(species);
        public event Action<Habitat, bool> OnHabitatInhabited { add => _inner.OnHabitatInhabited += value; remove => _inner.OnHabitatInhabited -= value; }
        public event Action<Habitat> OnHabitatVacated { add => _inner.OnHabitatVacated += value; remove => _inner.OnHabitatVacated -= value; }
        public event Action<Habitat> OnHabitatMoved { add => _inner.OnHabitatMoved += value; remove => _inner.OnHabitatMoved -= value; }
        public event Action OnPendingChanged { add => _inner.OnPendingChanged += value; remove => _inner.OnPendingChanged -= value; }
        public event Action<HabitatSpecies> OnSpeciesDiscovered { add => _inner.OnSpeciesDiscovered += value; remove => _inner.OnSpeciesDiscovered -= value; }
        public event Action<float> OnWellnessBonusChanged { add => _inner.OnWellnessBonusChanged += value; remove => _inner.OnWellnessBonusChanged -= value; }
        public void Tick(float deltaTime) => _inner.Tick(deltaTime);

        public List<HabitatProgress> Progress(Vector3 position, string hypotheticalDecorId = null, int ignoreHandle = HabitatRules.NoAnchor)
        {
            ProgressCalls++;
            return _inner.Progress(position, hypotheticalDecorId, ignoreHandle);
        }
    }

    private static List<DecorCategory> BrainCategory() => DecorCoralCatalog.GroupByCategory(new[]
    {
        new DecorCoralCatalog.Entry { id = "gehirnkoralle", category = DecorCoralCatalog.StonyCorals, displayName = "Gehirnkoralle" },
    }, _ => true);

    [Test]
    public void Hud_HabitatHint_ThrottledAndOnlySetOnChange()
    {
        var decor = new DecorCoralService();
        decor.Add("gehirnkoralle", 2);
        var inner = new HabitatService(HabitatRuleSettings.CreateDefaults(), decor, new HabitatFakeReefState(),
            HabitatTestDecor.CategoryOf, HabitatTestDecor.DisplayName);
        var habitats = new CountingHabitats(inner);
        float now = 0f;
        var view = new HintView();
        List<DecorCategory> categories = BrainCategory();
        var presenter = new DecorBuildHudPresenter(view, decor, categories, () => now, habitats);
        var state = new DecorBuildState();
        state.SetLayout(categories.ConvertAll(c => c.Entries.Count));
        state.Tick(1, true, true, default, false);

        DecorBuildHudInfo At(float x) => new DecorBuildHudInfo(1f, false, false, DecorBuildStatus.Ok, null, true, new Vector3(x, 0f, 0f));

        presenter.Tick(state, At(0f));
        Assert.AreEqual(1, habitats.ProgressCalls);
        Assert.AreEqual("Clownfisch-Familie: noch 1 Schwamm", view.Hint);
        Assert.IsFalse(view.Fulfilled);
        Assert.AreEqual(1, view.HintCalls);

        presenter.Tick(state, At(0.1f));
        now = 0.5f;
        presenter.Tick(state, At(0.2f));
        Assert.AreEqual(1, habitats.ProgressCalls, "small moves within a second do not ask again");

        now = 0.6f;
        presenter.Tick(state, At(2f));
        Assert.AreEqual(2, habitats.ProgressCalls, "a real move asks again");
        Assert.AreEqual(1, view.HintCalls, "same text is not set again");

        presenter.Tick(state, new DecorBuildHudInfo(1f, false, false, DecorBuildStatus.Blocked));
        Assert.AreEqual(string.Empty, view.Hint, "no preview on ground hides the line");
        presenter.Dispose();
        inner.Dispose();
    }
}
