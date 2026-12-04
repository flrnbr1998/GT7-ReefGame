using System;

// Tuning of the Plerogyra-style bubble coral: a dark dome covered in oval, glassy bubbles (see BubbleCoralLayout/BubbleCoralMesh).
[Serializable]
public class BubbleCoralShape
{
    public float overallScale = 1f;
    public float domeRadius = 2.1f;
    public float domeHeight = 1.8f;
    public float maxPolarAngle = 95f;
    public int bubbleCount = 120;
    public float positionJitter = 0.35f;
    public float longRadiusMin = 0.34f;
    public float longRadiusMax = 0.52f;
    public float shortRadiusMin = 0.24f;
    public float shortRadiusMax = 0.34f;
    public float outRadiusMin = 0.22f;
    public float outRadiusMax = 0.30f;
    public float outwardOffset = 0.35f;
    public float minCenterY = -0.2f;
    public float coreScale = 0.92f;
    public int bubbleLongitudeSegments = 14;
    public int bubbleLatitudeSegments = 9;
    public int coreLongitudeSegments = 24;
    public int coreLatitudeSegments = 10;
    public float bulgeNoise = 0.05f;
    public float noiseFrequency = 2.2f;
    public float growStagger = 0.6f;
}
