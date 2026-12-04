using NUnit.Framework;
using UnityEngine;

public class AimReticleTests
{
    [TestCase(false, PlantAim.None)]
    [TestCase(true, PlantAim.None)]
    [TestCase(true, PlantAim.Valid)]
    [TestCase(true, PlantAim.NoSeedling)]
    [TestCase(false, PlantAim.Valid)]
    public void Target_BeatsPlantStates(bool ringOpen, PlantAim plant)
    {
        Assert.AreEqual(AimReticleState.Pickup, AimReticleRules.Resolve(AimTargetKind.Trash, ringOpen, plant));
        Assert.AreEqual(AimReticleState.Harvest, AimReticleRules.Resolve(AimTargetKind.Coral, ringOpen, plant));
    }

    [Test]
    public void RingClosed_IsIdle_EvenWithPlantAim()
    {
        Assert.AreEqual(AimReticleState.Idle, AimReticleRules.Resolve(AimTargetKind.None, false, PlantAim.None));
        Assert.AreEqual(AimReticleState.Idle, AimReticleRules.Resolve(AimTargetKind.None, false, PlantAim.Valid));
    }

    [Test]
    public void RingOpen_ResolvesPlantStates()
    {
        Assert.AreEqual(AimReticleState.PlantValid, AimReticleRules.Resolve(AimTargetKind.None, true, PlantAim.Valid));
        Assert.AreEqual(AimReticleState.PlantNoSeedling, AimReticleRules.Resolve(AimTargetKind.None, true, PlantAim.NoSeedling));
        Assert.AreEqual(AimReticleState.PlantNoGround, AimReticleRules.Resolve(AimTargetKind.None, true, PlantAim.None));
    }

    [Test]
    public void ShowsRing_OnlyForFourStates()
    {
        Assert.IsTrue(AimReticleRules.ShowsRing(AimReticleState.Pickup));
        Assert.IsTrue(AimReticleRules.ShowsRing(AimReticleState.Harvest));
        Assert.IsTrue(AimReticleRules.ShowsRing(AimReticleState.PlantValid));
        Assert.IsTrue(AimReticleRules.ShowsRing(AimReticleState.PlantNoSeedling));
        Assert.IsFalse(AimReticleRules.ShowsRing(AimReticleState.Idle));
        Assert.IsFalse(AimReticleRules.ShowsRing(AimReticleState.PlantNoGround));
    }

    [Test]
    public void Caption_Texts()
    {
        Assert.AreEqual("Aufheben", AimReticleRules.Caption(AimReticleState.Pickup));
        Assert.AreEqual("Ernten", AimReticleRules.Caption(AimReticleState.Harvest));
        Assert.AreEqual("Keine Setzlinge", AimReticleRules.Caption(AimReticleState.PlantNoSeedling));
        Assert.AreEqual(string.Empty, AimReticleRules.Caption(AimReticleState.Idle));
        Assert.AreEqual(string.Empty, AimReticleRules.Caption(AimReticleState.PlantValid));
        Assert.AreEqual(string.Empty, AimReticleRules.Caption(AimReticleState.PlantNoGround));
    }

    [Test]
    public void Fit_PadsAllAxes()
    {
        Bounds fit = CoralHitbox.Fit(new Bounds(new Vector3(0f, 3f, 0f), new Vector3(4f, 6f, 4f)));
        Assert.AreEqual(4f + 2 * CoralHitbox.Padding, fit.size.x, 1e-4f);
        Assert.AreEqual(4f + 2 * CoralHitbox.Padding, fit.size.z, 1e-4f);
        Assert.AreEqual(6f + CoralHitbox.Padding, fit.max.y, 1e-4f);
    }

    [Test]
    public void Fit_TinyMesh_GetsMinSize()
    {
        Bounds fit = CoralHitbox.Fit(new Bounds(new Vector3(0f, 0.2f, 0f), new Vector3(0.1f, 0.1f, 0.1f)));
        Assert.GreaterOrEqual(fit.size.x, CoralHitbox.MinSize - 1e-4f);
        Assert.GreaterOrEqual(fit.size.y, CoralHitbox.MinSize - 1e-4f);
        Assert.GreaterOrEqual(fit.size.z, CoralHitbox.MinSize - 1e-4f);
        Assert.GreaterOrEqual(fit.min.y, -CoralHitbox.MaxBelowPivot - 1e-4f);
    }

    [Test]
    public void Fit_MeshFarBelowPivot_ClampsBottomKeepsTop()
    {
        var mesh = new Bounds(new Vector3(0f, -1f, 0f), new Vector3(2f, 6f, 2f));
        Bounds fit = CoralHitbox.Fit(mesh);
        Assert.AreEqual(-CoralHitbox.MaxBelowPivot, fit.min.y, 1e-4f);
        Assert.AreEqual(mesh.max.y + CoralHitbox.Padding, fit.max.y, 1e-4f);
    }

    [Test]
    public void Fit_WideWildCoral_IsFullyEnclosed()
    {
        var mesh = new Bounds(new Vector3(0f, 3f, 0f), new Vector3(7f, 6f, 7f));
        Bounds fit = CoralHitbox.Fit(mesh);
        Assert.LessOrEqual(fit.min.x, mesh.min.x);
        Assert.LessOrEqual(fit.min.y, mesh.min.y);
        Assert.LessOrEqual(fit.min.z, mesh.min.z);
        Assert.GreaterOrEqual(fit.max.x, mesh.max.x);
        Assert.GreaterOrEqual(fit.max.y, mesh.max.y);
        Assert.GreaterOrEqual(fit.max.z, mesh.max.z);
    }
}
