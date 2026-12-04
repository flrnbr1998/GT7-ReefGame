using NUnit.Framework;

public class CoralRingLinesTests
{
    private static readonly CoralType[] Types = { CoralType.BubbleCoral, CoralType.TreeCoral, CoralType.StaghornCoral };

    private static System.Collections.Generic.List<CoralRingSlotLine> Build(CoralUnlockService unlocks, CoralSeedlingService seedlings) =>
        CoralRingLines.Build(Types.Length, i => Types[i], unlocks, seedlings, null, null, null);

    [Test]
    public void LockedWithoutSeedlings_IsNotSelectable()
    {
        var lines = Build(new CoralUnlockService(), new CoralSeedlingService(null));
        Assert.IsFalse(lines[2].Selectable);
        Assert.IsFalse(lines[1].Selectable);
    }

    [Test]
    public void LockedWithSeedlings_IsSelectableWithCount()
    {
        var seedlings = new CoralSeedlingService(null);
        seedlings.Add(CoralType.StaghornCoral, 3);
        var lines = Build(new CoralUnlockService(), seedlings);
        Assert.IsTrue(lines[2].Selectable);
        Assert.AreEqual(3, lines[2].Count);
    }

    [Test]
    public void UnlockedWithZeroSeedlings_IsSelectableWithCountZero()
    {
        var lines = Build(new CoralUnlockService(), new CoralSeedlingService(null));
        Assert.IsTrue(lines[0].Selectable);
        Assert.AreEqual(0, lines[0].Count);
    }

    [Test]
    public void Name_FallsBackToCoralTypeNames_AndNoEcologyMeansNoDecomposeLine()
    {
        var lines = Build(new CoralUnlockService(), new CoralSeedlingService(null));
        Assert.AreEqual("Geweihkoralle", lines[2].Name);
        Assert.AreEqual(string.Empty, lines[2].DecomposeLine);
        Assert.AreEqual(0, lines[2].DecomposeIcons.Count);
        Assert.IsNull(lines[2].Icon);
    }
}
