using UnityEngine;

public class PickupInputHandler : MonoBehaviour
{
    private void Update()
    {
        if (!Input.GetMouseButtonDown(0)) return;

        Camera cam = PS_TiltFive.Core.CameraHelper.Main;
        if (cam == null) return;

        Ray ray = cam.ScreenPointToRay(Input.mousePosition);
        RaycastHit[] hits = Physics.RaycastAll(ray, 200f);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            var handler = hit.collider.GetComponentInParent<TrashPickupHandler>();
            if (handler != null) { handler.StartPickup(); break; }
        }
    }
}
