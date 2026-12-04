using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class CollectionPresenterTests
{
    private sealed class FakeView : ICollectionView
    {
        public event Action<CollectionCategory> OnCategorySelected;

        public CollectionCategory Category;
        public List<CollectionSlot> Slots = new List<CollectionSlot>();
        public int SetSlotsCalls;
        public (int discovered, int total, int collected) Summary;

        public void SetCategory(CollectionCategory category) => Category = category;

        public void SetSummary(int discoveredKinds, int totalKinds, int collectedCount) =>
            Summary = (discoveredKinds, totalKinds, collectedCount);

        public void SetSlots(IReadOnlyList<CollectionSlot> slots)
        {
            SetSlotsCalls++;
            Slots = slots.ToList();
        }

        public void Click(CollectionCategory category) => OnCategorySelected?.Invoke(category);
    }

    private static readonly int CoralTypeCount = Enum.GetValues(typeof(CoralType)).Length;

    private FakeView _view;
    private TrashCollectionService _trash;
    private CoralCollectionService _corals;
    private TrashCatalog _trashCatalog;
    private CoralCatalog _coralCatalog;
    private CollectionPresenter _presenter;

    [SetUp]
    public void SetUp()
    {
        _view = new FakeView();
        _trash = new TrashCollectionService();
        _corals = new CoralCollectionService();

        _trashCatalog = ScriptableObject.CreateInstance<TrashCatalog>();
        _trashCatalog.entries = new[]
        {
            new TrashCatalog.Entry { trashId = "strohhalm", displayName = "Strohhalm" },
            new TrashCatalog.Entry { trashId = "becher", displayName = "Becher" },
            new TrashCatalog.Entry { trashId = "fass", displayName = "Fass" },
        };

        _coralCatalog = ScriptableObject.CreateInstance<CoralCatalog>();
        _coralCatalog.entries = new[]
        {
            new CoralCatalog.Entry { coralType = CoralType.BubbleCoral, displayName = "Blasenkoralle" },
            new CoralCatalog.Entry { coralType = CoralType.TreeCoral, displayName = "Tischkoralle" },
        };

        _presenter = new CollectionPresenter(_view, _trash, _corals, _trashCatalog, _coralCatalog);
    }

    [TearDown]
    public void TearDown()
    {
        _presenter.Dispose();
        UnityEngine.Object.DestroyImmediate(_trashCatalog);
        UnityEngine.Object.DestroyImmediate(_coralCatalog);
    }

    private static string[] Names(IEnumerable<CollectionSlot> slots) => slots.Select(s => s.DisplayName).ToArray();

    [Test]
    public void CollectedKindsComeFirst_ThenAlphabetical()
    {
        _trash.NotifyTrashCollected("strohhalm");
        _trash.NotifyTrashCollected("fass");
        _presenter.SelectCategory(CollectionCategory.Trash);
        _presenter.SetVisible(true);

        Assert.AreEqual(new[] { "Fass", "Strohhalm", "Becher" }, Names(_view.Slots));
    }

    [Test]
    public void UncollectedKinds_AreAlphabeticalAmongThemselves()
    {
        _presenter.SelectCategory(CollectionCategory.Trash);
        _presenter.SetVisible(true);

        Assert.AreEqual(new[] { "Becher", "Fass", "Strohhalm" }, Names(_view.Slots));
    }

    [Test]
    public void KindWithCountZero_IsSilhouetteWithHiddenName()
    {
        _presenter.SetVisible(true);

        CollectionSlot becher = _view.Slots.Single(s => s.DisplayName == "Becher");
        Assert.IsFalse(becher.Discovered);
        Assert.AreEqual(0, becher.Count);
        Assert.AreEqual(CollectionSlot.UndiscoveredTitle, becher.TooltipTitle);
    }

    [Test]
    public void CollectedKind_ShowsNameAndCount()
    {
        _trash.NotifyTrashCollected("becher");
        _presenter.SetVisible(true);

        CollectionSlot becher = _view.Slots.Single(s => s.DisplayName == "Becher");
        Assert.IsTrue(becher.Discovered);
        Assert.AreEqual(1, becher.Count);
        Assert.AreEqual("Becher", becher.TooltipTitle);
    }

    [Test]
    public void TrashCount_MatchesTrashIdIgnoringCase()
    {
        _trash.NotifyTrashCollected("Becher");
        _trash.NotifyTrashCollected(" BECHER ");
        _trash.NotifyTrashCollected("becher");
        _presenter.SetVisible(true);

        Assert.AreEqual(3, _view.Slots.Single(s => s.DisplayName == "Becher").Count);
    }

    [Test]
    public void CatalogEntriesDifferingOnlyInCase_AreOneSlot()
    {
        _trashCatalog.entries = _trashCatalog.entries
            .Append(new TrashCatalog.Entry { trashId = "Becher", displayName = "Becher (doppelt)" }).ToArray();
        _presenter.SelectCategory(CollectionCategory.Trash);
        _presenter.SetVisible(true);

        Assert.AreEqual(3, _view.Slots.Count);
    }

    [Test]
    public void CategoryFilter_Trash_ShowsOnlyTrash()
    {
        _presenter.SelectCategory(CollectionCategory.Trash);
        _presenter.SetVisible(true);

        Assert.AreEqual(3, _view.Slots.Count);
        Assert.IsTrue(_view.Slots.All(s => s.Category == CollectionCategory.Trash));
    }

    [Test]
    public void CategoryFilter_Coral_ShowsEveryCoralType()
    {
        _corals.NotifyCoralPlanted(CoralType.TreeCoral);
        _presenter.SelectCategory(CollectionCategory.Coral);
        _presenter.SetVisible(true);

        Assert.AreEqual(CoralTypeCount, _view.Slots.Count);
        Assert.IsTrue(_view.Slots.All(s => s.Category == CollectionCategory.Coral));
        Assert.AreEqual("Tischkoralle", _view.Slots[0].DisplayName);
        Assert.AreEqual(1, _view.Slots[0].Count);
    }

    [Test]
    public void CategoryFilter_All_ShowsTrashAndCorals()
    {
        _presenter.SetVisible(true);

        Assert.AreEqual(3 + CoralTypeCount, _view.Slots.Count);
    }

    [Test]
    public void CategoryButtonClick_SwitchesCategory()
    {
        _presenter.SetVisible(true);
        _view.Click(CollectionCategory.Coral);

        Assert.AreEqual(CollectionCategory.Coral, _view.Category);
        Assert.IsTrue(_view.Slots.All(s => s.Category == CollectionCategory.Coral));
    }

    [Test]
    public void Summary_CountsDiscoveredKindsAndTotal()
    {
        _trash.NotifyTrashCollected("becher");
        _trash.NotifyTrashCollected("becher");
        _corals.NotifyCoralPlanted(CoralType.BubbleCoral);
        _presenter.SetVisible(true);

        Assert.AreEqual((2, 3 + CoralTypeCount, 3), _view.Summary);
    }

    [Test]
    public void ChangesWhileHidden_RebuildOnlyWhenShown()
    {
        _presenter.SetVisible(true);
        _presenter.SetVisible(false);
        int callsBefore = _view.SetSlotsCalls;

        _trash.NotifyTrashCollected("fass");
        _corals.NotifyCoralPlanted(CoralType.BubbleCoral);
        Assert.AreEqual(callsBefore, _view.SetSlotsCalls);

        _presenter.SetVisible(true);
        Assert.AreEqual(callsBefore + 1, _view.SetSlotsCalls);
        Assert.AreEqual(1, _view.Slots.Single(s => s.DisplayName == "Fass").Count);
    }

    [Test]
    public void ChangeWhileShown_RebuildsImmediately()
    {
        _presenter.SetVisible(true);
        _trash.NotifyTrashCollected("strohhalm");

        Assert.AreEqual(1, _view.Slots.Single(s => s.DisplayName == "Strohhalm").Count);
    }

    [Test]
    public void ShowingAgainWithoutChanges_DoesNotRebuild()
    {
        _presenter.SetVisible(true);
        _presenter.SetVisible(false);
        int callsBefore = _view.SetSlotsCalls;

        _presenter.SetVisible(true);

        Assert.AreEqual(callsBefore, _view.SetSlotsCalls);
    }
}
