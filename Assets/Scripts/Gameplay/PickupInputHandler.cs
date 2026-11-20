using UnityEngine;
using VContainer;

public class PickupInputHandler : MonoBehaviour
{
    [Inject] private IInputService _input;

    private void Update()
    {
        if (!_input.IsPickupTriggered()) return;

        Ray ray = _input.GetPointerRay();
        if (ray.direction == Vector3.zero) return;

        RaycastHit[] hits = Physics.RaycastAll(ray, 200f);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            var handler = hit.collider.GetComponentInParent<TrashPickupHandler>();
            if (handler != null) { handler.StartPickup(); break; }
        }
    }
}
