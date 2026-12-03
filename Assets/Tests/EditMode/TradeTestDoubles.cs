using System;
using System.Collections.Generic;
using UnityEngine;

// Shared fakes and builders for the reef trade, seedling and interaction tests.
internal sealed class TradeFakeWellness : IWellnessService
{
    private float _score = 1f;

    public float Score
    {
        get => _score;
        set
        {
            _score = value;
            OnScoreChanged?.Invoke(value);
        }
    }

    public event Action<float> OnScoreChanged;
    public void Recalculate(float coralCount, float trashCount) { }
}

internal sealed class TradeFakeUnlocks : ICoralUnlockService
{
    private readonly HashSet<CoralType> _unlocked = new HashSet<CoralType> { CoralType.BubbleCoral };

    public event Action<CoralType> OnCoralUnlocked;
    public event Action OnUnlocksRestored { add { } remove { } }
    public IReadOnlyCollection<CoralType> Unlocked => _unlocked;
    public bool IsUnlocked(CoralType coralType) => _unlocked.Contains(coralType);
    public void RestoreUnlocked(IEnumerable<CoralType> unlocked) { }

    public void Unlock(CoralType coralType)
    {
        if (_unlocked.Add(coralType)) OnCoralUnlocked?.Invoke(coralType);
    }
}

internal sealed class FakeTradeStation : IReefTradeStation
{
    public string StationId { get; set; } = "reef_test";
    public string DisplayName { get; set; } = "Gelbes Riff";
    public string Tagline { get; set; } = "Testriff";
    public List<TradeOffer> OfferList { get; } = new List<TradeOffer>();
    public IReadOnlyList<TradeOffer> Offers => OfferList;
}

internal sealed class FakeTradeInput : IInputService
{
    public int Navigation;
    public bool Confirm;
    public bool Close;

    public bool IsPickupTriggered() => false;
    public Ray GetPointerRay() => default;
    public bool IsMovementEnabled { get; private set; } = true;
    public void SetMovementEnabled(bool enabled) => IsMovementEnabled = enabled;
    public Vector2 GetMovementAxis() => Vector2.zero;
    public Vector2 GetLookDelta() => Vector2.zero;
    public float GetVerticalSwimAxis() => 0f;
    public float GetCameraZoom() => 0f;
    public bool IsInventoryToggleTriggered() => false;
    public bool IsInventoryTabNextTriggered() => false;
    public bool IsInventoryTabPreviousTriggered() => false;
    public bool IsInteractTriggered() => false;
    public bool IsMapTrashLayerToggleTriggered() => false;
    public bool IsMapZoneLayerToggleTriggered() => false;
    public bool IsMapWindowToggleTriggered() => false;
    public bool IsMapWindowCloseTriggered() => false;
    public bool IsDialogAdvanceTriggered() => false;
    public int GetDialogOptionNavigation() => 0;
    public bool IsDialogOptionConfirmed() => false;
    public int GetDialogOptionNumber() => -1;
    public bool IsDialogCancelTriggered() => false;
    public int GetTradeOfferNavigation() => Navigation;
    public bool IsTradeConfirmTriggered() => Confirm;
    public bool IsTradeCloseTriggered() => Close;
    public bool IsPauseTriggered() => false;
    public bool IsPauseCloseTriggered() => false;
    public bool IsPlaceTriggered() => false;
    public bool IsDecorModeToggleTriggered() => false;
    public int GetDecorSelectionNumber() => -1;
    public int GetDecorCycle() => 0;
    public float GetDecorRotateAxis() => 0f;
    public float GetDecorTiltAxis() => 0f;
    public float GetDecorScaleAxis() => 0f;
    public bool IsDecorAlignToggleTriggered() => false;
    public bool IsDecorTakeBackTriggered() => false;
    public bool IsPlanningViewToggleTriggered() => false;
    public int GetMenuVertical(bool allowLetters) => 0;
    public int GetMenuHorizontal() => 0;
    public int GetMenuRotate(bool allowLetters) => 0;
    public float GetMenuZoom() => 0f;
    public bool IsMenuConfirmTriggered() => false;
    public bool IsMenuBackTriggered() => false;
    public bool IsMenuDeleteTriggered() => false;

    public void Release()
    {
        Navigation = 0;
        Confirm = false;
        Close = false;
    }
}

internal static class TradeOffers
{
    public static TradeOffer Offer(string id, CoralType reward, int amount, params (string trashId, int amount)[] inputs)
    {
        var offer = new TradeOffer { offerId = id, rewardType = reward, rewardAmount = amount };
        foreach ((string trashId, int count) in inputs)
            offer.inputs.Add(new TradeInput { trashId = trashId, amount = count });
        return offer;
    }

    public static TradeOffer Unlocked(this TradeOffer offer, CoralType coral)
    {
        offer.conditions.Add(new TradeCondition { type = TradeConditionType.CoralUnlocked, coralType = coral });
        return offer;
    }

    public static TradeOffer Wellness(this TradeOffer offer, float score)
    {
        offer.conditions.Add(new TradeCondition { type = TradeConditionType.WellnessAtLeast, wellness = score });
        return offer;
    }

    public static TradeOffer State(this TradeOffer offer, ReefState state)
    {
        offer.conditions.Add(new TradeCondition { type = TradeConditionType.ReefStateAtLeast, reefState = state });
        return offer;
    }

    public static TradeOffer Decor(string id, string decorId, int amount, params (string trashId, int amount)[] inputs)
    {
        TradeOffer offer = Offer(id, CoralType.BubbleCoral, amount, inputs);
        offer.rewardKind = TradeRewardKind.Decor;
        offer.rewardDecorId = decorId;
        return offer;
    }

    public static TradeOffer Stock(this TradeOffer offer, int stock)
    {
        offer.stockPerSession = stock;
        return offer;
    }

    public static void Collect(this ITrashCollectionService trash, string trashId, int count)
    {
        for (int i = 0; i < count; i++) trash.NotifyTrashCollected(trashId);
    }
}
