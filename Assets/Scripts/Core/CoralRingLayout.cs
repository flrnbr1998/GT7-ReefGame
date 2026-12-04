using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class CoralRingSettings
{
    public float radiusFactor = 1.3f;
    public float minRadius = 2f;
    public float maxRadius = 14f;
    public float tileSize = 88f;
    public float selectedScale = 1.25f;
    public float backScale = 0.6f;
    public float backAlpha = 0.45f;
    public float rotateSmoothTime = 0.12f;
    public float fadeSeconds = 0.12f;
    public float captionGap = 12f;
}

// Geometry of the coral ring: tiles on a horizontal circle around the player model, the selected one facing the camera.
public static class CoralRingLayout
{
    public static float RingRadius(float modelRadius, CoralRingSettings s) =>
        Mathf.Clamp(modelRadius * s.radiusFactor, s.minRadius, s.maxRadius);

    // Degrees, wrapped to [-180, 180); 0 = the selected slot (towards the camera).
    public static float SlotAngle(int index, float shownSelection, int count)
    {
        if (count <= 0) return 0f;
        return Wrap180((index - shownSelection) * 360f / count);
    }

    public static Vector3 SlotOffset(float angleDeg, Vector3 towardCamera, float radius)
    {
        towardCamera.y = 0f;
        Vector3 dir = towardCamera.sqrMagnitude < 0.001f * 0.001f ? Vector3.forward : towardCamera.normalized;
        // Rotation about world up (Unity's left-handed convention), written out so it stays plain managed code.
        float rad = angleDeg * Mathf.Deg2Rad;
        float sin = Mathf.Sin(rad), cos = Mathf.Cos(rad);
        return new Vector3(dir.x * cos + dir.z * sin, 0f, -dir.x * sin + dir.z * cos) * radius;
    }

    public static float Frontness(float angleDeg) => (Mathf.Cos(angleDeg * Mathf.Deg2Rad) + 1f) * 0.5f;

    public static float SlotScale(float frontness, bool selected, CoralRingSettings s) =>
        Mathf.Lerp(s.backScale, 1f, frontness) * (selected ? s.selectedScale : 1f);

    public static float SlotAlpha(float frontness, CoralRingSettings s) => Mathf.Lerp(s.backAlpha, 1f, frontness);

    // Smooth step towards the target along the shortest way round the ring.
    public static float StepSelection(float shown, int target, int count, ref float velocity, float smoothTime, float dt)
    {
        if (count <= 1) { velocity = 0f; return target; }
        float delta = Wrap(target - shown, count);
        float next = Mathf.SmoothDamp(shown, shown + delta, ref velocity, smoothTime, Mathf.Infinity, dt);
        next = ((next % count) + count) % count;
        return next >= count ? 0f : next;
    }

    // Back first (lowest frontness), ties by lower index; the selected slot ends up last = drawn on top.
    public static void OrderBackToFront(IReadOnlyList<float> angles, List<int> result)
    {
        result.Clear();
        for (int i = 0; i < angles.Count; i++) result.Add(i);
        result.Sort((a, b) =>
        {
            int c = Frontness(angles[a]).CompareTo(Frontness(angles[b]));
            return c != 0 ? c : a.CompareTo(b);
        });
    }

    private static float Wrap180(float deg)
    {
        deg = ((deg + 180f) % 360f + 360f) % 360f - 180f;
        return deg;
    }

    // [-count/2, count/2)
    private static float Wrap(float delta, int count)
    {
        float half = count * 0.5f;
        return ((delta + half) % count + count) % count - half;
    }
}
