using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class DecorEditTests
{
    private static readonly Vector3 OldPosition = new Vector3(10f, 2f, 20f);
    private static readonly Vector3 NewPosition = new Vector3(15f, 3f, 25f);

    private static DecorCoralService ServiceWithOnePlaced(out DecorPlacement placed)
    {
        var decor = new DecorCoralService();
        decor.Add("weich_3", 2);
        placed = decor.TryPlace("weich_3", OldPosition, Quaternion.identity, 1f);
        return decor;
    }

    private static DecorSaveData SavedOnly(DecorCoralService decor)
    {
        var data = new SaveGameData();
        decor.Capture(data);
        Assert.AreEqual(1, data.decorPlaced.Count);
        return data.decorPlaced[0];
    }

    // ── IDecorCoralService.Move ───────────────────────────────────────────────

    [Test]
    public void Move_KeepsHandleAndStock_NoDuplicate()
    {
        DecorCoralService decor = ServiceWithOnePlaced(out DecorPlacement placed);
        DecorPlacement moved = null;
        int countEvents = 0, placedEvents = 0, removedEvents = 0;
        decor.OnDecorMoved += p => moved = p;
        decor.OnDecorCountChanged += (_, __) => countEvents++;
        decor.OnDecorPlaced += _ => placedEvents++;
        decor.OnDecorRemoved += _ => removedEvents++;

        DecorPlacement result = decor.Move(placed, NewPosition, new Quaternion(0f, 0.7071068f, 0f, 0.7071068f), 2f);

        Assert.AreSame(result, moved);
        Assert.AreEqual(placed.Handle, result.Handle);
        Assert.AreEqual(placed.Id, result.Id);
        Assert.AreEqual(NewPosition, result.Position);
        Assert.AreEqual(2f, result.Scale);
        Assert.AreEqual(1, decor.Placements.Count);
        Assert.AreSame(result, decor.Find(placed.Handle));
        Assert.AreEqual(1, decor.GetCount("weich_3"), "stock untouched");
        Assert.AreEqual(1, decor.TotalCount);
        Assert.AreEqual(0, countEvents + placedEvents + removedEvents);
        Assert.AreEqual(NewPosition, SavedOnly(decor).position);
    }

    [Test]
    public void Move_UnknownOrStaleRecord_ReturnsNull()
    {
        DecorCoralService decor = ServiceWithOnePlaced(out DecorPlacement placed);
        Assert.IsNull(decor.Move(null, NewPosition, Quaternion.identity, 1f));
        decor.Move(placed, NewPosition, Quaternion.identity, 1f);
        Assert.IsNull(decor.Move(placed, OldPosition, Quaternion.identity, 1f), "the old record was replaced");
        Assert.AreEqual(1, decor.Placements.Count);
    }

    [Test]
    public void Move_ThenTakeBack_StockComesBackOnce()
    {
        DecorCoralService decor = ServiceWithOnePlaced(out DecorPlacement placed);
        DecorPlacement moved = decor.Move(placed, NewPosition, Quaternion.identity, 1f);
        Assert.IsTrue(decor.TakeBack(moved));
        Assert.IsFalse(decor.TakeBack(moved));
        Assert.AreEqual(2, decor.GetCount("weich_3"));
        Assert.AreEqual(0, decor.Placements.Count);
        Assert.AreEqual(2, decor.GetCrafted("weich_3"), "taking back is no crafting");
    }

    // ── DecorCarry ────────────────────────────────────────────────────────────

    [Test]
    public void Carry_WhileCarried_ServiceAndSaveKeepTheOldPlace()
    {
        DecorCoralService decor = ServiceWithOnePlaced(out DecorPlacement placed);
        var carry = new DecorCarry(decor);

        Assert.IsTrue(carry.Begin(placed));
        Assert.IsTrue(carry.IsCarrying);
        Assert.AreEqual(1, decor.GetCount("weich_3"), "picking up spends nothing and returns nothing");
        Assert.AreSame(placed, decor.Find(placed.Handle));
        Assert.AreEqual(OldPosition, SavedOnly(decor).position, "a save while carrying has it at the old place");
    }

    [Test]
    public void Carry_Cancel_LeavesEverything()
    {
        DecorCoralService decor = ServiceWithOnePlaced(out DecorPlacement placed);
        var carry = new DecorCarry(decor);
        carry.Begin(placed);

        Assert.AreSame(placed, carry.Cancel());
        Assert.IsFalse(carry.IsCarrying);
        Assert.AreEqual(1, decor.Placements.Count);
        Assert.AreSame(placed, decor.Find(placed.Handle));
        Assert.AreEqual(1, decor.GetCount("weich_3"));
        Assert.IsNull(carry.Cancel(), "nothing carried any more");
    }

    [Test]
    public void Carry_Commit_MovesWithoutDuplicateOrLoss()
    {
        DecorCoralService decor = ServiceWithOnePlaced(out DecorPlacement placed);
        var carry = new DecorCarry(decor);
        carry.Begin(placed);

        DecorPlacement moved = carry.Commit(NewPosition, new Quaternion(0.1736482f, 0f, 0f, 0.9848078f), 3f);

        Assert.IsNotNull(moved);
        Assert.IsFalse(carry.IsCarrying);
        Assert.AreEqual(1, decor.Placements.Count);
        Assert.AreEqual(1, decor.GetCount("weich_3"));
        Assert.AreEqual(1, decor.TotalCount);
        DecorSaveData saved = SavedOnly(decor);
        Assert.AreEqual(NewPosition, saved.position);
        Assert.AreEqual(3f, saved.scale);
    }

    [Test]
    public void Carry_Begin_RejectsSecondPieceForeignRecordAndNull()
    {
        DecorCoralService decor = ServiceWithOnePlaced(out DecorPlacement placed);
        DecorPlacement other = decor.TryPlace("weich_3", NewPosition, Quaternion.identity, 1f);
        var carry = new DecorCarry(decor);

        Assert.IsFalse(carry.Begin(null));
        Assert.IsFalse(carry.Begin(new DecorPlacement(999, "weich_3", OldPosition, Quaternion.identity, 1f)));
        Assert.IsTrue(carry.Begin(placed));
        Assert.IsFalse(carry.Begin(other), "one piece at a time");
        Assert.AreSame(placed, carry.Carried);
    }

    [Test]
    public void Carry_RecordGoneMeanwhile_CommitEndsWithoutStockChange()
    {
        DecorCoralService decor = ServiceWithOnePlaced(out DecorPlacement placed);
        var carry = new DecorCarry(decor);
        carry.Begin(placed);
        decor.Restore(new SaveGameData());

        Assert.IsNull(carry.Commit(NewPosition, Quaternion.identity, 1f));
        Assert.IsFalse(carry.IsCarrying);
        Assert.AreEqual(0, decor.Placements.Count);
        Assert.AreEqual(0, decor.TotalCount);
    }

    // ── DecorPick ─────────────────────────────────────────────────────────────

    private static int Pick(params DecorRayHit[] hits) => DecorPick.Select(hits, hits.Length);

    [Test]
    public void Pick_NearestDecor_IgnoresOtherHits()
    {
        Assert.AreEqual(7, Pick(
            new DecorRayHit(12f, 9, false),
            new DecorRayHit(3f, DecorPick.NoDecor, false),
            new DecorRayHit(8f, 7, false),
            new DecorRayHit(30f, DecorPick.NoDecor, true)));
    }

    [Test]
    public void Pick_TerrainInFront_Blocks()
    {
        Assert.AreEqual(DecorPick.NoDecor, Pick(new DecorRayHit(10f, 4, false), new DecorRayHit(6f, DecorPick.NoDecor, true)));
    }

    [Test]
    public void Pick_DecorTouchingTheGround_StillCounts()
    {
        Assert.AreEqual(4, Pick(new DecorRayHit(6f, DecorPick.NoDecor, true), new DecorRayHit(6f, 4, false)));
    }

    [Test]
    public void Pick_NothingOrOnlyOthers_IsNoDecor()
    {
        Assert.AreEqual(DecorPick.NoDecor, Pick());
        Assert.AreEqual(DecorPick.NoDecor, Pick(new DecorRayHit(2f, DecorPick.NoDecor, false)));
        Assert.AreEqual(DecorPick.NoDecor, DecorPick.Select(null, 3));
    }

    [Test]
    public void Pick_OnlyTheFirstCountHitsCount()
    {
        var hits = new List<DecorRayHit> { new DecorRayHit(9f, 1, false), new DecorRayHit(2f, 2, false) };
        Assert.AreEqual(1, DecorPick.Select(hits, 1), "the buffer beyond count is stale");
        Assert.AreEqual(2, DecorPick.Select(hits, 5));
    }

    // ── HUD presenter: edit target + lasting warnings ─────────────────────────

    private sealed class RecordingView : IDecorBuildHudView
    {
#pragma warning disable 67
        public event System.Action<int> OnItemClicked;
        public event System.Action<int> OnItemHovered;
        public event System.Action<int> OnCategoryClicked;
#pragma warning restore 67
        public void SetCategoryTabs(IReadOnlyList<DecorBuildCategoryLine> categories, int selectedIndex) { }
        public void SetPicking(bool picking) { }
        public void SetHabitatHint(string text, bool fulfilled) { }
        public string Title, Detail, Status;
        public int StatusCalls;
        public void SetVisible(bool visible) { }
        public void SetMode(DecorBuildSubMode mode) { }
        public void SetCategories(IReadOnlyList<string> names, int selectedIndex) { }
        public void SetItems(IReadOnlyList<DecorBuildItemLine> items, int selectedIndex) { }
        public void SetSelection(string title, string detail) { Title = title; Detail = detail; }
        public void SetKeyHints(IReadOnlyList<DecorKeyHint> hints) { }
        public void SetStatus(string text, bool warning) { StatusCalls++; Status = text; }
    }

    private static List<DecorCategory> Categories() => DecorCoralCatalog.GroupByCategory(new[]
    {
        new DecorCoralCatalog.Entry { id = "weich_3", displayName = "Weichkoralle III", category = DecorCoralCatalog.SoftCorals },
    }, _ => true);

    private static DecorBuildState Open(List<DecorCategory> categories)
    {
        var state = new DecorBuildState();
        state.SetLayout(categories.ConvertAll(c => c.Entries.Count));
        state.Tick(1, true, true, default, false);
        return state;
    }

    [Test]
    public void Hud_EditTarget_ShowsNameAndKeys()
    {
        var view = new RecordingView();
        List<DecorCategory> categories = Categories();
        var presenter = new DecorBuildHudPresenter(view, new DecorCoralService(), categories, () => 0f);
        DecorBuildState state = Open(categories);
        state.SetSubMode(DecorBuildSubMode.Edit);

        presenter.Tick(state, new DecorBuildHudInfo(1f, false, false, DecorBuildStatus.Ok));
        Assert.AreEqual(DecorBuildHudPresenter.EditTitle, view.Title);

        presenter.Tick(state, new DecorBuildHudInfo(1f, false, false, DecorBuildStatus.Ok, "Weichkoralle III"));
        Assert.AreEqual("Weichkoralle III", view.Title);
        Assert.AreEqual(DecorBuildHudPresenter.EditTargetDetail, view.Detail);

        presenter.Tick(state, new DecorBuildHudInfo(1f, false, false, DecorBuildStatus.Ok));
        Assert.AreEqual(DecorBuildHudPresenter.EditTitle, view.Title, "aiming away clears the target");
        presenter.Dispose();
    }

    [Test]
    public void Hud_LastingWarning_IsSentAgainBeforeTheViewFadesIt()
    {
        var view = new RecordingView();
        float now = 0f;
        List<DecorCategory> categories = Categories();
        var presenter = new DecorBuildHudPresenter(view, new DecorCoralService(), categories, () => now);
        DecorBuildState state = Open(categories);
        var blocked = new DecorBuildHudInfo(1f, false, false, DecorBuildStatus.Blocked);

        presenter.Tick(state, blocked);
        int calls = view.StatusCalls;
        now = DecorBuildHudPresenter.WarningRefreshSeconds * 0.5f;
        presenter.Tick(state, blocked);
        Assert.AreEqual(calls, view.StatusCalls, "not every frame");
        now = DecorBuildHudPresenter.WarningRefreshSeconds + 0.01f;
        presenter.Tick(state, blocked);
        Assert.AreEqual(calls + 1, view.StatusCalls);
        Assert.AreEqual(DecorBuildHudPresenter.BlockedText, view.Status);

        presenter.Tick(state, new DecorBuildHudInfo(1f, false, false, DecorBuildStatus.Ok));
        calls = view.StatusCalls;
        now += 10f;
        presenter.Tick(state, new DecorBuildHudInfo(1f, false, false, DecorBuildStatus.Ok));
        Assert.AreEqual(calls, view.StatusCalls, "an empty status is not repeated");
        presenter.Dispose();
    }
}
