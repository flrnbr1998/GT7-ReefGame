using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class InteractionServiceTests
{
    private sealed class FakeInteractable : IInteractable
    {
        public InteractionKind Kind { get; }
        public Vector3 Position;
        public float Reach;
        public bool Busy;
        public int Interactions;
        public readonly List<bool> FocusCalls = new List<bool>();

        public FakeInteractable(InteractionKind kind, Vector3 position, float reach)
        {
            Kind = kind;
            Position = position;
            Reach = reach;
        }

        public bool TryGetReach(Vector3 playerPosition, out float distance)
        {
            distance = Vector3.Distance(playerPosition, Position);
            return !Busy && distance <= Reach;
        }

        public void SetFocused(bool focused) => FocusCalls.Add(focused);
        public void Interact() => Interactions++;
    }

    private InteractionService _service;

    [SetUp]
    public void SetUp() => _service = new InteractionService();

    [Test]
    public void NothingInReach_NoFocus()
    {
        _service.Register(new FakeInteractable(InteractionKind.TradeStation, new Vector3(50f, 0f, 0f), 6f));

        Assert.IsNull(_service.UpdateFocus(Vector3.zero, true));
        Assert.IsFalse(_service.InteractFocused());
    }

    [Test]
    public void QuestNpcInReach_BeatsTradeStation_EvenIfTheStationIsNearer()
    {
        var station = new FakeInteractable(InteractionKind.TradeStation, new Vector3(0.5f, 0f, 0f), 6f);
        var crab = new FakeInteractable(InteractionKind.StoryQuestGiver, new Vector3(2.5f, 0f, 0f), 3f);
        _service.Register(station);
        _service.Register(crab);

        Assert.AreSame(crab, _service.UpdateFocus(Vector3.zero, true));
        _service.InteractFocused();
        Assert.AreEqual(1, crab.Interactions);
        Assert.AreEqual(0, station.Interactions);
    }

    [Test]
    public void TradeStation_WinsWhenTheQuestNpcIsOutOfReach()
    {
        var station = new FakeInteractable(InteractionKind.TradeStation, new Vector3(4f, 0f, 0f), 6f);
        var crab = new FakeInteractable(InteractionKind.StoryQuestGiver, new Vector3(5f, 0f, 0f), 3f);
        _service.Register(station);
        _service.Register(crab);

        Assert.AreSame(station, _service.UpdateFocus(Vector3.zero, true));
    }

    [Test]
    public void SameRank_TheNearerOneWins()
    {
        var story = new FakeInteractable(InteractionKind.StoryQuestGiver, new Vector3(2f, 0f, 0f), 3f);
        var courier = new FakeInteractable(InteractionKind.QuestCourier, new Vector3(1f, 0f, 0f), 3f);
        _service.Register(story);
        _service.Register(courier);

        Assert.AreSame(courier, _service.UpdateFocus(Vector3.zero, true));
        courier.Position = new Vector3(2.5f, 0f, 0f);
        Assert.AreSame(story, _service.UpdateFocus(Vector3.zero, true));
    }

    [Test]
    public void BusyInteractables_AreSkipped()
    {
        var crab = new FakeInteractable(InteractionKind.StoryQuestGiver, Vector3.one, 3f) { Busy = true };
        var station = new FakeInteractable(InteractionKind.TradeStation, Vector3.one, 6f);
        _service.Register(crab);
        _service.Register(station);

        Assert.AreSame(station, _service.UpdateFocus(Vector3.zero, true));
    }

    [Test]
    public void NotAllowed_ClearsTheFocus()
    {
        var station = new FakeInteractable(InteractionKind.TradeStation, Vector3.zero, 6f);
        _service.Register(station);
        _service.UpdateFocus(Vector3.zero, true);

        Assert.IsNull(_service.UpdateFocus(Vector3.zero, false));
        CollectionAssert.AreEqual(new[] { true, false }, station.FocusCalls);
        Assert.IsFalse(_service.InteractFocused());
    }

    [Test]
    public void FocusChanges_AreReportedOnce()
    {
        var station = new FakeInteractable(InteractionKind.TradeStation, Vector3.zero, 6f);
        _service.Register(station);
        _service.Register(station);
        var changes = new List<IInteractable>();
        _service.OnFocusChanged += focused => changes.Add(focused);

        _service.UpdateFocus(Vector3.zero, true);
        _service.UpdateFocus(Vector3.zero, true);
        _service.Unregister(station);

        CollectionAssert.AreEqual(new IInteractable[] { station, null }, changes);
        CollectionAssert.AreEqual(new[] { true, false }, station.FocusCalls);
    }
}
