using UnityEngine;

// Shows one player animal for character creation: stripped model on a pivot, turnable by drag, zoomable,
// with a gentle idle bob and slow spin while nobody touches it. Runs on unscaled time (menus may pause).
// Prompt 04's character creation feeds it with Rotate/Zoom from the UI and points a camera at it.
public class AnimalModelPreview : MonoBehaviour
{
    [SerializeField] private Transform _pivot;
    [Tooltip("Camera looking at the pivot along its forward axis; zoom moves it. Optional.")]
    [SerializeField] private Camera _camera;
    [SerializeField] private float _idleSpinDegreesPerSecond = 12f;
    [SerializeField] private float _idleResumeSeconds = 2.5f;
    [SerializeField] private float _bobAmplitude = 0.05f;
    [SerializeField] private float _bobFrequency = 0.6f;
    [SerializeField] private Vector2 _zoomDistance = new Vector2(1.2f, 4f);
    [SerializeField] private float _zoomSmoothing = 8f;

    private GameObject _model;
    private Vector3 _modelScale = Vector3.one;
    private float _yaw;
    private float _distance;
    private float _targetDistance;
    private float _lastInteraction = float.NegativeInfinity;
    private Vector3 _pivotRest;

    public PlayerAnimal Animal { get; private set; }

    private void Awake()
    {
        if (_pivot == null) _pivot = transform;
        _pivotRest = _pivot.localPosition;
        _distance = _targetDistance = Mathf.Lerp(_zoomDistance.x, _zoomDistance.y, 0.5f);
    }

    // The model is normalised to the catalog size; a missing entry or model shows nothing.
    // Rebuilds the model only when the animal changes; size and tint are applied on top every time.
    public void Show(PlayerAnimal animal, PlayerLook look, PlayerAnimalCatalog catalog)
    {
        if (_model == null || animal != Animal)
        {
            if (_model != null) Destroy(_model);
            _model = null;
            Animal = animal;
            PlayerAnimalCatalog.Entry entry = catalog != null ? catalog.Find(animal) : null;
            if (entry == null || entry.model == null) return;
            _model = PlayerAvatarFactory.BuildVisual(entry.model, _pivot, entry.size, entry.rotationOffset);
            if (_model == null) return;
            _modelScale = _model.transform.localScale;
        }
        PlayerLookApplier.ApplyScale(_model.transform, _modelScale, look);
        PlayerLookApplier.ApplyTint(_model, look);
    }

    public void Rotate(float degrees)
    {
        _yaw += degrees;
        _lastInteraction = Time.unscaledTime;
    }

    // Positive = closer.
    public void Zoom(float delta)
    {
        _targetDistance = Mathf.Clamp(_targetDistance - delta, _zoomDistance.x, _zoomDistance.y);
        _lastInteraction = Time.unscaledTime;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (Time.unscaledTime - _lastInteraction > _idleResumeSeconds) _yaw += _idleSpinDegreesPerSecond * dt;
        _pivot.localRotation = Quaternion.Euler(0f, _yaw, 0f);
        _pivot.localPosition = _pivotRest + Vector3.up * (Mathf.Sin(Time.unscaledTime * _bobFrequency * 2f * Mathf.PI) * _bobAmplitude);

        if (_camera == null) return;
        _distance = Mathf.Lerp(_distance, _targetDistance, 1f - Mathf.Exp(-_zoomSmoothing * dt));
        Vector3 target = _pivot.parent != null ? _pivot.parent.TransformPoint(_pivotRest) : _pivotRest;
        _camera.transform.position = target - _camera.transform.forward * _distance;
    }
}
