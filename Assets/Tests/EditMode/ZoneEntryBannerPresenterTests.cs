using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class ZoneEntryBannerPresenterTests
{
    private sealed class FakeZone : IReefZone
    {
        public FakeZone(string id, string name, ReefGeology geology = ReefGeology.RockPlateau, float depth = 12.4f)
        {
            ZoneId = id;
            DisplayName = name;
            Geology = geology;
            AverageDepth = depth;
        }

        public string ZoneId { get; }
        public string DisplayName { get; }
        public ReefGeology Geology { get; }
        public string GeologyName => ReefGeologyNames.DisplayName(Geology);
        public Vector3 Center => Vector3.zero;
        public Vector3 LabelPosition => Vector3.zero;
        public float Area => 10000f;
        public float AverageDepth { get; }
        public Color MapColor => Color.white;
        public int TrashCount => 0;
        public float Cleanliness => 1f;
        public ReefZoneCleanlinessLevel CleanlinessLevel => ReefZoneCleanlinessLevel.Clean;
    }

    private sealed class FakeZones : IReefZoneService
    {
        public bool HasZones => true;
        public IReadOnlyList<IReefZone> Zones => Array.Empty<IReefZone>();
        public IReefZone PlayerZone { get; private set; }
        public event Action<IReefZone, IReefZone> OnPlayerZoneChanged;
        public event Action<IReefZone> OnZoneCleanlinessChanged { add { } remove { } }
        public bool TryGetZoneAt(Vector3 worldPosition, out IReefZone zone) { zone = null; return false; }
        public string GetZoneIdAt(Vector3 worldPosition) => string.Empty;
        public IReefZone GetZone(string zoneId) => null;

        public void Enter(IReefZone zone)
        {
            IReefZone previous = PlayerZone;
            PlayerZone = zone;
            OnPlayerZoneChanged?.Invoke(previous, zone);
        }
    }

    private sealed class FakeView : IZoneEntryBannerView
    {
        public readonly List<string> Shown = new List<string>();
        public string Subtitle;
        public float Alpha = -1f;
        public void SetText(string zoneName, string subtitle) { Shown.Add(zoneName); Subtitle = subtitle; }
        public void SetAlpha(float alpha) => Alpha = alpha;
    }

    private readonly FakeZone _plateau = new FakeZone("rockplateau_n", "Nördliches Felsplateau");
    private readonly FakeZone _channel = new FakeZone("channel_c", "Tiefe Rinne", ReefGeology.DeepChannel, 0f);
    private readonly FakeZone _fringe = new FakeZone("fringe_e", "Riffsaum");
    private FakeZones _zones;
    private FakeView _view;
    private ZoneEntryBannerPresenter _presenter;

    [SetUp]
    public void SetUp()
    {
        _zones = new FakeZones();
        _view = new FakeView();
        _presenter = new ZoneEntryBannerPresenter(_view, _zones);
    }

    [TearDown]
    public void TearDown() => _presenter.Dispose();

    private void Run(float seconds, bool blocked = false, float step = 0.1f)
    {
        for (float t = 0f; t < seconds - 1e-4f; t += step) _presenter.Tick(step, blocked);
    }

    [Test]
    public void StartZone_IsShownOnce_WithGeologyAndDepth()
    {
        _zones.Enter(_plateau);
        _presenter.Tick(0.1f, false);

        CollectionAssert.AreEqual(new[] { "Nördliches Felsplateau" }, _view.Shown);
        Assert.AreEqual("Felsplateau · 12 m Tiefe", _view.Subtitle);
        Assert.IsTrue(_presenter.IsShowing);
    }

    [Test]
    public void StartZoneKnownBeforeThePresenter_IsShownToo()
    {
        _presenter.Dispose();
        _zones.Enter(_plateau);
        _presenter = new ZoneEntryBannerPresenter(_view, _zones);
        _presenter.Tick(0.1f, false);

        CollectionAssert.AreEqual(new[] { "Nördliches Felsplateau" }, _view.Shown);
    }

    [Test]
    public void Subtitle_WithoutDepth_IsOnlyTheGeology() =>
        Assert.AreEqual("Tiefe Rinne", ZoneEntryBannerPresenter.Subtitle(_channel));

    [Test]
    public void Banner_FadesInHoldsAndFadesOut()
    {
        Assert.AreEqual(0f, ZoneEntryBannerPresenter.AlphaAt(0f));
        Assert.AreEqual(0.5f, ZoneEntryBannerPresenter.AlphaAt(ZoneEntryBannerPresenter.FadeInSeconds * 0.5f), 1e-5f);
        Assert.AreEqual(1f, ZoneEntryBannerPresenter.AlphaAt(ZoneEntryBannerPresenter.FadeInSeconds + 1f));
        float fadeOutStart = ZoneEntryBannerPresenter.FadeInSeconds + ZoneEntryBannerPresenter.HoldSeconds;
        Assert.AreEqual(0.5f, ZoneEntryBannerPresenter.AlphaAt(fadeOutStart + ZoneEntryBannerPresenter.FadeOutSeconds * 0.5f), 1e-5f);

        _zones.Enter(_plateau);
        Run(1.5f);
        Assert.AreEqual(1f, _view.Alpha);
        Run(4f);
        Assert.AreEqual(0f, _view.Alpha);
        Assert.IsFalse(_presenter.IsShowing);
    }

    [Test]
    public void WhileBlocked_NothingIsShown_AndTheCurrentZoneIsCaughtUpAfterwards()
    {
        _zones.Enter(_plateau);
        _presenter.Tick(0.1f, true);
        _zones.Enter(_channel);
        _zones.Enter(_fringe);
        Run(2f, blocked: true);
        Assert.AreEqual(0, _view.Shown.Count);

        _presenter.Tick(0.1f, false);
        CollectionAssert.AreEqual(new[] { "Riffsaum" }, _view.Shown, "only the zone the player is in now");
    }

    [Test]
    public void LeavingAllZonesWhileBlocked_ShowsNothingAfterwards()
    {
        _zones.Enter(_plateau);
        _presenter.Tick(0.1f, true);
        _zones.Enter(null);
        Run(1f);

        Assert.AreEqual(0, _view.Shown.Count);
    }

    [Test]
    public void BlockingWhileShown_HidesTheBannerAtOnce()
    {
        _zones.Enter(_plateau);
        Run(1f);
        _presenter.Tick(0.1f, true);

        Assert.AreEqual(0f, _view.Alpha);
        Assert.IsFalse(_presenter.IsShowing);
    }

    [Test]
    public void SameZone_IsNotShownAgainWithinTheCooldown()
    {
        _zones.Enter(_plateau);
        Run(5f);
        _zones.Enter(_channel);
        Run(5f);
        _zones.Enter(_plateau);
        Run(5f);
        CollectionAssert.AreEqual(new[] { "Nördliches Felsplateau", "Tiefe Rinne" }, _view.Shown);

        Run(ZoneEntryBannerPresenter.RepeatCooldownSeconds);
        _zones.Enter(_channel);
        Run(0.2f);
        _zones.Enter(_plateau);
        Run(0.2f);
        CollectionAssert.AreEqual(new[] { "Nördliches Felsplateau", "Tiefe Rinne", "Tiefe Rinne", "Nördliches Felsplateau" }, _view.Shown);
    }

    [Test]
    public void NewZoneWhileShowing_ReplacesTheTextWithoutBlinkingOut()
    {
        _zones.Enter(_plateau);
        Run(1.5f);
        _zones.Enter(_channel);
        _presenter.Tick(0.1f, false);

        Assert.AreEqual("Tiefe Rinne", _view.Shown[_view.Shown.Count - 1]);
        Assert.Greater(_view.Alpha, 0.9f);
    }
}
