using UnityEngine;

// The main camera while the decor build mode is open: orbits the decor being placed (or the edit focus), mouse =
// orbit, wheel = zoom, follows it softly, pulled in by visible obstacles (CameraObstacles), above the terrain and
// below the water surface. Takes over from PlayerCameraRig like DialogCameraDirector: SetOverridden + blend in,
// blend out to the rig's Pose (which keeps being computed), then hand back. Driven by DecorBuildModeController;
// added to the main camera at runtime.
[DefaultExecutionOrder(950)]
public class DecorBuildCamera : MonoBehaviour
{
    private const int MaxHits = 8;

    private enum Mode { Idle, BlendIn, Hold, BlendOut }

    private readonly RaycastHit[] _hits = new RaycastHit[MaxHits];
    private PlayerCameraRig _rig;
    private UnderwaterCameraEffect _water;
    private Terrain _terrain;
    private PlayerCameraSettings _settings = new PlayerCameraSettings();
    private Transform _ignoreRoot;

    private Mode _mode;
    private float _blend;
    private Vector3 _blendFromPosition;
    private Quaternion _blendFromRotation;
    private Vector3 _lastPosition;
    private Quaternion _lastRotation;

    private Vector3 _targetFocus;
    private Vector3 _focus;
    private float _radius = 1f;
    private float _yaw;
    private float _pitch = DecorBuildMath.StartPitch;
    private float _zoom = 1f;
    private float _distance = float.NaN;

    public bool IsActive => _mode != Mode.Idle && _mode != Mode.BlendOut;
    // Yaw of the orbit in degrees: W/A/S/D move relative to it.
    public float Yaw => _yaw;
    public Vector3 Forward => IsActive ? transform.forward : DecorBuildMath.OrbitRotation(_yaw, _pitch) * Vector3.forward;

    public void Configure(PlayerCameraSettings settings, Transform ignoreRoot)
    {
        if (settings != null) _settings = settings;
        _ignoreRoot = ignoreRoot;
    }

    private void Awake()
    {
        _rig = GetComponent<PlayerCameraRig>();
        _water = GetComponent<UnderwaterCameraEffect>();
        _terrain = Terrain.activeTerrain;
    }

    public void Begin(Vector3 focus, float radius, float yaw)
    {
        if (_rig != null) _rig.SetOverridden(true);
        _blendFromPosition = transform.position;
        _blendFromRotation = transform.rotation;
        _lastPosition = _blendFromPosition;
        _lastRotation = _blendFromRotation;
        _targetFocus = _focus = focus;
        _radius = Mathf.Max(0.1f, radius);
        _yaw = yaw;
        _pitch = DecorBuildMath.StartPitch;
        _zoom = 1f;
        _distance = float.NaN;
        _blend = 0f;
        _mode = Mode.BlendIn;
    }

    public void SetTarget(Vector3 focus, float radius)
    {
        _targetFocus = focus;
        _radius = Mathf.Max(0.1f, radius);
    }

    public void Orbit(Vector2 lookDelta, float zoomSteps)
    {
        if (!IsActive) return;
        _yaw = Mathf.Repeat(_yaw + lookDelta.x, 360f);
        _pitch = DecorBuildMath.ClampPitch(_pitch - lookDelta.y);
        _zoom = DecorBuildMath.StepZoom(_zoom, zoomSteps);
    }

    public void End()
    {
        if (_mode == Mode.Idle || _mode == Mode.BlendOut) return;
        _blendFromPosition = _lastPosition;
        _blendFromRotation = _lastRotation;
        _blend = 0f;
        _mode = _rig != null ? Mode.BlendOut : Mode.Idle;
        if (_mode == Mode.Idle) HandBack();
    }

    private void OnDisable()
    {
        if (_mode != Mode.Idle) HandBack();
    }

    private void LateUpdate()
    {
        if (_mode == Mode.Idle) return;
        float dt = Time.unscaledDeltaTime;

        if (_mode == Mode.BlendOut)
        {
            _blend = Mathf.Clamp01(_blend + dt / DecorBuildMath.BlendSeconds);
            if (_blend >= 1f || _rig == null || !_rig.HasPose)
            {
                HandBack();
                return;
            }
            float t = Ease(_blend);
            Apply(Vector3.Lerp(_blendFromPosition, _rig.Pose.position, t),
                Quaternion.Slerp(_blendFromRotation, _rig.Pose.rotation, t));
            return;
        }

        _focus = Vector3.Lerp(_focus, _targetFocus, 1f - Mathf.Exp(-DecorBuildMath.FollowSharpness * dt));
        Quaternion rotation = DecorBuildMath.OrbitRotation(_yaw, _pitch);
        Vector3 back = rotation * Vector3.back;
        float wanted = DecorBuildMath.OrbitDistance(_radius, _zoom);
        bool blocked = CameraObstacles.SphereCast(_focus, _settings.collisionRadius, back, wanted, _settings.obstacleMask,
            _hits, _ignoreRoot, false, out RaycastHit hit);
        float clear = ThirdPersonCameraMath.ClearDistance(wanted, blocked, hit.distance, _settings.minCameraDistance);
        _distance = ThirdPersonCameraMath.SmoothDistance(_distance, clear, _settings.easeOutSharpness, dt);

        Vector3 position = ThirdPersonCameraMath.Position(_focus, -back, _distance);
        if (_terrain != null)
            position = ThirdPersonCameraMath.KeepAbove(position, _terrain.SampleHeight(position) + _terrain.GetPosition().y,
                _settings.terrainClearance);
        if (_water != null) position = UnderwaterSurfaceMath.KeepBelowSurface(position, _water.SurfaceHeight);
        // Pushed up by the terrain or down by the surface: still look at the focus.
        Vector3 toFocus = _focus - position;
        if (toFocus.sqrMagnitude > 1e-6f) rotation = Quaternion.LookRotation(toFocus, Vector3.up);

        if (_mode == Mode.BlendIn)
        {
            _blend = Mathf.Clamp01(_blend + dt / DecorBuildMath.BlendSeconds);
            float t = Ease(_blend);
            position = Vector3.Lerp(_blendFromPosition, position, t);
            rotation = Quaternion.Slerp(_blendFromRotation, rotation, t);
            if (_blend >= 1f) _mode = Mode.Hold;
        }
        Apply(position, rotation);
    }

    private void HandBack()
    {
        _mode = Mode.Idle;
        if (_rig != null) _rig.SetOverridden(false);
    }

    private void Apply(Vector3 position, Quaternion rotation)
    {
        transform.SetPositionAndRotation(position, rotation);
        _lastPosition = position;
        _lastRotation = rotation;
    }

    private static float Ease(float t) => t * t * (3f - 2f * t);
}
