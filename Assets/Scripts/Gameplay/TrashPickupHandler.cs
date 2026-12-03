using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public class TrashPickupHandler : MonoBehaviour
{
    // (trashId, where it lay when picked up) — the position decides the reef zone for zone quests.
    public static event System.Action<string, Vector3> OnTrashCollected;

    // Trash lying in the reef — the map reads this; collected trash leaves as soon as it starts flying.
    // Trash only ever leaves the reef by being collected; OnDisable covers scene unload.
    private static readonly List<TrashPickupHandler> _active = new List<TrashPickupHandler>();
    public static IReadOnlyList<TrashPickupHandler> Active => _active;
    // Fires whenever Active gains or loses an entry, so listeners can recount instead of polling every frame.
    public static event System.Action OnActiveChanged;

    [SerializeField] private float speed = 20f;
    [SerializeField] private string _trashId;

    [Inject] private IFeedbackService _feedback;
    [Inject] private TrashLocatorConfig _locatorConfig;

    private bool _flying;
    private Vector3 _pickupPosition;
    private Rigidbody _rb;
    private Camera _cam;
    private float _nextGroundCheck;
    private TrashLocatorEffect _locator;

    public string TrashId => _trashId;

    private void OnEnable()
    {
        if (_flying) return;
        _active.Add(this);
        OnActiveChanged?.Invoke();
    }

    private void OnDisable()
    {
        if (_active.Remove(this)) OnActiveChanged?.Invoke();
    }

    private void Start()
    {
        _rb  = GetComponent<Rigidbody>();
        _cam = FindCamera();
        // Small, thin trash (and barrel handles) sank with Discrete detection and could tunnel through the terrain.
        foreach (Rigidbody body in GetComponentsInChildren<Rigidbody>())
            if (!body.isKinematic && body.collisionDetectionMode == CollisionDetectionMode.Discrete)
                body.collisionDetectionMode = CollisionDetectionMode.Continuous;
        _nextGroundCheck = Time.time + TickStagger.FirstDelay(GetInstanceID(), TrashGroundRule.CheckInterval);
        if (!_flying) _locator = TrashLocatorEffect.Attach(transform, _locatorConfig);
    }

    private void Update()
    {
        if (_flying || Time.time < _nextGroundCheck) return;
        _nextGroundCheck = Time.time + TrashGroundRule.CheckInterval;
        KeepAboveGround();
    }

    // Safety net if it still fell through: put it back on the floor, never remove it.
    private void KeepAboveGround()
    {
        Terrain terrain = Terrain.activeTerrain;
        if (terrain == null || terrain.terrainData == null) return;
        Vector3 position = transform.position;
        Vector3 origin = terrain.GetPosition();
        float ground = terrain.SampleHeight(position) + origin.y;
        if (!TrashGroundRule.IsBelowGround(position.y, ground)) return;

        // Also covers trash that rolled off the terrain edge (SampleHeight clamps to the edge there).
        Vector3 size = terrain.terrainData.size;
        Vector2 xz = TrashGroundRule.InsideArea(new Vector2(position.x, position.z),
                                                new Rect(origin.x, origin.z, size.x, size.z));
        position.x = xz.x;
        position.z = xz.y;
        ground = terrain.SampleHeight(position) + origin.y;
        position.y = TrashGroundRule.Corrected(position.y, ground);
        if (_rb != null && !_rb.isKinematic)
        {
            _rb.velocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
            _rb.position = position;
        }
        transform.position = position;
    }

    public void StartPickup()
    {
        if (_flying) return;
        _flying = true;
        _pickupPosition = transform.position;
        if (_active.Remove(this)) OnActiveChanged?.Invoke();
        if (_locator != null) _locator.Release();
        _locator = null;
        _feedback?.PlayPickupFeedback(transform.position);
        if (_rb != null)
        {
            // Kinematic bodies only support speculative continuous detection; Discrete avoids the warning.
            _rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
            _rb.isKinematic = true;
        }
        StartCoroutine(FlyToCamera());
    }

    private IEnumerator FlyToCamera()
    {
        while (_flying)
        {
            if (_cam == null) _cam = FindCamera();
            if (_cam == null) { yield return null; continue; }

            Vector3 direction = (_cam.transform.position - transform.position).normalized;
            transform.position  += direction * speed * Time.deltaTime;
            transform.localScale = Vector3.Lerp(transform.localScale, Vector3.zero, Time.deltaTime);

            Vector3 vp       = _cam.WorldToViewportPoint(transform.position);
            bool    offScreen = vp.z <= 0 || vp.x < 0 || vp.x > 1 || vp.y < 0 || vp.y > 1;

            if (offScreen || transform.localScale.magnitude < 0.01f)
            {
                OnTrashCollected?.Invoke(_trashId, _pickupPosition);
                Destroy(gameObject);
                yield break;
            }

            yield return null;
        }
    }

    private static Camera FindCamera() => PS_TiltFive.Core.CameraHelper.Main;
}
