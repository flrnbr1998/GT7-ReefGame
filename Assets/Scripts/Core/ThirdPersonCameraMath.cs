using UnityEngine;

// The follow camera as pure math: distance from the model's size, orbit pivot, framing, collision distance
// smoothing (instant in, slow out), minimum height and when the model must be hidden. Physics stays in the rig.
public static class ThirdPersonCameraMath
{
    public static float Distance(float modelRadius, float zoom, float distanceScale, PlayerCameraSettings settings)
    {
        float distance = modelRadius * settings.distanceFactor + settings.baseDistance;
        distance = Mathf.Clamp(distance, settings.minDistance, settings.maxDistance);
        return distance * Mathf.Clamp(zoom, settings.minZoom, settings.maxZoom) * Mathf.Max(0.1f, distanceScale);
    }

    public static float StepZoom(float zoom, float wheelSteps, PlayerCameraSettings settings) =>
        Mathf.Clamp(zoom - wheelSteps * settings.zoomStep, settings.minZoom, settings.maxZoom);

    // Orbit pivot slightly above the model's centre.
    public static Vector3 Focus(Vector3 modelCentre, float modelRadius, PlayerCameraSettings settings) =>
        modelCentre + Vector3.up * (modelRadius * settings.focusHeightFactor);

    // The camera aims above the pivot, so the character sits below the image centre and the crosshair stays free.
    public static Vector3 AimPoint(Vector3 focus, float modelRadius, PlayerCameraSettings settings) =>
        focus + Vector3.up * (modelRadius * settings.framingHeightFactor);

    public static Vector3 Position(Vector3 aimPoint, Vector3 viewDirection, float distance) =>
        aimPoint - viewDirection * distance;

    // Obstacles pull the camera in at once (never a frame inside a rock); free space lets it back out slowly.
    public static float SmoothDistance(float current, float target, float easeOutSharpness, float deltaTime)
    {
        if (target <= current || float.IsNaN(current)) return target;
        return Mathf.Min(target, Mathf.Lerp(current, target, 1f - Mathf.Exp(-easeOutSharpness * deltaTime)));
    }

    // Distance left after a hit at hitDistance along the ray, never closer than minDistance.
    public static float ClearDistance(float wanted, bool blocked, float hitDistance, float minDistance)
    {
        if (!blocked) return wanted;
        return Mathf.Clamp(hitDistance, Mathf.Min(minDistance, wanted), wanted);
    }

    public static Vector3 KeepAbove(Vector3 position, float groundHeight, float clearance)
    {
        float floor = groundHeight + clearance;
        if (position.y < floor) position.y = floor;
        return position;
    }

    public static bool HideModel(float cameraToFocus, float modelRadius, PlayerCameraSettings settings) =>
        cameraToFocus < modelRadius * settings.hideBelowRadiusFactor;
}
