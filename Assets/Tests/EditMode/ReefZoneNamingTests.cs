using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class ReefZoneNamingTests
{
    private static readonly Vector2 Half = new Vector2(100f, 100f);

    [TestCase(0f, 80f, CompassDirection.North)]
    [TestCase(60f, 60f, CompassDirection.NorthEast)]
    [TestCase(80f, 0f, CompassDirection.East)]
    [TestCase(60f, -60f, CompassDirection.SouthEast)]
    [TestCase(0f, -80f, CompassDirection.South)]
    [TestCase(-60f, -60f, CompassDirection.SouthWest)]
    [TestCase(-80f, 0f, CompassDirection.West)]
    [TestCase(-60f, 60f, CompassDirection.NorthWest)]
    [TestCase(10f, -15f, CompassDirection.Center)]
    public void DirectionOf_NorthIsPlusZ_EastIsPlusX(float x, float z, CompassDirection expected) =>
        Assert.AreEqual(expected, ReefZoneNaming.DirectionOf(new Vector2(x, z), Half, 0.25f));

    [Test]
    public void DirectionOf_NormalizesByTheTerrainShape()
    {
        // 50 m east on a narrow terrain is far out, 50 m north on its long side is not.
        var narrow = new Vector2(60f, 400f);
        Assert.AreEqual(CompassDirection.East, ReefZoneNaming.DirectionOf(new Vector2(50f, 50f), narrow, 0.25f));
    }

    [Test]
    public void Name_UsesTheGrammaticalGender()
    {
        Assert.AreEqual("Nördliche Sandebene", ReefZoneNaming.Name(ReefGeology.SandPlain, CompassDirection.North, true));
        Assert.AreEqual("Nordöstliches Felsplateau", ReefZoneNaming.Name(ReefGeology.RockPlateau, CompassDirection.NorthEast, true));
        Assert.AreEqual("Westlicher Riffsaum", ReefZoneNaming.Name(ReefGeology.ReefFringe, CompassDirection.West, true));
        Assert.AreEqual("Südliches Geröllfeld", ReefZoneNaming.Name(ReefGeology.RubbleField, CompassDirection.South, true));
        Assert.AreEqual("Mittlere Abbruchkante", ReefZoneNaming.Name(ReefGeology.Escarpment, CompassDirection.Center, true));
    }

    [Test]
    public void Name_DeepChannel_DropsItsAdjectiveOnlyWithADirection()
    {
        Assert.AreEqual("Tiefe Rinne", ReefZoneNaming.Name(ReefGeology.DeepChannel, CompassDirection.East, false));
        Assert.AreEqual("Östliche Rinne", ReefZoneNaming.Name(ReefGeology.DeepChannel, CompassDirection.East, true));
    }

    [Test]
    public void ZoneId_ContainsGeologyAndDirection()
    {
        Assert.AreEqual("escarpment_n", ReefZoneNaming.ZoneId(ReefGeology.Escarpment, CompassDirection.North));
        Assert.AreEqual("channel_sw_2", ReefZoneNaming.ZoneId(ReefGeology.DeepChannel, CompassDirection.SouthWest, 1));
    }

    [Test]
    public void Assign_NamesWithDirectionOnlyWhenTheGeologyRepeats_AndNumbersDuplicates()
    {
        var seeds = new List<ReefZoneSeed>
        {
            new ReefZoneSeed { geology = ReefGeology.SandPlain, centroid = new Vector2(-10f, 90f) },
            new ReefZoneSeed { geology = ReefGeology.SandPlain, centroid = new Vector2(10f, 70f) },
            new ReefZoneSeed { geology = ReefGeology.Escarpment, centroid = new Vector2(0f, -90f) },
            new ReefZoneSeed { geology = ReefGeology.SandPlain, centroid = new Vector2(-90f, 0f) },
        };

        ReefZoneNaming.Assign(seeds, Vector2.zero, Half, 0.25f);

        Assert.AreEqual("sandplain_n", seeds[0].zoneId);
        Assert.AreEqual("Nördliche Sandebene", seeds[0].autoName);
        Assert.AreEqual("sandplain_n_2", seeds[1].zoneId);
        Assert.AreEqual("Nördliche Sandebene II", seeds[1].autoName);
        Assert.AreEqual("escarpment_s", seeds[2].zoneId);
        Assert.AreEqual("Abbruchkante", seeds[2].autoName);
        Assert.AreEqual("Westliche Sandebene", seeds[3].autoName);
        Assert.AreEqual(CompassDirection.West, seeds[3].direction);
    }

    [Test]
    public void GeologyKeys_AreUniqueAndLowerCase()
    {
        var keys = new HashSet<string>();
        foreach (ReefGeology geology in System.Enum.GetValues(typeof(ReefGeology)))
        {
            string key = ReefGeologyNames.Key(geology);
            Assert.AreEqual(key.ToLowerInvariant(), key);
            Assert.IsTrue(keys.Add(key), key);
        }
    }
}
