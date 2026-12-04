using UnityEngine;

public enum AimReticleState { Idle, Pickup, Harvest, PlantValid, PlantNoSeedling, PlantNoGround }

public enum AimTargetKind { None, Trash, Coral }

public enum PlantAim { None, Valid, NoSeedling }

// The one place that decides what the crosshair shows: a pickable target wins over the planting states
// (left click works while the coral ring is open too).
public static class AimReticleRules
{
    public static AimReticleState Resolve(AimTargetKind target, bool ringOpen, PlantAim plant)
    {
        if (target == AimTargetKind.Trash) return AimReticleState.Pickup;
        if (target == AimTargetKind.Coral) return AimReticleState.Harvest;
        if (!ringOpen) return AimReticleState.Idle;
        switch (plant)
        {
            case PlantAim.Valid: return AimReticleState.PlantValid;
            case PlantAim.NoSeedling: return AimReticleState.PlantNoSeedling;
            default: return AimReticleState.PlantNoGround;
        }
    }

    public static bool ShowsRing(AimReticleState state) =>
        state == AimReticleState.Pickup || state == AimReticleState.Harvest ||
        state == AimReticleState.PlantValid || state == AimReticleState.PlantNoSeedling;

    public static string Caption(AimReticleState state)
    {
        switch (state)
        {
            case AimReticleState.Pickup: return "Aufheben";
            case AimReticleState.Harvest: return "Ernten";
            case AimReticleState.PlantNoSeedling: return "Keine Setzlinge";
            default: return string.Empty;
        }
    }
}

// Harvest hitbox of a grown coral: the grown mesh bounds (local space) with padding, so a click on any visible part hits.
public static class CoralHitbox
{
    public const float Padding = 0.3f;
    public const float MinSize = 1.5f;
    public const float MaxBelowPivot = 0.2f;

    public static Bounds Fit(Bounds localMesh)
    {
        Vector3 min = localMesh.min - Vector3.one * Padding;
        Vector3 max = localMesh.max + Vector3.one * Padding;
        if (min.y < -MaxBelowPivot) min.y = -MaxBelowPivot;
        if (max.y < min.y) max.y = min.y;

        Vector3 size = max - min;
        Vector3 center = (min + max) * 0.5f;
        size.x = Mathf.Max(size.x, MinSize);
        size.y = Mathf.Max(size.y, MinSize);
        size.z = Mathf.Max(size.z, MinSize);
        // Growing to MinSize keeps the lower edge, so the box never sinks below the clamped bottom.
        center.y = min.y + size.y * 0.5f;
        return new Bounds(center, size);
    }
}
