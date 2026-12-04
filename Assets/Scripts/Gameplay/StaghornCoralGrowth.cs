using System.Collections.Generic;
using UnityEngine;

// Staghorn coral (CoralType.StaghornCoral): an Acropora-style antler bush grown as one procedural mesh,
// see StaghornSkeleton/StaghornMesh and the shader Riff/Staghorn Coral.
public class StaghornCoralGrowth : ProceduralCoralGrowth
{
    [SerializeField] private StaghornCoralShape _shape = new StaghornCoralShape();

    private List<CoralBranch> _segments;

    public StaghornCoralShape Shape => _shape;

    public StaghornCoralGrowth()
    {
        _growSeconds = 18f;
        SetRGBArray(new[] { 0.80f, 0.52f, 0.26f, 1f }, new[] { 0.58f, 0.38f, 0.80f, 1f }, new[] { 0.95f, 0.62f, 0.60f, 1f });
        rgbArray = GetRGBArray();
    }

    protected override void Prepare(int seed) => _segments = StaghornSkeleton.Generate(_shape, seed);

    protected override void BuildMesh(float growth, List<Vector3> v, List<Vector3> n, List<Color> c, List<int> t) =>
        StaghornMesh.Build(_segments, _shape, growth, v, n, c, t);

    // The rare colours must show while the coral grows, not only once CompleteGrowth tints the material.
    protected override void OnStarted(Material material)
    {
        if (material != null) material.color = new Color(rgbArray[0], rgbArray[1], rgbArray[2]);
    }
}
