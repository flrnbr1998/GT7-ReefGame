using System;
using System.Collections.Generic;
using NUnit.Framework;

// Choosing the decor piece in the build mode: the existing keys end to end (regressions), 1–9, Shift + wheel, the
// picking state (Tab, clicks on the strip), the cursor rule, the presenter's hints / hover / tabs and the strip window.
public class DecorObjectSelectionTests
{
    private static DecorBuildState OpenState(params int[] itemsPerCategory)
    {
        var state = new DecorBuildState();
        state.SetLayout(itemsPerCategory);
        state.Tick(1, true, true, default, false);
        Assert.IsTrue(state.IsOpen);
        return state;
    }

    private static DecorBuildStep Tick(DecorBuildState state, int frame, DecorBuildInput input = default,
        bool toggle = false, bool carrying = false) =>
        state.Tick(frame, false, toggle, input, carrying);

    // ── Step 0: the existing way ──────────────────────────────────────────────

    [Test]
    public void Existing_ArrowsSelectInTheFrameAfterOpening()
    {
        DecorBuildState state = OpenState(3, 2);
        Assert.IsFalse(Tick(state, 1, new DecorBuildInput(itemStep: 1)).selectionChanged, "the opening frame is locked");
        Assert.IsTrue(Tick(state, 2, new DecorBuildInput(itemStep: 1)).selectionChanged);
        Assert.AreEqual(1, state.Item);
        Assert.IsTrue(Tick(state, 3, new DecorBuildInput(categoryStep: 1)).selectionChanged);
        Assert.AreEqual(1, state.Category);
    }

    [Test]
    public void Existing_APieceWithoutStockStaysSelected()
    {
        DecorBuildState state = OpenState(3);
        Tick(state, 2, new DecorBuildInput(itemStep: 1));
        for (int frame = 3; frame < 10; frame++) Tick(state, frame);
        Assert.AreEqual(1, state.Item, "the state never jumps back on its own (stock is only checked by SelectAvailable)");
    }

    [Test]
    public void Reopen_KeepsTheLastSelectedPieceWhenItHasStock()
    {
        DecorBuildState state = OpenState(3, 2);
        Tick(state, 2, new DecorBuildInput(categoryStep: 1));
        Tick(state, 3, new DecorBuildInput(itemStep: 1));
        Tick(state, 4, toggle: true);
        Assert.IsFalse(state.IsOpen);

        state.Tick(6, true, true, default, false);
        Assert.IsTrue(state.SelectAvailable((c, i) => true));
        Assert.AreEqual(1, state.Category);
        Assert.AreEqual(1, state.Item);
    }

    [Test]
    public void Reopen_WithoutStockMovesToTheNextAvailablePiece()
    {
        DecorBuildState state = OpenState(3, 2);
        Tick(state, 2, new DecorBuildInput(itemStep: 1));
        Tick(state, 3, toggle: true);
        state.Tick(5, true, true, default, false);
        Assert.IsTrue(state.SelectAvailable((c, i) => c == 1 && i == 0));
        Assert.AreEqual(1, state.Category);
        Assert.AreEqual(0, state.Item);
    }

    // ── 1–9 and Shift + wheel ─────────────────────────────────────────────────

    [Test]
    public void Number_SelectsTheNthPieceOfTheCategory_OutsideNothing()
    {
        DecorBuildState state = OpenState(4, 2);
        Assert.IsTrue(Tick(state, 2, new DecorBuildInput(itemNumber: 3)).selectionChanged);
        Assert.AreEqual(2, state.Item);
        Assert.IsFalse(Tick(state, 3, new DecorBuildInput(itemNumber: 5)).selectionChanged, "only 4 pieces");
        Assert.AreEqual(2, state.Item);
        Assert.IsFalse(Tick(state, 4, new DecorBuildInput(itemNumber: 3)).selectionChanged, "already selected");
        Assert.IsFalse(Tick(state, 5).selectionChanged, "0 = no number key");
        Assert.AreEqual(0, state.Category);
    }

    [Test]
    public void Number_OnlyWhilePlacing_NotWhileCarrying()
    {
        DecorBuildState state = OpenState(4);
        Assert.IsFalse(Tick(state, 2, new DecorBuildInput(itemNumber: 2), carrying: true).selectionChanged);
        state.SetSubMode(DecorBuildSubMode.Edit);
        Assert.IsFalse(Tick(state, 3, new DecorBuildInput(itemNumber: 2)).selectionChanged);
        Assert.AreEqual(0, state.Item);
    }

    [Test]
    public void Wheel_WithShiftStepsThePiece_WithoutShiftZooms()
    {
        Assert.AreEqual(-1, DecorBuildInput.WheelItemStep(1f, true), "wheel up = previous");
        Assert.AreEqual(1, DecorBuildInput.WheelItemStep(-1f, true));
        Assert.AreEqual(0, DecorBuildInput.WheelItemStep(1f, false));
        Assert.AreEqual(0, DecorBuildInput.WheelItemStep(0f, true));
        Assert.AreEqual(0f, DecorBuildInput.WheelZoom(1f, true), "Shift + wheel does not zoom");
        Assert.AreEqual(-2f, DecorBuildInput.WheelZoom(-2f, false));
    }

    [Test]
    public void Wheel_StepReachesTheStateAsItemStep()
    {
        DecorBuildState state = OpenState(3);
        Tick(state, 2, new DecorBuildInput(itemStep: DecorBuildInput.WheelItemStep(-1f, true)));
        Assert.AreEqual(1, state.Item);
    }

    // ── Picking state (Tab) ───────────────────────────────────────────────────

    [Test]
    public void Tab_StartsPickingOnlyWhilePlacing()
    {
        DecorBuildState state = OpenState(3);
        Assert.IsFalse(Tick(state, 1, new DecorBuildInput(pickToggle: true)).pickingChanged, "opening frame");
        Assert.IsFalse(Tick(state, 2, new DecorBuildInput(pickToggle: true), carrying: true).pickingChanged,
            "not while carrying");
        state.SetSubMode(DecorBuildSubMode.Edit);
        Assert.IsFalse(Tick(state, 3, new DecorBuildInput(pickToggle: true)).pickingChanged, "not while editing");
        state.SetSubMode(DecorBuildSubMode.Place);
        Assert.IsTrue(Tick(state, 4, new DecorBuildInput(pickToggle: true)).pickingChanged);
        Assert.IsTrue(state.IsPicking);
    }

    [Test]
    public void Escape_EndsOnlyThePickingState_AndStaysWithTheMode()
    {
        DecorBuildState state = OpenState(3);
        Tick(state, 2, new DecorBuildInput(pickToggle: true));
        DecorBuildStep step = Tick(state, 3, new DecorBuildInput(close: true));
        Assert.AreEqual(DecorBuildTransition.None, step.transition);
        Assert.IsTrue(step.pickingChanged);
        Assert.IsFalse(state.IsPicking);
        Assert.IsTrue(state.IsOpen, "Esc does not close the mode while picking");
        Assert.IsTrue(state.HoldsEscape(3), "no pause menu in that frame");
        Assert.IsTrue(state.HoldsWorldInput(3));
        Assert.IsFalse(state.HoldsWorldInput(4));
        Assert.AreEqual(DecorBuildTransition.Closed, Tick(state, 4, new DecorBuildInput(close: true)).transition,
            "the next Esc closes");
    }

    [Test]
    public void TabAndRightClick_EndPicking_BClosesTheMode()
    {
        DecorBuildState state = OpenState(3);
        Tick(state, 2, new DecorBuildInput(pickToggle: true));
        Assert.IsTrue(Tick(state, 3, new DecorBuildInput(pickToggle: true)).pickingChanged);
        Assert.IsFalse(state.IsPicking);
        Tick(state, 4, new DecorBuildInput(pickToggle: true));
        Assert.IsTrue(Tick(state, 5, new DecorBuildInput(pickCancel: true)).pickingChanged);
        Assert.IsFalse(state.IsPicking);

        Tick(state, 6, new DecorBuildInput(pickToggle: true));
        Assert.AreEqual(DecorBuildTransition.Closed, Tick(state, 7, toggle: true).transition);
        Assert.IsFalse(state.IsPicking);
        state.Tick(9, true, true, default, false);
        Assert.IsFalse(state.IsPicking, "reopens without picking");
    }

    [Test]
    public void Picking_HoldsTheWorld_NoPlacingNoSubModeSwitch_KeysStillSelect()
    {
        DecorBuildState state = OpenState(3, 2);
        Tick(state, 2, new DecorBuildInput(pickToggle: true));
        Assert.IsTrue(state.HoldsWorldInput(2));
        Assert.IsTrue(state.HoldsWorldInput(3), "Space / left click / camera wait while picking");

        DecorBuildStep step = Tick(state, 3, new DecorBuildInput(confirm: true, editToggle: true, itemStep: 1));
        Assert.IsFalse(step.subModeChanged, "G waits");
        Assert.AreEqual(DecorBuildSubMode.Place, state.SubMode);
        Assert.IsTrue(step.selectionChanged);
        Assert.AreEqual(1, state.Item);
        Tick(state, 4, new DecorBuildInput(categoryStep: 1));
        Assert.AreEqual(1, state.Category);
        Tick(state, 5, new DecorBuildInput(itemNumber: 2));
        Assert.AreEqual(1, state.Item);
        Assert.IsTrue(state.IsPicking);
    }

    [Test]
    public void ClickOnAPiece_SelectsAndEndsPicking_WorldHeldInThatFrame()
    {
        DecorBuildState state = OpenState(3);
        Assert.IsFalse(state.ClickItem(2, 2), "no clicks without the picking state");
        Assert.AreEqual(0, state.Item);

        Tick(state, 3, new DecorBuildInput(pickToggle: true));
        Assert.IsTrue(state.ClickItem(5, 2));
        Assert.AreEqual(2, state.Item);
        Assert.IsFalse(state.IsPicking);
        Assert.IsTrue(state.HoldsWorldInput(5), "the click is also this frame's left click: no placing");
        Assert.IsFalse(state.HoldsWorldInput(6));
    }

    [Test]
    public void ClickOnTheSelectedPiece_StillEndsPicking()
    {
        DecorBuildState state = OpenState(3);
        Tick(state, 2, new DecorBuildInput(pickToggle: true));
        Assert.IsFalse(state.ClickItem(3, 0));
        Assert.IsFalse(state.IsPicking);
    }

    [Test]
    public void ClickOnACategory_ShowsItsFirstPiece_KeepsPicking()
    {
        DecorBuildState state = OpenState(3, 2);
        Assert.IsFalse(state.ClickCategory(1), "only while picking");
        Tick(state, 2, new DecorBuildInput(pickToggle: true));
        Tick(state, 3, new DecorBuildInput(itemStep: 1));
        Assert.IsTrue(state.ClickCategory(1));
        Assert.AreEqual(1, state.Category);
        Assert.AreEqual(0, state.Item);
        Assert.IsTrue(state.IsPicking);
        Assert.IsFalse(state.ClickCategory(5));
    }

    [Test]
    public void SubModeChange_EndsPicking()
    {
        DecorBuildState state = OpenState(3);
        Tick(state, 2, new DecorBuildInput(pickToggle: true));
        state.SetSubMode(DecorBuildSubMode.Edit);
        Assert.IsFalse(state.IsPicking);
    }

    [Test]
    public void Cursor_FreeOnlyWhilePicking_InTheBuildMode()
    {
        DecorBuildState state = OpenState(3);
        Assert.IsTrue(CursorLockDirector.WantsLock(false, state, true), "build mode keeps it locked");
        Tick(state, 2, new DecorBuildInput(pickToggle: true));
        Assert.IsFalse(CursorLockDirector.WantsLock(false, state, true), "picking frees it");
        Tick(state, 3, new DecorBuildInput(pickToggle: true));
        Assert.IsTrue(CursorLockDirector.WantsLock(false, state, true));
        Assert.IsFalse(CursorLockDirector.WantsLock(false, state, false), "not focused");
        Assert.IsTrue(CursorLockDirector.WantsLock(true, null, true));
        Assert.IsFalse(CursorLockDirector.WantsLock(false, null, true));
    }

    // ── Presenter: hints, hover, tabs ─────────────────────────────────────────

    private sealed class View : IDecorBuildHudView
    {
#pragma warning disable 67
        public event Action<int> OnItemClicked;
        public event Action<int> OnItemHovered;
        public event Action<int> OnCategoryClicked;
#pragma warning restore 67
        public IReadOnlyList<DecorKeyHint> Hints;
        public string Title, Detail;
        public bool Picking;
        public int PickingCalls;
        public readonly List<DecorBuildCategoryLine> Tabs = new List<DecorBuildCategoryLine>();
        public int TabIndex = -1;

        public void SetVisible(bool visible) { }
        public void SetMode(DecorBuildSubMode mode) { }
        public void SetCategories(IReadOnlyList<string> names, int selectedIndex) { }
        public void SetItems(IReadOnlyList<DecorBuildItemLine> items, int selectedIndex) { }
        public void SetSelection(string title, string detail) { Title = title; Detail = detail; }
        public void SetKeyHints(IReadOnlyList<DecorKeyHint> hints) => Hints = hints;
        public void SetStatus(string text, bool warning) { }
        public void SetHabitatHint(string text, bool fulfilled) { }

        public void SetCategoryTabs(IReadOnlyList<DecorBuildCategoryLine> categories, int selectedIndex)
        {
            Tabs.Clear();
            Tabs.AddRange(categories);
            TabIndex = selectedIndex;
        }

        public void SetPicking(bool picking)
        {
            PickingCalls++;
            Picking = picking;
        }
    }

    private static DecorCoralCatalog.Entry Entry(string id, string category, string name) =>
        new DecorCoralCatalog.Entry { id = id, category = category, displayName = name };

    private static List<DecorCategory> Categories() => DecorCoralCatalog.GroupByCategory(new[]
    {
        Entry("pilz", DecorCoralCatalog.StonyCorals, "Pilzkoralle"),
        Entry("hirn", DecorCoralCatalog.StonyCorals, "Gehirnkoralle"),
        Entry("weich", DecorCoralCatalog.SoftCorals, "Weichkoralle I"),
    }, _ => true);

    private static DecorBuildState Open(List<DecorCategory> categories) =>
        OpenState(categories.ConvertAll(c => c.Entries.Count).ToArray());

    private static readonly DecorBuildHudInfo Info = new DecorBuildHudInfo(1f, false, false, DecorBuildStatus.Ok);

    private static bool HasHint(IEnumerable<DecorKeyHint> hints, string keys, string labelStart)
    {
        foreach (DecorKeyHint hint in hints)
            if (hint.Keys == keys && hint.Label.StartsWith(labelStart, StringComparison.Ordinal)) return true;
        return false;
    }

    [Test]
    public void PlaceHints_NamePieceCategoryAndPicking()
    {
        DecorKeyHint[] hints = DecorBuildHudPresenter.PlaceHints;
        Assert.IsTrue(HasHint(hints, "← / →", "Stück"));
        Assert.IsTrue(HasHint(hints, "↑ / ↓", "Kategorie"));
        Assert.IsTrue(HasHint(hints, "Tab", "Auswahl"));
        Assert.IsTrue(HasHint(hints, "1-9", "Stück"));
        CollectionAssert.AreEqual(new[] { "←", "→" }, KeyCapText.Split("← / →"), "drawn as arrow caps");
        CollectionAssert.AreEqual(new[] { "1-9" }, KeyCapText.Split("1-9"));
        Assert.IsTrue(KeyCapText.TryGetArrowAngle("↓", out _));
        Assert.LessOrEqual(hints.Length, 16, "at most four rows of four columns");
    }

    [Test]
    public void Presenter_PickingShowsItsHintsAndHighlight()
    {
        var view = new View();
        List<DecorCategory> categories = Categories();
        var presenter = new DecorBuildHudPresenter(view, new DecorCoralService(), categories, () => 0f);
        DecorBuildState state = Open(categories);

        presenter.Tick(state, Info);
        Assert.AreSame(DecorBuildHudPresenter.PlaceHints, view.Hints);
        Assert.IsFalse(view.Picking);

        Tick(state, 2, new DecorBuildInput(pickToggle: true));
        presenter.Tick(state, Info);
        Assert.IsTrue(view.Picking);
        Assert.AreSame(DecorBuildHudPresenter.PickHints, view.Hints);

        Tick(state, 3, new DecorBuildInput(close: true));
        presenter.Tick(state, Info);
        Assert.IsFalse(view.Picking);
        Assert.AreSame(DecorBuildHudPresenter.PlaceHints, view.Hints);
        presenter.Dispose();
    }

    [Test]
    public void Presenter_HoverShowsNameAndStock_WithoutChangingTheSelection()
    {
        var view = new View();
        var decor = new DecorCoralService();
        decor.Add("hirn", 2);
        List<DecorCategory> categories = Categories();
        var presenter = new DecorBuildHudPresenter(view, decor, categories, () => 0f);
        DecorBuildState state = Open(categories);
        state.Select(1, 0);
        Tick(state, 2, new DecorBuildInput(pickToggle: true));
        presenter.Tick(state, Info);
        Assert.AreEqual("Pilzkoralle", view.Title);

        presenter.SetHoveredItem(1);
        presenter.Tick(state, Info);
        Assert.AreEqual("Gehirnkoralle", view.Title);
        Assert.AreEqual(DecorBuildHudPresenter.StockDetail(2), view.Detail);
        Assert.AreEqual(1, state.Category);
        Assert.AreEqual(0, state.Item, "hover never selects");

        presenter.SetHoveredItem(-1);
        presenter.Tick(state, Info);
        Assert.AreEqual("Pilzkoralle", view.Title, "leaving the pieces shows the selection again");

        presenter.SetHoveredItem(1);
        Tick(state, 3, new DecorBuildInput(pickToggle: true));
        presenter.Tick(state, Info);
        Assert.AreEqual("Pilzkoralle", view.Title, "hover counts only while picking");
        presenter.Dispose();
    }

    [Test]
    public void Presenter_TabsShowNamesAndPiecesWithStock()
    {
        var view = new View();
        var decor = new DecorCoralService();
        decor.Add("hirn", 2);
        List<DecorCategory> categories = Categories();
        var presenter = new DecorBuildHudPresenter(view, decor, categories, () => 0f);
        DecorBuildState state = Open(categories);
        presenter.Tick(state, Info);

        Assert.AreEqual(2, view.Tabs.Count);
        Assert.AreEqual(DecorCoralCatalog.SoftCorals, view.Tabs[0].Name);
        Assert.AreEqual(0, view.Tabs[0].Available);
        Assert.AreEqual(1, view.Tabs[1].Available);
        Assert.AreEqual(0, view.TabIndex);

        decor.Add("pilz", 1);
        state.Select(1, 1);
        presenter.Tick(state, Info);
        Assert.AreEqual(2, view.Tabs[1].Available);
        Assert.AreEqual(1, view.TabIndex);
        presenter.Dispose();
    }

    [Test]
    public void StockDetail_ReadsInGerman()
    {
        Assert.AreEqual("×3 im Lager", DecorBuildHudPresenter.StockDetail(3));
        Assert.AreEqual("nicht im Lager", DecorBuildHudPresenter.StockDetail(0));
    }

    // ── Strip window scrolling ────────────────────────────────────────────────

    [Test]
    public void StripScroll_MovesTheWindowWithinTheEnds()
    {
        SlotStripWindow window = SlotStripWindow.Scroll(10, 4, 2, 3);
        Assert.AreEqual(5, window.First);
        Assert.AreEqual(4, window.Count);
        Assert.AreEqual(6, SlotStripWindow.Scroll(10, 4, 5, 9).First, "never past the end");
        Assert.AreEqual(0, SlotStripWindow.Scroll(10, 4, 2, -9).First, "never before the start");
        Assert.AreEqual(0, SlotStripWindow.Scroll(3, 4, 0, 1).First, "all fit: nothing to scroll");
        Assert.AreEqual(0, SlotStripWindow.Scroll(0, 4, 0, 1).Count);
    }

    [Test]
    public void StripScroll_SelectionMayLeaveTheWindow_FollowBringsItBack()
    {
        SlotStripWindow scrolled = SlotStripWindow.Scroll(10, 4, 0, 5);
        Assert.IsFalse(scrolled.Contains(1));
        Assert.IsTrue(SlotStripWindow.Follow(10, 4, 1, scrolled.First).Contains(1));
    }
}
