using System;
using UnityEngine;

public struct ObstacleHit
{
    public float Distance;
    public Vector3 Normal;
    public bool Overlapping;
    public Vector3 ExitDirection;
}

public delegate bool ObstacleProbe(Vector3 position, Vector3 direction, float distance, out ObstacleHit hit);

public struct AnimalSteeringSettings
{
    public float MovementRadius;
    public float BoundarySoftZone;
    public Vector2 RetargetSeconds;
    public float ArriveDistance;
    public float MoveSpeed;
    public float SmoothTime;
    public float DetectionDistance;
    public float ObstacleCheckInterval;
}

// Pure wander/avoid/escape steering behind AnimalMovementBase; physics only arrives through the probe,
// so EditMode tests can simulate minutes of swimming with the scene values.
public sealed class AnimalSteering
{
    private const float BlockedRetargetSeconds = 2f;
    private const float SideMemorySeconds = 1.5f;
    private const float StuckWindowSeconds = 4f;
    private const float StuckProgressRatio = 0.15f;
    private const float EscapeSeconds = 2.5f;
    private const int EscapeProbeCount = 8;
    private const int TargetCandidates = 4;

    private readonly ObstacleProbe _probe;
    private readonly Action _onWanderTargetReached;
    private readonly System.Random _random;

    private Vector3 _target;
    private float _nextRetargetTime;
    private Vector3 _velocity;
    private Vector3 _velocitySmoothing;
    private Vector3 _avoidance;
    private float _nextObstacleCheck;
    private float _blockedSince = -1f;
    private float _avoidSide;
    private float _lastBlockedTime = float.NegativeInfinity;
    private Vector3 _followTangent;
    private Vector3 _followNormal;
    private bool _overlapping;
    private Vector3 _overlapExit;
    private Vector3 _checkpoint;
    private float _checkpointTime;
    private float _plannedPath;
    private Vector3 _escapeDirection;
    private float _escapeUntil = -1f;

    public AnimalSteering(AnimalSteeringSettings settings, ObstacleProbe probe, int seed, Action onWanderTargetReached = null)
    {
        Settings = settings;
        _probe = probe;
        _random = new System.Random(seed);
        _onWanderTargetReached = onWanderTargetReached;
    }

    public AnimalSteeringSettings Settings { get; set; }
    public Vector3 Velocity => _velocity;
    public Vector3 WanderTarget => _target;
    public int EscapeCount { get; private set; }

    // Radius of the steady circle SmoothDamp flies at full speed (v / omega, omega = 2 / smoothTime).
    public float TurnRadius => Settings.MoveSpeed * Settings.SmoothTime * 0.5f;

    private float ArriveRadius => Mathf.Max(Settings.ArriveDistance, TurnRadius);
    private float WanderRadius => Mathf.Max(0f, Settings.MovementRadius - Settings.BoundarySoftZone);

    public void Begin(Vector3 position, Vector3 home, Vector3 facing, float time)
    {
        _velocity = SteeringMath.FlatDirection(facing, Vector3.forward) * Settings.MoveSpeed * 0.5f;
        ResetProgress(position, time);
        PickWanderTarget(position, home, facing, time);
    }

    public Vector3 Step(Vector3 position, Vector3 home, Vector3 facing, bool holding, float speedFactor, float time, float dt)
    {
        Vector3 desired = Vector3.zero;
        if (holding)
        {
            ResetProgress(position, time);
        }
        else
        {
            desired = DesiredDirection(position, home, facing, time) * Settings.MoveSpeed * speedFactor;
            TrackProgress(position, home, desired.magnitude * dt, time);
        }

        _velocity = Vector3.SmoothDamp(_velocity, desired, ref _velocitySmoothing, Settings.SmoothTime, Mathf.Infinity, dt);
        _velocity.y = 0f;
        return _velocity;
    }

    // Stored in world space: a moving home (the player) must not drag the target along, or the animal chases it in circles.
    public void PickWanderTarget(Vector3 position, Vector3 home, Vector3 preferredDirection, float time)
    {
        AnimalSteeringSettings s = Settings;
        float radius = WanderRadius;
        float minDistance = Mathf.Min(2f * ArriveRadius, radius);
        Vector3 preferred = SteeringMath.FlatDirection(preferredDirection, Vector3.zero);

        Vector3 best = home;
        float bestScore = float.NegativeInfinity;
        for (int i = 0; i < TargetCandidates; i++)
        {
            Vector3 candidate = SteeringMath.PointInDisc(home, radius, Next(), Next());
            Vector3 offset = candidate - position;
            offset.y = 0f;
            float distance = offset.magnitude;
            float score = distance >= minDistance
                ? 1f + Vector3.Dot(preferred, offset / Mathf.Max(distance, 1e-4f))
                : distance / Mathf.Max(minDistance, 1e-4f) - 1f;
            if (score > bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        _target = best;
        _nextRetargetTime = time + Mathf.Lerp(s.RetargetSeconds.x, s.RetargetSeconds.y, Next());
    }

    private Vector3 DesiredDirection(Vector3 position, Vector3 home, Vector3 facing, float time)
    {
        AnimalSteeringSettings s = Settings;
        Vector3 heading = SteeringMath.FlatDirection(_velocity, SteeringMath.FlatDirection(facing, Vector3.forward));
        Vector3 avoidance = ObstacleAvoidance(position, home, heading, time);

        // Inside a collider only its geometry says where out is; steering relative to our own velocity spins forever.
        if (_overlapping) return _overlapExit;

        if (_escapeUntil >= 0f)
        {
            if (time < _escapeUntil) return SteeringMath.FlatDirection(_escapeDirection + avoidance, _escapeDirection);
            _escapeUntil = -1f;
            ResetProgress(position, time);
            PickWanderTarget(position, home, _escapeDirection, time);
        }

        Vector3 toTarget = _target - position;
        toTarget.y = 0f;
        Vector3 targetFromHome = _target - home;
        targetFromHome.y = 0f;
        bool targetLeftRange = targetFromHome.magnitude > WanderRadius + ArriveRadius;
        if (toTarget.magnitude < ArriveRadius || time >= _nextRetargetTime || targetLeftRange)
            TargetReached(position, home, heading, time);

        Vector3 direction = SteeringMath.FlatDirection(_target - position, heading);
        float leash = SteeringMath.LeashStrength(position, home, s.MovementRadius, s.BoundarySoftZone);
        if (leash > 0f) direction = SteeringMath.SlerpFlat(direction, SteeringMath.FlatDirection(home - position, direction), leash);

        return SteeringMath.FlatDirection(direction + avoidance, direction);
    }

    private Vector3 ObstacleAvoidance(Vector3 position, Vector3 home, Vector3 heading, float time)
    {
        AnimalSteeringSettings s = Settings;
        if (time < _nextObstacleCheck) return _avoidance;
        _nextObstacleCheck = time + s.ObstacleCheckInterval;

        bool recentlyBlocked = time - _lastBlockedTime <= SideMemorySeconds;
        if (!recentlyBlocked) _avoidSide = 0f;

        if (!_probe(position, heading, s.DetectionDistance, out ObstacleHit hit))
        {
            _overlapping = false;
            if (recentlyBlocked && _avoidSide != 0f)
            {
                // Turning away clears the forward probe; dropping avoidance right then lets the target pull the animal
                // straight back into the wall, so it keeps following the wall for a moment.
                _avoidance = _followTangent * 2f + _followNormal * 0.5f;
            }
            else
            {
                _avoidance = Vector3.zero;
                _blockedSince = -1f;
                return _avoidance;
            }
        }
        else if (hit.Overlapping)
        {
            Vector3 fallback = _overlapping ? _overlapExit : -heading;
            _overlapExit = SteeringMath.FlatDirection(hit.ExitDirection, fallback);
            _overlapping = true;
            _lastBlockedTime = time;
            _avoidance = _overlapExit;
            return _avoidance;
        }
        else
        {
            _overlapping = false;
            _lastBlockedTime = time;
            _followNormal = SteeringMath.FlatDirection(hit.Normal, -heading);
            Vector3 side = Vector3.Cross(Vector3.up, _followNormal);
            // Keep the chosen side while the obstacle stays in view, otherwise two walls flip it every check and the animal pendulums.
            if (_avoidSide == 0f) _avoidSide = ChooseSide(side, position, heading);
            _followTangent = side * _avoidSide;

            float urgency = 1f - Mathf.Clamp01(hit.Distance / Mathf.Max(s.DetectionDistance, 0.01f));
            _avoidance = (_followTangent + _followNormal * urgency) * (1f + 2f * urgency);
        }

        if (_blockedSince < 0f) _blockedSince = time;
        else if (time - _blockedSince > BlockedRetargetSeconds)
        {
            PickWanderTarget(position, home, _followTangent + _followNormal, time);
            _blockedSince = time;
        }
        return _avoidance;
    }

    private float ChooseSide(Vector3 side, Vector3 position, Vector3 heading)
    {
        float towardsTarget = Vector3.Dot(side, SteeringMath.FlatDirection(_target - position, Vector3.zero));
        if (Mathf.Abs(towardsTarget) > 0.1f) return Mathf.Sign(towardsTarget);
        float alongHeading = Vector3.Dot(side, heading);
        return alongHeading < 0f ? -1f : 1f;
    }

    // Progress, not contact: orbits, pendulums and corner traps all show up as distance travelled without getting anywhere.
    private void TrackProgress(Vector3 position, Vector3 home, float plannedStep, float time)
    {
        if (_overlapping || _escapeUntil >= 0f)
        {
            ResetProgress(position, time);
            return;
        }

        _plannedPath += plannedStep;
        if (time - _checkpointTime < StuckWindowSeconds) return;

        Vector3 net = position - _checkpoint;
        net.y = 0f;
        bool intendedToMove = _plannedPath >= 0.5f * Settings.MoveSpeed * StuckWindowSeconds;
        if (intendedToMove && net.magnitude < StuckProgressRatio * _plannedPath) StartEscape(position, home, time);
        ResetProgress(position, time);
    }

    private void StartEscape(Vector3 position, Vector3 home, float time)
    {
        float range = Settings.DetectionDistance * 2f;
        Vector3 toHome = SteeringMath.FlatDirection(home - position, Vector3.zero);
        Vector3 heading = SteeringMath.FlatDirection(_velocity, Vector3.forward);

        Vector3 best = -heading;
        float bestScore = float.NegativeInfinity;
        for (int i = 0; i < EscapeProbeCount; i++)
        {
            Vector3 direction = SteeringMath.RotateYaw(heading, i * 360f / EscapeProbeCount);
            float free = _probe(position, direction, range, out ObstacleHit hit) ? (hit.Overlapping ? 0f : hit.Distance) : range;
            float score = free + 0.25f * Settings.DetectionDistance * Vector3.Dot(direction, toHome);
            if (score > bestScore)
            {
                bestScore = score;
                best = direction;
            }
        }

        _escapeDirection = best;
        _escapeUntil = time + EscapeSeconds;
        _avoidSide = 0f;
        EscapeCount++;
    }

    private void ResetProgress(Vector3 position, float time)
    {
        _checkpoint = position;
        _checkpointTime = time;
        _plannedPath = 0f;
    }

    private void TargetReached(Vector3 position, Vector3 home, Vector3 heading, float time)
    {
        if (_onWanderTargetReached != null) _onWanderTargetReached();
        else PickWanderTarget(position, home, heading, time);
    }

    private float Next() => (float)_random.NextDouble();
}
