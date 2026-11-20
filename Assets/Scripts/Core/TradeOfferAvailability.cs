// Why an offer cannot be traded right now. Checked in this order (first hit wins): SoldOut → Wellness → Locked → Trash;
// wellness comes before the unlock because it is the goal the player can work towards right now.
public enum TradeBlockReason { None, SoldOut, CoralLocked, WellnessTooLow, NotEnoughTrash }

public readonly struct TradeOfferAvailability
{
    public readonly TradeBlockReason Reason;
    // CoralLocked: the coral type the condition asks for.
    public readonly CoralType LockedCoral;
    // WellnessTooLow: the required score.
    public readonly float RequiredWellness;
    // NotEnoughTrash: the first input that is short.
    public readonly string MissingTrashId;

    private TradeOfferAvailability(TradeBlockReason reason, CoralType lockedCoral, float requiredWellness, string missingTrashId)
    {
        Reason = reason;
        LockedCoral = lockedCoral;
        RequiredWellness = requiredWellness;
        MissingTrashId = missingTrashId;
    }

    public bool CanTrade => Reason == TradeBlockReason.None;

    public static TradeOfferAvailability Available => new TradeOfferAvailability(TradeBlockReason.None, default, 0f, null);
    public static TradeOfferAvailability SoldOut => new TradeOfferAvailability(TradeBlockReason.SoldOut, default, 0f, null);
    public static TradeOfferAvailability Locked(CoralType coral) => new TradeOfferAvailability(TradeBlockReason.CoralLocked, coral, 0f, null);
    public static TradeOfferAvailability Wellness(float required) => new TradeOfferAvailability(TradeBlockReason.WellnessTooLow, default, required, null);
    public static TradeOfferAvailability Trash(string trashId) => new TradeOfferAvailability(TradeBlockReason.NotEnoughTrash, default, 0f, trashId);
}
