using UnityEngine;
using VContainer;

// The one place that decides what the left click picks up under the crosshair: the nearest IPickupTarget along
// the pointer ray that can be picked up now (trash, or a grown coral with something to harvest — a coral without
// a harvest is skipped, so trash behind it stays reachable). Decor corals are no pickup target — they go back with
// their own key.
public class PickupInputHandler : MonoBehaviour
{
    [Inject] private IInputService _input;

    private void Update()
    {
        if (!_input.IsPickupTriggered()) return;

        if (PickupTargeting.TryFind(_input.GetPointerRay(), out IPickupTarget target)) target.PickUp();
    }
}
