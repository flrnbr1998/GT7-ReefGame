using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public class CoralPlanningTests
{
    private static CoralEcologySettings Settings() => new CoralEcologySettings
    {
        corals = new List<CoralEcologyEntry>
        {
            new CoralEcologyEntry(CoralType.BubbleCoral, 14f, 15f, 2, 2, 6, Color.white, "strohhalm"),
            new CoralEcologyEntry(CoralType.StaghornCoral, 18f, 25f, 3, 2, 6, Color.green, "absperrung", "pylon"),
        },
    };

    private static PlantedCoral Coral(int id, CoralType type, float x, float z, bool grown = true) =>
        new PlantedCoral(id, type, new Vector3(x, 0f, z)) { IsGrown = grown };

    // ── Ring geometry ────────────────────────────────────────────────────────

    [Test]
    public void RingPoints_FollowTheHeightSampler()
    {
        var points = new List<Vector3>();
        CoralPlanning.RingPoints(new Vector3(10f, 0f, 20f), 5f, 32, (x, z) => 0.3f * x - 0.1f * z + 2f, 0.35f, points);

        foreach (Vector3 point in points)
            Assert.AreEqual(0.3f * point.x - 0.1f * point.z + 2f + 0.35f, point.y, 1e-4f);
        Assert.Greater(points.Max(p => p.y) - points.Min(p => p.y), 2f, "hills and dips show in the ring");
    }

    [Test]
    public void RingPoints_AreClosedOnTheRadius()
    {
        var points = new List<Vector3>();
        var center = new Vector3(3f, 7f, -4f);
        CoralPlanning.RingPoints(center, 14f, 40, null, 0.5f, points);

        Assert.AreEqual(41, points.Count);
        Assert.Less(Vector3.Distance(points[0], points[points.Count - 1]), 1e-4f);
        foreach (Vector3 point in points)
        {
            Assert.AreEqual(14f, CoralPlanning.HorizontalDistance(center, point), 1e-3f);
            Assert.AreEqual(7.5f, point.y, 1e-4f, "without a sampler: centre height + offset");
        }
    }

    [Test]
    public void SegmentCount_GrowsWithTheRadius_WithinTheLimits()
    {
        var settings = new CoralPlanningSettings { segmentLength = 1.5f, minSegments = 24, maxSegments = 128 };

        Assert.AreEqual(24, CoralPlanning.SegmentCount(1f, settings));
        Assert.Less(CoralPlanning.SegmentCount(14f, settings), CoralPlanning.SegmentCount(20f, settings));
        Assert.AreEqual(Mathf.CeilToInt(2f * Mathf.PI * 14f / 1.5f), CoralPlanning.SegmentCount(14f, settings));
        Assert.AreEqual(128, CoralPlanning.SegmentCount(500f, settings));
    }

    // ── Which corals get a ring ──────────────────────────────────────────────

    [Test]
    public void SelectRings_OnlyWithinTheDistance()
    {
        var settings = new CoralPlanningSettings { ringDistance = 60f, ringHysteresis = 5f, maxRings = 10 };
        var corals = new[] { Coral(1, CoralType.BubbleCoral, 30f, 0f), Coral(2, CoralType.BubbleCoral, 61f, 0f) };
        var result = new List<PlantedCoral>();

        CoralPlanning.SelectRings(Vector3.zero, corals, settings, new HashSet<int>(), result);

        CollectionAssert.AreEqual(new[] { 1 }, result.Select(c => c.Id).ToArray());
    }

    [Test]
    public void SelectRings_NearestFirst_AtMostMaxRings()
    {
        var settings = new CoralPlanningSettings { ringDistance = 60f, ringHysteresis = 0f, maxRings = 2 };
        var corals = new[]
        {
            Coral(1, CoralType.BubbleCoral, 40f, 0f), Coral(2, CoralType.BubbleCoral, 10f, 0f),
            Coral(3, CoralType.BubbleCoral, 0f, 20f),
        };
        var result = new List<PlantedCoral>();

        CoralPlanning.SelectRings(Vector3.zero, corals, settings, null, result);

        CollectionAssert.AreEqual(new[] { 2, 3 }, result.Select(c => c.Id).ToArray());
    }

    [Test]
    public void SelectRings_HysteresisKeepsAShownRing_ButAddsNoNewOne()
    {
        var settings = new CoralPlanningSettings { ringDistance = 60f, ringHysteresis = 5f, maxRings = 10 };
        var corals = new[] { Coral(1, CoralType.BubbleCoral, 63f, 0f), Coral(2, CoralType.BubbleCoral, 0f, 63f) };
        var result = new List<PlantedCoral>();

        CoralPlanning.SelectRings(Vector3.zero, corals, settings, new HashSet<int> { 1 }, result);
        CollectionAssert.AreEqual(new[] { 1 }, result.Select(c => c.Id).ToArray());

        CoralPlanning.SelectRings(new Vector3(-3f, 0f, 0f), corals, settings, new HashSet<int> { 1 }, result);
        Assert.IsEmpty(result, "beyond distance + hysteresis it goes");
    }

    [Test]
    public void SelectRings_HysteresisKeepsAShownRingAgainstASlightlyCloserNewOne()
    {
        var settings = new CoralPlanningSettings { ringDistance = 60f, ringHysteresis = 5f, maxRings = 1 };
        var corals = new[] { Coral(1, CoralType.BubbleCoral, 22f, 0f), Coral(2, CoralType.BubbleCoral, 0f, 20f) };
        var result = new List<PlantedCoral>();

        CoralPlanning.SelectRings(Vector3.zero, corals, settings, new HashSet<int> { 1 }, result);
        CollectionAssert.AreEqual(new[] { 1 }, result.Select(c => c.Id).ToArray());

        CoralPlanning.SelectRings(Vector3.zero, corals, settings, new HashSet<int>(), result);
        CollectionAssert.AreEqual(new[] { 2 }, result.Select(c => c.Id).ToArray());
    }

    // ── Trash → coral ────────────────────────────────────────────────────────

    [Test]
    public void FindCoralFor_TheSortMustMatch()
    {
        var corals = new[] { Coral(1, CoralType.BubbleCoral, 0f, 0f), Coral(2, CoralType.StaghornCoral, 5f, 0f) };

        Assert.AreEqual(0, CoralDecomposition.FindCoralFor(new EcologyTrash(1, "Strohhalm", new Vector3(4f, 0f, 0f)), corals, Settings()));
        Assert.AreEqual(1, CoralDecomposition.FindCoralFor(new EcologyTrash(2, "pylon", new Vector3(1f, 0f, 0f)), corals, Settings()));
        Assert.AreEqual(-1, CoralDecomposition.FindCoralFor(new EcologyTrash(3, "fass", new Vector3(1f, 0f, 0f)), corals, Settings()));
    }

    [Test]
    public void FindCoralFor_TheNearestCoralInReach()
    {
        var corals = new[] { Coral(1, CoralType.BubbleCoral, 0f, 0f), Coral(2, CoralType.BubbleCoral, 20f, 0f) };

        Assert.AreEqual(1, CoralDecomposition.FindCoralFor(new EcologyTrash(1, "strohhalm", new Vector3(12f, 0f, 0f)), corals, Settings()));
        Assert.AreEqual(0, CoralDecomposition.FindCoralFor(new EcologyTrash(1, "strohhalm", new Vector3(8f, 0f, 0f)), corals, Settings()));
    }

    [Test]
    public void FindCoralFor_NoneOutsideTheRadius()
    {
        var corals = new[] { Coral(1, CoralType.BubbleCoral, 0f, 0f) };

        Assert.AreEqual(0, CoralDecomposition.FindCoralFor(new EcologyTrash(1, "strohhalm", new Vector3(14f, 30f, 0f)), corals, Settings()),
            "horizontal radius, height does not count");
        Assert.AreEqual(-1, CoralDecomposition.FindCoralFor(new EcologyTrash(1, "strohhalm", new Vector3(10f, 0f, 10.1f)), corals, Settings()));
    }

    [Test]
    public void FindCoralFor_NotGrownOrBusy_None()
    {
        var growing = new[] { Coral(1, CoralType.BubbleCoral, 0f, 0f, grown: false) };
        var grown = new[] { Coral(1, CoralType.BubbleCoral, 0f, 0f) };

        Assert.AreEqual(-1, CoralDecomposition.FindCoralFor(new EcologyTrash(1, "strohhalm", Vector3.one), growing, Settings()));
        Assert.AreEqual(-1, CoralDecomposition.FindCoralFor(new EcologyTrash(1, "strohhalm", Vector3.one, busy: true), grown, Settings()));
    }

    [Test]
    public void FindCoralFor_AgreesWithFindTarget()
    {
        CoralEcologySettings settings = Settings();
        PlantedCoral coral = Coral(1, CoralType.BubbleCoral, 0f, 0f);
        var trash = new List<EcologyTrash>
        {
            new EcologyTrash(1, "strohhalm", new Vector3(13.9f, 0f, 0f)),
            new EcologyTrash(2, "strohhalm", new Vector3(14.1f, 0f, 0f)),
        };

        int target = CoralDecomposition.FindTarget(coral.Position, settings.Find(coral.Type), trash, null);
        Assert.AreEqual(0, target);
        Assert.AreEqual(0, CoralDecomposition.FindCoralFor(trash[0], new[] { coral }, settings));
        Assert.AreEqual(-1, CoralDecomposition.FindCoralFor(trash[1], new[] { coral }, settings));
    }

    // ── Overlap at the plant cursor ──────────────────────────────────────────

    [Test]
    public void CountOverlaps_SameTypeWithinTwoRadii()
    {
        var corals = new[]
        {
            Coral(1, CoralType.BubbleCoral, 20f, 0f),
            Coral(2, CoralType.BubbleCoral, 27.9f, 0f, grown: false),
            Coral(3, CoralType.BubbleCoral, 28.1f, 0f),
            Coral(4, CoralType.StaghornCoral, 1f, 0f),
        };

        Assert.AreEqual(2, CoralPlanning.CountOverlaps(Vector3.zero, CoralType.BubbleCoral, corals, Settings()));
        Assert.AreEqual(1, CoralPlanning.CountOverlaps(Vector3.zero, CoralType.StaghornCoral, corals, Settings()));
        Assert.AreEqual(0, CoralPlanning.CountOverlaps(Vector3.zero, CoralType.RedCoral, corals, Settings()),
            "no ecology entry: no radius");
    }

    // ── Texts ────────────────────────────────────────────────────────────────

    [Test]
    public void Text_OneSort()
    {
        CoralDecomposeInfo info = CoralPlanningText.Describe(Settings(), CoralType.BubbleCoral,
            id => id == "strohhalm" ? "Strohhalm" : null);

        Assert.AreEqual("zersetzt: Strohhalm · 14 m", CoralPlanningText.Line(info));
        CollectionAssert.AreEqual(new[] { "strohhalm" }, info.TrashIds.ToArray());
    }

    [Test]
    public void Text_SeveralSorts_FallBackToTheTrashId()
    {
        CoralDecomposeInfo info = CoralPlanningText.Describe(Settings(), CoralType.StaghornCoral,
            id => id == "pylon" ? "Pylon" : null);

        Assert.AreEqual("absperrung, Pylon · 18 m", CoralPlanningText.Detail(info));
    }

    [Test]
    public void Text_NoEntryOrNoSettings_Empty()
    {
        Assert.IsTrue(CoralPlanningText.Describe(Settings(), CoralType.RedCoral, (System.Func<string, string>)null).IsEmpty);
        Assert.AreEqual(string.Empty, CoralPlanningText.Line(CoralPlanningText.Describe(null, CoralType.BubbleCoral,
            (System.Func<string, string>)null)));
        Assert.AreEqual(string.Empty, CoralPlanningText.Line(default));
    }

    [Test]
    public void Text_EntryWithoutSorts_SaysNothing()
    {
        var settings = new CoralEcologySettings
        {
            corals = new List<CoralEcologyEntry> { new CoralEcologyEntry(CoralType.TreeCoral, 16f, 20f, 3, 2, 6, Color.white) },
        };

        Assert.AreEqual("zersetzt: nichts · 16 m",
            CoralPlanningText.Line(CoralPlanningText.Describe(settings, CoralType.TreeCoral, (System.Func<string, string>)null)));
    }

    [Test]
    public void Text_RadiusOverlapAndTrashName()
    {
        Assert.AreEqual("14 m", CoralPlanningText.RadiusText(14.4f));
        Assert.AreEqual("15 m", CoralPlanningText.RadiusText(14.6f));
        Assert.AreEqual(string.Empty, CoralPlanningText.OverlapText(0));
        Assert.AreEqual("überlappt 1 gleichartige Koralle", CoralPlanningText.OverlapText(1));
        Assert.AreEqual("überlappt 3 gleichartige Korallen", CoralPlanningText.OverlapText(3));
        Assert.AreEqual("becher", CoralPlanningText.TrashName(null, "becher"));
    }

    [Test]
    public void DefaultSettings_HavePlanningDefaults()
    {
        CoralEcologySettings settings = CoralEcologySettings.CreateDefault();

        Assert.IsNotNull(settings.planning);
        Assert.AreEqual(60f, settings.planning.ringDistance);
        Assert.AreEqual("zersetzt: strohhalm · 14 m",
            CoralPlanningText.Line(CoralPlanningText.Describe(settings, CoralType.BubbleCoral, (TrashCatalog)null)));
    }
}
