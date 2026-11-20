using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class ReefZoneBuilderTests
{
    private const float Cell = 5f;
    private static readonly Vector2 Origin = new Vector2(0f, 0f);

    private struct Sample
    {
        public float height;
        public float slope;
        public float rock;
        public float landmark;

        public static Sample Sand(float height = 0.4f) => new Sample { height = height, landmark = float.PositiveInfinity };
        public static Sample Rock(float slope = 0f) => new Sample { height = 0.4f, slope = slope, rock = 1f, landmark = float.PositiveInfinity };
    }

    private static ReefZoneBakeInput Grid(int width, int height, Func<int, int, Sample> sample)
    {
        var input = new ReefZoneBakeInput(width, height, Cell, Origin);
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int i = y * width + x;
            Sample s = sample(x, y);
            input.relativeHeight[i] = s.height;
            input.floorHeight[i] = -20f - s.height * 10f;
            input.slopeDegrees[i] = s.slope;
            input.rockWeight[i] = s.rock;
            input.landmarkDistance[i] = s.landmark;
        }
        return input;
    }

    private static ReefZoneRules Rules(float minArea = 500f, int smoothing = 0, int maxZones = 10) =>
        new ReefZoneRules { minZoneArea = minArea, smoothingPasses = smoothing, maxZones = maxZones };

    private static ReefZoneSeed Find(ReefZoneBakeResult result, ReefGeology geology) =>
        result.zones.Find(zone => zone.geology == geology);

    private static int ZoneAt(ReefZoneBakeResult result, Vector2 world) =>
        result.cells[Mathf.FloorToInt((world.y - Origin.y) / Cell) * result.width + Mathf.FloorToInt((world.x - Origin.x) / Cell)];

    // ── Classification ────────────────────────────────────────────────────────

    [Test]
    public void Classify_FollowsTheRuleOrder()
    {
        var rules = new ReefZoneRules();
        float far = float.PositiveInfinity;
        Assert.AreEqual(ReefGeology.ReefFringe, ReefZoneBuilder.Classify(0.5f, 40f, 1f, rules.fringeWidth, rules), "fringe beats slope");
        Assert.AreEqual(ReefGeology.Escarpment, ReefZoneBuilder.Classify(0.1f, rules.escarpmentSlope, 0f, far, rules), "slope beats depth");
        Assert.AreEqual(ReefGeology.DeepChannel, ReefZoneBuilder.Classify(rules.channelHeight, 5f, 1f, far, rules));
        Assert.AreEqual(ReefGeology.RubbleField, ReefZoneBuilder.Classify(0.5f, rules.rubbleSlope, 1f, far, rules));
        Assert.AreEqual(ReefGeology.RockPlateau, ReefZoneBuilder.Classify(0.5f, rules.rubbleSlope - 1f, rules.rockWeight, far, rules));
        Assert.AreEqual(ReefGeology.Sandbank, ReefZoneBuilder.Classify(rules.sandbankHeight, 2f, 0f, far, rules));
        Assert.AreEqual(ReefGeology.SandPlain, ReefZoneBuilder.Classify(0.4f, 2f, 0f, far, rules));
    }

    // ── Regions ───────────────────────────────────────────────────────────────

    [Test]
    public void Build_TwoHalves_GiveTwoZonesNamedWithoutDirection()
    {
        ReefZoneBakeResult result = ReefZoneBuilder.Build(
            Grid(40, 20, (x, y) => x < 20 ? Sample.Sand() : Sample.Rock()), Rules());

        Assert.AreEqual(2, result.zones.Count);
        ReefZoneSeed sand = Find(result, ReefGeology.SandPlain);
        ReefZoneSeed rock = Find(result, ReefGeology.RockPlateau);
        Assert.AreEqual("sandplain_w", sand.zoneId);
        Assert.AreEqual("Sandebene", sand.autoName);
        Assert.AreEqual("rockplateau_e", rock.zoneId);
        Assert.AreEqual("Felsplateau", rock.autoName);
        Assert.AreEqual(400 * Cell * Cell, sand.area, 1e-3f);
        Assert.AreEqual(new Vector2(50f, 50f), sand.centroid);
        Assert.AreEqual(-24f, sand.averageFloorHeight, 1e-4f);
    }

    [Test]
    public void Build_SameGeologyTwice_IsNamedByDirection()
    {
        ReefZoneBakeResult result = ReefZoneBuilder.Build(
            Grid(60, 20, (x, y) => x >= 20 && x < 40 ? Sample.Rock() : Sample.Sand()), Rules());

        Assert.AreEqual(3, result.zones.Count);
        var names = result.zones.ConvertAll(zone => zone.autoName);
        CollectionAssert.AreEquivalent(new[] { "Westliche Sandebene", "Östliche Sandebene", "Felsplateau" }, names);
        CollectionAssert.AreEquivalent(new[] { "sandplain_w", "sandplain_e", "rockplateau_c" }, result.zones.ConvertAll(zone => zone.zoneId));
    }

    [Test]
    public void Build_RegionBelowMinimumArea_IsAbsorbedByItsNeighbour()
    {
        // 2×2 cells = 100 m² of rock in a sand plain.
        ReefZoneBakeResult result = ReefZoneBuilder.Build(
            Grid(30, 30, (x, y) => x >= 14 && x < 16 && y >= 14 && y < 16 ? Sample.Rock() : Sample.Sand()), Rules(minArea: 500f));

        Assert.AreEqual(1, result.zones.Count);
        Assert.AreEqual(ReefGeology.SandPlain, result.zones[0].geology);
        Assert.AreEqual(2, result.initialRegionCount);
        foreach (int zone in result.cells) Assert.AreEqual(0, zone);
    }

    [Test]
    public void Build_SmallestRegionGoesToTheLargestNeighbour()
    {
        // Sand | small rock strip | large sandbank: the strip touches both and joins the bigger sandbank.
        ReefZoneBakeResult result = ReefZoneBuilder.Build(
            Grid(50, 20, (x, y) => x < 15 ? Sample.Sand() : x < 17 ? Sample.Rock() : Sample.Sand(0.8f)), Rules(minArea: 1200f));

        Assert.AreEqual(2, result.zones.Count);
        ReefZoneSeed bank = Find(result, ReefGeology.Sandbank);
        Assert.AreEqual((50 - 15) * 20, bank.cellCount);
        Assert.IsNull(Find(result, ReefGeology.RockPlateau));
    }

    [Test]
    public void MajorityFilter_RemovesSingleCellSpecks()
    {
        ReefZoneBakeResult result = ReefZoneBuilder.Build(
            Grid(20, 20, (x, y) => x == 7 && y == 7 ? Sample.Rock() : Sample.Sand()), Rules(minArea: 0f, smoothing: 1));

        Assert.AreEqual(1, result.zones.Count);
        Assert.AreEqual(1, result.initialRegionCount, "the speck is gone before regions are formed");
    }

    [Test]
    public void Build_NeverExceedsMaxZones_AndCoversEveryCell()
    {
        Sample[] bands = { Sample.Sand(), Sample.Rock(), Sample.Sand(0.8f) };
        ReefZoneBakeResult result = ReefZoneBuilder.Build(
            Grid(40, 10, (x, y) => bands[(x / 4) % bands.Length]), Rules(minArea: 0f, maxZones: 4));

        Assert.LessOrEqual(result.zones.Count, 4);
        Assert.AreEqual(10, result.initialRegionCount);
        int total = 0;
        foreach (ReefZoneSeed zone in result.zones) total += zone.cellCount;
        Assert.AreEqual(40 * 10, total);
        foreach (int zone in result.cells) Assert.That(zone, Is.InRange(0, result.zones.Count - 1));
    }

    [Test]
    public void Build_ZonesAreSortedLargestFirst()
    {
        ReefZoneBakeResult result = ReefZoneBuilder.Build(
            Grid(50, 20, (x, y) => x < 15 ? Sample.Rock() : Sample.Sand()), Rules());

        Assert.AreEqual(ReefGeology.SandPlain, result.zones[0].geology);
        Assert.Greater(result.zones[0].area, result.zones[1].area);
    }

    [Test]
    public void LabelPoint_LiesInsideItsZone_EvenForACrescent()
    {
        // A rock "C" open to the east around a sand core: the C's centroid falls into the sand.
        ReefZoneBakeResult result = ReefZoneBuilder.Build(Grid(30, 30, (x, y) =>
            x >= 10 && y >= 8 && y < 22 ? Sample.Sand() : Sample.Rock()), Rules());

        for (int z = 0; z < result.zones.Count; z++)
            Assert.AreEqual(z, ZoneAt(result, result.zones[z].labelPoint), result.zones[z].autoName);

        ReefZoneSeed rock = Find(result, ReefGeology.RockPlateau);
        Assert.AreNotEqual(result.zones.IndexOf(rock), ZoneAt(result, rock.centroid), "test premise: centroid outside");
    }

    [Test]
    public void LandmarkDistance_FormsAReefFringe()
    {
        ReefZoneBakeResult result = ReefZoneBuilder.Build(Grid(30, 30, (x, y) =>
        {
            Sample sample = Sample.Sand();
            float distance = new Vector2(x - 15, y - 15).magnitude * Cell;
            sample.landmark = distance;
            return sample;
        }), new ReefZoneRules { fringeWidth = 30f, minZoneArea = 500f, smoothingPasses = 0 });

        ReefZoneSeed fringe = Find(result, ReefGeology.ReefFringe);
        Assert.IsNotNull(fringe);
        Assert.AreEqual("fringe_c", fringe.zoneId);
        Assert.AreEqual("Riffsaum", fringe.autoName);
    }
}
