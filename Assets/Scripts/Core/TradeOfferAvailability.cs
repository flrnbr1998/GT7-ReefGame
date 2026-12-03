// Why a recipe cannot be crafted right now. Checked in this order (first hit wins):
// SoldOut → Wellness → ReefState → Locked → Trash; wellness comes before the unlock because it is the goal the
// player can work towards right now. Recipes blocked by ReefState or Locked are not shown at all (IsRevealed).
// Appended only (the values are compared, never serialized, but tests name them).
public enum TradeBlockReason { None, SoldOut, CoralLocked, WellnessTooLow, NotEnoughTrash, ReefStateTooLow }

public readonly struct TradeOfferAvailability
{
    public readonly TradeBlockReason Reason;
    // CoralLocked: the coral type the condition asks for.
    public readonly CoralType LockedCoral;
    // WellnessTooLow: the required score.
    public readonly float RequiredWellness;
    // NotEnoughTrash: the first input that is short.
    public readonly string MissingTrashId;
    // ReefStateTooLow: the state the recipe waits for.
    public readonly ReefState RequiredState;

    private TradeOfferAvailability(TradeBlockReason reason, CoralType lockedCoral, float requiredWellness, string missingTrashId,
                                   ReefState requiredState = ReefState.Degraded)
    {
        Reason = reason;
        LockedCoral = lockedCoral;
        RequiredWellness = requiredWellness;
        MissingTrashId = missingTrashId;
        RequiredState = requiredState;
    }

    public bool CanTrade => Reason == TradeBlockReason.None;

    public static TradeOfferAvailability Available => new TradeOfferAvailability(TradeBlockReason.None, default, 0f, null);
    public static TradeOfferAvailability SoldOut => new TradeOfferAvailability(TradeBlockReason.SoldOut, default, 0f, null);
    public static TradeOfferAvailability Locked(CoralType coral) => new TradeOfferAvailability(TradeBlockReason.CoralLocked, coral, 0f, null);
    public static TradeOfferAvailability Wellness(float required) => new TradeOfferAvailability(TradeBlockReason.WellnessTooLow, default, required, null);
    public static TradeOfferAvailability State(ReefState required) => new TradeOfferAvailability(TradeBlockReason.ReefStateTooLow, default, 0f, null, required);
    public static TradeOfferAvailability Trash(string trashId) => new TradeOfferAvailability(TradeBlockReason.NotEnoughTrash, default, 0f, trashId);
}
