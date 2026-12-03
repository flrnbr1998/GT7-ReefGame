using NUnit.Framework;

public class ReefMapWindowStateTests
{
    private static readonly ReefMapWindowInput None = new ReefMapWindowInput();
    private static readonly ReefMapWindowInput V = new ReefMapWindowInput(toggle: true);
    private static readonly ReefMapWindowInput Esc = new ReefMapWindowInput(close: true);
    private static readonly ReefMapWindowInput Tab = new ReefMapWindowInput(inventoryToggle: true);
    private static readonly ReefMapWindowInput Q = new ReefMapWindowInput(tabPrevious: true);
    private static readonly ReefMapWindowInput E = new ReefMapWindowInput(tabNext: true);

    private static ReefMapWindowState OpenedAt(int frame)
    {
        var state = new ReefMapWindowState();
        state.Tick(frame, true, true, V);
        Assume.That(state.IsOpen);
        return state;
    }

    [Test]
    public void V_OpensOnlyOnMapTabOfOpenInventory()
    {
        var state = new ReefMapWindowState();

        state.Tick(1, inventoryVisible: false, mapTabShown: true, V);
        Assert.IsFalse(state.IsOpen, "inventory closed");
        state.Tick(2, inventoryVisible: true, mapTabShown: false, V);
        Assert.IsFalse(state.IsOpen, "other inventory tab");
        Assert.IsFalse(state.TryOpen(3, true, false), "button on another tab");

        state.Tick(4, inventoryVisible: true, mapTabShown: true, V);
        Assert.IsTrue(state.IsOpen);
    }

    [Test]
    public void V_OpensAndClosesAgain()
    {
        ReefMapWindowState state = OpenedAt(1);

        state.Tick(2, true, true, V);

        Assert.IsFalse(state.IsOpen);
    }

    [Test]
    public void OpeningKey_InSameFrame_IsNotTakenAsClose()
    {
        var state = new ReefMapWindowState();
        Assert.IsTrue(state.TryOpen(5, true, true), "button click");

        state.Tick(5, true, true, V);
        state.Tick(5, true, true, Esc);

        Assert.IsTrue(state.IsOpen);
    }

    [Test]
    public void ClosingKey_InSameFrame_DoesNotReopen()
    {
        ReefMapWindowState state = OpenedAt(1);
        Assert.IsTrue(state.Close(3), "× click");

        state.Tick(3, true, true, V);

        Assert.IsFalse(state.IsOpen);
        state.Tick(4, true, true, V);
        Assert.IsTrue(state.IsOpen, "next frame V opens again");
    }

    [Test]
    public void Esc_ClosesAndHoldsEscapeUntilNextFrame()
    {
        ReefMapWindowState state = OpenedAt(1);
        Assert.IsTrue(state.HoldsEscape(2), "held while open");

        ReefMapWindowStep step = state.Tick(3, true, true, Esc);

        Assert.IsFalse(state.IsOpen);
        Assert.IsFalse(step.toggleInventory, "Esc leaves the inventory open");
        Assert.IsTrue(state.HoldsEscape(3), "the closing Esc reaches nothing else");
        Assert.IsFalse(state.HoldsEscape(4), "released one frame later");
    }

    [Test]
    public void Esc_WhileClosed_IsNotHeld()
    {
        var state = new ReefMapWindowState();

        state.Tick(1, true, true, Esc);

        Assert.IsFalse(state.IsOpen);
        Assert.IsFalse(state.HoldsEscape(1));
    }

    [Test]
    public void TabOrI_ClosesWindowAndInventory()
    {
        ReefMapWindowState state = OpenedAt(1);

        ReefMapWindowStep step = state.Tick(2, true, true, Tab);

        Assert.IsFalse(state.IsOpen);
        Assert.IsTrue(step.toggleInventory);
    }

    [Test]
    public void TabOrI_WhileClosed_StillTogglesInventory()
    {
        var state = new ReefMapWindowState();

        ReefMapWindowStep step = state.Tick(1, true, true, Tab);

        Assert.IsTrue(step.toggleInventory);
        Assert.IsFalse(state.IsOpen);
    }

    [Test]
    public void QE_WhileOpen_SwitchOnlyTheSidebar()
    {
        ReefMapWindowState state = OpenedAt(1);
        Assert.AreEqual(MapSidebarTab.Notes, state.SidebarTab);

        ReefMapWindowStep next = state.Tick(2, true, true, E);
        Assert.AreEqual(MapSidebarTab.Filter, state.SidebarTab);
        Assert.AreEqual(0, next.inventoryTabStep, "inventory tabs stay");

        ReefMapWindowStep previous = state.Tick(3, true, true, Q);
        Assert.AreEqual(MapSidebarTab.Notes, state.SidebarTab);
        Assert.AreEqual(0, previous.inventoryTabStep);

        state.Tick(4, true, true, Q);
        Assert.AreEqual(MapSidebarTab.Filter, state.SidebarTab, "cycles");
    }

    [Test]
    public void QE_WhileClosed_GoToTheInventory()
    {
        var state = new ReefMapWindowState();

        Assert.AreEqual(1, state.Tick(1, true, true, E).inventoryTabStep);
        Assert.AreEqual(-1, state.Tick(2, true, false, Q).inventoryTabStep);
        Assert.AreEqual(0, state.Tick(3, false, false, E).inventoryTabStep, "inventory closed");
    }

    [Test]
    public void InventoryClosed_ClosesWindow()
    {
        ReefMapWindowState state = OpenedAt(1);

        ReefMapWindowStep step = state.Tick(2, inventoryVisible: false, mapTabShown: true, None);

        Assert.IsFalse(state.IsOpen);
        Assert.IsFalse(step.toggleInventory, "does not reopen the inventory");
    }

    [Test]
    public void SidebarTab_IsKeptWhenReopened()
    {
        ReefMapWindowState state = OpenedAt(1);
        state.ShowSidebarTab(MapSidebarTab.Filter);
        state.Tick(2, true, true, V);

        state.Tick(3, true, true, V);

        Assert.IsTrue(state.IsOpen);
        Assert.AreEqual(MapSidebarTab.Filter, state.SidebarTab);
    }

    [Test]
    public void Version_ChangesOnlyOnVisibleChanges()
    {
        var state = new ReefMapWindowState();
        int start = state.Version;

        state.Tick(1, true, true, None);
        state.ShowSidebarTab(MapSidebarTab.Notes);
        Assert.AreEqual(start, state.Version);

        state.Tick(2, true, true, V);
        Assert.AreNotEqual(start, state.Version);
    }
}
