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

        Ray ray = _input.GetPointerRay();
        if (ray.direction == Vector3.zero) return;

        RaycastHit[] hits = Physics.RaycastAll(ray, 200f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            IPickupTarget target = hit.collider.GetComponentInParent<IPickupTarget>();
            if (target == null || !target.CanBePickedUp) continue;
            target.PickUp();
            break;
        }
    }
}
