using System;

[Serializable]
public class WildCoralShape
{
    public float overallScale = 1.5f;
    public float trunkLength = 0.9f;
    public float trunkLengthJitter = 0.2f;
    public float trunkRadius = 0.42f;
    public float baseFlare = 1.3f;
    public float sinkDepth = 0.25f;
    public int minLevels = 3;
    public int maxLevels = 4;
    public float branchLengthMin = 0.8f;
    public float branchLengthMax = 1.2f;
    public float lengthFalloff = 0.85f;
    public float radiusFalloff = 0.8f;
    public float taper = 0.9f;
    public float threeWayChance = 0.35f;
    public float spreadMin = 28f;
    public float spreadMax = 48f;
    public float azimuthJitter = 25f;
    public float upwardBias = 0.3f;
    public float minUp = 0.2f;
    public float tipClub = 1.12f;
    public int radialSegments = 12;
    public float ringSpacing = 0.12f;
    public float noiseAmplitude = 0.06f;
    public float noiseFrequency = 1.6f;
    public float jointScale = 1.05f;
}
