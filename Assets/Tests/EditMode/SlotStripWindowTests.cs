using NUnit.Framework;

public class SlotStripWindowTests
{
    [Test]
    public void Capacity_CountsSlotsWithSpacingBetween()
    {
        Assert.AreEqual(3, SlotStripWindow.Capacity(76f * 3 + 14f * 2, 76f, 14f));
        Assert.AreEqual(2, SlotStripWindow.Capacity(76f * 3 + 14f * 2 - 1f, 76f, 14f));
        Assert.AreEqual(1, SlotStripWindow.Capacity(76f, 76f, 14f));
    }

    [Test]
    public void Capacity_TooNarrowOrBrokenSize_IsZero()
    {
        Assert.AreEqual(0, SlotStripWindow.Capacity(50f, 76f, 14f));
        Assert.AreEqual(0, SlotStripWindow.Capacity(500f, 0f, 14f));
    }

    [Test]
    public void Follow_AllFit_ShowsEverythingWithoutArrows()
    {
        SlotStripWindow window = SlotStripWindow.Follow(4, 6, 3, 2);
        Assert.AreEqual(0, window.First);
        Assert.AreEqual(4, window.Count);
        Assert.IsFalse(window.HasMoreBefore);
        Assert.IsFalse(window.HasMoreAfter);
    }

    [Test]
    public void Follow_SelectionInside_KeepsWindow()
    {
        SlotStripWindow window = SlotStripWindow.Follow(10, 4, 5, 3);
        Assert.AreEqual(3, window.First);
        Assert.IsTrue(window.Contains(5));
        Assert.IsTrue(window.HasMoreBefore);
        Assert.IsTrue(window.HasMoreAfter);
    }

    [Test]
    public void Follow_SelectionRightOfWindow_ScrollsJustEnough()
    {
        SlotStripWindow window = SlotStripWindow.Follow(10, 4, 6, 0);
        Assert.AreEqual(3, window.First);
        Assert.AreEqual(6, window.First + window.Count - 1);
    }

    [Test]
    public void Follow_SelectionLeftOfWindow_ScrollsJustEnough()
    {
        SlotStripWindow window = SlotStripWindow.Follow(10, 4, 1, 5);
        Assert.AreEqual(1, window.First);
    }

    [Test]
    public void Follow_AtEnds_ShowsOnlyTheInnerArrow()
    {
        SlotStripWindow start = SlotStripWindow.Follow(10, 4, 0, 0);
        Assert.IsFalse(start.HasMoreBefore);
        Assert.IsTrue(start.HasMoreAfter);

        SlotStripWindow end = SlotStripWindow.Follow(10, 4, 9, 0);
        Assert.AreEqual(6, end.First);
        Assert.IsTrue(end.HasMoreBefore);
        Assert.IsFalse(end.HasMoreAfter);
    }

    [Test]
    public void Follow_ListShrank_ClampsPreviousPosition()
    {
        SlotStripWindow window = SlotStripWindow.Follow(5, 4, -1, 8);
        Assert.AreEqual(1, window.First);
        Assert.AreEqual(4, window.Count);
    }

    [Test]
    public void Follow_WrapFromLastToFirst_JumpsToStart()
    {
        SlotStripWindow window = SlotStripWindow.Follow(10, 4, 0, 6);
        Assert.AreEqual(0, window.First);
    }

    [Test]
    public void Follow_EmptyOrNoRoom_ShowsNothing()
    {
        Assert.AreEqual(0, SlotStripWindow.Follow(0, 4, 0, 0).Count);
        SlotStripWindow noRoom = SlotStripWindow.Follow(5, 0, 2, 0);
        Assert.AreEqual(0, noRoom.Count);
        Assert.IsFalse(noRoom.Contains(2));
    }
}
