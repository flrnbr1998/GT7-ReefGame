using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

// Simulates one school of fish (boids) and one group of drifting jellyfish centrally; members own no movement code.
public class FlockManager : MonoBehaviour
{
    private enum BoundsShape { Box, Sphere }

    // Default, TransparentFX and everything above UI; Ignore Raycast (2), Water (4) and UI (5) are not obstacles.
    private const int DefaultObstacleMask = ~((1 << 2) | (1 << 4) | (1 << 5));
    private const float MaxDeltaTime = 0.1f;

    [Header("Population")]
    [FormerlySerializedAs("fishPrefab")] [SerializeField] private GameObject _fishPrefab;
    [FormerlySerializedAs("jellyfishPrefab")] [SerializeField] private GameObject _jellyfishPrefab;
    [SerializeField] private int _fishCount = 100;
    [SerializeField] private int _jellyfishCount;

    [Header("Bounds (relative to this transform)")]
    [SerializeField] private BoundsShape _boundsShape = BoundsShape.Box;
    [SerializeField] private Vector3 _boundsHalfExtents = new Vector3(35f, 10f, 35f);
    [SerializeField] private float _boundsRadius = 35f;
    [SerializeField] private float _boundsMargin = 6f;
    [SerializeField] private Terrain _terrain;
    [SerializeField] private float _minHeightAboveGround = 3f;

    [Header("Fish Motion")]
    [SerializeField] private float _minSpeed = 1.5f;
    [SerializeField] private float _maxSpeed = 4f;
    [SerializeField] private float _speedVariation = 0.2f;
    [SerializeField] private float _maxAcceleration = 8f;
    [SerializeField] private float _turnSpeed = 5f;
    [SerializeField] private float _maxPitch = 35f;

    [Header("Boid Rules")]
    [SerializeField] private float _neighbourRadius = 4f;
    [SerializeField] private float _separationRadius = 1.2f;
    [SerializeField] private int _maxNeighbours = 12;
    [SerializeField] private float _separationWeight = 1.5f;
    [SerializeField] private float _alignmentWeight = 1f;
    [SerializeField] private float _cohesionWeight = 0.6f;
    [SerializeField] private float _boundsWeight = 3f;
    [SerializeField] private float _goalWeight = 0.4f;
    [SerializeField] private Vector2 _goalRetargetSeconds = new Vector2(8f, 16f);
    [SerializeField] private float _wanderWeight = 0.5f;
    [SerializeField] private float _wanderFrequency = 0.3f;
    [SerializeField] private float _groundWeight = 8f;

    [Header("Obstacles")]
    [SerializeField] private LayerMask _obstacleMask = DefaultObstacleMask;
    [SerializeField] private float _obstacleLookAhead = 3f;
    [SerializeField] private float _obstacleWeight = 6f;
    [Tooltip("Each fish raycasts only every N frames; fish are offset so the casts spread evenly.")]
    [SerializeField] private int _obstacleCheckEveryFrames = 8;

    [Header("Flee")]
    [SerializeField] private Transform _player;
    [SerializeField] private float _playerFleeRadius = 6f;
    [SerializeField] private float _predatorFleeRadius = 12f;
    [SerializeField] private float _fleeWeight = 8f;
    [SerializeField] private float _fleeSpeedBoost = 0.6f;

    [Header("Jellyfish")]
    [SerializeField] private Vector2 _jellyPulsePeriod = new Vector2(3f, 5f);
    [SerializeField] private float _jellyStrokeFraction = 0.3f;
    [SerializeField] private float _jellyRiseSpeed = 1.2f;
    [SerializeField] private float _jellySinkSpeed = 0.25f;
    [SerializeField] private float _currentSpeed = 0.3f;
    [SerializeField] private float _jellyWobble = 0.15f;
    [SerializeField] private float _jellyMaxTilt = 15f;

    private readonly List<Transform> _fish = new List<Transform>();
    private Vector3[] _positions = new Vector3[0];
    private Vector3[] _velocities = new Vector3[0];
    private Vector3[] _nextVelocities = new Vector3[0];
    private Vector3[] _avoidance = new Vector3[0];
    private float[] _seeds = new float[0];
    private float[] _speedFactors = new float[0];
    private int[] _neighbours;
    private SpatialHashGrid _grid;
    private Vector3 _goal;
    private float _nextGoalTime;

    private readonly List<Transform> _jellies = new List<Transform>();
    private Vector3[] _jellyPositions = new Vector3[0];
    private Vector3[] _jellyDrift = new Vector3[0];
    private float[] _jellyPhases = new float[0];
    private float[] _jellyPeriods = new float[0];
    private float[] _jellySeeds = new float[0];
    private float _currentSeed;

    private void Start()
    {
        if (_terrain == null) _terrain = Terrain.activeTerrain;
        if (_player == null)
        {
            GameObject tagged = GameObject.FindWithTag("Player");
            if (tagged != null) _player = tagged.transform;
        }

        _neighbours = new int[Mathf.Max(1, _maxNeighbours)];
        _grid = new SpatialHashGrid(Mathf.Max(1, _fishCount), _neighbourRadius);
        _currentSeed = Random.value * 100f;
        _goal = transform.position;

        SpawnFish();
        SpawnJellyfish();
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, MaxDeltaTime);
        if (dt <= 0f) return;

        for (int i = _fish.Count - 1; i >= 0; i--)
            if (_fish[i] == null) RemoveFishAt(i);
        for (int j = _jellies.Count - 1; j >= 0; j--)
            if (_jellies[j] == null) RemoveJellyAt(j);
        if (_fish.Count > 0) SimulateFish(dt);
        if (_jellies.Count > 0) SimulateJellyfish(dt);
    }

    private void SpawnFish()
    {
        if (_fishPrefab == null || _fishCount <= 0) return;
        EnsureFishCapacity(_fishCount);
        for (int i = 0; i < _fishCount; i++)
        {
            Vector3 position = ClampAboveGround(RandomPointInBounds(0.6f));
            Vector3 direction = Random.onUnitSphere;
            direction.y *= 0.2f;
            Transform fish = Instantiate(_fishPrefab, position, Quaternion.LookRotation(direction), transform).transform;

            int index = _fish.Count;
            _fish.Add(fish);
            _positions[index] = position;
            _velocities[index] = direction.normalized * Random.Range(_minSpeed, _maxSpeed);
            _avoidance[index] = Vector3.zero;
            _seeds[index] = Random.value * 1000f;
            FlockMember member = fish.GetComponent<FlockMember>();
            _speedFactors[index] = Random.Range(0.85f, 1.15f) * (member != null ? member.SpeedMultiplier : 1f);
        }
    }

    private void SpawnJellyfish()
    {
        if (_jellyfishPrefab == null || _jellyfishCount <= 0) return;
        EnsureJellyCapacity(_jellyfishCount);
        for (int i = 0; i < _jellyfishCount; i++)
        {
            Vector3 position = ClampAboveGround(RandomPointInBounds(0.7f));
            Quaternion yaw = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            Transform jelly = Instantiate(_jellyfishPrefab, position, yaw, transform).transform;

            int index = _jellies.Count;
            _jellies.Add(jelly);
            _jellyPositions[index] = position;
            _jellyDrift[index] = Vector3.zero;
            _jellyPhases[index] = Random.value;
            _jellyPeriods[index] = Random.Range(_jellyPulsePeriod.x, _jellyPulsePeriod.y);
            _jellySeeds[index] = Random.value * 1000f;
        }
    }

    private void SimulateFish(float dt)
    {
        int count = _fish.Count;
        float time = Time.time;
        if (time >= _nextGoalTime)
        {
            _goal = RandomPointInBounds(0.5f);
            _nextGoalTime = time + Random.Range(_goalRetargetSeconds.x, _goalRetargetSeconds.y);
        }

        _grid.CellSize = _neighbourRadius;
        _grid.Build(_positions, count);
        Vector3 center = transform.position;
        int spread = Mathf.Max(1, _obstacleCheckEveryFrames);

        for (int i = 0; i < count; i++)
        {
            Vector3 position = _positions[i];
            Vector3 velocity = _velocities[i];
            int neighbourCount = _grid.Query(position, _neighbourRadius, _neighbours);

            Vector3 acceleration =
                SteeringMath.Separation(i, _positions, _neighbours, neighbourCount, _separationRadius) * _separationWeight
              + SteeringMath.Alignment(i, _velocities, _neighbours, neighbourCount) * _alignmentWeight
              + SteeringMath.Cohesion(i, _positions, _neighbours, neighbourCount) * _cohesionWeight
              + BoundsPush(position, center) * _boundsWeight
              + (_goal - position).normalized * _goalWeight
              + SteeringMath.PerlinWander(time * _wanderFrequency, _seeds[i]) * _wanderWeight;

            float ground = GroundHeight(position);
            acceleration += Vector3.up * (SteeringMath.GroundClearance(position.y, ground, _minHeightAboveGround) * _groundWeight);

            if ((Time.frameCount + i) % spread == 0) _avoidance[i] = ObstacleAvoidance(position, velocity);
            acceleration += _avoidance[i] * _obstacleWeight;

            float fear = FleeFrom(position, out Vector3 flee);
            acceleration += flee * _fleeWeight;

            acceleration = Vector3.ClampMagnitude(acceleration, _maxAcceleration * (1f + fear));
            velocity += acceleration * dt;

            float noise = 1f + (Mathf.PerlinNoise(_seeds[i], time * 0.2f) * 2f - 1f) * _speedVariation;
            float factor = _speedFactors[i] * noise;
            velocity = SteeringMath.ClampSpeed(velocity, _minSpeed * factor, _maxSpeed * factor * (1f + fear * _fleeSpeedBoost));
            velocity = SteeringMath.ClampPitch(velocity, _maxPitch) * velocity.magnitude;
            _nextVelocities[i] = velocity;
        }

        float turn = 1f - Mathf.Exp(-_turnSpeed * dt);
        for (int i = 0; i < count; i++)
        {
            Vector3 velocity = _nextVelocities[i];
            _velocities[i] = velocity;
            Vector3 position = _positions[i] + velocity * dt;
            position.y = Mathf.Max(position.y, GroundHeight(position) + 0.5f);
            _positions[i] = position;

            Transform fish = _fish[i];
            Quaternion rotation = Quaternion.Slerp(fish.rotation, Quaternion.LookRotation(velocity, Vector3.up), turn);
            fish.SetPositionAndRotation(position, rotation);
        }
    }

    private void SimulateJellyfish(float dt)
    {
        float time = Time.time;
        Vector3 current = SteeringMath.PerlinWander(time * 0.02f, _currentSeed);
        current.y = 0f;
        current = current.sqrMagnitude > 1e-6f ? current.normalized * _currentSpeed : Vector3.zero;
        Vector3 center = transform.position;
        float follow = 1f - Mathf.Exp(-2f * dt);

        for (int j = 0; j < _jellies.Count; j++)
        {
            Vector3 position = _jellyPositions[j];
            _jellyPhases[j] += dt / Mathf.Max(0.1f, _jellyPeriods[j]);
            float vertical = SteeringMath.JellyPulse(_jellyPhases[j], _jellyStrokeFraction, _jellyRiseSpeed, _jellySinkSpeed);

            Vector3 bounds = BoundsPush(position, center);
            Vector3 wobble = SteeringMath.PerlinWander(time * 0.15f, _jellySeeds[j]) * _jellyWobble;
            Vector3 targetDrift = current + new Vector3(wobble.x + bounds.x, 0f, wobble.z + bounds.z);
            _jellyDrift[j] = Vector3.Lerp(_jellyDrift[j], targetDrift, follow);

            float ground = GroundHeight(position);
            float lift = SteeringMath.GroundClearance(position.y, ground, _minHeightAboveGround);
            vertical = Mathf.Max(vertical, lift * _jellyRiseSpeed) + bounds.y;

            position += (_jellyDrift[j] + Vector3.up * vertical) * dt;
            position.y = Mathf.Max(position.y, ground + 0.5f);
            _jellyPositions[j] = position;

            Transform jelly = _jellies[j];
            float tilt = Mathf.Min(_jellyMaxTilt, _jellyDrift[j].magnitude / Mathf.Max(0.01f, _currentSpeed) * _jellyMaxTilt * 0.5f);
            Vector3 tiltAxis = Vector3.Cross(Vector3.up, _jellyDrift[j]);
            Quaternion lean = tiltAxis.sqrMagnitude > 1e-8f ? Quaternion.AngleAxis(tilt, tiltAxis.normalized) : Quaternion.identity;
            Quaternion yaw = Quaternion.Euler(0f, _jellySeeds[j] + time * 5f, 0f);
            jelly.SetPositionAndRotation(position, Quaternion.Slerp(jelly.rotation, lean * yaw, follow));
        }
    }

    private Vector3 BoundsPush(Vector3 position, Vector3 center) =>
        _boundsShape == BoundsShape.Sphere
            ? SteeringMath.SphereBounds(position, center, _boundsRadius, _boundsMargin)
            : SteeringMath.BoxBounds(position, center, _boundsHalfExtents, _boundsMargin);

    private Vector3 ObstacleAvoidance(Vector3 position, Vector3 velocity)
    {
        float speed = velocity.magnitude;
        if (speed < 1e-4f) return Vector3.zero;
        Vector3 direction = velocity / speed;
        if (!Physics.Raycast(position, direction, out RaycastHit hit, _obstacleLookAhead, _obstacleMask, QueryTriggerInteraction.Ignore))
            return Vector3.zero;
        float urgency = 1f - hit.distance / Mathf.Max(0.01f, _obstacleLookAhead);
        return (hit.normal + Vector3.ProjectOnPlane(direction, hit.normal)) * urgency;
    }

    private float FleeFrom(Vector3 position, out Vector3 flee)
    {
        flee = Vector3.zero;
        if (_player != null) flee += SteeringMath.Flee(position, _player.position, _playerFleeRadius);

        IReadOnlyList<SharkMovement> predators = SharkMovement.Active;
        for (int p = 0; p < predators.Count; p++)
            flee += SteeringMath.Flee(position, predators[p].transform.position, _predatorFleeRadius);

        return Mathf.Clamp01(flee.magnitude);
    }

    private float GroundHeight(Vector3 position) =>
        _terrain != null ? _terrain.SampleHeight(position) + _terrain.GetPosition().y : float.NegativeInfinity;

    private Vector3 ClampAboveGround(Vector3 position)
    {
        float ground = GroundHeight(position);
        if (!float.IsNegativeInfinity(ground)) position.y = Mathf.Max(position.y, ground + _minHeightAboveGround);
        return position;
    }

    private Vector3 RandomPointInBounds(float fraction)
    {
        Vector3 center = transform.position;
        if (_boundsShape == BoundsShape.Sphere)
            return center + Random.insideUnitSphere * (_boundsRadius * fraction);
        Vector3 extents = _boundsHalfExtents * fraction;
        return center + new Vector3(
            Random.Range(-extents.x, extents.x),
            Random.Range(-extents.y, extents.y),
            Random.Range(-extents.z, extents.z));
    }

    private void EnsureFishCapacity(int capacity)
    {
        System.Array.Resize(ref _positions, capacity);
        System.Array.Resize(ref _velocities, capacity);
        System.Array.Resize(ref _nextVelocities, capacity);
        System.Array.Resize(ref _avoidance, capacity);
        System.Array.Resize(ref _seeds, capacity);
        System.Array.Resize(ref _speedFactors, capacity);
    }

    private void EnsureJellyCapacity(int capacity)
    {
        System.Array.Resize(ref _jellyPositions, capacity);
        System.Array.Resize(ref _jellyDrift, capacity);
        System.Array.Resize(ref _jellyPhases, capacity);
        System.Array.Resize(ref _jellyPeriods, capacity);
        System.Array.Resize(ref _jellySeeds, capacity);
    }

    private void RemoveFishAt(int index)
    {
        int last = _fish.Count - 1;
        _fish[index] = _fish[last];
        _positions[index] = _positions[last];
        _velocities[index] = _velocities[last];
        _avoidance[index] = _avoidance[last];
        _seeds[index] = _seeds[last];
        _speedFactors[index] = _speedFactors[last];
        _fish.RemoveAt(last);
    }

    private void RemoveJellyAt(int index)
    {
        int last = _jellies.Count - 1;
        _jellies[index] = _jellies[last];
        _jellyPositions[index] = _jellyPositions[last];
        _jellyDrift[index] = _jellyDrift[last];
        _jellyPhases[index] = _jellyPhases[last];
        _jellyPeriods[index] = _jellyPeriods[last];
        _jellySeeds[index] = _jellySeeds[last];
        _jellies.RemoveAt(last);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.5f);
        if (_boundsShape == BoundsShape.Sphere)
        {
            Gizmos.DrawWireSphere(transform.position, _boundsRadius);
            Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.2f);
            Gizmos.DrawWireSphere(transform.position, Mathf.Max(0f, _boundsRadius - _boundsMargin));
        }
        else
        {
            Gizmos.DrawWireCube(transform.position, _boundsHalfExtents * 2f);
            Gizmos.color = new Color(0.3f, 0.9f, 1f, 0.2f);
            Vector3 inner = Vector3.Max(Vector3.zero, _boundsHalfExtents - Vector3.one * _boundsMargin);
            Gizmos.DrawWireCube(transform.position, inner * 2f);
        }

        if (Application.isPlaying)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(_goal, 0.5f);
        }
    }
}
