using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

// A piece of trash lying in the reef. It leaves the reef in one of two ways (TrashRemoval): collected by the
// player (flies to the camera, counts for stock, statistic and quests) or decomposed by a grown coral (dissolves
// in place, counts for nothing but the trash score).
public class TrashPickupHandler : MonoBehaviour, IPickupTarget
{
    // (trashId, where it lay when picked up) — the position decides the reef zone for zone quests.
    public static event System.Action<string, Vector3> OnTrashCollected;

    // Trash lying in the reef — the map, the wellness score and the corals read this; trash leaves as soon as it
    // starts flying (collected) or dissolving (decomposed); OnDisable covers scene unload.
    private static readonly List<TrashPickupHandler> _active = new List<TrashPickupHandler>();
    public static IReadOnlyList<TrashPickupHandler> Active => _active;
    // Fires whenever Active gains or loses an entry, so listeners can recount instead of polling every frame.
    public static event System.Action OnActiveChanged;

    [SerializeField] private float speed = 20f;
    [SerializeField] private string _trashId;

    [Inject] private IFeedbackService _feedback;
    [Inject] private TrashLocatorConfig _locatorConfig;

    private bool _flying;
    private bool _decomposing;
    private Action<bool> _onDecomposeFinished;
    private Vector3 _pickupPosition;
    private Rigidbody _rb;
    private Camera _cam;
    private float _nextGroundCheck;
    private TrashLocatorEffect _locator;

    public string TrashId => _trashId;
    public bool IsDecomposing => _decomposing;
    public bool CanBePickedUp => !_flying && !_decomposing;

    public void PickUp() => StartPickup();

    private void OnEnable()
    {
        if (_flying || _decomposing) return;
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

    private void OnDestroy()
    {
        // Destroyed before it finished dissolving (scene unload): the coral gets no progress for it.
        Action<bool> finished = _onDecomposeFinished;
        _onDecomposeFinished = null;
        finished?.Invoke(false);
    }

    private void Update()
    {
        if (_flying || _decomposing || Time.time < _nextGroundCheck) return;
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
        if (_flying || _decomposing) return;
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
                Leave(TrashRemoval.Collected, _pickupPosition);
                yield break;
            }

            yield return null;
        }
    }

    // A grown coral eats this piece: it shrinks and sinks in place over `seconds`, then disappears without counting
    // for the player. finished(true) once it is gone, finished(false) if it was destroyed another way first.
    public bool StartDecompose(float seconds, Color tint, Action<bool> finished)
    {
        if (_flying || _decomposing) return false;
        _decomposing = true;
        _onDecomposeFinished = finished;
        if (_active.Remove(this)) OnActiveChanged?.Invoke();
        if (_locator != null) _locator.Release();
        _locator = null;
        if (_rb != null)
        {
            _rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
            _rb.isKinematic = true;
        }
        StartCoroutine(Dissolve(Mathf.Max(0.1f, seconds), tint));
        return true;
    }

    private IEnumerator Dissolve(float seconds, Color tint)
    {
        Bounds bounds = VisibleBounds();
        float size = Mathf.Max(0.2f, Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z)));
        DecomposeEffect.Play(bounds.center, size, seconds, tint);

        Vector3 startScale = transform.localScale;
        Vector3 startPosition = transform.position;
        Vector3 sink = Vector3.down * Mathf.Min(0.5f, size * 0.35f);
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / seconds);
            transform.localScale = Vector3.Lerp(startScale, startScale * 0.05f, k);
            transform.position = startPosition + sink * k;
            yield return null;
        }

        Action<bool> finished = _onDecomposeFinished;
        _onDecomposeFinished = null;
        finished?.Invoke(true);
        Leave(TrashRemoval.Decomposed, startPosition);
    }

    // The one exit of a piece: only collected trash reaches OnTrashCollected (stock, statistic, quests).
    private void Leave(TrashRemoval removal, Vector3 position)
    {
        if (TrashRemovalRules.CountsForPlayer(removal)) OnTrashCollected?.Invoke(_trashId, position);
        Destroy(gameObject);
    }

    private Bounds VisibleBounds()
    {
        bool any = false;
        var bounds = new Bounds(transform.position, Vector3.one * 0.3f);
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
            if (!any) bounds = r.bounds;
            else bounds.Encapsulate(r.bounds);
            any = true;
        }
        return bounds;
    }

    private static Camera FindCamera() => PS_TiltFive.Core.CameraHelper.Main;
}
