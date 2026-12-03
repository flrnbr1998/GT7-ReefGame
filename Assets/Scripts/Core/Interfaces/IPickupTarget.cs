// Something the left click picks up through the crosshair: trash, or a grown coral to harvest (CoralHarvestTarget).
// PickupInputHandler is the one place that decides what is under the crosshair; decor corals are deliberately not
// pickup targets.
public interface IPickupTarget
{
    bool CanBePickedUp { get; }
    void PickUp();
}
