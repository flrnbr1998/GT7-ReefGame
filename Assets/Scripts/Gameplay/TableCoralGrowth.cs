using System.Collections.Generic;
using UnityEngine;

// Table coral (CoralType.TreeCoral, shown as "Tischkoralle"): an Acropora hyacinthus-style stack of plates on a short
// stalk, grown as one procedural mesh, see TableCoralLayout/TableCoralMesh and the shader Riff/Table Coral.
public class TableCoralGrowth : ProceduralCoralGrowth
{
    [SerializeField] private TableCoralShape _shape = new TableCoralShape();

    private TableCoralLayoutResult _layout;

    public TableCoralShape Shape => _shape;

    public TableCoralGrowth()
    {
        _growSeconds = 20f;
        SetRGBArray(new[] { 0.78f, 0.66f, 0.45f, 1f }, new[] { 0.45f, 0.78f, 0.70f, 1f }, new[] { 0.85f, 0.50f, 0.28f, 1f });
        rgbArray = GetRGBArray();
    }

    protected override void Prepare(int seed) => _layout = TableCoralLayout.Generate(_shape, seed);

    protected override void BuildMesh(float growth, List<Vector3> v, List<Vector3> n, List<Color> c, List<int> t) =>
        TableCoralMesh.Build(_layout, _shape, growth, v, n, c, Uvs, t);

    // The rare colours must show while the coral grows, not only once CompleteGrowth tints the material.
    protected override void OnStarted(Material material)
    {
        if (material != null) material.color = new Color(rgbArray[0], rgbArray[1], rgbArray[2]);
    }
}
