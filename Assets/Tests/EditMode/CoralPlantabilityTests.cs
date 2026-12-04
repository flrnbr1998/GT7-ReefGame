using NUnit.Framework;

public class CoralPlantabilityTests
{
    [Test]
    public void LockedWithoutSeedlings_IsNotSelectable()
    {
        var unlocks = new CoralUnlockService();
        var seedlings = new CoralSeedlingService(null);

        Assert.IsFalse(CoralPlantability.CanSelect(CoralType.StaghornCoral, unlocks, seedlings));
    }

    [Test]
    public void LockedWithSeedlings_IsSelectable()
    {
        // Mira's manta_01 pays Staghorn seedlings before Selma's turtle_03 unlocks the type.
        var unlocks = new CoralUnlockService();
        var seedlings = new CoralSeedlingService(null);
        seedlings.Add(CoralType.StaghornCoral, 6);
        seedlings.Add(CoralType.RedCoral, 2);

        Assert.IsTrue(CoralPlantability.CanSelect(CoralType.StaghornCoral, unlocks, seedlings));
        Assert.IsTrue(CoralPlantability.CanSelect(CoralType.RedCoral, unlocks, seedlings));
    }

    [Test]
    public void UnlockedWithoutSeedlings_StaysSelectable()
    {
        var unlocks = new CoralUnlockService();
        unlocks.Unlock(CoralType.RedCoral);
        var seedlings = new CoralSeedlingService(null);

        Assert.IsTrue(CoralPlantability.CanSelect(CoralType.RedCoral, unlocks, seedlings));
        Assert.IsTrue(CoralPlantability.CanSelect(CoralType.BubbleCoral, unlocks, seedlings), "start coral");
    }

    [Test]
    public void LastLockedSeedlingSpent_IsNotSelectableAnyMore()
    {
        var unlocks = new CoralUnlockService();
        var seedlings = new CoralSeedlingService(null);
        seedlings.Add(CoralType.StaghornCoral, 1);
        Assert.IsTrue(seedlings.TrySpend(CoralType.StaghornCoral));

        Assert.IsFalse(CoralPlantability.CanSelect(CoralType.StaghornCoral, unlocks, seedlings));
    }

    [Test]
    public void MissingServices_AreNotSelectable()
    {
        Assert.IsFalse(CoralPlantability.CanSelect(CoralType.RedCoral, null, null));
    }
}
