using UnityEngine;
using UnityEngine.Serialization;

// Shared wander/steering for single animals: never stops at obstacles, steers around them; species override the hooks.
public abstract class AnimalMovementBase : MonoBehaviour
{
    // Default, TransparentFX and everything above UI; Ignore Raycast (2), Water (4) and UI (5) are not obstacles.
    private const int DefaultObstacleMask = ~((1 << 2) | (1 << 4) | (1 << 5));
    private const int MaxObstacleHits = 8;

    [Header("Home")]
    [Tooltip("Optional moving anchor; without it the spawn position is home.")]
    [FormerlySerializedAs("target")] [SerializeField] private Transform _target;
    [FormerlySerializedAs("movementRadius")] [SerializeField] private float _movementRadius = 30f;
    [SerializeField] private float _boundarySoftZone = 8f;
    [SerializeField] private Vector2 _wanderRetargetSeconds = new Vector2(6f, 14f);
    [SerializeField] private float _arriveDistance = 2f;

    [Header("Motion")]
    [FormerlySerializedAs("moveSpeed")] [SerializeField] private float _moveSpeed = 1f;
    [FormerlySerializedAs("rotationSpeed")] [SerializeField] private float _rotationSpeed = 1.5f;
    [SerializeField] private float _steeringSmoothTime = 0.8f;
    [SerializeField] private float _maxPitch = 20f;
    [SerializeField] private float _maxRoll = 30f;

    [Header("Terrain")]
    [FormerlySerializedAs("terrain")] [SerializeField] private Terrain _terrain;
    [FormerlySerializedAs("heightAboveTerrain")] [SerializeField] private float _heightAboveTerrain = 5f;
    [SerializeField] private float _heightSmoothTime = 1f;
    [SerializeField] private float _terrainLookAhead = 6f;

    [Header("Obstacles")]
    [FormerlySerializedAs("detectionDistance")] [SerializeField] private float _detectionDistance = 5f;
    [SerializeField] private float _avoidanceRadius = 0.75f;
    [SerializeField] private LayerMask _obstacleMask = DefaultObstacleMask;
    [SerializeField] private float _obstacleCheckInterval = 0.1f;

    private readonly RaycastHit[] _hits = new RaycastHit[MaxObstacleHits];
    private Collider[] _ownColliders;
    private AnimalSteering _steering;
    private Vector3 _spawnPosition;
    private Vector3 _velocity;
    private float _heightVelocity;
    private Vector3 _facing;
    private Transform _approachTarget;
    private AnimalApproach _approach;
    private Transform _attendTarget;

    // Approach / attention are driven from outside (AnimalQuestGiver) and override the species' own hold logic.
    public bool IsApproaching => _approachTarget != null;
    public bool HasArrived => _approachTarget != null && _steering != null && _steering.ApproachArrived;

    protected float MoveSpeed => _moveSpeed;
    protected float Seed { get; private set; }
    protected Vector3 Velocity => _velocity;
    protected Terrain GroundTerrain => _terrain;
    protected Vector3 Home => _target != null ? _target.position : _spawnPosition;

    protected virtual bool IsGrounded => false;
    // Holding still and facing someone: during a dialog, or arrived after an approach (not while circling).
    protected bool IsAttending { get; private set; }

    // Swim to target and wait holdDistance (flat metres) away; avoidance and stuck escapes keep working.
    public void Approach(Transform target, float holdDistance, float speedFactor, bool circle)
    {
        if (target == null)
        {
            StopApproach();
            return;
        }
        _approachTarget = target;
        _approach = new AnimalApproach { HoldDistance = holdDistance, SpeedFactor = speedFactor, Circle = circle };
    }

    public void StopApproach()
    {
        _approachTarget = null;
        _steering?.ClearApproach();
    }

    // Hold still and face target (null = release), e.g. while talking.
    public void Attend(Transform target) => _attendTarget = target;

    protected virtual void Awake()
    {
        _ownColliders = GetComponentsInChildren<Collider>(true);
    }

    protected virtual void Start()
    {
        if (_terrain == null) _terrain = Terrain.activeTerrain;
        _spawnPosition = transform.position;
        _facing = Flatten(transform.forward, Vector3.forward);
        Seed = Random.value * 100f;
        _steering = new AnimalSteering(SteeringSettings(), ProbeObstacle, Random.Range(0, int.MaxValue), OnWanderTargetReached);
        _steering.Begin(transform.position, Home, _facing, Time.time);
        _velocity = _steering.Velocity;
    }

    protected virtual void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Vector3 position = transform.position;
        bool holding;
        Vector3 holdFacing = Vector3.zero;
        if (_attendTarget != null)
        {
            holding = true;
            holdFacing = Flatten(_attendTarget.position - position, _facing);
        }
        else if (_approachTarget != null)
        {
            holding = false;
            _approach.Target = _approachTarget.position;
            _steering.SetApproach(_approach);
        }
        else holding = TryHold(position, out holdFacing);

        _steering.Settings = SteeringSettings();
        _velocity = _steering.Step(position, Home, _facing, holding, SpeedFactor(Time.time), Time.time, dt);
        if (_attendTarget == null && HasArrived && !_approach.Circle)
            holdFacing = Flatten(_approachTarget.position - position, _facing);
        IsAttending = _attendTarget != null || (HasArrived && !_approach.Circle);

        Vector3 next = position + _velocity * dt;
        float targetHeight = TargetHeight(next, position.y);
        float heightSmooth = IsGrounded ? Mathf.Min(_heightSmoothTime, 0.15f) : _heightSmoothTime;
        next.y = Mathf.SmoothDamp(position.y, targetHeight, ref _heightVelocity, heightSmooth, Mathf.Infinity, dt);
        transform.position = next;

        UpdateRotation(next - position, holding || IsAttending ? holdFacing : Vector3.zero, dt);
    }

    protected virtual bool TryHold(Vector3 position, out Vector3 faceDirection)
    {
        faceDirection = Vector3.zero;
        return false;
    }

    protected virtual float SpeedFactor(float time) => 1f;

    protected virtual float HeightOffset(float time) => 0f;

    protected virtual float RollDegrees(float yawRate, float time) => 0f;

    protected virtual Quaternion ComposeRotation(Vector3 look, float roll, float time) =>
        Quaternion.LookRotation(look, Vector3.up) * Quaternion.AngleAxis(roll, Vector3.forward);

    protected virtual void OnWanderTargetReached() => PickWanderTarget();

    protected void PickWanderTarget() => _steering.PickWanderTarget(transform.position, Home, _facing, Time.time);

    protected float SampleTerrainHeight(Vector3 position, float fallback)
    {
        if (_terrain == null) return fallback;
        return _terrain.SampleHeight(position) + _terrain.GetPosition().y;
    }

    private AnimalSteeringSettings SteeringSettings() => new AnimalSteeringSettings
    {
        MovementRadius = _movementRadius,
        BoundarySoftZone = _boundarySoftZone,
        RetargetSeconds = _wanderRetargetSeconds,
        ArriveDistance = _arriveDistance,
        MoveSpeed = _moveSpeed,
        SmoothTime = _steeringSmoothTime,
        DetectionDistance = _detectionDistance,
        ObstacleCheckInterval = _obstacleCheckInterval,
    };

    private bool ProbeObstacle(Vector3 position, Vector3 direction, float distance, out ObstacleHit hit)
    {
        hit = default;
        Vector3 origin = IsGrounded ? position + Vector3.up * (_avoidanceRadius + 0.1f) : position;
        int count = Physics.SphereCastNonAlloc(origin, _avoidanceRadius, direction, _hits,
            distance, _obstacleMask, QueryTriggerInteraction.Ignore);

        int nearest = -1;
        for (int i = 0; i < count; i++)
        {
            Collider hitCollider = _hits[i].collider;
            if (IsTerrain(hitCollider) || IsOwn(hitCollider)) continue;
            if (nearest < 0 || _hits[i].distance < _hits[nearest].distance) nearest = i;
        }
        if (nearest < 0) return false;

        RaycastHit raw = _hits[nearest];
        hit.Distance = raw.distance;
        hit.Normal = raw.normal;
        // Colliders the sphere already overlaps come back with distance 0 and a normal against the sweep, which says nothing about the way out.
        hit.Overlapping = raw.distance <= 0f;
        if (hit.Overlapping)
        {
            Bounds bounds = raw.collider.bounds;
            hit.ExitDirection = SteeringMath.BoxExitDirection(origin, bounds.center, bounds.extents);
        }
        return true;
    }

    private float TargetHeight(Vector3 next, float currentHeight)
    {
        if (_terrain == null) return currentHeight;
        float ground = SampleTerrainHeight(next, currentHeight);
        if (IsGrounded) return ground + _heightAboveTerrain;

        Vector3 ahead = next + Flatten(_velocity, _facing) * _terrainLookAhead;
        float groundAhead = SampleTerrainHeight(ahead, ground);
        return Mathf.Max(ground, groundAhead) + _heightAboveTerrain + HeightOffset(Time.time);
    }

    private void UpdateRotation(Vector3 movement, Vector3 holdFacing, float dt)
    {
        Vector3 facing = holdFacing.sqrMagnitude > 1e-6f ? holdFacing
            : movement.sqrMagnitude > 1e-8f ? movement
            : _facing;
        if (IsGrounded || holdFacing.sqrMagnitude > 1e-6f) facing.y = 0f;

        Vector3 look = SteeringMath.ClampPitch(facing, IsGrounded ? 0f : _maxPitch);
        float yawRate = SteeringMath.YawRate(_facing, look, dt);
        _facing = Flatten(look, _facing);

        float roll = Mathf.Clamp(RollDegrees(yawRate, Time.time), -_maxRoll, _maxRoll);
        Quaternion target = ComposeRotation(look, roll, Time.time);
        transform.rotation = Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-_rotationSpeed * dt));
    }

    // The reef terrain carries a MeshCollider next to its TerrainCollider; height tracking handles both.
    private bool IsTerrain(Collider hitCollider) =>
        hitCollider is TerrainCollider || (_terrain != null && hitCollider.transform == _terrain.transform);

    private bool IsOwn(Collider hitCollider)
    {
        for (int i = 0; i < _ownColliders.Length; i++)
            if (_ownColliders[i] == hitCollider) return true;
        return false;
    }

    protected static Vector3 Flatten(Vector3 vector, Vector3 fallback) => SteeringMath.FlatDirection(vector, fallback);

    protected virtual void OnDrawGizmosSelected()
    {
        Vector3 home = Application.isPlaying ? Home : (_target != null ? _target.position : transform.position);
        Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.6f);
        DrawCircle(home, _movementRadius);
        Gizmos.color = new Color(1f, 0.5f, 0.1f, 0.8f);
        Gizmos.DrawLine(transform.position, transform.position + transform.forward * _detectionDistance);
    }

    private static void DrawCircle(Vector3 center, float radius)
    {
        const int segments = 48;
        Vector3 previous = center + new Vector3(radius, 0f, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            Vector3 point = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            Gizmos.DrawLine(previous, point);
            previous = point;
        }
    }
}
