using UnityEngine;

public class MantaRayMovement : AnimalMovementBase
{
    [Header("Manta Ray")]
    [SerializeField] private float _waveAmplitude = 2.5f;
    [SerializeField] private float _wavePeriodSeconds = 14f;
    [Tooltip("Roll in degrees per degree/second of turning.")]
    [SerializeField] private float _bankPerYawRate = 0.6f;
    [SerializeField] private float _glideRollAmplitude = 3f;

    protected override float HeightOffset(float time)
    {
        float t = (time + Seed) * Mathf.PI * 2f / Mathf.Max(0.1f, _wavePeriodSeconds);
        return (Mathf.Sin(t) + 0.35f * Mathf.Sin(t * 2.7f)) * _waveAmplitude;
    }

    protected override float RollDegrees(float yawRate, float time) =>
        yawRate * _bankPerYawRate + Mathf.Sin((time + Seed) * 0.8f) * _glideRollAmplitude;
}
