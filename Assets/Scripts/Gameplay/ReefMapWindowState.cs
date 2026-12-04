// Declaration order is the Q/E cycle order of the side bar in the map window.
public enum MapSidebarTab { Notes, Filter }

// The keys the map window rules care about, read once per frame by the caller.
public readonly struct ReefMapWindowInput
{
    public readonly bool toggle;           // V
    public readonly bool close;            // Esc
    public readonly bool inventoryToggle;  // Tab / I, already gated by the inventory's own rules
    public readonly bool tabNext;          // E
    public readonly bool tabPrevious;      // Q

    public ReefMapWindowInput(bool toggle = false, bool close = false, bool inventoryToggle = false,
                              bool tabNext = false, bool tabPrevious = false)
    {
        this.toggle = toggle;
        this.close = close;
        this.inventoryToggle = inventoryToggle;
        this.tabNext = tabNext;
        this.tabPrevious = tabPrevious;
    }
}

// What the inventory still has to do with this frame's keys once the window has taken its share.
public readonly struct ReefMapWindowStep
{
    public readonly bool toggleInventory;
    // -1 = previous inventory tab, +1 = next, 0 = none. Always 0 while the window is open.
    public readonly int inventoryTabStep;

    public ReefMapWindowStep(bool toggleInventory, int inventoryTabStep)
    {
        this.toggleInventory = toggleInventory;
        this.inventoryTabStep = inventoryTabStep;
    }
}

// The pop-out map window's rules in one place. The window is a view of the open inventory, not a lock of its own:
// it opens only on the map tab of the open inventory and closes with it. The frame of every open/close is kept
// so the key that caused it does nothing else in that frame (the V that opens does not also close, the Esc that
// closes is held until the next frame so nothing else reacts to it).
public sealed class ReefMapWindowState
{
    private static readonly int SidebarTabCount = System.Enum.GetValues(typeof(MapSidebarTab)).Length;

    private int _changedFrame = int.MinValue;
    private int _escapeFrame = int.MinValue;

    public bool IsOpen { get; private set; }
    public MapSidebarTab SidebarTab { get; private set; } = MapSidebarTab.Notes;
    // Bumped on every visible change (open, close, side bar tab) so a presenter can redraw only then.
    public int Version { get; private set; }

    public static bool CanOpen(bool inventoryVisible, bool mapTabShown) => inventoryVisible && mapTabShown;

    public bool TryOpen(int frame, bool inventoryVisible, bool mapTabShown)
    {
        if (IsOpen || frame == _changedFrame || !CanOpen(inventoryVisible, mapTabShown)) return false;
        IsOpen = true;
        _changedFrame = frame;
        Version++;
        return true;
    }

    public bool Close(int frame)
    {
        if (!IsOpen) return false;
        IsOpen = false;
        _changedFrame = frame;
        Version++;
        return true;
    }

    public void ShowSidebarTab(MapSidebarTab tab)
    {
        if (tab == SidebarTab) return;
        SidebarTab = tab;
        Version++;
    }

    // Escape belongs to the window while it is open and in the frame it closed it.
    public bool HoldsEscape(int frame) => IsOpen || frame == _escapeFrame;

    public ReefMapWindowStep Tick(int frame, bool inventoryVisible, bool mapTabShown, ReefMapWindowInput input)
    {
        if (!IsOpen)
        {
            if (input.toggle && !input.inventoryToggle && TryOpen(frame, inventoryVisible, mapTabShown))
                return default;
            return new ReefMapWindowStep(input.inventoryToggle, inventoryVisible ? TabStep(input) : 0);
        }

        // Closed behind the window's back (footer ×, scene change): follow without reopening the inventory.
        if (!inventoryVisible)
        {
            Close(frame);
            return default;
        }

        if (input.inventoryToggle)
        {
            Close(frame);
            return new ReefMapWindowStep(true, 0);
        }

        if (frame == _changedFrame) return default;

        if (input.close)
        {
            Close(frame);
            _escapeFrame = frame;
            return default;
        }

        if (input.toggle)
        {
            Close(frame);
            return default;
        }

        int step = TabStep(input);
        if (step != 0) ShowSidebarTab((MapSidebarTab)(((int)SidebarTab + step + SidebarTabCount) % SidebarTabCount));
        return default;
    }

    private static int TabStep(ReefMapWindowInput input) => input.tabNext ? 1 : input.tabPrevious ? -1 : 0;
}
