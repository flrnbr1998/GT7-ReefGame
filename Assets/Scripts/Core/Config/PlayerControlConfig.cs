using System;
using UnityEngine;

// Swimming, grounding and the third-person camera of the player. Lives in Assets/Settings (Riff → Setup Player
// Controls); without an asset GameLifetimeScope registers the defaults below.
[CreateAssetMenu(fileName = "PlayerControlConfig", menuName = "Riff/Player Control Config")]
public class PlayerControlConfig : ScriptableObject
{
    public PlayerMotionSettings motion = new PlayerMotionSettings();
    public PlayerCameraSettings camera = new PlayerCameraSettings();

    private static PlayerControlConfig _fallback;

    public static PlayerControlConfig OrDefault(PlayerControlConfig config)
    {
        if (config != null) return config;
        if (_fallback == null)
        {
            _fallback = CreateInstance<PlayerControlConfig>();
            _fallback.hideFlags = HideFlags.HideAndDontSave;
        }
        return _fallback;
    }
}

[Serializable]
public class PlayerMotionSettings
{
    [Header("Speed")]
    [Tooltip("Swimming speed forward in m/s.")]
    [Min(0f)] public float swimSpeed = 12f;
    [Tooltip("Speed of A/D relative to forward.")]
    [Range(0f, 1.5f)] public float strafeFactor = 0.8f;
    [Tooltip("Speed of S relative to forward.")]
    [Range(0f, 1.5f)] public float backwardFactor = 0.6f;
    [Tooltip("Space / Ctrl (C) up and down in m/s, swimming animals only.")]
    [Min(0f)] public float verticalSpeed = 6f;
    [Tooltip("Seconds to reach the target speed (SmoothDamp).")]
    [Min(0.01f)] public float accelerationTime = 0.3f;
    [Tooltip("Seconds to come to rest.")]
    [Min(0.01f)] public float decelerationTime = 0.45f;

    [Header("Look")]
    [Tooltip("Look pitch limit up and down in degrees.")]
    [Range(10f, 89f)] public float maxPitch = 70f;
    [Tooltip("Look pitch the view settles to during a dialog (positive = down).")]
    [Range(-30f, 30f)] public float dialogPitch = 8f;

    [Header("Body")]
    [Tooltip("How much of the look pitch the body of a swimming animal follows.")]
    [Range(0f, 1f)] public float bodyPitchFactor = 0.5f;
    [Range(0f, 60f)] public float maxBodyPitch = 30f;
    [Tooltip("Grounded animals (crab) lean with the slope, at most this many degrees.")]
    [Range(0f, 45f)] public float maxSlopeTilt = 18f;
    [Tooltip("How fast the body follows pitch and slope (higher = faster).")]
    [Min(0f)] public float tiltSharpness = 6f;

    [Header("Ground and surface")]
    [Tooltip("Gap between the lowest point of the visible model and the ground, in metres.")]
    [Min(0f)] public float groundClearance = 0.25f;
    [Tooltip("Height samples per axis over the model's footprint (bow to stern, left to right).")]
    [Range(2, 7)] public int groundSamplesPerAxis = 5;
    [Tooltip("The top of the model stays this far below UnderwaterConfig.surfaceHeight.")]
    [Min(0f)] public float surfaceMargin = 3f;
    [Tooltip("Additional ceiling above the ground under the player; 0 = only the water surface.")]
    [Min(0f)] public float maxHeightAboveGround = 0f;
    [Tooltip("Ceiling above the ground when no water surface is known (no UnderwaterCameraEffect).")]
    [Min(1f)] public float fallbackCeilingAboveGround = 35f;

    [Header("Collision")]
    [Tooltip("Sphere radius of the movement sweep as a share of the model's smaller horizontal half-width.")]
    [Range(0.1f, 1f)] public float collisionRadiusFactor = 0.6f;
    [Min(0.05f)] public float minCollisionRadius = 0.2f;
    [Min(0f)] public float collisionSkin = 0.08f;
    [Tooltip("Layers the movement sweep tests. Ignore Raycast (2), Water (4) and UI (5) are excluded.")]
    public LayerMask obstacleMask = ~((1 << 2) | (1 << 4) | (1 << 5));
}

[Serializable]
public class PlayerCameraSettings
{
    [Header("Distance")]
    [Tooltip("Camera distance = model radius × this + baseDistance (then × zoom × the catalog's cameraDistanceScale).")]
    [Min(0.5f)] public float distanceFactor = 2.4f;
    [Min(0f)] public float baseDistance = 2f;
    [Min(0.5f)] public float minDistance = 2.5f;
    [Min(1f)] public float maxDistance = 45f;
    [Range(0.3f, 1f)] public float minZoom = 0.6f;
    [Range(1f, 3f)] public float maxZoom = 1.6f;
    [Tooltip("Zoom change per mouse-wheel step.")]
    [Min(0f)] public float zoomStep = 0.1f;
    [Min(0f)] public float zoomSharpness = 10f;

    [Header("Framing")]
    [Tooltip("Pivot of the orbit above the model's centre, × model radius.")]
    [Range(0f, 1f)] public float focusHeightFactor = 0.25f;
    [Tooltip("The camera aims this far above the pivot (× model radius), so the character sits below the crosshair.")]
    [Range(0f, 1.5f)] public float framingHeightFactor = 0.45f;

    [Header("Collision")]
    [Min(0.05f)] public float collisionRadius = 0.35f;
    [Tooltip("Closest the camera gets to the pivot when pulled in.")]
    [Min(0.1f)] public float minCameraDistance = 0.6f;
    [Tooltip("How fast the camera goes back out after an obstacle (higher = faster). Pulling in is instant.")]
    [Min(0.1f)] public float easeOutSharpness = 3f;
    [Tooltip("Minimum height of the camera above the terrain.")]
    [Min(0f)] public float terrainClearance = 0.8f;
    [Tooltip("Ignore Raycast (2), Water (4) and UI (5) are excluded.")]
    public LayerMask obstacleMask = ~((1 << 2) | (1 << 4) | (1 << 5));

    [Header("Hide when too close")]
    [Tooltip("Below this camera distance (× model radius) the model is hidden (shadows stay).")]
    [Min(0f)] public float hideBelowRadiusFactor = 1.1f;
}
