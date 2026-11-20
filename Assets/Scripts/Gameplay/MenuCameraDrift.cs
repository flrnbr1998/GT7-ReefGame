using UnityEngine;

// Very slow, breathing camera drift for the main menu: Perlin sway in position and a little in rotation
// around the start pose. Unscaled time, so a paused game never freezes the menu.
public class MenuCameraDrift : MonoBehaviour
{
    [SerializeField] private Vector3 _positionAmplitude = new Vector3(0.6f, 0.25f, 0.4f);
    [SerializeField] private Vector3 _rotationAmplitude = new Vector3(1.2f, 2.5f, 0.6f);
    [SerializeField] private float _speed = 0.05f;

    private Vector3 _restPosition;
    private Quaternion _restRotation;

    private void Awake()
    {
        _restPosition = transform.localPosition;
        _restRotation = transform.localRotation;
    }

    private void Update()
    {
        float t = Time.unscaledTime * _speed;
        transform.localPosition = _restPosition + Vector3.Scale(_positionAmplitude, Noise(t, 0f));
        transform.localRotation = _restRotation * Quaternion.Euler(Vector3.Scale(_rotationAmplitude, Noise(t, 50f)));
    }

    // Three independent Perlin channels in [-1, 1].
    private static Vector3 Noise(float t, float offset) => new Vector3(
        Mathf.PerlinNoise(t, offset) * 2f - 1f,
        Mathf.PerlinNoise(t + 17.3f, offset + 3.1f) * 2f - 1f,
        Mathf.PerlinNoise(t + 41.7f, offset + 9.4f) * 2f - 1f);
}
