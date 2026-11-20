using UnityEngine;

public class TurtleMovement : AnimalMovementBase
{
    [Header("Turtle")]
    [SerializeField] private float _bobAmplitude = 0.8f;
    [SerializeField] private float _bobPeriodSeconds = 9f;
    [SerializeField] private float _bankPerYawRate = 0.15f;
    [SerializeField] private float _speedVariation = 0.15f;

    protected override float HeightOffset(float time) =>
        Mathf.Sin((time + Seed) * Mathf.PI * 2f / Mathf.Max(0.1f, _bobPeriodSeconds)) * _bobAmplitude;

    protected override float RollDegrees(float yawRate, float time) => yawRate * _bankPerYawRate;

    protected override float SpeedFactor(float time) =>
        1f + (Mathf.PerlinNoise(Seed, time * 0.1f) * 2f - 1f) * _speedVariation;
}
