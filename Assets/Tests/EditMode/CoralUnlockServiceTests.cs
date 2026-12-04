using System.Collections.Generic;
using NUnit.Framework;

public class CoralUnlockServiceTests
{
    [Test]
    public void StartsWithOnlyTheStartCoral()
    {
        var service = new CoralUnlockService();
        Assert.That(service.Unlocked, Is.EquivalentTo(new[] { CoralType.BubbleCoral }));
    }

    [Test]
    public void Unlock_FiresOncePerType()
    {
        var service = new CoralUnlockService();
        var fired = new List<CoralType>();
        service.OnCoralUnlocked += fired.Add;

        service.Unlock(CoralType.TreeCoral);
        service.Unlock(CoralType.TreeCoral);

        Assert.That(fired, Is.EqualTo(new[] { CoralType.TreeCoral }));
        Assert.That(service.Unlocked, Is.EquivalentTo(new[] { CoralType.BubbleCoral, CoralType.TreeCoral }));
    }

    [Test]
    public void RestoreUnlocked_ReplacesTheSetKeepsTheStartCoralAndStaysSilent()
    {
        var service = new CoralUnlockService();
        service.Unlock(CoralType.RandomCoral);
        int unlockedEvents = 0, restoredEvents = 0;
        service.OnCoralUnlocked += _ => unlockedEvents++;
        service.OnUnlocksRestored += () => restoredEvents++;

        service.RestoreUnlocked(new[] { CoralType.RedCoral, (CoralType)99 });

        Assert.That(service.Unlocked, Is.EquivalentTo(new[] { CoralType.BubbleCoral, CoralType.RedCoral }));
        Assert.That(service.IsUnlocked(CoralType.RandomCoral), Is.False);
        Assert.That(unlockedEvents, Is.EqualTo(0));
        Assert.That(restoredEvents, Is.EqualTo(1));
    }

    [Test]
    public void RestoreUnlocked_NullKeepsOnlyTheStartCoral()
    {
        var service = new CoralUnlockService();
        service.Unlock(CoralType.TreeCoral);
        service.RestoreUnlocked(null);
        Assert.That(service.Unlocked, Is.EquivalentTo(new[] { CoralType.BubbleCoral }));
    }
}
