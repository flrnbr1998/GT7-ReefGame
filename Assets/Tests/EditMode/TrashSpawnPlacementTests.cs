using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class TrashSpawnPlacementTests
{
    // 10×10 cells of 10 m from the origin (0, 0): x < 50 = "west" (zone 0, 5000 m²),
    // x ≥ 50 and z < 50 = "southeast" (zone 1, 2500 m²), the northeast quarter has no zone.
    private const int Samples = 2000;
    private static readonly Rect Area = new Rect(0f, 0f, 100f, 100f);

    private ReefZoneMap _map;
    private ReefZoneService _zones;
    private System.Random _random;

    [SetUp]
    public void SetUp()
    {
        _map = ScriptableObject.CreateInstance<ReefZoneMap>();
        _map.origin = Vector2.zero;
        _map.cellSize = 10f;
        _map.width = 10;
        _map.height = 10;
        _map.cells = new byte[100];
        for (int z = 0; z < 10; z++)
            for (int x = 0; x < 10; x++)
                _map.cells[z * 10 + x] = x < 5 ? (byte)0 : z < 5 ? (byte)1 : ReefZoneMap.NoZone;
        _map.zones = new List<ReefZoneDefinition>
        {
            new ReefZoneDefinition { zoneId = "sandplain_w", geology = ReefGeology.SandPlain, area = 5000f },
            new ReefZoneDefinition { zoneId = "rubble_se", geology = ReefGeology.RubbleField, area = 2500f },
        };
        _zones = new ReefZoneService(_map);
        _random = new System.Random(11);
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(_map);

    private static TrashSpawnPlacementSettings Settings(float minPlayerDistance = 15f, float bias = 0f, float margin = 0f)
    {
        TrashSpawnPlacementSettings settings = TrashSpawnPlacementSettings.Default;
        settings.minPlayerDistance = minPlayerDistance;
        settings.litteredZoneBias = bias;
        settings.edgeMarginFraction = margin;
        return settings;
    }

    private static float Ground(float x, float z) => -20f + 0.1f * x - 0.05f * z;

    private TrashSpawnPlacement Create(TrashSpawnPlacementSettings settings, IReefZoneService zones,
        TrashSpawnPlacement.DropProbe probe = null) =>
        new TrashSpawnPlacement(settings, Area, zones, Ground, () => (float)_random.NextDouble(), probe);

    private static float DistanceXZ(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    // ── Zones ─────────────────────────────────────────────────────────────────

    [Test]
    public void WithZones_EveryPointLiesInAZone_NeverInTheZonelessQuarter()
    {
        TrashSpawnPlacement placement = Create(Settings(), _zones);

        for (int i = 0; i < Samples; i++)
        {
            Vector3 point = placement.FindPosition(null);
            Assert.IsTrue(_zones.TryGetZoneAt(point, out _), $"{point} outside every zone");
            Assert.IsTrue(Area.Contains(new Vector2(point.x, point.z)), $"{point} outside the terrain");
        }
    }

    [Test]
    public void WithZones_SpreadOverAllZones_InProportionToTheirArea()
    {
        TrashSpawnPlacement placement = Create(Settings(bias: 0f), _zones);
        var counts = new Dictionary<string, int> { { "sandplain_w", 0 }, { "rubble_se", 0 } };

        for (int i = 0; i < Samples; i++)
            counts[_zones.GetZoneIdAt(placement.FindPosition(null))]++;

        float southeastShare = counts["rubble_se"] / (float)Samples;
        Assert.AreEqual(1f / 3f, southeastShare, 0.05f, "2500 m² of 7500 m²");
        Assert.Greater(counts["sandplain_w"], 0);
    }

    [Test]
    public void LitteredBias_FavoursTheLitteredZone()
    {
        var trash = new List<Vector3>();
        for (int i = 0; i < 20; i++) trash.Add(new Vector3(75f, -20f, 25f));
        _zones.TrackTrash(trash);

        TrashSpawnPlacement placement = Create(Settings(bias: 1f), _zones);
        int southeast = 0;
        for (int i = 0; i < Samples; i++)
            if (_zones.GetZoneIdAt(placement.FindPosition(null)) == "rubble_se") southeast++;

        // Weight ≈ 2 for the nearly-dirty zone, 1 for the clean one: 2 × 2500 / (5000 + 2 × 2500) = 0.5.
        Assert.AreEqual(0.5f, southeast / (float)Samples, 0.06f);
    }

    // ── Player distance ───────────────────────────────────────────────────────

    [Test]
    public void NeverCloserToThePlayerThanTheMinimumDistance()
    {
        var player = new Vector3(25f, -18f, 25f);
        TrashSpawnPlacement placement = Create(Settings(minPlayerDistance: 15f), _zones);

        for (int i = 0; i < Samples; i++)
            Assert.GreaterOrEqual(DistanceXZ(placement.FindPosition(player), player), 15f);
    }

    [Test]
    public void UnreachableDistance_StillSpawnsInAZone_AsFarAsPossibleFromThePlayer()
    {
        var player = new Vector3(0f, -20f, 0f);
        TrashSpawnPlacement placement = Create(Settings(minPlayerDistance: 1000f), _zones);

        Vector3 point = placement.FindPosition(player);

        Assert.IsTrue(_zones.TryGetZoneAt(point, out _));
        Assert.Greater(DistanceXZ(point, player), 40f, "farthest of the sampled candidates");
    }

    // ── Height, probe ─────────────────────────────────────────────────────────

    [Test]
    public void SpawnsAFewMetersAboveTheFloor()
    {
        TrashSpawnPlacement placement = Create(Settings(), _zones);

        for (int i = 0; i < Samples; i++)
        {
            Vector3 point = placement.FindPosition(null);
            float aboveGround = point.y - Ground(point.x, point.z);
            Assert.GreaterOrEqual(aboveGround, 3f - 1e-4f);
            Assert.LessOrEqual(aboveGround, 8f + 1e-4f);
        }
    }

    [Test]
    public void BlockedDrops_AreAvoided()
    {
        TrashSpawnPlacement placement = Create(Settings(), _zones, (point, ground) => point.x >= 50f);

        for (int i = 0; i < Samples; i++)
            Assert.GreaterOrEqual(placement.FindPosition(null).x, 50f);
    }

    // ── Fallback without zones ────────────────────────────────────────────────

    [Test]
    public void WithoutZones_UsesTheTerrainMinusTheEdgeMargin()
    {
        var withoutMap = new ReefZoneService(null);
        TrashSpawnPlacement placement = Create(Settings(margin: 0.05f), withoutMap);
        Assert.IsFalse(placement.UsesZones);

        bool reachedZonelessQuarter = false;
        for (int i = 0; i < Samples; i++)
        {
            Vector3 point = placement.FindPosition(null);
            Assert.That(point.x, Is.InRange(5f, 95f));
            Assert.That(point.z, Is.InRange(5f, 95f));
            if (point.x >= 50f && point.z >= 50f) reachedZonelessQuarter = true;
        }
        Assert.IsTrue(reachedZonelessQuarter, "without zones the whole terrain is used");
    }

    [Test]
    public void WithoutZoneService_StillKeepsThePlayerDistance()
    {
        var player = new Vector3(50f, -15f, 50f);
        TrashSpawnPlacement placement = Create(Settings(minPlayerDistance: 15f, margin: 0.05f), null);

        for (int i = 0; i < Samples; i++)
            Assert.GreaterOrEqual(DistanceXZ(placement.FindPosition(player), player), 15f);
    }
}

public class TrashSpawnConfigTests
{
    private TrashSpawnConfig _config;
    private readonly List<GameObject> _prefabs = new List<GameObject>();

    [SetUp]
    public void SetUp() => _config = ScriptableObject.CreateInstance<TrashSpawnConfig>();

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(_config);
        foreach (GameObject prefab in _prefabs) Object.DestroyImmediate(prefab);
        _prefabs.Clear();
    }

    private TrashSpawnSort AddSort(string trashId, float weight, int variants)
    {
        var sort = new TrashSpawnSort { trashId = trashId, weight = weight };
        for (int i = 0; i < variants; i++)
        {
            var prefab = new GameObject($"{trashId}_{i}");
            _prefabs.Add(prefab);
            sort.prefabs.Add(prefab);
        }
        _config.sorts.Add(sort);
        return sort;
    }

    private Dictionary<string, int> CountPicks(int steps)
    {
        var counts = new Dictionary<string, int>();
        for (int i = 0; i < steps; i++)
        {
            float roll = (i + 0.5f) / steps;
            GameObject picked = _config.Pick(roll, roll * 7.31f % 1f);
            string sortId = picked.name.Substring(0, picked.name.LastIndexOf('_'));
            counts[sortId] = counts.TryGetValue(sortId, out int n) ? n + 1 : 1;
        }
        return counts;
    }

    [Test]
    public void Pick_IsWeightedBySort_NotByNumberOfVariants()
    {
        AddSort("becher", 3f, 1);
        AddSort("fass", 1f, 7);

        Dictionary<string, int> counts = CountPicks(1000);

        Assert.AreEqual(750, counts["becher"], 2);
        Assert.AreEqual(250, counts["fass"], 2);
    }

    [Test]
    public void Pick_SpreadsOverAllVariantsOfASort()
    {
        TrashSpawnSort fass = AddSort("fass", 1f, 4);
        var seen = new HashSet<GameObject>();

        for (int i = 0; i < 4; i++) seen.Add(_config.Pick(0.5f, (i + 0.5f) / 4f));
        seen.Add(_config.Pick(1f, 1f));

        Assert.AreEqual(4, seen.Count);
        CollectionAssert.IsSubsetOf(seen, fass.prefabs);
    }

    [Test]
    public void Pick_SkipsSortsWithoutWeightOrPrefabs()
    {
        AddSort("stuhl", 0f, 2);
        AddSort("tisch", 2f, 0);
        TrashSpawnSort pylon = AddSort("pylon", 1f, 1);
        pylon.prefabs.Insert(0, null);

        Assert.IsTrue(_config.CanSpawn);
        for (int i = 0; i <= 10; i++)
            Assert.AreSame(pylon.prefabs[1], _config.Pick(i / 10f, i / 10f));
    }

    [Test]
    public void Pick_NothingSpawnable_ReturnsNull()
    {
        AddSort("stuhl", 0f, 1);
        Assert.IsFalse(_config.CanSpawn);
        Assert.IsNull(_config.Pick(0.3f, 0.3f));
    }

    [Test]
    public void FindSort_IsCaseInsensitive()
    {
        AddSort("becher", 1f, 1);
        Assert.IsNotNull(_config.FindSort(" Becher "));
        Assert.IsNull(_config.FindSort("fass"));
    }
}
