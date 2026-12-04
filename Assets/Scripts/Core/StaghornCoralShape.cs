using System;

[Serializable]
public class StaghornCoralShape
{
    public float overallScale = 1f;
    public int stemCountMin = 4;
    public int stemCountMax = 6;
    public float baseSpread = 0.4f;
    public float stemPolarMin = 10f;
    public float stemPolarMax = 55f;
    public float sinkDepth = 0.15f;
    public float segmentLengthMin = 0.45f;
    public float segmentLengthMax = 0.7f;
    public int stemSegmentsMin = 4;
    public int stemSegmentsMax = 6;
    public int sideSegmentsMin = 2;
    public int sideSegmentsMax = 4;
    public float segmentFalloff = 0.8f;
    public float wander = 12f;
    public float upwardBias = 0.12f;
    public float minUp = 0.05f;
    public float minEndHeight = 0.1f;
    public float sideChance = 0.6f;
    public float sideAngleMin = 35f;
    public float sideAngleMax = 60f;
    public int maxDepth = 3;
    public float stemRadius = 0.16f;
    public float tipRadius = 0.07f;
    public float sideRadiusFactor = 0.8f;
    public float tipLength = 0.12f;
    public float tipPointRadius = 0.035f;
    public float tipColorLength = 0.35f;
    public int radialSegments = 8;
    public float ringSpacing = 0.15f;
    public float noiseAmplitude = 0.08f;
    public float noiseFrequency = 3f;
    public float jointScale = 1f;
}
