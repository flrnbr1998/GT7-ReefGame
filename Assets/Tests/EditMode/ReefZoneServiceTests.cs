using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class ReefZoneServiceTests
{
    // 4×2 cells of 10 m from the origin (100, 200): x 100–120 = "west" (zone 0), x 120–140 = "east" (zone 1),
    // except the top-right cell, which has no zone.
    private ReefZoneMap _map;
    private ReefZoneService _service;
    private readonly List<(IReefZone previous, IReefZone current)> _changes = new List<(IReefZone, IReefZone)>();
    private readonly List<IReefZone> _cleanlinessChanges = new List<IReefZone>();

    [SetUp]
    public void SetUp()
    {
        _map = ScriptableObject.CreateInstance<ReefZoneMap>();
        _map.origin = new Vector2(100f, 200f);
        _map.cellSize = 10f;
        _map.width = 4;
        _map.height = 2;
        _map.cells = new byte[] { 0, 0, 1, 1, 0, 0, 1, ReefZoneMap.NoZone };
        _map.zones = new List<ReefZoneDefinition>
        {
            new ReefZoneDefinition { zoneId = "sandplain_w", displayName = "Westliche Sandebene", geology = ReefGeology.SandPlain, area = 10000f },
            new ReefZoneDefinition { zoneId = "escarpment_e", displayName = "", autoName = "Abbruchkante", geology = ReefGeology.Escarpment, area = 40000f },
        };
        _service = CreateService(_map);
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(_map);

    private ReefZoneService CreateService(ReefZoneMap map)
    {
        _changes.Clear();
        _cleanlinessChanges.Clear();
        var service = new ReefZoneService(map);
        service.OnPlayerZoneChanged += (previous, current) => _changes.Add((previous, current));
        service.OnZoneCleanlinessChanged += zone => _cleanlinessChanges.Add(zone);
        return service;
    }

    private static Vector3 At(float x, float z) => new Vector3(x, -30f, z);

    // ── Lookup ────────────────────────────────────────────────────────────────

    [Test]
    public void Lookup_FindsZoneByXZ_IgnoringHeight()
    {
        Assert.IsTrue(_service.TryGetZoneAt(new Vector3(105f, 500f, 215f), out IReefZone zone));
        Assert.AreEqual("sandplain_w", zone.ZoneId);
        Assert.AreEqual("escarpment_e", _service.GetZoneIdAt(At(135f, 205f)));
    }

    [Test]
    public void Lookup_CellBorderBelongsToTheUpperCell()
    {
        Assert.AreEqual("escarpment_e", _service.GetZoneIdAt(At(120f, 205f)));
        Assert.AreEqual("sandplain_w", _service.GetZoneIdAt(At(119.99f, 205f)));
        Assert.AreEqual("sandplain_w", _service.GetZoneIdAt(At(100f, 200f)));
    }

    [Test]
    public void Lookup_OutsideTheGridOrOnEmptyCell_FindsNothing()
    {
        Assert.IsFalse(_service.TryGetZoneAt(At(99.9f, 205f), out IReefZone zone));
        Assert.IsNull(zone);
        Assert.IsFalse(_service.TryGetZoneAt(At(140f, 205f), out _));
        Assert.IsFalse(_service.TryGetZoneAt(At(105f, 220f), out _));
        Assert.IsFalse(_service.TryGetZoneAt(At(105f, 199f), out _));
        Assert.AreEqual(string.Empty, _service.GetZoneIdAt(At(135f, 215f)), "cell without zone");
    }

    [Test]
    public void GetZone_IsCaseInsensitive_AndNullForUnknownIds()
    {
        Assert.AreEqual("sandplain_w", _service.GetZone(" SandPlain_W ").ZoneId);
        Assert.IsNull(_service.GetZone("rubble_n"));
        Assert.IsNull(_service.GetZone(""));
        Assert.IsNull(_service.GetZone(null));
    }

    [Test]
    public void DisplayName_FallsBackToAutoName()
    {
        Assert.AreEqual("Westliche Sandebene", _service.Zones[0].DisplayName);
        Assert.AreEqual("Abbruchkante", _service.Zones[1].DisplayName);
        Assert.AreEqual("Abbruchkante", _service.Zones[1].GeologyName);
    }

    [Test]
    public void WithoutMap_ServiceHasNoZones_AndNeverFires()
    {
        ReefZoneService service = CreateService(null);
        service.TrackPlayer(At(105f, 205f), 1f);
        service.TrackTrash(new[] { At(105f, 205f) });

        Assert.IsFalse(service.HasZones);
        Assert.AreEqual(0, service.Zones.Count);
        Assert.IsFalse(service.TryGetZoneAt(At(105f, 205f), out _));
        Assert.AreEqual(string.Empty, service.GetZoneIdAt(At(105f, 205f)));
        Assert.IsNull(service.PlayerZone);
        Assert.AreEqual(0, _changes.Count);
        Assert.AreEqual(0, _cleanlinessChanges.Count);
    }

    [Test]
    public void InvalidMap_IsTreatedAsNoMap()
    {
        _map.cells = new byte[3];
        Assert.IsFalse(CreateService(_map).HasZones);
    }

    // ── Player zone hysteresis ────────────────────────────────────────────────

    [Test]
    public void StartZone_IsSetOnTheFirstSample()
    {
        _service.TrackPlayer(At(105f, 205f), 0.016f);

        Assert.AreEqual("sandplain_w", _service.PlayerZone.ZoneId);
        Assert.AreEqual(1, _changes.Count);
        Assert.IsNull(_changes[0].previous);
    }

    [Test]
    public void CrossingTheBorderBriefly_DoesNotChangeTheZone()
    {
        _service.TrackPlayer(At(118f, 205f), 0.1f);
        for (int i = 0; i < 10; i++)
        {
            _service.TrackPlayer(At(121f, 205f), 0.1f);
            _service.TrackPlayer(At(119f, 205f), 0.1f);
        }

        Assert.AreEqual("sandplain_w", _service.PlayerZone.ZoneId);
        Assert.AreEqual(1, _changes.Count);
    }

    [Test]
    public void StayingInTheNewZone_ChangesAfterTheDwellTime()
    {
        _service.TrackPlayer(At(118f, 205f), 0.1f);
        _service.TrackPlayer(At(121f, 205f), 0.1f);
        for (int i = 0; i < 14; i++) _service.TrackPlayer(At(121f, 205f), 0.1f);
        Assert.AreEqual("sandplain_w", _service.PlayerZone.ZoneId, "1.4 s is not enough");

        _service.TrackPlayer(At(121f, 205f), 0.2f);
        Assert.AreEqual("escarpment_e", _service.PlayerZone.ZoneId);
        Assert.AreEqual("sandplain_w", _changes[1].previous.ZoneId);
    }

    [Test]
    public void SwimmingIntoTheNewZone_ChangesBeforeTheDwellTime()
    {
        _service.TrackPlayer(At(118f, 205f), 0.1f);
        _service.TrackPlayer(At(120.5f, 205f), 0.1f);
        _service.TrackPlayer(At(122f, 205f), 0.1f);
        Assert.AreEqual("sandplain_w", _service.PlayerZone.ZoneId, "1.5 m into the zone");

        _service.TrackPlayer(At(120.5f + ReefZoneService.PlayerZoneDwellDistance, 205f), 0.1f);
        Assert.AreEqual("escarpment_e", _service.PlayerZone.ZoneId);
    }

    [Test]
    public void LeavingTheGrid_ClearsThePlayerZoneAfterTheDwellTime()
    {
        _service.TrackPlayer(At(101f, 205f), 0.1f);
        _service.TrackPlayer(At(99f, 205f), 0.1f);
        _service.TrackPlayer(At(99f, 205f), 2f);

        Assert.IsNull(_service.PlayerZone);
        Assert.AreEqual("sandplain_w", _changes[1].previous.ZoneId);
        Assert.IsNull(_changes[1].current);
    }

    // ── Trash and cleanliness ─────────────────────────────────────────────────

    [Test]
    public void TrackTrash_CountsPerZone_AndFiresOnlyForChangedZones()
    {
        _service.TrackTrash(new[] { At(105f, 205f), At(106f, 215f), At(135f, 205f), At(50f, 50f), At(135f, 215f) });

        Assert.AreEqual(2, _service.Zones[0].TrashCount);
        Assert.AreEqual(1, _service.Zones[1].TrashCount);
        Assert.AreEqual(2, _cleanlinessChanges.Count);

        _cleanlinessChanges.Clear();
        _service.TrackTrash(new[] { At(105f, 205f), At(106f, 215f) });
        Assert.AreEqual(1, _cleanlinessChanges.Count);
        Assert.AreEqual("escarpment_e", _cleanlinessChanges[0].ZoneId);
        Assert.AreEqual(0, _service.Zones[1].TrashCount);
        Assert.AreEqual(1f, _service.Zones[1].Cleanliness);
        Assert.AreEqual(ReefZoneCleanlinessLevel.Clean, _service.Zones[1].CleanlinessLevel);

        _cleanlinessChanges.Clear();
        _service.TrackTrash(new[] { At(106f, 215f), At(105f, 205f) });
        Assert.AreEqual(0, _cleanlinessChanges.Count, "same counts, other order");
    }

    [Test]
    public void TrackTrash_UpdatesCleanlinessFromTheFormula()
    {
        _service.TrackTrash(new[] { At(105f, 205f) });
        IReefZone zone = _service.Zones[0];
        Assert.AreEqual(ReefZoneCleanliness.FromTrash(1, zone.Area), zone.Cleanliness, 1e-6f);
        Assert.AreEqual(ReefZoneCleanliness.Level(zone.Cleanliness, 1), zone.CleanlinessLevel);
    }

    [Test]
    public void Cleanliness_IsOneWithoutTrash_AndHalfAtTheReferenceDensity()
    {
        Assert.AreEqual(1f, ReefZoneCleanliness.FromTrash(0, 10000f));
        Assert.AreEqual(0.5f, ReefZoneCleanliness.FromTrash(1, 10000f / ReefZoneCleanliness.HalfCleanTrashPerHectare), 1e-5f);
        Assert.Greater(ReefZoneCleanliness.FromTrash(1, 10000f), 0f);
    }

    [Test]
    public void Cleanliness_IsNormalizedByArea()
    {
        float small = ReefZoneCleanliness.FromTrash(5, 20000f);
        float large = ReefZoneCleanliness.FromTrash(5, 200000f);
        Assert.Greater(large, small);
        Assert.AreEqual(ReefZoneCleanliness.FromTrash(1, 20000f), ReefZoneCleanliness.FromTrash(10, 200000f), 1e-5f);
    }

    [Test]
    public void CleanlinessLevel_UsesTheThresholds()
    {
        Assert.AreEqual(ReefZoneCleanlinessLevel.Clean, ReefZoneCleanliness.Level(1f, 0));
        Assert.AreEqual(ReefZoneCleanlinessLevel.LightlyLittered, ReefZoneCleanliness.Level(ReefZoneCleanliness.LightlyLitteredFrom, 1));
        Assert.AreEqual(ReefZoneCleanlinessLevel.Littered, ReefZoneCleanliness.Level(ReefZoneCleanliness.LightlyLitteredFrom - 0.01f, 3));
        Assert.AreEqual(ReefZoneCleanlinessLevel.Littered, ReefZoneCleanliness.Level(ReefZoneCleanliness.LitteredFrom, 3));
        Assert.AreEqual(ReefZoneCleanlinessLevel.HeavilyLittered, ReefZoneCleanliness.Level(ReefZoneCleanliness.LitteredFrom - 0.01f, 9));
        Assert.AreEqual("stark vermüllt", ReefZoneCleanliness.Describe(ReefZoneCleanlinessLevel.HeavilyLittered));
    }
}
