using NUnit.Framework;

public class KeyCapTextTests
{
    [Test]
    public void Split_SlashSeparatesAlternatives()
    {
        CollectionAssert.AreEqual(new[] { "Q", "E" }, KeyCapText.Split("Q / E"));
        CollectionAssert.AreEqual(new[] { "B", "Esc" }, KeyCapText.Split("B/Esc"));
    }

    [Test]
    public void Split_SingleLettersBecomeOneCapEach()
    {
        CollectionAssert.AreEqual(new[] { "W", "A", "S", "D" }, KeyCapText.Split("W A S D"));
    }

    [Test]
    public void Split_WordsStayTogether()
    {
        CollectionAssert.AreEqual(new[] { "Leertaste" }, KeyCapText.Split("Leertaste"));
        CollectionAssert.AreEqual(new[] { "Shift + Q" }, KeyCapText.Split("Shift + Q"));
        CollectionAssert.AreEqual(new[] { "Leertaste", "Linksklick" }, KeyCapText.Split("Leertaste / Linksklick"));
    }

    [Test]
    public void Split_EmptyPartsAndBlankInput_AreDropped()
    {
        CollectionAssert.AreEqual(new[] { "G" }, KeyCapText.Split(" / G /"));
        Assert.AreEqual(0, KeyCapText.Split("  ").Count);
        Assert.AreEqual(0, KeyCapText.Split(null).Count);
    }

    [Test]
    public void Split_ArrowPairs()
    {
        CollectionAssert.AreEqual(new[] { "←", "→" }, KeyCapText.Split("← / →"));
        CollectionAssert.AreEqual(new[] { "↑", "↓" }, KeyCapText.Split("↑ ↓"));
    }

    [Test]
    public void ArrowAngle_RotatesUpwardTriangle()
    {
        Assert.IsTrue(KeyCapText.TryGetArrowAngle("↑", out float up));
        Assert.IsTrue(KeyCapText.TryGetArrowAngle("↓", out float down));
        Assert.IsTrue(KeyCapText.TryGetArrowAngle("←", out float left));
        Assert.IsTrue(KeyCapText.TryGetArrowAngle("→", out float right));
        Assert.AreEqual(0f, up);
        Assert.AreEqual(180f, down);
        Assert.AreEqual(90f, left);
        Assert.AreEqual(-90f, right);
        Assert.IsFalse(KeyCapText.TryGetArrowAngle("Q", out _));
    }

    [Test]
    public void AsciiArrow_MatchesAngle()
    {
        Assert.AreEqual("^", KeyCapText.AsciiArrow(0f));
        Assert.AreEqual("v", KeyCapText.AsciiArrow(180f));
        Assert.AreEqual("<", KeyCapText.AsciiArrow(90f));
        Assert.AreEqual(">", KeyCapText.AsciiArrow(-90f));
    }
}
