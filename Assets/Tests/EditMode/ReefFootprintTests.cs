using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class ReefFootprintTests
{
    private const float Reach = 6f;

    // A reef station as ReefTradeStation measures it: reach from the gap, rank from Distance, centre as anchor.
    private sealed class FakeReef : IInteractable, IInteractionAnchor
    {
        private readonly ReefFootprint _footprint;
        public string Name { get; }
        public Vector3 AnchorPosition { get; }
        public InteractionKind Kind => InteractionKind.TradeStation;

        public FakeReef(string name, Vector3 anchor, params Bounds[] parts)
        {
            Name = name;
            AnchorPosition = anchor;
            _footprint = new ReefFootprint(parts, anchor);
        }

        public bool TryGetReach(Vector3 playerPosition, out float distance)
        {
            distance = _footprint.Distance(playerPosition);
            return _footprint.Gap(playerPosition) <= Reach;
        }

        public void SetFocused(bool focused) { }
        public void Interact() { }
    }

    private sealed class FakeAnimal : IInteractable
    {
        private readonly Vector3 _position;
        public InteractionKind Kind => InteractionKind.QuestCourier;
        public FakeAnimal(Vector3 position) => _position = position;

        public bool TryGetReach(Vector3 playerPosition, out float distance)
        {
            distance = Vector3.Distance(playerPosition, _position);
            return distance <= 3f;
        }

        public void SetFocused(bool focused) { }
        public void Interact() { }
    }

    private static Bounds Box(float x, float z, float sizeX, float sizeZ) =>
        new Bounds(new Vector3(x, 0f, z), new Vector3(sizeX, 4f, sizeZ));

    // Like the scene: reef A is a cluster plus one big stray rock that reaches into reef B.
    private static FakeReef ReefA() => new FakeReef("A", new Vector3(0f, 0f, 0f),
        Box(0f, 0f, 20f, 20f), Box(45f, 40f, 40f, 40f));

    private static FakeReef ReefB() => new FakeReef("B", new Vector3(50f, 0f, 50f),
        Box(50f, 50f, 10f, 10f), Box(60f, 50f, 8f, 8f));

    // ── Footprint ─────────────────────────────────────────────────────────────

    [Test]
    public void Gap_IsTheMinimumOverAllParts()
    {
        var footprint = new ReefFootprint(new[] { Box(0f, 0f, 10f, 10f), Box(30f, 0f, 10f, 10f) }, Vector3.zero);

        Assert.AreEqual(5f, footprint.Gap(new Vector3(10f, 0f, 0f)), 1e-4f);
        Assert.AreEqual(3f, footprint.Gap(new Vector3(22f, 0f, 0f)), 1e-4f);
        Assert.AreEqual(5f, footprint.Distance(new Vector3(10f, 0f, 0f)), 1e-4f);
    }

    [Test]
    public void OutsideAllParts_GapIsTheHorizontalDistanceToTheNearestCorner()
    {
        var footprint = new ReefFootprint(new[] { Box(0f, 0f, 10f, 10f) }, Vector3.zero);

        Assert.AreEqual(5f, footprint.Gap(new Vector3(8f, 50f, 9f)), 1e-4f, "3-4-5 from the corner, height ignored");
        Assert.AreEqual(5f, footprint.Distance(new Vector3(8f, 50f, 9f)), 1e-4f);
    }

    [Test]
    public void InsideAPart_GapIsZero_DistanceIsTheRestToItsCentre()
    {
        var footprint = new ReefFootprint(new[] { Box(0f, 0f, 20f, 20f) }, Vector3.zero);

        Assert.AreEqual(0f, footprint.Gap(new Vector3(3f, 0f, 4f)));
        Assert.AreEqual(5f, footprint.Distance(new Vector3(3f, 0f, 4f)), 1e-4f);
    }

    [Test]
    public void Distance_InsideASmallPartBeatsTheFarEndOfABigOne()
    {
        var footprint = new ReefFootprint(new[] { Box(0f, 0f, 40f, 40f), Box(15f, 15f, 4f, 4f) }, Vector3.zero);

        Assert.AreEqual(1f, footprint.Distance(new Vector3(16f, 0f, 15f)), 1e-4f);
    }

    [Test]
    public void NoParts_FallsBackToAPoint()
    {
        var footprint = new ReefFootprint(new List<Bounds>(), new Vector3(10f, 2f, 0f));

        Assert.AreEqual(1, footprint.PartCount);
        Assert.AreEqual(4f, footprint.Gap(new Vector3(14f, 0f, 0f)), 1e-4f);
        Assert.AreEqual(2f, footprint.Bottom);
        Assert.AreEqual(2f, footprint.Top);
    }

    [Test]
    public void ClosestPoint_LiesOnTheNearestPart_AtThePlayersHeight()
    {
        var footprint = new ReefFootprint(new[] { Box(0f, 0f, 10f, 10f), Box(30f, 0f, 10f, 10f) }, Vector3.zero);

        Vector3 point = footprint.ClosestPoint(new Vector3(22f, 7f, 2f));

        Assert.AreEqual(new Vector3(25f, 7f, 2f), point);
        Assert.AreEqual(-2f, footprint.Bottom);
        Assert.AreEqual(2f, footprint.Top);
    }

    // ── Selection between overlapping reefs ──────────────────────────────────

    [Test]
    public void Overlap_PlayerAtTheEdgeOfB_ChoosesB_EvenWhereAsStrayRockCoversIt()
    {
        var a = ReefA();
        var b = ReefB();
        var player = new Vector3(44f, 0f, 50f);

        Assert.AreEqual(0f, new ReefFootprint(new[] { Box(45f, 40f, 40f, 40f) }, Vector3.zero).Gap(player),
                        "the stray rock of A covers the player");
        Assert.AreSame(b, InteractionService.Select(new IInteractable[] { a, b }, player));
        Assert.AreSame(b, InteractionService.Select(new IInteractable[] { b, a }, player));
    }

    [Test]
    public void Overlap_PlayerInTheMiddleOfA_ChoosesA()
    {
        var a = ReefA();
        var b = ReefB();
        var player = new Vector3(1f, 0f, 1f);

        Assert.AreSame(a, InteractionService.Select(new IInteractable[] { a, b }, player));
        Assert.AreSame(a, InteractionService.Select(new IInteractable[] { b, a }, player));
    }

    [Test]
    public void Tie_TheNearerCentreWins_RegardlessOfRegistrationOrder()
    {
        var shared = Box(0f, 0f, 10f, 10f);
        var near = new FakeReef("near", new Vector3(8f, 0f, 0f), shared);
        var far = new FakeReef("far", new Vector3(-30f, 0f, 0f), shared);
        var player = new Vector3(2f, 0f, 0f);

        var service = new InteractionService();
        service.Register(far);
        service.Register(near);
        Assert.AreSame(near, service.UpdateFocus(player, true));

        Assert.AreSame(near, InteractionService.Select(new IInteractable[] { near, far }, player));
        Assert.AreSame(near, InteractionService.Select(new IInteractable[] { far, near }, player));
    }

    [Test]
    public void QuestAnimalInReach_StillBeatsEveryReef()
    {
        var a = ReefA();
        var b = ReefB();
        var animal = new FakeAnimal(new Vector3(52.5f, 0f, 50f));
        var player = new Vector3(50f, 0f, 50f);

        Assert.AreSame(animal, InteractionService.Select(new IInteractable[] { a, b, animal }, player));
    }

    [Test]
    public void Priority_EqualDistances_UseTheTieBreak_ThenRankStillComesFirst()
    {
        Assert.IsTrue(InteractionPriority.Beats(InteractionKind.TradeStation, 2f, 1f, InteractionKind.TradeStation, 2f, 5f));
        Assert.IsFalse(InteractionPriority.Beats(InteractionKind.TradeStation, 2f, 5f, InteractionKind.TradeStation, 2f, 1f));
        Assert.IsTrue(InteractionPriority.Beats(InteractionKind.TradeStation, 1f, 9f, InteractionKind.TradeStation, 2f, 0f));
        Assert.IsFalse(InteractionPriority.Beats(InteractionKind.TradeStation, 0f, 0f, InteractionKind.QuestCourier, 3f, 3f));
    }
}
