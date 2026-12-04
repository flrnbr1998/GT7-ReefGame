using System.Collections.Generic;
using NUnit.Framework;

public class NotificationPresenterTests
{
    private sealed class FakeView : INotificationView
    {
        public readonly List<NotificationLine> Presented = new List<NotificationLine>();
        public float Alpha;
        public float Slide;
        public float SavedAlpha;

        public void Present(NotificationLine line) => Presented.Add(line);

        public void SetVisual(float alpha, float slide)
        {
            Alpha = alpha;
            Slide = slide;
        }

        public void SetSavedAlpha(float alpha) => SavedAlpha = alpha;
    }

    private static NotificationTiming Timing() => new NotificationTiming
    {
        fadeInSeconds = 0.5f, fadeOutSeconds = 0.5f, minHoldSeconds = 2f, maxHoldSeconds = 6f,
        secondsPerCharacter = 0.1f, savedHintSeconds = 1f
    };

    private static void Run(NotificationPresenter presenter, float seconds, bool blocked = false)
    {
        for (float t = 0f; t < seconds; t += 0.1f) presenter.Tick(0.1f, blocked);
    }

    [Test]
    public void Split_UsesNewlineForHeadlineAndDetail()
    {
        NotificationLine line = NotificationLine.From("Neue Koralle freigeschaltet\nTischkoralle", NotificationKind.Unlock);
        Assert.AreEqual("Neue Koralle freigeschaltet", line.Title);
        Assert.AreEqual("Tischkoralle", line.Detail);
        Assert.AreEqual(NotificationKind.Unlock, line.Kind);
        Assert.IsTrue(line.TitleIsHeadline);
    }

    [Test]
    public void Split_LongSingleLineIsBodyText_ShortOneIsHeadline()
    {
        Assert.IsTrue(NotificationLine.From("Gespeichert", NotificationKind.Info).TitleIsHeadline);
        Assert.IsFalse(NotificationLine.From(new string('x', 60), NotificationKind.Info).TitleIsHeadline);
    }

    [Test]
    public void Hold_GrowsWithTextLength_WithinMinAndMax()
    {
        NotificationTiming timing = Timing();
        Assert.AreEqual(2f, timing.HoldFor(5), 0.001f);
        Assert.Greater(timing.HoldFor(50), timing.HoldFor(30));
        Assert.AreEqual(6f, timing.HoldFor(5000), 0.001f);
    }

    [Test]
    public void Enqueue_ShowsFirstMessageAndFadesIn()
    {
        var view = new FakeView();
        var presenter = new NotificationPresenter(view, Timing());
        presenter.Enqueue("Hallo", NotificationKind.Info);
        presenter.Tick(0.25f, false);

        Assert.IsTrue(presenter.IsShowing);
        Assert.AreEqual("Hallo", view.Presented[0].Title);
        Assert.AreEqual(0.5f, view.Alpha, 0.01f);
        Run(presenter, 1f);
        Assert.AreEqual(1f, view.Alpha, 0.001f);
        Assert.AreEqual(1f, view.Slide, 0.001f);
    }

    [Test]
    public void Messages_AreShownOneAfterAnother_NotOverwritten()
    {
        var view = new FakeView();
        var presenter = new NotificationPresenter(view, Timing());
        presenter.Enqueue("Eins", NotificationKind.Info);
        presenter.Enqueue("Zwei", NotificationKind.Quest);
        presenter.Tick(0.1f, false);
        Assert.AreEqual(1, view.Presented.Count);
        Assert.AreEqual(1, presenter.WaitingCount);

        Run(presenter, 6f);
        Assert.AreEqual(2, view.Presented.Count);
        Assert.AreEqual("Zwei", view.Presented[1].Title);
        Assert.AreEqual(NotificationKind.Quest, view.Presented[1].Kind);
    }

    [Test]
    public void Waiting_IsCappedAtThree_OldestDropped()
    {
        var view = new FakeView();
        var presenter = new NotificationPresenter(view, Timing());
        presenter.Enqueue("A", NotificationKind.Info);
        presenter.Tick(0.1f, false);
        for (int i = 1; i <= 5; i++) presenter.Enqueue("M" + i, NotificationKind.Info);

        Assert.AreEqual(NotificationPresenter.MaxWaiting, presenter.WaitingCount);
        Run(presenter, 60f);
        var titles = new List<string>();
        foreach (NotificationLine line in view.Presented) titles.Add(line.Title);
        CollectionAssert.AreEqual(new[] { "A", "M3", "M4", "M5" }, titles);
    }

    [Test]
    public void Duplicates_AreMerged()
    {
        var view = new FakeView();
        var presenter = new NotificationPresenter(view, Timing());
        presenter.Enqueue("Gleich", NotificationKind.Info);
        presenter.Tick(0.1f, false);
        presenter.Enqueue("Gleich", NotificationKind.Info);
        presenter.Enqueue("Anders", NotificationKind.Info);
        presenter.Enqueue("Anders", NotificationKind.Info);

        Assert.AreEqual(1, presenter.WaitingCount);
        Run(presenter, 60f);
        Assert.AreEqual(2, view.Presented.Count);
    }

    [Test]
    public void SameTextWithOtherKind_IsNotADuplicate()
    {
        var view = new FakeView();
        var presenter = new NotificationPresenter(view, Timing());
        presenter.Enqueue("Text", NotificationKind.Info);
        presenter.Tick(0.1f, false);
        presenter.Enqueue("Text", NotificationKind.Quest);
        Assert.AreEqual(1, presenter.WaitingCount);
    }

    [Test]
    public void RepeatedRunningMessage_ExtendsItsHold()
    {
        var view = new FakeView();
        var presenter = new NotificationPresenter(view, Timing());
        presenter.Enqueue("Gleich", NotificationKind.Info);
        Run(presenter, 2.2f);
        presenter.Enqueue("Gleich", NotificationKind.Info);
        Run(presenter, 1.5f);
        Assert.AreEqual(1f, view.Alpha, 0.001f);
    }

    [Test]
    public void Message_FadesOutAndEnds()
    {
        var view = new FakeView();
        var presenter = new NotificationPresenter(view, Timing());
        presenter.Enqueue("Kurz", NotificationKind.Info);
        Run(presenter, 5f);
        Assert.IsFalse(presenter.IsShowing);
        Assert.AreEqual(0f, view.Alpha, 0.001f);
    }

    [Test]
    public void WaitingMessage_ShortensTheRunningHold()
    {
        var alone = new FakeView();
        var single = new NotificationPresenter(alone, Timing());
        single.Enqueue(new string('x', 120), NotificationKind.Info);
        Run(single, 5f);
        Assert.IsTrue(single.IsShowing);

        var view = new FakeView();
        var presenter = new NotificationPresenter(view, Timing());
        presenter.Enqueue(new string('x', 120), NotificationKind.Info);
        presenter.Enqueue("Danach", NotificationKind.Info);
        Run(presenter, 5f);
        Assert.AreEqual(2, view.Presented.Count);
    }

    [Test]
    public void Blocked_PausesAndShowsAfterwards_NothingLost()
    {
        var view = new FakeView();
        var presenter = new NotificationPresenter(view, Timing());
        presenter.Enqueue("Im Dialog", NotificationKind.Quest);
        Run(presenter, 20f, blocked: true);
        Assert.AreEqual(0, view.Presented.Count);
        Assert.AreEqual(0f, view.Alpha, 0.001f);

        Run(presenter, 1f);
        Assert.AreEqual("Im Dialog", view.Presented[0].Title);
        Assert.Greater(view.Alpha, 0.9f);
    }

    [Test]
    public void Blocked_HidesRunningMessage_ThenResumesFresh()
    {
        var view = new FakeView();
        var presenter = new NotificationPresenter(view, Timing());
        presenter.Enqueue("Läuft", NotificationKind.Info);
        Run(presenter, 1f);
        Assert.AreEqual(1f, view.Alpha, 0.001f);

        presenter.Tick(0.1f, true);
        Assert.AreEqual(0f, view.Alpha, 0.001f);
        Run(presenter, 10f, blocked: true);
        Assert.IsTrue(presenter.IsShowing);

        presenter.Tick(0.1f, false);
        Assert.Less(view.Alpha, 0.5f);
        Run(presenter, 1f);
        Assert.AreEqual(1f, view.Alpha, 0.001f);
    }

    [Test]
    public void SavedHint_ShowsFadesAndIsIndependentOfTheQueue()
    {
        var view = new FakeView();
        var presenter = new NotificationPresenter(view, Timing());
        presenter.ShowSaved();
        presenter.Tick(0.1f, true);
        Assert.AreEqual(1f, view.SavedAlpha, 0.001f);
        Assert.AreEqual(0, view.Presented.Count);
        Run(presenter, 1.5f);
        Assert.AreEqual(0f, view.SavedAlpha, 0.001f);
    }

    [Test]
    public void EmptyMessage_IsIgnored()
    {
        var view = new FakeView();
        var presenter = new NotificationPresenter(view, Timing());
        presenter.Enqueue("  ", NotificationKind.Info);
        presenter.Enqueue(null, NotificationKind.Info);
        Assert.AreEqual(0, presenter.WaitingCount);
    }

    [Test]
    public void Theme_AccentColourDiffersPerKind()
    {
        var theme = UnityEngine.ScriptableObject.CreateInstance<InventoryTheme>();
        var seen = new HashSet<UnityEngine.Color>();
        foreach (NotificationKind kind in System.Enum.GetValues(typeof(NotificationKind)))
            Assert.IsTrue(seen.Add(theme.NotificationAccent(kind)), kind.ToString());
        Assert.Greater(theme.NotificationTop, theme.ZoneBannerTopBelowCompass + theme.zoneBannerTitleFontSize);
        UnityEngine.Object.DestroyImmediate(theme);
    }
}
