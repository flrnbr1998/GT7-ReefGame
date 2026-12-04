using UnityEngine;

public class CrabMovement : AnimalMovementBase
{
    [Header("Crab")]
    [SerializeField] private Vector2 _walkSeconds = new Vector2(1.5f, 4f);
    [SerializeField] private Vector2 _pauseSeconds = new Vector2(1f, 3f);
    [SerializeField] private Transform _player;
    [Tooltip("Stops and faces the player inside this radius; widened to the QuestNpcHandler range if one is attached.")]
    [SerializeField] private float _attentionRadius = 5f;
    [SerializeField] private float _normalAlignSpeed = 6f;

    private float _phaseEndsAt;
    private bool _paused;
    private bool _facingPlayer;
    private float _sideSign = 1f;
    private Vector3 _groundNormal = Vector3.up;
    private QuestNpcHandler _npc;

    protected override bool IsGrounded => true;

    protected override void Start()
    {
        base.Start();
        if (_player == null)
        {
            GameObject tagged = GameObject.FindWithTag("Player");
            if (tagged != null) _player = tagged.transform;
        }

        _npc = GetComponent<QuestNpcHandler>();
        if (_npc != null)
        {
            Vector3 scale = transform.lossyScale;
            float worldRadius = _npc.InteractRadius * Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z));
            _attentionRadius = Mathf.Max(_attentionRadius, worldRadius + 1f);
        }
        StartWalking();
    }

    protected override bool TryHold(Vector3 position, out Vector3 faceDirection)
    {
        faceDirection = Vector3.zero;
        _facingPlayer = false;
        if (_player != null)
        {
            Vector3 toPlayer = _player.position - position;
            toPlayer.y = 0f;
            // During a dialog the crab holds still regardless of distance, so the camera shots stay framed.
            bool talking = _npc != null && _npc.IsTalking;
            if (talking || toPlayer.sqrMagnitude < _attentionRadius * _attentionRadius)
            {
                faceDirection = toPlayer;
                _facingPlayer = true;
                return true;
            }
        }

        if (Time.time >= _phaseEndsAt)
        {
            if (_paused) StartWalking();
            else StartPause();
        }
        return _paused;
    }

    protected override void OnWanderTargetReached()
    {
        PickWanderTarget();
        StartPause();
    }

    // Crabs walk sideways: the body's right (or left) axis points along the movement, the eyes stay to the side.
    protected override Quaternion ComposeRotation(Vector3 look, float roll, float time)
    {
        Quaternion heading = Quaternion.LookRotation(look, Vector3.up);
        // While approaching a player with an offer the crab walks sideways too; facing happens on arrival.
        bool facing = IsAttending || (!IsApproaching && _facingPlayer);
        if (!facing)
            heading *= Quaternion.Euler(0f, -90f * _sideSign, 0f);

        Vector3 normal = GroundTerrain != null ? SampleNormal(transform.position) : Vector3.up;
        _groundNormal = Vector3.Slerp(_groundNormal, normal, 1f - Mathf.Exp(-_normalAlignSpeed * Time.deltaTime));
        return Quaternion.FromToRotation(Vector3.up, _groundNormal) * heading;
    }

    private void StartWalking()
    {
        _paused = false;
        _phaseEndsAt = Time.time + Random.Range(_walkSeconds.x, _walkSeconds.y);
        _sideSign = Random.value < 0.5f ? -1f : 1f;
    }

    private void StartPause()
    {
        if (_paused) return;
        _paused = true;
        _phaseEndsAt = Time.time + Random.Range(_pauseSeconds.x, _pauseSeconds.y);
    }

    private Vector3 SampleNormal(Vector3 position)
    {
        Terrain terrain = GroundTerrain;
        TerrainData data = terrain.terrainData;
        Vector3 local = position - terrain.GetPosition();
        return data.GetInterpolatedNormal(local.x / data.size.x, local.z / data.size.z);
    }
}
