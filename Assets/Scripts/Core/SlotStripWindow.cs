using System;

// Which slots of a horizontal strip are on screen: the window keeps its position while the selection stays inside
// and scrolls just far enough to bring it back in; the ends tell whether a "more" arrow belongs on either side.
public readonly struct SlotStripWindow
{
    public int First { get; }
    public int Count { get; }
    public int Total { get; }

    public bool HasMoreBefore => First > 0;
    public bool HasMoreAfter => First + Count < Total;

    public SlotStripWindow(int first, int count, int total)
    {
        First = first;
        Count = count;
        Total = total;
    }

    public bool Contains(int index) => index >= First && index < First + Count;

    // Slots of slotSize with spacing between them that fit into width.
    public static int Capacity(float width, float slotSize, float spacing)
    {
        if (slotSize <= 0f || width < slotSize) return 0;
        return (int)Math.Floor((width + Math.Max(0f, spacing)) / (slotSize + Math.Max(0f, spacing)));
    }

    public static SlotStripWindow Follow(int total, int capacity, int selected, int previousFirst)
    {
        total = Math.Max(0, total);
        capacity = Math.Max(0, capacity);
        if (total == 0 || capacity == 0) return new SlotStripWindow(0, 0, total);
        if (capacity >= total) return new SlotStripWindow(0, total, total);

        int first = Math.Max(0, Math.Min(previousFirst, total - capacity));
        if (selected >= 0 && selected < total)
        {
            if (selected < first) first = selected;
            else if (selected >= first + capacity) first = selected - capacity + 1;
        }
        return new SlotStripWindow(first, capacity, total);
    }

    // The wheel / the "more" arrows while picking: moves the window by delta slots, never past either end; the
    // selection may then lie outside (it follows again once it changes).
    public static SlotStripWindow Scroll(int total, int capacity, int first, int delta)
    {
        total = Math.Max(0, total);
        capacity = Math.Max(0, capacity);
        if (total == 0 || capacity == 0) return new SlotStripWindow(0, 0, total);
        if (capacity >= total) return new SlotStripWindow(0, total, total);
        first = Math.Max(0, Math.Min(first + delta, total - capacity));
        return new SlotStripWindow(first, capacity, total);
    }
}
