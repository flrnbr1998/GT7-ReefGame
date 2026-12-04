using System.Collections.Generic;
using UnityEngine;

// Turns an animal prefab or imported model into pure look: a copy without scripts, colliders and rigidbodies,
// scaled to a target size, centred over its parent's pivot with its underside on the pivot. The copy is built under
// an inactive holder, so none of the animal's scripts (movement, quest giver registries) ever wakes up.
// Underside on the pivot (not centred on it): the pivot then stays "the player's feet" like before, which the
// flat distance checks (NPC reach, zones, map) and the dialog shots use; PlayerAvatar re-aligns after the look's
// scale the same way, and PlayerMotionMath works from the bounds, so the ground rule holds either way.
public static class PlayerAvatarFactory
{
    private const int MaxStripPasses = 4;
    private static readonly string[] RigChildren =
        { QuestGiverRig.LookTargetName, QuestGiverRig.LabelName, QuestGiverRig.CourierLabelName, QuestGiverRig.AlertName };

    public static GameObject BuildVisual(GameObject model, Transform parent, float size, Vector3 rotationOffset)
    {
        if (model == null || parent == null) return null;

        var holder = new GameObject("AvatarBuild");
        holder.SetActive(false);
        try
        {
            GameObject copy = Object.Instantiate(model, holder.transform);
            copy.name = model.name + " (Avatar)";
            Strip(copy);

            copy.transform.localPosition = Vector3.zero;
            copy.transform.localRotation = Quaternion.identity;
            Bounds bounds = LocalMeshBounds(copy.transform);
            float longest = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            float factor = longest > 1e-4f ? size / longest : 1f;

            copy.transform.SetParent(parent, false);
            Quaternion rotation = Quaternion.Euler(rotationOffset);
            copy.transform.localRotation = rotation;
            copy.transform.localScale = copy.transform.localScale * factor;
            Vector3 offset = rotation * (bounds.center * factor);
            offset.y -= RotatedHalfHeight(rotation, bounds.extents * factor);
            copy.transform.localPosition = -offset;
            SetLayer(copy.transform, parent.gameObject.layer);
            return copy;
        }
        finally
        {
            Object.Destroy(holder);
        }
    }

    private static float RotatedHalfHeight(Quaternion rotation, Vector3 extents)
    {
        Vector3 x = rotation * new Vector3(extents.x, 0f, 0f);
        Vector3 y = rotation * new Vector3(0f, extents.y, 0f);
        Vector3 z = rotation * new Vector3(0f, 0f, extents.z);
        return Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y);
    }

    // The quest giver labels, "!" and look target of an animal prefab; their text meshes are no part of its look.
    public static void StripQuestRig(Transform root)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            if (child == null || child == root) continue;
            if (System.Array.IndexOf(RigChildren, child.name) >= 0) Object.DestroyImmediate(child.gameObject);
        }
    }

    private static void Strip(GameObject root)
    {
        StripQuestRig(root.transform);

        // Scripts can require each other (RequireComponent), so several passes may be needed.
        for (int pass = 0; pass < MaxStripPasses; pass++)
        {
            bool left = false;
            foreach (MonoBehaviour script in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (script == null) continue;
                Object.DestroyImmediate(script);
                left |= script != null;
            }
            if (!left) break;
        }
        foreach (Collider collider in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
        foreach (Rigidbody body in root.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(body);
    }

    // Renderer.bounds is empty on inactive objects, so the mesh bounds are transformed by hand.
    private static Bounds LocalMeshBounds(Transform root) =>
        TryLocalMeshBounds(root, new[] { root }, false, out Bounds bounds) ? bounds : new Bounds(Vector3.zero, Vector3.one);

    // Mesh bounds of the parts in the local space of `space`. visibleOnly: only enabled renderers on active
    // objects (the look the player sees; particles, trails and text labels have no MeshFilter mesh of their own
    // that counts, text labels are stripped before).
    public static bool TryLocalMeshBounds(Transform space, IEnumerable<Transform> parts, bool visibleOnly, out Bounds bounds)
    {
        var corners = new List<Vector3>();
        Matrix4x4 toSpace = space.worldToLocalMatrix;
        foreach (Transform part in parts)
        {
            if (part == null) continue;
            foreach (MeshFilter filter in part.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) continue;
                if (visibleOnly && !IsShown(filter.GetComponent<MeshRenderer>())) continue;
                AddCorners(corners, filter.sharedMesh.bounds, toSpace * filter.transform.localToWorldMatrix);
            }
            foreach (SkinnedMeshRenderer skinned in part.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skinned.sharedMesh == null || (visibleOnly && !IsShown(skinned))) continue;
                AddCorners(corners, skinned.sharedMesh.bounds, toSpace * skinned.transform.localToWorldMatrix);
            }
        }

        bounds = default;
        if (corners.Count == 0) return false;
        bounds = new Bounds(corners[0], Vector3.zero);
        foreach (Vector3 corner in corners) bounds.Encapsulate(corner);
        return true;
    }

    private static bool IsShown(Renderer renderer) =>
        renderer != null && renderer.enabled && renderer.gameObject.activeInHierarchy;

    private static void AddCorners(List<Vector3> corners, Bounds bounds, Matrix4x4 matrix)
    {
        Vector3 min = bounds.min, max = bounds.max;
        for (int i = 0; i < 8; i++)
            corners.Add(matrix.MultiplyPoint3x4(new Vector3(
                (i & 1) == 0 ? min.x : max.x,
                (i & 2) == 0 ? min.y : max.y,
                (i & 4) == 0 ? min.z : max.z)));
    }

    private static void SetLayer(Transform root, int layer)
    {
        root.gameObject.layer = layer;
        foreach (Transform child in root) SetLayer(child, layer);
    }
}
