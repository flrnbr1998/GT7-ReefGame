using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public class SharkMovement : AnimalMovementBase
{
    [Inject] private IAudioService _audio;

    [Header("Shark")]
    [SerializeField] private float _tailWagDegrees = 6f;
    [SerializeField] private float _tailWagFrequency = 1.4f;
    [SerializeField] private float _bankPerYawRate = 0.25f;
    [SerializeField] private Vector2 _soundIntervalSeconds = new Vector2(8f, 20f);

    // Predators are scene objects (zero or many); flocks read their positions from here to flee.
    private static readonly List<SharkMovement> _active = new List<SharkMovement>();
    public static IReadOnlyList<SharkMovement> Active => _active;

    private void OnEnable() => _active.Add(this);

    private void OnDisable() => _active.Remove(this);

    protected override void Start()
    {
        base.Start();
        StartCoroutine(PlaySoundsAtRandomIntervals());
    }

    protected override float RollDegrees(float yawRate, float time) => yawRate * _bankPerYawRate;

    protected override Quaternion ComposeRotation(Vector3 look, float roll, float time)
    {
        float speed01 = Mathf.Clamp01(Velocity.magnitude / Mathf.Max(0.01f, MoveSpeed));
        float wag = Mathf.Sin((time + Seed) * Mathf.PI * 2f * _tailWagFrequency) * _tailWagDegrees * speed01;
        return base.ComposeRotation(look, roll, time) * Quaternion.Euler(0f, wag, 0f);
    }

    private IEnumerator PlaySoundsAtRandomIntervals()
    {
        while (true)
        {
            yield return new WaitForSeconds(Random.Range(_soundIntervalSeconds.x, _soundIntervalSeconds.y));
            _audio?.PlayOneShot(FMODEvents.SplashPath, transform.position);
        }
    }
}
