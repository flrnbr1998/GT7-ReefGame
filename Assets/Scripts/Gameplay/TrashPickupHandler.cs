using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public class TrashPickupHandler : MonoBehaviour
{
    // (trashId, where it lay when picked up) — the position decides the reef zone for zone quests.
    public static event System.Action<string, Vector3> OnTrashCollected;

    // Trash lying in the reef — the map reads this; collected trash leaves as soon as it starts flying,
    // destroyed trash (pickup end, wellness-0 reset) via OnDisable.
    private static readonly List<TrashPickupHandler> _active = new List<TrashPickupHandler>();
    public static IReadOnlyList<TrashPickupHandler> Active => _active;
    // Fires whenever Active gains or loses an entry, so listeners can recount instead of polling every frame.
    public static event System.Action OnActiveChanged;

    [SerializeField] private float speed = 20f;
    [SerializeField] private string _trashId;

    [Inject] private IFeedbackService _feedback;

    private bool _flying;
    private Vector3 _pickupPosition;
    private Rigidbody _rb;
    private Camera _cam;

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
    }

    public void StartPickup()
    {
        if (_flying) return;
        _flying = true;
        _pickupPosition = transform.position;
        if (_active.Remove(this)) OnActiveChanged?.Invoke();
        _feedback?.PlayPickupFeedback(transform.position);
        if (_rb != null) _rb.isKinematic = true;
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
