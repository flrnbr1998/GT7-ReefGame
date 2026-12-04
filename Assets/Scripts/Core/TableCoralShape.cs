using System;

[Serializable]
public class TableCoralShape
{
    public float overallScale = 1f;
    public float stalkHeightMin = 0.8f;
    public float stalkHeightMax = 1.2f;
    public float stalkRadius = 0.35f;
    public float stalkFlare = 1.5f;
    public float stalkTiltMax = 12f;
    public float sinkDepth = 0.15f;
    public int plateCountMin = 3;
    public int plateCountMax = 5;
    public float plateRadiusMin = 1f;
    public float plateRadiusMax = 2.2f;
    public float plateRadiusFalloff = 0.12f;
    public float tierSpacingMin = 0.35f;
    public float tierSpacingMax = 0.5f;
    public float tierStepOffset = 0.25f;
    public float tierStepGrowth = 0.15f;
    public float tierAzimuthJitter = 40f;
    public float lobeAmplitude = 0.18f;
    public float plateThicknessCenter = 0.35f;
    public float plateThicknessEdge = 0.08f;
    public float rimLift = 0.08f;
    public int plateRings = 10;
    public int plateSegments = 48;
    public float fringeSpacing = 0.12f;
    public float fringeLengthMin = 0.08f;
    public float fringeLengthMax = 0.15f;
    public float fringeRadius = 0.025f;
    public float fringeUpAngle = 25f;
    public float rimBand = 0.15f;
    public int stalkRadialSegments = 16;
    public float noiseAmplitude = 0.04f;
    public float noiseFrequency = 1.5f;
}
