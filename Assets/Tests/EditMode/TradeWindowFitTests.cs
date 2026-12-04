using NUnit.Framework;

public class TradeWindowFitTests
{
    [Test]
    public void ListHeight_Fits_ReturnsContent() =>
        Assert.AreEqual(300f, TradeWindowFit.ListHeight(300f, 1000f, 190f, 0.9f, 84f), 0.001f);

    [Test]
    public void ListHeight_TooBig_IsLimitedByAvailableMinusChrome() =>
        Assert.AreEqual(1000f * 0.9f - 190f, TradeWindowFit.ListHeight(2000f, 1000f, 190f, 0.9f, 84f), 0.001f);

    [Test]
    public void ListHeight_TinyArea_KeepsOneRow() =>
        Assert.AreEqual(84f, TradeWindowFit.ListHeight(2000f, 200f, 190f, 0.9f, 84f), 0.001f);

    [Test]
    public void ListHeight_Empty_IsZero() =>
        Assert.AreEqual(0f, TradeWindowFit.ListHeight(0f, 1000f, 190f, 0.9f, 84f), 0.001f);

    [Test]
    public void ListHeight_NegativeAndNaN_AreZero()
    {
        Assert.AreEqual(0f, TradeWindowFit.ListHeight(-5f, 1000f, 190f, 0.9f, 84f), 0.001f);
        Assert.AreEqual(0f, TradeWindowFit.ListHeight(float.NaN, 1000f, 190f, 0.9f, 84f), 0.001f);
    }

    [Test]
    public void WindowWidth_Wide_KeepsPreferred() =>
        Assert.AreEqual(920f, TradeWindowFit.WindowWidth(920f, 1920f, 0.95f), 0.001f);

    [Test]
    public void WindowWidth_Narrow_UsesFraction() =>
        Assert.AreEqual(760f, TradeWindowFit.WindowWidth(920f, 800f, 0.95f), 0.001f);

    [Test]
    public void ScrollToShow_AlreadyVisible_Unchanged() =>
        Assert.AreEqual(50f, TradeWindowFit.ScrollToShow(50f, 100f, 84f, 300f, 1000f), 0.001f);

    [Test]
    public void ScrollToShow_Above_AlignsTop() =>
        Assert.AreEqual(100f, TradeWindowFit.ScrollToShow(300f, 100f, 84f, 300f, 1000f), 0.001f);

    [Test]
    public void ScrollToShow_Below_AlignsBottom() =>
        Assert.AreEqual(400f + 84f - 300f, TradeWindowFit.ScrollToShow(0f, 400f, 84f, 300f, 1000f), 0.001f);

    [Test]
    public void ScrollToShow_RowTallerThanViewport_UsesRowTop() =>
        Assert.AreEqual(100f, TradeWindowFit.ScrollToShow(0f, 100f, 400f, 300f, 1000f), 0.001f);

    [Test]
    public void ScrollToShow_ContentSmallerThanViewport_IsZero() =>
        Assert.AreEqual(0f, TradeWindowFit.ScrollToShow(20f, 100f, 84f, 300f, 200f), 0.001f);

    [Test]
    public void ScrollToShow_ClampsToMax() =>
        Assert.AreEqual(700f, TradeWindowFit.ScrollToShow(0f, 960f, 84f, 300f, 1000f), 0.001f);

    [Test]
    public void Screenshot_1920x899_SevenRows_FitsWindow()
    {
        float content = 7 * 84f + 6 * 8f;
        float chrome = 190f;
        float list = TradeWindowFit.ListHeight(content, 899f, chrome, 0.9f, 84f);
        Assert.Less(list, 899f * 0.9f - chrome + 0.001f);
        Assert.LessOrEqual(list + chrome, 899f * 0.9f + 0.001f);
    }
}
