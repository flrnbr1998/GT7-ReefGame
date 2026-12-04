using UnityEngine;
using VContainer;

// Third-person swimming: the mouse turns the view (yaw + pitch), W/S swim along it, A/D sideways, Space / Ctrl
// up and down. The body never enters the ground: PlayerMotionMath lifts the pivot until the underside of the
// visible model (PlayerAvatar.LocalBounds) clears the terrain at every footprint sample, and keeps its top below
// the water surface. Rocks and reef meshes are swept with a sphere (no Rigidbody, no CharacterController — the
// reef's invisible blocker cubes would wall off whole areas, CameraObstacles ignores them like the animals do).
public class PlayerController : MonoBehaviour, ISaveContributor
{
    private const int MaxHits = 8;
    private const int SweepIterations = 3;

    [SerializeField] private Terrain terrain;
    [Tooltip("How fast the player turns towards the animal during a dialog (higher = faster).")]
    [SerializeField] private float _dialogTurnSharpness = 5f;

    [Inject] private IInputService _input;
    [Inject] private IDialogService _dialogs;
    [Inject] private PlayerControlConfig _config;

    private readonly RaycastHit[] _hits = new RaycastHit[MaxHits];
    private PlayerAvatar _avatar;
    private float _surfaceHeight = float.NaN;

    // Yaw in radians: the single source of the heading (mouse look, dialog turn, save).
    private float _angle;
    private float _lookPitch;
    private float _bodyPitch;
    private float _bodyRoll;
    private Vector3 _velocity;
    private Vector3 _velocityChange;

    public float Yaw => _angle;
    // Look pitch in degrees, Unity convention (positive = looking down). Drives the camera, and for swimmers the body.
    public float LookPitch => _lookPitch;
    public Bounds ModelBounds => _avatar != null ? _avatar.LocalBounds : new Bounds(new Vector3(0f, 0.5f, 0f), Vector3.one);
    public float ModelRadius => ModelBounds.extents.magnitude;
    public float CameraDistanceScale => _avatar != null ? _avatar.CameraDistanceScale : 1f;
    public PlayerAvatar Avatar => _avatar;

    private PlayerMotionSettings Settings => PlayerControlConfig.OrDefault(_config).motion;
    private bool Grounded => _avatar != null && _avatar.Grounded;

    private void Start()
    {
        _avatar = GetComponent<PlayerAvatar>();
        if (terrain == null) terrain = Terrain.activeTerrain;
        Camera cam = PS_TiltFive.Core.CameraHelper.Main;
        UnderwaterCameraEffect water = cam != null ? cam.GetComponent<UnderwaterCameraEffect>() : null;
        if (water != null && water.Config != null) _surfaceHeight = water.Config.surfaceHeight;
        if (_angle == 0f) _angle = transform.eulerAngles.y * Mathf.Deg2Rad;
    }

    private void Update()
    {
        PlayerMotionSettings settings = Settings;
        float dt = Time.deltaTime;

        if (_input != null)
            PlayerMotionMath.ApplyLook(ref _angle, ref _lookPitch, _input.GetLookDelta(), settings.maxPitch);
        TurnTowardsDialogPartner(settings);

        Vector2 move = _input != null ? _input.GetMovementAxis() : Vector2.zero;
        float vertical = _input != null ? _input.GetVerticalSwimAxis() : 0f;
        Vector3 target = PlayerMotionMath.DesiredVelocity(move, vertical, _angle, _lookPitch, Grounded, settings);
        _velocity = PlayerMotionMath.SmoothVelocity(_velocity, target, ref _velocityChange, settings, dt);

        Vector3 position = Sweep(transform.position, _velocity * dt, settings);
        UpdateBodyTilt(position, settings, dt);
        position.y = GroundedHeight(position, settings);
        transform.SetPositionAndRotation(position, BodyRotation());
    }

    // _angle is the single source of the heading, so the dialog turn goes through it instead of setting the rotation.
    // The look pitch settles to a calm angle meanwhile, so the camera comes back level after the dialog.
    private void TurnTowardsDialogPartner(PlayerMotionSettings settings)
    {
        if (_dialogs == null || !_dialogs.IsActive) return;
        float t = 1f - Mathf.Exp(-_dialogTurnSharpness * Time.unscaledDeltaTime);
        _lookPitch = Mathf.Lerp(_lookPitch, settings.dialogPitch, t);

        Transform partner = _dialogs.Participant?.Anchor;
        if (partner == null) return;
        Vector3 toPartner = partner.position - transform.position;
        toPartner.y = 0f;
        if (toPartner.sqrMagnitude < 1e-4f) return;

        float target = Mathf.Atan2(toPartner.x, toPartner.z);
        _angle = Mathf.LerpAngle(_angle * Mathf.Rad2Deg, target * Mathf.Rad2Deg, t) * Mathf.Deg2Rad;
    }

    private void UpdateBodyTilt(Vector3 position, PlayerMotionSettings settings, float dt)
    {
        Vector2 target = Grounded
            ? PlayerMotionMath.SlopeTilt(position, _angle, ModelBounds, GroundHeight, settings.maxSlopeTilt)
            : new Vector2(PlayerMotionMath.SwimBodyPitch(_lookPitch, settings), 0f);
        _bodyPitch = PlayerMotionMath.Approach(_bodyPitch, target.x, settings.tiltSharpness, dt);
        _bodyRoll = PlayerMotionMath.Approach(_bodyRoll, target.y, settings.tiltSharpness, dt);
    }

    private Quaternion BodyRotation() => Quaternion.Euler(_bodyPitch, _angle * Mathf.Rad2Deg, _bodyRoll);

    // The ground rule: never below the lowest pivot that keeps the model's underside clear, never above the ceiling.
    private float GroundedHeight(Vector3 position, PlayerMotionSettings settings)
    {
        Bounds bounds = ModelBounds;
        float yaw = _angle * Mathf.Rad2Deg;
        float min = PlayerMotionMath.MinPivotHeight(position, bounds, _bodyPitch, yaw, _bodyRoll, GroundHeight,
            settings.groundClearance, settings.groundSamplesPerAxis);
        if (float.IsNegativeInfinity(min)) return position.y;
        float top = PlayerMotionMath.TopOffset(bounds, _bodyPitch, yaw, _bodyRoll);
        float max = PlayerMotionMath.MaxPivotHeight(top, GroundHeight(position.x, position.z), _surfaceHeight, settings);
        return PlayerMotionMath.ClampPivotHeight(position.y, min, max, Grounded);
    }

    // Slides along visible obstacles; a sweep that starts inside a collider ignores it, so the player never sticks.
    private Vector3 Sweep(Vector3 position, Vector3 delta, PlayerMotionSettings settings)
    {
        Bounds bounds = ModelBounds;
        float radius = Mathf.Max(settings.minCollisionRadius,
            Mathf.Min(bounds.extents.x, bounds.extents.z) * settings.collisionRadiusFactor);
        Vector3 centreOffset = transform.rotation * bounds.center;

        for (int i = 0; i < SweepIterations; i++)
        {
            float distance = delta.magnitude;
            if (distance < 1e-5f) break;
            Vector3 direction = delta / distance;
            if (!CameraObstacles.SphereCast(position + centreOffset, radius, direction, distance + settings.collisionSkin,
                    settings.obstacleMask, _hits, transform, true, out RaycastHit hit))
            {
                position += delta;
                break;
            }
            float travel = Mathf.Max(0f, hit.distance - settings.collisionSkin);
            position += direction * travel;
            delta = Vector3.ProjectOnPlane(delta - direction * travel, hit.normal);
            _velocity = Vector3.ProjectOnPlane(_velocity, hit.normal);
        }
        return position;
    }

    private float GroundHeight(float x, float z)
    {
        if (terrain == null) return float.NegativeInfinity;
        Vector3 origin = terrain.GetPosition();
        return terrain.SampleHeight(new Vector3(x, 0f, z)) + origin.y;
    }

    public void Capture(SaveGameData data)
    {
        data.player.hasPose = true;
        data.player.position = transform.position;
        data.player.heading = _angle;
    }

    // A new slot keeps the scene's start position. Old saves stored the pivot on the ground; the ground rule lifts
    // it on the first frame (no migration needed), and the restore runs before every Start, so nothing shows it.
    public void Restore(SaveGameData data)
    {
        if (!data.player.hasPose) return;
        _angle = data.player.heading;
        _lookPitch = 0f;
        _bodyPitch = 0f;
        _bodyRoll = 0f;
        _velocity = Vector3.zero;
        _velocityChange = Vector3.zero;
        transform.SetPositionAndRotation(data.player.position, BodyRotation());
    }
}
