using System.Collections.Generic;
using UnityEngine;

// Scene state the residents read each frame, gathered once by the director.
public struct HabitatResidentEnvironment
{
    public Terrain Terrain;
    // NaN = no water surface known.
    public float SurfaceHeight;
    public bool HasPlayer;
    public Vector3 Player;
    public bool HasCamera;
    public Vector3 Camera;
    // 0 = murky, 1 = clear.
    public float Clarity;
    public float Time;
}

// The residents of one habitat: spawned from the species catalog, moved per HabitatMovementStyle (rules in
// HabitatResidentMath, boids through SteeringMath/SpatialHashGrid), swimming in, living, swimming out. Pure look:
// no colliders, layer Ignore Raycast, no quest or animal components.
public sealed class HabitatResidentGroup
{
    private enum GroupPhase { Arriving, Living, Leaving }

    private sealed class Resident
    {
        public Transform Transform;
        public Transform Body;
        public Quaternion BodyRotation;
        public Vector3 BaseScale;
        public Animation Animation;
        public AnimationState Swim;
        public Renderer[] Renderers;
        public bool Alternate;
        public bool Arrived;
        public bool Excursion;
        public bool Dash;
        public Vector3 Target;
        public Vector3 Forward;
        public float RetargetAt;
        public int Retargets;
        public float Phase;
        public float Bank;
    }

    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private const float MaxDeltaTime = 0.1f;
    private const float MaxPitch = 35f;
    private const float MaxBank = 25f;

    private readonly HabitatSpeciesCatalog.Entry _entry;
    private readonly int _seed;
    private readonly List<Resident> _residents = new List<Resident>();
    private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
    private Vector3[] _positions;
    private Vector3[] _velocities;
    private Vector3[] _next;
    private int[] _neighbours;
    private SpatialHashGrid _grid;
    private Vector3 _anchor;
    private GroupPhase _phase;
    private float _fade;
    private float _leaveTime;
    private bool _simulated = true;
    private float _nextLodCheck;
    private float _glideAngle;
    private float _currentSeed;
    // Drift style: the shared slow current, added on top of the residents' own swimming.
    private Vector3 _current;

    public Habitat Habitat { get; }
    public bool IsFinished { get; private set; }
    public bool IsLeaving => _phase == GroupPhase.Leaving;
    public int Count => _residents.Count;
    public bool IsSimulated => _simulated;

    public HabitatResidentGroup(Habitat habitat, HabitatSpeciesCatalog.Entry entry, Vector3 anchor, bool restored,
                                Transform parent, HabitatResidentEnvironment environment)
    {
        Habitat = habitat;
        _entry = entry;
        _anchor = anchor;
        _seed = HabitatResidentMath.Seed(habitat.Species, habitat.AnchorPosition);
        _currentSeed = HabitatResidentMath.Random01(_seed, 0, 9) * 100f;
        _glideAngle = HabitatResidentMath.Random01(_seed, 0, 10) * Mathf.PI * 2f;

        int count = HabitatResidentMath.GroupSize(_seed, entry.groupSizeMin, entry.groupSizeMax, habitat.Residents);
        _positions = new Vector3[count];
        _velocities = new Vector3[count];
        _next = new Vector3[count];
        _neighbours = new int[Mathf.Max(1, count)];
        _grid = new SpatialHashGrid(count, NeighbourRadius, 64);

        bool inPlace = HabitatResidentMath.AppearsInPlace(restored, environment.HasPlayer, habitat.Center,
            environment.Player);
        _phase = inPlace ? GroupPhase.Living : GroupPhase.Arriving;
        _fade = inPlace && restored ? 1f : 0f;

        for (int i = 0; i < count; i++)
        {
            Vector3 position = inPlace ? HomeStart(i, environment) : MoveInStart(i, count, environment);
            Resident resident = Spawn(i, position, parent);
            if (resident == null) continue;
            resident.Arrived = inPlace;
            resident.Target = inPlace ? position : HomeStart(i, environment);
            _positions[_residents.Count] = position;
            Vector3 heading = HabitatResidentMath.RotateYaw(Vector3.forward,
                HabitatResidentMath.Random01(_seed, i, 6) * 360f);
            _velocities[_residents.Count] = heading * (_entry.swimSpeed * 0.5f);
            resident.Forward = heading;
            resident.Transform.rotation = Quaternion.LookRotation(heading, Vector3.up);
            _residents.Add(resident);
        }

        UpdateLod(environment, force: true);
        _nextLodCheck = environment.Time + TickStagger.FirstDelay(_seed, HabitatResidentMath.LodCheckInterval);
        ApplyPoses(environment, 0f);
    }

    private float HomeRadius => Mathf.Max(0.5f, _entry.homeRadius);
    private float NeighbourRadius => Mathf.Max(1f, HomeRadius * 0.5f);
    private Vector3 HomeCenter => _entry.movementStyle == HabitatMovementStyle.Family ? _anchor : Habitat.Center;

    // The anchor was moved or the garden changed: the residents swim after it (new targets at once).
    public void Follow(Vector3 anchor, HabitatResidentEnvironment environment)
    {
        _anchor = anchor;
        if (_phase == GroupPhase.Leaving) return;
        for (int i = 0; i < _residents.Count; i++)
        {
            Resident resident = _residents[i];
            resident.RetargetAt = 0f;
            if (!resident.Arrived) resident.Target = HomeStart(i, environment);
        }
    }

    public void Leave(HabitatResidentEnvironment environment)
    {
        if (_phase == GroupPhase.Leaving) return;
        _phase = GroupPhase.Leaving;
        _leaveTime = 0f;
        Vector3 center = HomeCenter;
        for (int i = 0; i < _residents.Count; i++)
            _residents[i].Target = HabitatResidentMath.MoveOutTarget(_positions[i], center, HabitatResidentMath.MoveOutDistance);
        if (!_simulated) Destroy();
    }

    public void Destroy()
    {
        foreach (Resident resident in _residents)
            if (resident.Transform != null) Object.Destroy(resident.Transform.gameObject);
        _residents.Clear();
        IsFinished = true;
    }

    public void Tick(HabitatResidentEnvironment environment, float deltaTime)
    {
        if (IsFinished) return;
        UpdateLod(environment, force: false);
        if (IsFinished || !_simulated) return;
        float dt = Mathf.Min(deltaTime, MaxDeltaTime);
        if (dt <= 0f) return;

        if (_phase == GroupPhase.Leaving)
        {
            _leaveTime += dt;
            _fade = 1f - _leaveTime / HabitatResidentMath.LeaveSeconds;
            if (_fade <= 0f)
            {
                Destroy();
                return;
            }
        }
        else _fade = Mathf.Min(1f, _fade + dt / HabitatResidentMath.FadeInSeconds);

        switch (_entry.movementStyle)
        {
            case HabitatMovementStyle.School: SimulateSchool(environment, dt); break;
            case HabitatMovementStyle.Family: SimulateFamily(environment, dt); break;
            case HabitatMovementStyle.Drift: SimulateDrift(environment, dt); break;
            case HabitatMovementStyle.Glide: SimulateGlide(environment, dt); break;
            case HabitatMovementStyle.Patrol: SimulatePatrol(environment, dt); break;
        }
        Integrate(environment, dt);
        ApplyPoses(environment, dt);
    }

    private void UpdateLod(HabitatResidentEnvironment environment, bool force)
    {
        if (!force && environment.Time < _nextLodCheck) return;
        _nextLodCheck = environment.Time + HabitatResidentMath.LodCheckInterval;
        bool simulated = !environment.HasCamera ||
                         HabitatResidentMath.IsSimulated(Vector3.Distance(environment.Camera, Habitat.Center), _simulated);
        if (!force && simulated == _simulated) return;
        _simulated = simulated;

        if (!simulated)
        {
            if (_phase == GroupPhase.Leaving)
            {
                Destroy();
                return;
            }
            // Out of sight while swimming in: they are simply home by the time the player comes back.
            if (_phase == GroupPhase.Arriving)
            {
                _phase = GroupPhase.Living;
                for (int i = 0; i < _residents.Count; i++)
                {
                    _positions[i] = HomeStart(i, environment);
                    _residents[i].Arrived = true;
                }
                _fade = 1f;
                ApplyPoses(environment, 0f);
            }
        }

        foreach (Resident resident in _residents)
        {
            foreach (Renderer renderer in resident.Renderers)
                if (renderer != null) renderer.enabled = simulated;
            if (resident.Animation != null) resident.Animation.enabled = simulated;
        }
    }

    // --- Movement styles: each fills _next with the new velocity -------------------------------------------------

    private void SimulateSchool(HabitatResidentEnvironment environment, float dt)
    {
        int count = _residents.Count;
        _grid.CellSize = NeighbourRadius;
        _grid.Build(_positions, count);
        Vector3 center = Habitat.Center;
        float swim = _entry.swimSpeed;
        float separation = Mathf.Max(0.4f, _entry.targetLength * 2.5f);
        float margin = HomeRadius * 0.3f;

        for (int i = 0; i < count; i++)
        {
            Resident resident = _residents[i];
            Vector3 position = _positions[i];
            Vector3 velocity = _velocities[i];
            if (!resident.Arrived || _phase == GroupPhase.Leaving)
            {
                _next[i] = TravelVelocity(resident, position, velocity, environment, dt);
                continue;
            }

            if (environment.Time >= resident.RetargetAt) Retarget(resident, i, center, HomeRadius * 0.7f, environment, 6f, 12f);
            Band(position, environment, out float low, out float high);
            Vector3 sphereCenter = new Vector3(center.x, (low + high) * 0.5f, center.z);

            int neighbours = _grid.Query(position, NeighbourRadius, _neighbours);
            Vector3 acceleration =
                SteeringMath.Separation(i, _positions, _neighbours, neighbours, separation) * 1.5f
              + SteeringMath.Alignment(i, _velocities, _neighbours, neighbours) * 1f
              + SteeringMath.Cohesion(i, _positions, _neighbours, neighbours) * 0.6f
              + SteeringMath.SphereBounds(position, sphereCenter, HomeRadius, margin) * 3f
              + Direction(resident.Target - position) * 0.5f
              + BandPush(position.y, low, high) * 2f;

            Vector3 flee = environment.HasPlayer
                ? SteeringMath.Flee(position, environment.Player, HabitatResidentMath.FleeRadius)
                : Vector3.zero;
            float fear = Mathf.Clamp01(flee.magnitude);
            acceleration += flee * 6f;
            acceleration = Vector3.ClampMagnitude(acceleration, swim * 4f * (1f + fear));

            velocity += acceleration * dt;
            velocity = SteeringMath.ClampSpeed(velocity, swim * 0.5f, swim * (1f + fear * 0.8f));
            _next[i] = SteeringMath.ClampPitch(velocity, MaxPitch) * velocity.magnitude;
        }
    }

    private void SimulateFamily(HabitatResidentEnvironment environment, float dt)
    {
        float swim = _entry.swimSpeed;
        int parents = Mathf.Min(2, _residents.Count);
        for (int i = 0; i < _residents.Count; i++)
        {
            Resident resident = _residents[i];
            Vector3 position = _positions[i];
            if (!resident.Arrived || _phase == GroupPhase.Leaving)
            {
                _next[i] = TravelVelocity(resident, position, _velocities[i], environment, dt);
                continue;
            }

            if (i < parents)
            {
                bool reached = (resident.Target - position).sqrMagnitude < 0.09f;
                if (reached || environment.Time >= resident.RetargetAt) RetargetParent(resident, i, environment);
                float speed = swim * (resident.Dash ? 1.8f : resident.Excursion ? 1.1f : 0.7f);
                _next[i] = HabitatResidentMath.Seek(_velocities[i], position, resident.Target, speed, 0.6f, 4f, dt);
            }
            else
            {
                // The young follow one of the parents with a small offset of their own.
                int parent = i % parents;
                Vector3 offset = new Vector3(
                    HabitatResidentMath.Random01(_seed, i, 20) - 0.5f,
                    (HabitatResidentMath.Random01(_seed, i, 21) - 0.5f) * 0.5f,
                    HabitatResidentMath.Random01(_seed, i, 22) - 0.5f) * 0.8f;
                resident.Target = _positions[parent] + offset;
                _next[i] = HabitatResidentMath.Seek(_velocities[i], position, resident.Target, swim * 1.3f, 0.5f, 5f, dt);
            }
        }
    }

    private void SimulateDrift(HabitatResidentEnvironment environment, float dt)
    {
        float swim = _entry.swimSpeed;
        _current = SteeringMath.PerlinWander(environment.Time * 0.05f, _currentSeed) * 0.15f;
        _current.y = 0f;
        for (int i = 0; i < _residents.Count; i++)
        {
            Resident resident = _residents[i];
            Vector3 position = _positions[i];
            float period = Mathf.Lerp(2.5f, 4f, HabitatResidentMath.Random01(_seed, i, 30));
            resident.Phase += dt / period;
            if (!resident.Arrived || _phase == GroupPhase.Leaving)
            {
                _next[i] = TravelVelocity(resident, position, _velocities[i], environment, dt);
                continue;
            }
            if (environment.Time >= resident.RetargetAt)
                Retarget(resident, i, Habitat.Center, HomeRadius * 0.8f, environment, 6f, 10f);
            // The mantle contracts in a short stroke (thrust), then the squid coasts.
            float thrust = Mathf.Max(0f, SteeringMath.JellyPulse(resident.Phase, 0.3f, 1f, 0f));
            _next[i] = HabitatResidentMath.Seek(_velocities[i], position, resident.Target,
                swim * (0.25f + 0.75f * thrust), 1f, 1.5f, dt);
        }
    }

    private void SimulateGlide(HabitatResidentEnvironment environment, float dt)
    {
        float swim = _entry.swimSpeed;
        _glideAngle += HabitatResidentMath.GlideAngularSpeed(swim, HomeRadius) * dt;
        int count = _residents.Count;
        for (int i = 0; i < count; i++)
        {
            Resident resident = _residents[i];
            Vector3 position = _positions[i];
            if (!resident.Arrived || _phase == GroupPhase.Leaving)
            {
                _next[i] = TravelVelocity(resident, position, _velocities[i], environment, dt);
                continue;
            }
            float angle = _glideAngle + i * Mathf.PI * 2f / count + 0.5f;
            Vector3 target = HabitatResidentMath.GlidePoint(Habitat.Center, HomeRadius, angle);
            Band(target, environment, out float low, out float high);
            target.y = HabitatResidentMath.BandHeight(low, high, 0.5f + 0.5f * Mathf.Sin(environment.Time * 0.25f + i * 1.7f));
            resident.Target = target;
            _next[i] = HabitatResidentMath.Seek(_velocities[i], position, target, swim, 0f, 0.8f, dt);
        }
    }

    private void SimulatePatrol(HabitatResidentEnvironment environment, float dt)
    {
        float swim = _entry.swimSpeed;
        int count = _residents.Count;
        for (int i = 0; i < count; i++)
        {
            Resident resident = _residents[i];
            Vector3 position = _positions[i];
            if (!resident.Arrived || _phase == GroupPhase.Leaving)
            {
                _next[i] = TravelVelocity(resident, position, _velocities[i], environment, dt);
                continue;
            }
            float angle = HabitatResidentMath.PatrolAngle(environment.Time, swim, HomeRadius, i, count) + 0.35f;
            Vector3 target = HabitatResidentMath.PatrolPoint(Habitat.Center, HomeRadius, angle);
            Band(target, environment, out float low, out float high);
            target.y = HabitatResidentMath.BandHeight(low, high, 0.5f + 0.3f * Mathf.Sin(environment.Time * 0.15f + i * 2.3f));
            resident.Target = target;
            _next[i] = HabitatResidentMath.Seek(_velocities[i], position, target, swim, 0f, 1f, dt);
        }
    }

    // Swimming in (towards a home point) or out (Resident.Target set by Leave).
    private Vector3 TravelVelocity(Resident resident, Vector3 position, Vector3 velocity,
                                   HabitatResidentEnvironment environment, float dt)
    {
        Vector3 next = HabitatResidentMath.Seek(velocity, position, resident.Target, _entry.swimSpeed * 1.4f,
            _phase == GroupPhase.Leaving ? 0f : 1.5f, 2f, dt);
        return SteeringMath.ClampPitch(next, MaxPitch) * next.magnitude;
    }

    // --- Shared -------------------------------------------------------------------------------------------------

    private void Integrate(HabitatResidentEnvironment environment, float dt)
    {
        Vector3 home = HomeCenter;
        bool allArrived = true;
        for (int i = 0; i < _residents.Count; i++)
        {
            Resident resident = _residents[i];
            Vector3 velocity = _next[i];
            Vector3 position = _positions[i] + velocity * dt;
            if (resident.Arrived && _phase != GroupPhase.Leaving) position += _current * dt;

            if (_phase != GroupPhase.Leaving)
            {
                if (!resident.Arrived && HabitatResidentMath.HorizontalDistance(position, home) <= HomeRadius * 0.8f)
                {
                    resident.Arrived = true;
                    resident.RetargetAt = 0f;
                }
                if (resident.Arrived) position = HabitatResidentMath.ClampToHome(position, home, HomeRadius);
                else allArrived = false;
            }

            Band(position, environment, out float low, out float high);
            position.y = Mathf.Clamp(position.y, low, high);
            _velocities[i] = velocity;
            _positions[i] = position;
        }
        if (_phase == GroupPhase.Arriving && allArrived) _phase = GroupPhase.Living;
    }

    private void ApplyPoses(HabitatResidentEnvironment environment, float dt)
    {
        float turn = dt > 0f ? 1f - Mathf.Exp(-(_entry.targetLength > 2f ? 1.5f : 4f) * dt) : 1f;
        float scale = HabitatResidentMath.FadeScale(_fade);
        bool glow = _entry.glowIntensity > 0f;
        for (int i = 0; i < _residents.Count; i++)
        {
            Resident resident = _residents[i];
            if (resident.Transform == null) continue;
            Vector3 velocity = _velocities[i];
            float speed = velocity.magnitude;

            Quaternion rotation = resident.Transform.rotation;
            if (speed > 0.02f)
            {
                Vector3 direction = SteeringMath.ClampPitch(velocity, MaxPitch);
                float yawRate = SteeringMath.YawRate(resident.Forward, direction, dt);
                resident.Forward = direction;
                float bank = _entry.movementStyle == HabitatMovementStyle.Glide
                    ? HabitatResidentMath.GlideBank(yawRate, MaxBank)
                    : HabitatResidentMath.GlideBank(yawRate, MaxBank * 0.3f, 0.2f);
                resident.Bank = dt > 0f ? Mathf.Lerp(resident.Bank, bank, 1f - Mathf.Exp(-2f * dt)) : bank;
                Quaternion look = Quaternion.LookRotation(direction, Vector3.up) * Quaternion.Euler(0f, 0f, resident.Bank);
                rotation = Quaternion.Slerp(rotation, look, turn);
            }
            resident.Transform.SetPositionAndRotation(_positions[i], rotation);

            Vector3 size = resident.BaseScale * scale;
            if (_entry.movementStyle == HabitatMovementStyle.Drift)
            {
                float thrust = Mathf.Max(0f, SteeringMath.JellyPulse(resident.Phase, 0.3f, 1f, 0f));
                size = Vector3.Scale(size, new Vector3(1f - 0.06f * thrust, 1f - 0.06f * thrust, 1f + 0.04f * thrust));
            }
            resident.Transform.localScale = size;

            if (resident.Swim != null) resident.Swim.speed = HabitatResidentMath.AnimationSpeed(speed, _entry.swimSpeed);
            else if (resident.Body != null)
                resident.Body.localRotation = resident.BodyRotation *
                    Quaternion.Euler(0f, HabitatResidentMath.WagYaw(environment.Time, resident.Phase, speed, _entry.swimSpeed), 0f);

            if (glow)
            {
                float intensity = HabitatResidentMath.GlowIntensity(environment.Time, resident.Phase, _entry.glowIntensity,
                    environment.Clarity) * (resident.Alternate ? 1f : 0.5f);
                _block.SetColor(EmissionColorId, Color.white * intensity);
                foreach (Renderer renderer in resident.Renderers)
                    if (renderer != null) renderer.SetPropertyBlock(_block);
            }
        }
    }

    private void Retarget(Resident resident, int index, Vector3 center, float radius,
                          HabitatResidentEnvironment environment, float minSeconds, float maxSeconds)
    {
        int n = ++resident.Retargets;
        Vector3 target = HabitatResidentMath.PointInHome(center, radius,
            HabitatResidentMath.Random01(_seed, index * 97 + n, 40), HabitatResidentMath.Random01(_seed, index * 97 + n, 41));
        Band(target, environment, out float low, out float high);
        target.y = HabitatResidentMath.BandHeight(low, high, HabitatResidentMath.Random01(_seed, index * 97 + n, 42));
        resident.Target = target;
        resident.RetargetAt = environment.Time +
                              Mathf.Lerp(minSeconds, maxSeconds, HabitatResidentMath.Random01(_seed, index * 97 + n, 43));
    }

    // Short excursions, then darting straight back to the host decor.
    private void RetargetParent(Resident resident, int index, HabitatResidentEnvironment environment)
    {
        int n = ++resident.Retargets;
        bool excursion = !resident.Excursion && HabitatResidentMath.Random01(_seed, index * 97 + n, 50) < 0.25f;
        resident.Dash = resident.Excursion;
        resident.Excursion = excursion;
        Vector3 target = HabitatResidentMath.FamilyTarget(_anchor, HomeRadius, excursion,
            HabitatResidentMath.Random01(_seed, index * 97 + n, 51), HabitatResidentMath.Random01(_seed, index * 97 + n, 52));
        Band(target, environment, out float low, out float high);
        // Close to the host decor they keep low, out on an excursion they use the whole band.
        float t = HabitatResidentMath.Random01(_seed, index * 97 + n, 53) * (excursion ? 1f : 0.4f);
        target.y = HabitatResidentMath.BandHeight(low, high, t);
        resident.Target = target;
        resident.RetargetAt = environment.Time + (excursion ? 2.5f : Mathf.Lerp(3f, 6f, HabitatResidentMath.Random01(_seed, n, 54)));
    }

    private Vector3 HomeStart(int index, HabitatResidentEnvironment environment)
    {
        float radius = _entry.movementStyle == HabitatMovementStyle.Family
            ? HomeRadius * HabitatResidentMath.FamilyHomeShare
            : HomeRadius * 0.6f;
        Vector3 point = HabitatResidentMath.PointInHome(HomeCenter, radius,
            HabitatResidentMath.Random01(_seed, index, 4), HabitatResidentMath.Random01(_seed, index, 5));
        Band(point, environment, out float low, out float high);
        point.y = HabitatResidentMath.BandHeight(low, high, HabitatResidentMath.Random01(_seed, index, 7));
        return point;
    }

    private Vector3 MoveInStart(int index, int count, HabitatResidentEnvironment environment)
    {
        Vector3 point = HabitatResidentMath.MoveInStart(HomeCenter, HomeRadius, environment.Player, index, count,
            HabitatResidentMath.Random01(_seed, index, 8));
        Band(point, environment, out float low, out float high);
        point.y = HabitatResidentMath.BandHeight(low, high, 0.5f);
        return point;
    }

    private void Band(Vector3 position, HabitatResidentEnvironment environment, out float low, out float high)
    {
        float ground = environment.Terrain != null
            ? environment.Terrain.SampleHeight(position) + environment.Terrain.GetPosition().y
            : Habitat.Center.y;
        HabitatResidentMath.HeightBand(ground, environment.SurfaceHeight, _entry.minHeightAboveGround,
            _entry.maxHeightAboveGround, HabitatResidentMath.SurfaceMargin, out low, out high);
    }

    private static Vector3 BandPush(float y, float low, float high)
    {
        if (y < low) return Vector3.up * (low - y);
        if (y > high) return Vector3.down * (y - high);
        return Vector3.zero;
    }

    private static Vector3 Direction(Vector3 vector)
    {
        float length = vector.magnitude;
        return length > 1e-4f ? vector / length : Vector3.zero;
    }

    private Resident Spawn(int index, Vector3 position, Transform parent)
    {
        bool alternate = _entry.alternatePrefab != null &&
                         HabitatResidentMath.UseAlternate(_seed, index, _entry.alternatePrefabChance);
        GameObject prefab = alternate ? _entry.alternatePrefab : _entry.prefab;
        if (prefab == null) return null;

        GameObject instance = Object.Instantiate(prefab, position, Quaternion.identity, parent);
        instance.name = $"{Habitat.Species} {index + 1}";
        Isolate(instance);

        var resident = new Resident
        {
            Transform = instance.transform,
            Body = instance.transform.Find("Body"),
            BaseScale = prefab.transform.localScale * HabitatResidentMath.SizeFactor(_seed, index, _entry.sizeVariance),
            Renderers = instance.GetComponentsInChildren<Renderer>(true),
            Alternate = alternate,
            Phase = HabitatResidentMath.Random01(_seed, index, 11),
        };
        if (resident.Body != null) resident.BodyRotation = resident.Body.localRotation;

        resident.Animation = instance.GetComponentInChildren<Animation>(true);
        if (resident.Animation != null && !string.IsNullOrEmpty(_entry.swimClip))
        {
            resident.Swim = resident.Animation[_entry.swimClip];
            if (resident.Swim != null)
            {
                resident.Animation.Play(_entry.swimClip);
                resident.Swim.normalizedTime = resident.Phase;
            }
        }
        return resident;
    }

    // Residents must never block the player, the camera, picking up, planting or the decor edit ray, and must not
    // look like obstacles to the scene's flocks (their raycasts skip Ignore Raycast).
    private static void Isolate(GameObject instance)
    {
        int layer = LayerMask.NameToLayer("Ignore Raycast");
        foreach (Transform child in instance.GetComponentsInChildren<Transform>(true))
            if (layer >= 0) child.gameObject.layer = layer;
        foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true)) Object.Destroy(collider);
        foreach (Rigidbody body in instance.GetComponentsInChildren<Rigidbody>(true)) Object.Destroy(body);
        // The skinned bounds of the imported swim clips are tight; a swimming pose would pop out of view at the edges.
        foreach (SkinnedMeshRenderer skinned in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            Bounds bounds = skinned.localBounds;
            skinned.localBounds = new Bounds(bounds.center, bounds.size * 1.6f);
        }
    }
}
