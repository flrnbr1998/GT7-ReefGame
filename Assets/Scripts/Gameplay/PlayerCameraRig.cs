using UnityEngine;
using VContainer;

// Third-person follow camera on the main camera itself (so UnderwaterCameraEffect, MarineSnowRenderer, the
// AudioListener and CameraHelper.Main stay on the same camera). It is not a child of the player: its pose is
// computed every LateUpdate from the player's yaw/look pitch and the visible model's size (PlayerAvatar), pulled
// in by visible obstacles (CameraObstacles, same rule as the dialog camera) and kept above the terrain.
// DialogCameraDirector overrides it during dialogs and blends back to Pose, which keeps being computed.
[DefaultExecutionOrder(900)]
public class PlayerCameraRig : MonoBehaviour
{
    private const int MaxHits = 8;

    [Tooltip("Empty = the PlayerController in the scene (injected).")]
    [SerializeField] private PlayerController _player;

    [Inject] private IInputService _input;
    [Inject] private PlayerControlConfig _config;

    private readonly RaycastHit[] _hits = new RaycastHit[MaxHits];
    private Terrain _terrain;
    private UnderwaterCameraEffect _water;
    private float _zoom = 1f;
    private float _targetZoom = 1f;
    private float _distance = float.NaN;
    private bool _overridden;

    // Where the follow camera wants to be this frame, also while a dialog overrides it.
    public CameraPose Pose { get; private set; }
    public bool HasPose { get; private set; }

    private PlayerCameraSettings Settings => PlayerControlConfig.OrDefault(_config).camera;

    [Inject]
    public void Construct(PlayerController player)
    {
        if (_player == null) _player = player;
    }

    private void Awake()
    {
        // Runs in the player's hierarchy no more: the pose is set in world space every frame.
        if (transform.parent != null) transform.SetParent(null, true);
    }

    private void Start()
    {
        _terrain = Terrain.activeTerrain;
        _water = GetComponent<UnderwaterCameraEffect>();
        if (_player == null) Debug.LogWarning("[PlayerCameraRig] No PlayerController — the camera does not follow.", this);
    }

    // The dialog director takes over; the model must be visible in every dialog shot.
    public void SetOverridden(bool overridden)
    {
        _overridden = overridden;
        if (overridden && _player != null && _player.Avatar != null) _player.Avatar.SetHiddenForCamera(false);
        if (!overridden && HasPose) Apply(Pose);
    }

    private void LateUpdate()
    {
        if (_player == null) return;
        PlayerCameraSettings settings = Settings;
        float dt = Time.unscaledDeltaTime;

        if (!_overridden && _input != null && !CoralRingInventory.IsVisible)
            _targetZoom = ThirdPersonCameraMath.StepZoom(_targetZoom, _input.GetCameraZoom(), settings);
        _zoom = PlayerMotionMath.Approach(_zoom, _targetZoom, settings.zoomSharpness, dt);

        Transform player = _player.transform;
        Bounds bounds = _player.ModelBounds;
        float radius = Mathf.Max(0.1f, bounds.extents.magnitude);
        Vector3 focus = ThirdPersonCameraMath.Focus(player.TransformPoint(bounds.center), radius, settings);
        Vector3 aim = ClearAim(focus, ThirdPersonCameraMath.AimPoint(focus, radius, settings), settings);

        Quaternion rotation = Quaternion.Euler(_player.LookPitch, _player.Yaw * Mathf.Rad2Deg, 0f);
        Vector3 back = rotation * Vector3.back;
        float wanted = ThirdPersonCameraMath.Distance(radius, _zoom, _player.CameraDistanceScale, settings);
        bool blocked = CameraObstacles.SphereCast(aim, settings.collisionRadius, back, wanted, settings.obstacleMask,
            _hits, player, false, out RaycastHit hit);
        float clear = ThirdPersonCameraMath.ClearDistance(wanted, blocked, hit.distance, settings.minCameraDistance);
        _distance = ThirdPersonCameraMath.SmoothDistance(_distance, clear, settings.easeOutSharpness, dt);

        Vector3 position = ThirdPersonCameraMath.Position(aim, -back, _distance);
        if (_terrain != null)
            position = ThirdPersonCameraMath.KeepAbove(position, _terrain.SampleHeight(position) + _terrain.GetPosition().y,
                settings.terrainClearance);
        // The surface is only drawn from below; the camera never leaves the water.
        if (_water != null) position = UnderwaterSurfaceMath.KeepBelowSurface(position, _water.SurfaceHeight);

        Pose = new CameraPose(position, rotation, CurrentFov());
        HasPose = true;
        if (_overridden) return;

        Apply(Pose);
        if (_player.Avatar != null)
            _player.Avatar.SetHiddenForCamera(ThirdPersonCameraMath.HideModel(Vector3.Distance(position, focus), radius, settings));
    }

    // Under an overhang the aim point above the body may sit inside rock; it then stays below the ceiling.
    private Vector3 ClearAim(Vector3 focus, Vector3 aim, PlayerCameraSettings settings)
    {
        Vector3 up = aim - focus;
        float height = up.magnitude;
        if (height < 1e-4f) return aim;
        if (!CameraObstacles.SphereCast(focus, settings.collisionRadius, up / height, height, settings.obstacleMask,
                _hits, _player.transform, false, out RaycastHit hit)) return aim;
        return focus + up / height * Mathf.Max(0f, hit.distance - settings.collisionRadius);
    }

    private float CurrentFov()
    {
        Camera cam = GetComponent<Camera>();
        return cam != null ? cam.fieldOfView : 60f;
    }

    private void Apply(CameraPose pose) => transform.SetPositionAndRotation(pose.position, pose.rotation);
}
