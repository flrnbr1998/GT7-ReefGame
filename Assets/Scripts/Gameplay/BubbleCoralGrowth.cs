using System.Collections.Generic;
using UnityEngine;

// Bubble coral (CoralType.BubbleCoral): a Plerogyra-style dome of glassy bubbles grown as one procedural mesh,
// see BubbleCoralLayout/BubbleCoralMesh and the shader Riff/Bubble Coral.
public class BubbleCoralGrowth : ProceduralCoralGrowth
{
    [SerializeField] private BubbleCoralShape _shape = new BubbleCoralShape();

    private List<CoralBubble> _bubbles;

    public BubbleCoralShape Shape => _shape;

    public BubbleCoralGrowth()
    {
        _growSeconds = 12f;
        SetRGBArray(new[] { 0.55f, 0.92f, 0.62f, 1f }, new[] { 0.90f, 0.88f, 0.74f, 1f }, new[] { 0.72f, 0.62f, 0.95f, 1f });
        rgbArray = GetRGBArray();
    }

    protected override void Prepare(int seed) => _bubbles = BubbleCoralLayout.Generate(_shape, seed);

    protected override void BuildMesh(float growth, List<Vector3> v, List<Vector3> n, List<Color> c, List<int> t) =>
        BubbleCoralMesh.Build(_bubbles, _shape, growth, v, n, c, t);

    // The rare colours must show while the coral grows, not only once CompleteGrowth tints the material.
    protected override void OnStarted(Material material)
    {
        if (material != null) material.color = new Color(rgbArray[0], rgbArray[1], rgbArray[2]);
    }
}
