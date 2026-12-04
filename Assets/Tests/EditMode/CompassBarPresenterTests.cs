using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class CompassBarPresenterTests
{
    private sealed class FakeView : ICompassBarView
    {
        public float HalfWidth => 300f;
        public bool Visible;
        public float Alpha;
        public int HeadingCalls;
        public float LastHeading;
        public readonly List<CompassMarkerLine> Markers = new List<CompassMarkerLine>();

        public void Configure(float tickSpacing, float edgeFadeFraction) { }
        public void SetVisible(bool visible) => Visible = visible;
        public void SetAlpha(float alpha) => Alpha = alpha;

        public void SetHeading(float heading, float fieldOfView)
        {
            HeadingCalls++;
            LastHeading = heading;
        }

        public void SetMarkers(IReadOnlyList<CompassMarkerLine> markers)
        {
            Markers.Clear();
            foreach (CompassMarkerLine line in markers) Markers.Add(line);
        }
    }

    private sealed class FakeSource : IWorldMarkerSource
    {
        public readonly List<CompassMarker> Givers = new List<CompassMarker>();
        public readonly List<CompassMarker> Landmarks = new List<CompassMarker>();
        public readonly List<CompassMarker> Zones = new List<CompassMarker>();
        public readonly List<Vector3> Trash = new List<Vector3>();
        public int TrashCalls;
        public int SiteCalls;

        public event Action OnMarkersChanged;
        public event Action OnTrashChanged;

        public void RaiseTrash() => OnTrashChanged?.Invoke();
        public void RaiseMarkers() => OnMarkersChanged?.Invoke();

        public void CollectQuestGivers(List<CompassMarker> into)
        {
            SiteCalls++;
            into.AddRange(Givers);
        }

        public void CollectLandmarks(List<CompassMarker> into) => into.AddRange(Landmarks);
        public void CollectQuestZones(List<CompassMarker> into) => into.AddRange(Zones);

        public void CollectTrash(List<Vector3> into)
        {
            TrashCalls++;
            into.AddRange(Trash);
        }
    }

    private FakeView _view;
    private FakeSource _source;
    private CompassBarConfig _config;
    private CompassBarPresenter _presenter;

    private static readonly Vector3 North = Vector3.forward;
    private static readonly CompassBarCover Free = default;

    [SetUp]
    public void SetUp()
    {
        _view = new FakeView();
        _source = new FakeSource();
        _config = ScriptableObject.CreateInstance<CompassBarConfig>();
        _config.fadeInSeconds = 0f;
        _config.fadeOutSeconds = 0f;
        _presenter = new CompassBarPresenter(_view, _source, _config);
    }

    [TearDown]
    public void TearDown()
    {
        _presenter.Dispose();
        UnityEngine.Object.DestroyImmediate(_config);
    }

    private void Tick(CompassBarCover cover = default, float dt = 0.016f) =>
        _presenter.Tick(dt, cover, North, Vector3.zero);

    [Test]
    public void StartsHidden_ShowsWhenNothingCovers()
    {
        Assert.IsFalse(_view.Visible);
        Tick();
        Assert.IsTrue(_view.Visible);
        Assert.AreEqual(1f, _view.Alpha);
        Assert.AreEqual(0f, _view.LastHeading, 0.01f);
    }

    [TestCase(true, false, false, false)]
    [TestCase(false, true, false, false)]
    [TestCase(false, false, true, false)]
    [TestCase(false, false, false, true)]
    public void HidesWhileAnythingCoversTheScreen(bool dialog, bool inventory, bool trade, bool pause)
    {
        Tick();
        Tick(new CompassBarCover { dialog = dialog, inventory = inventory, trade = trade, pause = pause });
        Assert.IsFalse(_view.Visible);
        Assert.AreEqual(0f, _view.Alpha);

        int headings = _view.HeadingCalls;
        Tick(new CompassBarCover { dialog = dialog, inventory = inventory, trade = trade, pause = pause });
        Assert.AreEqual(headings, _view.HeadingCalls, "no layout work while hidden");

        Tick();
        Assert.IsTrue(_view.Visible);
    }

    [Test]
    public void FadesWithUnscaledTime()
    {
        _config.fadeInSeconds = 0.2f;
        Tick(Free, 0.1f);
        Assert.AreEqual(0.5f, _view.Alpha, 1e-4f);
        Tick(Free, 0.2f);
        Assert.AreEqual(1f, _view.Alpha, 1e-4f);
    }

    [Test]
    public void QuestGivers_AvailableAndActiveShown_NoneOnlyOnTheMap()
    {
        _source.Givers.Add(Giver(new Vector3(-10f, 0f, 100f), QuestGiverMarkerState.Available));
        _source.Givers.Add(Giver(new Vector3(30f, 0f, 100f), QuestGiverMarkerState.Active));
        _source.Givers.Add(Giver(new Vector3(60f, 0f, 100f), QuestGiverMarkerState.None));
        Tick();

        List<CompassMarkerLine> givers = _view.Markers.FindAll(l => l.kind == CompassMarkerKind.QuestGiver);
        Assert.AreEqual(2, givers.Count);
        Assert.IsTrue(givers.Exists(l => l.giverState == QuestGiverMarkerState.Available && l.delta < 0f));
        Assert.IsTrue(givers.Exists(l => l.giverState == QuestGiverMarkerState.Active && l.delta > 0f));
    }

    [Test]
    public void QuestGivers_FarAwayStillShown_BehindNot()
    {
        _source.Givers.Add(Giver(new Vector3(0f, 0f, 5000f), QuestGiverMarkerState.Available));
        _source.Givers.Add(Giver(new Vector3(0f, 0f, -50f), QuestGiverMarkerState.Available));
        Tick();
        Assert.AreEqual(1, _view.Markers.Count);
        Assert.AreEqual(0f, _view.Markers[0].x, 1e-3f);
    }

    [Test]
    public void QuestZone_BehindSticksToTheEdge()
    {
        _source.Zones.Add(CompassMarker.QuestZone(new Vector3(10f, 0f, -100f), "Nördliche Abbruchkante"));
        Tick();
        Assert.AreEqual(1, _view.Markers.Count);
        CompassMarkerLine zone = _view.Markers[0];
        Assert.IsTrue(zone.clamped);
        Assert.Greater(zone.delta, 0f, "behind on the right → right end");
        Assert.AreEqual(_config.fieldOfView * 0.5f - _config.edgeClampInset, zone.delta, 1e-3f);
        Assert.IsNull(zone.distanceLabel, "clamped markers show no distance");
        Assert.IsNull(zone.label);
    }

    [Test]
    public void Landmark_NameOnlyNearTheCentre_DistanceForCentreMost()
    {
        _source.Landmarks.Add(CompassMarker.Landmark(new Vector3(0f, 0f, 42f), "Gelbes Riff", Color.yellow));
        _source.Landmarks.Add(CompassMarker.Landmark(new Vector3(50f, 0f, 50f), "Blaues Riff", Color.blue));
        Tick();

        CompassMarkerLine ahead = _view.Markers.Find(l => Mathf.Abs(l.delta) < 1f);
        CompassMarkerLine side = _view.Markers.Find(l => l.delta > 40f);
        Assert.AreEqual("Gelbes Riff", ahead.label);
        Assert.AreEqual("42 m", ahead.distanceLabel);
        Assert.IsNull(side.label);
        Assert.IsNull(side.distanceLabel);
    }

    [Test]
    public void HeightHint_ForTargetsFarAboveOrBelow()
    {
        _source.Landmarks.Add(CompassMarker.Landmark(new Vector3(-40f, 20f, 100f), "Oben", Color.white));
        _source.Landmarks.Add(CompassMarker.Landmark(new Vector3(40f, -3f, 100f), "Gleich", Color.white));
        Tick();
        Assert.AreEqual(1, _view.Markers.Find(l => l.delta < 0f).heightHint);
        Assert.AreEqual(0, _view.Markers.Find(l => l.delta > 0f).heightHint);
    }

    [Test]
    public void Trash_NearestWithinRange_MergedByAngle()
    {
        _config.maxTrashMarkers = 3;
        _config.trashRange = 50f;
        _source.Trash.Add(new Vector3(0f, 0f, 10f));
        _source.Trash.Add(new Vector3(0.3f, 0f, 20f));   // < 1° from the first
        _source.Trash.Add(new Vector3(-20f, 0f, 20f));
        _source.Trash.Add(new Vector3(30f, 0f, 30f));     // 4th nearest: not chosen
        _source.Trash.Add(new Vector3(0f, 0f, 80f));      // out of range
        Tick();

        List<CompassMarkerLine> trash = _view.Markers.FindAll(l => l.kind == CompassMarkerKind.Trash);
        Assert.AreEqual(2, trash.Count);
        CompassMarkerLine merged = trash.Find(l => l.count == 2);
        Assert.AreEqual("×2", merged.countLabel);
        Assert.AreEqual(10f, merged.distance, 1e-3f);
        Assert.Greater(merged.alpha, trash.Find(l => l.count == 1).alpha, "nearer trash is more opaque");
    }

    // Regression (play-test: "gar keine Müllmarker"): trash is spread over the whole ~1 km reef, the nearest
    // piece is typically 100–200 m away; with the old 50 m default the bar never showed any trash.
    [Test]
    public void Trash_DefaultRange_ShowsTypicallySparseTrash()
    {
        _source.Trash.Add(new Vector3(20f, -15f, 140f));
        _source.Trash.Add(new Vector3(-90f, 10f, 180f));
        Tick();

        List<CompassMarkerLine> trash = _view.Markers.FindAll(l => l.kind == CompassMarkerKind.Trash);
        Assert.AreEqual(2, trash.Count);
        Assert.IsTrue(trash.TrueForAll(l => l.Visible && l.alpha >= _config.trashMinAlpha * 0.5f));
    }

    [Test]
    public void Config_UpgradeRaisesOldTrashRange_KeepsTunedOne()
    {
        _config.revision = 0;
        _config.trashRange = 50f;
        Assert.AreEqual(1, _config.Upgrade().Count);
        Assert.AreEqual(CompassBarConfig.DefaultTrashRange, _config.trashRange);
        Assert.AreEqual(CompassBarConfig.CurrentRevision, _config.revision);
        Assert.AreEqual(0, _config.Upgrade().Count, "current revision is left alone");

        _config.revision = 0;
        _config.trashRange = 80f;
        _config.Upgrade();
        Assert.AreEqual(80f, _config.trashRange, "hand-tuned value stays");
    }

    [Test]
    public void Trash_RecollectedOnlyOnEventOrInterval()
    {
        Tick();
        Assert.AreEqual(1, _source.TrashCalls);
        for (int i = 0; i < 10; i++) Tick(Free, 0.02f);
        Assert.AreEqual(1, _source.TrashCalls, "no re-selection every frame");

        _source.RaiseTrash();
        Tick(Free, 0.02f);
        Assert.AreEqual(2, _source.TrashCalls, "trash event");

        Tick(Free, 0.3f);
        Assert.AreEqual(2, _source.TrashCalls);
        Tick(Free, 0.25f);
        Assert.AreEqual(3, _source.TrashCalls, "interval of 0.5 s");
    }

    [Test]
    public void Sites_RecollectedOnQuestEventOrInterval()
    {
        Tick();
        Assert.AreEqual(1, _source.SiteCalls);
        Tick(Free, 0.1f);
        Assert.AreEqual(1, _source.SiteCalls);
        _source.RaiseMarkers();
        Tick(Free, 0.1f);
        Assert.AreEqual(2, _source.SiteCalls);
        Tick(Free, 1.1f);
        Assert.AreEqual(3, _source.SiteCalls);
    }

    [Test]
    public void Trash_HiddenWhenDisabled()
    {
        _config.showTrash = false;
        _source.Trash.Add(new Vector3(0f, 0f, 10f));
        Tick();
        Assert.AreEqual(0, _view.Markers.Count);
    }

    [Test]
    public void Heading_FollowsTheViewDirection()
    {
        _presenter.Tick(0.016f, Free, Vector3.right, Vector3.zero);
        Assert.AreEqual(90f, _view.LastHeading, 0.01f);
        _presenter.Tick(0.016f, Free, Vector3.up, Vector3.zero);
        Assert.AreEqual(90f, _view.LastHeading, 0.01f, "straight up keeps the last heading");
    }

    private static CompassMarker Giver(Vector3 position, QuestGiverMarkerState state) =>
        new CompassMarker { kind = CompassMarkerKind.QuestGiver, position = position, giverState = state, color = Color.white };
}
