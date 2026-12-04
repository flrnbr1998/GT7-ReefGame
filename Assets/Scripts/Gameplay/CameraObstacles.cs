using UnityEngine;

// Which colliders stop the player, the follow camera and the dialog camera. The reef groups contain invisible
// blocker cubes up to 80 m wide that steer animals but are no walls: only visible geometry counts. Bodies with
// a Rigidbody (trash, animals) are no obstacles either — the camera must not jump for a drifting cup.
public static class CameraObstacles
{
    public static bool BlocksView(Collider collider)
    {
        if (collider == null || collider.isTrigger) return false;
        if (collider is TerrainCollider) return true;
        if (collider.attachedRigidbody != null) return false;
        Renderer renderer = collider.GetComponent<Renderer>();
        return renderer != null && renderer.enabled;
    }

    // Movement: the terrain is handled by the ground rule, so only visible solid objects block.
    public static bool BlocksMovement(Collider collider) => !(collider is TerrainCollider) && BlocksView(collider);

    // Nearest hit along the sweep that blocks; hits at distance 0 (sweep starts inside a collider) are skipped,
    // so nothing ever gets stuck inside a rock.
    public static bool SphereCast(Vector3 origin, float radius, Vector3 direction, float distance, LayerMask mask,
        RaycastHit[] buffer, Transform ignoreRoot, bool forMovement, out RaycastHit nearest)
    {
        nearest = default;
        if (distance <= 1e-5f) return false;
        int count = Physics.SphereCastNonAlloc(origin, radius, direction, buffer, distance, mask, QueryTriggerInteraction.Ignore);
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = buffer[i];
            if (hit.distance <= 0f) continue;
            if (ignoreRoot != null && hit.collider.transform.IsChildOf(ignoreRoot)) continue;
            if (forMovement ? !BlocksMovement(hit.collider) : !BlocksView(hit.collider)) continue;
            if (found && hit.distance >= nearest.distance) continue;
            nearest = hit;
            found = true;
        }
        return found;
    }
}
