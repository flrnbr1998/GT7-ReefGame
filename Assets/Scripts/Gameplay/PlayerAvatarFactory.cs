using System.Collections.Generic;
using UnityEngine;

// Turns an animal prefab or imported model into pure look: a copy without scripts, colliders and rigidbodies,
// scaled to a target size and centred on its parent. The copy is built under an inactive holder, so none of the
// animal's scripts (movement, quest giver registries) ever wakes up.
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
            copy.transform.localPosition = -(rotation * (bounds.center * factor));
            SetLayer(copy.transform, parent.gameObject.layer);
            return copy;
        }
        finally
        {
            Object.Destroy(holder);
        }
    }

    private static void Strip(GameObject root)
    {
        foreach (string child in RigChildren)
        {
            Transform rig = root.transform.Find(child);
            if (rig != null) Object.DestroyImmediate(rig.gameObject);
        }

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
    private static Bounds LocalMeshBounds(Transform root)
    {
        var corners = new List<Vector3>();
        Matrix4x4 toRoot = root.worldToLocalMatrix;
        foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            if (filter.sharedMesh != null) AddCorners(corners, filter.sharedMesh.bounds, toRoot * filter.transform.localToWorldMatrix);
        foreach (SkinnedMeshRenderer skinned in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (skinned.sharedMesh != null) AddCorners(corners, skinned.sharedMesh.bounds, toRoot * skinned.transform.localToWorldMatrix);

        if (corners.Count == 0) return new Bounds(Vector3.zero, Vector3.one);
        var bounds = new Bounds(corners[0], Vector3.zero);
        foreach (Vector3 corner in corners) bounds.Encapsulate(corner);
        return bounds;
    }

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
