using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// Decor build mode: rotation around fixed axes (DecorBuildRotation), the mode's rules (DecorBuildState), moving the
// target (DecorBuildMath), the HUD presenter and the catalog categories.
public class DecorBuildModeTests
{
    private const float Eps = 1e-3f;

    private static Quaternion[] PreRotations() => new[]
    {
        Quaternion.identity,
        Quaternion.Euler(0f, 90f, 0f),
        Quaternion.Euler(35f, 120f, -20f),
        Quaternion.Euler(-70f, 10f, 80f),
    };

    private static readonly Vector3[] Views =
    {
        Vector3.forward,
        Vector3.right,
        new Vector3(-1f, -0.6f, 1f),
    };

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z).normalized;

    private static Quaternion Apply(Quaternion q, DecorRotateAxis axis, float degrees, Vector3 view) =>
        DecorBuildRotation.Apply(q, axis, degrees, view, Vector3.up, false);

    // ── Rotation ──────────────────────────────────────────────────────────────

    [Test]
    public void Rotation_EveryKeyTurnsAroundTheSameWorldAxis_WhateverThePreRotation()
    {
        foreach (Vector3 view in Views)
        {
            Vector3 forward = Flat(view);
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            var expected = new Dictionary<DecorRotateAxis, Vector3>
            {
                { DecorRotateAxis.Yaw, Vector3.up },
                { DecorRotateAxis.Pitch, right },
                { DecorRotateAxis.Roll, -forward },
            };
            foreach (Quaternion pre in PreRotations())
            foreach (KeyValuePair<DecorRotateAxis, Vector3> pair in expected)
            {
                Quaternion turned = Apply(pre, pair.Key, 25f, view);
                Quaternion delta = turned * Quaternion.Inverse(pre);
                Assert.AreEqual(0f, Quaternion.Angle(delta, Quaternion.AngleAxis(25f, pair.Value)), 0.05f,
                    $"{pair.Key} from {pre.eulerAngles} seen along {view}");
            }
        }
    }

    [Test]
    public void Rotation_PitchTipsTheTopAwayFromTheCamera()
    {
        foreach (Vector3 view in Views)
        {
            Vector3 up = Apply(Quaternion.identity, DecorRotateAxis.Pitch, 30f, view) * Vector3.up;
            Assert.Greater(Vector3.Dot(up, Flat(view)), 0.4f, $"R tips away along {view}");
            Vector3 back = Apply(Quaternion.identity, DecorRotateAxis.Pitch, -30f, view) * Vector3.up;
            Assert.Less(Vector3.Dot(back, Flat(view)), -0.4f, "F tips towards the camera");
        }
    }

    [Test]
    public void Rotation_RollTipsTheTopToTheRight_YawTurnsClockwise()
    {
        foreach (Vector3 view in Views)
        {
            Vector3 right = Vector3.Cross(Vector3.up, Flat(view));
            Vector3 up = Apply(Quaternion.identity, DecorRotateAxis.Roll, 30f, view) * Vector3.up;
            Assert.Greater(Vector3.Dot(up, right), 0.4f, $"C rolls to the right seen along {view}");
            Assert.AreEqual(0f, Vector3.Dot(up, Flat(view)), Eps, "rolling never tips along the view");
        }
        Vector3 front = Apply(Quaternion.identity, DecorRotateAxis.Yaw, 90f, Vector3.forward) * Vector3.forward;
        Assert.AreEqual(1f, front.x, Eps, "E turns clockwise seen from above");
    }

    [Test]
    public void Rotation_OrderMatters_EachAsExpected()
    {
        Vector3 view = Vector3.forward;
        Quaternion yawThenPitch = Apply(Apply(Quaternion.identity, DecorRotateAxis.Yaw, 90f, view), DecorRotateAxis.Pitch, 90f, view);
        Quaternion pitchThenYaw = Apply(Apply(Quaternion.identity, DecorRotateAxis.Pitch, 90f, view), DecorRotateAxis.Yaw, 90f, view);
        Assert.Greater(Quaternion.Angle(yawThenPitch, pitchThenYaw), 10f);
        Assert.AreEqual(0f, Quaternion.Angle(yawThenPitch,
            Quaternion.AngleAxis(90f, Vector3.right) * Quaternion.AngleAxis(90f, Vector3.up)), 0.05f);
        Assert.AreEqual(0f, Quaternion.Angle(pitchThenYaw,
            Quaternion.AngleAxis(90f, Vector3.up) * Quaternion.AngleAxis(90f, Vector3.right)), 0.05f);
        // Q then R: the top still tips away from the camera, not along the decor's own turned axis.
        Assert.AreEqual(1f, (yawThenPitch * Vector3.up).z, Eps);
    }

    [Test]
    public void Rotation_HeldIsContinuous_FineSnapsFifteenDegreesPerPress()
    {
        Assert.AreEqual(DecorBuildRotation.DegreesPerSecond * 0.1f, DecorBuildRotation.Degrees(1f, 0, false, 0.1f), 1e-4f);
        Assert.AreEqual(15f, DecorBuildRotation.Degrees(1f, 1, true, 0.1f), 1e-4f);
        Assert.AreEqual(-15f, DecorBuildRotation.Degrees(-1f, -1, true, 0.1f), 1e-4f);
        Assert.AreEqual(0f, DecorBuildRotation.Degrees(1f, 0, true, 0.1f), 1e-4f, "holding with Shift does not keep turning");

        Quaternion q = Quaternion.identity;
        for (int i = 0; i < 6; i++) q = Apply(q, DecorRotateAxis.Pitch, DecorBuildRotation.Degrees(0f, 1, true, 0f), Vector3.forward);
        Assert.AreEqual(90f, Vector3.Angle(Vector3.up, q * Vector3.up), 0.05f);
    }

    [Test]
    public void Rotation_ResetIsUprightAndFacesTheCamera()
    {
        foreach (Vector3 view in Views)
        {
            Quaternion reset = DecorBuildRotation.Reset(view, Vector3.up, false);
            Assert.AreEqual(0f, Vector3.Angle(Vector3.up, reset * Vector3.up), 0.05f);
            Assert.AreEqual(0f, Vector3.Angle(-Flat(view), reset * Vector3.forward), 0.05f);
        }
    }

    [Test]
    public void Rotation_OnTheSlope_YawsAroundTheNormalAndResetsOntoIt()
    {
        Vector3 normal = new Vector3(0.4f, 1f, -0.2f).normalized;
        Quaternion reset = DecorBuildRotation.Reset(Vector3.forward, normal, true);
        Assert.AreEqual(0f, Vector3.Angle(normal, reset * Vector3.up), 0.05f);

        Quaternion turned = DecorBuildRotation.Apply(reset, DecorRotateAxis.Yaw, 70f, Vector3.forward, normal, true);
        Assert.AreEqual(0f, Vector3.Angle(normal, turned * Vector3.up), 0.05f, "yawing keeps the decor on the slope");
        Assert.AreEqual(70f, Vector3.Angle(reset * Vector3.forward, turned * Vector3.forward), 0.1f);

        Quaternion local = DecorBuildRotation.ToLocal(turned, normal, true);
        Assert.AreEqual(0f, Quaternion.Angle(turned, DecorBuildRotation.ToWorld(local, normal, true)), 0.05f);
        Assert.AreEqual(0f, Vector3.Angle(Vector3.up, DecorBuildRotation.ToWorld(local, normal, false) * Vector3.up), 0.05f,
            "align off: the same turn stands upright");
    }

    // ── State ─────────────────────────────────────────────────────────────────

    private static DecorBuildState Layout(params int[] items)
    {
        var state = new DecorBuildState();
        state.SetLayout(items);
        return state;
    }

    private static DecorBuildStep Tick(DecorBuildState state, int frame, bool toggle = false, bool movementFree = false,
        DecorBuildInput input = default, bool carrying = false) =>
        state.Tick(frame, movementFree, toggle, input, carrying);

    [Test]
    public void State_OpensOnlyWithFreeMovement()
    {
        DecorBuildState state = Layout(3);
        Assert.AreEqual(DecorBuildTransition.None, Tick(state, 1, toggle: true, movementFree: false).transition);
        Assert.IsFalse(state.IsOpen);
        bool? opened = null;
        state.OnOpenChanged += open => opened = open;
        Assert.AreEqual(DecorBuildTransition.Opened, Tick(state, 2, toggle: true, movementFree: true).transition);
        Assert.IsTrue(state.IsOpen);
        Assert.AreEqual(true, opened);
        Assert.AreEqual(DecorBuildSubMode.Place, state.SubMode);
    }

    [Test]
    public void State_EmptyCatalogOpensNothing()
    {
        DecorBuildState state = Layout();
        Assert.AreEqual(DecorBuildTransition.NothingToPlace, Tick(state, 1, toggle: true, movementFree: true).transition);
        Assert.IsFalse(state.IsOpen);
    }

    [Test]
    public void State_TheKeyThatOpenedOrClosedDoesNothingElseInThatFrame()
    {
        DecorBuildState state = Layout(3);
        Tick(state, 5, toggle: true, movementFree: true);
        Assert.AreEqual(DecorBuildTransition.None, Tick(state, 5, toggle: true).transition, "same frame: stays open");
        Assert.IsTrue(state.IsOpen);
        Assert.AreEqual(DecorBuildTransition.Closed, Tick(state, 6, toggle: true).transition);
        Assert.AreEqual(DecorBuildTransition.None, Tick(state, 6, toggle: true, movementFree: true).transition,
            "same frame: does not reopen");
        Assert.IsFalse(state.IsOpen);
    }

    [Test]
    public void State_EscapeClosesAndIsHeldUntilTheNextFrame()
    {
        DecorBuildState state = Layout(3);
        Tick(state, 1, toggle: true, movementFree: true);
        Assert.IsTrue(state.HoldsEscape(2));
        Assert.AreEqual(DecorBuildTransition.Closed, Tick(state, 3, input: new DecorBuildInput(close: true)).transition);
        Assert.IsFalse(state.IsOpen);
        Assert.IsTrue(state.HoldsEscape(3));
        Assert.IsFalse(state.HoldsEscape(4));
    }

    [Test]
    public void State_EscapeWhileCarryingCancelsTheCarryAndStaysOpen()
    {
        DecorBuildState state = Layout(3);
        Tick(state, 1, toggle: true, movementFree: true);
        Assert.AreEqual(DecorBuildTransition.CancelCarry,
            Tick(state, 2, input: new DecorBuildInput(close: true), carrying: true).transition);
        Assert.IsTrue(state.IsOpen);
        Assert.AreEqual(DecorBuildTransition.Closed, Tick(state, 3, toggle: true, carrying: true).transition,
            "B still closes (the controller puts the piece back)");
    }

    [Test]
    public void State_PiecesAndCategoriesWrap()
    {
        DecorBuildState state = Layout(3, 2);
        Tick(state, 1, toggle: true, movementFree: true);
        Assert.IsTrue(Tick(state, 2, input: new DecorBuildInput(itemStep: -1)).selectionChanged);
        Assert.AreEqual(2, state.Item);
        Tick(state, 3, input: new DecorBuildInput(itemStep: 1));
        Assert.AreEqual(0, state.Item);
        Assert.AreEqual(0, state.Category);

        Tick(state, 4, input: new DecorBuildInput(itemStep: 1));
        Tick(state, 5, input: new DecorBuildInput(categoryStep: -1));
        Assert.AreEqual(1, state.Category);
        Assert.AreEqual(0, state.Item, "a new category starts at its first piece");
        Tick(state, 6, input: new DecorBuildInput(itemStep: 1));
        Tick(state, 7, input: new DecorBuildInput(itemStep: 1));
        Assert.AreEqual(0, state.Item, "wraps inside the category");
        Tick(state, 8, input: new DecorBuildInput(categoryStep: 1));
        Assert.AreEqual(0, state.Category);
    }

    [Test]
    public void State_GSwitchesPlaceAndEdit_SelectionOnlyWhilePlacing()
    {
        DecorBuildState state = Layout(3);
        Tick(state, 1, toggle: true, movementFree: true);
        DecorBuildSubMode? changed = null;
        state.OnSubModeChanged += mode => changed = mode;

        Assert.IsTrue(Tick(state, 2, input: new DecorBuildInput(editToggle: true)).subModeChanged);
        Assert.AreEqual(DecorBuildSubMode.Edit, state.SubMode);
        Assert.AreEqual(DecorBuildSubMode.Edit, changed);
        Assert.IsFalse(Tick(state, 3, input: new DecorBuildInput(itemStep: 1)).selectionChanged);
        Assert.AreEqual(0, state.Item);

        Assert.IsFalse(Tick(state, 4, input: new DecorBuildInput(editToggle: true), carrying: true).subModeChanged,
            "no switch while carrying");
        Tick(state, 5, input: new DecorBuildInput(editToggle: true));
        Assert.AreEqual(DecorBuildSubMode.Place, state.SubMode);

        Tick(state, 6, input: new DecorBuildInput(editToggle: true));
        Tick(state, 7, toggle: true);
        Tick(state, 8, toggle: true, movementFree: true);
        Assert.AreEqual(DecorBuildSubMode.Place, state.SubMode, "reopens in Place");
    }

    [Test]
    public void State_SelectAvailableFindsTheNextPieceWithStock()
    {
        DecorBuildState state = Layout(3, 2);
        var stock = new HashSet<(int, int)> { (1, 1) };
        Assert.IsTrue(state.SelectAvailable((c, i) => stock.Contains((c, i))));
        Assert.AreEqual(1, state.Category);
        Assert.AreEqual(1, state.Item);

        stock.Clear();
        stock.Add((0, 0));
        Assert.IsTrue(state.SelectAvailable((c, i) => stock.Contains((c, i))), "wraps back to the first category");
        Assert.AreEqual(0, state.Category);
        Assert.AreEqual(0, state.Item);

        Assert.IsFalse(state.SelectAvailable((c, i) => false));
        Assert.AreEqual(0, state.Category, "nothing available: the selection stays");
    }

    // ── Moving ────────────────────────────────────────────────────────────────

    [Test]
    public void Move_IsRelativeToTheCameraYaw()
    {
        Vector3 a = DecorBuildMath.MoveTarget(Vector3.zero, new Vector2(0f, 1f), 0f, 5f, false, 1f, Vector3.zero, 60f);
        Assert.AreEqual(5f, a.z, Eps);
        Vector3 b = DecorBuildMath.MoveTarget(Vector3.zero, new Vector2(0f, 1f), 90f, 5f, false, 1f, Vector3.zero, 60f);
        Assert.AreEqual(5f, b.x, Eps);
        Vector3 c = DecorBuildMath.MoveTarget(Vector3.zero, new Vector2(1f, 0f), 0f, 5f, false, 1f, Vector3.zero, 60f);
        Assert.AreEqual(5f, c.x, Eps, "D moves to the camera's right");
        Vector3 d = DecorBuildMath.MoveTarget(Vector3.zero, new Vector2(1f, 1f), 0f, 5f, false, 1f, Vector3.zero, 60f);
        Assert.AreEqual(5f, new Vector2(d.x, d.z).magnitude, Eps, "diagonal is not faster");
    }

    [Test]
    public void Move_FineIsSlower_AndYIsKept()
    {
        Vector3 fine = DecorBuildMath.MoveTarget(new Vector3(0f, 7f, 0f), new Vector2(0f, 1f), 0f, 5f, true, 1f, Vector3.zero, 60f);
        Assert.AreEqual(5f * DecorBuildMath.FineFactor, fine.z, Eps);
        Assert.AreEqual(7f, fine.y, Eps);
    }

    [Test]
    public void Move_ClampedToSixtyMetresAroundThePlayer()
    {
        Assert.AreEqual(60f, DecorBuildMath.MaxDistanceFromPlayer, 1e-5f);
        var player = new Vector3(10f, -3f, 10f);
        Vector3 start = player + new Vector3(59f, 2f, 0f);
        Vector3 moved = DecorBuildMath.MoveTarget(start, new Vector2(1f, 0f), 0f, 50f, false, 1f, player, 60f);
        Assert.AreEqual(60f, new Vector2(moved.x - player.x, moved.z - player.z).magnitude, Eps);
        Assert.AreEqual(start.y, moved.y, Eps);
        Assert.IsTrue(DecorBuildMath.AtLimit(moved, player, 60f));
        Assert.IsFalse(DecorBuildMath.AtLimit(player + Vector3.right * 30f, player, 60f));
    }

    [Test]
    public void StartPoint_IsInFrontOfThePlayer()
    {
        Vector3 start = DecorBuildMath.StartPoint(Vector3.zero, 90f, 1f);
        Assert.AreEqual(1f + DecorBuildMath.StartDistance, start.x, Eps);
        Assert.AreEqual(0f, start.z, Eps);
    }

    [Test]
    public void Orbit_ZoomPitchAndDistanceStayInRange()
    {
        Assert.AreEqual(DecorBuildMath.MaxZoom, DecorBuildMath.StepZoom(1f, -100f), 1e-5f);
        Assert.AreEqual(DecorBuildMath.MinZoom, DecorBuildMath.StepZoom(1f, 100f), 1e-5f);
        Assert.AreEqual(DecorBuildMath.MaxPitch, DecorBuildMath.ClampPitch(170f), 1e-5f);
        Assert.AreEqual(DecorBuildMath.MinPitch, DecorBuildMath.ClampPitch(-40f), 1e-5f);
        Assert.Greater(DecorBuildMath.OrbitDistance(5f, 1f), DecorBuildMath.OrbitDistance(0.5f, 1f));
        Assert.Greater(DecorBuildMath.OrbitDistance(1f, 2f), DecorBuildMath.OrbitDistance(1f, 1f));
    }

    [Test]
    public void Status_BlockedBeforeStockBeforeDistance()
    {
        Assert.AreEqual(DecorBuildStatus.Blocked, DecorBuildPlacement.Status(false, true, false, true));
        Assert.AreEqual(DecorBuildStatus.Blocked, DecorBuildPlacement.Status(true, false, true, false));
        Assert.AreEqual(DecorBuildStatus.NoStock, DecorBuildPlacement.Status(true, true, false, true));
        Assert.AreEqual(DecorBuildStatus.TooFar, DecorBuildPlacement.Status(true, true, true, true));
        Assert.AreEqual(DecorBuildStatus.Ok, DecorBuildPlacement.Status(true, true, true, false));
        Assert.IsTrue(DecorBuildPlacement.CanPlace(DecorBuildStatus.TooFar));
        Assert.IsFalse(DecorBuildPlacement.CanPlace(DecorBuildStatus.NoStock));
        Assert.IsFalse(DecorBuildPlacement.CanPlace(DecorBuildStatus.Blocked));
    }

    // ── Categories ────────────────────────────────────────────────────────────

    private static DecorCoralCatalog.Entry Entry(string id, string category, string name = null) =>
        new DecorCoralCatalog.Entry { id = id, displayName = name ?? id, category = category };

    [Test]
    public void Categories_KnownOrderFirst_OthersAsSeen_EmptyLast()
    {
        var entries = new[]
        {
            Entry("a", null),
            Entry("sponge", DecorCoralCatalog.SpongesAndFans),
            Entry("custom", "Muscheln"),
            Entry("stone", DecorCoralCatalog.StonyCorals),
            Entry("soft", " " + DecorCoralCatalog.SoftCorals + " "),
            Entry("b", ""),
            Entry("", DecorCoralCatalog.SoftCorals),
            Entry("stone2", DecorCoralCatalog.StonyCorals),
        };
        List<DecorCategory> categories = DecorCoralCatalog.GroupByCategory(entries, _ => true);
        CollectionAssert.AreEqual(new[]
        {
            DecorCoralCatalog.SoftCorals, DecorCoralCatalog.StonyCorals, DecorCoralCatalog.SpongesAndFans, "Muscheln",
            DecorCoralCatalog.OtherCategory
        }, categories.ConvertAll(c => c.Name));
        Assert.AreEqual(1, categories[0].Entries.Count, "entries without id are left out");
        CollectionAssert.AreEqual(new[] { "stone", "stone2" }, new[] { categories[1].Entries[0].id, categories[1].Entries[1].id });
        CollectionAssert.AreEqual(new[] { "a", "b" }, new[] { categories[4].Entries[0].id, categories[4].Entries[1].id });

        List<DecorCategory> filtered = DecorCoralCatalog.GroupByCategory(entries, e => e.id != "sponge");
        Assert.IsFalse(filtered.Exists(c => c.Name == DecorCoralCatalog.SpongesAndFans), "no empty categories");
    }

    // ── HUD presenter ─────────────────────────────────────────────────────────

    private sealed class FakeHudView : IDecorBuildHudView
    {
        public void SetHabitatHint(string text, bool fulfilled) { }
#pragma warning disable 67
        public event System.Action<int> OnItemClicked;
        public event System.Action<int> OnItemHovered;
        public event System.Action<int> OnCategoryClicked;
#pragma warning restore 67
        public readonly List<DecorBuildCategoryLine> Tabs = new List<DecorBuildCategoryLine>();
        public int TabIndex = -1;
        public bool Picking;

        public void SetCategoryTabs(IReadOnlyList<DecorBuildCategoryLine> categories, int selectedIndex)
        {
            Calls++;
            Tabs.Clear();
            Tabs.AddRange(categories);
            TabIndex = selectedIndex;
        }

        public void SetPicking(bool picking) { Calls++; Picking = picking; }
        public int Calls;
        public bool Visible;
        public DecorBuildSubMode Mode;
        public IReadOnlyList<string> Categories;
        public int CategoryIndex = -1;
        public readonly List<DecorBuildItemLine> Items = new List<DecorBuildItemLine>();
        public int ItemIndex = -1;
        public int ItemCalls;
        public string Title, Detail;
        public IReadOnlyList<DecorKeyHint> Hints;
        public string Status;
        public bool Warning;

        public void SetVisible(bool visible) { Calls++; Visible = visible; }
        public void SetMode(DecorBuildSubMode mode) { Calls++; Mode = mode; }
        public void SetCategories(IReadOnlyList<string> names, int selectedIndex) { Calls++; Categories = names; CategoryIndex = selectedIndex; }

        public void SetItems(IReadOnlyList<DecorBuildItemLine> items, int selectedIndex)
        {
            Calls++;
            ItemCalls++;
            Items.Clear();
            Items.AddRange(items);
            ItemIndex = selectedIndex;
        }

        public void SetSelection(string title, string detail) { Calls++; Title = title; Detail = detail; }
        public void SetKeyHints(IReadOnlyList<DecorKeyHint> hints) { Calls++; Hints = hints; }
        public void SetStatus(string text, bool warning) { Calls++; Status = text; Warning = warning; }
    }

    private static List<DecorCategory> HudCategories() => DecorCoralCatalog.GroupByCategory(new[]
    {
        Entry("pilz", DecorCoralCatalog.StonyCorals, "Pilzkoralle"),
        Entry("hirn", DecorCoralCatalog.StonyCorals, "Gehirnkoralle"),
        Entry("weich", DecorCoralCatalog.SoftCorals, "Weichkoralle I"),
    }, _ => true);

    private static DecorBuildState OpenState(List<DecorCategory> categories)
    {
        var state = new DecorBuildState();
        state.SetLayout(categories.ConvertAll(c => c.Entries.Count));
        state.Tick(1, true, true, default, false);
        return state;
    }

    [Test]
    public void Hud_ShowsCategoriesPiecesSelectionAndPlaceHints()
    {
        var view = new FakeHudView();
        var decor = new DecorCoralService();
        decor.Add("hirn", 3);
        List<DecorCategory> categories = HudCategories();
        var presenter = new DecorBuildHudPresenter(view, decor, categories, () => 0f);
        DecorBuildState state = OpenState(categories);
        state.Select(1, 1);

        presenter.Tick(state, new DecorBuildHudInfo(1.5f, true, false, DecorBuildStatus.Ok));
        Assert.IsTrue(view.Visible);
        CollectionAssert.AreEqual(new[] { DecorCoralCatalog.SoftCorals, DecorCoralCatalog.StonyCorals }, view.Categories);
        Assert.AreEqual(1, view.CategoryIndex);
        Assert.AreEqual(2, view.Items.Count);
        Assert.AreEqual(1, view.ItemIndex);
        Assert.IsFalse(view.Items[0].Available);
        Assert.AreEqual(3, view.Items[1].Count);
        Assert.AreEqual("Gehirnkoralle", view.Title);
        Assert.AreEqual("1,5× · ×3 im Lager · am Hang", view.Detail);
        Assert.AreSame(DecorBuildHudPresenter.PlaceHints, view.Hints);
        Assert.AreEqual(string.Empty, view.Status);
        presenter.Dispose();
    }

    [Test]
    public void Hud_SetsTheViewOnlyOnChange()
    {
        var view = new FakeHudView();
        var decor = new DecorCoralService();
        List<DecorCategory> categories = HudCategories();
        var presenter = new DecorBuildHudPresenter(view, decor, categories, () => 0f);
        DecorBuildState state = OpenState(categories);
        var info = new DecorBuildHudInfo(1f, false, false, DecorBuildStatus.NoStock);

        presenter.Tick(state, info);
        int calls = view.Calls;
        presenter.Tick(state, info);
        presenter.Tick(state, new DecorBuildHudInfo(1.01f, false, false, DecorBuildStatus.NoStock));
        Assert.AreEqual(calls, view.Calls, "nothing changed (scale below a tenth)");

        int itemCalls = view.ItemCalls;
        decor.Add("weich", 2);
        presenter.Tick(state, info);
        Assert.AreEqual(itemCalls + 1, view.ItemCalls, "stock change refreshes the pieces");
        Assert.AreEqual(2, view.Items[0].Count);
        presenter.Dispose();
    }

    [Test]
    public void Hud_HintsPerSubModeAndWhileCarrying()
    {
        var view = new FakeHudView();
        List<DecorCategory> categories = HudCategories();
        var presenter = new DecorBuildHudPresenter(view, new DecorCoralService(), categories, () => 0f);
        DecorBuildState state = OpenState(categories);

        state.SetSubMode(DecorBuildSubMode.Edit);
        presenter.Tick(state, new DecorBuildHudInfo(1f, false, false, DecorBuildStatus.NoStock));
        Assert.AreEqual(DecorBuildSubMode.Edit, view.Mode);
        Assert.AreSame(DecorBuildHudPresenter.EditHints, view.Hints);
        Assert.AreEqual(DecorBuildHudPresenter.EditTitle, view.Title);
        Assert.AreEqual(string.Empty, view.Status, "no placing status while editing");

        presenter.Tick(state, new DecorBuildHudInfo(1f, false, true, DecorBuildStatus.Ok));
        Assert.AreSame(DecorBuildHudPresenter.CarryHints, view.Hints);
        Assert.AreEqual("Weichkoralle I", view.Title);

        foreach (DecorKeyHint hint in DecorBuildHudPresenter.PlaceHints) Assert.IsNotEmpty(hint.Label);
        presenter.Dispose();
    }

    [Test]
    public void Hud_StatusTexts()
    {
        var view = new FakeHudView();
        List<DecorCategory> categories = HudCategories();
        var presenter = new DecorBuildHudPresenter(view, new DecorCoralService(), categories, () => 0f);
        DecorBuildState state = OpenState(categories);

        presenter.Tick(state, new DecorBuildHudInfo(1f, false, false, DecorBuildStatus.NoStock));
        Assert.AreEqual("Keine Weichkoralle I im Lager", view.Status);
        Assert.IsTrue(view.Warning);
        presenter.Tick(state, new DecorBuildHudInfo(1f, false, false, DecorBuildStatus.Blocked));
        Assert.AreEqual(DecorBuildHudPresenter.BlockedText, view.Status);
        presenter.Tick(state, new DecorBuildHudInfo(1f, false, false, DecorBuildStatus.TooFar));
        Assert.AreEqual(DecorBuildHudPresenter.TooFarText, view.Status);
        presenter.Tick(state, new DecorBuildHudInfo(1f, false, false, DecorBuildStatus.Ok));
        Assert.AreEqual(string.Empty, view.Status);
        Assert.IsFalse(view.Warning);

        state.Close(2);
        presenter.Tick(state, default);
        Assert.IsFalse(view.Visible);
        presenter.Dispose();
    }
}
