using UnityEngine;

// The one pickup-target search: nearest IPickupTarget along the ray that can be picked up now (used by the click
// and by the crosshair, which asks every frame, so no allocation).
public static class PickupTargeting
{
    private const float MaxDistance = 200f;
    private static readonly RaycastHit[] Buffer = new RaycastHit[32];

    public static bool TryFind(Ray ray, out IPickupTarget target)
    {
        target = null;
        if (ray.direction == Vector3.zero) return false;

        int count = Physics.RaycastNonAlloc(ray, Buffer, MaxDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        for (int i = 1; i < count; i++)
        {
            RaycastHit hit = Buffer[i];
            int j = i - 1;
            while (j >= 0 && Buffer[j].distance > hit.distance) { Buffer[j + 1] = Buffer[j]; j--; }
            Buffer[j + 1] = hit;
        }

        for (int i = 0; i < count; i++)
        {
            IPickupTarget candidate = Buffer[i].collider.GetComponentInParent<IPickupTarget>();
            if (candidate == null || !candidate.CanBePickedUp) continue;
            target = candidate;
            return true;
        }
        return false;
    }
}
