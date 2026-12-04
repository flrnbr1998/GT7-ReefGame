using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Base of the corals that grow as one procedural mesh (no L-system, no building blocks): the subclass decides the
// shape in Prepare/BuildMesh, this class owns the dynamic mesh, the growth animation and the load/plant rules.
public abstract class ProceduralCoralGrowth : CoralGrowthBase
{
    private const float MeshRebuildInterval = 0.2f;

    [SerializeField] protected float _growSeconds = 15f;

    protected readonly List<Vector3> Vertices = new List<Vector3>();
    protected readonly List<Vector3> Normals = new List<Vector3>();
    protected readonly List<Color> Colors = new List<Color>();
    protected readonly List<Vector2> Uvs = new List<Vector2>();
    protected readonly List<int> Triangles = new List<int>();
    private readonly List<Vector4> _tangents = new List<Vector4>();
    private Mesh _mesh;

    protected abstract void Prepare(int seed);

    protected abstract void BuildMesh(float growth, List<Vector3> v, List<Vector3> n, List<Color> c, List<int> t);

    protected virtual void OnStarted(Material material) { }

    protected override List<Rule> GetRulesList() => new List<Rule>();

    protected override GameObject GetPrefab() => null;

    public sealed override void Start()
    {
        InitCoralLight();

        Vector3 origin = position == Vector3.zero && transform.position != Vector3.zero ? transform.position : position;
        Prepare(ProceduralCoralMath.SeedFrom(origin));

        _mesh = new Mesh { name = GetType().Name };
        _mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = _mesh;

        var meshRenderer = GetComponent<MeshRenderer>();
        OnStarted(meshRenderer != null ? meshRenderer.material : null);

        var color = new Color(rgbArray[0], rgbArray[1], rgbArray[2]);
        if (growthSpeed <= 0f)
        {
            RebuildMesh(1f);
            CompleteGrowth(color);
        }
        else
        {
            StartCoroutine(Grow(color));
        }
    }

    private IEnumerator Grow(Color color)
    {
        float elapsed = 0f;
        float sinceRebuild = MeshRebuildInterval;
        while (elapsed < _growSeconds)
        {
            elapsed += Time.deltaTime;
            sinceRebuild += Time.deltaTime;
            if (sinceRebuild >= MeshRebuildInterval)
            {
                sinceRebuild = 0f;
                RebuildMesh(Mathf.SmoothStep(0f, 1f, elapsed / _growSeconds));
            }
            yield return null;
        }
        RebuildMesh(1f);
        CompleteGrowth(color);
    }

    private void RebuildMesh(float growth)
    {
        Uvs.Clear();
        BuildMesh(growth, Vertices, Normals, Colors, Triangles);
        _mesh.Clear();
        if (Vertices.Count > 65000) _mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        _mesh.SetVertices(Vertices);
        _mesh.SetNormals(Normals);
        ProceduralCoralMath.Tangents(Normals, _tangents);
        _mesh.SetTangents(_tangents);
        if (Colors.Count == Vertices.Count) _mesh.SetColors(Colors);
        if (Uvs.Count == Vertices.Count) _mesh.SetUVs(0, Uvs);
        _mesh.SetTriangles(Triangles, 0);
        _mesh.RecalculateBounds();
    }
}
