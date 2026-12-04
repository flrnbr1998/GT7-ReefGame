using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class QuestCourierDispatchTests
{
    private sealed class FakeCourier : IQuestCourier
    {
        public AnimalType AnimalType { get; set; }
        public string DisplayName { get; set; }
        public Vector3 Position { get; set; }
        public bool Available = true;
        public bool CanCarry => Available;
        public QuestOffer Offer { get; private set; }
        public int Releases;

        public void Carry(QuestOffer offer) => Offer = offer;
        public void Release() { Offer = null; Releases++; }
        public string ThanksLine(QuestOffer offer) => "Danke";
        public bool Say(string line) => true;
    }

    private ProceduralTestAssets _assets;
    private QuestCourierDispatch _dispatch;
    private List<IQuestCourier> _couriers;
    private readonly List<(QuestOffer, IQuestCourier)> _assigned = new List<(QuestOffer, IQuestCourier)>();

    [SetUp]
    public void SetUp()
    {
        _assets = new ProceduralTestAssets();
        _dispatch = new QuestCourierDispatch();
        _couriers = new List<IQuestCourier>();
        _assigned.Clear();
        _dispatch.OnAssigned += (offer, courier) => _assigned.Add((offer, courier));
    }

    [TearDown]
    public void TearDown() => _assets.Dispose();

    private FakeCourier Courier(AnimalType type, float x)
    {
        var courier = new FakeCourier { AnimalType = type, DisplayName = type.ToString(), Position = new Vector3(x, 0f, 0f) };
        _couriers.Add(courier);
        return courier;
    }

    private QuestOffer Offer(AnimalType preferred)
    {
        QuestDefinition quest = _assets.Quest($"proc_{_assigned.Count}_{preferred}", QuestType.TrashZoneClear, 3,
            QuestOrigin.Procedural);
        return new QuestOffer(quest, new ProceduralQuestCandidate { Kind = ProceduralQuestKind.ZoneCleanup, Giver = preferred }, 0f);
    }

    private void Tick() => _dispatch.Tick(_couriers, Vector3.zero);

    [Test]
    public void PreferredType_WinsOverANearerAnimal()
    {
        Courier(AnimalType.Crab, 2f);
        FakeCourier turtle = Courier(AnimalType.Turtle, 30f);
        QuestOffer offer = Offer(AnimalType.Turtle);

        _dispatch.Enqueue(offer);
        Tick();

        Assert.AreSame(offer, turtle.Offer);
        Assert.AreSame(turtle, _dispatch.CarrierOf(offer));
        Assert.AreEqual(1, _assigned.Count);
    }

    [Test]
    public void WithoutThePreferredType_TheNearestFreeAnimalCarries()
    {
        Courier(AnimalType.Crab, 20f);
        FakeCourier shark = Courier(AnimalType.Shark, 8f);
        QuestOffer offer = Offer(AnimalType.MantaRay);

        _dispatch.Enqueue(offer);
        Tick();

        Assert.AreSame(offer, shark.Offer);
    }

    [Test]
    public void ACourierCarriesOneOfferAtATime_TheSecondWaits()
    {
        FakeCourier crab = Courier(AnimalType.Crab, 5f);
        QuestOffer first = Offer(AnimalType.Crab);
        QuestOffer second = Offer(AnimalType.Crab);

        _dispatch.Enqueue(first);
        _dispatch.Enqueue(second);
        Tick();

        Assert.AreSame(first, crab.Offer);
        CollectionAssert.AreEqual(new[] { second }, _dispatch.Waiting);

        Assert.AreSame(crab, _dispatch.Remove(first));
        Assert.AreEqual(1, crab.Releases);
        Tick();

        Assert.AreSame(second, crab.Offer);
        CollectionAssert.IsEmpty(_dispatch.Waiting);
    }

    [Test]
    public void NoFreeCourier_TheOfferWaits()
    {
        FakeCourier crab = Courier(AnimalType.Crab, 5f);
        crab.Available = false;
        QuestOffer offer = Offer(AnimalType.Crab);

        _dispatch.Enqueue(offer);
        Tick();
        Assert.IsNull(crab.Offer);
        CollectionAssert.AreEqual(new[] { offer }, _dispatch.Waiting);

        crab.Available = true;
        Tick();
        Assert.AreSame(offer, crab.Offer);
    }

    [Test]
    public void Fairness_NotThreeTimesInARow_WhileAnotherIsFree()
    {
        FakeCourier crab = Courier(AnimalType.Crab, 2f);
        FakeCourier turtle = Courier(AnimalType.Turtle, 25f);

        var carriers = new List<IQuestCourier>();
        for (int i = 0; i < 3; i++)
        {
            QuestOffer offer = Offer(AnimalType.Crab);
            _dispatch.Enqueue(offer);
            Tick();
            IQuestCourier carrier = _dispatch.CarrierOf(offer);
            carriers.Add(carrier);
            _dispatch.Remove(offer);
        }

        CollectionAssert.AreEqual(new IQuestCourier[] { crab, crab, turtle }, carriers);
    }

    [Test]
    public void Fairness_TheOnlyAnimalStillCarries()
    {
        FakeCourier crab = Courier(AnimalType.Crab, 2f);

        for (int i = 0; i < 3; i++)
        {
            QuestOffer offer = Offer(AnimalType.Crab);
            _dispatch.Enqueue(offer);
            Tick();
            Assert.AreSame(crab, _dispatch.CarrierOf(offer), $"offer {i}");
            _dispatch.Remove(offer);
        }
    }

    [Test]
    public void ACourierLeavingTheReef_HandsItsPendingOfferOn()
    {
        FakeCourier crab = Courier(AnimalType.Crab, 2f);
        FakeCourier turtle = Courier(AnimalType.Turtle, 30f);
        QuestOffer offer = Offer(AnimalType.Crab);
        _dispatch.Enqueue(offer);
        Tick();
        Assert.AreSame(offer, crab.Offer);

        _couriers.Remove(crab);
        Tick();

        Assert.AreSame(offer, turtle.Offer);
        Assert.AreSame(turtle, _dispatch.CarrierOf(offer));
    }
}
