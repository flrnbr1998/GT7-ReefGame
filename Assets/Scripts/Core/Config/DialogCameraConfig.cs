using UnityEngine;

// Tuning for the dialog camera. Distances marked "× size" scale with the subject's bounds radius,
// so a small crab gets a low, close shot and a turtle a wider one without per-NPC cameras.
[CreateAssetMenu(fileName = "DialogCameraConfig", menuName = "Riff/Dialog Camera Config")]
public class DialogCameraConfig : ScriptableObject
{
    [Header("Subjects")]
    [Tooltip("Bounds radius limits, so a missing or huge renderer cannot produce absurd shots.")]
    public float minSubjectSize = 0.25f;
    public float maxSubjectSize = 4f;

    [Header("Over Shoulder")]
    [Tooltip("Behind the player's look target (× player size); about 1.3 × the side offset keeps the shoulder in frame.")]
    public float overShoulderBack = 1.3f;
    [Tooltip("Sideways off the player's shoulder (× player size).")]
    public float overShoulderSide = 1f;
    [Tooltip("Above the player's look target (× player size).")]
    public float overShoulderHeight = 0.3f;
    public float overShoulderFov = 42f;
    [Tooltip("Where the NPC sits horizontally: 0 = centre, 0.33 = on the third line, 1 = screen edge.")]
    [Range(0f, 0.8f)] public float overShoulderThirds = 0.33f;
    [Tooltip("Big animals (manta ray, shark): the FOV widens until the NPC's radius fills at most this × half the frame height.")]
    public float overShoulderMaxFill = 1.2f;

    [Header("Close-Up (NPC and player)")]
    [Tooltip("Distance to the subject (× subject size).")]
    public float closeUpDistance = 3.2f;
    public float closeUpMinDistance = 0.7f;
    [Tooltip("Degrees off the line towards the other subject, so the shot is frontal but not flat.")]
    [Range(0f, 80f)] public float closeUpAngle = 28f;
    [Tooltip("Above the look target (× subject size); small values keep the camera low for small animals.")]
    public float closeUpHeight = 0.15f;
    public float closeUpFov = 34f;
    [Range(0f, 0.8f)] public float closeUpThirds = 0.15f;
    [Tooltip("A close-up never moves farther from its subject than this × the distance between both subjects " +
             "(a shark's close-up would end up behind the player); the FOV widens instead to keep the framing.")]
    [Range(0.2f, 1f)] public float closeUpMaxSeparation = 0.8f;

    [Header("Wide")]
    [Tooltip("Distance from the midpoint (× separation of both subjects).")]
    public float wideDistance = 1.3f;
    public float wideMinDistance = 3f;
    public float wideHeight = 1.2f;
    public float wideFov = 50f;

    [Header("Big subjects")]
    [Tooltip("Upper limit when a shot widens its FOV for a big animal.")]
    public float maxFov = 70f;

    [Header("Collision")]
    public float collisionRadius = 0.2f;
    public float minCameraDistance = 0.4f;
    public float terrainClearance = 0.3f;
    [Tooltip("Same as AnimalMovementBase: Ignore Raycast (2), Water (4) and UI (5) never block the camera.")]
    public LayerMask obstacleMask = ~((1 << 2) | (1 << 4) | (1 << 5));

    [Header("Timing (unscaled)")]
    [Range(0.1f, 2f)] public float blendInSeconds = 0.65f;
    [Range(0.1f, 2f)] public float blendOutSeconds = 0.6f;

    [Header("Handheld")]
    public float handheldPosition = 0.015f;
    public float handheldRotation = 0.35f;
    public float handheldFrequency = 0.22f;

    [Header("Vignette")]
    [Tooltip("Vignette intensity of UnderwaterCameraEffect while a dialog runs (runtime override, the asset is untouched).")]
    [Range(0f, 1f)] public float dialogVignetteIntensity = 0.6f;

    private static DialogCameraConfig _fallback;

    public static DialogCameraConfig OrDefault(DialogCameraConfig config)
    {
        if (config != null) return config;
        if (_fallback == null)
        {
            _fallback = CreateInstance<DialogCameraConfig>();
            _fallback.hideFlags = HideFlags.HideAndDontSave;
        }
        return _fallback;
    }
}
