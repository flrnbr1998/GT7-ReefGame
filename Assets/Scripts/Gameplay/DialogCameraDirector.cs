using UnityEngine;
using VContainer;

// Drives the main camera during dialogs. Its world pose is overridden in LateUpdate and handed back with a blend:
// to the follow camera's current pose (PlayerCameraRig, which keeps computing it while overridden), or — without
// a rig — to the camera's original local pose under the player. Shots are computed every frame from the player
// and the NPC (DialogShotMath); changing shots between nodes are hard cuts.
[DefaultExecutionOrder(1000)]
public class DialogCameraDirector : MonoBehaviour
{
    private const int MaxHits = 8;
    private const float PreferredSide = 1f;

    private enum Mode { Idle, BlendIn, Hold, BlendOut }

    [SerializeField] private DialogCameraConfig _config;
    [Tooltip("Empty = CameraHelper.Main.")]
    [SerializeField] private Camera _camera;
    [Tooltip("Empty = the object tagged Player.")]
    [SerializeField] private Transform _player;

    private readonly RaycastHit[] _hits = new RaycastHit[MaxHits];
    private IDialogService _dialogs;
    private UnderwaterCameraEffect _underwater;
    private PlayerCameraRig _rig;
    private Terrain _terrain;

    private Mode _mode;
    private float _blend;
    private CameraPose _blendFrom;
    private CameraPose _lastPose;
    private Vector3 _restLocalPosition;
    private Quaternion _restLocalRotation;
    private float _restFov;

    private IDialogParticipant _npc;
    private DialogCameraShot _shot;
    private bool _hasShot;
    private float _side = PreferredSide;
    private float _playerSize;
    private float _npcSize;
    private Vector3 _playerLookLocal;
    private Collider[] _ignoredColliders = new Collider[0];

    private DialogCameraConfig Config => DialogCameraConfig.OrDefault(_config);

    [Inject]
    public void Construct(IDialogService dialogs)
    {
        _dialogs = dialogs;
        _dialogs.OnDialogStarted += HandleDialogStarted;
        _dialogs.OnNodeEntered += HandleNodeEntered;
        _dialogs.OnDialogEnded += HandleDialogEnded;
    }

    private void OnDestroy()
    {
        if (_dialogs == null) return;
        _dialogs.OnDialogStarted -= HandleDialogStarted;
        _dialogs.OnNodeEntered -= HandleNodeEntered;
        _dialogs.OnDialogEnded -= HandleDialogEnded;
    }

    private void Start()
    {
        if (_camera == null) _camera = PS_TiltFive.Core.CameraHelper.Main;
        if (_player == null)
        {
            GameObject tagged = GameObject.FindWithTag("Player");
            if (tagged != null) _player = tagged.transform;
        }
        if (_camera != null)
        {
            _underwater = _camera.GetComponent<UnderwaterCameraEffect>();
            _rig = _camera.GetComponent<PlayerCameraRig>();
        }
        _terrain = Terrain.activeTerrain;
    }

    // ── Dialog events ─────────────────────────────────────────────────────────

    private void HandleDialogStarted(IDialogParticipant npc)
    {
        if (_camera == null || _player == null || npc == null || npc.Anchor == null) return;

        // A dialog that starts while the previous one is still blending out keeps the original rest pose.
        if (_mode == Mode.Idle)
        {
            Transform cam = _camera.transform;
            _restLocalPosition = cam.localPosition;
            _restLocalRotation = cam.localRotation;
            _restFov = _camera.fieldOfView;
        }

        if (_rig != null) _rig.SetOverridden(true);
        _npc = npc;
        _hasShot = false;
        _side = PreferredSide;
        MeasureSubjects();
        _blendFrom = CurrentCameraPose();
        // A dialog can end before the first LateUpdate; the blend-out then starts from here, not from the origin.
        _lastPose = _blendFrom;
        _blend = 0f;
        _mode = Mode.BlendIn;
    }

    private void HandleNodeEntered(DialogNode node, System.Collections.Generic.IReadOnlyList<DialogOption> options)
    {
        if (_mode == Mode.Idle || _mode == Mode.BlendOut || node == null) return;
        if (_hasShot && node.cameraShot == _shot) return;

        _shot = node.cameraShot;
        _hasShot = true;
        _side = ChooseSide(_shot);
    }

    private void HandleDialogEnded()
    {
        if (_mode == Mode.Idle) return;
        _blendFrom = _lastPose;
        _blend = 0f;
        _mode = Mode.BlendOut;
        _npc = null;
    }

    // ── Per frame ─────────────────────────────────────────────────────────────

    private void LateUpdate()
    {
        if (_mode == Mode.Idle || _camera == null) return;
        if (_player == null || (_mode != Mode.BlendOut && (_npc == null || _npc.Anchor == null)))
        {
            Restore();
            return;
        }

        DialogCameraConfig config = Config;
        float dt = Time.unscaledDeltaTime;
        CameraPose pose;
        float vignette;

        if (_mode == Mode.BlendOut)
        {
            _blend = Mathf.Clamp01(_blend + dt / config.blendOutSeconds);
            float t = Ease(_blend);
            pose = CameraPose.Lerp(_blendFrom, RestPose(), t);
            vignette = 1f - t;
            if (_blend >= 1f)
            {
                Restore();
                return;
            }
        }
        else
        {
            CameraPose shot = AddHandheld(ResolveShot(_shot, _side), config);
            if (_mode == Mode.BlendIn)
            {
                _blend = Mathf.Clamp01(_blend + dt / config.blendInSeconds);
                float t = Ease(_blend);
                pose = CameraPose.Lerp(_blendFrom, shot, t);
                vignette = t;
                if (_blend >= 1f) _mode = Mode.Hold;
            }
            else
            {
                pose = shot;
                vignette = 1f;
            }
        }

        Apply(pose);
        if (_underwater != null) _underwater.SetVignetteOverride(config.dialogVignetteIntensity, vignette);
    }

    private void Restore()
    {
        Transform cam = _camera.transform;
        if (_rig == null)
        {
            cam.localPosition = _restLocalPosition;
            cam.localRotation = _restLocalRotation;
        }
        _camera.fieldOfView = _restFov;
        if (_rig != null) _rig.SetOverridden(false);
        if (_underwater != null) _underwater.SetVignetteOverride(0f, 0f);
        _mode = Mode.Idle;
        _npc = null;
    }

    private void Apply(CameraPose pose)
    {
        _camera.transform.SetPositionAndRotation(pose.position, pose.rotation);
        _camera.fieldOfView = pose.fieldOfView;
        _lastPose = pose;
    }

    private CameraPose CurrentCameraPose()
    {
        Transform cam = _camera.transform;
        return new CameraPose(cam.position, cam.rotation, _camera.fieldOfView);
    }

    // The rest pose is re-evaluated every frame because the player keeps turning towards the NPC.
    private CameraPose RestPose()
    {
        if (_rig != null && _rig.HasPose) return new CameraPose(_rig.Pose.position, _rig.Pose.rotation, _restFov);
        Transform parent = _camera.transform.parent;
        if (parent == null) return new CameraPose(_restLocalPosition, _restLocalRotation, _restFov);
        return new CameraPose(parent.TransformPoint(_restLocalPosition), parent.rotation * _restLocalRotation, _restFov);
    }

    private static float Ease(float t) => t * t * (3f - 2f * t);

    // ── Shots ─────────────────────────────────────────────────────────────────

    private void MeasureSubjects()
    {
        DialogCameraConfig config = Config;
        _playerSize = config.minSubjectSize;
        _playerLookLocal = Vector3.zero;
        if (DialogShotMath.TryGetVisualBounds(_player, out Bounds playerBounds))
        {
            _playerSize = playerBounds.extents.magnitude;
            _playerLookLocal = _player.InverseTransformPoint(playerBounds.center);
        }

        _npcSize = config.minSubjectSize;
        if (DialogShotMath.TryGetVisualBounds(_npc.Anchor, out Bounds npcBounds))
            _npcSize = npcBounds.extents.magnitude;

        Collider[] playerColliders = _player.GetComponentsInChildren<Collider>(true);
        Collider[] npcColliders = _npc.Anchor.GetComponentsInChildren<Collider>(true);
        _ignoredColliders = new Collider[playerColliders.Length + npcColliders.Length];
        playerColliders.CopyTo(_ignoredColliders, 0);
        npcColliders.CopyTo(_ignoredColliders, playerColliders.Length);
    }

    private DialogShotSubject PlayerSubject() =>
        new DialogShotSubject(_player.position, _player.TransformPoint(_playerLookLocal), _playerSize);

    private DialogShotSubject NpcSubject()
    {
        Transform look = _npc.LookTarget != null ? _npc.LookTarget : _npc.Anchor;
        return new DialogShotSubject(_npc.Anchor.position, look.position, _npcSize);
    }

    private CameraPose ComputeShot(DialogCameraShot shot, float side) =>
        DialogShotMath.Compute(shot, PlayerSubject(), NpcSubject(), side, _camera.aspect, Config);

    // The point the shot is about; the line from it to the camera must stay clear.
    private Vector3 FocusOf(DialogCameraShot shot) => shot switch
    {
        DialogCameraShot.PlayerCloseUp => PlayerSubject().lookTarget,
        DialogCameraShot.Wide => (PlayerSubject().lookTarget + NpcSubject().lookTarget) * 0.5f,
        _ => NpcSubject().lookTarget,
    };

    // Stays on the current side while it is clear (no jumping across the line between cuts), else mirrors.
    private float ChooseSide(DialogCameraShot shot)
    {
        Vector3 focus = FocusOf(shot);
        if (!IsBlocked(focus, ComputeShot(shot, _side).position, out _)) return _side;
        if (!IsBlocked(focus, ComputeShot(shot, -_side).position, out _)) return -_side;
        return _side;
    }

    private CameraPose ResolveShot(DialogCameraShot shot, float side)
    {
        CameraPose pose = ComputeShot(shot, side);
        Vector3 focus = FocusOf(shot);

        if (IsBlocked(focus, pose.position, out float clearDistance))
        {
            Vector3 direction = (pose.position - focus).normalized;
            pose.position = focus + direction * Mathf.Max(Config.minCameraDistance, clearDistance);
        }
        pose.position = KeepAboveTerrain(pose.position);
        if (_underwater != null) pose.position = UnderwaterSurfaceMath.KeepBelowSurface(pose.position, _underwater.SurfaceHeight);
        return pose;
    }

    private bool IsBlocked(Vector3 focus, Vector3 cameraPosition, out float clearDistance)
    {
        DialogCameraConfig config = Config;
        Vector3 toCamera = cameraPosition - focus;
        float distance = toCamera.magnitude;
        clearDistance = distance;
        if (distance < 1e-4f) return false;

        int count = Physics.SphereCastNonAlloc(focus, config.collisionRadius, toCamera / distance, _hits,
            distance, config.obstacleMask, QueryTriggerInteraction.Ignore);

        bool blocked = false;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = _hits[i];
            // distance 0 = the focus already sits inside the collider, which says nothing about the view.
            if (hit.distance <= 0f || IsIgnored(hit.collider) || !CameraObstacles.BlocksView(hit.collider)) continue;
            if (hit.distance < clearDistance)
            {
                clearDistance = hit.distance;
                blocked = true;
            }
        }
        return blocked;
    }

    private bool IsIgnored(Collider hitCollider)
    {
        for (int i = 0; i < _ignoredColliders.Length; i++)
            if (_ignoredColliders[i] == hitCollider) return true;
        return false;
    }

    private Vector3 KeepAboveTerrain(Vector3 position)
    {
        if (_terrain == null) return position;
        float ground = _terrain.SampleHeight(position) + _terrain.GetPosition().y + Config.terrainClearance;
        if (position.y < ground) position.y = ground;
        return position;
    }

    private static CameraPose AddHandheld(CameraPose pose, DialogCameraConfig config)
    {
        float time = Time.unscaledTime * config.handheldFrequency;
        Vector3 offset = new Vector3(
            Mathf.PerlinNoise(time, 0.3f) - 0.5f,
            Mathf.PerlinNoise(1.7f, time) - 0.5f,
            Mathf.PerlinNoise(time, 3.1f) - 0.5f) * (2f * config.handheldPosition);
        Vector3 euler = new Vector3(
            Mathf.PerlinNoise(time, 5.3f) - 0.5f,
            Mathf.PerlinNoise(7.9f, time) - 0.5f,
            (Mathf.PerlinNoise(time, 9.1f) - 0.5f) * 0.5f) * (2f * config.handheldRotation);

        pose.position += pose.rotation * offset;
        pose.rotation *= Quaternion.Euler(euler);
        return pose;
    }
}
